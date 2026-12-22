using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Nga My Đàn (B2 = 6): cầm khúc là gồng theo nhịp (JASS vòng lặp kiểm tra GetUnitCurrentOrder) và yếu quyết.</summary>
public class YeuQuyetNgaMyDanTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static MatTichMods Equip(params (int idx, bool cc)[] eq)
    {
        var p = new ProgressionState { MatTichTier = 2, MatTichLevel = 1 };
        foreach (var (idx, cc) in eq)
        {
            p.Repeatable.YeuQuyet.Add(idx);
            if (cc) p.YeuQuyetCaoCap.Add(idx);
            Assert.Equal("", YeuQuyetRules.Equip(p, idx));
        }
        return YeuQuyetRules.Compute(p, 6);
    }

    private static (CombatWorld w, CombatEntity hero, List<CombatEntity> all) World(params CombatEntity[] others)
    {
        var hero = CombatTestKit.Caster();
        hero.SectId = "nga_my"; hero.Branch = "tuc_gia"; hero.CurrentMp = 1e6;
        hero.BaseStats.TiLePhatDongPhuPct = -1;
        hero.SkillCatalog = Db.Skills;
        var all = new List<CombatEntity> { hero };
        all.AddRange(others);
        var w = new CombatWorld(Db.Skills, new Random(5)) { EntitySource = () => all };
        foreach (var e in all) w.Register(e);
        return (w, hero, all);
    }

    private static List<double> Hits(CombatWorld w, string id)
    {
        var hits = new List<double>();
        w.OnStrike += r => hits.AddRange(r.Hits.Where(h => h.VictimId == id).Select(h => h.Damage));
        return hits;
    }

    [Theory]
    [InlineData("nga_my_tg_02", 10)]
    [InlineData("nga_my_tg_04", 10)]
    [InlineData("nga_my_tg_06", 10)]
    [InlineData("nga_my_tg_09", 10)]
    [InlineData("nga_my_tg_11", 10)]
    [InlineData("nga_my_tg_12", 10)]
    [InlineData("nga_my_tg_13", 12)]
    public void Song_MovementBeforeFirstPulse_InterruptsAndStopsTimer(string id, double duration)
    {
        var (world, hero, _) = World(CombatTestKit.Dummy("target", 2, 0));
        var skill = Db.Skills[id];
        hero.SkillLevels[id] = 1;
        var phases = new List<ChannelRecord>();
        world.OnChannel += phases.Add;
        Assert.True(world.TryCast(hero, skill, null, 3, 0, out _, out var error), error);
        Assert.Equal(duration, Assert.Single(phases).Seconds, 6);
        Assert.False(LiveSelfSync.Build(hero).CanMove);
        double mana = hero.CurrentMp;
        hero.X += 0.25;
        world.Tick(skill.Effects[skill.Cast!.PulseEffectIndex].Delay);
        Assert.False(world.IsChanneling(hero));
        Assert.True(LiveSelfSync.Build(hero).CanMove);
        Assert.Equal(new[] { "start", "interrupt" }, phases.Select(p => p.Phase));
        Assert.Equal(phases[0].CastId, phases[1].CastId);
        Assert.Equal(0, world.PendingCount);
        world.Tick(duration);
        Assert.Equal(mana, hero.CurrentMp);
    }

    [Fact]
    public void NguyetThuc_PulsesAfterF9_EachCosts15Mana_StopsWhenManaRunsOut()
    {
        var mob = CombatTestKit.Dummy("m", 3, 0);
        var (w, hero, all) = World(mob);
        hero.SkillLevels["nga_my_tg_04"] = 1;
        var hits = Hits(w, "m");
        double cost = Db.Skills["nga_my_tg_04"].ManaAtLevel(1);
        hero.CurrentMp = cost + 3 * 15 + 5;
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        Assert.True(w.IsChanneling(hero));
        Assert.Equal(8 * 39.0 / 32, w.ChannelOf(hero)!.Hold, 6);
        CombatTestKit.Run(w, hero, all.Skip(1), 1.1);
        Assert.Empty(hits);
        CombatTestKit.Run(w, hero, all.Skip(1), 3.6);
        Assert.Equal(3, hits.Count);
        Assert.Equal(5, hero.CurrentMp, 6);
        CombatTestKit.Run(w, hero, all.Skip(1), 0.2);
        Assert.False(w.IsChanneling(hero));
        CombatTestKit.Run(w, hero, all.Skip(1), 6);
        Assert.Equal(3, hits.Count);
    }

    [Theory]
    [InlineData("02", "Spell Three", "Attack", 23, 2)]
    [InlineData("04", "Spell One", "Attack", 39, 1)]
    [InlineData("06", "Spell Four", "Attack", 48, 1)]
    [InlineData("09", "Spell One", "Spell One", 48, 1)]
    [InlineData("11", "Spell Three", "Attack", 48, 1)]
    [InlineData("12", "Attack", "Attack", 32, 2)]
    [InlineData("13", "Spell Three", "Spell Two", 20, 1.5)]
    public void Song_OpeningAndPulseAreSeparate(string slot, string opening, string beat, int ticks, double speed)
    {
        var (w, hero, _) = World();
        var skill = Db.Skills["nga_my_tg_" + slot];
        hero.SkillLevels[skill.Id] = 1;
        var phases = new List<string>();
        w.OnChannel += c => phases.Add(c.Phase);
        Assert.True(w.TryCast(hero, skill, null, 1, 0, out _, out var err), err);
        Assert.Equal(SkillCastSpec.ClipState(opening, slot is "12" or "13" ? speed : 1), hero.AnimState);
        int seq = hero.ActionSeq;
        Assert.False(w.TryCast(hero, skill, null, 1, 0, out _, out _));
        w.Tick((ticks - 1) / 32.0);
        Assert.Equal(seq, hero.ActionSeq);
        w.Tick(1.0 / 32);
        Assert.Equal(SkillCastSpec.ClipState(beat, speed), hero.AnimState);
        w.Tick(ticks / 32.0);
        Assert.Equal(seq + 2, hero.ActionSeq);
        Assert.Equal(new[] { "start", "pulse", "pulse" }, phases);
    }

    [Theory]
    [InlineData("06")]
    [InlineData("10")]
    [InlineData("14")]
    public void Song_CastingAnotherSkill_StopsItAndCastsTheNewOne(string next)
    {
        var near = CombatTestKit.Dummy("n", 3, 0);
        var (w, hero, all) = World(near);
        var other = Db.Skills["nga_my_tg_" + next];
        hero.SkillLevels["nga_my_tg_04"] = 1;
        hero.SkillLevels[other.Id] = 1;
        var phases = new List<(string Skill, string Phase)>();
        var hits = new List<string>();
        w.OnChannel += c => phases.Add((c.SkillId, c.Phase));
        w.OnStrike += r => { if (r.Hits.Count > 0) hits.Add(r.SkillId); };
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 1.3);
        Assert.Single(hits, id => id == "nga_my_tg_04");
        phases.Clear();
        Assert.True(w.TryCast(hero, other, null, 3, 0, out _, out err), err);
        Assert.Equal(("nga_my_tg_04", "interrupt"), phases[0]);
        Assert.NotEqual("nga_my_tg_04", w.ChannelOf(hero)?.Skill.Id);
        Assert.Equal(other.Cooldown, hero.SkillCooldowns[other.Id], 6);
        CombatTestKit.Run(w, hero, all.Skip(1), 10);
        Assert.Single(hits, id => id == "nga_my_tg_04");
    }

    [Fact]
    public void Song_SkillThatCannotBeCast_LeavesItPlaying()
    {
        var (w, hero, _) = World();
        hero.SkillLevels["nga_my_tg_04"] = 1;
        hero.SkillLevels["nga_my_tg_06"] = 1;
        hero.SkillCooldowns["nga_my_tg_06"] = 3;
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        Assert.False(w.TryCast(hero, Db.Skills["nga_my_tg_06"], null, 0, 0, out _, out _));
        Assert.Equal("nga_my_tg_04", w.ChannelOf(hero)?.Skill.Id);
    }

    [Fact]
    public void Song_DurationCountsRawIntervalsButPulsesOnTimerTicks()
    {
        var (w, hero, _) = World();
        hero.SkillLevels["nga_my_tg_03"] = 10;
        hero.SkillLevels["nga_my_tg_04"] = 1;
        hero.SkillLevels["nga_my_tg_07"] = 10;
        hero.MatTich = MatTichMods.None.WithGates(new Dictionary<string, double> { ["Xg"] = 1 });
        var events = new List<ChannelRecord>();
        w.OnChannel += events.Add;
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        Assert.Equal(15, Assert.Single(events).Seconds);
        var ch = w.ChannelOf(hero)!;
        Assert.Equal(.456, ch.Skill.Effects[0].WaveInterval, 9);
        Assert.Equal(32 * 15.0 / 32, ch.Hold);
        w.Tick(15.0 / 32);
        Assert.Equal("Clip:Spell One*1", hero.AnimState);
        w.Tick(15.0 / 32);
        Assert.Equal("Clip:Attack*2", hero.AnimState);
        w.Tick(15 - 30.0 / 32);
        Assert.Equal(32, events.Count(c => c.Phase == "pulse"));
        Assert.Equal("end", events.Last().Phase);
        Assert.Equal(1.2, Db.Skills["nga_my_tg_04"].Effects[0].WaveInterval);
    }

    [Fact]
    public void Song_NewOrderEndsIt_RadiusIs300Wc3()
    {
        var near = CombatTestKit.Dummy("n", 4.5, 0);
        var far = CombatTestKit.Dummy("f", 5, 0);
        var (w, hero, all) = World(near, far);
        hero.SkillLevels["nga_my_tg_04"] = 1;
        var hitsN = Hits(w, "n");
        var hitsF = Hits(w, "f");
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 2.5);
        Assert.Equal(2, hitsN.Count);
        Assert.Empty(hitsF);
        Assert.True(w.InterruptChannel(hero));
        CombatTestKit.Run(w, hero, all.Skip(1), 10);
        Assert.Equal(2, hitsN.Count);
    }

    [Fact]
    public void NguyetThuc_W9AddsThirtyWc3PerQd()
    {
        var far = CombatTestKit.Dummy("f", 7.5, 0);
        var (w, hero, all) = World(far);
        hero.SkillLevels["nga_my_tg_04"] = 1;
        hero.MatTich = Equip((3, true));            // qd = 2 + 1 × 5 = 7 → 300 + 210 = 510wc3 = 7.97m
        var hits = Hits(w, "f");
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 1.3);
        Assert.Single(hits);
    }

    [Fact]
    public void DoanThuy_StatsOnlyWhilePlaying_W9ImmunityUoInterruptHeal()
    {
        var (w, hero, all) = World();
        hero.SkillLevels["nga_my_tg_05"] = 1;
        hero.SkillLevels["nga_my_tg_04"] = 1;
        var m = Equip((4, true));
        hero.MatTich = m;
        double idle = hero.GetEffectiveStats().NeTranh;
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_04"], null, 0, 0, out _, out var err), err);
        Assert.Equal(idle + 500, hero.GetEffectiveStats().NeTranh, 6);
        Assert.Contains(hero.Buffs.ActiveBuffs, b => b.Def.Id == "cast_immunity_nga_my_tg_04" && (b.Def.ImmuneControls & ControlStatus.Stun) != 0);
        var clone = MatTichSkillMods.Apply(Db.Skills["nga_my_tg_04"], m, () => 0);
        Assert.True(m.Qo(5) > 0);
        Assert.Equal(m.Qo(5), clone.Cast!.InterruptHealChancePct, 6);
        w.InterruptChannel(hero);
        Assert.Equal(idle, hero.GetEffectiveStats().NeTranh, 6);
        Assert.DoesNotContain(hero.Buffs.ActiveBuffs, b => b.Def.Id == "cast_immunity_nga_my_tg_04");
    }

    [Fact]
    public void ThienAm_FullHealAtEnd_105ManaPerPulse()
    {
        var (w, hero, all) = World();
        hero.SkillLevels["nga_my_tg_13"] = 1;
        double max = hero.GetEffectiveStats().MaxHp;
        hero.CurrentHp = 1;
        double cost = Db.Skills["nga_my_tg_13"].ManaAtLevel(1);
        hero.CurrentMp = cost + 20 * 105;
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_13"], null, 0, 0, out _, out var err), err);
        Assert.Equal(20 * 20.0 / 32, w.ChannelOf(hero)!.Hold, 6);
        CombatTestKit.Run(w, hero, all.Skip(1), 12.51);
        Assert.False(w.IsChanneling(hero));
        Assert.Equal(0, hero.CurrentMp, 6);
        Assert.Equal(max, hero.CurrentHp, 3);
        Assert.DoesNotContain(hero.Buffs.ActiveBuffs, b => b.Def.Id == "buff_nmd_thien_am");
    }

    [Fact]
    public void TuyY_ProcFansSixMissiles()
    {
        var (w, hero, all) = World();
        hero.SkillLevels["nga_my_tg_02"] = 1;
        hero.BaseStats.TiLePhatDongPhuPct = 1;   // KP +100: luôn phát động
        var angles = new List<double>();
        w.OnMissileLaunch += l => angles.Add(Math.Round(l.AngleDeg - hero.FacingDeg, 6));
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_02"], null, 5, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 0.8);
        Assert.Equal(new[] { -50.0, -30, -10, 10, 30, 50 }, angles.OrderBy(a => a).ToArray());
    }

    [Fact]
    public void DuongQuan_DebuffLevels_UoCutsCritDefense()
    {
        var mob = CombatTestKit.Dummy("m", 3, 0);
        mob.BaseStats.PhongThuBaoKich = 200;
        mob.BaseStats.NgoaiPhong = 1000;
        var (w, hero, all) = World(mob);
        hero.SkillLevels["nga_my_tg_09"] = 2;
        var m = Equip((8, true));
        hero.MatTich = m;
        Assert.True(w.TryCast(hero, Db.Skills["nga_my_tg_09"], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 1.6);
        var s = mob.GetEffectiveStats();
        Assert.Equal(1000 * (1 - 0.12), s.NgoaiPhong, 3);
        Assert.Equal(200 - Math.Floor(m.Qo(9) * 0.01 * 200), s.PhongThuBaoKich, 3);
    }
}
