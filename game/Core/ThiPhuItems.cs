namespace VLKT.Core;

/// <summary>
/// Thi Phù bán ở Vưu Dung (ô 109..114) phải là đúng vật phẩm 65..70 của map gốc: chỉ id đó gọi ra được thi thể (zpD loại 3).
/// Bản xuất cửa hàng đặt cho chúng id "orig_109_..." riêng vì tên thiếu ngoặc vuông.
/// </summary>
public sealed partial record SandboxData
{
    private const int FirstThiPhuSlot = 109, FirstThiPhuItem = 65, ThiPhuSlotCount = 6;

    private Dictionary<string, string> _shopThiPhu = new();

    private void LinkShopThiPhu(ContentDatabase db)
    {
        var map = new Dictionary<string, string>();
        for (int i = 0; i < ThiPhuSlotCount; i++)
        {
            string? real = Links.FirstOrDefault(l => l.ItemId == FirstThiPhuItem + i)?.RuntimeId;
            if (Npc.GetShopSlot(FirstThiPhuSlot + i) is not { } slot || real == null || !db.Items.ContainsKey(real))
                throw new InvalidDataException($"Invalid corpse charm slot {FirstThiPhuSlot + i}");
            if (slot.OutputItemId != real) map[slot.OutputItemId] = real;
            slot.OutputItemId = real;
        }
        _shopThiPhu = map;
    }

    /// <summary>Đổi Thi Phù mua từ trước (id cửa hàng cũ, bấm dùng không có tác dụng) sang vật phẩm thật; trả số phù đã đổi.</summary>
    public int RestoreShopThiPhu(Inventory inventory)
    {
        int converted = 0;
        foreach (var old in inventory.Bag.Where(i => _shopThiPhu.ContainsKey(i.ItemId)).ToList())
        {
            old.ItemId = _shopThiPhu[old.ItemId];
            converted += old.Quantity;
        }
        return converted;
    }
}
