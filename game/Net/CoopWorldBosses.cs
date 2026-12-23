using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Boss thế giới theo lịch của map gốc (edpy1): Hoàng Kim lặp chu kỳ, sống tối đa L giây; boss một lần ở mốc giây cố định.
/// Kèm luật hồi sinh quái tC09: quái thường hồi sinh có thể thành Tinh Anh theo May mắn của người hạ nó.
/// </summary>
public partial class CoopNetworkManager
{
    private WorldBossScheduler? _wbSched;
    private readonly Dictionary<int, string> _wbSlotMob = new();
    private readonly Dictionary<string, int> _wbMobSlot = new();
    private readonly HashSet<string> _wbMobs = new();
    private int _wbSeq;

    /// <summary>Vqy: số quái mỗi người đã hạ, lần thứ 100 thì OV = 17 − m6.</summary>
    private readonly Dictionary<long, int> _creepKillCount = new();
    /// <summary>OV đã chốt khi quái chết (theo người hạ), dùng lúc nó hồi sinh.</summary>
    private readonly Dictionary<string, double> _respawnEliteChance = new();
    private readonly Dictionary<string, (double hp, double ngoaiCong, double noiKich, double ngoaiPhong, double noiPhong, string name)> _eliteBase = new();

    public WorldBossScheduler? WorldBossSchedule => _wbSched;

    private TombBossSchedule _tombSchedule = new();
    private string? _tombBoss;

    private void TickTombBoss(double delta)
    {
        if (_tombBoss != null && _tombSchedule.Expiring(delta))
        {
            Mobs.Remove(_tombBoss);
            ForgetWorldBoss(_tombBoss);
            _tombBoss = null;
        }
        if (_tombSchedule.Tick(delta, _rng) is not { } spawn) return;
        var sp = new VLKT.World.SpawnEntry
        {
            UnitId = spawn.unit, X = spawn.x, Y = spawn.y, FacingDeg = 270
        };
        var boss = BuildMobEntity($"wb_{spawn.unit}_{_wbSeq++}", sp, isPreplacedBoss: true);
        boss.RespawnSeconds = double.MaxValue;
        _tombBoss = boss.Id;
        Mobs[boss.Id] = (boss, BuildMobAi(spawn.unit), "world", 0);
        _wbMobs.Add(boss.Id);
        Godot.GD.Print($"[TombBoss] {boss.Id} table={boss.DropTableId} x={spawn.x} y={spawn.y}");
    }

    private void TickWorldBosses(double delta)
    {
        if (Content?.WorldBosses == null) return;
        TickCaoThu(delta);
        TickTuLinh(delta);
        TickYenTiec(delta);
        TickTimedNpcs(delta);
        TickBoPhiYen(delta);
        TickItemSummons(delta);
        TickTombBoss(delta);
        TickStorySpawns(delta);
        _wbSched ??= new WorldBossScheduler(Content.WorldBosses, _rng);

        foreach (var id in _wbMobs.ToList())
        {
            if (!Mobs.TryGetValue(id, out var m)) { ForgetWorldBoss(id); continue; }
            if (!m.entity.IsAlive && m.entity.DeathCorpseTimer <= 0) { Mobs.Remove(id); ForgetWorldBoss(id); }
        }

        foreach (var ev in _wbSched.Advance(delta))
        {
            if (ev.Kind == WorldBossEventKind.Despawn)
            {
                if (_wbSlotMob.TryGetValue(ev.Slot, out var mid))
                {
                    bool removed = false;
                    if (Mobs.TryGetValue(mid, out var m) && m.entity.IsAlive) { Mobs.Remove(mid); removed = true; }
                    if (!Mobs.ContainsKey(mid)) ForgetWorldBoss(mid);
                    if (removed && !string.IsNullOrEmpty(ev.Announce)) BroadcastChatAll("[Hệ thống]", ev.Announce);
                }
                continue;
            }

            var sp = new VLKT.World.SpawnEntry
            {
                UnitId = ev.UnitId, Name = ev.Name, X = (float)ev.X, Y = (float)ev.Y, FacingDeg = 270,
                Level = Content.Mobs.TryGetValue(ev.UnitId, out var def) ? def.Level : 1
            };
            var boss = BuildMobEntity($"wb_{ev.UnitId}_{_wbSeq++}", sp, isPreplacedBoss: true);
            boss.RespawnSeconds = double.MaxValue; // JASS: không hồi sinh, lượt sau tạo con mới
            if (Content.WorldBosses.KillRewards.ContainsKey(ev.UnitId)) boss.DropTableId = ""; // zCw tự rơi đồ
            Mobs[boss.Id] = (boss, BuildMobAi(ev.UnitId), "world", 0.0);
            _wbMobs.Add(boss.Id);
            if (ev.Slot > 0)
            {
                if (_wbSlotMob.TryGetValue(ev.Slot, out var old) && Mobs.TryGetValue(old, out var om) && om.entity.IsAlive)
                {
                    Mobs.Remove(old);
                    ForgetWorldBoss(old);
                }
                _wbSlotMob[ev.Slot] = boss.Id;
                _wbMobSlot[boss.Id] = ev.Slot;
            }
            Godot.GD.Print($"[WORLDBOSS] {boss.Name} ({boss.Id}) tại {ev.X:F0},{ev.Y:F0}");
            if (!string.IsNullOrEmpty(ev.Announce)) BroadcastChatAll("[Hệ thống]", ev.Announce);
        }
    }

    private void ForgetWorldBoss(string id)
    {
        _wbMobs.Remove(id);
        _summonedWorldBosses.Remove(id);
        if (_wbMobSlot.Remove(id, out int slot) && _wbSlotMob.TryGetValue(slot, out var cur) && cur == id) _wbSlotMob.Remove(slot);
    }

