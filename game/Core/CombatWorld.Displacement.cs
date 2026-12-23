using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Dời vị trí theo thời gian (map gốc zzk: mỗi nhịp flaj dịch Ww/số nhịp theo góc W0, tắt va chạm) và hiệu ứng con
/// của một đòn (OnHit trên từng nạn nhân, OnEnd tại điểm cuối đạn).
/// </summary>
public sealed partial class CombatWorld
{
    private sealed class Displacement
    {
        public CombatEntity Entity = null!;
        public double Vx, Vz, Remaining, Interval, Accumulated;
        /// <summary>Bay qua chỗ không đi được (điểm đạp) và đáp đúng điểm này; không bị đẩy lùi giữa chừng.</summary>
        public (double X, double Z)? Landing;
        public double LastX, LastZ;
    }

    private readonly List<Displacement> _displacements = new();

    /// <summary>Dời entity (dx, dz) mét đều trong seconds giây; seconds ≤ 0 thì dịch ngay.</summary>
    public void Displace(CombatEntity e, double dx, double dz, double seconds, double interval = 0)
    {
        if (_displacements.Exists(d => d.Landing != null && ReferenceEquals(d.Entity, e))) return;
        _displacements.RemoveAll(d => ReferenceEquals(d.Entity, e));
        e.IsDisplaced = seconds > 0;
        if (seconds <= 0) { MoveClamped(e, e.X + dx, e.Z + dz); return; }
        _displacements.Add(new Displacement { Entity = e, Vx = dx / seconds, Vz = dz / seconds, Remaining = seconds, Interval = interval });
    }

    /// <summary>Bay thẳng tới (x, z) trong seconds giây, qua cả sông và vách.</summary>
    private void Fly(CombatEntity e, double x, double z, double seconds)
    {
        _displacements.RemoveAll(d => ReferenceEquals(d.Entity, e));
        e.IsDisplaced = true;
        _displacements.Add(new Displacement
        {
            Entity = e, Vx = (x - e.X) / seconds, Vz = (z - e.Z) / seconds, Remaining = seconds, Landing = (x, z), LastX = e.X, LastZ = e.Z
        });
    }

    /// <returns>false khi có thứ khác (dịch chuyển, hồi sinh) đã đưa người bay đi chỗ khác.</returns>
    private static bool FlyStep(Displacement d, double x, double z, double step)
    {
        var e = d.Entity;
        if (double.Hypot(e.X - d.LastX, e.Z - d.LastZ) > .5) return false;
        (e.X, e.Z) = d.Remaining - step <= 1e-9 ? (x, z) : (e.X + d.Vx * step, e.Z + d.Vz * step);
        (d.LastX, d.LastZ) = (e.X, e.Z);
        return true;
    }

    public bool IsDisplaced(CombatEntity e) => _displacements.Exists(d => ReferenceEquals(d.Entity, e));

    private void TickDisplacements(double dt)
    {
        for (int i = _displacements.Count - 1; i >= 0; i--)
        {
            var d = _displacements[i];
            if (!d.Entity.IsAlive)
            {
                d.Entity.IsDisplaced = false;
                _displacements.RemoveAt(i);
                continue;
            }
            d.Accumulated += dt;
            double elapsed = d.Interval > 0 ? Math.Floor((d.Accumulated + 1e-10) / d.Interval) * d.Interval : d.Accumulated;
            if (elapsed <= 0) continue;
            d.Accumulated -= elapsed;
            double step = Math.Min(elapsed, d.Remaining);
            if (d.Landing is { } land)
            {
                if (!FlyStep(d, land.X, land.Z, step)) d.Remaining = 0;
            }
            else MoveClamped(d.Entity, d.Entity.X + d.Vx * step, d.Entity.Z + d.Vz * step);
            d.Remaining -= step;
            if (d.Remaining <= 1e-9)
            {
                d.Entity.IsDisplaced = false;
                _displacements.RemoveAt(i);
            }
        }
    }

    private void MoveClamped(CombatEntity e, double tx, double tz)
    {
        if (Pathing != null)
        {
            double len = double.Hypot(tx - e.X, tz - e.Z);
            (tx, tz) = Pathing.ClampDash(e.X, e.Z, tx, tz, len);
        }
        e.X = tx; e.Z = tz;
    }

    // zLD runs after zzy. Unlike zzQ, it checks u7, not TAUREN, and uses 1/32s ticks.
    private void TryAdvancedKnockdown(PendingStrike p, CombatEntity victim, CaoCapBonusDef bonus, int tier)
    {
        if (!victim.IsAlive || victim.Invulnerable ||
            (victim.Buffs.GetActiveControl() & ControlStatus.Knockdown) != 0) return;
        foreach (var buff in victim.Buffs.ActiveBuffs)
            if ((buff.Def.ImmuneControls & ControlStatus.Knockdown) != 0 ||
                (victim.IsChanneling && buff.Def.ControlImmuneWhileChanneling)) return;

        var stats = victim.GetEffectiveStats();
        if (Rng.NextDouble() * 100 < stats.ControlImmunePct) return;
        double chance = (bonus.TargetKnockdownChanceBase + bonus.TargetKnockdownChancePerRl * tier)
            / (1 + stats.ControlRateReducePct);
        if (Rng.NextDouble() * 100 > chance) return;
        double seconds = bonus.TargetKnockdownSeconds / (1 + stats.ControlDurationReducePct);
        double duration = Math.Max(1, Math.Truncate(seconds / MissileStep)) * MissileStep;
        PlayClip(victim, "death", 1.5, duration);
        GiveBuff(p.Caster, victim, new BuffDefinition
        {
            Id = $"kd_cc_{p.Skill.Id}", Name = "Đánh Ngã", IsDebuff = true,
            Duration = duration, Control = ControlStatus.Knockdown
        }, null);
    }

