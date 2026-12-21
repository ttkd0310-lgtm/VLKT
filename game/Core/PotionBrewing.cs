namespace VLKT.Core;

public sealed partial record SandboxData
{
    // z_w uses adjacent herbs. The last two recipes share the same pair.
    public static (int First, int Cost) BrewCost(int tier) => tier switch
    {
        >= 1 and <= 9 => (tier, 4),
        10 => (9, 6),
        _ => throw new ArgumentOutOfRangeException(nameof(tier))
    };

    /// <summary>Tên nguyên liệu kỹ năng sống "skill:tier" (thảo dược lấy từ ô shop 684..693 như bảng chế thuốc).</summary>
    public string MaterialName(string skill, int tier)
    {
        if (MaterialNames.TryGetValue($"{skill}:{tier}", out var name)) return name;
        if (skill == "KjFc" && Npc.ShopSlots.TryGetValue((683 + tier).ToString(), out var slot)) return slot.Title;
        return $"nguyên liệu cấp {tier}";
    }

    public PotionRule BrewOutput(bool hp, int tier) => Potions.Where(x => x.Hp == hp).ElementAt(tier - 1);

    public bool TryBrew(ProgressionState state, Inventory inv, bool hp, int tier, out string message)
    {
        if (tier is < 1 or > 10) { message = "Cấp thuốc không hợp lệ."; return false; }
        var (first, cost) = BrewCost(tier);
        string a = $"KjFc:{first}", b = $"KjFc:{first+1}";
        var stock = state.CraftResources;
        if (stock.GetValueOrDefault(a) < cost || stock.GetValueOrDefault(b) < cost)
        {
            message = $"Cần {cost} {Npc.ShopSlots[(683+first).ToString()].Title} và {cost} {Npc.ShopSlots[(684+first).ToString()].Title}.";
            return false;
        }
        var potion = BrewOutput(hp, tier);
        const int batch = 20;
        var stack = inv.Bag.FirstOrDefault(x => x.ItemId == potion.Id && x.EnhanceLevel == 0 && x.SocketedGems.Count == 0);
        if (stack?.Quantity > int.MaxValue - batch || !inv.AddItem(potion.Id, batch))
        {
            message = "Chồng thuốc vượt giới hạn số lượng.";
            return false;
        }
        stock[a] -= cost;
        stock[b] -= cost;
        message = $"Đã chế tạo {potion.Name} x{batch}.";
        return true;
    }
}
