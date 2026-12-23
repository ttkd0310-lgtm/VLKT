using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Điểm đạp và điểm khám phá của nội dung "Mở rộng".</summary>
public class ExplorationTests
{
    private static readonly WorldLayout L = WorldLayout.Expanded;
    private static readonly ExplorationMap Map = ExplorationMap.Load(TestPaths.ContentDir, L);

    [Fact]
    public void EveryRegionHasTwoChestsOneVistaOneCaveAndOneHermit()
    {
        Assert.Equal(L.Blocks.Select(b => b.Id).Order(), Map.Regions.Select(r => r.Id).Order());
        foreach (var r in Map.Regions)
        {
            Assert.Equal(new[] { "cao_nhan", "hang", "ruong", "ruong", "vong_canh" }, r.Spots.Select(s => s.Kind).Order());
            Assert.All(r.Spots, s => Assert.Equal(r.Id, ExplorationRules.RegionAt(L, s.X, s.Z)));
        }
        Assert.Equal(80, Map.Spots.Select(s => s.Name).Distinct().Count());
        Assert.Equal(8, Map.Spots.Count(s => s.Trial is { IsRiddle: true }));
        Assert.All(Map.Spots.Where(s => s.Trial is { IsRiddle: true }), s =>
        {
            Assert.Equal(4, s.Trial!.Answers.Distinct().Count());
            Assert.InRange(s.Trial.Correct, 0, 3);
        });
        Assert.All(Map.Spots.Where(s => s.Trial is { IsRiddle: false }), s => Assert.True(s.Trial!.Goal != null && s.Trial.Seconds > 10));
    }

    [Fact]
    public void RealMap_EverySpotCanBeReachedOnFootOrByLeaping_AndNobodyGetsStuck()
    {
        if (WorldLayoutTests.LoadMap() is not { } map) return;
        var raw = MapPortals.LoadRawPoints(TestPaths.RawDir);
        var mainland = WorldLayoutTests.Flood(map, raw, "P->D2");
        var island = WorldLayoutTests.Flood(map, new[] { L.Forward(-68, -400) }.Select(p => map.SnapToWalkable(p.x, p.z, 12)));
        bool OnFoot(double x, double z)
        {
            var (cx, cy) = map.WorldToCell(x, z);
            return mainland[cy * map.Width + cx] || island[cy * map.Width + cx];
        }
        Assert.All(Map.Leaps, l =>
        {
            Assert.True(map.IsWalkable(l.Ax, l.Az) && map.IsWalkable(l.Bx, l.Bz), $"{l.Id} lands in a wall");
            Assert.InRange(l.Meters, 2, 33);
        });
        var linked = Map.Leaps.Where(l => OnFoot(l.Ax, l.Az) || OnFoot(l.Bx, l.Bz)).ToList();
        Assert.Equal(Map.Leaps.Count, linked.Count);
        var byLeap = WorldLayoutTests.Flood(map, linked.SelectMany(l => new[] { (l.Ax, l.Az), (l.Bx, l.Bz) }));
        int onlyByLeap = 0;
        foreach (var s in Map.Spots)
        {
            Assert.True(map.IsWalkable(s.X, s.Z), $"{s.Id} is inside a wall");
            if (OnFoot(s.X, s.Z)) continue;
            onlyByLeap++;
            var (cx, cy) = map.WorldToCell(s.X, s.Z);
            Assert.True(byLeap[cy * map.Width + cx], $"{s.Id} cannot be reached");
        }
        Assert.True(onlyByLeap >= 20, $"only {onlyByLeap} spots need a leap");
        foreach (var s in Map.Spots.Where(s => s.Trial?.Goal != null))
        {
            var (gx, gz) = s.Trial!.Goal!.Value;
            var path = Pathfinder.FindPath(map, s.X, s.Z, gx, gz, 20000);
            Assert.True(path.Count > 0 && double.Hypot(path[^1].x - gx, path[^1].z - gz) < 1.5, $"{s.Id}: the goal is cut off");
        }
    }

    [Fact]
    public void LeapPockets_AreOnlyTheCutOffPiecesAroundALanding()
    {
        // Cột 10 là vách: bên trái 10x50 ô cắt rời, bên phải là đất liền rộng hơn 5000 ô.
        const int w = 200, h = 50;
        var flags = new byte[w * h];
        for (int y = 0; y < h; y++) flags[y * w + 10] = PathingMap.NoWalkBit;
        var map = new PathingMap(w, h, 0, 0, 32, flags);
        var (ax, az) = map.CellToWorld(50, 20);
        var (bx, bz) = map.CellToWorld(3, 20);
        var one = new ExplorationMap(Array.Empty<DiscoveryRegion>(), new[] { new LeapSpot("a", "r", ax, az, bx, bz) }, Array.Empty<SpiritVein>());
        var pockets = ExplorationRules.LeapPockets(map, one);
        Assert.Equal(500, pockets.Count);
        Assert.All(pockets, c => Assert.True(c.cx < 10));
        Assert.Equal(5000, ExplorationRules.MaxPocketCells);
    }

