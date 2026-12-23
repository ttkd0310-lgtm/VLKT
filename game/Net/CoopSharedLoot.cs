using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Đồ rơi riêng từng người và độ khó theo số người tham gia (luật ở <see cref="CoopBalance"/>).</summary>
public partial class CoopNetworkManager
{
    private static bool IsDungeonMobId(string id) => id.StartsWith("dg_", StringComparison.Ordinal);

    /// <summary>Quái tăng sức theo số người: mọi quái phụ bản (trừ rương thưởng), boss và Tinh Anh ngoài bản đồ.</summary>
    private static bool ScalesWithParty(CombatEntity mob) =>
        !mob.IsStaticDummy && !mob.Id.StartsWith("dg_chest_", StringComparison.Ordinal)
        && (IsDungeonMobId(mob.Id) || mob.IsBoss || mob.IsElite);

    private void UpdatePartyScaling(CombatEntity mob)
    {
        if (!ScalesWithParty(mob))
        {
            CoopBalance.SetPartySize(mob, 1); // Tinh Anh hồi sinh lại thành quái thường
            return;
        }
        bool dungeon = IsDungeonMobId(mob.Id);
        int present = Sessions.Values.Count(p => dungeon
            ? p.ZoneId == ActiveDungeonZoneId
            : p.ZoneId != ActiveDungeonZoneId && InParticipationRange(p, mob));
        if (Math.Max(1, present) == mob.PartySize) return;
        bool damaged = mob.CurrentHp < mob.GetEffectiveStats().MaxHp * 0.999;
        CoopBalance.SetPartySize(mob, CoopBalance.ScalingPlayers(mob.PartySize, present, dungeon, damaged));
    }

    private static bool InParticipationRange(PlayerSession p, CombatEntity mob) =>
        double.Hypot(p.Entity.X - mob.X, p.Entity.Z - mob.Z) <= CoopBalance.ParticipationRange;

    /// <summary>
    /// Người được chia đồ: người hạ, cộng cả đội trong phụ bản hoặc người đứng gần quái ngoài bản đồ.
    /// Người vừa gục vẫn có phần.
    /// </summary>
    private List<PlayerSession> LootRecipients(PlayerSession killer, CombatEntity mob)
    {
        bool dungeon = IsDungeonMobId(mob.Id);
        return Sessions.Values.Where(p => p.PeerId == killer.PeerId || (dungeon
            ? p.ZoneId == ActiveDungeonZoneId
            : ZoneSpace.Same(p.ZoneId, killer.ZoneId) && InParticipationRange(p, mob))).ToList();
    }

    /// <summary>Đặt cho mỗi người một bản riêng của món đồ tại cùng chỗ; ai chỉ thấy và nhặt bản của người đó.</summary>
    private void DropForEach(IEnumerable<PlayerSession> recipients, string zoneId, string itemId, int quantity,
        double x, double z, DungeonInstance? dungeon = null)
    {
        var def = Content.Items.GetValueOrDefault(itemId);
        foreach (var p in recipients)
        {
            var loot = new GroundLoot
            {
                OwnerPeerId = p.PeerId,
                DungeonInstanceId = dungeon?.InstanceId,
                DungeonStage = dungeon?.CurrentStageIndex ?? -1,
                ZoneId = zoneId, ItemId = itemId, Quantity = quantity,
                DisplayName = def?.Name ?? itemId,
                Rarity = def?.Rarity ?? ItemRarity.Green,
                X = x, Z = z
            };
            GroundLoots[loot.LootId] = loot;
        }
    }

    /// <summary>Đồ của ải vừa xong mà người này chưa nhặt, để ghi vào bảng kết quả phụ bản.</summary>
    private static (string Text, Vector2 Target) UnclaimedDrops(IEnumerable<GroundLoot> loots, long peerId)
    {
        var mine = loots.Where(l => l.OwnerPeerId == 0 || l.OwnerPeerId == peerId).ToList();
        return (string.Join(", ", mine.Select(l => l.Quantity > 1 ? $"{l.DisplayName} ×{l.Quantity}" : l.DisplayName)),
            mine.Count == 0 ? default : new((float)mine[0].X, (float)mine[0].Z));
    }
}
