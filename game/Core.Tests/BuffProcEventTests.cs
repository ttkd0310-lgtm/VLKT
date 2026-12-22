using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;
using static VLKT.Core.Tests.CombatTestKit;

namespace VLKT.Core.Tests;

/// <summary>Sự kiện trình diễn khi buff phát huy tác dụng (phản đòn, hoá giải, triệt tiêu khống chế...): chỉ để vẽ, không đổi số liệu.</summary>
public class BuffProcEventTests
{
    private static (CombatWorld w, CombatEntity hero, CombatEntity foe, List<BuffProcRecord> seen) World()
    {
        var (w, hero, dummies) = Setup(Skill("noop", Dmg(SkillShape.Single)));
        var seen = new List<BuffProcRecord>();
        w.OnBuffProc += seen.Add;
        return (w, hero, dummies[0], seen);
    }

    private static BuffDefinition Buff(string id, Action<BuffDefinition> set)
    {
        var d = new BuffDefinition { Id = id, Name = id, Duration = 60 };
        set(d);
        return d;
    }

    private static BuffDefinition Stun(string id = "stun_test") => new()
    {
        Id = id, Name = "Choáng", IsDebuff = true, Duration = 2, Control = ControlStatus.Stun, ControlRatePct = 100
    };

    [Fact]
    public void Full_damage_negation_reports_negate_once_on_the_next_world_tick()
    {
        var (w, hero, _, seen) = World();
        hero.Buffs.Apply(Buff("kim_chung", d => d.DamageNegateChancePct = 100), hero.Id);

        Assert.Equal(0, DamageNegateRules.Apply(hero, 500, () => 0.5));
        Assert.Empty(seen);
        w.Tick(0.05);
        var p = Assert.Single(seen);
        Assert.Equal(new BuffProcRecord(hero.Id, "kim_chung", BuffProcKind.Negate, "", 0), p);
        w.Tick(0.05);
        Assert.Single(seen);
    }

    [Fact]
    public void Half_damage_reports_halve()
    {
        var (w, hero, _, seen) = World();
        hero.Buffs.Apply(Buff("ho_the", d => d.DamageHalveChancePct = 100), hero.Id);

        Assert.Equal(250, DamageNegateRules.Apply(hero, 500, () => 0.5));
        w.Tick(0.05);
        Assert.Equal(BuffProcKind.Halve, Assert.Single(seen).Kind);
    }

    [Fact]
    public void Failed_negation_roll_reports_nothing()
    {
        var (w, hero, _, seen) = World();
        hero.Buffs.Apply(Buff("kim_chung", d => d.DamageNegateChancePct = 10), hero.Id);

        Assert.Equal(500, DamageNegateRules.Apply(hero, 500, () => 0.5));
        w.Tick(0.05);
        Assert.Empty(seen);
    }

    [Fact]
    public void Chance_based_control_negation_reports_control_negated()
    {
        var (w, hero, _, seen) = World();
        hero.Buffs.Apply(Buff("bat_dong", d => { d.NegateControls = ControlStatus.Stun; d.NegateControlsChancePct = 100; }), hero.Id);

        var resolved = ControlResistRules.Resolve(hero, Stun(), new Random(1));
        Assert.True(resolved == null || resolved.Control == ControlStatus.None);
        w.Tick(0.05);
        Assert.Equal(new BuffProcRecord(hero.Id, "bat_dong", BuffProcKind.ControlNegated, "", 0), Assert.Single(seen));
    }

    [Fact]
    public void Charge_guard_reports_charges_left_after_each_negation()
    {
        var (w, hero, _, seen) = World();
        hero.Buffs.Apply(Buff("yeu_co", d => d.ControlCharges = 2), hero.Id);
        var rng = new Random(3);

        ControlResistRules.Resolve(hero, Stun("stun_a"), rng);
        ControlResistRules.Resolve(hero, Stun("stun_b"), rng);
        w.Tick(0.05);

        Assert.Equal(new[] { 1, 0 }, seen.Select(p => p.ChargesLeft).ToArray());
        Assert.All(seen, p => Assert.Equal(BuffProcKind.ControlNegated, p.Kind));
        Assert.DoesNotContain(hero.Buffs.ActiveBuffs, b => b.Def.Id == "yeu_co");
    }

    [Fact]
    public void Periodic_cleanse_reports_only_when_a_control_was_removed()
    {
        var (w, hero, _, seen) = World();
        hero.Buffs.Apply(Buff("ne_thu", d => { d.CleanseControls = ControlStatus.Stun; d.CleanseChancePct = 100; d.TickInterval = 0.5; }), hero.Id);

        hero.Tick(0.5);
        w.Tick(0.05);
        Assert.Empty(seen);

        hero.Buffs.Apply(Stun(), "foe");
        hero.Tick(0.5);
        w.Tick(0.05);
        Assert.Equal(new BuffProcRecord(hero.Id, "ne_thu", BuffProcKind.Cleanse, "", 0), Assert.Single(seen));
        Assert.DoesNotContain(hero.Buffs.ActiveBuffs, b => b.Def.Id == "stun_test");
    }

