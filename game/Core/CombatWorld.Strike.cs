using System;
using System.Linq;
using System.Collections.Generic;

namespace VLKT.Core;

public sealed partial class CombatWorld
{
    /// <summary>Thực thi một đòn: chọn nạn nhân theo shape, tính sát thương qua cổng duy nhất, phát sự kiện.</summary>
    private StrikeRecord? ExecuteStrike(PendingStrike p)
    {
        if (p.Skill.Cast is { PulseEffectIndex: >= 0 } song && p.EffectIndex == song.PulseEffectIndex && p.CastId != 0
            && !p.PulseCharged && !SongPulse(p, song)) return null;
        if (p.Skill.Dance is not { } dance || p.CastId == 0) return ExecuteStrikeCore(p);
        // Điệu múa đã ngưng (bị choáng, Đoạn Vân Quyết, hết nhịp): các nhịp còn lại không ra.
        if (p.Caster.DanceCastId != p.CastId) return null;
        bool pulse = p.EffectIndex == dance.PulseEffectIndex;
        if (pulse)
        {
            if (dance.ManaPerPulse > 0 && p.Caster.CurrentMp >= dance.ManaPerPulse) p.Caster.CurrentMp -= dance.ManaPerPulse;
            if (dance.PulseHealPctMaxHp > 0) HealPct(p.Caster, dance.PulseHealPctMaxHp);
        }
        var rec = ExecuteStrikeCore(p);
        if (pulse && rec != null) ApplyDanceHitHeal(p.Caster, rec.Hits.Count);
        if (pulse && p.Wave >= p.TotalWaves - 1) EndDance(p.Caster);
        return rec;
    }

    /// <summary>Nhịp cầm khúc: chỉ ra khi còn gồng đúng lần thi triển; trừ nội lực, thiếu thì ngắt khúc (lệnh "stop").</summary>
    private bool SongPulse(PendingStrike p, SkillCastSpec song)
    {
        if (ChannelOf(p.Caster) is not { } ch || ch.Result.CastId != p.CastId) return false;
        // Tick xử lý đòn đến hạn trước TickChannels.
        if (ch.MovedDuringSong || !p.Caster.IsAlive || !p.Caster.Buffs.CanCast)
        {
            InterruptChannel(p.Caster);
            return false;
        }
        if (song.PulseManaCost > 0 && !p.Caster.FreeCasting)
        {
            if (p.Caster.CurrentMp < song.PulseManaCost) { InterruptChannel(p.Caster, outOfMana: true); return false; }
            p.Caster.CurrentMp -= song.PulseManaCost;
        }
        p.PulseCharged = true;
        if (song.PulseAnim.Length > 0)
        {
            double speed = song.PulseSpeed(p.Wave + 1, p.Skill.Effects[p.EffectIndex].WaveInterval);
            if (speed > 0) PlayClip(p.Caster, song.PulseAnim, speed, ch.Hold - ch.Elapsed);
            RaiseChannel(ch, "pulse");
        }
        return true;
    }

    private List<ProcDef> ResolveWaveProcs(PendingStrike p, SkillEffectDef eff)
    {
        p.WaveProcResolved = true;
        var procs = RollProcs(p.Caster, eff, p.Level);
        p.WaveProcHit = procs.Count > 0;
        foreach (var proc in procs)
        {
            p.DamageMult *= proc.DamageMultFor(p.Caster);
            p.KnockbackGuaranteed |= proc.KnockbackGuaranteed;
            p.PlayerManaLossOfMaxPct += proc.PlayerManaLossOfMaxPct;
            p.ExtraStun += proc.StunSeconds;
            if (proc.NoKhiGain != 0) p.Caster.AddNoKhi(proc.NoKhiGain);
            if (proc.SelfBuff != null) GiveBuff(p.Caster, p.Caster, proc.SelfBuff, null);
            p.ExtraBuff ??= ProcTargetBuff(p.Caster, p.Skill, proc);
        }
        return procs;
    }

    private double JitterDeg(SkillEffectDef eff)
    {
        if (eff.LaunchFacingJitterStepDeg <= 0) return (2 * Rng.NextDouble() - 1) * eff.LaunchFacingJitterDeg;
        int n = (int)Math.Round(eff.LaunchFacingJitterDeg / eff.LaunchFacingJitterStepDeg);
        return Rng.Next(-n, n + 1) * eff.LaunchFacingJitterStepDeg;
    }

    private void LaunchMissile(PendingStrike p, SkillEffectDef eff, double heading)
    {
        double rad = heading * Math.PI / 180;
        (p.DirX, p.DirZ) = (Math.Cos(rad), -Math.Sin(rad));
        var (bx, bz) = (eff.LaunchFromCastOrigin || eff.LaunchOriginLeadSeconds > 0) && !double.IsNaN(p.ReturnX) ? (p.ReturnX, p.ReturnZ) : (p.Caster.X, p.Caster.Z);
        p.OriginX = bx + p.DirX * eff.MissileStartOffset;
        p.OriginZ = bz + p.DirZ * eff.MissileStartOffset;
        if (eff.TurnPerStepDeg > 0)
            p.Flight = new WanderingMissile(eff, p.MissileSeed, p.Caster.X, p.Caster.Z, rad);
        p.ScatterLocked = true;
        OnMissileLaunch?.Invoke(new(p.CastId, p.Caster.Id, p.Skill.Id, p.EffectIndex, p.Wave,
            p.OriginX, p.OriginZ, heading));
        // Disc sampling adds the launch offset to the locked caster position itself.
        if (eff.SampleMissileDisc && eff.BurstRadius <= 0 && p.Flight == null)
            (p.OriginX, p.OriginZ) = (bx, bz);
        p.DueAt += MissileStep;
    }

