using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Điểm thu thập kỹ năng sống ngoài dã ngoại: luôn có mặt, lấy xong không mất (xem GatherNodes).</summary>
public partial class CoopNetworkManager
{
    private readonly Dictionary<string, GatherNodes.Node> _gatherNodes = new();

    private void EnsureGatherNodes()
    {
        if (_gatherNodes.Count > 0 && GroundLoots.ContainsKey(_gatherNodes.Keys.First())) return;
        if (Pathing == null && _hostSimTime < 5) return; // chờ bản đồ đi lại để đặt điểm vào chỗ tới được
        _gatherNodes.Clear();
        var pathing = Pathing;
        foreach (var node in GatherNodes.Layout(pathing == null ? null : (x, z) => pathing.IsWalkable(x, z)))
        {
            _gatherNodes[node.Id] = node;
            var r = node.Region;
            GroundLoots[node.Id] = new GroundLoot
            {
                LootId = node.Id, GatherNodeId = node.Id, ZoneId = "world",
                ItemId = r.Skill.NodeItemId, DisplayName = $"{r.Skill.NodeName} cấp {r.Tier}",
                Rarity = r.Tier switch { <= 3 => ItemRarity.Common, <= 6 => ItemRarity.Green, <= 8 => ItemRarity.Blue, _ => ItemRarity.Purple },
                X = node.X, Z = node.Z, DespawnTimer = double.PositiveInfinity
            };
        }
    }

    /// <summary>
    /// Bắt đầu thu thập. <paramref name="announce"/> = false khi tự thu thập lần kế (không lặp tin nhắn):
    /// xong một lần, nhân vật cứ thế lấy tiếp tới khi có lệnh khác (đi, đánh, nhặt, dùng chiêu) hoặc không lấy được nữa.
    /// </summary>
    private void BeginGather(PlayerSession player, GroundLoot loot, bool announce = true)
    {
        if (!_gatherNodes.TryGetValue(loot.LootId, out var node)) return;
        if (!GatherNodes.CanGather(player.Progression, node.Region, out var why))
        {
            OnAudioEvent?.Invoke("error");
            SendSystemMsgToPeer(player.PeerId, why);
            return;
        }
        player.HasMoveOrder = false;
        player.MoveWaypoints.Clear();
        player.AutoAttackTargetMobId = "";
        player.OpeningChest = loot.LootId;
        player.ChestSeconds = player.ChestTotal = GatherNodes.Seconds(player.Progression);
        player.ChestLabel = GatherNodes.WorkLabel(node.Region.Skill);
        player.Entity.FaceTowards(loot.X, loot.Z);
        player.Entity.TriggerAction(GatherNodes.WorkAnimState(node.Region.Skill), player.ChestTotal + 0.5);
        if (announce) SendSystemMsgToPeer(player.PeerId, "Bắt đầu thu thập nguyên liệu!");
    }

    /// <summary>Đang thu thập thì lệnh mới ngắt việc thu thập; mở rương thì vẫn chặn lệnh như trước.</summary>
    private bool BusyWithWork(PlayerSession player)
    {
        if (player.OpeningChest == null) return false;
        if (!_gatherNodes.ContainsKey(player.OpeningChest)) return true;
        EndWork(player);
        SendSystemMsgToPeer(player.PeerId, "Đã dừng thu thập.");
        return false;
    }

    /// <returns>true nếu lấy được nguyên liệu (để tự thu thập lần kế).</returns>
    private bool FinishGather(PlayerSession player, GroundLoot loot)
    {
        if (!_gatherNodes.TryGetValue(loot.LootId, out var node)) return false;
        var r = node.Region;
        string name = Content.Sandbox?.MaterialName(r.Skill.Key, r.Tier) ?? $"nguyên liệu cấp {r.Tier}";
        if (GatherNodes.Gather(player.Progression, r, _rng, name, out var message))
        {
            OnAudioEvent?.Invoke("loot");
            PushAllPlayerStates();
            OnPlayerStateChanged?.Invoke();
            SendSystemMsgToPeer(player.PeerId, message);
            return true;
        }
        SendSystemMsgToPeer(player.PeerId, message);
        return false;
    }
}
