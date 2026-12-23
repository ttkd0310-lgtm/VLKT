using System;
using System.Collections.Generic;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class YenTiecBangHoiTests
{
    [Fact]
    public void SetupNeedsThreeToolsAndOneFeast()
    {
        var bag = new Dictionary<int, int> { [1] = 1, [2] = 1 };
        Assert.Equal("Cần Bàn Tiệc, Bộ Nấu Bếp và Bộ Đồ Ăn trong Túi Dụng Cụ để thiết lập yến tiệc bang hội!", YenTiecRules.TrySetup(bag, false));
        bag[3] = 2;
        Assert.Equal("Yến tiệc vẫn đang được mở!", YenTiecRules.TrySetup(bag, true));
        Assert.Null(YenTiecRules.TrySetup(bag, false));
        Assert.Equal((0, 0, 1), (bag[1], bag[2], bag[3]));
    }

    [Fact]
    public void TablePositionsCircleLa()
    {
        var (x, y) = YenTiecRules.TablePosition(3); // 180°
        Assert.Equal(-22112 - 300, x, 6);
        Assert.Equal(-28192, y, 6);
    }

    [Fact]
    public void TickRewardFollowsYwtc7()
    {
        var f = new YenTiecFeast { DishCount = 2, Bonus = .3 };
        var r = YenTiecRules.TickReward(f, 4, 0.25);
        Assert.Equal((long)(19 * 1000 * 1.3 * 1.25), r.Exp);
        Assert.Equal((long)(1400 * 1.3), r.ChanKhi);
        Assert.Equal(65, r.CongHien);
    }

    [Fact]
    public void OfferPrefersToolBagThenInventoryInDishOrder()
    {
        var f = new YenTiecFeast();
        var bag = new Dictionary<int, int> { [5] = 1 };
        var taken = new List<int>();
        Assert.Equal("Bạn đã dâng lên Lợn Cắp Nách, số món ăn đã dâng: 1", YenTiecRules.Offer(f, bag, i => { taken.Add(i); return false; }));
        Assert.Equal(new[] { 185 }, taken);
        Assert.Equal("Bạn đã dâng lên Minh Mạng Chi Tửu, số món ăn đã dâng: 2", YenTiecRules.Offer(f, bag, i => i == 185));
        Assert.Equal(4, YenTiecRules.EndReward(new YenTiecFeast { DishCount = 3 }, new Random(1)).GuildTokens);
        Assert.Equal(0, YenTiecRules.EndReward(new YenTiecFeast(), new Random(1)).GuildTokens);
    }

    [Fact]
    public void ExchangeCosts() =>
        Assert.Equal(new[] { (10, true, 105, 111), (40, true, 112, 118), (2, false, 193, 193) },
            new[] { YenTiecRules.Exchange(1), YenTiecRules.Exchange(2), YenTiecRules.Exchange(3) });
}