    private static void HealPct(CombatEntity e, double pct)
    {
        if (!e.IsAlive) return;
        double max = e.GetEffectiveStats().MaxHp;
        e.CurrentHp = Math.Min(max, e.CurrentHp + pct * max);
    }

    /// <summary>VWA: mỗi kẻ địch trúng nhịp vũ đạo, mỗi bị động DanceHitHeal đã học lăn xác suất hồi % sinh lực.</summary>
    private void ApplyDanceHitHeal(CombatEntity caster, int hits)
    {
        if (hits <= 0 || caster.SkillCatalog == null) return;
        foreach (var (sid, lv) in caster.SkillLevels)
        {
            if (lv <= 0 || !caster.SkillCatalog.TryGetValue(sid, out var sk) || sk.DanceHitHeal is not { } dh) continue;
            for (int i = 0; i < hits; i++)
                if (Rng.NextDouble() * 100.0 <= dh.ChanceBase + dh.ChancePerLevel * lv) HealPct(caster, dh.HealPctMaxHp);
        }
    }

    /// <summary>Kết thúc điệu múa (hết nhịp hoặc bị ngắt): gỡ trạng thái múa và hồi EndHealPctMaxHp.</summary>
    private static BuffDefinition WithLevelDuration(BuffDefinition hb, int level)
    {
        var c = hb.CloneDefinition();
        c.Duration += hb.DurationPerLevel * level;
        c.ControlRatePct += hb.ControlRatePctPerLevel * level;
        if (hb.ModifierPerLevel != 0)
            c.Modifiers = c.Modifiers.Select(m => m with { Value = m.Value + Math.Sign(m.Value) * hb.ModifierPerLevel * level }).ToList();
        c.VictimStatPctMods = c.VictimStatPctMods.Select(m => new VictimStatPctDef
            { Stat = m.Stat, Pct = m.Pct + m.PctPerLevel * level, Add = m.Add }).ToList();
        return c;
    }

    /// <summary>
    /// Mỗi đợt của vùng (trận pháp MGTB eXrx4/jDcrk/qUjo/xTxfu/mOgwc): đồng minh trong Radius quanh tâm vùng nhận buff, hồi máu
    /// hoặc lăn giải trừ khống chế. EveryNthWave: chỉ đợt thứ N, 2N… (đếm từ 1).
    /// </summary>
    private void ApplyAllyPulses(PendingStrike p, SkillEffectDef eff)
    {
        foreach (var ap in eff.AllyPulses)
        {
            if (!ap.Enabled || ap.EveryNthWave > 1 && (p.Wave + 1) % ap.EveryNthWave != 0) continue;
            foreach (var a in AllEntities().Where(a => a.IsAlive && a.Team == p.Caster.Team && (!ap.HeroesOnly || a.IsPlayer)
                && double.Hypot(a.X - p.CenterX, a.Z - p.CenterZ) <= ap.Radius).ToList())
            {
                if (ap.Buff is { } b && !(ap.NoRefresh && a.Buffs.ActiveBuffs.Any(x => x.Def.Id == b.Id)))
                {
                    a.Buffs.Remove(b.Id);
                    GiveBuff(p.Caster, a, b, null);
                }
                if (ap.HealPctMaxHp > 0)
                {
                    double max = a.GetEffectiveStats().MaxHp;
                    a.CurrentHp = Math.Min(max, a.CurrentHp + ap.HealPctMaxHp * max);
                }
                if (ap.CleanseChancePct > 0 && Rng.NextDouble() * 100 <= ap.CleanseChancePct)
                    foreach (var id in a.Buffs.ActiveBuffs.Where(x => x.Def.IsDebuff && (x.Def.Control & ap.CleanseControls) != 0).Select(x => x.Def.Id).ToList())
                        a.Buffs.Remove(id);
            }
        }
    }

    public void EndDance(CombatEntity e)
    {
        if (!e.IsDancing) return;
        string sid = e.DanceSkillId;
        int danceCast = e.DanceCastId;
        e.DanceSkillId = "";
        e.DanceCastId = 0;
        OnChannel?.Invoke(new ChannelRecord(danceCast, e.Id, sid, "danceend", 0, 0));
        foreach (var id in e.Buffs.ActiveBuffs.Where(b => b.Def.EndsWithDance).Select(b => b.Def.Id).ToList()) e.Buffs.Remove(id);
        if (Catalog.TryGetValue(sid, out var sk) && sk.Dance is { EndHealPctMaxHp: > 0 } d) HealPct(e, d.EndHealPctMaxHp);
    }

