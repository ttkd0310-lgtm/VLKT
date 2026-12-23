using System.Collections.Generic;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    /// <summary>Host: đồ Dã Tẩu, bình máu, bình mana rơi ra thì vào thẳng túi người chơi gần nhất (trong tầm nhìn đồ rơi).</summary>
    private void TickAutoPickup()
    {
        List<string>? taken = null;
        foreach (var loot in GroundLoots.Values)
        {
            if (loot.IsResourceChest || loot.IsGatherNode || loot.Discovery != null || loot.Vein != null || loot.RoadEventId > 0 || loot.Silver > 0 || string.IsNullOrEmpty(loot.ItemId)) continue;
            if (!Content.Items.TryGetValue(loot.ItemId, out var def) || !AutoPickupRules.Applies(def, JassIndexOfItem(loot.ItemId))) continue;
            PlayerSession? best = null;
            double bestDist = AutoPickupRules.Range;
            foreach (var s in Sessions.Values)
            {
                if (s.Death.IsDead || !CanSeeLoot(s, loot)) continue;
                double d = double.Hypot(loot.X - s.Entity.X, loot.Z - s.Entity.Z);
                if (d <= bestDist) { best = s; bestDist = d; }
            }
            // Túi đầy: để lại trên đất, người chơi vẫn nhặt tay được.
            if (best == null || !best.Inventory.AddItem(loot.ItemId, loot.Quantity, stackable: true)) continue;
            (taken ??= new()).Add(loot.LootId);
            SendSystemMsgToPeer(best.PeerId, loot.Quantity > 1 ? $"Đã nhặt: {loot.DisplayName} x{loot.Quantity}" : $"Đã nhặt: {loot.DisplayName}");
        }
        if (taken == null) return;
        foreach (var id in taken) GroundLoots.Remove(id);
        OnAudioEvent?.Invoke("loot");
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }
}
