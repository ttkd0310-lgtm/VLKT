using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Thi Phù mua ở Vưu Dung phải gọi ra được đúng loại thi thể (map gốc: vật phẩm 65..70 → AO[1..6]).</summary>
public class ThiPhuShopTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static CuongThiType? TypeOf(string itemId)
        => Db.Sandbox!.Links.SingleOrDefault(l => l.RuntimeId == itemId) is { } link ? CuongThiData.ByThiPhuItem(link.ItemId) : null;

    [Theory]
    [InlineData(109, 1, "Độc Vĩ Hạt")]
    [InlineData(110, 2, "Cá Sấu Chúa")]
    [InlineData(111, 3, "Hoàng Hổ Vương")]
    [InlineData(112, 4, "Thực Nhân Thảo")]
    [InlineData(113, 5, "Mị Ảnh Hồ Ly")]
    [InlineData(114, 6, "Độc Giác Băng Thú")]
    public void ShopSellsUsableCharm(int slotId, int tier, string name)
    {
        var slot = Db.NpcCatalog.GetShopSlot(slotId)!;
        Assert.EndsWith(name, slot.Title);
        var type = TypeOf(slot.OutputItemId);
        Assert.NotNull(type);
        Assert.Equal(tier, type!.Tier);
        Assert.EndsWith(name, type.Name);
    }

    [Fact]
    public void CharmsBoughtEarlierAreConverted_OthersUntouched()
    {
        var inv = new Inventory();
        inv.AddItem("orig_109_thi_phu_doc_vi_hat", 3);
        inv.AddItem("orig_114_thi_phu_doc_giac_bang_thu", 1);
        inv.AddItem("pot_mp_1", 2);
        Assert.Equal(4, Db.Sandbox!.RestoreShopThiPhu(inv));
        Assert.Equal(3, inv.CountOf("map_item_65"));
        Assert.Equal(1, inv.CountOf("map_item_70"));
        Assert.Equal(2, inv.CountOf("pot_mp_1"));
        Assert.Equal(0, Db.Sandbox!.RestoreShopThiPhu(inv));
    }

    [Fact]
    public void EverySealedBossCharmIsAnItemThatRaisesTheSameTier()
    {
        foreach (var seal in CuongThiData.SealTiers)
        {
            var type = CuongThiData.ByTier(seal.Tier)!;
            var link = Db.Sandbox!.Links.Single(l => l.ItemId == type.ThiPhuItem);
            Assert.True(Db.Items.ContainsKey(link.RuntimeId!), seal.Unit);
            Assert.Equal(seal.Tier, TypeOf(link.RuntimeId!)!.Tier);
        }
    }
}
