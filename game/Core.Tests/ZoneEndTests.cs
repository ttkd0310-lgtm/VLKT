using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;
using static VLKT.Core.Tests.CombatTestKit;

namespace VLKT.Core.Tests;

/// <summary>Trận pháp bị huỷ trước hạn phải báo cho phía hình ảnh, để không còn trận "ma" không gây sát thương.</summary>
public class ZoneEndTests
{
    private static SkillDefinition Formation()
    {
        var eff = Dmg(SkillShape.TargetCircle, radius: 7.8125);
        eff.Waves = 10; eff.WaveInterval = 1; eff.Delay = 1;
        eff.ZoneGroup = "tran_ky"; eff.ZoneMaxActive = 2; eff.IgnoreDodge = true;
        var skill = Skill("formation", eff);
        skill.Cooldown = 0;
        return skill;
    }

    private static (CombatWorld World, CombatEntity Hero, List<CombatEntity> Dummies, List<ZoneEndDto> Ends, List<StrikeRecord> Strikes) Arrange()
    {
        var (world, hero, dummies) = Setup(Formation());
        var ends = new List<ZoneEndDto>(); var strikes = new List<StrikeRecord>();
        world.OnZoneEnd += ends.Add; world.OnStrike += strikes.Add;
        return (world, hero, dummies, ends, strikes);
    }

    private static int Place(CombatWorld world, CombatEntity hero)
    {
        hero.SkillCooldowns.Clear(); hero.CurrentMp = 100000;
        Assert.True(world.TryCast(hero, hero.SkillCatalog!["formation"], null, 0, 0, out var r, out var error), error);
        return r!.CastId;
    }

    [Fact]
    public void Third_formation_ends_the_oldest_and_only_the_other_two_keep_striking()
    {
        var (world, hero, dummies, ends, strikes) = Arrange();
        int first = Place(world, hero), second = Place(world, hero);
        Assert.Empty(ends);
        int third = Place(world, hero);
        Assert.Equal(new ZoneEndDto(first, 0), Assert.Single(ends));
        Run(world, hero, dummies, 11);
        Assert.Equal(0, strikes.Count(s => s.CastId == first));
        Assert.Equal(10, strikes.Count(s => s.CastId == second));
        Assert.Equal(10, strikes.Count(s => s.CastId == third));
        Assert.Single(ends);
    }

    [Fact]
    public void Dead_caster_ends_the_formation_once_and_reviving_does_not_resume_it()
    {
        var (world, hero, dummies, ends, strikes) = Arrange();
        int cast = Place(world, hero);
        Run(world, hero, dummies, 3.5);
        int before = strikes.Count;
        Assert.Equal(3, before);
        hero.CurrentHp = 0;
        world.Tick(1);
        hero.CurrentHp = 100000;
        for (int i = 0; i < 10; i++) world.Tick(1);
        Assert.Equal(before, strikes.Count);
        Assert.Equal(new ZoneEndDto(cast, 0), Assert.Single(ends));
    }

    [Fact]
    public void Dead_caster_ends_the_picture_of_a_plain_multi_wave_circle_once()
    {
        var skill = Formation();
        skill.Effects[0].ZoneGroup = "";
        var (world, hero, dummies) = Setup(skill);
        var ends = new List<ZoneEndDto>();
        world.OnZoneEnd += ends.Add;
        int cast = Place(world, hero);
        Run(world, hero, dummies, 3.5);
        Assert.Empty(ends);
        hero.CurrentHp = 0;
        for (int i = 0; i < 4; i++) world.Tick(1);
        Assert.Equal(new ZoneEndDto(cast, 0), Assert.Single(ends));
    }

    [Fact]
    public void Poison_beats_are_reported_as_follow_ups_of_the_main_hit()
    {
        var skill = Formation();
        var main = skill.Effects[0];
        main.ZoneGroup = ""; main.Waves = 1; main.Delay = 0;
        var beat = Dmg(SkillShape.TargetCircle, radius: 1);
        beat.Waves = 4; beat.WaveInterval = 1; beat.Delay = 1;
        main.OnHit.Add(beat);
        var (world, hero, dummies) = Setup(skill);
        foreach (var d in dummies.Skip(1)) d.X = 500;
        var strikes = new List<StrikeRecord>();
        world.OnStrike += strikes.Add;
        dummies[0].X = 0; dummies[0].Z = 0;
        Place(world, hero);
        Run(world, hero, dummies.Take(1).ToList(), 5.5);
        Assert.Equal(1, strikes.Count(s => !s.FollowUp));
        Assert.Equal(4, strikes.Count(s => s.FollowUp));
    }

    [Fact]
    public void Reset_ends_every_live_formation()
    {
        var (world, hero, _, ends, _) = Arrange();
        int a = Place(world, hero), b = Place(world, hero);
        world.ResetTransient();
        Assert.Equal(new[] { a, b }, ends.Select(e => e.CastId));
    }

    [Fact]
    public void Every_target_whose_centre_is_within_500_wc3_units_is_hit_each_wave()
    {
        var (world, hero, dummies, _, strikes) = Arrange();
        dummies[0].X = 7.81; dummies[1].X = 7.82;
        Place(world, hero);
        Run(world, hero, dummies, 11);
        Assert.Equal(10, strikes.Count(s => s.Hits.Any(h => h.VictimId == "front")));
        Assert.Equal(0, strikes.Count(s => s.Hits.Any(h => h.VictimId == "front_far")));
    }
}