    [Fact]
    public void Landing_NeedsToStandAtOneEndAndAimAtTheOther()
    {
        var l = Map.Leaps.MaxBy(l => l.Meters)!;
        Assert.Equal((l.Bx, l.Bz), Map.Landing(l.Ax, l.Az, l.Bx, l.Bz));
        Assert.Equal((l.Ax, l.Az), Map.Landing(l.Bx, l.Bz, l.Ax, l.Az));
        double ux = (l.Bx - l.Ax) / l.Meters, uz = (l.Bz - l.Az) / l.Meters;
        Assert.Equal((l.Bx, l.Bz), Map.Landing(l.Ax - uz * 2.4, l.Az + ux * 2.4, l.Bx, l.Bz));
        Assert.Null(Map.Landing(l.Ax - uz * 2.6, l.Az + ux * 2.6, l.Bx, l.Bz));
        Assert.Null(Map.Landing(l.Ax, l.Az, l.Ax - ux * 5, l.Az - uz * 5));     // nhắm ngược lại: nhảy như thường
    }

    [Theory]
    [InlineData(8, 5)]
    [InlineData(20, 5)]
    [InlineData(32, 8)]
    public void LeapPeak_IsFiveMetersOrAQuarterOfTheDistance(double meters, double peak)
        => Assert.Equal(peak, ExplorationRules.LeapPeak(meters));

    private static readonly SkillDefinition KhinhCong = new()
    {
        Id = "kc", Name = "Khinh Công", Range = 12,
        Effects = { new SkillEffectDef { Kind = SkillEffectKind.Dash, DashDistance = 12, DashSpeed = 24, DashJumpHeight = 5 } }
    };

    /// <summary>Hai bờ đất với con sông rộng 30 m (cột ô 100 tới 160) ở giữa.</summary>
    private static PathingMap River()
    {
        var flags = new byte[200 * 200];
        for (int i = 0; i < flags.Length; i++)
            if (i % 200 is >= 100 and <= 160) flags[i] = 0x02;
        return new PathingMap(200, 200, -3200, -3200, 32, flags);
    }

    private static (CombatWorld world, CombatEntity hero) Duel()
    {
        var hero = new CombatEntity { Id = "p", Level = 1, IsPlayer = true, CurrentHp = 100, CurrentMp = 100 };
        hero.SkillLevels["kc"] = 1;
        var world = new CombatWorld(new Dictionary<string, SkillDefinition> { ["kc"] = KhinhCong }, new Random(1)) { EntitySource = () => new[] { hero } };
        world.Pathing = River();
        return (world, hero);
    }

    [Fact]
    public void Leap_FliesOverWaterToTheExactPoint_OrdinaryKhinhCongStopsAtTheBank()
    {
        var (world, hero) = Duel();
        var (bankX, bankZ) = world.Pathing!.CellToWorld(97, 100);
        var (farX, farZ) = world.Pathing.CellToWorld(164, 100);
        (hero.X, hero.Z) = (bankX, bankZ);
        Assert.True(world.TryCast(hero, KhinhCong, null, farX, farZ, out var plain, out var err), err);
        Assert.True(plain!.DashEndX < bankX + 2);
        for (int i = 0; i < 60; i++) world.Tick(1 / 30.0);

        (hero.X, hero.Z) = (bankX, bankZ);
        hero.SkillCooldowns.Clear();
        world.LeapLanding = (_, _, _) => (farX, farZ);
        Assert.True(world.TryCast(hero, KhinhCong, null, farX, farZ, out var leap, out err), err);
        double meters = farX - bankX;
        Assert.Equal((farX, farZ), (leap!.DashEndX, leap.DashEndZ));
        Assert.Equal(meters / 24, leap.DashSeconds, 6);
        Assert.Equal((33.5, 8.375), (meters, leap.DashJumpHeight));
        Assert.Equal(meters / 24, hero.EvadeTimer, 6);
        world.Tick(leap.DashSeconds / 2);
        Assert.Equal(bankX + meters / 2, hero.X, 3);
        world.Displace(hero, 0, 5, 1);                                          // bị đẩy giữa sông: vẫn bay tiếp
        for (int i = 0; i < 60; i++) world.Tick(1 / 30.0);
        Assert.Equal((farX, farZ), (hero.X, hero.Z));
        Assert.False(hero.IsDisplaced);
    }

