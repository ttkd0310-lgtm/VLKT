using Xunit;
namespace VLKT.Core.Tests;

public class LichDuyetTests
{
    private static ProgressionState WithScore(int cs, int dungeons = 0) => new() { ChuyenSinh = cs, DungeonClears = dungeons };

    [Fact]
    public void NewCharacterHasNoRank()
    {
        Assert.Equal(0, LichDuyetRules.Score(new ProgressionState()));
        Assert.Equal(0, LichDuyetRules.Level(new ProgressionState()));
    }

    [Fact]
    public void EverySourceCountsAndStopsAtItsCap()
    {
        var p = new ProgressionState { ChuyenSinh = 2, DungeonClears = 7, TotalHoatBat = 1299 };
        p.Repeatable.SuMonPoints = 40;
        p.Repeatable.DaTauMilestone = 3;
        Assert.Equal(200 + 14 + 12 + 40 + 75, LichDuyetRules.Score(p));

        var max = new ProgressionState { ChuyenSinh = int.MaxValue, DungeonClears = int.MaxValue, TotalHoatBat = long.MaxValue };
        max.Repeatable.SuMonPoints = max.Repeatable.DaTauMilestone = int.MaxValue;
        Assert.Equal(new[] { 1200, 0, 400, 400, 300, 300 }, LichDuyetRules.Sources(max).Select(s => s.Points));
        Assert.Equal(3000, LichDuyetRules.Sources(max).Sum(s => s.MaxPoints));
    }

    [Theory]
    [InlineData(1, 50)] [InlineData(2, 125)] [InlineData(3, 225)] [InlineData(4, 350)] [InlineData(5, 500)] [InlineData(6, 700)]
    [InlineData(7, 950)] [InlineData(8, 1250)] [InlineData(9, 1600)] [InlineData(10, 2000)] [InlineData(11, 2500)]
    public void RankChangesExactlyAtThreshold(int level, int score)
    {
        Assert.Equal(score, LichDuyetRules.Threshold(level));
        Assert.Equal(level - 1, LichDuyetRules.LevelForScore(score - 1));
        Assert.Equal(level, LichDuyetRules.LevelForScore(score));
    }

    [Fact]
    public void PerkFormulasFollowJass()
    {
        Assert.Equal(new[] { 0, 5, 55 }, new[] { 0, 1, 11 }.Select(LichDuyetRules.CycleHoatBat));
        Assert.Equal(new[] { 0, 4, 24 }, new[] { 0, 1, 11 }.Select(LichDuyetRules.FreeDaTauCancels));
        Assert.Equal(new[] { 6, 2.5 }, new[] { 4, 11 }.Select(LichDuyetRules.RecallSeconds));
        Assert.Equal(new[] { 0, .5, 4 }, new[] { 3, 4, 11 }.Select(LichDuyetRules.ChestCut));
        Assert.Equal(new[] { 0, .5, 1, 1.2, 1.4, 1.6, 1.8, 2 }, Enumerable.Range(4, 8).Select(LichDuyetRules.GatherCut));
        foreach (var (level, mark) in new[] { (5, 400), (6, 600), (7, 800), (8, 1000), (9, 1200), (10, 1500) })
        {
            Assert.Equal(0, LichDuyetRules.MedalBonus(level - 1, mark));
            Assert.Equal(1, LichDuyetRules.MedalBonus(level, mark));
        }
        Assert.Equal(0, LichDuyetRules.MedalBonus(11, 300));
        Assert.False(LichDuyetRules.FlameBonus(7, 600));
        Assert.True(LichDuyetRules.FlameBonus(8, 600));
        Assert.False(LichDuyetRules.FlameBonus(8, 800));
    }

    [Fact]
    public void GatherAndChestTimesUseRank()
    {
        Assert.Equal(3.5, GatherNodes.Seconds(new ProgressionState()));
        Assert.Equal(3, GatherNodes.Seconds(WithScore(5)));
        Assert.Equal(6, ResourceChests.Seconds(new ProgressionState()));
        var p = WithScore(5);                      // cấp 5: giảm 1 giây
        Assert.Equal(5, ResourceChests.Seconds(p));
        foreach (var k in new[] { "Eitn", "KW7k", "Hz6S", "D2NK" }) p.GatherLevels[k] = 8;
        Assert.Equal(4.5, ResourceChests.Seconds(p)); // kỹ năng sống giảm 1,5 giây, lấy mức lớn hơn
    }

