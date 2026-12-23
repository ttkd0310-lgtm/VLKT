namespace VLKT.Core;

/// <summary>
/// Chọn bình cho ô thuốc 1 (sinh lực) và 2 (nội lực): loại người chơi đã chọn nếu còn và đủ cấp,
/// không thì loại mạnh nhất trong hành trang mà nhân vật dùng được.
/// </summary>
public static class PotionSlotRules
{
    /// <summary>Các loại bình đang có trong hành trang, mạnh nhất trước.</summary>
    public static List<PotionRule> Owned(Inventory inventory, IReadOnlyDictionary<string, ItemDefinition> items, bool hp) =>
        inventory.Bag.Where(i => i.Quantity > 0)
            .Select(i => items.GetValueOrDefault(i.ItemId)?.Potion)
            .OfType<PotionRule>().Where(p => p.Hp == hp).Distinct()
            .OrderByDescending(p => p.Amount).ToList();

    public static bool CanUse(CombatEntity owner, PotionRule rule) => owner.Level >= rule.Level && owner.ChuyenSinh >= rule.Cs;

    /// <param name="chosenId">Mã bình người chơi đã chọn cho ô; rỗng = tự động.</param>
    public static PotionRule? Pick(CombatEntity owner, Inventory inventory, IReadOnlyDictionary<string, ItemDefinition> items, bool hp, string chosenId)
    {
        var usable = Owned(inventory, items, hp).Where(p => CanUse(owner, p)).ToList();
        return usable.FirstOrDefault(p => p.Id == chosenId) ?? usable.FirstOrDefault();
    }
}
