using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Luật kỹ năng theo map gốc: tung phụ hiệu, đạo phù tách nhánh từ điểm nổ,
/// phụ hiệu của buff tự thân, giảm thời gian bị chậm / tê liệt.
/// </summary>
public sealed partial class CombatWorld
{
    /// <summary>Tung xác suất từng phụ hiệu: (cấp + gốc) %, cộng tỉ lệ phát động phụ, tối đa 80%.</summary>
    /// <summary>Buff phụ hiệu gắn lên mục tiêu, tính sát thương độc theo chỉ số người thi triển lúc phát động.</summary>
    private static BuffDefinition? ProcTargetBuff(CombatEntity caster, SkillDefinition skill, ProcDef proc)
    {
        if (proc.TargetBuff == null || (proc.TargetDotNoiCongScale <= 0 && !proc.TargetBuffFirstVictimOnly && proc.TargetCastHpLossPotentialScale <= 0))
            return proc.TargetBuff;
        var c = proc.TargetBuff.CloneDefinition();
        if (proc.TargetCastHpLossPotentialScale > 0)
        {
            var st = caster.GetEffectiveStats();
            c.CastHpLoss = proc.TargetCastHpLossPotentialScale * (st.SucManhTotal + st.NoiCongTotal + st.GanCotTotal + st.ThanPhapTotal);
        }
        if (proc.TargetDotNoiCongScale > 0)
        {
            int basePot = caster.IsPlayer ? JassCombatCurves.StartingPotential : 0;
            c.TickDamage = proc.TargetDotNoiCongScale * (caster.Potentials.NoiCong + basePot) + caster.GetEffectiveStats().DocSat;
            if (proc.TargetDotUsesTagMult) c.TickDamage *= caster.GetTagDamageMultiplier(skill.Tags);
        }
        if (proc.TargetBuffFirstVictimOnly) _onceBuffs.Add(c, new OnceFlag());
        return c;
    }

    private sealed class OnceFlag { public bool Claimed; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BuffDefinition, OnceFlag> _onceBuffs = new();

    /// <summary>Buff phụ hiệu TargetBuffFirstVictimOnly chỉ gắn cho mục tiêu đầu tiên; buff thường luôn trả true.</summary>
    private static bool TryClaimProcBuff(BuffDefinition b)
    {
        if (!_onceBuffs.TryGetValue(b, out var f)) return true;
        if (f.Claimed) return false;
        f.Claimed = true;
        return true;
    }

    private List<ProcDef> RollProcs(CombatEntity caster, SkillEffectDef eff, int lv, SkillCastResult? cast = null)
    {
        var hit = new List<ProcDef>();
        if (eff.Procs.Count == 0) return hit;
        var stats = caster.GetEffectiveStats();
        foreach (var proc in eff.Procs)
        {
            int procLv = proc.ChanceLevelSkillId.Length > 0 ? caster.SkillLevels.GetValueOrDefault(proc.ChanceLevelSkillId, 0) : lv;
            double chance = proc.NoCap
                ? Math.Clamp((proc.ChanceBase + proc.ChancePerLevel * procLv) / 100.0 + stats.TiLePhatDongPhuPct, 0.0, 1.0)
                : Math.Clamp(proc.Chance(procLv) / 100.0 + stats.TiLePhatDongPhuPct, 0.0, 0.80);
            double roll;
            bool fresh = true;
            if (cast != null && eff.SharedProcKey.Length > 0)
            {
                var rolls = cast.SharedRolls ??= new();
                string key = eff.SharedProcKey + ":" + proc.Name;
                fresh = !rolls.TryGetValue(key, out roll);
                if (fresh) rolls[key] = roll = Rng.NextDouble();
            }
            else roll = Rng.NextDouble();
            if (roll >= chance) continue;
            hit.Add(proc);
            // Lần roll dùng chung của cùng một lần thi triển chỉ báo một lần, như V5y chạy một lần trong nhánh trúng.
            if (fresh && proc.ShowText && proc.Name.Length > 0)
                OnProcText?.Invoke(new ProcTextEventDto(caster.Id, proc.Name, caster.X, caster.Z));
        }
        return hit;
    }

