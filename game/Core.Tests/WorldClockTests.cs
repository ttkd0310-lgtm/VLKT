using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Giờ chung, mưa chung và sự kiện dọc đường của nội dung "Mở rộng".</summary>
public class WorldClockTests
{
    [Fact]
    public void Clock_ADayLastsTwelveMinutes()
    {
        Assert.Equal(16.5 + 24, WorldClock.Advance(16.5, 720), 9);
        Assert.Equal(1, WorldClock.Day(40.5));
        Assert.Equal(16.5, WorldClock.Hour(40.5));
    }

    [Theory]
    [InlineData(19.4, false)]
    [InlineData(19.5, true)]
    [InlineData(28.9, true)]
    [InlineData(29.0, false)]
    public void Night_IsFromHalfPastSevenToFive(double hours, bool night)
    {
        Assert.Equal(night, WorldClock.IsNight(hours));
        Assert.Equal(night ? 75 : 150, WorldClock.EliteInterval(hours, 150));
        Assert.Equal(night ? 6 : 3, WorldClock.EliteMax(hours, 3));
    }

    [Fact]
    public void Rain_FollowsAFiveDayRound_AndGivesOneMoreHerb()
    {
        Assert.Equal(1, WorldClock.Shower(21), 9);                  // ngày đầu: mưa tối
        Assert.Equal(.58, WorldClock.Shower(13.4), 9);              // và mưa trưa nhẹ
        Assert.Equal(0, WorldClock.Shower(24 + 13.4));
        Assert.Equal(0, Enumerable.Range(0, 240).Max(i => WorldClock.Shower(48 + i / 10.0)));
        Assert.Equal(1, WorldClock.Shower(72 + 12), 9);
        Assert.Equal(WorldClock.Shower(21), WorldClock.Shower(21 + 5 * 24), 9);
        Assert.Equal(1, WorldClock.HerbBonus(21, "KjFc"));
        Assert.Equal(0, WorldClock.HerbBonus(21, "Eitn"));
        Assert.Equal(0, WorldClock.HerbBonus(17, "KjFc"));
        Assert.Equal("21:00 · Đêm: Tinh Anh ×2 · Mưa: hái thuốc +1", WorldClock.Describe(21));
        Assert.Equal("16:30", WorldClock.Describe(16.5));
    }

    [Theory]
    [InlineData(1, "n00J")]
    [InlineData(20, "n00N")]
    [InlineData(120, "n018")]
    [InlineData(400, "n0BN")]
    public void Bandits_MatchThePlayersLevel(int level, string unit) => Assert.Equal(unit, RoadEventRules.BanditFor(level));

    [Fact]
    public void Rewards_AreFixedNumbers()
    {
        Assert.Equal((1000, 100), (RoadEventRules.Silver(RoadEventKind.Escort, 1), RoadEventRules.DanhVong(RoadEventKind.Escort)));
        Assert.Equal(20000, RoadEventRules.Silver(RoadEventKind.Escort, 100));
        Assert.Equal((500, 50), (RoadEventRules.Silver(RoadEventKind.Robbery, 3), RoadEventRules.DanhVong(RoadEventKind.SectFight)));
        Assert.Equal(10000, RoadEventRules.Silver(RoadEventKind.SectFight, 100));
    }

    [Fact]
    public void Next_NeverRepeatsTheLastKind()
    {
        var rng = new Random(3);
        RoadEventKind? last = null;
        var seen = new HashSet<RoadEventKind>();
        for (int i = 0; i < 100; i++)
        {
            var k = RoadEventRules.Next(rng, last);
            Assert.NotEqual(last, k);
            seen.Add(k);
            last = k;
        }
        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public void Spot_IsAheadOnTheRoad_AndOnlyWhenNearARoad()
    {
        var layout = WorldLayout.Expanded;
        var road = layout.Roads.MaxBy(r => double.Hypot(r.X2 - r.X1, r.Y2 - r.Y1))!;
        double x = (road.X1 + road.X2) - 480, z = 480 - (road.Y1 + road.Y2);
        double len = double.Hypot(road.X2 - road.X1, road.Y2 - road.Y1), hx = (road.X2 - road.X1) / len, hz = (road.Y1 - road.Y2) / len;
        var at = RoadEventRules.Spot(layout, x, z, hx, hz);
        Assert.NotNull(at);
        Assert.InRange(double.Hypot(at.Value.X - x, at.Value.Z - z), 32, 70);
        Assert.True((at.Value.X - x) * hx + (at.Value.Z - z) * hz > 30);
        Assert.Null(RoadEventRules.Spot(layout, -300, 60, 1, 0));            // map cũ: không có đường
    }

    [Fact]
    public void EveryRegionButTheIslandHasAGateForCaravans()
    {
        var regions = RoadEventRules.Gates(WorldLayout.Expanded).Select(g => g.Region).ToHashSet();
        Assert.Equal(WorldLayout.Expanded.Blocks.Where(b => !b.Island).Select(b => b.Id).Order(), regions.Order());
    }

    private static RepeatableQuestEnv Env(int seed = 1) => new()
    {
        Prog = new ProgressionState(), Inv = new Inventory { Silver = 0, Gold = 10 }, Rng = new Random(seed),
        Hero = new CombatEntity { Id = "p", Level = 10, IsPlayer = true, BaseStats = new CombatStats { MaxHp = 1000 }, CurrentHp = 100 },
        ResolveItem = _ => null, IsStackable = _ => true, UnitName = id => id
    };

    [Fact]
    public void Strangers_EveryChoiceHasAnOutcome_AndSomeChoiceIsFree()
    {
        var meetings = RoadEventRules.LoadStrangers(TestPaths.ContentDir);
        Assert.Equal(6, meetings.Count);
        Assert.All(meetings, m =>
        {
            Assert.InRange(m.Choices.Count, 2, 4);
            Assert.Contains(m.Choices, c => c.Cost == 0);
            Assert.All(m.Choices, c => Assert.True(c.Outcomes.Sum(o => o.Weight) > 0 && c.Outcomes.All(o => o.Text != "")));
        });
    }

    [Fact]
    public void Strangers_PayAndReceiveExactly_AndNeverKill()
    {
        var env = Env();
        long Bac() => env.Inv.Silver + env.Inv.Gold * 1000L;
        var trade = new StrangerChoice { Cost = 800, Outcomes = { new StrangerOutcome { Silver = 300, DanhVong = 40, Materials = 5, LoseHpPct = 40 } } };
        Assert.True(RoadEventRules.CanAfford(env, trade));
        RoadEventRules.Resolve(env, trade);
        Assert.Equal((9500L, 40, 5), (Bac(), env.Prog.DanhVong, env.Prog.CraftResources.Values.Sum()));
        Assert.Equal(1, env.Hero.CurrentHp);
        RoadEventRules.Resolve(env, new StrangerChoice { Outcomes = { new StrangerOutcome { Heal = true } } });
        Assert.Equal(env.Hero.GetEffectiveStats().MaxHp, env.Hero.CurrentHp);
        env.Inv.Gold = 0; env.Inv.Silver = 0;
        Assert.False(RoadEventRules.CanAfford(env, trade));
    }
}
