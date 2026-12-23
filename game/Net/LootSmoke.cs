#if DEBUG
using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Thử đồ rơi riêng và độ khó co-op qua mạng thật: một tiến trình "loot-smoke server" và hai tiến trình "loot-smoke client".
/// Mỗi bước in một dòng [LootSmoke]; mã thoát 0 là đạt.
/// </summary>
public partial class CoopNetworkManager
{
    private const int LootSmokePlayers = 2;

    internal void RunLootSmoke(bool host)
    {
        SaveRootDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vlkt-loot-" + Guid.NewGuid().ToString("N"));
        GetTree().CreateTimer(host ? 30 : 28).Timeout += () => { GD.Print("[LootSmoke] TIMEOUT"); GetTree().Quit(2); };
        if (host) RunLootSmokeHost();
        else RunLootSmokeClient();
    }

    private void RunLootSmokeHost()
    {
        if (HostRoom() != Error.Ok) { GetTree().Quit(3); return; }
        GD.Print("[LootSmoke] listening");
        After(0.25, WaitForPlayers);
        void WaitForPlayers()
        {
            var players = Sessions.Values.Where(p => p.PlayerId.StartsWith("loot_probe")).ToList();
            if (players.Count < LootSmokePlayers) { After(0.25, WaitForPlayers); return; }
            var boss = Mobs.Values.Where(m => m.zoneId == "world" && m.entity.IsBoss && m.entity.IsAlive
                    && Content.DropTables.TryGetValue(m.entity.DropTableId, out var t) && t.Entries.Any(e => e.Guaranteed || e.BaseChance > 0))
                .Select(m => m.entity).First();
            double soloHp = boss.GetEffectiveStats().MaxHp;
            foreach (var p in players)
            {
                p.Entity.Invulnerable = true;
                p.Entity.Level = 150;
                p.Entity.ChuyenSinh = 10;
                p.ZoneId = "bien_kinh";
                p.Entity.X = boss.X + 3;
                p.Entity.Z = boss.Z;
            }
            After(0.5, () =>
            {
                Expect("boss HP x1.6", boss.PartySize == 2 && Math.Abs(boss.GetEffectiveStats().MaxHp / soloHp - 1.6) < 1e-6);
                for (int i = 0; i < 20; i++) HandleMobKilled(players[0], boss);
                ExpectDifferentLoot("world boss", players);
                // Chỉ để lại đồ của một lần hạ có món trùng (món, chỗ) giữa hai người: máy khách sẽ báo lỗi nếu thấy bản của người kia.
                bool shared = false;
                for (int i = 0; i < 500 && !shared; i++)
                {
                    GroundLoots.Clear();
                    HandleMobKilled(players[0], boss);
                    shared = GroundLoots.Values.Where(l => l.OwnerPeerId != 0).GroupBy(l => (l.ItemId, l.X, l.Z)).Any(g => g.Count() == players.Count);
                }
                Expect("one kill gives both players a copy at the same spot", shared);
                boss.CurrentHp = 0;
                foreach (var p in players) _lootSmokeItems[p.PeerId] = GroundLoots.Values.Where(l => l.OwnerPeerId == p.PeerId).Select(l => l.ItemId).ToHashSet();
                After(4, () => StartDungeon(players));
            });
        }

        void StartDungeon(System.Collections.Generic.List<PlayerSession> players)
        {
            Expect("one copy picked up by each client", players.All(p => p.Inventory.Bag.Any(i => _lootSmokeItems[p.PeerId].Contains(i.ItemId))));
            GroundLoots.Clear();
            var at = players[0].Entity;
            var bossProbe = new CombatEntity { Id = "loot_probe_boss", UnitTypeId = "n0E7", IsBoss = true, X = at.X, Z = at.Z };
            for (int i = 0; i < 20; i++) ApplyWorldBossReward(players[0], bossProbe, BoPhiYenRules.Reward(5, _rng), () => BoPhiYenRules.Reward(5, _rng));
            ExpectDifferentLoot("Bo Phi Yen", players);
            GroundLoots.Clear();
            // Quái thường vẫn tung một lần cho cả nhóm.
            var creepProbe = new CombatEntity { Id = "loot_probe_creep", UnitTypeId = "n05W", DropTableId = "drop_tk_boss_5", X = at.X, Z = at.Z };
            for (int i = 0; i < 20; i++) HandleMobKilled(players[0], creepProbe);
            ExpectSameLoot("creep", players);
            GroundLoots.Clear();
            GD.Print("[LootSmoke] " + ActionStartDungeon(players[0].PeerId, "tang_kiem"));
            After(1, () =>
            {
                var mobs = Mobs.Values.Where(m => m.entity.Id.StartsWith("dg_mob_") && m.entity.IsAlive).Select(m => m.entity).ToList();
                Expect($"dungeon mobs scaled ({mobs.Count})", mobs.Count > 0 && mobs.All(m => m.PartySize == 2));
                for (int i = 0; i < 100 && ActiveDungeon is { WaitingForNextStage: false }; i++)
                {
                    foreach (var respawn in _dgPendingRespawns.ToList())
                        SpawnSingleDungeonMob(ActiveDungeonZoneId, ActiveDungeon.CurrentStage!, respawn.unitId, respawn.cx, respawn.cz, respawn.spread, respawn.dropId, "dg_mob_");
                    _dgPendingRespawns.Clear();
                    ClearDungeonMobsForTest(players[0]);
                }
                Expect("stage cleared", ActiveDungeon is { WaitingForNextStage: true });
                ExpectOwnRolls(players);
                if (_lootSmokeFailed) return;
                GD.Print("[LootSmoke] HOST PASS");
                After(1, () => GetTree().Quit(0));
            });
        }
    }

