using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class WorldBossScheduleTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Fact]
    public void ContentHasJassHoangKimTable()
    {
        var hk = Db.WorldBosses.HoangKim.OrderBy(h => h.Slot).ToList();
        Assert.Equal(Enumerable.Range(12, 12), hk.Select(h => h.Slot));
        var expect = new (string unit, double p, double l)[]
        {
            ("n08H", 420, 240), ("n082", 540, 360), ("n083", 720, 360), ("n03X", 920, 420), ("n084", 1100, 420),
            ("n085", 1210, 420), ("n086", 1380, 600), ("n087", 1560, 600), ("n08B", 1740, 600), ("n0B4", 1680, 840),
            ("n0B5", 2160, 840), ("n0E6", 2820, 900),
        };
        for (int i = 0; i < expect.Length; i++)
        {
            Assert.Equal(expect[i].unit, hk[i].UnitId);
            Assert.Equal(expect[i].p, hk[i].PeriodSeconds);
            Assert.Equal(expect[i].l, hk[i].LifetimeSeconds);
        }
        Assert.Equal(8, hk[0].Spawns.Count); // Nguyệt Lượng Thố: VOB[1..8]
        Assert.Equal(16, Db.WorldBosses.Once.Count);
        Assert.Equal(555, Db.WorldBosses.Once.Single(o => o.UnitId == "n088").AtSeconds);
        Assert.True(Db.WorldBosses.IsScheduled("n0E6"));
        Assert.False(Db.WorldBosses.IsScheduled("n04W"));
    }

    private static WorldBossScheduleData OneBoss() => new()
    {
        HoangKim =
        {
            new HoangKimBossDef { Slot = 13, UnitId = "hk", Name = "HK", PeriodSeconds = 540, LifetimeSeconds = 360,
                Spawns = { new WorldBossPoint { X = 100, Y = 200 } } }
        },
        Once = { new OnceWorldBossDef { UnitId = "once", Name = "O", AtSeconds = 555, Spawn = new WorldBossPoint { X = 1, Y = 2 } } }
    };

    [Fact]
    public void HoangKimSpawnsAtPeriodAndDespawnsAfterLifetime()
    {
        var s = new WorldBossScheduler(OneBoss(), new Random(1));
        Assert.Empty(s.Advance(539));
        var ev = s.Advance(1);
        var sp = Assert.Single(ev);
        Assert.Equal(WorldBossEventKind.Spawn, sp.Kind);
        Assert.Equal(("hk", 100.0, 200.0, 13, 360.0), (sp.UnitId, sp.X, sp.Y, sp.Slot, sp.LifetimeSeconds));
        var t = s.Timers().Single();
        Assert.Equal(1080, t.NextSpawnAt);
        Assert.Equal(900, t.DespawnAt);

        Assert.Single(s.Advance(15), e => e.UnitId == "once"); // 555
        Assert.Empty(s.Advance(344)); // 899
        var de = Assert.Single(s.Advance(1)); // 900
        Assert.Equal(WorldBossEventKind.Despawn, de.Kind);
        Assert.Null(s.Timers().Single().DespawnAt);
        Assert.Single(s.Advance(180)); // 1080: spawn again, once boss never again
    }

    [Fact]
    public void RemainingForClientCountsToDespawnWhileAliveElseToNextSpawn()
    {
        var s = new WorldBossScheduler(OneBoss(), new Random(1));
        s.Advance(500);
        Assert.Equal(new HoangKimRemaining(13, 40, false), s.Remaining().Single());
        s.Advance(100);
        Assert.Equal(new HoangKimRemaining(13, 300, true), s.Remaining().Single());
        s.NotifyKilled(13);
        Assert.Equal(new HoangKimRemaining(13, 480, false), s.Remaining().Single());
    }

    [Fact]
    public void KilledHoangKimDoesNotDespawn()
    {
        var s = new WorldBossScheduler(OneBoss(), new Random(1));
        s.Advance(540);
        s.NotifyKilled(13);
        Assert.Null(s.Timers().Single().DespawnAt);
        Assert.DoesNotContain(s.Advance(400), e => e.Kind == WorldBossEventKind.Despawn);
    }

    [Fact]
    public void NguyetLuongPicksAmongEightPoints()
    {
        var data = new WorldBossScheduleData { HoangKim = { Db.WorldBosses.HoangKim.Single(h => h.Slot == 12) } };
        var s = new WorldBossScheduler(data, new Random(7));
        var seen = new System.Collections.Generic.HashSet<(double, double)>();
        for (int i = 0; i < 200; i++)
            foreach (var e in s.Advance(420).Where(e => e.Kind == WorldBossEventKind.Spawn)) seen.Add((e.X, e.Y));
        Assert.Equal(8, seen.Count);
    }

    [Theory]
    [InlineData("n001", false, false, 10)]
    [InlineData("n001", true, false, 100)]
    [InlineData("n01V", true, false, 220)]
    [InlineData("n0A2", false, true, 600)]
    [InlineData("n04W", true, false, 400)]
    public void RespawnSecondsFollowZzc(string unit, bool boss, bool matThat, double expect) =>
        Assert.Equal(expect, MobRespawnRules.Seconds(unit, boss, matThat));

    [Fact]
    public void EliteChanceFollowsTc09()
    {
        Assert.Equal(2 + 2 - 2.4, MobRespawnRules.EliteChancePct(0, false), 9);
        Assert.Equal(2 + 17 - 2.4 - 5, MobRespawnRules.EliteChancePct(5, true), 9);
    }

    [Fact]
    public void HoangKim_location_comes_from_the_announcement()
    {
        var expected = new Dictionary<int, string>
        {
            [12] = "Xung quanh Biện Kinh", [13] = "Điểm Thương Sơn", [14] = "Vân Mộng Trạch", [15] = "Linh Bảo Sơn",
            [16] = "Vũ Lăng Sơn", [17] = "Võ Đang", [18] = "Phục Ngưu Sơn", [19] = "Tây Bắc Biện Kinh",
            [20] = "Trúc Ty Động", [21] = "Thiên Sư Động", [22] = "Phong Đô Quỷ Thành", [23] = "Đào Hoa Đảo",
        };
        Assert.Equal(expected, Db.WorldBosses.HoangKim.ToDictionary(h => h.Slot, h => h.Location));
    }

    [Fact]
    public void KillRewards_LoadedFromZCw()
    {
        var kr = Db.WorldBosses.KillRewards;
        Assert.Equal(28, kr.Count);
        var bv = kr["n08C"]; // Bạch Viên Vương
        Assert.Equal(3000, bv.KillerSilver);
        Assert.Equal(400, bv.Party!.DanhVong);
        Assert.Equal(4000, bv.Party.Silver);
        Assert.Equal(6, bv.Party.HoatBat);
        Assert.Equal(40, bv.Gear.Single(g => g.TuyetThe).ChancePct);
        Assert.Equal(new[] { 3, 4 }, bv.LinhUan.Select(l => l.Tier));
        Assert.Equal((2, 3, 7), (bv.Stones[0].Slot, bv.Stones[0].Min, bv.Stones[0].Max));
        Assert.Equal(5001, kr["n08H"].Gear.Single().Min);
        Assert.DoesNotContain("n0E7", kr.Keys);
    }
}