    private StrikeRecord? ExecuteStrikeCore(PendingStrike p)
    {
        var eff = p.Effect ?? p.Skill.Effects[p.EffectIndex];
        if (eff.HomingSpeed > 0) { StepHoming(p, eff); return null; }
        if (!p.Caster.IsAlive && p.CastId != 0 && !p.ScatterLocked)
        {
            if (p.ZoneInstanceId > 0) EndZone(p.ZoneInstanceId);
            else if (p.Effect == null && eff.Waves > 1 && _silencedWaves.Add((p.CastId, p.EffectIndex)))
                OnZoneEnd?.Invoke(new ZoneEndDto(p.CastId, p.EffectIndex));
            return null;
        }
        if (eff.AllyPulses.Count > 0 && p.Caster.IsAlive) ApplyAllyPulses(p, eff);

        if ((eff.LaunchFacingJitterDeg > 0 || eff.LiveFacingVolley || eff.ProcPerWave && eff.Procs.Exists(pr => pr.FanAnglesDeg.Count > 0)) && !p.ScatterLocked)
        {
            List<double>? fan = null;
            if (!eff.LiveFacingVolley && eff.ProcPerWave && !p.WaveProcResolved)
                fan = ResolveWaveProcs(p, eff).Select(pr => pr.FanAnglesDeg).FirstOrDefault(f => f.Count > 0);
            double face = eff.LiveFacingAbsolute || eff.LockCastDirection ? 0 : p.Caster.FacingDeg;
            if (fan != null)
            {
                // Phụ hiệu quạt: các đạn lệch cố định thay cho một đạn lệch ngẫu nhiên.
                for (int k = 1; k < fan.Count; k++)
                {
                    var q = p.CopyStrike();
                    q.StrikeIndex = NextStrikeIndex(p.CastId);
                    LaunchMissile(q, eff, face + fan[k]);
                    _pending.Add(q);
                }
                LaunchMissile(p, eff, face + fan[0]);
            }
            else LaunchMissile(p, eff, face + (eff.LiveFacingVolley ? p.WaveAngleDeg + (eff.LaunchFacingJitterDeg > 0 ? JitterDeg(eff) : 0) : JitterDeg(eff)));
            if (p.DueAt > Time + 1e-9) { _pending.Add(p); return null; }
        }
        if (!eff.LiveFacingVolley && (eff.VolleyRotationMaxDeg > 0 || eff.VolleyRotationsDeg.Count > 0 || eff.UsePreviousFacing))
        {
            // Chốt gốc lúc phóng, lần quét đầu sau đúng một nhịp bay.
            if (!p.ScatterLocked)
            {
                (p.OriginX, p.OriginZ) = (p.Caster.X, p.Caster.Z);
                if (p.NextLaunch is { } next)
                {
                    double a = p.Caster.FacingDeg * Math.PI / 180;
                    (next.DirX, next.DirZ) = (Math.Cos(a), -Math.Sin(a));
                    p.NextLaunch = null;
                }
                p.ScatterLocked = true;
                p.DueAt += eff.MissileInterval;
                if (p.DueAt > Time + 1e-9) { _pending.Add(p); return null; }
            }
        }
        if (!CheckBoundStrike(p, eff)) return null;
        if (eff.StopWhenTargetDies)
        {
            if (p.Target is not { IsAlive: true } victim)
            {
                _pending.RemoveAll(q => q.CastId == p.CastId && q.EffectIndex == p.EffectIndex && q.Target == p.Target);
                return null;
            }
            (p.CenterX, p.CenterZ) = (victim.X, victim.Z);
        }
        if (eff.WaveAnim.Length > 0) PlayClip(p.Caster, eff.WaveAnim, eff.WaveAnimSpeed, eff.WaveInterval);
        if (eff.FollowCaster && !p.ScatterLocked)
        {
            p.OriginX = p.CenterX = p.Caster.X;
            p.OriginZ = p.CenterZ = p.Caster.Z;
            // zgK, zg5: lấy vị trí boss tại từng nhịp, rồi mới chọn điểm rơi.
            if (eff.ScatterSquareHalf > 0)
            {
                p.CenterX += (2 * Rng.NextDouble() - 1) * eff.ScatterSquareHalf;
                p.CenterZ += (2 * Rng.NextDouble() - 1) * eff.ScatterSquareHalf;
                if (eff.ScatterImpactDelay > 0)
                {
                    // rw3v creates an independent zlb timer at this fixed location.
                    p.ScatterLocked = true;
                    p.DueAt += eff.ScatterImpactDelay;
                    OnGroundWarning?.Invoke(new(p.CastId, p.StrikeIndex, p.Caster.Id, p.Skill.Id,
                        p.EffectIndex, p.Wave, p.CenterX, p.CenterZ, new(), true));
                    if (p.DueAt > Time + 1e-9)
                    {
                        _pending.Add(p);
                        return null;
                    }
                }
            }
        }
        // nc2v scans a small disc but only the final zoq burst deals damage.
        if (eff.BurstRadius > 0)
        {
            double head = Math.Min(eff.Length, p.TravelFrom + eff.TravelSpeed * MissileStep);
            p.CenterX = p.OriginX + p.DirX * head;
            p.CenterZ = p.OriginZ + p.DirZ * head;
            var contact = AllEntities().FirstOrDefault(v => v.IsAlive &&
                SkillHitShapeResolver.TeamMatches(p.Caster, v, eff.TargetTeam) &&
                double.Hypot(v.X - p.CenterX, v.Z - p.CenterZ) <= eff.LineWidth / 2);
            if (contact != null && eff.BurstOnVictimOnly)
                (p.CenterX, p.CenterZ) = (contact.X, contact.Z);
            if (contact == null && head >= eff.Length && (eff.BurstOnVictimOnly || eff.BurstOnContactOnly)) return null;
            if (contact == null && head < eff.Length)
            {
                p.TravelFrom = head;
                p.DueAt += MissileStep;
                _pending.Add(p);
                return null;
            }
        }
        if (p.Flight is { } flight)
        {
            flight.Advance();
            (p.CenterX, p.CenterZ) = (flight.X, flight.Z);
        }
        else if (eff.SteerToAimTarget && eff.SampleMissileDisc && SteerMissile(p, eff)) { }
        else if (eff.SampleMissileDisc && eff.TravelSpeed > 0 && eff.Shape == SkillShape.Line)
        {
            double head = Math.Min(eff.Length, eff.MissileStartOffset + Math.Max(0, p.TravelFrom) + eff.TravelSpeed * eff.MissileInterval);
            p.CenterX = p.OriginX + p.DirX * head;
            p.CenterZ = p.OriginZ + p.DirZ * head;
            if (eff.MissileCarriesCaster && (eff.MissileCarryMaxDistance <= 0 || head <= eff.MissileCarryMaxDistance + 1e-9))
            {
                if (Pathing == null || Pathing.IsWalkable(p.CenterX, p.CenterZ, 0))
                    (p.Caster.X, p.Caster.Z) = (p.CenterX, p.CenterZ);
                else p.TravelBlocked = true;
            }
        }
        ApplyCenterMoves(p, eff);
        var rec = new StrikeRecord
        {
            CastId = p.CastId, StrikeIndex = p.StrikeIndex, CasterId = p.Caster.Id, SkillId = p.Skill.Id,
            EffectIndex = p.EffectIndex, Wave = p.Wave, FollowUp = p.Effect != null,
            X = eff.Shape == SkillShape.SelfCircle ? p.OriginX : p.CenterX,
            Z = eff.Shape == SkillShape.SelfCircle ? p.OriginZ : p.CenterZ,
            PetId = (p.SourcePet ?? p.VisualPet)?.Id ?? "", PetUnit = (p.SourcePet ?? p.VisualPet)?.UnitTypeId ?? "",
            DirX = p.SourcePet != null ? p.DirX : 0, DirZ = p.SourcePet != null ? p.DirZ : 0, Blast = p.Blast
        };

        bool sampled = eff.SampleMissileDisc && eff.TravelSpeed > 0 && eff.Shape == SkillShape.Line;
        var victims = eff.BurstRadius > 0 ? AllEntities().Where(v => v.IsAlive &&
            SkillHitShapeResolver.TeamMatches(p.Caster, v, eff.TargetTeam) &&
            double.Hypot(v.X - p.CenterX, v.Z - p.CenterZ) <= eff.BurstRadius).ToList() : sampled ? new List<CombatEntity>() : eff.Kind == SkillEffectKind.Dash && !(eff.DashStep > 0 && eff.Shape == SkillShape.TargetCircle)
            ? AllEntities().Where(e => e.IsAlive && SkillHitShapeResolver.TeamMatches(p.Caster, e, eff.TargetTeam) &&
                SkillHitShapeResolver.DistanceToSegment(e.X, e.Z, p.DashStartX, p.DashStartZ, p.CenterX, p.CenterZ) <= eff.LineWidth / 2.0).ToList()
            : SkillHitShapeResolver.Select(eff, p.Caster, p.OriginX, p.OriginZ, p.DirX, p.DirZ,
                p.CenterX, p.CenterZ, p.Target, AllEntities());
        if (eff.BurstRadius <= 0 && eff.TravelSpeed > 0 && eff.Shape == SkillShape.Line)
        {
            bool first = p.TravelHits == null;
            victims = AdvanceMissile(p, eff, victims);
            if (!first && victims.Count == 0) return null;
        }
        // zgC clears the group as soon as the first eligible hero is found.
        if (eff.FirstPlayerOnly) victims = victims.Where(v => v.IsPlayer).Take(1).ToList();
        if (eff.MaxTargets > 0 && victims.Count > eff.MaxTargets)
            victims = victims.OrderBy(_ => Rng.Next()).Take(eff.MaxTargets).ToList();
        if (eff.OnlyVsElement is { } onlyEl) victims = victims.Where(v => v.GetEffectiveStats().Element == onlyEl).ToList();
        ApplyWaveChildren(p, eff, victims);

        double scale = eff.ScaleAt(p.Level);
        double flat = eff.FlatBase + eff.FlatPerLevel * (p.Level - 1);
        // SyU6/P2ZE/zcu: độc sát mỗi nhịp = (hệ số) × Nội công (GetHeroInt) + Độc sát; DamageCalculator cộng Độc sát.
        // VWL: Linh Điêu cộng công kích nội công (z8y) và độc sát (zcu/zO0) cho chiêu Thúy Yên Linh Nữ.
        var linhDieu = p.EffectIndex == -1 ? null : p.Caster.ActiveLinhDieu;
        double linhDieuBonus = linhDieu != null ? LinhDieuRules.Bonus(linhDieu) : 0;
        if (eff.DamageKind == DamageKind.Poison && eff.DotPotentialKind is "NoiCong" or "ThanPhap")
        {
            // z1L (CBB Xg): 99 × Thân pháp (z8o BH) + Độc sát mỗi nhịp.
            double pot = eff.DotPotentialKind == "ThanPhap" ? p.Caster.Potentials.ThanPhap : p.Caster.Potentials.NoiCong;
            flat += scale * (pot + (p.Caster.IsPlayer ? JassCombatCurves.StartingPotential : 0)) + linhDieuBonus;
            scale = 0;
        }
        else if (eff.DamageKind == DamageKind.Internal && !eff.ScaleOnBaseAttack && linhDieuBonus > 0)
            flat += scale * linhDieuBonus;
        if (eff.BonusInternalScale > 0)
            flat += scale * eff.BonusInternalScale * p.Caster.GetEffectiveStats().NoiKich;
        if (eff.ScaleOnBaseAttack)
        {
            var cs = p.Caster.GetEffectiveStats();
            double rage = eff.IgnoreRage ? 1.0 : BossRageRules.SkillDamageMult(p.Caster);
            flat += scale * (p.Caster.IsInternalAttack ? cs.NoiKich : cs.NgoaiCong) * rage;
            scale = 0;
        }
        // zFC lăn phụ hiệu một lần khi tạo sóng, không lăn lại cho mỗi nạn nhân dọc đường.
        if (eff.ProcPerWave && !p.WaveProcResolved) ResolveWaveProcs(p, eff);
        double tagMult = p.EffectIndex == -1 ? 1 : p.Caster.GetTagDamageMultiplier(p.Skill.Tags);
        double mult = tagMult * p.DamageMult * eff.PowerMult;
        if (eff.LinhDieuBonusElement is { } ldEl && linhDieu?.ElementType == ldEl) mult *= eff.LinhDieuBonusMult;
        ElementType? strikeElement = eff.ElementFromLinhDieu ? (linhDieu?.ElementType ?? ElementType.VoHe) : eff.Element;
        if (eff.RandomElements.Count > 0)
        {
            if (p.ElementPick < 0) p.ElementPick = Rng.Next(eff.RandomElements.Count);
            strikeElement = eff.RandomElements[p.ElementPick];
        }
        if (eff.AllPotentialBonusDivisor > 0)
        {
            int basePot = p.Caster.IsPlayer ? JassCombatCurves.StartingPotential : 0;
            double totalPot = p.Caster.Potentials.SucManh + p.Caster.Potentials.GanCot
                            + p.Caster.Potentials.NoiCong + p.Caster.Potentials.ThanPhap + basePot * 4;
            double bonus = (totalPot / eff.AllPotentialBonusDivisor) * 0.01;
            if (eff.AllPotentialBonusCap > 0) bonus = Math.Min(eff.AllPotentialBonusCap, bonus);
            mult *= 1.0 + bonus;
        }
        int rl = p.Caster.MatTichCaoCapLevel;
        if (p.Wave > 0 && (eff.LaterWavesMult != 1 || eff.WaveGrowthPct != 0))
            mult *= eff.LaterWavesMult * Math.Pow(1.0 + eff.WaveGrowthPct, p.Wave);
        if (p.Wave > 0 && eff.WaveLinearGrowthPct != 0) mult *= 1.0 + eff.WaveLinearGrowthPct * p.Wave;
        if (eff.CaoCap is { } ccWave && rl > 0 && ccWave.WaveEscalationPct > 0 && p.Wave > 0)
            mult *= Math.Pow(1.0 + ccWave.WaveEscalationPct, p.Wave);
        double stun = eff.StunSeconds + p.ExtraStun;

        // A travelling missile strikes once per flight step; victims hit on earlier steps
        // still count as previous targets of the same missile (vGk6 keeps one flag per missile).
        int earlierMissileVictims = p.TravelHits != null ? Math.Max(0, p.TravelHits.Count - victims.Count) : 0;
        for (int h = 0; h < Math.Max(1, eff.Hits); h++)
        {
            int previousTargets = earlierMissileVictims;
            foreach (var v in victims)
            {
                if (!v.IsAlive) { continue; }
                // Người chơi đang né (Khinh Công): đòn của quái/boss trượt hẳn, không sát thương, không dính hiệu ứng.
                if (v.IsPlayer && v.IsEvading && !p.Caster.IsPlayer)
                {
                    rec.Hits.Add(new HitEntry(v.Id, 0, false, true, false));
                    continue;
                }
                if (h == 0)
                    foreach (var debuff in eff.PreDamageDebuffs)
                        GiveBuff(p.Caster, v, debuff, null);
                double directLoss = h == 0 && eff.ApplyHpLossBeforeRoll && !v.Invulnerable
                    && eff.TargetHpLossPct is > 0 and < 1 && !(eff.TargetHpLossNonBoss && v.IsBoss)
                    && (eff.TargetHpLossChancePct >= 100 || Rng.NextDouble() * 100 < eff.TargetHpLossChancePct) ? eff.TargetHpLossPct : 0;
                if (directLoss > 0) v.CurrentHp *= 1 - directLoss;
                var atk = p.Caster.GetEffectiveStats();
                // Coating already captured Ot at application; OO and oQ remain live per tick.
                if (p.EffectIndex == -1) { atk = atk.Clone(); atk.DocSat = 0; }
                if (strikeElement is { } el && atk.Element != el) { atk = atk.Clone(); atk.Element = el; }
                var def = v.GetEffectiveStats();
                if (eff.IgnoreDefensePct > 0)
                {
                    def = def.Clone();
                    def.NgoaiPhong *= 1.0 - eff.IgnoreDefensePct;
                    def.NoiPhong *= 1.0 - eff.IgnoreDefensePct;
                }
                bool oneHit = p.Caster.OneHitKill && !v.IsPlayer && !v.IsStaticDummy;
                // VrA → zqH: bù ngoại phòng trước VrK, không xuyên vô hạn khi giáp cao.
                double compensation = eff.ArmorCompensationCap > 0
                    && (eff.ArmorCompensationChancePct <= 0 || Rng.NextDouble() * 100 <= eff.ArmorCompensationChancePct)
                    ? Math.Min(eff.ArmorCompensationCap, 1 + eff.ArmorCompensationFactor * Math.Max(0, def.NgoaiPhong) * .01) : 1;
                var dr = DamageCalculator.Calculate(atk, def, eff.DamageKind, flat * compensation, scale * compensation, v.Buffs.IsWounded,
                    (eff.IgnoreDodge || oneHit) ? 1.0 : Rng.NextDouble(), Rng.NextDouble(), eff.Quang,
                    critBonusPct: eff.ForceCrit || eff.ForceCritChancePct > 0 && Rng.NextDouble() * 100 < eff.ForceCritChancePct ? 1e6 : eff.CritChanceBonusPct,
                    ignoreDodgeRoll: def.BoQuaNeTranhPct > 0 ? Rng.NextDouble() : 1.0,
                    blockRoll: def.BlockChancePct > 0 ? Rng.NextDouble() : 1.0,
                    procDamageRoll: atk.ProcDamageBonusPct > 0 ? Rng.NextDouble() : 1.0,
                    statProcRoll: (eff.DamageKind == DamageKind.Physical ? atk.NgoaiCongProcPct : atk.NoiCongProcPct) > 0 ? Rng.NextDouble() : 1.0);
                double vMult = mult + tagMult * eff.DamagePerPreviousTarget * previousTargets;
                if (eff.FirstTargetDamageMult > 0 && previousTargets == 0) vMult *= eff.FirstTargetDamageMult;
                previousTargets++;
                if (!v.IsBoss && !v.IsPlayer) vMult *= eff.NonBossDamageMult;
                if (p.SourcePet != null) vMult *= DanHonMult(p.Caster, v);
                if (eff.BonusVsElement is { } bve && def.Element == bve) vMult *= eff.BonusVsElementMult;
                if (eff.HitMultChancePct > 0 && Rng.NextDouble() * 100 <= eff.HitMultChancePct) vMult *= eff.HitMult;
                if (eff.MissingHpBonusMult > 0) vMult *= 1.0 + eff.MissingHpBonusMult * (1.0 - Math.Clamp(v.CurrentHp / Math.Max(1.0, def.MaxHp), 0.0, 1.0));
                if (eff.BonusVsTargetBuff.Length > 0
                    && ((eff.BonusVsTargetBuffFromAnchor ? p.Target ?? v : v).Buffs.ActiveBuffs.Any(b => b.Def.Id == eff.BonusVsTargetBuff)))
                    vMult *= eff.BonusVsTargetBuffMult + eff.BonusVsTargetBuffMultPerLevel
                        * (eff.BonusVsTargetBuffLevelSkill.Length > 0 ? p.Caster.SkillLevels.GetValueOrDefault(eff.BonusVsTargetBuffLevelSkill) : 0);
                if (eff.ArmorRatioDamageStat is { } arStat)
                {
                    double os = (arStat == StatKey.NoiPhong ? def.NoiPhong : def.NgoaiPhong) * 0.5;
                    if (os > 0) vMult *= Math.Min(2.0, os * 0.01 / (os * 0.01 + 1));
                }
                if (eff.ArmorBonusDamageCap > 0 && def.NgoaiPhong > 0)
                {
                    double armorRatio = def.NgoaiPhong * 0.01 / (def.NgoaiPhong * 0.01 + 1.0);
                    vMult *= Math.Min(eff.ArmorBonusDamageCap, 1.0 + armorRatio * eff.ArmorBonusDamageRatioMult);
                }
                double dealt = dr.IsDodged ? 0 : (oneHit ? Math.Max(dr.FinalDamage * vMult, v.CurrentHp) : dr.FinalDamage * vMult);
                // Xác suất hóa giải 100% hoặc giảm 50% (S6V Linh Cổ) sát thương nhận vào.
                if (dealt > 0 && !oneHit) dealt = DamageNegateRules.Apply(v, dealt, Rng);
                if (dealt > 0 && !oneHit) dealt = Math.Max(0, ManaShieldRules.Apply(v, dealt));
                // Đòn không có hệ số (map gốc không gọi VrK, chỉ khống chế / trừ % sinh lực) thì không gây sát thương.
                bool noDamage = flat == 0 && scale == 0;
                if (noDamage) dealt = 0;
                // SetUnitState của map gốc đứng ngoài VrK: hàm boss (LossIgnoresDodge) trừ cả khi né.
                bool lossLands = !dr.IsDodged || eff.LossIgnoresDodge;
                if (h == 0 && lossLands && eff.TargetManaLossPct > 0) v.CurrentMp *= 1.0 - eff.TargetManaLossPct;
                if (h == 0 && lossLands && eff.TargetManaLossOfMaxPct > 0)
                    v.CurrentMp = Math.Max(0, v.CurrentMp - eff.TargetManaLossOfMaxPct * def.MaxMp);
                if (h == 0 && p.PlayerManaLossOfMaxPct > 0 && v.IsPlayer)
                    v.CurrentMp = Math.Max(0, v.CurrentMp - p.PlayerManaLossOfMaxPct * def.MaxMp);
                if (h == 0 && p.SourcePet is { IsAlive: true } sp && (eff.SourcePetHealPctMaxHp > 0 || eff.SourcePetHealPctOfFlat > 0))
                {
                    double spMax = sp.GetEffectiveStats().MaxHp;
                    sp.CurrentHp = Math.Min(spMax, sp.CurrentHp + eff.SourcePetHealPctMaxHp * spMax + eff.SourcePetHealPctOfFlat * flat);
                }
                if (h == 0 && lossLands && !eff.ApplyHpLossBeforeRoll && eff.TargetHpLossPct > 0 && !v.Invulnerable) v.CurrentHp *= 1.0 - eff.TargetHpLossPct;
                bool killed = !dr.IsDodged && !noDamage && dealt > 0 && Sink.Apply(p.Caster, v, dealt, p.Skill.Id);
                if (h == 0 && lossLands && !killed && !v.Invulnerable && eff.PostDamageHpLossPct > 0)
                    v.CurrentHp *= 1.0 - eff.PostDamageHpLossPct;
                // Phản đòn sát thương kỹ năng (DtJ = 93: La Hán Trận, Càn Khôn Đại Na Di).
                if (dealt > 0 && def.ReflectDamagePct > 0 && p.Caster.IsAlive && !ReferenceEquals(p.Caster, v))
                    Sink.Apply(v, p.Caster, dealt * def.ReflectDamagePct, "reflect");
                rec.Hits.Add(new HitEntry(v.Id, dealt, dr.IsCrit, dr.IsDodged, killed) { DirectHpLoss = directLoss });
                if (eff.LifeStealPct > 0 && dealt > 0 && !dr.IsDodged && !noDamage && p.Caster.IsAlive)
                    p.Caster.CurrentHp = Math.Min(p.Caster.GetEffectiveStats().MaxHp, p.Caster.CurrentHp + dealt * eff.LifeStealPct);
                if (!v.IsAlive) continue;
                // Né: không sát thương, không mất sinh lực / nội lực, buff có lợi không áp; debuff (khống chế) vẫn dính
                // vì trong JASS các zz? gọi độc lập với VrK.
                bool dodged = dr.IsDodged;
                void Give(BuffDefinition b) { if (!dodged || b.IsDebuff) GiveBuff(p.Caster, v, b, null); }
                if (eff.Buff != null)
                {
                    var lb = LeveledBuff(p.Caster, eff, p.Level);
                    if (p.ExtraBuffDuration > 0) { lb = CloneBuff(lb); lb.Duration += p.ExtraBuffDuration; }
                    Give(lb);
                }
                if (p.ExtraBuff != null && h == 0 && (!eff.PreventProcRefresh ||
                    !v.Buffs.ActiveBuffs.Any(b => b.Def.Id == p.ExtraBuff.Id)) && TryClaimProcBuff(p.ExtraBuff)) Give(p.ExtraBuff);
                if (h == 0 && eff.CaoCap is { } ccHit && rl > 0)
                {
                    if (!dodged && (ccHit.HitHealPctMaxHpBase > 0 || ccHit.HitHealPctMaxHpPerRl > 0) && p.Caster.IsAlive)
                    {
                        double cMax = p.Caster.GetEffectiveStats().MaxHp;
                        p.Caster.CurrentHp = Math.Min(cMax, p.Caster.CurrentHp + (ccHit.HitHealPctMaxHpBase + ccHit.HitHealPctMaxHpPerRl * rl) * cMax);
                    }
                    if (ccHit.TargetDebuffMods.Count > 0 && eff.Buff == null)
                    {
                        var rdb = new BuffDefinition
                        {
                            Id = $"debuff_cc_{p.Skill.Id}", Name = $"{p.Skill.Name} (Cao Cấp)", IsDebuff = true,
                            Duration = ccHit.TargetDebuffDuration > 0 ? ccHit.TargetDebuffDuration : 5.0,
                            Modifiers = ccHit.TargetDebuffMods.Select(m => new StatModifier($"cc_{p.Skill.Id}", m.Stat, m.At(rl))).ToList()
                        };
                        Give(rdb);
                    }
                }
                if (h == 0 && !dodged && eff.StealItemChancePct > 0) TrySteal(p.Caster, v, eff.StealItemChancePct);
                double hpLoss = eff.NonBossTargetHpLossPct + eff.NonBossTargetHpLossPerLevel * p.Level;
                if (h == 0 && !dodged && hpLoss > 0 && !v.IsBoss && !v.Invulnerable
                    && v.CurrentHp / Math.Max(1.0, def.MaxHp) > hpLoss)
                    v.CurrentHp *= 1.0 - hpLoss;
                if (h == 0 && eff.CasterHealPerHitChancePct > 0 && Rng.NextDouble() * 100 < eff.CasterHealPerHitChancePct)
                    HealPct(p.Caster, eff.CasterHealPerHitPctMaxHp);
                if (h == 0 && eff.CasterBuffPerHit is { } cbh && eff.CasterBuffPerHitChancePct > 0
                    && !p.Caster.Buffs.ActiveBuffs.Any(b => b.Def.Id == cbh.Id) && Rng.NextDouble() * 100 < eff.CasterBuffPerHitChancePct)
                    GiveBuff(p.Caster, p.Caster, cbh, null);
                if (h == 0)
                {
                    foreach (var hb in eff.HitBuffs)
                        if (!(eff.ProcReplacesStun && p.ExtraStun > 0 && hb.Control == ControlStatus.Stun))
                        {
                            var gb = WithDealtReflect(p, eff, v, !hb.ScalesWithLevel ? hb : WithLevelDuration(hb, p.Level));
                            Give(gb);
                            RegisterBoundBuff(p, v, gb);
                        }
                    if (eff.ConditionalHitBuffs.Count > 0) ApplyConditionalHitBuffs(p, eff, v);
                }
                if (stun > 0 && h == 0) Give(StunBuff(stun));
                if (h == 0)
                {
                    if (eff.CoatingChancePct > 0) TryApplyCoating(p, v, atk, eff.CoatingChancePct);
                    ApplyKnockback(p, eff, v);
                    if (rl > 0 && eff.CaoCap is { TargetKnockdownSeconds: > 0 } bonus)
                        TryAdvancedKnockdown(p, v, bonus, rl);
                    double stop = eff.StopOrderPct + eff.StopOrderPerLevel * p.Level;
                    if (stop > 0 && Rng.NextDouble() * 100 <= stop)
                    {
                        InterruptChannel(v);
                        OnStopOrder?.Invoke(v);
                    }
                }
                if (h == 0 && (!dodged || eff.OnHitOnDodge) && eff.OnHit.Count > 0
                    && OnHitChanceRoll(p, eff) && (!eff.OnHitRequiresProc || p.WaveProcHit)
                    && (!eff.OnHitOncePerTarget || MarkOnHitOnce(p.CastId, v.Id)))
                    ScheduleChildren(p, eff.OnHit, v.X, v.Z, v);
            }
        }
        AfterCenterMoves(p, eff);
        OnStrike?.Invoke(rec);
        return rec;
    }

