using System;
using System.Collections.Generic;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Quái kẹt tường không đi tại chỗ mãi: bỏ mục tiêu không tới được, về nhà (kẹt đường về thì đặt thẳng về chỗ).</summary>
public class MobStuckAndReturnTests
{
    /// <summary>Bản đồ 40×40 m (ô 0,5 m) có một chuồng kín tường dày quanh gốc toạ độ, cạnh trong 2 m, cạnh ngoài 3 m.</summary>
    private static PathingMap PenMap()
    {
        const int n = 80;
        var flags = new byte[n * n];
        var probe = new PathingMap(n, n, -1280, -1280, 32.0, flags);
        for (int cy = 0; cy < n; cy++)
        for (int cx = 0; cx < n; cx++)
        {
            var (x, z) = probe.CellToWorld(cx, cy);
            double m = Math.Max(Math.Abs(x), Math.Abs(z));
            if (m >= 2.0 && m <= 3.0) flags[cy * n + cx] = PathingMap.NoWalkBit;
        }
        return new PathingMap(n, n, -1280, -1280, 32.0, flags);
    }

    private static CombatEntity Hero(double x, double z) => new()
    {
        Id = "hero", Name = "Hero", IsPlayer = true, Team = 0, X = x, Z = z, CurrentHp = 1000,
        BaseStats = new CombatStats { MaxHp = 1000 }
    };

    private static CombatEntity Mob(double x, double z, double homeX, double homeZ) => new()
    {
        Id = "m", Name = "Sơn Tặc", Team = 1, X = x, Z = z, HomeX = homeX, HomeZ = homeZ, CurrentHp = 500,
        CollisionRadius = 0.5,
        BaseStats = new CombatStats { MaxHp = 500, NgoaiCong = 80, TocChay = 240, BaseAttackCooldown = 1.35 }
    };

    [Fact]
    public void Mob_gives_up_unreachable_target_and_goes_home_instead_of_walking_in_place()
    {
        var map = PenMap();
        var hero = Hero(0, 0); // trong chuồng kín, quái không tới được
        var mob = Mob(7, 0, 7, 0);
        var ai = new MobAiController { AggroRange = 10, LeashRange = 30 };
        var players = new List<CombatEntity> { hero };
        var rng = new Random(3);

        bool chased = false;
        for (int i = 0; i < 30 * 6; i++)
        {
            mob.Tick(1 / 30.0);
            ai.Update(mob, players, 1 / 30.0, rng, pathing: map);
            chased |= ai.State == MobAiState.Chase;
        }

        Assert.True(chased);
        Assert.Equal(MobAiState.Idle, ai.State);
        Assert.Equal("Stand", mob.AnimState);
        Assert.True(double.Hypot(mob.X - mob.HomeX, mob.Z - mob.HomeZ) < 1.5);
    }

    [Fact]
    public void Mob_stuck_against_wall_does_not_keep_walk_animation()
    {
        var map = PenMap();
        var hero = Hero(0, 0);
        var mob = Mob(4, 0, 4, 0);
        var ai = new MobAiController { AggroRange = 10, LeashRange = 30 };
        var players = new List<CombatEntity> { hero };
        var rng = new Random(3);
        double lastX = mob.X, lastZ = mob.Z;
        int walkingInPlaceFrames = 0;
        for (int i = 0; i < 30 * 8; i++)
        {
            mob.Tick(1 / 30.0);
            ai.Update(mob, players, 1 / 30.0, rng, pathing: map);
            bool still = double.Hypot(mob.X - lastX, mob.Z - lastZ) < 1e-3;
            if (still && mob.AnimState == "Walk") walkingInPlaceFrames++;
            lastX = mob.X; lastZ = mob.Z;
        }
        // Vài khung ngắn khi vừa chạm tường thì được; không được đi tại chỗ kéo dài.
        Assert.True(walkingInPlaceFrames < 30, $"walking in place for {walkingInPlaceFrames} frames");
    }

    [Fact]
    public void Mob_that_cannot_path_home_is_put_back_home()
    {
        var map = PenMap();
        var mob = Mob(7, 0, 0, 0); // nhà nằm trong chuồng kín
        var ai = new MobAiController { AggroRange = 10, LeashRange = 3 };
        var rng = new Random(3);
        for (int i = 0; i < 30 * 6; i++)
        {
            mob.Tick(1 / 30.0);
            ai.Update(mob, new List<CombatEntity>(), 1 / 30.0, rng, pathing: map);
        }
        Assert.Equal(MobAiState.Idle, ai.State);
        Assert.True(double.Hypot(mob.X, mob.Z) < 1.0);
        Assert.False(ai.NeedsTickWithoutPlayers);
    }

    [Fact]
    public void Mob_away_from_home_keeps_ticking_without_players_until_home()
    {
        var mob = Mob(15, 0, 0, 0);
        var ai = new MobAiController { AggroRange = 10, LeashRange = 3 };
        var rng = new Random(3);
        ai.Update(mob, new List<CombatEntity>(), 1 / 30.0, rng);
        Assert.True(ai.NeedsTickWithoutPlayers);
        for (int i = 0; i < 30 * 8 && ai.NeedsTickWithoutPlayers; i++)
        {
            mob.Tick(1 / 30.0);
            ai.Update(mob, new List<CombatEntity>(), 1 / 30.0, rng);
        }
        Assert.False(ai.NeedsTickWithoutPlayers);
        Assert.True(double.Hypot(mob.X, mob.Z) < 1.5);
        Assert.Equal("Stand", mob.AnimState);
    }
}
