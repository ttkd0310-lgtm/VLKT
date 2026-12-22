using System;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class HeightPatchTests
{
    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(1f, 0f, 0.1f)]
    [InlineData(-1.5f, 2f, 0.25f)]   // 0.1·(−1.5) + 0.2·2
    [InlineData(4f, 4f, 1.2f)]
    public void A_slope_is_followed_exactly(float x, float z, float expected)
    {
        var patch = new HeightPatch(8, 4f, (px, pz) => 0.1f * px + 0.2f * pz);
        Assert.Equal(expected, patch.At(x, z), 4);
    }

    [Fact]
    public void Between_samples_the_height_is_bilinear()
    {
        // Một ô 2×2 m: chỉ góc (+1, +1) cao 1 m.
        var patch = new HeightPatch(1, 1f, (x, z) => x > 0 && z > 0 ? 1f : 0f);
        Assert.Equal(0.25f, patch.At(0, 0), 5);
        Assert.Equal(0.5625f, patch.At(0.5f, 0.5f), 5);
    }

    [Fact]
    public void Outside_the_patch_the_nearest_edge_is_used()
    {
        var patch = new HeightPatch(4, 2f, (x, _) => 0.5f * x);
        Assert.Equal(1f, patch.At(50, 0), 5);
        Assert.Equal(-1f, patch.At(-50, 0), 5);
    }

    [Fact]
    public void Cliffs_are_clamped_to_the_maximum_offset()
    {
        var patch = new HeightPatch(2, 1f, (x, _) => x < 0 ? -20f : 20f);
        Assert.Equal(HeightPatch.MaxOffset, patch.At(1, 0), 5);
        Assert.Equal(-HeightPatch.MaxOffset, patch.At(-1, 0), 5);
    }

    [Fact]
    public void Invalid_sizes_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeightPatch(0, 1f, (_, _) => 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HeightPatch(1, 0f, (_, _) => 0));
    }
}
