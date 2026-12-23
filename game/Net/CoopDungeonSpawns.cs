using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Sinh quái, boss và rương phụ bản; chỉ số lấy từ <see cref="DungeonMobStats"/>.</summary>
public partial class CoopNetworkManager
{
    /// <summary>Giây còn lại của các rương có hạn (Vsq); chạy cả sau khi phụ bản đã hoàn thành.</summary>
    private readonly Dictionary<string, double> _dgChestLife = new();

    private void SpawnStageChests(string zoneId, DungeonStageDef stg)
    {
        if (string.IsNullOrWhiteSpace(stg.ChestUnitId) || stg.ChestCount <= 0) return;
        var around = new DungeonSpawnPoint
        {
            X = stg.BossSpawnX ?? stg.MobCenterX ?? ActiveDungeon!.Def.EntryX,
            Z = stg.BossSpawnZ ?? stg.MobCenterZ ?? ActiveDungeon!.Def.EntryZ,
            Spread = 5
        };
        for (int i = 0; i < stg.ChestCount; i++)
        {
            var at = stg.ChestSpawnPoints is { Count: > 0 } pts ? pts[i % pts.Count] : around;
            var (x, z, spread) = PickIn(at);
            string id = SpawnSingleDungeonMob(zoneId, stg, stg.ChestUnitId, x, z, spread, stg.ChestDropTableId, "dg_chest_");
            if (stg.ChestLifetimeSeconds > 0) _dgChestLife[id] = stg.ChestLifetimeSeconds;
        }
        string limit = stg.ChestLifetimeSeconds > 0 ? $" trong {stg.ChestLifetimeSeconds:0} giây" : "";
        BroadcastChatAll("[Phụ Bản]", stg.ChestAtStart
            ? $"Có {stg.ChestCount} Bảo Rương ở {stg.Name} — hãy tìm và phá hủy để nhận thưởng!"
            : $"Đã xuất hiện {stg.ChestCount} Bảo Rương thưởng — hãy phá hủy{limit} để nhận vật phẩm!");
    }

    /// <summary>Điểm trong vùng chữ nhật của rect gốc, hoặc tâm kèm độ tản quanh nó.</summary>
    private (double x, double z, double spread) PickIn(DungeonSpawnPoint p) => p.Width > 0 || p.Depth > 0
        ? (p.X + (_rng.NextDouble() - 0.5) * p.Width, p.Z + (_rng.NextDouble() - 0.5) * p.Depth, 0)
        : (p.X, p.Z, p.Spread);

    private void TickDungeonChests(double dt)
    {
        foreach (var id in _dgChestLife.Keys.ToList())
        {
            if (Mobs.TryGetValue(id, out var chest) && chest.entity.IsAlive && (_dgChestLife[id] -= dt) > 0) continue;
            if (chest.entity is { IsAlive: true }) Mobs.Remove(id);
            _dgChestLife.Remove(id);
        }
    }

    private void RemoveMobsWithPrefix(string prefix)
    {
        foreach (var id in Mobs.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList()) Mobs.Remove(id);
    }

    private void ClearDungeonChests() { RemoveMobsWithPrefix("dg_chest_"); _dgChestLife.Clear(); }
    private void ClearDungeonFixtures() { RemoveMobsWithPrefix("dg_fix_"); _dgFixtureRun = ""; }

    /// <summary>Dọn toàn bộ khi mở, rời hoặc thua phụ bản.</summary>
    private void ClearDungeonRun()
    {
        ClearDungeonMobs(includeBosses: true);
        ClearDungeonChests();
        ClearDungeonFixtures();
        _stageGather.Stop();
        ClearStageGather();
    }

