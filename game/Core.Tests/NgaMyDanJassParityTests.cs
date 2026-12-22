using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Nga My Đàn đối chiếu JASS: Tĩnh Dạ Tư (sxxg / jMvv / zOO) và Nguyệt Thực Khúc (sivvt).</summary>
public class NgaMyDanJassParityTests
{
    private const string TinhDaTu = "nga_my_tg_06";
    private const string NguyetThuc = "nga_my_tg_04";
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static (CombatWorld w, CombatEntity hero, List<CombatEntity> all) World(params CombatEntity[] others)
    {
        var hero = CombatTestKit.Caster();
        hero.SectId = "nga_my"; hero.Branch = "tuc_gia"; hero.CurrentMp = 1e6;
        hero.BaseStats.TiLePhatDongPhuPct = -1;
        hero.SkillCatalog = Db.Skills;
        hero.SkillLevels[TinhDaTu] = 1;
        hero.SkillLevels[NguyetThuc] = 1;
        var all = new List<CombatEntity> { hero };
        all.AddRange(others);
        var w = new CombatWorld(Db.Skills, new Random(5)) { EntitySource = () => all };
        foreach (var e in all) w.Register(e);
        return (w, hero, all);
    }

    private static MatTichMods Quyet(int index, bool caoCap)
    {
        var p = new ProgressionState { MatTichTier = 2, MatTichLevel = 1 };
        p.Repeatable.YeuQuyet.Add(index);
        if (caoCap) p.YeuQuyetCaoCap.Add(index);
        Assert.Equal("", YeuQuyetRules.Equip(p, index));
        return YeuQuyetRules.Compute(p, 6);
    }

    [Fact]
    public void YeuQuyetRows_MatchZoN()
    {
        // zoN(lk,3,10,5,75,$7D); zoN(lk,6,Fh,$258,0,1) với Fh = 1000.
        var khucNghe = YeuQuyetRules.Row(6, 2)!;
        var tinhDaTu = YeuQuyetRules.Row(6, 5)!;
        Assert.Equal((10, 5, 75, 125), (khucNghe.QdBase, khucNghe.QdPer, khucNghe.QoBase, khucNghe.QoPer));
        Assert.Equal((1000, 600, 0, 1), (tinhDaTu.QdBase, tinhDaTu.QdPer, tinhDaTu.QoBase, tinhDaTu.QoPer));
    }

    [Fact]
    public void TinhDaTu_EachPulseAddsReduction_AllEndWithTheFirst()
    {
        var mob = CombatTestKit.Dummy("m", 3, 0);
        var (w, hero, all) = World(mob);
        Assert.True(w.TryCast(hero, Db.Skills[TinhDaTu], null, 0, 0, out _, out var err), err);
        double max = 0;
        var seen = new List<double>();
        for (int i = 0; i < 10 * 32; i++)
        {
            CombatTestKit.Run(w, hero, all.Skip(1), 1.0 / 32, 1.0 / 32);
            double now = Math.Round(mob.GetEffectiveStats().ReduceNoiDmgOutPct, 6);
            if (now > max) { max = now; seen.Add(now); }
        }
        Assert.Equal(new[] { 0.2, 0.4, 0.6, 0.8, 1.0 }, seen);
        Assert.True(mob.GetEffectiveStats().ReduceNoiDmgOutPct <= 0.2 + 1e-9);
    }

    [Fact]
    public void SharedExpiry_ReapplyDoesNotRefresh()
    {
        var buffs = new BuffManager();
        var def = new BuffDefinition { Id = "x", Duration = 7.5, MaxStacks = 99, StacksShareFirstExpiry = true };
        buffs.Apply(def, "a");
        buffs.Tick(6);
        buffs.Apply(def, "a");
        Assert.Equal(2, Assert.Single(buffs.ActiveBuffs).Stacks);
        Assert.Equal(1.5, buffs.ActiveBuffs[0].Remaining, 6);
        buffs.Tick(1.5);
        Assert.Empty(buffs.ActiveBuffs);
    }

    [Fact]
    public void TinhDaTu_AdvancedQuyet_WidensRadius()
    {
        var plain = Db.Skills[TinhDaTu];
        var m = Quyet(5, true);
        Assert.Equal(5, m.Qo(6));
        var s = MatTichSkillMods.Apply(plain, m, () => 0);
        Assert.Equal(7.5 + 5 * 0.46875, s.Effects[0].Radius, 6);
        Assert.Equal(7.5 + 5 * 0.46875, s.Effects[1].Radius, 6);
        Assert.Equal(7.5, MatTichSkillMods.Apply(plain, Quyet(5, false), () => 0).Effects[0].Radius, 6);
    }

