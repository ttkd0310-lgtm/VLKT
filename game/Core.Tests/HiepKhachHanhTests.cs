using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class HiepKhachHanhTests
{
    private static RepeatableQuestEnv Env() => new()
    {
        Prog = new ProgressionState(),
        Inv = new Inventory { Silver = 0, Gold = 0 },
        Hero = new CombatEntity { Id = "h", IsPlayer = true, Level = 90 },
        ResolveItem = i => $"it{i}",
    };

    [Theory]
    [InlineData(1, 5, 2)] [InlineData(9, 5, 2)] [InlineData(10, 9, 1)] [InlineData(19, 9, 1)] [InlineData(20, 1, 3)] [InlineData(39, 1, 3)]
    public void Task_caps_and_points_follow_qi82t(int fg, int max, int pts)
    {
        var st = new HiepKhachHanhState();
        for (int i = 0; i < max + 3; i++) HiepKhachHanhRules.Record(st, fg);
        Assert.Equal(max, st.Tasks[fg]);
        Assert.Equal(max * pts, st.Points);
        Assert.Null(HiepKhachHanhRules.Record(st, fg));
    }

    [Fact]
    public void Milestones_claim_in_order_with_exact_rewards()
    {
        var env = Env();
        var st = env.Prog.HiepKhach;
        st.Points = 79;
        Assert.False(HiepKhachHanhRules.Claim(env, st, 2, 48).Ok);   // sai thứ tự
        Assert.True(HiepKhachHanhRules.Claim(env, st, 1, 48).Ok);
        Assert.Equal(40_000, env.Prog.TichLuy);
        Assert.Equal(40_000, env.Prog.TuQuangPoints);
        Assert.Equal(400_000, env.Inv.Gold * 1000 + env.Inv.Silver);
        Assert.True(HiepKhachHanhRules.Claim(env, st, 2, 48).Ok);
        Assert.Equal(1, env.CountItem(0x1EE));
        Assert.Equal(300_000, env.Prog.ChanKhi);
        Assert.Equal(30_000, env.Prog.CongTrang);
        Assert.False(HiepKhachHanhRules.Claim(env, st, 3, 48).Ok);   // 79 < 80
        st.Points = 80;
        Assert.True(HiepKhachHanhRules.Claim(env, st, 3, 48).Ok);
        Assert.Equal(3, st.Claimed);
        Assert.True(TitleRules.Eligible(env.Prog, 47));
        Assert.False(TitleRules.Eligible(env.Prog, 48));
        st.Points = 240;
        Assert.False(HiepKhachHanhRules.Claim(env, st, 4, 1).Ok);    // cần 2 ô
        for (int x = 4; x <= 7; x++) Assert.True(HiepKhachHanhRules.Claim(env, st, x, 48).Ok, x.ToString());
        Assert.Equal(50, env.CountItem(0xF2));
        Assert.Equal(1, env.CountItem(9001));
        Assert.True(TitleRules.Eligible(env.Prog, 48));
    }

    [Fact]
    public void Linh_phach_don_needs_six_times_next_count()
    {
        var env = Env();
        var st = env.Prog.HiepKhach;
        st.Points = 11;
        Assert.True(HiepKhachHanhRules.ExchangeLinhPhachDon(env, st).Ok);
        Assert.False(HiepKhachHanhRules.ExchangeLinhPhachDon(env, st).Ok);   // cần 12
        Assert.Equal(1, env.CountItem(0x1ED));
        Assert.Equal(11, st.Points);
    }

    [Fact]
    public void Sources_map_to_jass_vbd_calls()
    {
        Assert.Equal(19, HiepKhachHanhRules.TaskForKill("n0FD"));
        Assert.Equal(28, HiepKhachHanhRules.TaskForKill("n0FB"));
        Assert.Equal(29, HiepKhachHanhRules.TaskForKill("n0BS"));
        Assert.Equal(1, HiepKhachHanhRules.TaskForStage("tang_kiem", 7));
        Assert.Equal(39, HiepKhachHanhRules.TaskForStage("thai_hu", 10));
        Assert.Equal(7, HiepKhachHanhRules.TaskForStage("nhat_pham_duong", 5));
        Assert.Null(HiepKhachHanhRules.TaskForStage("tang_kiem", 6));
        var st = new HiepKhachHanhState();
        Assert.True(HiepKhachHanhRules.YeuThapCounts(st, 1));
        Assert.False(HiepKhachHanhRules.YeuThapCounts(st, 2));
        Assert.Equal("Vượt 10 ải Thái Hư Huyễn Cảnh", HiepKhachHanhRules.TaskNames[38]);
    }
}

public class LichDuyetTitleTests
{
    [Fact]
    public void Rank_titles_need_rank_and_character_req()
    {
        var p = new ProgressionState { DungeonClears = 200, TotalHoatBat = 30000 };   // 700 điểm: cấp 6
        Assert.Equal(6, LichDuyetRules.Level(p));
        Assert.True(TitleRules.Eligible(p, 35, 60));
        Assert.False(TitleRules.Eligible(p, 35, 59));     // cần cấp 60
        Assert.False(TitleRules.Eligible(p, 36, 100));    // cần Lịch Duyệt 7
        Assert.False(TitleRules.Eligible(p, 37, 100));
        p.ChuyenSinh = 12;
        p.Repeatable.SuMonPoints = p.Repeatable.DaTauMilestone = 300;
        Assert.Equal(11, LichDuyetRules.Level(p));
        Assert.Equal((0, 2), TitleRules.LichDuyetCharacterReq(45));
        Assert.True(TitleRules.Eligible(p, 45, 1));
        Assert.True(TitleRules.Eligible(p, 39, 1));
        Assert.Contains("Kích hoạt", TitleRules.Activate(p, 39, 1));
    }
}