    /// <summary>Đạo phù bay tới kẻ địch đầu tiên trên đường (hoặc hết tầm) rồi tách các nhánh từ điểm đó.</summary>
    private void ScheduleBranches(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv,
        CombatEntity? target, SkillCastResult res, List<PendingStrike> immediate,
        double dmgMult, double extraStun, BuffDefinition? extraBuff)
    {
        if (eff.RandomBranchAngleRangesDeg.Count >= 4 && eff.BranchOriginDistance > 0)
        {
            int waves = Math.Max(1, eff.Waves);
            int pairCount = eff.RandomBranchAngleRangesDeg.Count / 2;
            for (int wave = 0; wave < waves; wave++)
            {
                for (int pair = 0; pair < pairCount; pair++)
                {
                    double min = eff.RandomBranchAngleRangesDeg[pair * 2];
                    double max = eff.RandomBranchAngleRangesDeg[pair * 2 + 1];
                    double deg = min + Rng.NextDouble() * (max - min);
                    double a = deg * Math.PI / 180.0;
                    double outwardX = Math.Cos(a), outwardZ = -Math.Sin(a);
                    double dirX = eff.BranchDirectionReversed ? -outwardX : outwardX;
                    double dirZ = eff.BranchDirectionReversed ? -outwardZ : outwardZ;
                    double ox = res.OriginX + outwardX * eff.BranchOriginDistance;
                    double oz = res.OriginZ + outwardZ * eff.BranchOriginDistance;
                    ((res.Geometry ??= new()).Angles ??= new()).Add(deg);
                    AddStrike(new PendingStrike
                    {
                        CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx,
                        Wave = wave * pairCount + pair, Level = lv,
                        DueAt = Time + eff.Delay + wave * eff.WaveInterval,
                        Caster = caster, Skill = skill, Target = target,
                        OriginX = ox, OriginZ = oz, DirX = dirX, DirZ = dirZ,
                        CenterX = ox, CenterZ = oz, DashStartX = ox, DashStartZ = oz,
                        DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
                    }, res, immediate);
                }
            }
            return;
        }
        if (eff.RandomOriginSquareHalf > 0)
        {
            // zLN: mỗi đạn xuất phát ở điểm ngẫu nhiên trong hình vuông quanh caster, bay theo góc ngẫu nhiên 0..360°.
            double h = eff.RandomOriginSquareHalf;
            for (int wave = 0; wave < Math.Max(1, eff.Waves); wave++)
            {
                double ox = res.OriginX + (2 * Rng.NextDouble() - 1) * h, oz = res.OriginZ + (2 * Rng.NextDouble() - 1) * h;
                double deg = Rng.NextDouble() * 360, a = deg * Math.PI / 180.0;
                ((res.Geometry ??= new()).Angles ??= new()).Add(deg);
                (res.Geometry.MissileOrigins ??= new()).Add(new(ox, oz));
                AddStrike(new PendingStrike
                {
                    CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Wave = wave, Level = lv,
                    DueAt = Time + eff.Delay + wave * eff.WaveInterval, Caster = caster, Skill = skill, Target = target,
                    OriginX = ox, OriginZ = oz, DirX = Math.Cos(a), DirZ = -Math.Sin(a),
                    CenterX = ox, CenterZ = oz, DashStartX = ox, DashStartZ = oz,
                    DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
                }, res, immediate);
            }
            return;
        }
        double travel = eff.BranchWaves ? 0 : ProbeTravel(caster, eff, res.OriginX, res.OriginZ, res.DirX, res.DirZ);
        double ix = res.OriginX + res.DirX * travel, iz = res.OriginZ + res.DirZ * travel;
        double due = Time + eff.Delay + (eff.ProbeSpeed > 0 ? travel / eff.ProbeSpeed : 0);
        double baseAngle = eff.AbsoluteBranchAngles ? 0 : Math.Atan2(-res.DirZ, res.DirX);
        var angles = eff.BranchAnglesDeg.Count > 0 ? eff.BranchAnglesDeg : new List<double> { 0 };
        var offsets = eff.LateralOffsets.Count > 0 ? eff.LateralOffsets : new List<double> { 0 };
        int w = 0;
        if (eff.LiveFacingVolley)
        {
            for (int wave = 0; wave < Math.Max(1, eff.Waves); wave++)
            foreach (double angle in angles)
            {
                int seed = Rng.Next();
                ((res.Geometry ??= new()).MissileSeeds ??= new()).Add(seed);
                AddStrike(new PendingStrike
                {
                    CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx,
                    Wave = w++, WaveAngleDeg = (eff.LockCastDirection ? baseAngle * 180 / Math.PI : 0) +
                        (eff.VolleyRotationsDeg.Count > 0 ? eff.VolleyRotationsDeg[wave % eff.VolleyRotationsDeg.Count] : 0) + angle + (eff.RandomBranchRotationMaxDeg > 0
                        ? Rng.NextDouble() * eff.RandomBranchRotationMaxDeg : 0),
                    MissileSeed = seed,
                    Level = lv, DueAt = due + wave * eff.WaveInterval,
                    Caster = caster, Skill = skill, Target = target,
                    DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
                }, res, immediate);
            }
            return;
        }
        if (eff.LaunchFacingJitterDeg > 0)
        {
            for (int wave = 0; wave < eff.Waves; wave++)
                AddStrike(new PendingStrike
                {
                    CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx,
                    Wave = wave, Level = lv, DueAt = due + wave * eff.WaveInterval,
                    Caster = caster, Skill = skill, Target = target,
                    DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
                }, res, immediate);
            return;
        }
        if (eff.VolleyRotationMaxDeg > 0 || eff.VolleyRotationsDeg.Count > 0)
        {
            var rotations = (res.Geometry ??= new()).Angles ??= new();
            for (int wave = 0; wave < eff.Waves; wave++)
            {
                double rotation = eff.VolleyRotationsDeg.Count > 0
                    ? eff.VolleyRotationsDeg[wave % eff.VolleyRotationsDeg.Count]
                    : Rng.NextDouble() * eff.VolleyRotationMaxDeg;
                rotations.Add(rotation);
                foreach (double angle in angles)
                {
                    double a = (rotation + angle) * Math.PI / 180;
                    AddStrike(new PendingStrike
                    {
                        CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx,
                        Wave = w++, Level = lv, DueAt = due + wave * eff.WaveInterval,
                        Caster = caster, Skill = skill, Target = target, DirX = Math.Cos(a), DirZ = -Math.Sin(a),
                        DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
                    }, res, immediate);
                }
            }
            return;
        }
        foreach (double deg in angles)
        {
            double a = baseAngle + deg * Math.PI / 180.0, dx = Math.Cos(a), dz = -Math.Sin(a);
            int count = eff.BranchWaves ? Math.Max(1, eff.Waves) : 1;
            for (int wave = 0; wave < count; wave++)
            foreach (double off in offsets)
            {
                double along = eff.BranchWaves ? eff.MissileStartOffset + (wave + 1) * eff.WaveAdvance : 0;
                double ox = ix + dx * along - dz * off, oz = iz + dz * along + dx * off;
                WanderingMissile? flight = null;
                if (eff.TurnPerStepDeg > 0)
                {
                    int seed = Rng.Next();
                    ((res.Geometry ??= new()).MissileSeeds ??= new()).Add(seed);
                    flight = new(eff, seed, ox, oz, a);
                }
                AddStrike(new PendingStrike
                {
                    CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Wave = eff.BranchWaves ? wave : w++, Level = lv,
                    Flight = flight, DueAt = due + (eff.BranchWaves ? wave * eff.WaveInterval : 0), Caster = caster, Skill = skill, OriginX = ox, OriginZ = oz,
                    DirX = dx, DirZ = dz, CenterX = ox, CenterZ = oz, DashStartX = ox, DashStartZ = oz, Target = target,
                    DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
                }, res, immediate);
            }
        }
    }

