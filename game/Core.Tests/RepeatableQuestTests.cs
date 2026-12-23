using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class RepeatableQuestTests
{
    private static RepeatableQuestEnv Env(int seed = 3, int cs = 0, ProgressionState? prog = null, Inventory? inv = null)
    {
        var hero = new CombatEntity { Id = "h", Name = "Hiệp Khách", IsPlayer = true, Level = 50, ChuyenSinh = cs };
        return new RepeatableQuestEnv
        {
            Prog = prog ?? new ProgressionState(),
            Inv = inv ?? new Inventory { Silver = 0, Gold = 0 },
            Hero = hero,
            Rng = new Random(seed),
            ResolveItem = i => i is 5101 or 8001 ? null : $"it{i}",
            UnitName = id => id,
        };
    }

    private static long Bac(Inventory inv) => inv.Gold * 1000 + inv.Silver;

    [Fact]
    public void TuLinhAndQuestRewardsGrowAnOccupiedBag()
    {
        var env = Env();
        InventoryCapacityTests.Fill(env.Inv);
        Assert.True(env.GiveItem(TuLinhRules.TienLinhQua));
        Assert.Equal(408, env.Inv.MaxBagSlots);
        InventoryCapacityTests.Fill(env.Inv, 408);
        Assert.True(env.GiveItem(123));
        Assert.Equal(416, env.Inv.MaxBagSlots);
        Assert.Equal(1, env.CountItem(123));
    }

    // ------------------------------------------------------------------ Dã Tẩu
    [Theory]
    [InlineData(12, 12)] [InlineData(64, 64)] [InlineData(65, 282)] [InlineData(66, 283)] [InlineData(67, 285)]
    [InlineData(73, 300)] [InlineData(74, 460)] [InlineData(89, 475)]
    public void DaTau_selector_maps_to_jass_item(int sel, int item) => Assert.Equal(item, DaTauRules.ItemIndex(sel));

    [Theory]
    [InlineData(0, 24)] [InlineData(49, 24)] [InlineData(50, 36)] [InlineData(99, 36)] [InlineData(100, 41)]
    [InlineData(150, 46)] [InlineData(200, 51)] [InlineData(250, 56)] [InlineData(300, 61)] [InlineData(350, 64)]
    [InlineData(400, 67)] [InlineData(500, 70)] [InlineData(600, 73)] [InlineData(5000, 73)]
    public void DaTau_pool_grows_with_points(int points, int max) => Assert.Equal(max, DaTauRules.PoolMax(points));

    [Theory]
    [InlineData(0, 1.0)] [InlineData(50, 1.2)] [InlineData(100, 1.4)] [InlineData(150, 1.5)] [InlineData(399, 1.9)]
    [InlineData(400, 2.0)] [InlineData(899, 2.4)] [InlineData(900, 2.5)] [InlineData(1500, 2.5)]
    public void DaTau_reward_multiplier_steps(int points, double mul) => Assert.Equal(mul, DaTauRules.RewardMultiplier(points));

    [Fact]
    public void DaTau_rolled_items_stay_inside_pool_and_hints_exist()
    {
        var st = new RepeatableQuestState { DaTauPoints = 0 };
        var rng = new Random(1);
        for (int i = 0; i < 400; i++)
        {
            int sel = DaTauRules.RollSelector(st, rng);
            Assert.InRange(sel, 12, 89);
            if (sel < 74) Assert.InRange(sel, 12, 24);
            Assert.False(string.IsNullOrWhiteSpace(DaTauRules.Hint(sel)));
        }
        Assert.Equal(78, RepeatableQuestData.DaTauHints.Length);
        Assert.StartsWith("Đuôi Thỏ", RepeatableQuestData.DaTauHints[0]);
    }

    [Fact]
    public void DaTau_accept_then_deliver_gives_exact_first_reward()
    {
        var env = Env();
        Assert.True(DaTauRules.Talk(env).Ok);
        var st = env.State;
        Assert.NotEqual(0, st.DaTauSelector);

        // chưa có vật phẩm → không hoàn thành
        var fail = DaTauRules.Talk(env);
        Assert.False(fail.Ok);
        Assert.Equal(0, st.DaTauPoints);

        env.Inv.AddItem($"it{DaTauRules.ItemIndex(st.DaTauSelector)}", 1);
        Assert.True(DaTauRules.Talk(env).Ok);
        Assert.Equal(1, st.DaTauPoints);
        Assert.Equal(1, st.DaTauDone);
        Assert.Equal(0, st.DaTauSelector);
        Assert.Equal(42, env.Prog.DanhVong);                 // (40+2*1)*1*1
        Assert.True(Bac(env.Inv) >= 2756);                   // 2.65*Fh*(1+.04*1); Ngân phiếu chỉ ở mốc 20/30
        Assert.Equal(3, env.Prog.HoatBat);
    }

    [Fact]
    public void DaTau_cancel_has_no_limit_but_costs_points()
    {
        var env = Env();
        env.State.DaTauPoints = 5;
        Assert.False(DaTauRules.Cancel(env).Ok);   // chưa nhận
        for (int i = 0; i < 40; i++)
        {
            Assert.True(DaTauRules.Talk(env).Ok);
            Assert.True(DaTauRules.Cancel(env).Ok);
        }
        Assert.Equal(0, env.State.DaTauPoints);    // không âm
    }

    [Fact]
    public void DaTau_opens_new_round_after_30_and_survives_new_match()
    {
        var env = Env();
        var st = env.State;
        st.EnterMatch(Guid.NewGuid());
        for (int i = 0; i < 30; i++)
        {
            DaTauRules.Talk(env);
            env.Inv.AddItem($"it{DaTauRules.ItemIndex(st.DaTauSelector)}", 1);
            Assert.True(DaTauRules.Talk(env).Ok);
        }
        Assert.Equal(30, st.DaTauDone);
        Assert.Equal(30, st.DaTauPoints);
        st.Truy1 = st.Truy4 = true;
        Assert.True(DaTauRules.Talk(env).Ok);      // nhận tiếp thì sang lượt mới
        Assert.Equal(0, st.DaTauDone);
        Assert.False(st.Truy1 || st.Truy4);
        Assert.Equal(30, st.DaTauPoints);          // tích lũy là vĩnh viễn

        int task = st.DaTauSelector;
        st.DaTauDone = 7;
        st.EnterMatch(Guid.NewGuid());
        Assert.Equal((7, task), (st.DaTauDone, st.DaTauSelector));
    }

    [Fact]
    public void DaTau_milestone_20_and_30_pay_big_rewards()
    {
        var env = Env(seed: 11);
        var st = env.State;
        st.DaTauDone = 19;
        st.DaTauPoints = 19;
        st.DaTauSelector = 12;
        env.Inv.AddItem("it12", 1);
        long before = Bac(env.Inv);
        Assert.True(DaTauRules.Talk(env).Ok);
        Assert.Equal(6000, Bac(env.Inv) - before);
        Assert.Contains(env.Prog.GuildFund, new long[] { 5000, 10000, 20000 });
        Assert.Equal(200, env.Prog.DanhVong);
        Assert.Equal(13, env.Prog.HoatBat);        // 3 + 10
    }

    [Fact]
    public void DaTau_after_20th_task_rewards_are_50pct_higher()
    {
        var env = Env();
        var st = env.State;
        st.DaTauDone = 21; st.DaTauPoints = 21; st.DaTauSelector = 12;
        env.Inv.AddItem("it12", 1);
        Assert.True(DaTauRules.Talk(env).Ok);
        Assert.Equal((int)((40 + 2 * 22) * 1.5), env.Prog.DanhVong);
    }

    [Fact]
    public void DaTau_milestones_follow_order_and_amounts()
    {
        var env = Env();
        var st = env.State;
        Assert.False(DaTauRules.ClaimMilestone(env).Ok);
        st.DaTauPoints = 100;
        Assert.True(DaTauRules.ClaimMilestone(env).Ok);   // mốc 50: 3*FZ bạc, 3*Fh danh vọng
        Assert.Equal(30_000, Bac(env.Inv));
        Assert.Equal(3_000, env.Prog.DanhVong);
        Assert.True(DaTauRules.ClaimMilestone(env).Ok);   // mốc 100: 6*FZ, 4*Fh
        Assert.Equal(90_000, Bac(env.Inv));
        Assert.Equal(7_000, env.Prog.DanhVong);
        Assert.False(DaTauRules.ClaimMilestone(env).Ok);  // mốc 150 chưa đủ
        Assert.Equal(2, st.DaTauMilestone);
    }

    [Fact]
    public void DaTau_gear_milestone_at_capacity_queues_missing_data()
    {
        var inv = new Inventory { Silver = 0, Gold = 0, MaxBagSlots = 1 };
        InventoryCapacityTests.Fill(inv);
        var env = Env(inv: inv);
        var st = env.State;
        st.DaTauPoints = 1000; st.DaTauMilestone = 3;     // mốc 200 → trang bị 5101
        Assert.True(env.HasFreeSlot);
        Assert.True(DaTauRules.ClaimMilestone(env).Ok);   // 5101 chưa có dữ liệu → xếp hàng, vẫn tiến mốc
        Assert.Equal(4, st.DaTauMilestone);
        Assert.Contains(5101, st.PendingGear);
        Assert.Equal(120_000, Bac(inv));                  // mốc 200 là index 3 → 12*FZ
    }

    [Fact]
    public void DaTau_final_milestone_1000_grants_42FZ()
    {
        var env = Env();
        env.State.DaTauPoints = 1000; env.State.DaTauMilestone = 13;
        Assert.True(DaTauRules.ClaimMilestone(env).Ok);
        Assert.Equal(420_000, Bac(env.Inv));
        Assert.Equal(16_000, env.Prog.DanhVong);
    }

    // ------------------------------------------------------------------ Sư Môn
    [Theory]
    [InlineData(0, 1)] [InlineData(9, 1)] [InlineData(10, 2)] [InlineData(79, 8)] [InlineData(99, 9)]
    [InlineData(100, 10)] [InlineData(199, 14)] [InlineData(200, 15)] [InlineData(239, 16)] [InlineData(240, 17)] [InlineData(9999, 17)]
    public void SuMon_tier_follows_accumulation(int points, int tier) => Assert.Equal(tier, SuMonRules.TierFor(points));

    [Fact]
    public void SuMon_mob_table_matches_jass()
    {
        Assert.Equal("n00I", RepeatableQuestData.SuMonMobs[1]);
        Assert.Equal("n00K", RepeatableQuestData.SuMonMobs[3]);
        Assert.Equal("n0BN", RepeatableQuestData.SuMonMobs[64]);
        Assert.Equal("n08H", RepeatableQuestData.SuMonBosses[1]);
        Assert.Equal("n08C", RepeatableQuestData.SuMonBosses[14]);
    }

    [Fact]
    public void SuMon_accept_kill_and_turn_in()
    {
        var env = Env();
        var st = env.State;
        Assert.True(SuMonRules.Talk(env).Ok);
        Assert.False(st.SuMonActive);                                   // mới chào, chưa nhận
        Assert.True(SuMonRules.Choose(env, 0).Ok);
        Assert.True(st.SuMonActive);
        Assert.Equal(1, st.SuMonAccepted);
        Assert.False(SuMonRules.Talk(env).Ok);                          // chưa đủ kẻ địch
        Assert.Null(SuMonRules.OnKill(env, "n0ZZ"));
        string target = SuMonRules.TargetUnit(st);
        string? last = null;
        while (st.SuMonRemaining > 0) last = SuMonRules.OnKill(env, target);
        Assert.Contains("tới gặp Chưởng Môn", last);

        Assert.True(SuMonRules.Talk(env).Ok);
        Assert.False(st.SuMonActive);
        Assert.Equal(2, st.SuMonPoints);
        Assert.Equal(200, env.Prog.SuMonPoints);        // (90+10*tier1) × 2
        Assert.Equal(50, env.Prog.DanhVong);            // 45+5*1
        Assert.Equal(4, env.Prog.HoatBat);
    }

    [Fact]
    public void SuMon_has_no_accept_or_cancel_limit()
    {
        var env = Env();
        var st = env.State;
        for (int i = 0; i < 40; i++)
        {
            SuMonRules.Talk(env);
            Assert.True(SuMonRules.Choose(env, 0).Ok);
            Assert.True(SuMonRules.Cancel(env).Ok);
        }
        Assert.Equal((0, 40), (st.SuMonAccepted, st.SuMonCancels));
        SuMonRules.Talk(env);
        for (int i = 0; i < 40; i++)
        {
            Assert.True(SuMonRules.Choose(env, 0).Ok);
            st.SuMonRemaining = 0;
            Assert.True(SuMonRules.Talk(env).Ok);
        }
        Assert.Equal((80, 40), (st.SuMonPoints, st.SuMonAccepted));
    }

    [Fact]
    public void SuMon_every_5th_completion_guarantees_Lenh_Bai()
    {
        var env = Env(seed: 99);
        var st = env.State;
        st.SuMonPoints = 8;                            // nhiệm vụ thứ 5 → 10
        st.SuMonMob = 3; st.SuMonRemaining = 0; st.SuMonTier = 1; st.SuMonAccepted = 1;
        Assert.True(SuMonRules.Talk(env).Ok);
        Assert.True(env.CountItem(201) >= 1);
    }

    [Fact]
    public void SuMon_boss_quest_doubles_rewards()
    {
        var env = Env();
        var st = env.State;
        st.SuMonBoss = "n082"; st.SuMonRemaining = 0; st.SuMonTier = 2; st.SuMonAccepted = 1;
        Assert.True(SuMonRules.Talk(env).Ok);
        Assert.Equal((90 + 20) * 2 * 2, env.Prog.SuMonPoints);
        Assert.Equal((45 + 10) * 2, env.Prog.DanhVong);
    }

    [Fact]
    public void SuMon_Lenh_Thu_doubles_cong_hien_when_rolled()
    {
        // lặp đến khi gặp nhánh 20% — kiểm tra tiêu hao đúng 1 Lệnh Thư và điểm x2
        for (int seed = 0; seed < 200; seed++)
        {
            var env = Env(seed);
            env.Inv.AddItem("it200", 3);
            var st = env.State;
            st.SuMonMob = 3; st.SuMonRemaining = 0; st.SuMonTier = 1; st.SuMonAccepted = 1;
            SuMonRules.Talk(env);
            int left = env.CountItem(200);
            if (left == 2) { Assert.Equal(400, env.Prog.SuMonPoints); return; }
            Assert.Equal(3, left);
            Assert.Equal(200, env.Prog.SuMonPoints);
        }
        Assert.Fail("không gặp nhánh Lệnh Thư trong 200 seed");
    }

    [Fact]
    public void MatThat_requires_task_and_token_then_completes_instantly()
    {
        var env = Env();
        var st = env.State;
        Assert.False(SuMonRules.EnterMatThat(env).Ok);                  // chưa có nhiệm vụ
        SuMonRules.Talk(env);
        SuMonRules.Choose(env, 0);
        var noToken = SuMonRules.EnterMatThat(env);
        Assert.False(noToken.Ok);
        Assert.Contains("Lệnh Bài Sư Môn", noToken.Message);
        Assert.False(SuMonRules.CompleteInMatThat(env).Ok);             // chưa vào mật thất

        st.SuMonTier = 3;
        env.Inv.AddItem("it201", 2);
        Assert.True(SuMonRules.EnterMatThat(env).Ok);
        Assert.Equal(1, env.CountItem(201));                            // tiêu hao đúng 1
        Assert.True(SuMonRules.CompleteInMatThat(env).Ok);
        Assert.False(st.SuMonActive);
        Assert.Equal(2, st.SuMonPoints);
        // công thức gốc (độ ưu tiên toán tử): 90 + 10*tier*ov*sfv ; 45 + 5*tier*sfv
        int ov = env.Prog.SuMonPoints == (90 + 30) * 2 ? 1 : 2;
        Assert.Equal((90 + 30 * ov) * 2, env.Prog.SuMonPoints);
        Assert.Equal(45 + 15, env.Prog.DanhVong);
        Assert.Equal(5, env.Prog.HoatBat);
        Assert.False(SuMonRules.CompleteInMatThat(env).Ok);             // chỉ một lần
    }

    [Fact]
    public void SuMon_milestones_every_10_points()
    {
        var env = Env();
        var st = env.State;
        Assert.False(SuMonRules.ClaimMilestone(env).Ok);
        st.SuMonPoints = 9;
        Assert.False(SuMonRules.ClaimMilestone(env).Ok);
        st.SuMonPoints = 60;
        for (int i = 1; i <= 6; i++) Assert.True(SuMonRules.ClaimMilestone(env).Ok);
        Assert.False(SuMonRules.ClaimMilestone(env).Ok);
        Assert.Equal(6, st.SuMonMilestone);
        Assert.Equal(6 * 500, env.Prog.SuMonPoints);
        Assert.Equal(6 * 500, env.Prog.DanhVong);
        Assert.True(st.HasMatTich);                                     // mốc 50 = Mật Tịch
        Assert.Contains(1, st.YeuQuyet);                                // mốc 60 = Yếu Quyết số 1
        Assert.Equal(1 + 1 + 1 + 1 + 2 + 2, env.CountItem(193));         // 4 mốc đầu x1, mốc 50 và 60 x2
    }

    [Fact]
    public void SuMon_duplicate_yeu_quyet_converts_to_fragment()
    {
        var env = Env();
        var st = env.State;
        st.SuMonMilestone = 5; st.SuMonPoints = 60; st.YeuQuyet.Add(1);
        var r = SuMonRules.ClaimMilestone(env);
        Assert.True(r.Ok);
        Assert.Contains("Mảnh Yếu Quyết Cao Cấp", r.Message);
        Assert.Equal(1, env.CountItem(220));
    }

    // ------------------------------------------------------------------ Tân Thủ
    [Fact]
    public void TanThu_full_chain_in_order()
    {
        var env = Env();
        var st = env.State;
        // sai NPC → không tiến
        Assert.False(TanThuRules.Talk(env, "n023").Ok);
        Assert.Equal(0, st.TanThuStage);

        string[] order = { "n022", "n023", "n024", "n0EN", "n022", "n025", "n026" };
        foreach (var npc in order) Assert.True(TanThuRules.Talk(env, npc).Ok, npc);
        Assert.Equal(7, st.TanThuStage);
        Assert.Equal(50, env.CountItem(1));
        Assert.Equal(50, env.CountItem(6));

        // thí luyện: cần đủ 10 Thỏ Xám
        Assert.False(TanThuRules.Talk(env, "n022").Ok);
        Assert.Null(TanThuRules.OnKill(env, "n00J"));
        for (int i = 0; i < 9; i++) TanThuRules.OnKill(env, "n00I");
        Assert.False(TanThuRules.Talk(env, "n022").Ok);
        Assert.Equal("Cập nhật Nhiệm Vụ Tân Thủ, tiêu diệt Thỏ Xám: 10/10", TanThuRules.OnKill(env, "n00I"));
        foreach (var npc in new[] { "n022", "n027", "n028", "n029" }) Assert.True(TanThuRules.Talk(env, npc).Ok, npc);

        Assert.True(TanThuRules.IsDone(st));
        Assert.True(st.TanThuRewardGiven);
        Assert.Equal(5, env.CountItem(352));
        Assert.Equal(5, env.CountItem(325));
        Assert.Equal(5, env.CountItem(335));
        Assert.Equal(10, env.Inv.Bag.Where(i => i.ItemId == EquipmentEnhanceLogic.StoneManhId).Sum(i => i.Quantity));
        // 11 bước × 1300 bạc + 20.000 phần thưởng cuối
        Assert.Equal(11 * 1300 + 20_000, Bac(env.Inv));
        Assert.Equal(11 * 100, env.Prog.DanhVong);
        Assert.False(TanThuRules.Talk(env, "n029").Ok);                  // không lặp
    }

    [Fact]
    public void TanThu_skip_grants_same_rewards_as_full_chain_and_reaches_level_10()
    {
        var env = Env();
        env.Hero.Level = 1;
        env.Hero.Exp = 0;
        var r = TanThuRules.SkipAll(env);

        Assert.True(r.Ok, r.Message);
        Assert.True(TanThuRules.IsDone(env.State));
        Assert.True(env.State.TanThuRewardGiven);
        Assert.Equal(11 * 1300 + 20_000, Bac(env.Inv));
        Assert.Equal(11 * 100, env.Prog.DanhVong);
        Assert.Equal(50, env.CountItem(1));
        Assert.Equal(50, env.CountItem(6));
        foreach (int code in new[] { 1001, 1002, 1003, 1004, 1005 }) Assert.Equal(1, env.CountItem(code));
        Assert.Equal(5, env.CountItem(352));
        Assert.Equal(10, env.Inv.Bag.Where(i => i.ItemId == EquipmentEnhanceLogic.StoneManhId).Sum(i => i.Quantity));
        Assert.True(env.Hero.Level >= 10, $"level {env.Hero.Level}");
        Assert.Equal("Đã bỏ qua Nhiệm Vụ Tân Thủ và nhận toàn bộ phần thưởng!", r.Lines[0]);
        Assert.StartsWith("+988.000 kinh nghiệm (cấp 1 → ", r.Lines[1]);
        Assert.Equal(3, r.Lines.Count);
    }

    [Fact]
    public void TanThu_skip_from_rabbit_trial_finishes_remaining_steps_only()
    {
        var env = Env();
        var st = env.State;
        st.TanThuStage = 7; st.TanThuRabbits = 3;
        Assert.Equal((71 + 81 + 91 + 101) * 1000L, TanThuRules.RemainingExp(st));

        Assert.True(TanThuRules.SkipAll(env).Ok);
        Assert.True(TanThuRules.IsDone(st));
        Assert.Equal(4 * 1300 + 20_000, Bac(env.Inv));
        Assert.Equal(0, env.CountItem(1));                               // dược phẩm bước 3 đã nhận trước đó
        Assert.False(TanThuRules.SkipAll(env).Ok);                        // không nhận lại lần hai
        Assert.Equal(4 * 1300 + 20_000, Bac(env.Inv));
    }

    [Fact]
    public void TanThu_skip_stops_at_step_with_missing_gear_and_keeps_progress()
    {
        var hero = new CombatEntity { Id = "h", Name = "Hiệp Khách", IsPlayer = true, Level = 1 };
        var env = new RepeatableQuestEnv
        {
            Prog = new ProgressionState(), Inv = new Inventory(), Hero = hero,
            ResolveItem = i => i == 1002 ? null : $"it{i}",
        };
        var r = TanThuRules.SkipAll(env);
        Assert.False(r.Ok);
        Assert.Equal(2, env.State.TanThuStage);                           // bước 1, 2 đã xong và giữ thưởng
        Assert.Equal("Không thể bỏ qua tiếp ở bước 3/11 (Chủ Tiệm Tạp Hóa).", r.Lines[0]);
        Assert.Equal("Thiếu dữ liệu trang bị #1002.", r.Lines[1]);
    }

    [Fact]
    public void TanThu_objective_names_the_next_npc()
    {
        var st = new RepeatableQuestState();
        Assert.Equal("Bước 1/11: Tới gặp Dã Tẩu tiếp nhận nhiệm vụ tân thủ", TanThuRules.StatusLine(st));
        st.TanThuStage = 3;
        Assert.Equal("Tới gặp Chủ Dược Điếm Biện Kinh", TanThuRules.ObjectiveText(st));
        Assert.Equal("n0EN", TanThuRules.ExpectedNpc(st));
        st.TanThuStage = 7; st.TanThuRabbits = 4;
        Assert.Equal("Tiêu diệt Thỏ Xám ở ngoại thành Đông hoặc Nam Biện Kinh (4/10)", TanThuRules.ObjectiveText(st));
        Assert.Null(TanThuRules.MarkerNpc(st));                           // đang săn thỏ: không gắn '!'
        st.TanThuRabbits = 10;
        Assert.Equal("Đã đủ 10 Thỏ Xám, quay về gặp Dã Tẩu", TanThuRules.ObjectiveText(st));
        Assert.Equal("n022", TanThuRules.MarkerNpc(st));
        st.TanThuStage = 10;
        Assert.Equal("Bước 11/11: Tới gặp Phạm Trọng Yêm", TanThuRules.StatusLine(st));
        Assert.Null(TanThuRules.ExpectedNpc(new RepeatableQuestState { TanThuStage = 11 }));
    }

    [Fact]
    public void TanThu_rabbits_only_count_at_trial_stage_and_reset_on_entry()
    {
        var env = Env();
        var st = env.State;
        TanThuRules.OnKill(env, "n00I");
        Assert.Equal(0, st.TanThuRabbits);
        st.TanThuStage = 6; st.TanThuRabbits = 4;
        TanThuRules.Talk(env, "n026");
        Assert.Equal(0, st.TanThuRabbits);
        Assert.Equal(7, st.TanThuStage);
    }

    [Fact]
    public void Tracker_lists_active_quests()
    {
        var st = new RepeatableQuestState { TanThuStage = 11, DaTauSelector = 12, SuMonMob = 3, SuMonRemaining = 7 };
        var lines = RepeatableQuestTracker.Lines(st, id => id);
        Assert.Equal(new[] { "Nhiệm Vụ Dã Tẩu", "Nhiệm Vụ Sư Môn" }, lines.Select(l => l.Title).ToArray());
    }

    [Fact]
    public void State_roundtrips_through_save_json()
    {
        var data = new CharacterSaveData();
        data.Progression.Repeatable.DaTauPoints = 77;
        data.Progression.Repeatable.YeuQuyet.Add(3);
        data.Progression.Repeatable.SuMonBoss = "n082";
        var back = SaveSystem.DeserializeAndMigrate(SaveSystem.Serialize(data));
        Assert.Equal(77, back.Progression.Repeatable.DaTauPoints);
        Assert.Equal(new[] { 3 }, back.Progression.Repeatable.YeuQuyet.ToArray());
        Assert.Equal("n082", back.Progression.Repeatable.SuMonBoss);
    }

    [Fact]
    public void Money_normalises_gold_and_silver()
    {
        var env = Env();
        env.GiveBac(2_756);
        Assert.Equal(2, env.Inv.Gold);
        Assert.Equal(756, env.Inv.Silver);
        Assert.True(env.SpendBac(1_000));
        Assert.Equal(1, env.Inv.Gold);
        Assert.False(env.SpendBac(5_000));
    }

    [Fact]
    public void EnterActivityMatch_resets_per_match_counters_only()
    {
        var p = new ProgressionState();
        p.Repeatable.DaTauPoints = 10; p.Repeatable.DaTauDone = 7; p.Repeatable.SuMonAccepted = 3;
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal(10, p.Repeatable.DaTauPoints);
        Assert.Equal(7, p.Repeatable.DaTauDone);
        Assert.Equal(0, p.Repeatable.SuMonAccepted);
    }

    [Fact]
    public void Starter_uses_all_nineteen_branch_codes_and_six_grants()
    {
        int[] codes = { 1006,1007,1008,1009,1010,1011,1010,1012,1013,1006,1014,1015,1016,1017,1010,1018,1019,1012,1017 };
        Assert.Equal(codes, Enumerable.Range(1,19).Select(TanThuRules.StarterWeapon));
        var env = Env();
        env.Hero.SectId = "thuy_yen";
        env.Hero.Branch = "vu_tien";
        foreach (var npc in new[] { "n022", "n023", "n024", "n0EN", "n022", "n025", "n026" })
            Assert.True(TanThuRules.Talk(env,npc).Ok);
        foreach (int code in new[] { 1001,1002,1003,1004,1005,1018 }) Assert.Equal(1,env.CountItem(code));
    }

    [Fact]
    public void Guild_boss_chamber_truncates_before_doubling()
    {
        var env = Env(prog: new ProgressionState { GuildName="Bang", GuildLevel=3,
            GuildMemberWeight=5, GuildMemberDivisor=4, GuildMemberBonus=4 });
        env.State.SuMonBoss="boss";
        env.State.SuMonTier=2;
        env.State.SuMonInMatThat=true;
        Assert.True(SuMonRules.CompleteInMatThat(env).Ok);
        Assert.Equal(468,env.Prog.SuMonPoints);
        Assert.Equal(116,env.Prog.DanhVong);
        Assert.Equal(1,env.CountItem(151));
    }

    [Fact]
    public void Guild_da_tau_uses_integer_half_and_does_not_scale_flat_tenth_bonus()
    {
        var env = Env(prog: new ProgressionState { GuildName="Bang", GuildLevel=3, GuildDaTauFactor=7 });
        env.State.DaTauDone=9;
        env.State.DaTauSelector=12;
        env.Inv.AddItem("it12",1);
        Assert.True(DaTauRules.Talk(env).Ok);
        Assert.Equal(14155,Bac(env.Inv));
        Assert.Equal(67,env.Prog.DanhVong);
    }

    [Fact]
    public void Guild_defaults_match_map_without_inventing_missing_member_weight()
    {
        var env=Env(prog:new ProgressionState { GuildName="Bang", GuildLevel=3 });
        Assert.Equal(1.21,env.DaTauMultiplier(),8);
        Assert.Equal(0,env.SuMonBonusPercent());
        env.Prog.GuildMemberWeight=17;
        Assert.Equal(13,env.SuMonBonusPercent());
    }

    [Fact]
    public void Currency_rewards_have_no_storage_cap_above_the_original_map_limits()
    {
        // Bản gốc kẹp 9.999 vàng, 9×DF danh vọng, 35×FZ điểm sư môn, 8 triệu chân khí.
        var inv = new Inventory { Gold = 12000, Silver = 5 };
        var env = Env(inv: inv);
        env.GiveBac(1300);
        Assert.Equal(12001, inv.Gold);
        Assert.Equal(305, inv.Silver);

        var near = new Inventory { Gold = 9999, Silver = 900 };
        Env(inv: near).GiveBac(1300);
        Assert.Equal(10001, near.Gold);
        Assert.Equal(200, near.Silver);

        var prog = new ProgressionState { DanhVong = 900_000, SuMonPoints = 350_000, ChanKhi = 8_000_000 };
        Env(prog: prog).GiveDanhVong(100);
        EventItemRules.GiveSuMon(prog, 50);
        EventItemRules.GiveChanKhi(prog, 1_000);
        Assert.Equal(900_100, prog.DanhVong);
        Assert.Equal(350_050, prog.SuMonPoints);
        Assert.Equal(8_001_000, prog.ChanKhi);
    }

    [Fact]
    public void Currency_rewards_saturate_instead_of_overflowing()
    {
        var inv = new Inventory { Gold = long.MaxValue - 1, Silver = 999 };
        Env(inv: inv).GiveBac(5_000);
        Assert.Equal(long.MaxValue, inv.Gold);
        Assert.Equal(999, inv.Silver);

        var prog = new ProgressionState { DanhVong = int.MaxValue - 1, SuMonPoints = int.MaxValue - 1, ChanKhi = long.MaxValue - 1 };
        Env(prog: prog).GiveDanhVong(10);
        EventItemRules.GiveSuMon(prog, 10);
        EventItemRules.GiveChanKhi(prog, 10);
        Assert.Equal(int.MaxValue, prog.DanhVong);
        Assert.Equal(int.MaxValue, prog.SuMonPoints);
        Assert.Equal(long.MaxValue, prog.ChanKhi);
    }
}
