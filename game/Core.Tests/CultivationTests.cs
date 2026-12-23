using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Linh mạch, thiên kiếp và ngự kiếm của nội dung "Mở rộng".</summary>
public class CultivationTests
{
    private static readonly WorldLayout L = WorldLayout.Expanded;
    private static readonly ExplorationMap Map = ExplorationMap.Load(TestPaths.ContentDir, L);

    [Fact]
    public void RealMap_EveryVeinNeedsALeap()
    {
        Assert.Equal(6, Map.Veins.Count);
        Assert.All(Map.Veins, v => Assert.Equal(v.RegionId, ExplorationRules.RegionAt(L, v.X, v.Z)));
        if (WorldLayoutTests.LoadMap() is not { } map) return;
        var land = WorldLayoutTests.Flood(map, MapPortals.LoadRawPoints(TestPaths.RawDir), "P->D2");
        var byLeap = WorldLayoutTests.Flood(map, Map.Leaps.SelectMany(l => new[] { (l.Ax, l.Az), (l.Bx, l.Bz) }));
        Assert.All(Map.Veins, v =>
        {
            var (cx, cy) = map.WorldToCell(v.X, v.Z);
            Assert.False(land[cy * map.Width + cx], $"{v.Id} can be walked to");
            Assert.True(byLeap[cy * map.Width + cx], $"{v.Id} cannot be reached");
        });
    }

    [Fact]
    public void Veins_GiveMoreAtNight_AndLessThanAThirdOfDungeons()
    {
        Assert.Equal((60L, 100L), (SpiritVeinRules.PerTick(12), SpiritVeinRules.PerTick(23)));
        double perHour = 0;
        for (double h = 0; h < 24; h += .01) perHour += SpiritVeinRules.PerTick(h) * .01 / 24 * 3600 / SpiritVeinRules.TickSeconds;
        Assert.InRange(perHour, 50_000, 60_000);
        const double dungeonsPerHour = 6 * 36_000;   // trung bình các phụ bản, 10 phút một lượt
        Assert.True(perHour < dungeonsPerHour / 3);
    }

    private static ProgressionState Rich(long danDien) => new() { ChanKhi = 1_000_000, KhiHaiCap = 2_000_000, DanDienChanKhi = danDien };

    [Fact]
    public void RealmAfterAbsorb_OnlyWhenThisAbsorbCrossesARealm()
    {
        Assert.Null(Rich(460_000).RealmAfterAbsorb(false));
        Assert.Equal(2, Rich(480_000).RealmAfterAbsorb(false));
        Assert.Equal(2, Rich(420_000).RealmAfterAbsorb(true));
        Assert.Null(Rich(500_000).RealmAfterAbsorb(true));      // nhân vật cũ đã qua thì giữ nguyên
        var poor = Rich(480_000);
        poor.ChanKhi = 19_999;
        Assert.Null(poor.RealmAfterAbsorb(false));
        var full = Rich(480_000);
        full.KhiHaiCap = 480_000;
        Assert.Null(full.RealmAfterAbsorb(false));
    }

    private static (TribulationState End, double At, int Aimed, int All) Run(int realm, Func<double, (double, double)> move, int guards = 0)
    {
        var t = new Tribulation(realm, 0, 0, new Random(3));
        int aimed = 0, all = 0, warned = 0;
        while (true)
        {
            var people = new List<(double X, double Z)> { move(t.Elapsed) };
            for (int g = 0; g < guards; g++) people.Add((9 + g, 0));
            var state = t.Tick(.05, people, _ => warned++, b =>
            {
                all++;
                if (double.Hypot(people[0].X - b.X, people[0].Z - b.Z) <= Tribulation.BoltRadius) aimed++;
            });
            if (state != TribulationState.Running) return (state, t.Elapsed, aimed, all);
        }
    }

    [Fact]
    public void Tribulation_LastsOneMinute_StandingStillIsHitTooOften_WalkingDodges()
    {
        var still = Run(2, _ => (0, 0));
        Assert.Equal(TribulationState.Passed, still.End);
        Assert.InRange(still.At, 60, 60.1);
        Assert.InRange(still.Aimed, 25, 40);
        Assert.Equal(still.All, still.Aimed);
        // Chạy vòng tròn với tốc độ cơ bản 4 m/giây: không trúng tia nào
        var walking = Run(2, t => (8 * Math.Cos(t / 2), 8 * Math.Sin(t / 2)));
        Assert.Equal(0, walking.Aimed);
    }

