using Xunit;
namespace VLKT.Core.Tests;

public class HoatBatTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Content")));

    [Fact]
    public void EveryHundredMatchPointsGivesTenChiChung()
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
        // S2W là phần dư theo trận: sang trận mới phải đủ lại 100 điểm.
        p.EnterActivityMatch(Guid.NewGuid());
        HoatBatRules.Gain(p, 99);
        Assert.Equal(30, p.HiepNghiaChiChung);
        HoatBatRules.Gain(p, 1);
        Assert.Equal(40, p.HiepNghiaChiChung);
    }

    [Fact]
    public void CappedGrantStopsAtFifteen()
    {
        var p = new ProgressionState();
        HoatBatRules.Gain(p, 22, capped: true);
        Assert.Equal(15, p.HoatBat);
    }

    [Fact]
    public void ChestFollowsMilestoneOrderAndTenThousandGate()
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
        p.HoatBat = 1300;
        p.TotalHoatBat = 9999;
        Assert.Equal(8, HoatBatRules.NextMilestone(p, Db.NpcCatalog)!.Value.index);
        Assert.False(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
        p.TotalHoatBat = 10000;
        Assert.True(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
        p.ClaimedRewards.Add("hoatbat_1200");
        p.ClaimedRewards.Add("hoatbat_1500");
        Assert.Null(HoatBatRules.NextMilestone(p, Db.NpcCatalog));
        Assert.False(HoatBatRules.CanClaimNext(p, Db.NpcCatalog));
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
            Assert.Equal(15 + (i == n ? 15 : 0), run.TakeStageActivity());
            run.CompleteCurrentStage();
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
