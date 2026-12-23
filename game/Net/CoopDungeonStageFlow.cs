using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Bắt đầu ải: đợt quái, boss (kèm độ trễ và hạn tồn tại), luồng quái lẻ, vật thể cố định và nguyên liệu thưởng.</summary>
public partial class CoopNetworkManager
{
    private const string StageGatherPrefix = "gather_dg_";

    private double? _dgPendingWaveAt;
    private DungeonTrickle _dgTrickle = new();
    private readonly HashSet<string> _dgFallenBosses = new();
    private string _dgFixtureRun = "";
    private double _dgAuraTimer;
    private readonly StageGatherSpawner _stageGather = new();

    /// <summary>Tiến độ Yêu Tháp là của cả phòng, lưu trong hồ sơ chủ phòng.</summary>
    private PlayerSession TowerHost(PlayerSession fallback) => Sessions.GetValueOrDefault(1) ?? fallback;

    private void SpawnCurrentDungeonStageWave(string zoneId)
    {
        if (ActiveDungeon?.CurrentStage is not { } stg) return;
        ResetDungeonStageRuntime();
        _stageGather.Stop();
        ClearStageGather();
        SendOutUnqualifiedMembers(stg);
        SpawnFixtures(zoneId);

        int killTarget = stg.EffectiveMobKillTarget;
        bool isEscortStage = stg.MechanicType == "tvtc_ai2_ho_tong";
        bool spawnBossNow = !isEscortStage && stg.HasAnyBoss && !stg.BossSummonedByPlayer && (stg.BossSpawnsWithWave || killTarget == 0);

        if (stg.WaveStartDelaySeconds > 0) _dgPendingWaveAt = stg.WaveStartDelaySeconds;
        else SpawnStageMobs(zoneId, stg);
        ActiveDungeon.BeginCurrentStage(isEscortStage ? 1 : killTarget, stg.EffectiveBossCount, bossAlreadySpawned: spawnBossNow);
        if (spawnBossNow) SpawnCurrentDungeonStageBoss(zoneId);
        if (stg.ChestAtStart) SpawnStageChests(zoneId, stg);
        InitDungeonStageMechanics(zoneId, stg);
    }

    private void SpawnStageMobs(string zoneId, DungeonStageDef stg)
    {
        double mobCx = stg.MobCenterX ?? ((stg.PlayerSpawnX ?? ActiveDungeon!.Def.EntryX) + 12.0);
        double mobCz = stg.MobCenterZ ?? stg.PlayerSpawnZ ?? ActiveDungeon!.Def.EntryZ;
        string mobDrop = ResolveDungeonMobDropTableId(ActiveDungeon!.Def, stg);
        string idPrefix = stg.EffectiveMobsRequired ? "dg_mob_" : "dg_add_";

        // Thái Hư chọn ngẫu nhiên 1 trong 8 loại cho cả ải; các ải khác sinh đều theo danh sách.
        bool randomKind = stg.MechanicType == "thai_hu_stage";
        var pool = stg.MobPoolUnitIds is { Count: > 0 } p ? p : null;
        string single = pool != null && randomKind ? pool[_rng.Next(pool.Count)]
            : !string.IsNullOrWhiteSpace(stg.MobUnitId) ? stg.MobUnitId : ResolveDungeonMobUnitId(ActiveDungeon.Def.Id);
        string UnitAt(int i) => pool != null && !randomKind ? pool[i % pool.Count] : single;

        var points = stg.MobSpawnPoints is { Count: > 0 } exact
            ? exact
            : new List<DungeonSpawnPoint> { new() { X = mobCx, Z = mobCz, Spread = Math.Clamp(stg.MobSpreadRadius, 4.0, 24.0), Count = stg.MobCount } };
        int seq = 0;
        foreach (var sp in points)
        {
            int count = ReferenceEquals(points, stg.MobSpawnPoints) ? Math.Max(1, sp.Count) : Math.Max(0, sp.Count);
            for (int k = 0; k < count; k++, seq++)
            {
                var (x, z, spread) = PickIn(sp);
                string id = SpawnSingleDungeonMob(zoneId, stg, string.IsNullOrWhiteSpace(sp.UnitId) ? UnitAt(seq) : sp.UnitId,
                    x, z, spread, mobDrop, idPrefix, fixedSuffix: seq);
                if (stg.MobLifetimeSeconds > 0) _dgTimedMobs.Add((id, _dgStageElapsed + stg.MobLifetimeSeconds));
            }
        }
    }