    [Fact]
    public void Tribulation_HigherRealmsHaveStrays_GuardsShareTheBolts_LeavingFails()
    {
        int waves = Run(2, _ => (0, 0)).All;
        Assert.Equal(waves * 5, Run(6, _ => (0, 0)).All);
        Assert.InRange(Run(2, _ => (0, 0), guards: 1).Aimed, waves / 2 - 1, waves / 2 + 1);
        Assert.Equal(TribulationState.Failed, Run(2, t => (t * 4, 0)).End);
    }

    [Fact]
    public void Tribulation_HitTakesAFifth_AndNeverKills()
    {
        var hero = new CombatEntity { Id = "p", CurrentHp = 1000 };
        for (int i = 0; i < 4; i++) Assert.True(Tribulation.Hit(hero, 1000));
        Assert.Equal(200, hero.CurrentHp, 6);
        Assert.False(Tribulation.Hit(hero, 1000));
        Assert.Equal(100, hero.CurrentHp, 6);
        hero.CurrentHp = 30;                    // đã thấp sẵn thì không được hồi lên
        Assert.False(Tribulation.Hit(hero, 1000));
        Assert.Equal(30, hero.CurrentHp);
    }

    [Fact]
    public void SwordFlight_FliesStraightAtTwentyMetersPerSecond()
    {
        var f = new SwordFlight { Goal = (30, 40) };
        var (x, z) = f.Advance(0, 0, 1);
        Assert.Equal((12, 16), (Math.Round(x, 6), Math.Round(z, 6)));
        (x, z) = f.Advance(x, z, 1.5);
        Assert.Equal((30, 40), (x, z));
        Assert.Null(f.Goal);
        Assert.Equal((x, z), f.Advance(x, z, 1));
    }

    [Fact]
    public void SwordFlight_OnlyToVisitedRegions()
    {
        var p = new ProgressionState();
        var vein = Map.Veins.First(v => v.RegionId == "con_lon");
        Assert.NotNull(SwordFlight.Refuse(L, p, vein.X, vein.Z));
        p.Exploration.Visited.Add("con_lon");
        Assert.Null(SwordFlight.Refuse(L, p, vein.X, vein.Z));
        Assert.NotNull(SwordFlight.Refuse(L, p, 0, 0));                          // map cũ: hang động, phó bản
        var gate = RoadEventRules.Gates(L).First();
        var road = RoadEventRules.Spot(L, gate.X, gate.Z, 1, 0)!.Value;
        if (ExplorationRules.RegionAt(L, road.X, road.Z) == null) Assert.Null(SwordFlight.Refuse(L, p, road.X, road.Z));
    }

    [Fact]
    public void RealMap_LandingNearAnySpotIsAPlaceYouCanWalkFrom()
    {
        if (WorldLayoutTests.LoadMap() is not { } map) return;
        var land = WorldLayoutTests.Flood(map, MapPortals.LoadRawPoints(TestPaths.RawDir), "P->D2");
        var island = WorldLayoutTests.Flood(map, new[] { L.Forward(-68, -400) }.Select(p => map.SnapToWalkable(p.x, p.z, 12)));
        var rng = new Random(5);
        int landed = 0, tried = 0;
        foreach (var b in L.Blocks)
            for (int i = 0; i < 60; i++)
            {
                double x = (b.DstX + rng.NextDouble() * b.Width) * 2 - 480, z = 480 - (b.DstY + rng.NextDouble() * b.Height) * 2;
                tried++;
                if (SwordFlight.LandingAt(map, L, x, z) is not { } at) continue;
                landed++;
                var (cx, cy) = map.WorldToCell(at.X, at.Z);
                Assert.True(land[cy * map.Width + cx] || island[cy * map.Width + cx], $"{b.Id}: stuck at {at}");
                Assert.True(double.Hypot(at.X - x, at.Z - z) <= SwordFlight.LandingMeters);
            }
        Assert.True(landed > tried * .8, $"only {landed} of {tried} landings");
        // Nơi khó tới bằng chân thì đáp ở chỗ đi bộ được gần đó, không nhảy cóc khinh công
        var v = Map.Veins[0];
        var near = SwordFlight.LandingAt(map, L, v.X, v.Z)!.Value;
        Assert.True(double.Hypot(near.X - v.X, near.Z - v.Z) > 1);
    }
}
