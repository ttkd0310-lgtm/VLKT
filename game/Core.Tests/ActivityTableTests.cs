using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class ActivityTableTests
{
    [Theory]
    [InlineData(ActivityTable.TangKiem, 1500, 540)]
    [InlineData(ActivityTable.ThaiHu, 1200, 540)]
    [InlineData(ActivityTable.SatThuDuong, 1800, 600)]
    [InlineData(ActivityTable.LuongSonBac, 2700, 1200)]
    [InlineData(ActivityTable.TanLang, 1681, 1620)]
    [InlineData(ActivityTable.TanLangLangChu, 957, 666)]
    [InlineData(ActivityTable.QuyMon, 1084, 300)]
    [InlineData(ActivityTable.CaoThu, 1063, 600)]
    [InlineData(ActivityTable.LongMonYen, 1860, 1080)]
    [InlineData(ActivityTable.TaiNguyen, 915, 420)]
    public void Slot_opens_after_one_period_and_stays_open_for_its_active_time(int slot, int period, int active)
    {
        Assert.Equal((period, false), ActivityTable.Remaining(slot, 0));
        Assert.Equal((1d, false), ActivityTable.Remaining(slot, period - 1));
        Assert.Equal((active, true), ActivityTable.Remaining(slot, period));
        Assert.Equal((period - active, false), ActivityTable.Remaining(slot, period + active));
        Assert.Equal((active, true), ActivityTable.Remaining(slot, 2 * period));
    }
}