    private readonly System.Collections.Generic.Dictionary<long, System.Collections.Generic.HashSet<string>> _lootSmokeItems = new();
    private bool _lootSmokeFailed;

    private void ExpectSameLoot(string label, System.Collections.Generic.List<PlayerSession> players)
    {
        var piles = LootPiles(players);
        Expect($"{label} loot is identical per player", piles[0].Length > 0 && piles.Distinct().Count() == 1);
    }

    private void ExpectDifferentLoot(string label, System.Collections.Generic.List<PlayerSession> players)
    {
        var piles = LootPiles(players);
        foreach (var pile in piles) GD.Print($"[LootSmoke] {label} loot: {pile[..Math.Min(160, pile.Length)]}");
        Expect($"{label} loot is rolled per player", piles.All(p => p.Length > 0) && piles.Distinct().Count() == piles.Count);
    }

    private System.Collections.Generic.List<string> LootPiles(System.Collections.Generic.List<PlayerSession> players) =>
        players.Select(p => string.Join(",", GroundLoots.Values.Where(l => l.OwnerPeerId == p.PeerId)
            .Select(l => $"{l.ItemId}x{l.Quantity}").Order())).ToList();

    /// <summary>Trong phụ bản mỗi người có lượt tung riêng: cùng số món, nhưng món chọn từ bảng 16 vũ khí phải khác nhau.</summary>
    private void ExpectOwnRolls(System.Collections.Generic.List<PlayerSession> players)
    {
        Expect("dungeon loot for every player", players.All(p => GroundLoots.Values.Any(l => l.OwnerPeerId == p.PeerId)));
        GroundLoots.Clear();
        const int kills = 20;
        var pool = Content.DropTables["drop_tk_boss_5"].Entries.Single(e => e.PoolItemIds is { Count: > 1 }).PoolItemIds!;
        // Mã dg_chest_ để đi đúng nhánh rơi đồ mà không tính vào tiến độ ải.
        var probe = new CombatEntity { Id = "dg_chest_probe", UnitTypeId = "n05W", DropTableId = "drop_tk_boss_5", X = players[0].Entity.X, Z = players[0].Entity.Z };
        for (int i = 0; i < kills; i++) HandleMobKilled(players[0], probe);
        var rolls = players.Select(p => GroundLoots.Values.Where(l => l.OwnerPeerId == p.PeerId && pool.Contains(l.ItemId))
            .Select(l => l.ItemId).ToList()).ToList();
        foreach (var r in rolls) GD.Print($"[LootSmoke] dungeon roll: {string.Join(",", r.Take(4))}...");
        Expect("each player rolls the same number of drops", rolls.All(r => r.Count == kills));
        Expect("dungeon rolls differ per player", rolls.Select(r => string.Join(",", r.Order())).Distinct().Count() == rolls.Count);
    }

    private void RunLootSmokeClient()
    {
        string probe = "loot_probe_" + Guid.NewGuid().ToString("N")[..6];
        bool requested = false;
        string picked = "";
        OnStateSnapshotReceived += payload =>
        {
            var rows = payload.Split(';').Where(r => r.StartsWith("L|") && !r.EndsWith("|I06W") && !r.Contains("|gather")).Select(r => r.Split('|')).ToList();
            var mine = rows.Where(r => Content.Items.ContainsKey(r[^1])).ToList();
            if (!requested && mine.Count > 0)
            {
                requested = true;
                picked = mine[0][^1];
                // Trùng (món, chỗ) nghĩa là thấy cả bản của người khác.
                Expect("sees only own copies", mine.GroupBy(r => (r[^1], r[4], r[5])).All(g => g.Count() == 1));
                SendPickupLoot(mine[0][1]);
            }
            if (picked != "" && LocalSession?.Inventory.Bag.Any(i => i.ItemId == picked) == true)
            {
                GD.Print($"[LootSmoke] CLIENT PASS picked {picked}");
                picked = "";
            }
        };
        Multiplayer.ServerDisconnected += () => GetTree().Quit(0);
        Multiplayer.ConnectedToServer += () => SendJoinHandshake(probe, "Khach", "con_lon", Content.Sects["con_lon"].Branches[0].Id, true);
        if (JoinRoom("127.0.0.1") != Error.Ok) GetTree().Quit(3);
    }

    private void After(double seconds, Action action) => GetTree().CreateTimer(seconds).Timeout += action;

    private void Expect(string what, bool ok)
    {
        GD.Print($"[LootSmoke] {(ok ? "ok" : "FAIL")}: {what}");
        if (ok) return;
        _lootSmokeFailed = true;
        GetTree().Quit(4);
    }
}
#endif
