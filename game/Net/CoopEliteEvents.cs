using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Thế giới động (không có trong map gốc): định kỳ một con quái "★ Tinh Anh" xuất hiện gần người chơi ngoài bãi.
/// Máu ×8, công ×1,6, hạ được thì thưởng thêm kinh nghiệm, bạc và 4 lượt rơi đồ. Không ai đánh thì tự biến mất sau 5 phút.
/// Host tính; client nhận ra Tinh Anh nhờ tiền tố ★ và vẽ nó khác quái thường (xem MobEliteRules.IsEliteName).
/// </summary>
public partial class CoopNetworkManager
{
    public const string ElitePrefix = "★ Tinh Anh ";
    private const double EliteIntervalSeconds = 150.0;
    private const double EliteLifetimeSeconds = 300.0;
    private const int EliteMaxAlive = 3;
    private const int EliteExtraDropRolls = 4;

    private readonly Dictionary<string, double> _eliteLife = new();
    private double _eliteTimer = 45.0;
    private int _eliteSeq;

    private void TickEliteEvents(double delta)
    {
        foreach (var id in _eliteLife.Keys.ToList())
        {
            if (!Mobs.TryGetValue(id, out var m)) { _eliteLife.Remove(id); continue; }
            if (!m.entity.IsAlive)
            {
                if (m.entity.DeathCorpseTimer <= 0) { Mobs.Remove(id); _eliteLife.Remove(id); }
                continue;
            }
            double life = _eliteLife[id] - delta;
            _eliteLife[id] = life;
            bool untouched = m.entity.CurrentHp >= m.entity.GetEffectiveStats().MaxHp * 0.999;
            if (life <= 0 && untouched) { Mobs.Remove(id); _eliteLife.Remove(id); }
        }

        _eliteTimer -= delta;
        if (_eliteTimer > 0) return;
        _eliteTimer = EliteIntervalSeconds;
        if (_eliteLife.Count >= EliteMaxAlive) return;

        var players = Sessions.Values
            .Where(p => !p.Death.IsDead && (ActiveDungeon == null || p.ZoneId != ActiveDungeonZoneId))
            .ToList();
        if (players.Count == 0) return;
        var player = players[_rng.Next(players.Count)];

        var candidates = Mobs.Values
            .Where(m => m.zoneId == "world" && m.entity.Id.StartsWith("creep_") && m.entity.IsAlive
                && !m.entity.IsBoss && !m.entity.IsStaticDummy
                && m.entity.CurrentHp >= m.entity.GetEffectiveStats().MaxHp * 0.999)
            .Select(m => (m.entity, d: double.Hypot(m.entity.X - player.Entity.X, m.entity.Z - player.Entity.Z)))
            .Where(c => c.d >= 12.0 && c.d <= 55.0)
            .ToList();
        if (candidates.Count == 0) { Godot.GD.Print("[ELITE] không có quái phù hợp quanh người chơi"); return; }
        var src = candidates[_rng.Next(candidates.Count)].entity;

        var sp = new VLKT.World.SpawnEntry
        {
            UnitId = src.UnitTypeId, Name = src.Name, Level = src.Level, FacingDeg = (float)src.FacingDeg,
            X = (float)((src.X + 1.5) * 64.0), Y = (float)(-(src.Z + 1.5) * 64.0)
        };
        var elite = BuildMobEntity($"elite_{src.UnitTypeId}_{_eliteSeq++}", sp, isPreplacedBoss: false);
        elite.Name = ElitePrefix + elite.Name;
        elite.IsElite = true;
        elite.BaseStats.MaxHp *= 8.0;
        elite.BaseStats.NgoaiCong *= 1.6;
        elite.BaseStats.NoiKich *= 1.6;
        elite.CurrentHp = elite.GetEffectiveStats().MaxHp;
        elite.RespawnSeconds = double.MaxValue; // không hồi sinh: chết là hết, lượt sau sinh con khác
        Mobs[elite.Id] = (elite, BuildMobAi(src.UnitTypeId), "world", 0.0);
        _eliteLife[elite.Id] = EliteLifetimeSeconds;
        Godot.GD.Print($"[ELITE] sinh {elite.Name} ({elite.Id}) HP={elite.CurrentHp:F0} cách người chơi {double.Hypot(elite.X - player.Entity.X, elite.Z - player.Entity.Z):F0} m");

        foreach (var p in players.Where(p => double.Hypot(p.Entity.X - elite.X, p.Entity.Z - elite.Z) <= 80.0))
            SendSystemMsgToPeer(p.PeerId, $"{elite.Name} vừa xuất hiện gần đây! Hạ nó trong 5 phút để nhận thưởng lớn.");
    }

    /// <summary>Thưởng thêm khi hạ quái Tinh Anh (gọi từ HandleMobKilled, trước phần thưởng thường).</summary>
    private void GrantEliteKillBonus(PlayerSession killer, CombatEntity mob)
    {
        if (!mob.Id.StartsWith("elite_")) return;
        long bonusExp = Math.Max(1200, (long)mob.ExpReward * 10);
        killer.Progression.AddExp(killer.Entity, bonusExp, out _);
        int silver = Math.Max(500, mob.Level * 200);
        killer.Inventory.Silver += silver;

        if (!string.IsNullOrEmpty(mob.DropTableId) && Content.DropTables.TryGetValue(mob.DropTableId, out var dt))
        {
            int k = 0;
            for (int i = 0; i < EliteExtraDropRolls; i++)
            {
                var roll = dt.RollDetailed(killer.Entity.GetEffectiveStats().MayMan, _rng, 1.5, 1.0, killer.Entity.ChuyenSinh);
                foreach (var (itemId, qty) in roll.Items)
                {
                    var itemDef = Content.Items.GetValueOrDefault(itemId);
                    var l = new GroundLoot
                    {
                        ZoneId = killer.ZoneId, ItemId = itemId, Quantity = qty,
                        DisplayName = itemDef?.Name ?? itemId,
                        Rarity = itemDef?.Rarity ?? ItemRarity.Green,
                        X = mob.X + Math.Cos(2.0 + k * 1.1) * 2.0,
                        Z = mob.Z + Math.Sin(2.0 + k * 1.1) * 2.0
                    };
                    GroundLoots[l.LootId] = l;
                    k++;
                }
            }
        }
        SendSystemMsgToPeer(killer.PeerId, $"Đã hạ {mob.Name}: +{bonusExp:N0} kinh nghiệm, +{silver:N0} Bạc và thêm vật phẩm rơi.");
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }
}