    /// <summary>Đạn chia đều 360° từ điểm đích: đạn thứ k (1..n) bay theo góc WC3 k×360/n + SpreadOffsetDeg.</summary>
    private void ScheduleSpread(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv,
        CombatEntity? target, SkillCastResult res, List<PendingStrike> immediate, int n,
        double dmgMult, double extraStun, BuffDefinition? extraBuff)
    {
        for (int k = 1; k <= n; k++)
        {
            double deg = k * 360.0 / n + eff.SpreadOffsetDeg;
            ((res.Geometry ??= new()).Angles ??= new(n)).Add(deg);
            double a = deg * Math.PI / 180.0, dx = Math.Cos(a), dz = -Math.Sin(a);
            AddStrike(new PendingStrike
            {
                CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Wave = k - 1, Level = lv,
                DueAt = Time + eff.Delay, Caster = caster, Skill = skill, OriginX = res.TargetX, OriginZ = res.TargetZ,
                DirX = dx, DirZ = dz, CenterX = res.TargetX, CenterZ = res.TargetZ,
                DashStartX = res.TargetX, DashStartZ = res.TargetZ, Target = target,
                DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
            }, res, immediate);
        }
    }

    /// <summary>Đạo hội tụ: từng đợt xuất phát trên vòng tròn quanh điểm đích, bay thẳng về tâm.</summary>
    private void ScheduleRing(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv,
        CombatEntity? target, SkillCastResult res, List<PendingStrike> immediate,
        double dmgMult, double extraStun, BuffDefinition? extraBuff)
    {
        int waves = Math.Max(1, eff.Waves);
        for (int w = 0; w < waves; w++)
        {
            double a = (eff.RingRandomAngle ? Rng.NextDouble() * 360 : eff.RingStartDeg + eff.RingStepDeg * w) * Math.PI / 180.0;
            double ox = res.TargetX + Math.Cos(a) * eff.RingRadius, oz = res.TargetZ - Math.Sin(a) * eff.RingRadius;
            double dx = res.TargetX - ox, dz = res.TargetZ - oz, d = Math.Max(1e-6, double.Hypot(dx, dz));
            if (eff.RingRandomAngle) ((res.Geometry ??= new()).MissileOrigins ??= new(waves)).Add(new(ox, oz));
            AddStrike(new PendingStrike
            {
                CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Wave = w, Level = lv,
                DueAt = Time + eff.Delay + w * eff.WaveInterval, Caster = caster, Skill = skill,
                OriginX = ox, OriginZ = oz, DirX = dx / d, DirZ = dz / d, CenterX = ox, CenterZ = oz,
                DashStartX = ox, DashStartZ = oz, Target = target,
                DamageMult = dmgMult, ExtraStun = extraStun, ExtraBuff = extraBuff
            }, res, immediate);
        }
    }

