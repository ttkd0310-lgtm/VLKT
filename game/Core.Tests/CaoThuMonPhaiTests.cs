using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class CaoThuMonPhaiTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Fact]
    public void ContentHasJassCaoThuTable()
    {
        var c = Db.WorldBosses.CaoThu!;
        Assert.Equal((1063.0, 600.0, 422.0), (c.PeriodSeconds, c.NpcLifetimeSeconds, c.FightLifetimeSeconds));
        Assert.Equal(10, c.Entries.Count);
        Assert.Equal(("n0CF", "n0C7"), (c.Entries[0].NpcUnitId, c.Entries[0].BossUnitId));
        Assert.Equal(("n0DX", "n0DW"), (c.Entries[8].NpcUnitId, c.Entries[8].BossUnitId));
        Assert.Equal(("n0FG", "n0FH"), (c.Entries[9].NpcUnitId, c.Entries[9].BossUnitId));
        Assert.Equal((-7552.0, -19040.0), (c.Entries[0].Spawn.X, c.Entries[0].Spawn.Y));
    }

    private static CaoThuMonPhaiEvent NewEvent() => new(Db.WorldBosses.CaoThu!, new Random(3));

    [Fact]
    public void NpcAppearsEveryPeriodAndLeavesAfter600s()
    {
        var e = NewEvent();
        Assert.Empty(e.Advance(1062));
        var sp = Assert.Single(e.Advance(1));
        Assert.Equal(CaoThuEventKind.NpcSpawned, sp.Kind);
        Assert.Equal((600.0, true), e.Timer());
        Assert.Empty(e.Advance(599));
        Assert.Equal(CaoThuEventKind.NpcExpired, Assert.Single(e.Advance(1)).Kind);
        Assert.Equal((463.0, false), e.Timer());
    }

    [Fact]
    public void ChallengeUsesPlayerChuyenSinhMinusReduce()
    {
        var e = NewEvent();
        e.Advance(1063);
        string unit = e.Npc!.NpcUnitId;
        Assert.Null(e.Challenge(unit, 0));                // CF < 1
        Assert.Equal("Độ khó của Cao Thủ Môn Phái đã giảm 1 cấp (tối đa giảm đến cấp chuyển 1)!", e.CycleReduce());
        e.CycleReduce();
        var (entry, cs) = e.Challenge(unit, 5)!.Value;
        Assert.Equal(3, cs);
        Assert.Equal(0, e.Reduce);
        Assert.Null(e.Npc);
        Assert.Equal((422.0, true), e.Timer());
        Assert.Equal(CaoThuEventKind.BossUnfrozen, Assert.Single(e.Advance(2)).Kind);
        Assert.Contains(e.Advance(420), x => x.Kind == CaoThuEventKind.BossExpired);
        Assert.Equal(entry.BossUnitId, Db.WorldBosses.CaoThu!.Entries[entry.Index - 1].BossUnitId);
    }

    [Fact]
    public void ReduceNeverGoesBelowChuyenSinh1()
    {
        var e = NewEvent();
        e.Advance(1063);
        e.CycleReduce(); e.CycleReduce();
        Assert.Equal(2, e.Challenge(e.Npc!.NpcUnitId, 2)!.Value.chuyenSinh); // 2 − 2 < 1 → giữ 2
    }

    [Fact]
    public void TierDeltaFollowsZ8T()
    {
        Assert.Equal((0.0, 0.0, 0.0), CaoThuMonPhaiEvent.TierDelta(1, 1));
        var (hp, armor, dmg) = CaoThuMonPhaiEvent.TierDelta(1, 5);
        Assert.Equal(93_000_000, hp);   // (cs[5] − cs[1]) × qp = (100 − 7) × 1e6
        Assert.Equal(210, armor);       // cj[5] − cj[1] = 280 − 70
        Assert.Equal(54_000, dmg);      // (c5[5] − c5[1]) × Fh
    }

    [Fact]
    public void RewardFollowsZx8()
    {
        Assert.Null(CaoThuMonPhaiEvent.RewardFor(2, 5, new Random(1), false));
        var r = CaoThuMonPhaiEvent.RewardFor(3, 5, new Random(1), false)!.Value;
        Assert.Equal((350, 700, 100_000 + 250_000L, 11), (r.DanhVong, r.SuMon, r.Exp, r.HoatBat));
        Assert.Equal(18, CaoThuMonPhaiEvent.RewardFor(12, 12, new Random(1), false)!.Value.HoatBat);
        Assert.False(CaoThuMonPhaiEvent.RewardFor(5, 5, new Random(1), true)!.Value.HiepNghiaRoll);
    }

    [Fact]
    public void DropsFollowZxh()
    {
        // Đường Môn (S2L 5) cS 4, người hạ Đường Môn (B2 9): sách SzB[9] + 7310 + Thiên Tàng Quyển (m6 = 100).
        var d = CaoThuMonPhaiEvent.Drops(5, 4, 9, new Random(1));
        Assert.Equal(new[] { 234, 7310, 241 }, d);
        // Khác phái, cS 2: chỉ trang bị.
        Assert.Equal(new[] { 7310 }, CaoThuMonPhaiEvent.Drops(5, 2, 1, new Random(1)));
        var rng = new Random(5);
        for (int i = 0; i < 200; i++)
            Assert.All(CaoThuMonPhaiEvent.Drops(3, 1, 1, rng), x => Assert.InRange(x, 7306, 7308));
        Assert.Equal(new[] { 417 }, CaoThuMonPhaiEvent.Drops(9, 4, 16, new Random(1)).Take(1));
    }

    [Fact]
    public void CaoThuGearExistsFromJassGear()
    {
        for (int code = 7301; code <= 7317; code++)
            Assert.True(Db.Items.ContainsKey($"map_equip_{code}"), code.ToString());
        var w = Db.Items["map_equip_7301"];
        Assert.Equal(EquipSlot.Weapon, w.Slot);
        Assert.Equal(ItemRarity.Purple, w.Rarity);
        Assert.Equal(1, w.ReqChuyenSinh);
        // g=3, req 101 → l = 3 + 10 + 3 = 16: công 100g + 50l = 1100; Bw 2g+l+6 = 28%; E6 50g+25l = 550; EF 40g+20l = 440.
        Assert.Contains(w.BaseModifiers, m => m.Stat == StatKey.NgoaiCong && m.Value == 1100);
        Assert.Contains(w.BaseModifiers, m => m.Stat == StatKey.TangStNoiPct && Math.Abs(m.Value - 0.28) < 1e-9);
        Assert.Contains(w.BaseModifiers, m => m.Stat == StatKey.ChinhXac && m.Value == 550);
        Assert.Contains(w.BaseModifiers, m => m.Stat == StatKey.NoiKich && m.Value == 440);
    }
}