    /// <summary>xgul: quay về mục tiêu (nếu còn sống) rồi tiến TravelSpeed×nhịp; trả false khi không có mục tiêu để bay thẳng.</summary>
    private bool SteerMissile(PendingStrike p, SkillEffectDef eff)
    {
        if (p.SteerTicksLeft == -2) return false;
        if (p.SteerTicksLeft == -1)
        {
            double ax = p.CenterX, az = p.CenterZ;
            double dx0 = ax - p.Caster.X, dz0 = az - p.Caster.Z, d0 = double.Hypot(dx0, dz0);
            if (d0 > eff.SteerPointMaxRange && d0 > 1e-9)
                (ax, az) = (p.Caster.X + dx0 / d0 * eff.SteerPointMaxRange, p.Caster.Z + dz0 / d0 * eff.SteerPointMaxRange);
            // zmP: duyệt địch trong r quanh điểm ngắm, gặp boss (TAUREN) thì chốt luôn, không thì giữ con cuối.
            CombatEntity? pick = null;
            foreach (var v in AllEntities())
            {
                if (!v.IsAlive || v.Invulnerable || !SkillHitShapeResolver.TeamMatches(p.Caster, v, TargetTeam.Enemy)) continue;
                if (double.Hypot(v.X - ax, v.Z - az) > eff.SteerPickRadius) continue;
                pick = v;
                if (v.IsBoss) break;
            }
            if (pick == null) { p.SteerTicksLeft = -2; return false; }
            p.SteerTarget = pick;
            p.SteerTicksLeft = eff.SteerMaxTicks;
            p.SteerX = p.OriginX + p.DirX * eff.MissileStartOffset;
            p.SteerZ = p.OriginZ + p.DirZ * eff.MissileStartOffset;
            OnMissileLaunch?.Invoke(new(p.CastId, p.Caster.Id, p.Skill.Id, p.EffectIndex, p.Wave, p.SteerX, p.SteerZ,
                Math.Atan2(-p.DirZ, p.DirX) * 180 / Math.PI, pick.Id, eff.TravelSpeed, eff.SteerMaxTicks * eff.MissileInterval,
                0, eff.SteerArrivalRadius, eff.SteerTailTicks * eff.MissileInterval));
        }
        if (p.SteerTarget is { IsAlive: true } t)
        {
            double dx = t.X - p.SteerX, dz = t.Z - p.SteerZ, d = double.Hypot(dx, dz);
            if (d > 1e-9) (p.DirX, p.DirZ) = (dx / d, dz / d);
            if (d < eff.SteerArrivalRadius && !p.SteerArrived) { p.SteerArrived = true; p.SteerTicksLeft = eff.SteerTailTicks; }
        }
        else if (!p.SteerArrived) { p.SteerArrived = true; p.SteerTicksLeft = eff.SteerTailTicks; }
        double step = eff.TravelSpeed * eff.MissileInterval;
        p.SteerX += p.DirX * step;
        p.SteerZ += p.DirZ * step;
        (p.CenterX, p.CenterZ) = (p.SteerX, p.SteerZ);
        p.SteerTicksLeft--;
        return true;
    }

