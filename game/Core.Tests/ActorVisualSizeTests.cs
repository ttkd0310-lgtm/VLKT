using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class ActorVisualSizeTests
{
    [Theory]
    [InlineData(0, 3.24)]
    [InlineData(1, 3.408)]
    [InlineData(5, 4.08)]
    [InlineData(10, 4.92)]
    [InlineData(15, 4.92)]
    [InlineData(-3, 3.24)]
    public void BossHeight_GrowsPerChuyenSinh_AndStopsAtTen(int chuyenSinh, double expected)
        => Assert.Equal(expected, ActorVisualSize.BossHeight(chuyenSinh), 6);

    [Theory]
    [InlineData(0, 1.14)]
    [InlineData(4, 1.38)]
    [InlineData(10, 1.74)]
    [InlineData(12, 1.74)]
    public void BossRingRadius_GrowsPerChuyenSinh_AndStopsAtTen(int chuyenSinh, double expected)
        => Assert.Equal(expected, ActorVisualSize.BossRingRadius(chuyenSinh), 6);

    [Fact]
    public void BossAtChuyenSinhZero_IsClearlyTallerThanTallestMob()
        => Assert.True(ActorVisualSize.BossHeight(0) >= ActorVisualSize.Height(ActorVisualSize.MobMaxHeight) * 1.3);

    [Theory]
    [InlineData(1.90, 2.28)]
    [InlineData(1.72, 2.064)]
    [InlineData(2.02, 2.424)]
    public void Height_AppliesGlobalScale(double baseMeters, double expected)
        => Assert.Equal(expected, ActorVisualSize.Height(baseMeters), 6);

    [Theory]
    [InlineData(0, 1.0, 1.0, 3.24)]   // model nhỏ: theo cỡ boss chung 2,70 × 1,2
    [InlineData(0, 3.0, 1.8, 6.48)]   // model to: giữ cỡ map 5,4 × 1,2
    public void SealBossHeight_IsNeverBelowMapSize(int chuyenSinh, double model, double scale, double expected)
        => Assert.Equal(expected, ActorVisualSize.SealBossHeight(chuyenSinh, model, scale), 6);

    [Theory]
    [InlineData(2.0, 1.0, 2.4)]   // trong khoảng: chỉ nhân hệ số chung 1,2
    [InlineData(2.0, 0.5, 1.5)]   // quá bé: giữ 1,25 m
    [InlineData(2.0, 2.5, 6.0)]   // con to giữ nguyên cỡ map, không bị thu lại
    public void PetHeight_KeepsMapScale(double model, double scale, double expected)
        => Assert.Equal(expected, ActorVisualSize.PetHeight(model, scale), 6);
}
