using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class KillExperienceTests
{
    private static readonly ContentDatabase Db = SandboxImportTests.Db;

    [Theory]
    [InlineData(10, 0, 10)]
    [InlineData(130, 0, 100)]
    [InlineData(12, 1, 104)]   // Thảo Khấu: cấp gốc 104
    [InlineData(84, 5, 248)]   // Tượng Binh Mã Võ Vệ: cấp gốc 248
    [InlineData(100, 12, 460)]
    public void RankInvertsTheMapLevelEncoding(int level, int cs, double rank)
        => Assert.Equal(rank, KillExperience.Rank(level, cs), 6);

    [Theory]
    [InlineData(10, 0, 980)]
    [InlineData(50, 0, 2900)]
    [InlineData(90, 0, 6740)]
    public void SameLevelCreepBeforeRebirth(int level, int cs, long expected)
        => Assert.Equal(expected, KillExperience.For(new(level, cs), level, cs, 0));

    [Theory]
    [InlineData(1, 6528)]
    [InlineData(3, 8960)]
    [InlineData(6, 4778)]
    [InlineData(12, 12770)]
    public void SameTierCreepAfterRebirth(int cs, long expected)
        => Assert.Equal(expected, KillExperience.For(new(60, cs), 80, cs, 0));

    [Theory]
    [InlineData(50, 0, 50, 72500)]
    [InlineData(100, 3, 80, 247400)]
    [InlineData(100, 9, 80, 218450)]
    [InlineData(100, 12, 80, 320000)]  // chạm trần 50% của cấp 80
    [InlineData(100, 12, 100, 333200)] // cấp 100 không có trần
    public void BossUsesTwentyFiveTimesTheCreepValue(int level, int cs, int playerLevel, long expected)
        => Assert.Equal(expected, KillExperience.For(new(level, cs, IsBoss: true), playerLevel, cs, 0));

    [Fact]
    public void EliteHellBonusAndThaiHuStack()
    {
        Assert.Equal(29000, KillExperience.For(new(50, 0, IsElite: true), 50, 0, 0));
        Assert.Equal(43500, KillExperience.For(new(50, 0, IsElite: true, IsHell: true), 50, 0, 0));
        Assert.Equal(3625, KillExperience.For(new(50, 0), 50, 0, 0.25));
        Assert.Equal(3900, KillExperience.For(new(50, 0, IsThaiHu: true), 50, 0, 0));
        // Boss đồng thời mang cờ Tinh Anh chỉ tính hệ số boss.
        Assert.Equal(72500, KillExperience.For(new(50, 0, IsBoss: true, IsElite: true), 50, 0, 0));
    }

    [Theory]
    [InlineData(1, 812)]       // cấp rất thấp: trần là quái ngang bậc
    [InlineData(50, 125000)]   // 50% của 250.000
    [InlineData(99, 490050)]
    public void WeakPlayersCannotBePulledByAStrongBoss(int playerLevel, long expected)
        => Assert.Equal(expected, KillExperience.For(new(100, 12, IsBoss: true), playerLevel, 0, 0));

    [Fact]
    public void BaseNeverDropsAsLevelOrRebirthGrows()
    {
        double previous = 0;
        for (int cs = 0; cs <= 12; cs++)
            for (int level = 1; level <= 100; level++)
            {
                double value = KillExperience.Base(KillExperience.Rank(level, cs));
                Assert.True(value >= previous, $"cs={cs} level={level}");
                previous = value;
            }
    }

    [Fact]
    public void EveryCatalogCreatureGrantsExperienceAndObjectsDoNot()
    {
        var units = Db.Sandbox!.Units;
        Assert.Equal(165, units.Values.Count(u => u.IsBoss && u.GrantsExperience));
        Assert.Equal(17, units.Values.Count(u => u.IsObject));
        Assert.DoesNotContain(units.Values, u => u.IsObject && u.IsBoss);
        Assert.All(units.Values, u => Assert.Equal(!u.IsObject && !u.IsStaticDummy, u.GrantsExperience));
        Assert.True(units["n0DJ"].GrantsExperience); // Cao Thủ Tây Hạ: map gốc cho 0
        Assert.False(units["n066"].GrantsExperience); // Tàng Kiếm Bảo Rương
        Assert.False(units["n0FN"].GrantsExperience); // Cọc Gỗ
    }
}
