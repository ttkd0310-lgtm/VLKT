using Xunit;
namespace VLKT.Core.Tests;

public class KyTranCacTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static RepeatableQuestEnv Env(int medals) => new()
    {
        Prog = new ProgressionState { DungeonClears = 25, HeroMedals = medals },   // 50 điểm: cấp 1
        Inv = new Inventory(), Hero = new CombatEntity { Level = 50 }, Rng = new Random(1), ResolveItem = i => $"it{i}",
    };

    [Fact]
    public void PricesAreTenthOfTheOriginalRoundedUp()
    {
        // Tip của ability XKsV, bỏ món 5.
        int[] xu = { 20, 100, 120, 50, 100, 490, 990, 1990, 15, 120, 50, 1800, 250, 250, 250, 250, 120, 300, 520, 250, 350, 220, 150, 4990 };
        Assert.Equal(23, KyTranCacRules.Items.Count);
        Assert.Null(KyTranCacRules.Find(5));
        for (int i = 1; i <= 24; i++)
            if (i != 5) Assert.Equal((int)Math.Ceiling(xu[i - 1] / 10.0), KyTranCacRules.Find(i)!.Medals);
    }

    [Fact]
    public void EveryItemDeliversWhatItSays()
    {
        var env = Env(5000);
        foreach (var item in KyTranCacRules.Items.Where(i => i.Id != 3))
            Assert.True(KyTranCacRules.Buy(env, item.Id, Now).Ok, item.Name);
        var p = env.Prog;
        Assert.Equal(1010, env.Inv.Gold);
        Assert.Equal(29000, p.ChanKhi);
        int Stone(string id) => env.Inv.Bag.Where(b => b.ItemId == id).Sum(b => b.Quantity);
        Assert.Equal((33, 33, 99), (Stone(EquipmentEnhanceLogic.StoneManhId), Stone(EquipmentEnhanceLogic.StoneThienThachId), Stone(EquipmentEnhanceLogic.StoneTinhThachId)));
        foreach (int id in new[] { 200, 215, 246, 247, 248, 249, 377, 378, 379 }) Assert.Equal(1, env.CountItem(id));
        Assert.Equal((900, 50, true), (p.KyTran.TuLuyenSeconds, KyTranCacRules.GatherBonus(p), p.KyTran.LenhKy));
        Assert.Equal(Now.AddMinutes(30), p.GuildBoostUntil["tang_kiem"]);
        Assert.Equal(Now.AddMinutes(30), p.GuildBoostUntil["tu_quang"]);
        Assert.Equal(5000 - KyTranCacRules.Items.Where(i => i.Id != 3).Sum(i => i.Medals), p.HeroMedals);
    }

    [Fact]
    public void LimitsMedalsAndRankAreEnforced()
    {
        var env = Env(48);
        Assert.False(KyTranCacRules.Buy(env, 6, Now).Ok);
        Assert.Equal(48, env.Prog.HeroMedals);
        env.Prog.HeroMedals = 2000;
        Assert.True(KyTranCacRules.Buy(env, 6, Now).Ok);
        Assert.False(KyTranCacRules.Buy(env, 6, Now).Ok);
        Assert.True(KyTranCacRules.Buy(env, 24, Now).Ok);
        Assert.True(KyTranCacRules.Buy(env, 24, Now).Ok);
        Assert.False(KyTranCacRules.Buy(env, 24, Now).Ok);
        Assert.Equal(2000 - 49 - 998, env.Prog.HeroMedals);
        env.Prog.DungeonClears = 0;
        Assert.Contains("Lịch Duyệt cấp 1", KyTranCacRules.Blocker(env.Prog, 1, Now));
    }

    [Fact]
    public void MatchEffectsEndWithTheMatchButTrainingTimeStacksAndRuns()
    {
        var env = Env(500);
        var p = env.Prog;
        Assert.True(KyTranCacRules.Buy(env, 3, Now).Ok);
        Assert.False(KyTranCacRules.Buy(env, 3, Now).Ok);
        Assert.Equal(20, KyTranCacRules.GatherBonus(p));
        Assert.True(KyTranCacRules.Buy(env, 22, Now).Ok);
        Assert.False(KyTranCacRules.Buy(env, 3, Now).Ok);
        Assert.True(KyTranCacRules.Buy(env, 23, Now).Ok);
        Assert.Equal((50, 3.0), (KyTranCacRules.GatherBonus(p), GatherNodes.Seconds(p)));
        KyTranCacRules.Buy(env, 9, Now); KyTranCacRules.Buy(env, 9, Now);
        Assert.Equal(1800, p.KyTran.TuLuyenSeconds);
        Assert.Equal(1300, KyTranCacRules.KillExp(p, 1000));
        p.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal((0, false, 1800), (KyTranCacRules.GatherBonus(p), p.KyTran.LenhKy, p.KyTran.TuLuyenSeconds));
        Assert.False(KyTranCacRules.TickTuLuyen(p, 1770));
        Assert.True(KyTranCacRules.TickTuLuyen(p, 30));
        Assert.Equal(1000, KyTranCacRules.KillExp(p, 1000));
    }

    [Fact]
    public void GatherBonusAddsOneMaterialAtTheStatedRate()
    {
        var rng = new Random(7);
        double Mean(int bonus) => Enumerable.Range(0, 60000).Average(_ => GatherNodes.RollQuantity(rng, bonus));
        Assert.InRange(Mean(50) - Mean(0), .47, .53);
    }
}