    private static int DamageHitsAfterInterrupt(bool quyet, bool outOfMana)
    {
        var mob = CombatTestKit.Dummy("m", 3, 0);
        var (w, hero, all) = World(mob);
        var skill = Db.Skills[TinhDaTu];
        if (quyet)
        {
            hero.MatTich = Quyet(5, false);
            // qd = 1000 + 5 × 600 → z8y(.01 × 4000).
            Assert.Equal(40, MatTichSkillMods.Apply(skill, hero.MatTich, () => 0).Effects[1].StatScale, 6);
        }
        int hits = 0;
        w.OnStrike += r => hits += r.Hits.Count(h => h.VictimId == "m" && h.Damage > 0);
        if (outOfMana) hero.CurrentMp = skill.ManaAtLevel(1) + 20 + 5;
        Assert.True(w.TryCast(hero, skill, null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 2);
        Assert.Equal(0, hits);
        if (outOfMana) CombatTestKit.Run(w, hero, all.Skip(1), 2);
        else w.InterruptChannel(hero);
        Assert.False(w.IsChanneling(hero));
        return hits;
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 2)]
    public void TinhDaTu_InterruptDamage_OnlyWithQuyet_TwiceWhenOutOfMana(bool quyet, bool outOfMana, int expected)
        => Assert.Equal(expected, DamageHitsAfterInterrupt(quyet, outOfMana));

    [Fact]
    public void TinhDaTu_FinishedSong_DealsNoDamage()
    {
        var mob = CombatTestKit.Dummy("m", 3, 0);
        var (w, hero, all) = World(mob);
        hero.MatTich = Quyet(5, false);
        int hits = 0;
        w.OnStrike += r => hits += r.Hits.Count(h => h.Damage > 0);
        Assert.True(w.TryCast(hero, Db.Skills[TinhDaTu], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 12);
        Assert.False(w.IsChanneling(hero));
        Assert.Equal(0, hits);
    }

    [Theory]
    [InlineData(true, 0.9)]
    [InlineData(false, 1.0)]
    public void NguyetThucProc_DrainsTenPercentMaxMana_FromPlayersOnly(bool isPlayer, double left)
    {
        var victim = CombatTestKit.Dummy("m", 3, 0);
        victim.IsPlayer = isPlayer;
        victim.BaseStats.MaxMp = 1000;
        var (w, hero, all) = World(victim);
        double max = victim.GetEffectiveStats().MaxMp;
        victim.CurrentMp = max;
        hero.BaseStats.TiLePhatDongPhuPct = 1; // chạm trần 80%, lăn tới khi phát động
        Assert.True(w.TryCast(hero, Db.Skills[NguyetThuc], null, 0, 0, out _, out var err), err);
        double afterFirst = max;
        for (int i = 0; i < 400 && w.IsChanneling(hero) && afterFirst == max; i++)
        {
            CombatTestKit.Run(w, hero, all.Skip(1), 1.0 / 32, 1.0 / 32);
            afterFirst = victim.CurrentMp;
        }
        Assert.Equal(left * max, afterFirst, 3);
    }

    [Fact]
    public void SongStart_CarriesTheRealPulseRadius()
    {
        var (w, hero, _) = World(CombatTestKit.Dummy("m", 3, 0));
        ChannelEventDto? start = null, pulse = null;
        w.OnChannel += c =>
        {
            var dto = CombatNetEvents.Deserialize<ChannelEventDto>(CombatNetEvents.Serialize(CombatNetEvents.ToDto(c)));
            if (c.Phase == "start") start = dto;
            if (c.Phase == "pulse") pulse ??= dto;
        };
        Assert.True(w.TryCast(hero, Db.Skills[TinhDaTu], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 2, 1.0 / 32);
        Assert.Equal(7.5, start!.Radius, 6);
        Assert.Equal(0, pulse!.Radius, 6);
    }

    [Fact]
    public void SongStart_RadiusIncludesMatTich()
    {
        var (w, hero, _) = World(CombatTestKit.Dummy("m", 3, 0));
        hero.MatTich = Quyet(5, caoCap: true);
        double qo = hero.MatTich.Qo(6);
        double radius = 0;
        w.OnChannel += c => { if (c.Phase == "start") radius = c.Radius; };
        Assert.True(w.TryCast(hero, Db.Skills[TinhDaTu], null, 0, 0, out _, out var err), err);
        Assert.True(qo > 0);
        Assert.Equal(7.5 + 0.46875 * qo, radius, 6);
    }
}
