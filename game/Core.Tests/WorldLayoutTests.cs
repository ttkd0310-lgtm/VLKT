using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Bố cục "thế giới liền mạch". Gọi thẳng layout thay vì đặt WorldLayout.Active, vì các test chạy song song.</summary>
public class WorldLayoutTests
{
    private static readonly WorldLayout L = WorldLayout.Expanded;
    private static readonly string RawDir = TestPaths.RawDir;

    [Fact]
    public void Default_IsOriginalMap()
    {
        Assert.Null(WorldLayout.Active);
        Assert.Equal((-316.0, 328.0), WorldLayout.Map(-316, 328));
        Assert.Equal((-316.0, 328.0), WorldLayout.ForSave(-316, 328));
    }

    [Theory]
    // Dời (ô đông, ô bắc): Biện Kinh 366, 652. Thiếu Lâm 305, 803. Nga My 25, 721. Võ Đang 12, 738. Dương Môn -37, 908. Giang Tân 212, 579.
    [InlineData(-316, 328, 416, -976)]
    [InlineData(-71, 323, 539, -1283)]
    [InlineData(246, 238, 296, -1204)]
    [InlineData(13, 212, 37, -1264)]
    [InlineData(182, 425, 108, -1391)]
    [InlineData(-442.75, 170.75, -18.75, -987.25)]
    // Điểm Thương Sơn 171, 662. Côn Lôn -176, 525.
    [InlineData(280, 400, 622, -924)]
    [InlineData(200, -180, -152, -1230)]
    // Phó bản không dời
    [InlineData(-300, 60, -300, 60)]
    public void Forward_MovesPointsWithTheirRegion_AndBackwardReturns(double x, double z, double nx, double nz)
    {
        Assert.Equal((nx, nz), L.Forward(x, z));
        Assert.Equal((nx, nz), L.Forward(nx, nz));     // đổi hai lần vẫn vậy
        Assert.Equal((x, z), L.Backward(nx, nz));
        Assert.Equal((x, z), L.BackwardClamped(nx, nz));
    }

    [Fact]
    public void Save_OnJoiningLand_UsesNearestRegionOnOriginalMap()
    {
        // Ô (434, 792) nằm giữa Biện Kinh và Nga My.
        double x = 434 * 2 - 480, z = 480 - 792 * 2;
        Assert.Equal((x, z), L.Backward(x, z));
        var (sx, sz) = L.BackwardClamped(x, z);
        Assert.Equal((-344.0, 218.0), (sx, sz));
        Assert.Contains(L.Blocks, b => b.ContainsSrc((sx + 480) / 2, (480 - sz) / 2));
    }

    [Fact]
    public void Blocks_DoNotOverlapEachOtherOrTheOldMap()
    {
        foreach (var a in L.Blocks)
        {
            Assert.True(a.DstY > WorldLayout.SourceTiles && a.DstY + a.Height <= L.TilesY && a.DstX >= 0 && a.DstX + a.Width <= L.TilesX);
            foreach (var b in L.Blocks.Where(b => b != a))
                Assert.True(a.DstX + a.Width <= b.DstX || b.DstX + b.Width <= a.DstX || a.DstY + a.Height <= b.DstY || b.DstY + b.Height <= a.DstY);
        }
    }

    [Fact]
    public void RealMap_GatesBetweenJoinedRegionsBecomeRoads_OthersMoveWithTheirRegion()
    {
        var raw = MapPortals.LoadRawPoints(RawDir);
        if (raw.Count == 0) return;
        var moved = MapPortals.ForLayout(raw, L);
        Assert.Equal(raw.Count - 28, moved.All.Count);
        var east = moved.All.Single(p => p.Id == "A->D7");
        var before = raw.Single(p => p.Id == "A->D7");
        Assert.Equal((before.SrcX + 732, before.SrcZ - 1304), (east.SrcX, east.SrcZ));

        if (LoadMap() is not { } map) return;
        var bad = moved.All.Where(p => !map.IsWalkable(p.DstX, p.DstZ) && RawWalkable(raw, p.Id)).Select(p => p.Id).ToList();
        Assert.True(bad.Count == 0, "destinations inside walls: " + string.Join(", ", bad));
    }