    /// <summary>Nhịp quét đạn bay dần (map gốc: vòng hẹn giờ 0.03125s).</summary>
    public const double MissileStep = 0.03125;

    /// <summary>
    /// Đạn bay dần: mỗi nhịp chỉ nhận nạn nhân nằm trong đoạn vừa quét [from, to) dọc đường bay và chưa bị đạn này trúng;
    /// còn quãng đường thì hẹn nhịp kế.
    /// </summary>
    private List<CombatEntity> AdvanceMissile(PendingStrike p, SkillEffectDef eff, List<CombatEntity> lineVictims)
    {
        bool first = p.TravelHits == null;
        p.TravelHits ??= new HashSet<string>();
        double from = first ? double.NegativeInfinity : p.TravelFrom;
        double reach = Math.Max(p.TravelFrom, 0) + eff.TravelSpeed * eff.MissileInterval;
        double to = reach >= eff.Length - eff.MissileStartOffset || p.TravelBlocked ? double.PositiveInfinity : reach;
        var hits = new List<CombatEntity>();
        if (eff.SampleMissileDisc)
        {
            double x = p.CenterX, z = p.CenterZ;
            foreach (var v in AllEntities())
            {
                if (!v.IsAlive || !SkillHitShapeResolver.TeamMatches(p.Caster, v, eff.TargetTeam)) continue;
                if (double.Hypot(v.X - x, v.Z - z) > eff.LineWidth / 2 || !p.TravelHits.Add(v.Id)) continue;
                hits.Add(v);
                if (eff.MissileScanLimit > 0 && eff.MaxTargets > 0 && p.TravelHits.Count >= eff.MaxTargets) break;
            }
        }
        else foreach (var v in lineVictims)
        {
            // Vùng trúng của đạn là hình tròn bán kính LineWidth/2 quanh tâm đạn: địch bị trúng khi tâm đạn còn cách nửa bề rộng.
            double along = (v.X - p.OriginX) * p.DirX + (v.Z - p.OriginZ) * p.DirZ - eff.LineWidth / 2.0 - eff.MissileStartOffset;
            if (along >= from && along < to && p.TravelHits.Add(v.Id)) hits.Add(v);
        }
        if (p.SteerTicksLeft >= 0)
        {
            if (p.SteerTicksLeft > 0) { p.DueAt += eff.MissileInterval; _pending.Add(p); }
            return hits;
        }
        // Đạn dừng ở lượt trúng đầu tiên: chỉ một nạn nhân (GroupClear), nổ OnEnd tại đầu đạn.
        bool stopped = eff.StopOnFirstHit && hits.Count > 0;
        if (stopped && hits.Count > 1) hits = hits.GetRange(0, 1);
        if (eff.MissileScanLimit > 0 && p.TravelHits.Count >= eff.MissileScanLimit) return hits;
        if (stopped || double.IsPositiveInfinity(to))
        {
            double head = (stopped ? Math.Max(reach, 0) : eff.Length - eff.MissileStartOffset) + eff.MissileStartOffset;
            if (eff.OnEnd.Count > 0) ScheduleChildren(p, eff.OnEnd, p.OriginX + p.DirX * head, p.OriginZ + p.DirZ * head, null);
        }
        else
        {
            p.TravelFrom = to;
            p.DueAt += eff.MissileInterval;
            _pending.Add(p);
        }
        return hits;
    }

