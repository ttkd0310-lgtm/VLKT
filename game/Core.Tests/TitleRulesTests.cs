using Xunit;
namespace VLKT.Core.Tests;

public class TitleRulesTests
{
    [Fact]
    public void FortyEightTitlesWithJassNames()
    {
        Assert.Equal(48, TitleRules.All.Count);
        Assert.Equal("Sồ Phượng Linh Vũ", TitleRules.Get(1).Name);
        Assert.Equal("Hạ Vũ", TitleRules.Get(32).Name);
        Assert.Equal("Long Hành Cửu Thiên", TitleRules.Get(48).Name);
        Assert.Equal(9, TitleRules.Get(41).Need);
    }

    [Fact]
    public void KyYeuTitleNeedsClaimThenGivesHpMpPct()
    {
        var p = new ProgressionState();
        Assert.False(TitleRules.Eligible(p, 32));
        TitleRules.Activate(p, 32);
        Assert.Empty(p.Titles);
        p.Repeatable.KyYeuClaimed = true;
        Assert.Contains("Hạ Vũ", TitleRules.Activate(p, 32));
        var mods = p.GetProgressionModifiers();
        Assert.Contains(mods, m => m.Stat == StatKey.MaxHpPct && m.Value == .1 && m.Source == "danh_hieu");
        Assert.Contains(mods, m => m.Stat == StatKey.MaxMpPct && m.Value == .1 && m.Source == "danh_hieu");
    }

    [Fact]
    public void ChuyenSinhAndMilitaryTitlesFollowThresholds()
    {
        var p = new ProgressionState { ChuyenSinh = 3 };
        Assert.True(TitleRules.Eligible(p, 3));
        Assert.False(TitleRules.Eligible(p, 4));
        TitleRules.Activate(p, 1); TitleRules.Activate(p, 2);
        var m = TitleRules.Modifiers(p);
        Assert.Equal(.06, m.Where(x => x.Stat == StatKey.TangStNgoaiPct).Sum(x => x.Value), 9);
        p.AddPoint("cong_trang", 150000); // quân hàm 4 (Tướng Quân)
        Assert.True(TitleRules.Eligible(p, 20));
        Assert.False(TitleRules.Eligible(p, 21));
        TitleRules.Activate(p, 20);
        Assert.Contains(TitleRules.Modifiers(p), x => x.Stat == StatKey.BaoKichPct && x.Value == .1);
    }

    [Fact]
    public void HoatBatMilestonesAndCounters()
    {
        var p = new ProgressionState();
        p.AddPoint("hoat_bat", 17999);
        Assert.Equal(2, TitleRules.HoatBatMoc(p));
        Assert.True(TitleRules.Eligible(p, 24));
        Assert.False(TitleRules.Eligible(p, 25));
        p.DungeonClears = 99;
        Assert.False(TitleRules.Eligible(p, 30));
        p.DungeonClears = 100;
        TitleRules.Activate(p, 30);
        Assert.Contains(TitleRules.Modifiers(p), x => x.Stat == StatKey.DodgeCapBonus && x.Value == 3);
        Assert.Equal(379, LichDuyetRules.Score(p));  // 179 điểm hoạt bát + 200 điểm phụ bản: cấp 4
        Assert.True(TitleRules.Eligible(p, 33));
        Assert.False(TitleRules.Eligible(p, 34));    // cần cấp 5
    }

    [Fact]
    public void DaTauTitleRefundsTenPercentAndDisplayToggles()
    {
        var p = new ProgressionState();
        p.Repeatable.DaTauMilestone = 12;
        Assert.Equal(1000, TitleRules.ApplyRefund(p, 1000));
        TitleRules.Activate(p, 29);
        Assert.Equal(900, TitleRules.ApplyRefund(p, 1000));
        Assert.Equal(13, TitleRules.ApplyRefund(p, 15)); // R2I làm tròn xuống
        TitleRules.Display(p, 29);
        Assert.Equal(29, p.DisplayTitle);
        Assert.Equal("Có Tiền Mới Vui", p.ActiveTitle);
        Assert.Contains("Tắt", TitleRules.Display(p, 29));
        Assert.Equal(0, p.DisplayTitle);
    }
}