    [Fact]
    public void Attacker_stun_reports_the_attacker_as_other_entity()
    {
        var (w, hero, foe, seen) = World();
        foe.IsStaticDummy = false;
        hero.Buffs.Apply(Buff("huyen_phong", d => { d.AttackerStunChance = 1; d.AttackerStunSeconds = 1; d.AttackerControlKind = ControlStatus.Stun; d.AttackerControlRatePct = 100; }), hero.Id);

        var stun = AttackedReactionRules.OnAttacked(foe, hero, new Random(5));
        w.Tick(0.05);

        Assert.NotNull(stun);
        Assert.Equal(new BuffProcRecord(hero.Id, "huyen_phong", BuffProcKind.AttackerControlled, foe.Id, 0), Assert.Single(seen));
    }

    [Fact]
    public void Basic_attack_reflect_reports_reflect_with_the_attacker()
    {
        var (w, hero, foe, seen) = World();
        foe.IsStaticDummy = false;
        hero.Buffs.Apply(Buff("kim_chung", d => { d.AttackedReflectGanCotScale = 1; d.AttackedReflectRange = 10; }), hero.Id);

        w.ReactToBasicAttack(foe, hero);
        w.Tick(0.05);

        Assert.Contains(new BuffProcRecord(hero.Id, "kim_chung", BuffProcKind.Reflect, foe.Id, 0), seen);
    }

    [Fact]
    public void Dealt_damage_reflect_reports_once_on_the_attacker_and_keeps_the_reflected_amount()
    {
        var (w, hero, foe, seen) = World();
        foe.Buffs.Apply(Buff("thi_co", d => { d.IsDebuff = true; d.DealtDamageReflectFlat = 100; }), hero.Id);
        double before = foe.CurrentHp;

        w.Sink.Apply(foe, hero, 1, "attack");
        w.Tick(0.05);

        Assert.Equal(100 * CombatDamageSink.ReflectHeroFactor, before - foe.CurrentHp, 6);
        Assert.Equal(new BuffProcRecord(foe.Id, "thi_co", BuffProcKind.Reflect, hero.Id, 0), Assert.Single(seen));
    }

    [Fact]
    public void Second_strike_buff_reports_extra_hit_on_the_caster()
    {
        var eff = Dmg(SkillShape.Single);
        eff.SecondStrikeBuff = "thong_ty";
        var sk = Skill("ba_vuong", eff);
        var (w, hero, dummies) = Setup(sk);
        var seen = new List<BuffProcRecord>();
        w.OnBuffProc += seen.Add;
        hero.Buffs.Apply(new BuffDefinition { Id = "thong_ty", Name = "Thông Tý Quyền", Duration = 180 }, hero.Id);

        Assert.True(w.TryCast(hero, sk, dummies[0], 4, 0, out _, out var err), err);
        w.Tick(0.05);

        Assert.Equal(new BuffProcRecord(hero.Id, "thong_ty", BuffProcKind.ExtraHit, "", 0), Assert.Single(seen));
    }

    [Fact]
    public void Buff_event_carries_stacks_and_control_charges()
    {
        var rec = new BuffRecord("hero", "yeu_co", 30, true) { Stacks = 2, Charges = 15 };
        var dto = CombatNetEvents.Deserialize<BuffEventDto>(CombatNetEvents.Serialize(CombatNetEvents.ToDto(rec)))!;
        Assert.Equal(2, dto.Stacks);
        Assert.Equal(15, dto.Charges);

        var old = CombatNetEvents.Deserialize<BuffEventDto>("{\"EntityId\":\"hero\",\"BuffId\":\"b\",\"Duration\":1,\"Applied\":true}")!;
        Assert.Equal(1, old.Stacks);
        Assert.Equal(0, old.Charges);
    }

    [Fact]
    public void Buff_event_carries_the_element_the_buff_currently_grants()
    {
        var eff = new SkillEffectDef
        {
            Kind = SkillEffectKind.ApplyBuff, Shape = SkillShape.SelfCircle, TargetTeam = TargetTeam.Self, Radius = 0.1,
            Buff = new BuffDefinition { Id = "phu_ky", Name = "Phụ Kỳ Lệnh", Duration = 30, OverrideElement = ElementType.Tho }
        };
        var sk = Skill("phu_ky_lenh", eff);
        var (w, hero, _) = Setup(sk);
        var seen = new List<BuffRecord>();
        w.OnBuff += seen.Add;

        Assert.True(w.TryCast(hero, sk, hero, hero.X, hero.Z, out _, out var err), err);

        var rec = Assert.Single(seen, r => r.BuffId == "phu_ky");
        Assert.Equal("Tho", rec.Element);
        Assert.Equal("Tho", CombatNetEvents.ToDto(rec).Element);
        Assert.Equal("", CombatNetEvents.Deserialize<BuffEventDto>("{\"EntityId\":\"h\",\"BuffId\":\"b\",\"Duration\":1,\"Applied\":true}")!.Element);
    }

    [Fact]
    public void Proc_event_round_trips_through_json()
    {
        var dto = CombatNetEvents.ToDto(new BuffProcRecord("hero", "yeu_co", BuffProcKind.ControlNegated, "", 3));
        Assert.Equal(dto, CombatNetEvents.Deserialize<BuffProcEventDto>(CombatNetEvents.Serialize(dto)));
    }
}
