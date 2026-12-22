namespace VLKT.Core;

/// <summary>
/// Vật phẩm rơi tự vào túi người chơi gần nhất, không cần bấm nhặt:
/// đồ nhiệm vụ Dã Tẩu và bình hồi sinh lực / nội lực.
/// </summary>
public static class AutoPickupRules
{
    /// <summary>Khoảng cách tối đa (m) từ đồ rơi tới người nhận.</summary>
    public const double Range = 30.0;

    public static bool Applies(ItemDefinition def, int? jassIndex) =>
        def.Slot == EquipSlot.None
        && (IsHpMpPotion(def) || (jassIndex is int j && DaTauRules.IsQuestItem(j)));

    public static bool IsHpMpPotion(ItemDefinition def) =>
        def.Potion != null || def.RestoreHp > 0 || def.RestoreMp > 0;
}