    private void SpawnCurrentDungeonStageBoss(string zoneId)
    {
        if (ActiveDungeon?.CurrentStage is not { } stg) return;
        void Schedule(DungeonBossSpawnDef boss, double delay, int idx)
        {
            if (delay > 0) _dgPendingBosses.Add((_dgStageElapsed + delay, boss, idx));
            else SpawnDungeonBossEntity(zoneId, stg, boss.UnitId, boss.Name, boss.Hp,
                string.IsNullOrWhiteSpace(boss.DropTableId) ? stg.DropTableId : boss.DropTableId, boss.SpawnX, boss.SpawnZ, idx);
        }

        if (!string.IsNullOrWhiteSpace(stg.BossUnitId))
            Schedule(new DungeonBossSpawnDef
            {
                UnitId = stg.BossUnitId, Name = stg.BossName, Hp = stg.BossHp, DropTableId = stg.DropTableId,
                SpawnX = stg.BossSpawnX, SpawnZ = stg.BossSpawnZ
            }, stg.BossSpawnDelaySeconds, 0);
        for (int i = 0; i < (stg.ExtraBosses?.Count ?? 0); i++)
            Schedule(stg.ExtraBosses![i], stg.BossSpawnDelaySeconds + stg.ExtraBosses[i].SpawnDelaySeconds, i + 1);
        if (stg.BossSpawnDelaySeconds > 0)
            BroadcastChatAll("[Phụ Bản]", $"{stg.Name}: boss xuất hiện sau {stg.BossSpawnDelaySeconds:0} giây!");
    }

    /// <summary>Boss vừa ngã: tua đồng hồ của các boss đang chờ nếu điều kiện đã đủ (Lương Sơn ải 3: Lỗ Trí Thâm, Lâm Xung).</summary>
    private void SkipBossClock(string fallenUnit)
    {
        _dgFallenBosses.Add(fallenUnit);
        double skip = DungeonBossClock.SkipSeconds(_dgPendingBosses.Select(p => (p.boss, p.triggerAt - _dgStageElapsed)), _dgFallenBosses);
        if (skip <= 0) return;
        for (int i = 0; i < _dgPendingBosses.Count; i++)
            _dgPendingBosses[i] = _dgPendingBosses[i] with { triggerAt = _dgPendingBosses[i].triggerAt - skip };
    }

