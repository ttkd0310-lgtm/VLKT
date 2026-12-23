using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public sealed partial class CombatWorld
{
    /// <summary>Mã chiêu của mọi đòn thú trong sự kiện trúng đòn.</summary>
    public const string PetAttackSkillId = "pet_attack";
    private static readonly SkillDefinition PetAttackSkill = new() { Id = PetAttackSkillId, Name = "Cương Thi" };

    /// <summary>zIzqa: thú (Cương Thi / Oán Hồn) ra đòn vào victim thì tung đòn riêng của loại đó, tính cho chủ.</summary>
    public void OnPetAttack(CombatEntity pet, CombatEntity victim)
    {
        if (!pet.IsAlive || pet.PetKind == "" || !CuongThiAttacks.ByUnit.TryGetValue(pet.UnitTypeId, out var volleys)) return;
        if (FindEntity(pet.OwnerId) is not { } owner) return;
        double baseDmg = pet.GetEffectiveStats().NgoaiCong;
        double thiLiet = CuongThiAttacks.ThiLietMult(pet, owner);
        double dx = victim.X - pet.X, dz = victim.Z - pet.Z, len = Math.Max(1e-6, double.Hypot(dx, dz));
        dx /= len; dz /= len;
        int castId = _nextCastId++;
        // qG7sb uO ô 10: đợt đầu của đòn gây độc lên mọi kẻ trúng, rồi khóa AttackPoisonCooldown giây (zci).
        SkillEffectDef? poisonOnHit = null;
        if (pet.PetAttackPoisonScale > 0 && Time >= pet.PetAttackPoisonReadyAt)
        {
            pet.PetAttackPoisonReadyAt = Time + pet.PetAttackPoisonCooldown;
            int bp = owner.IsPlayer ? JassCombatCurves.StartingPotential : 0;
            poisonOnHit = new SkillEffectDef
            {
                Kind = SkillEffectKind.Damage, Shape = SkillShape.Single, TargetTeam = TargetTeam.Enemy, StatScale = 0, FlatBase = 0, IgnoreDodge = true,
                Buff = new BuffDefinition
                {
                    Id = "dot_pet_attack_" + pet.UnitTypeId, Name = "Trúng độc", IsDebuff = true, Duration = pet.PetAttackPoisonTicks, TickInterval = 1,
                    TickDamageKind = DamageKind.Poison, IndependentInstances = true,
                    TickDamage = (pet.PetAttackPoisonScale * (owner.Potentials.NoiCong + bp) + owner.GetEffectiveStats().DocSat) * PetNx15Mult(owner),
                },
            };
        }
        for (int vi = 0; vi < volleys.Length; vi++)
        {
            var v = volleys[vi];
            var eff = BuildPetVolley(v, pet, owner, baseDmg, thiLiet);
            if (vi == 0 && poisonOnHit != null)
            {
                eff.OnHitOnDodge = true;
                eff.OnHit.Add(poisonOnHit);
            }
            var angles = v.MissileAngles.Count > 0 ? v.MissileAngles : new List<double> { 0 };
            for (int w = 0; w < Math.Max(1, v.Waves); w++)
                foreach (var a in angles)
                {
                    double r = a * Math.PI / 180, ca = Math.Cos(r), sa = Math.Sin(r);
                    double ddx = dx * ca - dz * sa, ddz = dx * sa + dz * ca;
                    var p = new PendingStrike
                    {
                        CastId = castId, StrikeIndex = NextStrikeIndex(castId), EffectIndex = 0, Effect = eff, Wave = w, TotalWaves = v.Waves,
                        Skill = PetAttackSkill, Caster = owner, Level = 1, DueAt = Time + v.Delay + w * v.Interval,
                        OriginX = pet.X, OriginZ = pet.Z, DirX = ddx, DirZ = ddz,
                        CenterX = v.AtPet ? pet.X : victim.X, CenterZ = v.AtPet ? pet.Z : victim.Z,
                        Target = victim, SourcePet = pet,
                        DamageMult = v.DoubleChancePct > 0 && Rng.NextDouble() * 100 <= v.DoubleChancePct ? 2 : 1,
                    };
                    if (p.DueAt <= Time) ExecuteStrike(p); else _pending.Add(p);
                }
        }
    }

    /// <summary>zFy…zcd (đòn đánh 20 loại Cương Thi): sát thương ×(1 + .05 × Nx[15]) của chủ (huyệt Bách Li).</summary>
    public static double PetNx15Mult(CombatEntity owner) => 1 + 0.05 * owner.MatTich.Gate("Nx15");

    private static SkillEffectDef BuildPetVolley(CuongThiAttacks.Volley v, CombatEntity pet, CombatEntity owner, double baseDmg, double thiLiet)
    {
        var eff = new SkillEffectDef
        {
            Kind = SkillEffectKind.Damage, TargetTeam = TargetTeam.Enemy, DamageKind = v.Kind, Element = v.Element,
            HitBuffs = v.Controls.Select(c => c.CloneDefinition()).ToList(),
            NonBossTargetHpLossPct = v.NonBossCurHpLossPct, TargetManaLossOfMaxPct = v.TargetManaLossOfMaxPct,
            ArmorRatioDamageStat = v.ArmorRatioStat,
            SourcePetHealPctMaxHp = v.PetHealPctMaxHp,
        };
        if (v.OwnerAllPotentials)
        {
            int bp = owner.IsPlayer ? JassCombatCurves.StartingPotential : 0;
            var po = owner.Potentials;
            eff.FlatBase = (40 + 10 * owner.SkillLevels.GetValueOrDefault(CuongThiAttacks.VoThienSkillId))
                * (po.SucManh + po.ThanPhap + po.NoiCong + po.GanCot + 4 * bp);
            eff.StatScale = 0; eff.NonBossDamageMult = 1.5; eff.IgnoreDodge = true;
        }
        else if (v.UsesOwnerInternal) { eff.StatScale = CuongThiAttacks.OanHonScale(pet, owner) * thiLiet; eff.FlatBase = 0; }
        else { eff.StatScale = 0; eff.FlatBase = baseDmg * v.Scale * thiLiet; }
        eff.SourcePetHealPctOfFlat = v.PetHealPctOfHit;
        eff.PowerMult = PetNx15Mult(owner);
        eff.FlatBase *= pet.PetAttackMult;
        eff.StatScale *= pet.PetAttackMult;
        if (v.MissileAngles.Count > 0)
        {
            eff.Shape = SkillShape.Line; eff.Length = (50 + 900) / 64.0; eff.LineWidth = 200 / 64.0;
        }
        else if (v.RadiusWc3 > 0) { eff.Shape = SkillShape.TargetCircle; eff.Radius = v.RadiusWc3 / 64.0; }
        else eff.Shape = SkillShape.Single;
        if (v.KnockbackChancePct > 0)
        {
            eff.KnockbackDistance = 150 / 64.0; eff.KnockbackSeconds = 0.3; eff.KnockbackChancePct = v.KnockbackChancePct;
            eff.KnockbackDirection = v.KnockbackAlongFacing ? "cast" : "away";
        }
        if (v.PoisonTicks > 0)
        {
            // zFU: mỗi 1s VrK(độc) (công gốc × k + Ot), Ot đã có trong TickDamage.
            var dot = new BuffDefinition
            {
                Id = "dot_cuong_thi_" + pet.UnitTypeId, Name = "Trúng độc", IsDebuff = true, Duration = v.PoisonTicks, TickInterval = 1,
                TickDamageKind = DamageKind.Poison, IndependentInstances = true,
                TickDamage = (baseDmg * v.PoisonScale + owner.GetEffectiveStats().DocSat) * PoisonThiLiet(pet.UnitTypeId, thiLiet),
            };
            eff.OnHitOnDodge = true;
            eff.OnHitChancePct = v.PoisonChancePct;
            eff.OnHit.Add(new SkillEffectDef
            {
                Kind = SkillEffectKind.Damage, Shape = SkillShape.Single, TargetTeam = TargetTeam.Enemy, StatScale = 0, FlatBase = 0,
                IgnoreDodge = true, Buff = dot
            });
            if (eff.FlatBase == 0 && eff.StatScale == 0) eff.IgnoreDodge = true;
        }
        return eff;
    }

    // zF5/zcd nhân Thi Liệt vào độc; zc2 (SKg) thì không.
    private static double PoisonThiLiet(string unit, double thiLiet) => unit == "n00G" ? 1.0 : thiLiet;
}
