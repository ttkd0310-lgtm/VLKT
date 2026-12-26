using System;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class JoystickSteerTests
{
    /// <summary>Lưới 20 m × 20 m quanh gốc, tường dọc ở cột 24 (x = 2.0..2.5 m).</summary>
    private static PathingMap GridWithWall()
    {
        var flags = new byte[40 * 40];
        Array.Fill(flags, (byte)0x40);
        var map = new PathingMap(40, 40, -640, -640, 32.0, flags);
        for (int y = 0; y < 40; y++) map.Flags[y * 40 + 24] |= PathingMap.NoWalkBit;
        return map;
    }

    [Fact]
    public void OpenGround_GoesStraight()
    {
        var g = JoystickSteer.Goal(GridWithWall(), 0, 0, -1, 0);
        Assert.Equal(-JoystickSteer.ReachMeters, g!.Value.x, 6);
        Assert.Equal(0.0, g.Value.z, 6);
    }

    [Fact]
    public void DiagonalIntoWall_SlidesAlong_AndNeverCrosses()
    {
        var map = GridWithWall();
        var g = JoystickSteer.Goal(map, 1.5, 0, 1, 1);
        Assert.NotNull(g);
        Assert.True(g!.Value.x < 2.0);
        Assert.True(g.Value.z > 1.0);
        Assert.True(map.IsWalkable(g.Value.x, g.Value.z));
    }

    [Fact]
    public void NoMap_GoesStraightAtReach()
    {
        var g = JoystickSteer.Goal(null, 1, 2, 0, -3);
        Assert.NotNull(g);
        Assert.Equal(1.0, g!.Value.x, 6);
        Assert.Equal(2.0 - JoystickSteer.ReachMeters, g.Value.z, 6);
    }

    [Fact]
    public void ZeroDirection_HasNoGoal() => Assert.Null(JoystickSteer.Goal(null, 1, 2, 0, 0));

    [Fact]
    public void Pages_AreFiveSkillsEach_AndSkipEmptySlots()
    {
        var pages = TouchSkillPages.Build(k => k is not ("G" or "S"));
        Assert.Equal(2, pages.Count);
        Assert.Equal(new[] { "Q", "W", "E", "R", "D" }, pages[0]);
        Assert.Equal(new[] { "F", "Z", "X", "T" }, pages[1]);
        Assert.Equal(3, TouchSkillPages.Build(_ => true).Count);
        Assert.Single(TouchSkillPages.Build(_ => false));
    }
}