    private readonly Dictionary<(int CastId, int Effect), bool> _onHitCastRolls = new();
    private bool OnHitChanceRoll(PendingStrike p, SkillEffectDef eff)
    {
        if (eff.OnHitChancePct >= 100) return true;
        if (!eff.OnHitChanceOncePerCast) return Rng.NextDouble() * 100 < eff.OnHitChancePct;
        if (_onHitCastRolls.Count > 5000) _onHitCastRolls.Clear();
        var key = (p.CastId, p.EffectIndex);
        if (!_onHitCastRolls.TryGetValue(key, out bool ok)) _onHitCastRolls[key] = ok = Rng.NextDouble() * 100 <= eff.OnHitChancePct;
        return ok;
    }

    // znl / IsUnitInGroup(VHe): mỗi lần thi triển chỉ gắn hiệu ứng con một lần cho mỗi nạn nhân.
    private readonly HashSet<(int CastId, string VictimId)> _onHitOnce = new();
    private bool MarkOnHitOnce(int castId, string victimId)
    {
        if (_onHitOnce.Count > 20000) _onHitOnce.Clear();
        return _onHitOnce.Add((castId, victimId));
    }

    // zoA and zom start independent timers, even if another poison is already active.
    private void TryApplyCoating(PendingStrike parent, CombatEntity victim, CombatStats stats, double chance)
    {
        var caster = parent.Caster;
        int level = caster.SkillLevels.GetValueOrDefault("duong_mon_06");
        if (level <= 0 || Rng.NextDouble() * 100 > chance) return;
        double damage = (9 + level) * stats.EffectiveNoiCong + stats.DocSat;
        if (caster.Buffs.ActiveBuffs.Any(b => b.Def.Id == "buff_cc_self_duong_mon_14"))
            damage *= 1 + caster.MatTichCaoCapLevel * 0.06;
        var poison = new SkillEffectDef
        {
            Kind = SkillEffectKind.Damage, Shape = SkillShape.Single, DamageKind = DamageKind.Poison,
            FlatBase = damage, StatScale = 0, IgnoreDodge = true
        };
        for (int tick = 1; tick <= 3; tick++)
            _pending.Add(new PendingStrike
            {
                CastId = parent.CastId, StrikeIndex = NextStrikeIndex(parent.CastId), EffectIndex = -1,
                Skill = parent.Skill, Effect = poison, Caster = caster, Target = victim, Level = level,
                DueAt = Time + tick, Wave = tick - 1, TotalWaves = 3, CenterX = victim.X, CenterZ = victim.Z
            });
    }

    private static BuffDefinition StunBuff(double seconds) => new()
    {
        Id = "stun_skill", Name = "Choáng", IsDebuff = true, Duration = seconds, Control = ControlStatus.Stun
    };
}
