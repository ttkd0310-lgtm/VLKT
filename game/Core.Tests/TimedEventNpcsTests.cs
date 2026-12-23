using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class TimedEventNpcsTests
{
    private sealed class FixedNext : Random
    {
        private readonly int _v;
        public FixedNext(int v) => _v = v;
        public override int Next(int minValue, int maxValue) => _v;
    }

    private static RepeatableQuestEnv Env(int cs, int kind) => new()
    {
        Prog = new ProgressionState(),
        Inv = new Inventory { Silver = 0, Gold = 0 },
        Hero = new CombatEntity { Id = "h", Name = "Hiệp Khách", IsPlayer = true, Level = 100, ChuyenSinh = cs },
        Rng = new FixedNext(kind),
        ResolveItem = i => $"it{i}",
    };

    private static int Count(Inventory inv, string id) => inv.Bag.Where(i => i.ItemId == id).Sum(i => i.Quantity);

    [Theory]
    [InlineData(HaVuTienTuRules.PeriodSeconds, HaVuTienTuRules.LifetimeSeconds, 1200, 2100, 2400)]
    [InlineData(LongMonYenRules.PeriodSeconds, LongMonYenRules.LifetimeSeconds, 1860, 2940, 3720)]
    public void Npc_appears_and_leaves_on_the_original_clock(double period, double life, int first, int leave, int second)
    {
        var s = new TimedNpcSchedule(period, life);
        var log = new List<(int, TimedNpcChange)>();
        for (int t = 1; t <= second; t++)
            if (s.Advance(1) is var c && c != TimedNpcChange.None) log.Add((t, c));
        Assert.Equal(new[] { (first, TimedNpcChange.Appeared), (leave, TimedNpcChange.Left), (second, TimedNpcChange.Appeared) }, log);
        Assert.Equal(life, s.Remaining);
    }

    [Fact]
    public void Leaving_early_keeps_the_next_appearance()
    {
        var s = new TimedNpcSchedule(1860, 1080);
        s.Advance(1860);
        s.Leave();
        Assert.False(s.Present);
        Assert.Equal(1860, s.Remaining);
        Assert.Equal(TimedNpcChange.None, s.Advance(1080));
        Assert.Equal(TimedNpcChange.Appeared, s.Advance(780));
    }

    [Fact]
    public void Claim_pays_the_z1h_reward_once_per_visit()
    {
        var env = Env(cs: 3, kind: 5);
        var claimed = new HashSet<string>();
        Assert.True(HaVuTienTuRules.Claim(env, claimed, "a").Ok);
        Assert.Equal(18_000, env.Inv.Gold * 1000 + env.Inv.Silver);  // (3+6)×2 vàng
        Assert.Equal(2, env.Prog.EventPoints);
        Assert.Equal(12_000, env.Prog.ChanKhi);                       // 3×1000×4
        Assert.Equal(1, Count(env.Inv, "it401"));
        Assert.Equal(5, Count(env.Inv, EquipmentEnhanceLogic.StoneThienThachId));
        var buff = Assert.Single(env.Hero.Buffs.ActiveBuffs);
        Assert.Equal(600, buff.Remaining);
        Assert.Equal((StatKey.BaoKich, 40.0), (buff.Def.Modifiers.Single().Stat, buff.Def.Modifiers.Single().Value));

        Assert.False(HaVuTienTuRules.Claim(env, claimed, "a").Ok);
        Assert.Equal(2, env.Prog.EventPoints);
        Assert.True(HaVuTienTuRules.Claim(Env(0, 1), claimed, "b").Ok);
    }

    [Fact]
    public void Claim_without_rebirth_gives_no_gem_bag_or_chan_khi()
    {
        var env = Env(cs: 0, kind: 1);
        HaVuTienTuRules.Claim(env, new HashSet<string>(), "a");
        Assert.Equal(12_000, env.Inv.Gold * 1000 + env.Inv.Silver);
        Assert.Equal(0, env.Prog.ChanKhi);
        Assert.Equal(0, Count(env.Inv, "it401"));
        Assert.Equal(2, Count(env.Inv, EquipmentEnhanceLogic.StoneThienThachId));
    }

    [Theory]
    [InlineData(1, .15, StatKey.MaxHpPct, StatKey.MaxMpPct)]
    [InlineData(2, 15, StatKey.NgoaiPhong, StatKey.NoiPhong)]
    [InlineData(3, 300, StatKey.NeTranh)]
    [InlineData(4, 300, StatKey.ChinhXac)]
    [InlineData(5, 40, StatKey.BaoKich)]
    [InlineData(6, 40, StatKey.PhongThuBaoKich)]
    [InlineData(7, .15, StatKey.TangStNgoaiPct, StatKey.TangStNoiPct)]
    [InlineData(8, .15, StatKey.ControlDurationReducePct)]
    [InlineData(9, .15, StatKey.StBaoKichPct)]
    public void Blessings_match_z1y(int kind, double value, params StatKey[] stats)
    {
        var mods = HaVuTienTuRules.Blessing(kind).Mods;
        Assert.Equal(stats, mods.Select(m => m.Stat));
        Assert.All(mods, m => Assert.Equal(value, m.Value));
    }

    [Fact]
    public void Only_the_two_neutral_npcs_are_timed()
    {
        Assert.True(TimedEventNpcs.IsTimedNpc("n0CV"));
        Assert.True(TimedEventNpcs.IsTimedNpc("n0CQ"));
        Assert.False(TimedEventNpcs.IsTimedNpc("n0CO")); // thủ lĩnh Lý Nguyên Khánh đợt 7
        Assert.False(TimedEventNpcs.IsTimedNpc("n085"));
    }
}
