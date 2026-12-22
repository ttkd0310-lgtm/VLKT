using System.Collections.Generic;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Lệnh A-click kiểu WC3: tự tìm quái gần nhất trong tầm 600 WC3 và kết thúc khi tới đích.</summary>
public class AttackMoveRulesTests
{
    private static CombatEntity At(double x, double z, double hp = 100) => new() { X = x, Z = z, CurrentHp = hp };

    [Fact]
    public void Hero_Acquire_Range_Is_600_Wc3_Units()
    {
        Assert.Equal(600 / 64.0, AttackMoveRules.HeroAcquireRangeMeters, 9);
    }

    [Fact]
    public void Picks_Nearest_Living_Mob_Within_Range()
    {
        var hero = At(0, 0);
        var mobs = new Dictionary<string, CombatEntity>
        {
            ["far"] = At(9, 0),
            ["near"] = At(3, 0),
            ["dead"] = At(1, 0, hp: 0),
            ["immortal"] = At(2, 0),
        };
        mobs["immortal"].Invulnerable = true;

        Assert.Equal("near", AttackMoveRules.PickTarget(hero, mobs, AttackMoveRules.HeroAcquireRangeMeters));
    }

    [Fact]
    public void Ignores_Mobs_Outside_Range()
    {
        var hero = At(0, 0);
        var mobs = new Dictionary<string, CombatEntity> { ["m"] = At(9.5, 0) }; // 9.5 m > 9.375 m

        Assert.Null(AttackMoveRules.PickTarget(hero, mobs, AttackMoveRules.HeroAcquireRangeMeters));
    }

    [Fact]
    public void Arrives_Within_One_Meter()
    {
        var hero = At(0, 0);
        Assert.True(AttackMoveRules.HasArrived(hero, 0.6, 0.8));
        Assert.False(AttackMoveRules.HasArrived(hero, 1.0, 0.1));
    }
}