    private void AddStrike(PendingStrike p, SkillCastResult res, List<PendingStrike> immediate)
    {
        if (double.IsNaN(p.ReturnX)) (p.ReturnX, p.ReturnZ) = (p.Caster.X, p.Caster.Z);
        if (p.DueAt <= Time) immediate.Add(p);
        else { _pending.Add(p); res.ScheduledStrikes++; }
    }

    /// <summary>Quãng bay của đạo phù dò đường: tới hình chiếu của kẻ địch gần nhất trên đường bay, tối đa ProbeRange.</summary>
    private double ProbeTravel(CombatEntity caster, SkillEffectDef eff, double ox, double oz, double dirX, double dirZ)
    {
        double best = eff.ProbeRange;
        foreach (var e in AllEntities())
        {
            if (!e.IsAlive || !SkillHitShapeResolver.TeamMatches(caster, e, TargetTeam.Enemy)) continue;
            double dx = e.X - ox, dz = e.Z - oz;
            double along = dx * dirX + dz * dirZ, side = Math.Abs(dx * -dirZ + dz * dirX);
            if (along < 0 || along > eff.ProbeRange || side > eff.ProbeRadius) continue;
            best = Math.Min(best, along);
        }
        return best;
    }

    /// <summary>Phụ hiệu của buff tự thân: cộng thêm OwnStatPct × chỉ số hiện có hoặc cộng thẳng FlatStatValue.</summary>
    private BuffDefinition WithBuffProcs(CombatEntity caster, SkillEffectDef eff, int lv, BuffDefinition def)
    {
        var rolled = RollProcs(caster, eff, lv);
        foreach (var p in rolled)
        {
            if (p.SelfBuff != null) GiveBuff(caster, caster, p.SelfBuff, null);
            if (p.AreaBuff != null && p.AreaBuffRadius > 0)
                foreach (var e in AllEntities().Where(e => e.IsAlive && SkillHitShapeResolver.TeamMatches(caster, e, TargetTeam.Enemy)
                             && double.Hypot(e.X - caster.X, e.Z - caster.Z) <= p.AreaBuffRadius).ToList())
                    GiveBuff(caster, e, p.AreaBuff, null);
        }
        var procs = rolled
            .Where(p => (p.OwnStat != null && p.OwnStatPct != 0) || (p.FlatStat != null && p.FlatStatValue != 0)
                || p.TargetBuff != null || p.ExtraDuration != 0 || p.TickMpPctMaxMp != 0)
            .ToList();
        if (procs.Count == 0) return def;
        var stats = caster.GetEffectiveStats();
        var copy = CloneBuff(def);
        foreach (var p in procs)
        {
            if (p.OwnStat != null && p.OwnStatPct != 0)
                copy.Modifiers.Add(new StatModifier(def.Id + ":" + p.Name, p.OwnStat.Value, p.OwnStatPct * StatValue(stats, p.OwnStat.Value)));
            if (p.FlatStat != null && p.FlatStatValue != 0)
                copy.Modifiers.Add(new StatModifier(def.Id + ":" + p.Name, p.FlatStat.Value, p.FlatStatValue));
            if (p.TargetBuff != null)
                copy.Modifiers.AddRange(p.TargetBuff.Modifiers);
            if (p.ExtraDuration != 0)
                copy.Duration += p.ExtraDuration;
            if (p.TickMpPctMaxMp != 0)
                copy.TickMpPctMaxMp += p.TickMpPctMaxMp;
        }
        return copy;
    }