    [Fact]
    public void Leap_IsDroppedWhenTheFlyerIsTakenElsewhere()
    {
        var (world, hero) = Duel();
        (hero.X, hero.Z) = world.Pathing!.CellToWorld(97, 100);
        var far = world.Pathing.CellToWorld(164, 100);
        world.LeapLanding = (_, _, _) => far;
        Assert.True(world.TryCast(hero, KhinhCong, null, far.gx, far.gz, out _, out var err), err);
        world.Tick(.1);
        var home = world.Pathing.CellToWorld(20, 20);
        (hero.X, hero.Z) = home;
        for (int i = 0; i < 60; i++) world.Tick(1 / 30.0);
        Assert.Equal((home.gx, home.gz), (hero.X, hero.Z));
        Assert.False(hero.IsDisplaced);
    }

    private static RepeatableQuestEnv Env() => new()
    {
        Prog = new ProgressionState(), Inv = new Inventory(), Hero = new CombatEntity { Id = "p", Level = 10, IsPlayer = true }, Rng = new Random(7),
        ResolveItem = _ => null, IsStackable = _ => true, UnitName = id => id
    };

    private static DiscoverySpot Spot(string kind) => Map.Spots.First(s => s.Kind == kind);

    [Fact]
    public void Claim_GivesEachRewardOnce()
    {
        var env = Env();
        long Bac() => env.Inv.Silver + env.Inv.Gold * 1000L;
        long before = Bac();
        Assert.True(ExplorationRules.Claim(env, Spot("ruong"), (s, t) => $"{s}{t}", out _));
        Assert.Equal(1000, Bac() - before);
        Assert.Equal(3, env.Prog.CraftResources.Values.Sum());
        Assert.True(ExplorationRules.Claim(env, Spot("hang"), (_, _) => "", out _));
        Assert.Equal(1, env.Prog.Exploration.Pages);
        Assert.True(ExplorationRules.Claim(env, Spot("cao_nhan"), (_, _) => "", out _));
        Assert.Equal(300, env.Prog.DanhVong);
        var region = Map.Regions[0];
        Assert.False(ExplorationRules.VistaOpen(env.Prog, region));
        Assert.True(ExplorationRules.Claim(env, region.Spots.Single(s => s.Kind == "vong_canh"), (_, _) => "", out _));
        Assert.True(ExplorationRules.VistaOpen(env.Prog, region));
        foreach (string kind in new[] { "ruong", "hang", "cao_nhan", "vong_canh" })
            Assert.False(ExplorationRules.Claim(env, Spot(kind), (_, _) => "", out _));
        Assert.Equal((1000L, 3, 1, 300), (Bac() - before, env.Prog.CraftResources.Values.Sum(), env.Prog.Exploration.Pages, env.Prog.DanhVong));
        Assert.Equal(4, env.Prog.Exploration.Found.Count);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(6, 5)]
    [InlineData(11, 8)]
    [InlineData(20, 16)]
    public void Exchange_CostsPagesByTier(int tome, int cost)
    {
        var p = new ProgressionState();
        p.Exploration.Pages = cost - 1;
        Assert.False(ExplorationRules.Exchange(p, tome, out _));
        Assert.Equal(cost - 1, p.Exploration.Pages);
        p.Exploration.Pages = cost + 20;
        Assert.True(ExplorationRules.Exchange(p, tome, out _));
        Assert.Equal((20, 1), (p.Exploration.Pages, JianghuTomeRules.Level(p, tome)));
        Assert.False(ExplorationRules.Exchange(p, tome, out _));
        Assert.Equal(20, p.Exploration.Pages);
        Assert.False(ExplorationRules.Exchange(p, 21, out _));
    }

    [Fact]
    public void State_SurvivesSaving_AndOldSavesStartEmpty()
    {
        var p = new ProgressionState();
        Assert.True(ExplorationRules.Visit(p, "nga_my"));
        Assert.False(ExplorationRules.Visit(p, "nga_my"));
        p.Exploration.Pages = 2;
        var back = JsonSerializer.Deserialize<ProgressionState>(JsonSerializer.Serialize(p))!;
        Assert.Equal(new[] { "nga_my" }, back.Exploration.Visited);
        Assert.Equal(2, back.Exploration.Pages);
        Assert.Empty(JsonSerializer.Deserialize<ProgressionState>("{\"ChuyenSinh\":3}")!.Exploration.Found);
    }
}