    [Fact]
    public void FreeDaTauCancelsComeFirstAndKeepPoints()
    {
        var p = WithScore(1);                      // 100 điểm: cấp 1, 4 lượt
        p.Repeatable.DaTauPoints = 5;
        var env = new RepeatableQuestEnv { Prog = p, Inv = new Inventory(), Hero = new CombatEntity(), Rng = new Random(1), ResolveItem = i => $"it{i}" };
        for (int i = 0; i < 4; i++) { p.Repeatable.DaTauSelector = 1; Assert.True(DaTauRules.Cancel(env).Ok); }
        Assert.Equal((5, 4), (p.Repeatable.DaTauPoints, p.Repeatable.DaTauFreeCancels));
        p.Repeatable.DaTauSelector = 1;
        Assert.True(DaTauRules.Cancel(env).Ok);
        Assert.Equal((4, 4), (p.Repeatable.DaTauPoints, p.Repeatable.DaTauFreeCancels));
        p.Repeatable.EnterMatch(Guid.NewGuid());
        Assert.Equal(4, p.Repeatable.DaTauFreeCancels);   // chỉ đầy lại khi sang lượt 30 nhiệm vụ mới
        p.Repeatable.DaTauDone = DaTauRules.RoundLength;
        Assert.True(DaTauRules.Talk(env).Ok);
        Assert.Equal(0, p.Repeatable.DaTauFreeCancels);
    }

    [Fact]
    public void MilestoneClaimAddsMedalAndFlame()
    {
        var db = ContentDatabase.LoadFromDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Content")));
        var reward = db.NpcCatalog.ShopSlots.Values.Select(s => s.MatchReward).Single(r => r?.Points == 600)!;
        int Flames(Inventory inv) => inv.Bag.Where(i => db.Items[i.ItemId].Name.StartsWith("Ngọn Lửa")).Sum(i => i.Quantity);
        (int medals, int flames) Claim(int cs, int dungeons)
        {
            var p = WithScore(cs, dungeons);
            p.HoatBat = 600;
            foreach (var r in db.NpcCatalog.ShopSlots.Values.Where(s => s.MatchReward?.Points < 600)) p.ClaimedRewards.Add($"hoatbat_{r.MatchReward!.Points}");
            var inv = new Inventory();
            Assert.True(reward.Claim(p, inv, db, 1, out var msg), msg);
            return (p.HeroMedals, Flames(inv));
        }
        var low = Claim(0, 0);
        Assert.Equal(0, low.medals);
        Assert.Equal((1, low.flames), Claim(7, 0));       // 706 điểm: cấp 6
        Assert.Equal((1, low.flames + 1), Claim(12, 25)); // 1256 điểm: cấp 8
    }

    [Fact]
    public void OldSaveWithRemovedFieldStillLoadsAndKeepsTitle()
    {
        var data = new CharacterSaveData();
        data.Progression.Titles.Add(35);
        string json = SaveSystem.Serialize(data).Replace("\"Titles\":", "\"VipLevel\": 6, \"Titles\":");
        Assert.Contains("VipLevel", json);
        Assert.True(TitleRules.Owns(SaveSystem.DeserializeAndMigrate(json).Progression, 35));
    }

    [Fact]
    public void EveryRankListsItsPerks()
    {
        for (int i = 1; i <= 11; i++) Assert.NotEmpty(LichDuyetRules.PerksAt(i));
        Assert.Contains(LichDuyetRules.PerksAt(4), x => x.Contains("niệm 6 giây"));
        Assert.Contains(LichDuyetRules.PerksAt(4), x => x.Contains("Kinh Hồng Xuất Tung"));
        Assert.Empty(LichDuyetRules.PerksAt(0));
    }
}