    private static BuffDefinition CloneBuff(BuffDefinition b) => b.CloneDefinition();

    /// <summary>Boss vừa bật Cuồng Bạo: phát sự kiện buff để client hiện tiếng gầm (RoarCaster).</summary>
    public void NotifyBossRage(CombatEntity boss) => RaiseBuffGiven(boss, BossRageRules.Aura, null);

    /// <summary>Quái thi triển kỹ năng của bộ kỹ năng: cấp 1, không tốn nội lực; hồi chiêu do TryCast quản.</summary>
    public bool TryMobCast(CombatEntity mob, SkillDefinition skill, CombatEntity target)
    {
        if (!Catalog.ContainsKey(skill.Id)) return false;
        if (mob.IsBoss && mob.Buffs.ActiveBuffs.Any(b => b.Def.LocksBossSkills)) return false;
        mob.SkillLevels[skill.Id] = 1;
        Register(mob);
        return TryCast(mob, skill, target, target.X, target.Z, out _, out _);
    }

    /// <summary>
    /// Chiêu đòn đánh của boss (map gốc tUknf): gọi ngay khi vung đòn, không hồi chiêu, không đổi hoạt hoạ Attack,
    /// không ngắt lệnh khác. Vùng trúng lấy vị trí mục tiêu lúc vung đòn.
    /// </summary>
    public bool TryMobAttackProc(CombatEntity mob, SkillDefinition skill, CombatEntity target)
    {
        if (!mob.IsAlive || !Catalog.ContainsKey(skill.Id)) return false;
        mob.SkillLevels[skill.Id] = 1;
        FireAttackProc(mob, skill, target, 1);
        return true;
    }

    /// <summary>
    /// Anh hùng đánh thường trúng khi đang bật tự động kỹ năng chính (map gốc bIfx8 → zqB → hàm phóng, vd. zm3):
    /// chỉ phóng hiệu ứng và sát thương ở cấp đã học, không phát hoạt ảnh ra chiêu, không khoá hay ngắt gồng,
    /// không hồi chiêu. Nội lực do người gọi trừ (Cold Arrows tốn 10 mỗi phát).
    /// </summary>
    public bool TryHeroAttackProc(CombatEntity hero, SkillDefinition skill, CombatEntity target)
    {
        int lv = hero.SkillLevels.GetValueOrDefault(skill.Id, 0);
        if (!hero.IsAlive || lv <= 0 || !hero.Buffs.CanCast || !Catalog.ContainsKey(skill.Id)) return false;
        FireAttackProc(hero, skill, target, lv);
        return true;
    }

