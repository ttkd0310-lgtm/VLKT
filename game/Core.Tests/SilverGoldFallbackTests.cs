using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class SilverGoldFallbackTests
{
    [Theory]
    [InlineData(0, 999, 0, 999)]
    [InlineData(999, 1, 1, 0)]
    [InlineData(500, 2_750, 3, 250)]
    [InlineData(4_321, 0, 4, 321)] // bạc dồn từ file lưu cũ
    public void AddSilverConvertsEveryThousandToGold(long silver, long amount, long gold, long rest)
    {
        var inv = new Inventory { Silver = silver, Gold = 0 };
        inv.AddSilver(amount);
        Assert.Equal(gold, inv.Gold);
        Assert.Equal(rest, inv.Silver);
    }

    [Fact]
    public void SpendsSilverOnlyWhenEnough()
    {
        var inv = new Inventory { Silver = 500, Gold = 3 };
        Assert.True(inv.TrySpendSilver(200));
        Assert.Equal(300, inv.Silver);
        Assert.Equal(3, inv.Gold);
    }

    [Fact]
    public void BreaksMinimumGoldWhenSilverShort()
    {
        var inv = new Inventory { Silver = 300, Gold = 5 };
        Assert.True(inv.TrySpendSilver(1500)); // thiếu 1200 bạc → đổi 2 vàng
        Assert.Equal(3, inv.Gold);
        Assert.Equal(800, inv.Silver);
    }

    [Fact]
    public void FailsWithoutChangesWhenTotalTooLow()
    {
        var inv = new Inventory { Silver = 300, Gold = 1 };
        Assert.False(inv.TrySpendSilver(1301));
        Assert.Equal(300, inv.Silver);
        Assert.Equal(1, inv.Gold);
    }

    [Fact]
    public void ReservedGoldIsNotUsedForSilver()
    {
        var inv = new Inventory { Silver = 0, Gold = 2 };
        Assert.True(inv.CanAffordSilver(1000, reserveGold: 1));
        Assert.False(inv.CanAffordSilver(1001, reserveGold: 1));
    }

    [Fact]
    public void EnhanceUsesGoldWhenSilverShort()
    {
        var inv = new Inventory { Silver = 0, Gold = 1 };
        inv.AddItem("x", 1, stackable: false);
        Assert.True(inv.TryEnhance(inv.Bag[0].InstanceId, 200, out _));
        Assert.Equal(0, inv.Gold);
        Assert.Equal(800, inv.Silver);
    }
}
