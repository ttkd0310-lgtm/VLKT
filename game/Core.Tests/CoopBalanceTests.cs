using System;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class CoopBalanceTests
{
    private static CombatEntity Mob(bool boss) => new()
    {
        IsBoss = boss, Team = 1, CurrentHp = 500,
        BaseStats = new CombatStats { MaxHp = 1000, NgoaiCong = 200, NoiKich = 100 }
    };

    [Theory]
    [InlineData(1, 1.0, 1.0, 1.0)]
    [InlineData(2, 1.6, 1.35, 1.1)]
    [InlineData(3, 2.2, 1.7, 1.2)]
    [InlineData(4, 2.8, 2.05, 1.3)]
    public void MultipliersPerPartySize(int players, double boss, double mob, double attack)
    {
        Assert.Equal(boss, CoopBalance.HpMult(players, true), 9);
        Assert.Equal(mob, CoopBalance.HpMult(players, false), 9);
        Assert.Equal(attack, CoopBalance.AttackMult(players), 9);
        // Chơi chung luôn nhanh hơn một mình: máu tăng chậm hơn số người.
        Assert.True(CoopBalance.HpMult(players, true) <= players);
    }

    [Theory]
    [InlineData(true, 2800, 1400)]
    [InlineData(false, 2050, 1025)]
    public void PartySizeScalesStatsAndKeepsHpRatio(bool boss, double maxHp, double hp)
    {
        var mob = Mob(boss);
        var solo = mob.GetEffectiveStats();
        CoopBalance.SetPartySize(mob, 4);
        var st = mob.GetEffectiveStats();
        Assert.Equal(maxHp, st.MaxHp, 6);
        Assert.Equal(hp, mob.CurrentHp, 6);
        Assert.Equal(solo.NgoaiCong * 1.3, st.NgoaiCong, 6);
        Assert.Equal(solo.NoiKich * 1.3, st.NoiKich, 6);
        Assert.Equal(solo.NgoaiPhong, st.NgoaiPhong, 6);

        CoopBalance.SetPartySize(mob, 1);
        Assert.Equal(1000, mob.GetEffectiveStats().MaxHp, 6);
        Assert.Equal(500, mob.CurrentHp, 6);
    }

    [Fact]
    public void EliteUsesBossMultiplier()
    {
        var mob = Mob(false);
        mob.IsElite = true;
        CoopBalance.SetPartySize(mob, 2);
        Assert.Equal(1600, mob.GetEffectiveStats().MaxHp, 6);
    }

    [Fact]
    public void DeadMobStaysDeadWhenPartyChanges()
    {
        var mob = Mob(true);
        mob.CurrentHp = 0;
        CoopBalance.SetPartySize(mob, 4);
        Assert.False(mob.IsAlive);
    }

    [Theory]
    [InlineData(3, 1, false, true, 3)]  // chạy ra xa giữa trận: boss không yếu đi
    [InlineData(1, 3, false, true, 3)]  // vào đánh giữa chừng: tăng
    [InlineData(3, 1, false, false, 1)] // boss đầy máu: tính lại
    [InlineData(4, 2, true, true, 2)]   // người rời phụ bản: giảm
    [InlineData(2, 0, true, true, 1)]
    public void ScalingPlayers(int current, int present, bool dungeon, bool damaged, int expected) =>
        Assert.Equal(expected, CoopBalance.ScalingPlayers(current, present, dungeon, damaged));

    [Fact]
    public void SharedSeedGivesEveryoneTheSameMasterDropsPlusOwnSectBook()
    {
        // Cả đội tung cùng hạt giống: trang bị giống nhau, chỉ người cùng phái với cao thủ có thêm sách của nhánh mình.
        for (int seed = 0; seed < 200; seed++)
        {
            var own = CaoThuMonPhaiEvent.Drops(1, 4, 1, new Random(seed));
            var other = CaoThuMonPhaiEvent.Drops(1, 4, 0, new Random(seed));
            Assert.All(other, id => Assert.Contains(id, own));
        }
    }
}
