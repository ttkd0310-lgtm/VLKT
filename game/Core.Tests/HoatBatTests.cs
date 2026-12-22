using Xunit;
namespace VLKT.Core.Tests;

public class HoatBatTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Content")));

    [Fact]
    public void EveryHundredPointsGivesChiChungAndMedalAcrossMatches()
    {
        var p = new ProgressionState();
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Single(HoatBatRules.Gain(p, 95));
        Assert.Equal(0, p.HiepNghiaChiChung);
        var lines = HoatBatRules.Gain(p, 10);
        Assert.Equal(2, lines.Count);
        Assert.Equal(10, p.HiepNghiaChiChung);
        HoatBatRules.Gain(p, 200);
        Assert.Equal(30, p.HiepNghiaChiChung);
        // Phần dư 5 điểm còn nguyên khi vào trận mới.
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal(305, p.HoatBat);
        HoatBatRules.Gain(p, 94);
        Assert.Equal(30, p.HiepNghiaChiChung);
        HoatBatRules.Gain(p, 1);
        Assert.Equal(40, p.HiepNghiaChiChung);
        Assert.Equal(4, p.HeroMedalsPending);
    }

    [Fact]
    public void SixteenKillsGiveOnePoint()
    {
        var p = new ProgressionState { HoatBat = 98 };
        for (int i = 0; i < 31; i++) Assert.Empty(HoatBatRules.RecordKill(p));
        Assert.Equal((99, 15), (p.HoatBat, p.ActivityKills));
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Contains("đạt 100 điểm", Assert.Single(HoatBatRules.RecordKill(p)));
        Assert.Equal((100, 0, 10), (p.HoatBat, p.ActivityKills, p.HiepNghiaChiChung));
    }

    [Fact]
    public void LastChestOpensNextCycleWithoutLimit()
    {
        var p = new ProgressionState();
        var inv = new Inventory();
        var chests = HoatBatRules.Milestones(Db.NpcCatalog).Select(s => s.MatchReward!).ToList();
        HoatBatRules.Gain(p, 3 * HoatBatRules.CycleLength + 40);
        for (int cycle = 1; cycle <= 3; cycle++)
        {
            foreach (var chest in chests)
            {
                Assert.True(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
                Assert.True(chest.Claim(p, inv, Db, 1, out var msg), msg);
            }
            Assert.Equal((cycle, (3 - cycle) * 1500 + 40), (p.HoatBatCycles, p.HoatBat));
            Assert.Equal(1, HoatBatRules.NextMilestone(p, Db.NpcCatalog)!.Value.index);
        }
        Assert.Equal(4540, p.TotalHoatBat);
        Assert.Equal(45, p.HeroMedalsPending);
        Assert.Equal(3 * 305, inv.Gold);
        Assert.False(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
    }

    [Fact]
    public void NextCycleGivesLichDuyetGiftButEnteringMatchDoesNot()
    {
        var p = new ProgressionState { ChuyenSinh = 5, HoatBat = 1510 };   // 500 điểm Lịch Duyệt + 15: cấp 5
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal(1510, p.HoatBat);
        Assert.Equal(25, HoatBatRules.StartNextCycle(p));
        Assert.Equal((1, 35), (p.HoatBatCycles, p.HoatBat));
    }

    [Fact]
    public void OldSaveWithEveryChestClaimedMovesToNextCycle()
    {
        var p = new ProgressionState { HoatBat = 1620, TotalHoatBat = 12000 };
        foreach (var m in HoatBatRules.Milestones(Db.NpcCatalog)) p.ClaimedRewards.Add(HoatBatRules.ClaimKey(m.MatchReward!.Points));
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal(1, p.HoatBatCycles);
        Assert.Equal(1, HoatBatRules.NextMilestone(p, Db.NpcCatalog)!.Value.index);
        Assert.Equal(0, p.HeroMedalsPending);   // không cấp bù huân chương
    }

    [Fact]
    public void ChestFollowsMilestoneOrder()
    {
        var p = new ProgressionState();
        var milestones = HoatBatRules.Milestones(Db.NpcCatalog);
        Assert.Equal(new[] { 100, 200, 300, 400, 600, 800, 1000, 1200, 1500 },
            milestones.Select(m => m.MatchReward!.Points));
        Assert.Equal(1, HoatBatRules.NextMilestone(p, Db.NpcCatalog)!.Value.index);
        Assert.False(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
        p.HoatBat = 150;
        Assert.True(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
        p.ClaimedRewards.Add("hoatbat_100");
        Assert.Equal(2, HoatBatRules.NextMilestone(p, Db.NpcCatalog)!.Value.index);
        Assert.False(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
        foreach (var pts in new[] { 200, 300, 400, 600, 800, 1000 }) p.ClaimedRewards.Add($"hoatbat_{pts}");
        p.HoatBat = 1199;
        Assert.Equal(8, HoatBatRules.NextMilestone(p, Db.NpcCatalog)!.Value.index);
        Assert.False(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
        p.HoatBat = 1200;
        Assert.True(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
    }

    [Fact]
    public void ExchangeSpendsChiChungNotGuildHiepNghia()
    {
        var p = new ProgressionState { HiepNghia = 180000 };
        var inv = new Inventory { MaxBagSlots = 0 };
        var hero = new CombatEntity { Level = 100, ChuyenSinh = 5, SectId = "thieu_lam" };
        var slot = Db.NpcCatalog.GetShopSlot(588)!;
        Assert.False(NpcShopLogic.TryPurchaseOrCraft(slot, hero, inv, p, Db, 1, out _));
        p.HiepNghiaChiChung = slot.PointCost;
        Assert.True(NpcShopLogic.TryPurchaseOrCraft(slot, hero, inv, p, Db, 1, out _));
        Assert.Equal(0, p.HiepNghiaChiChung);
        Assert.Equal(180000, p.HiepNghia);
    }

    // zCc / z1T / zKu / zXf / zK2: các phụ bản trước đây không cộng hoạt bát khi qua ải.
    [Theory]
    [InlineData("tu_quang_cac", 3, new[] { 9, 9, 9, 9, 9, 9 + 12 })]
    [InlineData("yen_tiec_long_mon", 2, new[] { 7, 7, 7, 7, 7, 7, 7 + 15 })]
    [InlineData("quy_mon_hoi_lang", 4, new[] { 0, 10, 10, 10, 10 + 17, 10 })]
    [InlineData("tan_lang", 2, new[] { 8, 8, 8 + 16 })]
    public void ActivityDungeonsPayPerStage(string id, int cs, int[] expected)
    {
        var run = new DungeonInstance(Db.Dungeons[id], DungeonDifficulty.Hell, cs);
        Assert.Equal(expected.Length, run.ActiveStages.Count);
        foreach (int amount in expected)
        {
            Assert.Equal(amount, run.TakeStageActivity());
            Assert.Equal(0, run.TakeStageActivity());
            run.CompleteCurrentStage();
        }
    }

    [Fact]
    public void QuangMinhDinhPaysFinalLeaderBonus()
    {
        var run = new DungeonInstance(Db.Dungeons["quang_minh_dinh"], DungeonDifficulty.Hell, 12);
        int n = run.ActiveStages.Count;
        for (int i = 1; i <= n; i++)
        {
            Assert.Equal(17 + (i == n ? 21 : 0), run.TakeStageActivity());
            run.CompleteCurrentStage();
        }
    }

    [Fact]
    public void GuideListsRealPointsAndChestRewards()
    {
        var sources = HoatBatGuide.Sources(Db, 6);
        // Sát Thủ Đường CS6: 18 ải × 5 + 15; Thiên Môn Trận: 5 ải × 12 + 15.
        Assert.Equal("+105", sources.Single(s => s.Name == Db.Dungeons["sat_thu_duong"].Name).Points);
        Assert.Equal("+75", sources.Single(s => s.Name == Db.Dungeons["thien_mon_tran"].Name).Points);
        Assert.DoesNotContain(sources, s => s.Name == Db.Dungeons["mat_that_su_mon"].Name);
        Assert.StartsWith("+3 đến +10", sources.Single(s => s.Name == "Boss Hoàng Kim").Points);
        foreach (var chest in HoatBatRules.Milestones(Db.NpcCatalog))
        {
            var gifts = HoatBatGuide.ChestRewards(chest);
            Assert.Matches(@"^\d+ +vàng$", gifts[0]);
            Assert.True(gifts.Count >= 9);
        }
    }

    [Fact]
    public void ChienTichRowShowsMatchAndTotalActivity()
    {
        var p = new ProgressionState { HoatBat = 120, TotalHoatBat = 3400, ChuyenSinh = 2 };
        var e = new CombatEntity { Name = "A", Level = 90 };
        var row = ChienTichRow.Build(e, p, 3 * 3600 + 7 * 60 + 5);
        Assert.Equal((120, 3400L, 2), (row.HoatBat, row.TotalHoatBat, row.ChuyenSinh));
        Assert.Equal("3h7", row.PlayTimeText);
        var json = System.Text.Json.JsonSerializer.Serialize(new[] { row });
        Assert.Equal(row, System.Text.Json.JsonSerializer.Deserialize<ChienTichRow[]>(json)![0]);
    }
}