    private void OnWorldMobKilled(PlayerSession killer, CombatEntity mob)
    {
        if (mob.Id == _tombBoss)
        {
            _tombBoss = null;
            foreach (var p in Sessions.Values)
            {
                if (!TombBossSchedule.InRegion(p.Entity.X,p.Entity.Z)) continue;
                TombBossSchedule.Award(BuildRepeatableEnv(p));
                SendSystemMsgToPeer(p.PeerId, $"Tần Lăng – {mob.Name}: +200 danh vọng, +6.000 bạc, +8 hoạt bát.");
                Godot.GD.Print($"[TombBoss] kill={mob.Id} rewardPeer={p.PeerId}");
            }
            PushAllPlayerStates();
            return;
        }
        if (OnBoPhiYenKilled(killer, mob)) return;
        if (OnQuyMonKilled(killer, mob)) return;
        if (_itemSummons.ContainsKey(mob.Id)) { RewardItemSummon(killer, mob); return; }
        if (_wbMobs.Contains(mob.Id)) OnWorldBossKillRewards(killer, mob);
        if (_summonedWorldBosses.Remove(mob.Id)) return;
        if (_wbMobs.Contains(mob.Id)) _wbSched?.NotifyUnitKilled(WorldBossUnitOf(mob.Id));
        if (_wbMobSlot.TryGetValue(mob.Id, out int slot)) { _wbSched?.NotifyKilled(slot); return; }
        if (_wbMobs.Contains(mob.Id) || mob.RespawnSeconds >= double.MaxValue) return;
        if (mob.IsBoss || mob.IsStaticDummy) return;

        long key = killer.PeerId;
        int n = _creepKillCount.GetValueOrDefault(key) + 1;
        bool hundredth = n >= 100;
        _creepKillCount[key] = hundredth ? 0 : n;
        _respawnEliteChance[mob.Id] = MobRespawnRules.EliteChancePct(killer.Entity.GetEffectiveStats().MayMan, hundredth);
    }

    private void OnWorldMobRespawned(string mobId, CombatEntity mob)
    {
        if (_eliteBase.Remove(mobId, out var b))
        {
            mob.BaseStats.MaxHp = b.hp;
            mob.BaseStats.NgoaiCong = b.ngoaiCong;
            mob.BaseStats.NoiKich = b.noiKich;
            mob.BaseStats.NgoaiPhong = b.ngoaiPhong;
            mob.BaseStats.NoiPhong = b.noiPhong;
            mob.Name = b.name;
            mob.IsElite = false;
        }
        if (_respawnEliteChance.Remove(mobId, out double chance) && !mob.IsBoss && !mob.IsStaticDummy
            && _rng.NextDouble() * 100.0 <= chance)
        {
            _eliteBase[mobId] = (mob.BaseStats.MaxHp, mob.BaseStats.NgoaiCong, mob.BaseStats.NoiKich,
                mob.BaseStats.NgoaiPhong, mob.BaseStats.NoiPhong, mob.Name);
            mob.BaseStats.MaxHp *= MobRespawnRules.EliteHpMult;
            mob.BaseStats.NgoaiCong *= MobRespawnRules.EliteAttackMult;
            mob.BaseStats.NoiKich *= MobRespawnRules.EliteAttackMult;
            mob.BaseStats.NgoaiPhong *= MobRespawnRules.EliteDefenseMult;
            mob.BaseStats.NoiPhong *= MobRespawnRules.EliteDefenseMult;
            mob.Name = MobRespawnRules.EliteNamePrefix + mob.Name;
            mob.IsElite = true; // hào quang Boss_Tinh_Anh (Dl9M), xem MobEliteRules
        }
        mob.CurrentHp = mob.GetEffectiveStats().MaxHp;
    }
}

public partial class CoopNetworkManager
{
    /// <summary>JASS J4Fr: vật phẩm thu thập VmP + phần thưởng Tinh Anh (CreepKillDrops), rơi tại chỗ quái.</summary>
    private void DropCreepKillItems(PlayerSession killer, IReadOnlyList<PlayerSession> recipients, CombatEntity mob, string rawUnitId)
    {
        // Trong phụ bản và với boss, mỗi người có lượt tung riêng, theo May mắn của chính người đó.
        if (IsDungeonMobId(mob.Id) || mob.IsBoss)
            foreach (var p in recipients) DropCreepRoll(killer, [p], mob, rawUnitId, p.Entity.GetEffectiveStats().MayMan);
        else DropCreepRoll(killer, recipients, mob, rawUnitId, killer.Entity.GetEffectiveStats().MayMan);
    }

    private void DropCreepRoll(PlayerSession killer, IReadOnlyList<PlayerSession> recipients, CombatEntity mob, string rawUnitId, double luck)
    {
        bool elite = _eliteBase.ContainsKey(mob.Id);
        int k = 0;
        foreach (var d in CreepKillDrops.Roll(rawUnitId, elite, luck, _rng))
        {
            string? id = d.IsGear ? $"map_equip_{d.Index}" : ResolveJassItem(d.Index);
            if (id == null || !Content.Items.ContainsKey(id)) { Godot.GD.Print($"[DROP] thiếu vật phẩm JASS {d.Index}"); continue; }
            DropForEach(recipients, killer.ZoneId, id, 1,
                mob.X + Math.Cos(2.4 + k * 1.3) * 1.3, mob.Z + Math.Sin(2.4 + k * 1.3) * 1.3);
            k++;
        }
    }
}
