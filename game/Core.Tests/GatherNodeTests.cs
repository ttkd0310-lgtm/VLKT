using Xunit;
namespace VLKT.Core.Tests;

public class GatherNodeTests
{
    [Fact]
    public void FiftyRegionsTwoFixedNodesEachInsideTheirRect()
    {
        Assert.Equal(50, GatherNodes.Regions.Length);
        var nodes = GatherNodes.Layout().ToArray();
        Assert.Equal(100, nodes.Length);
        Assert.Equal(100, nodes.Select(n => n.Id).Distinct().Count());
        foreach (var n in nodes)
        {
            var r = n.Region;
            Assert.InRange(n.X * 64, r.MinX, r.MaxX);
            Assert.InRange(-n.Z * 64, r.MinY, r.MaxY);
        }
        // Cùng kết quả mỗi lần (máy chủ và cửa sổ chỉ đường phải khớp nhau).
        Assert.Equal(nodes, GatherNodes.Layout().ToArray());
        // zT: Khai Khoáng cấp 1, Hg: Hái Thuốc cấp 10.
        Assert.Equal((-24480.0, -29248.0), (GatherNodes.Regions[0].MinX, GatherNodes.Regions[0].MinY));
        Assert.Equal(("KjFc", 10, 26144.0), (GatherNodes.Regions[^1].Skill.Key, GatherNodes.Regions[^1].Tier, GatherNodes.Regions[^1].MinX));
    }

    [Fact]
    public void LayoutAvoidsUnwalkableSpots()
    {
        var nodes = GatherNodes.Layout((x, z) => x * 64 > -24000).Where(n => n.Region.Tier == 1 && n.Region.SkillIndex == 0);
        Assert.All(nodes, n => Assert.True(n.X * 64 > -24000));
    }

    [Fact]
    public void LevelGatesTiersAndGatheringLevelsUp()
    {
        var p = new ProgressionState();
        var rng = new Random(5);
        var t1 = GatherNodes.Regions.First(r => r.Skill.Key == "Eitn" && r.Tier == 1);
        var t2 = GatherNodes.Regions.First(r => r.Skill.Key == "Eitn" && r.Tier == 2);
        Assert.False(GatherNodes.Gather(p, t2, rng, "x", out var msg));
        Assert.Contains("đào khoáng", msg);
        int gathered = 0;
        while (GatherNodes.Level(p, "Eitn") == 1)
        {
            int before = p.CraftResources.GetValueOrDefault("Eitn:1");
            Assert.True(GatherNodes.Gather(p, t1, rng, "Tinh Thiết", out _));
            int got = p.CraftResources["Eitn:1"] - before;
            Assert.InRange(got, 1, 3);
            gathered += got;
        }
        // me[1] = 10, mỗi nguyên liệu cấp 1 cho 2 thành thục.
        Assert.InRange(gathered, 5, 7);
        Assert.Equal(0, GatherNodes.Experience(p, "Eitn"));
        Assert.True(GatherNodes.Gather(p, t2, rng, "x", out _));
    }

    [Fact]
    public void QuantityMatchesJassOdds()
    {
        var rng = new Random(9);
        var counts = new int[4];
        for (int i = 0; i < 20000; i++) counts[GatherNodes.RollQuantity(rng)]++;
        Assert.Equal(0, counts[0]);
        Assert.InRange(counts[3] / 20000.0, 0.08, 0.12);
        Assert.InRange(counts[1] / 20000.0, 0.42, 0.48);
    }

    [Fact]
    public void LevelTenStopsGainingExperience()
    {
        var p = new ProgressionState();
        p.GatherLevels["KjFc"] = 10;
        var r = GatherNodes.Regions.First(x => x.Skill.Key == "KjFc" && x.Tier == 10);
        Assert.True(GatherNodes.Gather(p, r, new Random(1), "x", out _));
        Assert.Equal(10, GatherNodes.Level(p, "KjFc"));
        Assert.Equal(0, GatherNodes.Experience(p, "KjFc"));
    }

    [Fact]
    public void WorkAnimationRepeatsAttackClipAndLabelNamesTheVerb()
    {
        var clips = GatherNodes.Skills.Select(GatherNodes.WorkAnimState).ToArray();
        Assert.Equal(new[] { "Clip:Attack+*1", "Clip:Attack+*1", "Clip:Spell Channel+*1", "Clip:Spell Channel+*1", "Clip:Spell Channel+*1" }, clips);
        Assert.All(clips, c => Assert.True(GatherNodes.IsWorkAnimState(c)));
        Assert.False(GatherNodes.IsWorkAnimState("Clip:Attack*1"));
        Assert.Equal("Đang đào khoáng", GatherNodes.WorkLabel(GatherNodes.Skills[0]));
    }
}
