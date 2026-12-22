using System.IO;
using System.Linq;
using VLKT.Core;
using Xunit;

public class XaPhuAreasTests
{
    private static readonly int[] SectCoach = { 8, 9, 65 };

    [Fact]
    public void SectCoachReachesTheNineOtherSectsIndirectly()
    {
        // Đứng cạnh Xa Phu Thiếu Lâm (-4160, -21568)
        var slots = XaPhuAreas.IndirectSlots(SectCoach, -65, 337);
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7, 66, 673, 756 }, slots);
    }

    [Fact]
    public void CityCoachHasEverySectDirectlySoOnlyWildAreasRemain()
        => Assert.Empty(XaPhuAreas.IndirectSlots(new[] { 700, 9, 65, 1, 2, 3, 4, 5, 6, 7, 66, 673, 756 }, -295, 337));

    [Fact]
    public void AreasAreUnique()
    {
        Assert.Equal(32, XaPhuAreas.All.Count);
        Assert.Equal(32, XaPhuAreas.All.Select(a => a.Id).Distinct().Count());
        Assert.Equal(32, XaPhuAreas.All.Select(a => a.Point).Distinct().Count());
    }

    [Fact]
    public void RealMap_AreasLandOnWalkableGroundAndGatesMatchPortals()
    {
        if (!File.Exists(Path.Combine(TestPaths.RawDir, "pathing-baked.bin"))) return;
        var map = PathingMap.LoadFromRaw(TestPaths.RawDir)!;
        var portals = MapPortals.LoadFromRaw(TestPaths.RawDir).All;
        foreach (var a in XaPhuAreas.All)
        {
            var (x, z) = map.SnapToWalkable(a.Point.X, a.Point.Z, 28);
            Assert.True(map.IsWalkable(x, z) && double.Hypot(x - a.Point.X, z - a.Point.Z) < 6, a.Name);
            if (a.Gate is { } g)
                Assert.True(portals.Any(p => (p.SrcX, p.SrcZ) == g && (p.DstX, p.DstZ) == a.Point), a.Name);
        }
    }
}