    [Fact]
    public void RealMap_JoinedRegionsAreOneWalkableLand()
    {
        if (LoadMap() is not { } map) return;
        var raw = MapPortals.LoadRawPoints(RawDir);
        var region = Flood(map, raw, "P->D2");
        foreach (string gate in L.RemovedPortals)
        {
            var p = raw.Single(q => q.Id == gate);
            foreach (var (x, z) in new[] { L.Forward(p.SrcX, p.SrcZ), L.Forward(p.DstX, p.DstZ) })
            {
                var (sx, sz) = map.SnapToWalkable(x, z, 8);
                var (cx, cy) = map.WorldToCell(sx, sz);
                Assert.True(region[cy * map.Width + cx], $"{gate} ({x:0.0}, {z:0.0}) is cut off");
            }
        }
        // Lối đi không thông ra biên hay sang map cũ
        for (int i = 0; i < region.Length; i++)
        {
            if (!region[i]) continue;
            double tx = i % map.Width / 4.0, ty = i / map.Width / 4.0;
            double d = Math.Min(L.Blocks.Min(b => WorldLayout.RectDistance(b, tx, ty)),
                L.Roads.Min(r => r.Distance(tx, ty) - r.HalfWidth - 2));
            Assert.True(d <= .5, $"walkable tile {tx}, {ty} outside the regions and roads");
        }
    }

    [Theory]
    [InlineData("P->D2")]
    [InlineData("w->Dg")]
    [InlineData("N->DF")]
    [InlineData("f->DE")]
    [InlineData("h->DA")]
    [InlineData("Q->D9")]
    [InlineData("r->DL")]
    [InlineData("u->DV")]
    [InlineData("t->DO")]
    [InlineData("S8->Sz")]
    [InlineData("Y->DX")]
    [InlineData("Dh->D5")]
    [InlineData("ln->gk")]
    [InlineData("HX->HC")]
    public void RealMap_PathfinderWalksFromOneRegionToTheOther(string gate)
    {
        if (LoadMap() is not { } map) return;
        var p = MapPortals.LoadRawPoints(RawDir).Single(q => q.Id == gate);
        var (ax, az) = L.Forward(p.SrcX, p.SrcZ);
        var (bx, bz) = L.Forward(p.DstX, p.DstZ);
        (ax, az) = map.SnapToWalkable(ax, az, 8);
        (bx, bz) = map.SnapToWalkable(bx, bz, 8);
        foreach (var ((sx, sz), (gx, gz)) in new[] { ((ax, az), (bx, bz)), ((bx, bz), (ax, az)) })
        {
            var path = SeamlessRoads.FindPath(map, L, sx, sz, gx, gz);
            Assert.NotEmpty(path);
            Assert.True(double.Hypot(path[^1].x - gx, path[^1].z - gz) < 1.5, $"stopped at {path[^1]}");
        }
    }