    /// <summary>Đẩy lùi / kéo nạn nhân theo eff (zzy): boss không bị đẩy; miễn theo fT (ControlImmunePct) và Wp (KnockbackResistPct).</summary>
    private void ApplyKnockback(PendingStrike p, SkillEffectDef eff, CombatEntity v)
    {
        double distance = eff.PullStopDistance is { } stop
            ? stop - double.Hypot(v.X - p.OriginX, v.Z - p.OriginZ) : eff.KnockbackDistance;
        if (distance == 0 || v.IsBoss) return;
        if (eff.KnockbackFinalWaveOnly && p.Wave < p.TotalWaves - 1) return;
        if (eff.KnockbackMinDistance > 0 && double.Hypot(v.X - p.CenterX, v.Z - p.CenterZ) < eff.KnockbackMinDistance) return;
        double chance = p.KnockbackGuaranteed ? 100.0 : eff.KnockbackChancePct;
        if (chance <= 0 || chance < 100.0 && Rng.NextDouble() * 100.0 > chance) return;
        var st = v.GetEffectiveStats();
        if (Rng.NextDouble() * 100 < st.ControlImmunePct || Rng.NextDouble() < st.KnockbackResistPct) return;
        foreach (var nb in v.Buffs.ActiveBuffs)
            if (nb.Def.NegateKnockbackChancePct > 0 && Rng.NextDouble() * 100 <= nb.Def.NegateKnockbackChancePct) return;
        double dx, dz;
        if (eff.KnockbackDirection == "cast") { dx = p.DirX; dz = p.DirZ; }
        else
        {
            dx = v.X - p.CenterX; dz = v.Z - p.CenterZ;
            double len = double.Hypot(dx, dz);
            // On the centre the map's angle is Atan2(0, 0) = 0: the unit moves |distance| toward WC3 angle 0
            // (+X) whether it is pushed (angle centre→victim) or pulled (angle victim→centre, positive distance).
            if (len < 1e-6) { dx = Math.Sign(distance); dz = 0; } else { dx /= len; dz /= len; }
        }
        Displace(v, dx * distance, dz * distance, eff.KnockbackSeconds);
        if (eff.KnockbackSeconds > 0)
            GiveBuff(p.Caster, v, new BuffDefinition
            {
                Id = "knockback_skill", Name = "Đẩy lùi", IsDebuff = true, Duration = eff.KnockbackSeconds, Control = ControlStatus.Knockback
            }, null);
    }

    /// <summary>Xếp lịch các hiệu ứng con tại (cx, cz), mục tiêu target (shape Single dùng target), kế thừa hệ số của đòn cha.</summary>
    private void ScheduleChildren(PendingStrike parent, List<SkillEffectDef> kids, double cx, double cz, CombatEntity? target)
    {
        foreach (var kid in kids)
        {
            if (!kid.Enabled) continue;
            for (int w = 0; w < Math.Max(1, kid.Waves); w++)
            {
                var c = new PendingStrike
                {
                    CastId = parent.CastId, StrikeIndex = NextStrikeIndex(parent.CastId), EffectIndex = parent.EffectIndex, Wave = w, PulseCharged = true,
                    Level = parent.Level, DueAt = Time + kid.Delay + w * kid.WaveInterval, Caster = parent.Caster, Skill = parent.Skill,
                    Effect = kid, OriginX = cx, OriginZ = cz, DirX = parent.DirX, DirZ = parent.DirZ, CenterX = cx, CenterZ = cz,
                    PoisonSourceStrike = parent.StrikeIndex,
                    DashStartX = cx, DashStartZ = cz, Target = target, DamageMult = kid.OwnDamageMult ? 1.0 : parent.DamageMult,
                    TotalWaves = Math.Max(1, kid.Waves)
                };
                if (kid.WaveAdvance > 0)
                    (c.CenterX, c.CenterZ) = SkillHitShapeResolver.WaveCenter(kid, w, cx, cz, parent.DirX, parent.DirZ);
                if (kid.ReverseFlight)
                {
                    c.Wave = parent.Wave;
                    c.ScatterLocked = true;
                    c.DueAt = parent.DueAt + kid.Delay + w * kid.WaveInterval;
                    (c.DirX, c.DirZ) = (-parent.DirX, -parent.DirZ);
                }
                if (c.DueAt <= Time) ExecuteStrike(c);
                else _pending.Add(c);
            }
        }
    }
}