    /// <summary>Anh hùng bắt đầu vung đòn đánh thường vào target (sự kiện "bị công kích" của map gốc).</summary>
    public void OnHeroBasicAttackSwing(CombatEntity hero, CombatEntity target)
    {
        hero.Buffs.BreakStealth();
        FireBasicAttackProcs(hero, target, bp => !bp.OnHit && !bp.WhenAttacked);
    }

    /// <summary>Đòn đánh thường của anh hùng trúng target.</summary>
    public void OnHeroBasicAttackHit(CombatEntity hero, CombatEntity target) => FireBasicAttackProcs(hero, target, bp => bp.OnHit && !bp.WhenAttacked);

    private void FireBasicAttackProcs(CombatEntity hero, CombatEntity target, Func<BasicAttackProcDef, bool> match)
    {
        if (!hero.IsAlive || !target.IsAlive || hero.SkillCatalog == null || hero.Team == target.Team) return;
        foreach (var (sid, lv) in hero.SkillLevels.ToList())
        {
            if (lv <= 0 || !hero.SkillCatalog.TryGetValue(sid, out var sk) || sk.BasicAttackProc is not { } bp || !match(bp)) continue;
            if (sk.Effects.Count == 0 || !Catalog.ContainsKey(sid)) continue;
            if (bp.RequireBuffId.Length > 0 && !hero.Buffs.ActiveBuffs.Any(b => b.Def.Id == bp.RequireBuffId)) continue;
            if (bp.RequireUoSlot > 0 && !hero.MatTich.UO(bp.RequireUoSlot)) continue;
            if (Rng.NextDouble() * 100.0 > bp.Chance(lv)) continue;
            FireAttackProc(hero, MatTichSkillMods.Apply(sk, hero, () => Rng.NextDouble() * 100), target, lv, bp.EffectIndices);
        }
    }

    private void FireAttackProc(CombatEntity caster, SkillDefinition skill, CombatEntity target, int level, List<int>? effectIndices = null)
    {
        Register(caster);
        double dx = target.X - caster.X, dz = target.Z - caster.Z, d = double.Hypot(dx, dz);
        var res = new SkillCastResult
        {
            CastId = _nextCastId++, CasterId = caster.Id, SkillId = skill.Id, Level = level,
            OriginX = caster.X, OriginZ = caster.Z, DirX = d > 1e-6 ? dx / d : 1, DirZ = d > 1e-6 ? dz / d : 0,
            TargetX = target.X, TargetZ = target.Z, TargetId = target.Id
        };
        var immediate = new List<PendingStrike>();
        for (int i = 0; i < skill.Effects.Count; i++)
            if (effectIndices is { Count: > 0 } ? effectIndices.Contains(i) : !skill.IsProcOnlyEffect(i))
                BuildEffect(caster, skill, skill.Effects[i], i, level, target, res, immediate);
        OnCast?.Invoke(res);
        foreach (var p in immediate) { var rec = ExecuteStrike(p); if (rec != null) res.ImmediateStrikes.Add(rec); }
    }