    /// <summary>Đợt quái chờ, quái hết hạn, quái ra lẻ và hào quang. Trả về true nếu phụ bản vừa kết thúc.</summary>
    private bool TickStageSpawns(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon!.WaitingForNextStage) return false;
        if (_dgPendingWaveAt is { } at && _dgStageElapsed >= at)
        {
            _dgPendingWaveAt = null;
            SpawnStageMobs(ActiveDungeonZoneId, stg);
        }
        if (stg.Trickle is { } trickle && _dgTrickle.Tick(trickle, dt, AliveDungeonUnits(trickle.UnitId))) SpawnTrickleMob(stg, trickle);
        TickFixtureAura(dt);
        return ExpireTimedMobs(stg);
    }

    private bool ExpireTimedMobs(DungeonStageDef stg)
    {
        bool lostObjective = false;
        for (int i = _dgTimedMobs.Count - 1; i >= 0; i--)
        {
            var (id, expireAt) = _dgTimedMobs[i];
            if (_dgStageElapsed < expireAt) continue;
            _dgTimedMobs.RemoveAt(i);
            if (!Mobs.TryGetValue(id, out var m) || !m.entity.IsAlive) continue;
            Mobs.Remove(id);
            bool boss = id.StartsWith("dg_boss_");
            lostObjective |= boss || id.StartsWith("dg_mob_");
            if (boss) BroadcastChatAll("[Phụ Bản]", $"{m.entity.Name} biến mất!");
        }
        if (!lostObjective || CountAliveDungeonMobs("dg_boss_") > 0 || CountAliveDungeonMobs("dg_mob_") > 0
            || _dgPendingBosses.Count > 0 || _dgPendingRespawns.Count > 0) return false;
        ActiveDungeon!.FailByWipe();
        FailDungeon($"Mục tiêu của {stg.Name} đã biến mất");
        return true;
    }

    private int AliveDungeonUnits(string unitId) =>
        Mobs.Values.Count(m => m.entity.IsAlive && m.entity.UnitTypeId == unitId && m.zoneId == ActiveDungeonZoneId);

    /// <summary>zKE: quái ra ở một vùng ngẫu nhiên rồi tấn công di chuyển tới tâm.</summary>
    private void SpawnTrickleMob(DungeonStageDef stg, DungeonTrickleDef trickle)
    {
        var (x, z, spread) = PickIn(trickle.Points[_rng.Next(trickle.Points.Count)]);
        string id = SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, trickle.UnitId, x, z, spread,
            ResolveDungeonMobDropTableId(ActiveDungeon!.Def, stg), stg.EffectiveMobsRequired && stg.EffectiveMobKillTarget > 0 ? "dg_mob_" : "dg_add_");
        if (!Mobs.TryGetValue(id, out var mob)) return;
        (mob.entity.HomeX, mob.entity.HomeZ) = ResolveStagePos(stg, trickle.TargetX, trickle.TargetZ);
        mob.ai.AttackMovesHome = true;
        mob.ai.HealOnReturnHome = false;
    }

    private void SpawnFixtures(string zoneId)
    {
        if (ActiveDungeon!.Def.Fixtures is not { Count: > 0 } fixtures || _dgFixtureRun == ActiveDungeon.InstanceId) return;
        _dgFixtureRun = ActiveDungeon.InstanceId;
        foreach (var f in fixtures)
            SpawnSingleDungeonMob(zoneId, ActiveDungeon.CurrentStage!, f.UnitId, f.X, f.Z, f.Spread, "", "dg_fix_");
    }

    private void TickFixtureAura(double dt)
    {
        if (ActiveDungeon!.Def.FixtureAura is not { } aura || (_dgAuraTimer += dt) < 0.5) return;
        _dgAuraTimer = 0;
        var sources = Mobs.Values.Where(m => m.entity.IsAlive && m.entity.Id.StartsWith("dg_fix_")).Select(m => m.entity).ToList();
        foreach (var ps in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId && p.Entity.IsAlive))
            if (sources.FirstOrDefault(f => double.Hypot(f.X - ps.Entity.X, f.Z - ps.Entity.Z) <= aura.Radius) is { } near)
                ps.Entity.Buffs.Replace(aura.Buff(1.0), near.Id);
    }

    /// <summary>z1e: thành viên chưa đủ chuyển sinh của đợt bị đưa ra ngoài.</summary>
    private void SendOutUnqualifiedMembers(DungeonStageDef stg)
    {
        if (stg.MemberMinChuyenSinh <= 0) return;
        foreach (var ps in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId && !p.IsDebugTestMode
            && p.Entity.ChuyenSinh < stg.MemberMinChuyenSinh).ToList())
        {
            MoveSessionTo(ps, "bien_kinh", TownSpawn.x, TownSpawn.z, UiTextFormatter.Zone("bien_kinh"));
            SendSystemMsgToPeer(ps.PeerId, "Cấp độ chuyển sinh của bạn không đủ để tham gia vượt ải!");
        }
    }

    private void TickStageGather(double dt)
    {
        foreach (var id in _gatherNodes.Keys.Where(k => k.StartsWith(StageGatherPrefix) && !GroundLoots.ContainsKey(k)).ToList()) _gatherNodes.Remove(id);
        if (ActiveDungeon == null || _stageGather.Tick(dt) is not { } drop) return;
        var skill = _rng.Next(GatherNodes.Skills.Length);
        var (px, pz, spread) = PickIn(drop.Point);
        var (x, z) = ResolveStagePos(ActiveDungeon.CurrentStage, px + (_rng.NextDouble() - .5) * spread, pz + (_rng.NextDouble() - .5) * spread);
        var region = new GatherNodes.Region(skill, drop.Bonus.Tier, x * 64, -z * 64, x * 64, -z * 64);
        string id2 = $"{StageGatherPrefix}{Guid.NewGuid().ToString("N")[..8]}";
        _gatherNodes[id2] = new GatherNodes.Node(id2, region, x, z);
        GroundLoots[id2] = new GroundLoot
        {
            LootId = id2, GatherNodeId = id2, ZoneId = ActiveDungeonZoneId,
            ItemId = region.Skill.NodeItemId, DisplayName = $"{region.Skill.NodeName} cấp {region.Tier}",
            Rarity = GatherRarity(region.Tier), X = x, Z = z, DespawnTimer = drop.Bonus.LifetimeSeconds
        };
    }

    private void ClearStageGather()
    {
        foreach (var id in _gatherNodes.Keys.Where(k => k.StartsWith(StageGatherPrefix)).ToList())
        {
            _gatherNodes.Remove(id);
            GroundLoots.Remove(id);
        }
    }
}
