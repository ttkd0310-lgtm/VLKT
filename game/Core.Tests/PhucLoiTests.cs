using Xunit;
namespace VLKT.Core.Tests;

public class PhucLoiTests
{
    private static RepeatableQuestEnv Env(ProgressionState p, int level) => new()
    {
        Prog = p, Inv = new Inventory(), Hero = new CombatEntity { Level = level }, Rng = new Random(1), ResolveItem = i => $"it{i}",
    };

    // Chuỗi thưởng nguyên văn của JASS (Unubertip ability Ukpe) và mốc cấp (Unubertip ability XKsV).
    private static readonly string[] Codes =
    {
        "120205110000000", "120205110000000", "120305201000000", "220410301010000", "230520300113000", "310630000113005",
        "320840000213310", "331050000315315", "341560000417320", "342070000417320", "342580000417320",
    };
    private static readonly int[] Powers = { 20, 40, 70, 100, 130, 160, 190, 220, 250, 280, 310 };

    [Fact]
    public void GiftsMatchJassCodes()
    {
        for (int i = 0; i < 11; i++)
        {
            string c = Codes[i];
            int N(int from, int len) => int.Parse(c.Substring(from, len));
            var want = new PhucLoiGift(i + 1, Powers[i], N(0, 1), N(1, 1) * 10, N(2, 2) * 10, N(4, 2) * 100, N(6, 1) * 100,
                5000 * (N(7, 1) + 2 * N(8, 1) + 4 * N(9, 1)), N(13, 2) * 1000, N(10, 1) > 0 ? 5 : 0, N(11, 1), N(12, 1), i + 1 >= 7 ? 1 : 0);
            Assert.Equal(want, PhucLoiRules.Gifts[i]);
        }
    }

    [Fact]
    public void ClaimNeedsRankOrderAndLevelAndPaysOnce()
    {
        Assert.Contains("Lịch Duyệt cấp 1", PhucLoiRules.Blocker(new ProgressionState(), 100, 1));
        var p = new ProgressionState { ChuyenSinh = 2 };           // cấp 2
        Assert.Contains("bậc 1", PhucLoiRules.Blocker(p, 40, 2));
        var env = Env(p, 40);
        Assert.True(PhucLoiRules.Claim(env, 1).Ok);
        Assert.False(PhucLoiRules.Claim(env, 1).Ok);
        Assert.Equal((20L, 1000, 100, 5000L), (env.Inv.Gold, p.SuMonPoints, p.HiepNghia, (long)p.GuildFund));
        Assert.Equal(20, env.Inv.Bag.Single(i => i.ItemId == EquipmentEnhanceLogic.StoneManhId).Quantity);
        Assert.Equal(1, env.CountItem(136));
        Assert.Contains("Lịch Duyệt cấp 3", PhucLoiRules.Blocker(p, 40, 3));
    }

    [Fact]
    public void LevelRequirementCountsRebirths()
    {
        var p = new ProgressionState { DungeonClears = 50 };       // 100 điểm: cấp 1
        Assert.Contains("đạt 20 (hiện 19)", PhucLoiRules.Blocker(p, 19, 1));
        Assert.Equal("", PhucLoiRules.Blocker(p, 20, 1));
        Assert.Equal(130, PhucLoiRules.LevelPower(100, 1));
    }

    [Fact]
    public void MissingItemDataPaysNothing()
    {
        var p = new ProgressionState { ChuyenSinh = 1 };
        var env = new RepeatableQuestEnv { Prog = p, Inv = new Inventory(), Hero = new CombatEntity { Level = 40 }, ResolveItem = _ => null };
        Assert.False(PhucLoiRules.Claim(env, 1).Ok);
        Assert.Empty(p.ClaimedRewards);
        Assert.Equal(0, env.Inv.Gold);
    }

    [Fact]
    public void StarterGiftNeedsFinishedTutorial()
    {
        var p = new ProgressionState();
        var env = Env(p, 100);
        Assert.False(PhucLoiRules.Claim(env, 0).Ok);
        p.Repeatable.TanThuStage = TanThuRules.FinalStage;
        Assert.True(PhucLoiRules.Claim(env, 0).Ok);
        Assert.Equal(40, env.Inv.Gold);
        Assert.Equal(15, env.Inv.Bag.Single(i => i.ItemId == EquipmentEnhanceLogic.StoneManhId).Quantity);
        Assert.Equal(5, env.CountItem(352));
    }

    [Fact]
    public void EveryGiftItemExistsInContent()
    {
        var db = ContentDatabase.LoadFromDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Content")));
        foreach (int item in new[] { 136, 191, 192, 193, 352, 493, 497, 498, 499, 500, 501 })
            Assert.True(db.Items.ContainsKey(db.Sandbox!.Links.Single(l => l.ItemId == item).RuntimeId!), $"item {item}");
    }
}