    /// <summary>Thực thể vung đòn đánh thường vào victim: cộng Nộ Khí bị động (nếu có) và áp phản ứng "bị công kích".</summary>
    public void ReactToBasicAttack(CombatEntity attacker, CombatEntity victim)
    {
        if (attacker.IsAlive && attacker.SkillCatalog != null)
        {
            foreach (var (sid, lv) in attacker.SkillLevels)
                if (lv > 0 && attacker.SkillCatalog.TryGetValue(sid, out var sk) && sk.BasicAttackNoKhiGain != 0)
                    attacker.AddNoKhi(sk.BasicAttackNoKhiGain);
        }
        if (victim.IsPlayer) FireBasicAttackProcs(victim, attacker, bp => bp.WhenAttacked);
        foreach (var b in victim.Buffs.ActiveBuffs.Where(b => b.Def.AttackedReflectGanCotScale > 0 || b.Def.AttackedHealChancePct > 0).ToList())
        {
            if (!victim.IsAlive || !attacker.IsAlive || double.Hypot(attacker.X - victim.X, attacker.Z - victim.Z) > b.Def.AttackedReflectRange + 1e-9) continue;
            if (b.Def.AttackedReflectGanCotScale > 0)
            {
                Sink.Apply(victim, attacker, b.Def.AttackedReflectGanCotScale * victim.GetEffectiveStats().GanCotTotal, "reflect");
                victim.NoteBuffProc(b, BuffProcKind.Reflect, attacker.Id);
            }
            if (victim.IsAlive && b.Def.AttackedHealChancePct > 0 && Rng.NextDouble() * 100 < b.Def.AttackedHealChancePct)
            {
                double mx = victim.GetEffectiveStats().MaxHp;
                victim.CurrentHp = Math.Min(mx, victim.CurrentHp + b.Def.AttackedHealPctMaxHp * mx);
            }
        }
        var stun = AttackedReactionRules.OnAttacked(attacker, victim, Rng);
        if (stun != null) RaiseBuffGiven(attacker, stun, null);
    }

    /// <summary>Thể lực hiện tại, đã cộng các điểm hồi theo thời gian (1 điểm / 3 giây, tối đa 3).</summary>
    public int StaminaOf(CombatEntity e)
    {
        // Đồng hồ combat có thể bị đặt lại (đổi màn): không để mốc hồi nằm quá xa phía trước.
        if (e.StaminaNextAt > Time + CombatEntity.StaminaRegenSeconds) e.StaminaNextAt = Time + CombatEntity.StaminaRegenSeconds;
        while (e.Stamina < CombatEntity.StaminaMax && Time >= e.StaminaNextAt)
        {
            e.Stamina++;
            e.StaminaNextAt += CombatEntity.StaminaRegenSeconds;
        }
        return e.Stamina;
    }

    /// <summary>
    /// Thể lực dạng liên tục để vẽ thanh HUD: phần nguyên là số điểm đầy, phần lẻ là tiến độ hồi điểm kế tiếp (0..1).
    /// Ví dụ 1.5 = còn 1 điểm, điểm thứ 2 đã hồi được một nửa. Tối đa đúng <see cref="CombatEntity.StaminaMax"/>.
    /// </summary>
    public double StaminaProgressOf(CombatEntity e)
    {
        int full = StaminaOf(e);
        if (full >= CombatEntity.StaminaMax) return CombatEntity.StaminaMax;
        double frac = 1.0 - (e.StaminaNextAt - Time) / CombatEntity.StaminaRegenSeconds;
        return full + Math.Clamp(frac, 0.0, 0.999);
    }

    private void SpendStamina(CombatEntity e, int cost)
    {
        if (StaminaOf(e) >= CombatEntity.StaminaMax) e.StaminaNextAt = Time + CombatEntity.StaminaRegenSeconds;
        e.Stamina = Math.Max(0, e.Stamina - cost);
    }

    private static double StatValue(CombatStats s, StatKey key) => key switch
    {
        StatKey.NeTranh => s.NeTranh,
        StatKey.TocChay => s.TocChay,
        StatKey.NoiKich => s.NoiKich,
        StatKey.NgoaiCong => s.NgoaiCong,
        StatKey.BaoKich => s.BaoKich,
        StatKey.ChinhXac => s.ChinhXac,
        StatKey.PhongThuBaoKich => s.PhongThuBaoKich,
        StatKey.NgoaiPhong => s.NgoaiPhong,
        StatKey.NoiPhong => s.NoiPhong,
        StatKey.MaxHp => s.MaxHp,
        StatKey.MaxMp => s.MaxMp,
        _ => 0
    };
}