    [Theory]
    // Điểm đi Xa Phu (chỉ số JASS): từ môn phái này chạy bộ một mạch tới môn phái kia
    [InlineData(1, 2)]   // Thiếu Lâm -> Dương Môn
    [InlineData(2, 4)]   // Dương Môn -> Võ Đang
    [InlineData(4, 3)]   // Võ Đang -> Nga My
    [InlineData(3, 2)]   // Nga My -> Dương Môn
    [InlineData(1, 13)]  // Thiếu Lâm -> Đại Lý
    [InlineData(13, 11)] // Đại Lý -> Phượng Tường: đi hết bề ngang thế giới
    public void RealMap_OneOrderWalksAcrossSeveralRegions(int from, int to)
    {
        if (LoadMap() is not { } map) return;
        (double x, double z) At(int f)
        {
            var p = XaPhuTeleport.ForJassIndex(f)!.Points[0];
            var (x, z) = L.Forward(p.X, p.Z);
            return map.SnapToWalkable(x, z, 8);
        }
        foreach (var (a, b) in new[] { (At(from), At(to)), (At(to), At(from)) })
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var path = SeamlessRoads.FindPath(map, L, a.x, a.z, b.x, b.z);
            Console.WriteLine($"{from}->{to} {watch.ElapsedMilliseconds} ms, {path.Count} points");
            Assert.True(SeamlessRoads.Reaches(map, path, b.x, b.z), $"stopped at {path[^1]}, wanted {b}");
        }
    }

    [Fact]
    public void RealMap_WalkersNeverRubAgainstACornerForever()
    {
        if (LoadMap() is not { } map) return;
        // Người đi đứng ở mép ô chứ không phải tâm ô: 200 chuyến giữa các điểm khám phá, mỗi bước 0,15 m như host.
        var spots = ExplorationMap.Load(TestPaths.ContentDir, L).Spots.Where(s => s.RegionId != "dao_hoa_dao").ToList();
        var random = new Random(7);
        var stuck = new System.Collections.Generic.List<string>();
        int trips = 0;
        while (trips < 200)
        {
            var goal = spots[random.Next(spots.Count)];
            var road = L.Roads[random.Next(L.Roads.Count)];
            double x = road.X1 * 2 - 480 + random.Next(-6, 7) * .5, z = 480 - road.Y1 * 2 + random.Next(-6, 7) * .5;
            if (!map.IsWalkable(x, z)) continue;
            trips++;
            var path = SeamlessRoads.FindPath(map, L, x, z, goal.X, goal.Z);
            string trip = $"{x},{z} -> {goal.Id}";
            int still = 0;
            foreach (var (tx, tz) in path)
                while (still < 10 && double.Hypot(tx - x, tz - z) is var left && left >= LocalMovePredictor.WaypointReach)
                {
                    double step = Math.Min(left, .15);
                    map.TryResolveStep(x, z, x + (tx - x) / left * step, z + (tz - z) / left * step, PathingMap.DefaultActorRadius, out double nx, out double nz);
                    still = double.Hypot(nx - x, nz - z) < step * .3 ? still + 1 : 0;
                    (x, z) = (nx, nz);
                }
            if (still >= 10) stuck.Add($"{trip} at {x:0.0},{z:0.0}");
        }
        Console.WriteLine($"{trips} trips, {stuck.Count} stuck");
        Assert.True(stuck.Count == 0, $"{stuck.Count}/{trips} stuck: {string.Join("; ", stuck.Take(8))}");
    }

    [Fact]
    public void RealMap_OneOrderFromTheCityReachesEverySectAndTheIslandDock()
    {
        if (LoadMap() is not { } map) return;
        var build = System.Diagnostics.Stopwatch.StartNew();
        SeamlessRoads.Prepare(map, L);
        Console.WriteLine($"network {build.ElapsedMilliseconds} ms");
        (double x, double z) At(double x, double z) { (x, z) = L.Forward(x, z); return map.SnapToWalkable(x, z, 8); }
        var plaza = At(-316, 328);
        var bad = new System.Collections.Generic.List<string>();
        double slowest = 0;
        void Check(string name, (double x, double z) a, (double x, double z) b)
        {
            var end = FerryRide.Dock(L, a, b) ?? b;   // Thúy Yên ở Đào Hoa Đảo: tới bến rồi đi thuyền
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var path = SeamlessRoads.FindPath(map, L, a.x, a.z, b.x, b.z);
            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            if (!SeamlessRoads.Reaches(map, path, end.x, end.z)) bad.Add($"{name}: stopped at tile ({(path[^1].x + 480) / 2:0.0}, {(480 - path[^1].z) / 2:0.0})");
        }
        for (int f = 1; f <= 13; f++)
            foreach (var p in XaPhuTeleport.ForJassIndex(f)!.Points)
            {
                if (!L.Blocks.Any(b => b.ContainsSrc((p.X + 480) / 2, (480 - p.Z) / 2))) continue;
                var there = At(p.X, p.Z);
                Check($"to {f}", plaza, there);
                Check($"from {f}", there, plaza);
            }
        Console.WriteLine($"slowest order {slowest:0} ms");
        Assert.True(bad.Count == 0, string.Join("; ", bad));
        // Bấm vào chỗ không đứng được (ô (640, 700) trong Đại Lý bị chặn bốn phía) thì tới sát bên
        var beside = SeamlessRoads.FindPath(map, L, plaza.x, plaza.z, 640 * 2 - 480, 480 - 700 * 2)[^1];
        Assert.InRange(double.Hypot(beside.x - 800, beside.z + 920), 0, 12);
        Assert.True(slowest < 60, $"an order took {slowest:0} ms");   // khung hình phải dưới 0,1 giây
    }

    [Fact]
    public void RealMap_StopsSkipTheRoadsInsideOneRegionAndOnTheOldMap()
    {
        if (LoadMap() is not { } map) return;
        Assert.Empty(SeamlessRoads.Stops(map, L, (416, -976), (434, -992)));     // cùng ở Biện Kinh
        Assert.Empty(SeamlessRoads.Stops(map, L, (416, -976), (-300, 60)));      // đích ở map cũ
        // Biện Kinh -> Dương Môn: ra cổng tây bắc, qua hai ngã tư, tới cổng đông Dương Môn
        Assert.Equal(new[] { (280.0, -1081.0), (272, -1106), (160, -1106), (160, -1208), (160, -1360), (130, -1360) },
            SeamlessRoads.Stops(map, L, (284, -1072), (108, -1391)));
    }

    [Fact]
    public void RealMap_JoiningLandMeetsRegionEdges_AndRegionsKeepTheirHeights()
    {
        if (LoadTerrain() is not { } src) return;
        var t = SeamlessTerrain.Build(src, L, new[] { "Adrg" });
        Assert.Equal((L.TilesX + 1, L.TilesY + 1), (t.Width, t.Height));
        foreach (var b in L.Blocks)
            for (int y = 0; y <= b.Height; y += 7)
                for (int x = 0; x <= b.Width; x += 7)
                    Assert.Equal(src.GroundHeight[(b.SrcY + y) * src.Width + b.SrcX + x], t.GroundHeight[(b.DstY + y) * t.Width + b.DstX + x]);
        // Trên mọi lối đi: luôn cao hơn mặt nước (-217,6), và độ dốc giữa hai đỉnh kề nhau luôn đi được (dưới 1 m trên 2 m).
        foreach (var r in L.Roads)
        {
            double prev = double.NaN, len = double.Hypot(r.X2 - r.X1, r.Y2 - r.Y1);
            for (double s = 0; s <= len; s += 1)
            {
                double h = SeamlessTerrain.SampleHeight(t, r.X1 + (r.X2 - r.X1) * s / len, r.Y1 + (r.Y2 - r.Y1) * s / len);
                // Ngũ Độc là vùng lội nước nên đầu đường ở mép vùng cũng ngập như trong vùng.
                double tx = r.X1 + (r.X2 - r.X1) * s / len, ty = r.Y1 + (r.Y2 - r.Y1) * s / len;
                if (L.Blocks.Min(b => WorldLayout.RectDistance(b, tx, ty)) > 2)
                    Assert.True(h > -217, $"height {h:0} is under water at {s:0} of road {r}");
                if (!double.IsNaN(prev)) Assert.True(Math.Abs(h - prev) < 64, $"step {h - prev:0} at {s:0} of road {r}");
                prev = h;
            }
        }
    }

    [Fact]
    public void RealMap_EachRoadLeadsThroughItsOwnGate()
    {
        // Mọi vùng thông nhau vẫn có thể là nhờ đi vòng: từng cổng phải thông thẳng ra con đường thay nó.
        if (LoadMap() is not { } map) return;
        foreach (var p in MapPortals.LoadRawPoints(RawDir).Where(p => L.RemovedPortals.Contains(p.Id)))
        {
            var (x, z) = L.Forward(p.DstX, p.DstZ);
            var road = L.Roads.MinBy(r => Math.Min(r.Distance((x + 480) / 2, (480 - z) / 2), 99))!;
            var block = L.Blocks.Single(b => b.ContainsDst((x + 480) / 2, (480 - z) / 2));
            // Điểm giữa đường, cách mép vùng 3 ô
            var (ox, oy) = Enumerable.Range(0, 400).Select(i => i / 400.0)
                .Select(t => (road.X1 + (road.X2 - road.X1) * t, road.Y1 + (road.Y2 - road.Y1) * t))
                .MinBy(q => Math.Abs(WorldLayout.RectDistance(block, q.Item1, q.Item2) - 3));
            (x, z) = map.SnapToWalkable(x, z, 8);
            var path = Pathfinder.FindPath(map, ox * 2 - 480, 480 - oy * 2, x, z, 3000);
            Assert.True(SeamlessRoads.Reaches(map, path, x, z), $"{p.Id} is closed: from tile ({ox:0}, {oy:0}) to ({x:0}, {z:0})");
        }
    }

    [Fact]
    public void RealMap_EverythingWalkableToOnTheOldMapStaysWalkableTo()
    {
        string file = Path.Combine(RawDir, "world-spawns.json");
        if (LoadMap() is not { } map || PathingMap.LoadFromRaw(RawDir) is not { } old || !File.Exists(file)) return;
        var points = new System.Collections.Generic.List<(string name, double x, double z)>();
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        foreach (string kind in new[] { "npcs", "worldCreeps", "worldBosses" })
            foreach (var e in doc.RootElement.GetProperty(kind).EnumerateArray())
                points.Add((kind, e.GetProperty("x").GetDouble() / 64, -e.GetProperty("y").GetDouble() / 64));
        points.AddRange(XaPhuAreas.All.Select(a => (a.Id, a.Point.X, a.Point.Z)));
        for (int f = 1; f <= 13; f++) points.AddRange(XaPhuTeleport.ForJassIndex(f)!.Points.Select(p => ($"xa phu {f}", p.X, p.Z)));
        foreach (var r in Story().Regions) points.Add(($"story {r.Rect}", r.CenterWorld.X, r.CenterWorld.Z));

        // Phần đất chính của mỗi vùng trên map gốc: loang từ các cổng nay đã thành đường.
        var raw = MapPortals.LoadRawPoints(RawDir);
        var gates = raw.Where(p => L.RemovedPortals.Contains(p.Id)).ToList();
        var before = Flood(old, gates.Select(p => (p.DstX, p.DstZ)));
        var after = Flood(map, raw, "P->D2");
        bool On(PathingMap m, bool[] land, double x, double z)
        {
            (x, z) = m.SnapToWalkable(x, z, 6);
            var (cx, cy) = m.WorldToCell(x, z);
            return land[cy * m.Width + cx];
        }
        int joined = 0;
        foreach (var (name, x, z) in points)
        {
            if (!On(old, before, x, z)) continue;
            joined++;
            var (nx, nz) = L.Forward(x, z);
            Assert.True(On(map, after, nx, nz), $"{name} ({x:0}, {z:0}) is cut off at ({nx:0}, {nz:0})");
        }
        Assert.True(joined > 600, $"only {joined} points checked");
    }

    [Fact]
    public void RemovedGates_CarryNoStoryStep()
    {
        // Bước cốt truyện đặt trên ô cổng sẽ kẹt nếu cổng đó thành đường đi vòng qua được.
        var raw = MapPortals.LoadRawPoints(RawDir);
        var regions = Story().Regions;
        Assert.NotEmpty(regions);
        foreach (var p in raw.Where(p => L.RemovedPortals.Contains(p.Id)))
            Assert.DoesNotContain(regions, r => r.ContainsWorld(p.SrcX, p.SrcZ) || r.ContainsWorld(p.DstX, p.DstZ));
    }

    [Fact]
    public void RealMap_FerryCarriesBothWaysBetweenTheIslandAndTheMainland()
    {
        if (LoadMap() is not { } map) return;
        var portals = MapPortals.ForLayout(MapPortals.LoadRawPoints(RawDir), L);
        var terrain = LoadTerrain() is { } src ? SeamlessTerrain.Build(src, L, new[] { "Adrg" }) : null;
        var ferry = Assert.Single(L.Ferries);
        foreach (var (id, back) in new[] { (ferry.OutPortal, ferry.BackPortal), (ferry.BackPortal, ferry.OutPortal) })
        {
            var portal = portals.All.Single(p => p.Id == id);
            var landing = portals.All.Single(p => p.Id == back);
            // Lệnh đi sang bờ kia dẫn tới đúng ô cổng ở bến bên này
            var (sx, sz) = (landing.DstX, landing.DstZ);
            var dock = FerryRide.Dock(L, (sx, sz), (portal.DstX, portal.DstZ));
            Assert.NotNull(dock);
            var walk = SeamlessRoads.FindPath(map, L, sx, sz, portal.DstX, portal.DstZ);
            Assert.True(portal.Contains(walk[^1].x, walk[^1].z), $"{id}: walked to {walk[^1]}, dock is at ({portal.SrcX}, {portal.SrcZ})");

            var ride = FerryRide.Board(L, portal)!;
            Assert.InRange(ride.Seconds, 5, 25);
            Assert.True(portal.Contains(ride.X, ride.Z));
            for (double t = 0; !ride.Done; t += .1)
            {
                Assert.True(t < 30);
                var before = (ride.X, ride.Z);
                ride.Advance(.1);
                Assert.True(double.Hypot(ride.X - before.X, ride.Z - before.Z) <= FerryRide.MetersPerSecond * .1 + 1e-9);
                double tx = (ride.X + 480) / 2, ty = (480 - ride.Z) / 2;
                // Giữa hai bến luôn là mặt nước
                if (terrain != null && ferry.Points.Skip(1).SkipLast(1).Any(p => double.Hypot(p.X - tx, p.Y - ty) < 1))
                    Assert.True(SeamlessTerrain.SampleHeight(terrain, tx, ty) < -217.6, $"aground at tile {tx:0}, {ty:0}");
            }
            Assert.True(double.Hypot(ride.X - portal.DstX, ride.Z - portal.DstZ) < 10);
        }
        Assert.Null(FerryRide.Dock(L, (416, -976), (434, -992)));
        Assert.Null(FerryRide.Dock(L, (416, -976), (-300, 60)));       // hang động ở map cũ
        Assert.Null(FerryRide.Board(null, portals.All[0]));
    }

    private static StoryQuestCatalog Story() => StoryQuestCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.ContentDir, "story-quests.json")));

    private static bool RawWalkable(System.Collections.Generic.List<MapPortal> raw, string id)
    {
        var p = raw.Single(q => q.Id == id);
        return PathingMap.LoadFromRaw(RawDir)!.IsWalkable(p.DstX, p.DstZ);
    }

    internal static PathingMap? LoadMap()
    {
        if (PathingMap.LoadFromRaw(RawDir) is not { } m) return null;
        return new PathingMap(L.TilesX * 4, L.TilesY * 4, m.OffsetX, m.OffsetY, m.CellWc3Size, SeamlessTerrain.BuildPathing(m.Flags, L));
    }

    [Theory]
    [InlineData("Sai phiên bản/giao thức/dữ liệu! Host=1.0/p9/lm1/ABCD, bạn=1.0/p9/ABCD", true)]
    [InlineData("Sai phiên bản/giao thức/dữ liệu! Host=1.0/p9/ABCD, bạn=1.0/p9/lm1/ABCD", false)]
    [InlineData("Sai phiên bản/giao thức/dữ liệu! Host=1.0/p9/lm2/ABCD, bạn=1.0/p9/ABCD", true)]
    [InlineData("Phòng đã đủ người.", null)]
    public void HostUsesLayout_ReadsTheHostSideOfARejection(string message, bool? expected)
        => Assert.Equal(expected, WorldLayout.HostUsesLayout(message));

    internal static bool[] Flood(PathingMap map, System.Collections.Generic.List<MapPortal> raw, string gate)
    {
        var p = raw.Single(q => q.Id == gate);
        return Flood(map, new[] { L.Forward(p.SrcX, p.SrcZ) });
    }

    internal static bool[] Flood(PathingMap map, System.Collections.Generic.IEnumerable<(double x, double z)> starts)
    {
        var seen = new bool[map.Width * map.Height];
        var stack = new System.Collections.Generic.Stack<int>();
        foreach (var (x, z) in starts)
        {
            var (sx, sz) = map.SnapToWalkable(x, z, 8);
            var (cx, cy) = map.WorldToCell(sx, sz);
            stack.Push(cy * map.Width + cx);
        }
        while (stack.Count > 0)
        {
            int i = stack.Pop();
            if (seen[i] || (map.Flags[i] & PathingMap.NoWalkBit) != 0) continue;
            seen[i] = true;
            int px = i % map.Width;
            if (px > 0) stack.Push(i - 1);
            if (px < map.Width - 1) stack.Push(i + 1);
            if (i >= map.Width) stack.Push(i - map.Width);
            if (i + map.Width < seen.Length) stack.Push(i + map.Width);
        }
        return seen;
    }

    private static TerrainLayers? LoadTerrain()
    {
        string json = Path.Combine(RawDir, "terrain.json"), bin = Path.Combine(RawDir, "terrain.bin");
        if (!File.Exists(json) || !File.Exists(bin)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(json));
        var t = TerrainLayers.Allocate(doc.RootElement.GetProperty("cellsX").GetInt32(), doc.RootElement.GetProperty("cellsY").GetInt32(), false);
        byte[] raw = File.ReadAllBytes(bin);
        int n = t.Width * t.Height;
        Buffer.BlockCopy(raw, 0, t.GroundHeight, 0, n * 4);
        Buffer.BlockCopy(raw, n * 4, t.WaterLevel, 0, n * 4);
        int o = n * 8;
        foreach (var a in new[] { t.GroundTexture, t.GroundVariation, t.CliffTexture, t.LayerHeight, t.Flags }) { Array.Copy(raw, o, a, 0, n); o += n; }
        return t;
    }
}
