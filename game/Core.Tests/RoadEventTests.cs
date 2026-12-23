using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Sự kiện dọc đường của nội dung "Mở rộng".</summary>
public class RoadEventTests
{
    private static readonly WorldLayout L = WorldLayout.Expanded;

    [Fact]
    public void LeavingAnyRegion_FindsASpotAheadOnTheRoad()
    {
        var gates = RoadEventRules.Gates(L).ToList();
        Assert.Contains(gates, g => g.Region == "bien_kinh");
        Assert.All(gates, g =>
        {
            var at = RoadEventRules.Spot(L, g.X, g.Z, 1, 0);
            Assert.True(at != null, $"no spot near {g}");
            Assert.InRange(double.Hypot(at!.Value.X - g.X, at.Value.Z - g.Z), RoadEventRules.AheadMin, RoadEventRules.AheadMax);
            Assert.Equal(1, double.Hypot(at.Value.DirX, at.Value.DirZ), 6);
        });
    }

    [Fact]
    public void Spot_IsNullAwayFromRoads()
        => Assert.Null(RoadEventRules.Spot(L, -316, 328, 1, 0) is { } at && double.Hypot(at.X + 316, at.Z - 328) > RoadEventRules.AheadMax ? at : null);

    [Fact]
    public void TheSameKindNeverComesTwiceInARow()
    {
        var rng = new Random(1);
        for (int i = 0; i < 200; i++)
            foreach (var last in Enum.GetValues<RoadEventKind>()) Assert.NotEqual(last, RoadEventRules.Next(rng, last));
    }

    [Theory]
    [InlineData(1, "n00J")]
    [InlineData(20, "n00N")]
    [InlineData(42, "n00Y")]
    [InlineData(300, "n0BN")]
    public void Bandits_AreAtMostFourLevelsStronger(int level, string unit) => Assert.Equal(unit, RoadEventRules.BanditFor(level));

    [Fact]
    public void Rewards()
    {
        Assert.Equal((1000, 6000), (RoadEventRules.Silver(RoadEventKind.Escort, 1), RoadEventRules.Silver(RoadEventKind.Escort, 30)));
        Assert.Equal((500, 3000), (RoadEventRules.Silver(RoadEventKind.Robbery, 1), RoadEventRules.Silver(RoadEventKind.Robbery, 30)));
        Assert.Equal((100, 50), (RoadEventRules.DanhVong(RoadEventKind.Escort), RoadEventRules.DanhVong(RoadEventKind.SectFight)));
    }

    [Fact]
    public void Strangers_HaveSixMeetingsWithChoicesThatCanBeResolved()
    {
        var all = RoadEventRules.LoadStrangers(TestPaths.ContentDir);
        Assert.Equal(6, all.Count);
        Assert.All(all, m =>
        {
            Assert.True(m.Name.Length > 0 && m.Text.Length > 0 && m.Model.EndsWith(".glb"));
            Assert.True(m.Choices.Count >= 2 && m.Choices.Any(c => c.Cost == 0), m.Id);
            Assert.All(m.Choices, c => Assert.True(c.Outcomes.Count > 0 && c.Outcomes.All(o => o.Weight > 0 && o.LoseHpPct < 100)));
        });
    }
}