    private string SpawnSingleDungeonMob(
        string zoneId, DungeonStageDef stg, string unitId, double cx, double cz,
        double spread, string dropTableId, string idPrefix, int? fixedSuffix = null)
    {
        MobCatalog.TryGetValue(unitId, out var cat);

        double ang = _rng.NextDouble() * Math.PI * 2.0;
        double r = spread * (0.25 + 0.75 * _rng.NextDouble());
        var (mx, mz) = ResolveStagePos(stg, cx + Math.Cos(ang) * r, cz + Math.Sin(ang) * r);

        // Rương, trận môn, tế đàn, Mộc Nhân đứng yên và không đánh; Cơ Quan Pháp Trận do cơ chế ải tự lái.
        bool stationary = cat?.IsStaticDummy == true || cat is { IsObject: true, MoveSpeed: <= 0 };
        int dungeonCs = ActiveDungeon!.EffectiveChuyenSinh;
        var stats = DungeonMobStats.BuildMob(cat, ActiveDungeon.Def, stg, dungeonCs, stationary, cat?.RollElement(_rng) ?? ElementType.VoHe);

        string mobId = fixedSuffix.HasValue
            ? $"{idPrefix}{ActiveDungeon.InstanceId}_{stg.StageIndex}_{fixedSuffix.Value}"
            : $"{idPrefix}{ActiveDungeon.InstanceId}_{stg.StageIndex}_{Guid.NewGuid().ToString("N")[..6]}";

        var ent = new CombatEntity
        {
            IsInternalAttack = cat?.IsInternalAttack == true && !stationary,
            Id = mobId,
            Name = !string.IsNullOrWhiteSpace(cat?.Name) ? cat.Name : "Hộ Vệ Phụ Bản",
            UnitTypeId = unitId,
            IsBoss = false,
            Team = 1,
            Level = cat?.Level ?? ActiveDungeon.Def.ReqLevel,
            ChuyenSinh = Math.Max(cat?.ChuyenSinh ?? 0, DungeonMobStats.MobTier(ActiveDungeon.Def, stg, dungeonCs, unitId)),
            X = mx,
            Z = mz,
            HomeX = mx,
            HomeZ = mz,
            CollisionRadius = cat?.CollisionRadius ?? 0.5,
            DropTableId = dropTableId,
            BaseStats = stats,
            CurrentHp = stats.MaxHp
        };
        UpdatePartyScaling(ent);
        Mobs[ent.Id] = (ent, BuildMobAi(unitId), zoneId, 0.0);
        return mobId;
    }

    private void SpawnDungeonBossEntity(
        string zoneId, DungeonStageDef stg, string rawBossUnitId, string bossName, double fallbackHp,
        string dropTableId, double? spawnX, double? spawnZ, int bossIdx)
    {
        if (ActiveDungeon == null) return;
        string bossUnitId = rawBossUnitId;
        if (!MobCatalog.ContainsKey(bossUnitId) && Content.Mobs.TryGetValue(bossUnitId, out var mDef) && !string.IsNullOrEmpty(mDef.RawUnitId))
            bossUnitId = mDef.RawUnitId;
        MobCatalog.TryGetValue(bossUnitId, out var bossCat);

        double rawBx = spawnX ?? stg.BossSpawnX ?? stg.MobCenterX ?? ((stg.PlayerSpawnX ?? ActiveDungeon.Def.EntryX) + 12.0);
        double rawBz = spawnZ ?? stg.BossSpawnZ ?? stg.MobCenterZ ?? (stg.PlayerSpawnZ ?? ActiveDungeon.Def.EntryZ);
        var (bx, bz) = ResolveStagePos(stg, rawBx, rawBz);

        var cat = bossCat ?? new MobCatalogEntry
        {
            UnitId = bossUnitId, MaxHp = Math.Max(10000, fallbackHp), Attack = 120 + stg.StageIndex * 45,
            NgoaiPhong = 40 + stg.StageIndex * 15, NoiPhong = 40 + stg.StageIndex * 15, MoveSpeed = 280
        };
        int bossCs = DungeonMobStats.BossTier(cat, stg, ActiveDungeon.EffectiveChuyenSinh);
        var stats = DungeonMobStats.BuildBoss(cat, bossCs, cat.RollElement(_rng));
        var boss = new CombatEntity
        {
            Id = $"dg_boss_{ActiveDungeon.InstanceId}_{stg.StageIndex}_{bossIdx}",
            Name = $"{bossName} [Boss Ải {stg.StageIndex}]",
            UnitTypeId = bossUnitId,
            IsBoss = true,
            Team = 1,
            Level = bossCat?.Level ?? (ActiveDungeon.Def.ReqLevel + stg.StageIndex * 5),
            ChuyenSinh = bossCs,
            X = bx,
            Z = bz,
            HomeX = bx,
            HomeZ = bz,
            CollisionRadius = bossCat?.CollisionRadius ?? 0.5,
            DropTableId = dropTableId,
            BaseStats = stats,
            CurrentHp = stats.MaxHp
        };
        UpdatePartyScaling(boss);
        Mobs[boss.Id] = (boss, BuildMobAi(bossUnitId), zoneId, 0.0);
        if (stg.BossLifetimeSeconds > 0) _dgTimedMobs.Add((boss.Id, _dgStageElapsed + stg.BossLifetimeSeconds));
        BroadcastChatAll("[Phụ Bản]", $"[Boss] {bossName} đã xuất hiện tại {stg.Name}!");
    }
}
