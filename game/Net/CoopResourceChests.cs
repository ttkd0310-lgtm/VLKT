using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    private double _nextChests = ResourceChests.Period;

    private bool CanSeeLoot(PlayerSession player, GroundLoot loot)
    {
        if (loot.OwnerPeerId != 0 && loot.OwnerPeerId != player.PeerId) return false;
        if (loot.Discovery is { } spot) return CanSeeDiscovery(player, spot);
        if (loot.Vein is { } vein) return player.ZoneId != ActiveDungeonZoneId && double.Hypot(vein.X - player.Entity.X, vein.Z - player.Entity.Z) <= SpiritVeinRules.SightMeters;
        if (loot.RoadEventId > 0) return player.ZoneId != ActiveDungeonZoneId && double.Hypot(loot.X - player.Entity.X, loot.Z - player.Entity.Z) <= SnapshotRadiusMeters;
        return loot.IsResourceChest || loot.IsGatherNode
            ? player.ZoneId != ActiveDungeonZoneId : ZoneSpace.Same(player.ZoneId, loot.ZoneId);
    }

    private void TickChestWave(double delta)
    {
        _nextChests -= delta;
        if (_nextChests > 0) return;
        _nextChests += ResourceChests.Period;
        var wave = ResourceChests.Wave(_rng).ToArray();
        foreach (var spot in wave)
        {
            var (cx, cz) = WorldLayout.Map(spot.X, spot.Z);
            var chest = new GroundLoot {
                LootId = Guid.NewGuid().ToString("N"), IsResourceChest = true, ZoneId = "world",
                DisplayName = "Rương Tài Nguyên", X = cx, Z = cz,
                DespawnTimer = ResourceChests.Lifetime
            };
            GroundLoots.Add(chest.LootId,chest);
        }
        string regions = string.Join(", ",wave.Select(x=>x.Region).Distinct());
        GD.Print($"[Sandbox] Resource chests: {wave.Length} at {regions}");
        foreach (long peer in Sessions.Keys)
            SendSystemMsgToPeer(peer,$"Rương Tài Nguyên xuất hiện ở {regions}.");
    }

    private void BeginChest(PlayerSession player, GroundLoot chest)
    {
        player.HasMoveOrder = false;
        player.MoveWaypoints.Clear();
        player.AutoAttackTargetMobId = "";
        player.OpeningChest = chest.LootId;
        player.ChestSeconds = player.ChestTotal = ResourceChests.Seconds(player.Progression);
        player.ChestLabel = "Mở Rương Tài Nguyên";
        SendSystemMsgToPeer(player.PeerId,$"Đang mở Rương Tài Nguyên ({player.ChestSeconds:0.#} giây).");
    }

    private bool TickChest(PlayerSession player,double delta)
    {
        if (player.OpeningChest == null) return false;
        if (!GroundLoots.TryGetValue(player.OpeningChest,out var chest) || !(chest.IsResourceChest || chest.IsGatherNode || chest.Discovery != null) ||
            chest.DespawnTimer <= delta || !CanSeeLoot(player,chest) || !player.Entity.IsAlive ||
            !(double.Hypot(chest.X-player.Entity.X,chest.Z-player.Entity.Z) <= 6))
        {
            EndWork(player);
            SendSystemMsgToPeer(player.PeerId,chest?.IsGatherNode == true ? "Đã dừng thu thập." : chest?.Discovery != null ? "Đã dừng khám phá." : "Đã dừng mở Rương Tài Nguyên.");
            return false;
        }
        player.ChestSeconds -= delta;
        if (player.ChestSeconds > 1e-8) return true;
        EndWork(player);
        if (chest.Discovery is { } spot) { ClaimDiscovery(player, spot); return false; }
        if (chest.IsGatherNode)
        {
            if (FinishGather(player,chest)) BeginGather(player,chest,announce:false);
            return player.OpeningChest != null;
        }
        if (ResourceChests.TryReward(player.Progression,_rng,out var message))
        {
            GroundLoots.Remove(chest.LootId);
            GD.Print($"[Sandbox] Resource chest claimed by peer {player.PeerId}");
            PushAllPlayerStates();
            OnPlayerStateChanged?.Invoke();
        }
        SendSystemMsgToPeer(player.PeerId,message);
        return false;
    }

    /// <summary>Kết thúc việc đang làm và thôi động tác thu thập (nếu còn đang diễn).</summary>
    private static void EndWork(PlayerSession player)
    {
        player.OpeningChest = null;
        var e = player.Entity;
        if (e.IsAlive && GatherNodes.IsWorkAnimState(e.AnimState))
        {
            e.AnimState = "Stand";
            e.ActionLockTimer = 0;
        }
    }
}
