using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public sealed partial class CombatWorld
{
    /// <summary>Cast một kỹ năng; đòn có delay/đợt được xếp lịch và chạy trong Tick.</summary>
    public bool TryCast(CombatEntity caster, SkillDefinition skill, CombatEntity? target,
        double tx, double tz, out SkillCastResult? result, out string error,
        IReadOnlyDictionary<string, ISkillHook>? hooks = null)
    {
        result = null;
        if (!caster.IsAlive) { error = "Nhân vật đã tử vong."; return false; }
        if (!caster.Buffs.CanCast) { error = "Đang bị khống chế, không thể xuất chiêu."; return false; }
        if (ChannelOf(caster) is { } playing && playing.Skill.Id == skill.Id && playing.Skill.Cast!.BlocksRecast)
        { error = "Đang diễn tấu cầm khúc!"; return false; }
        if (FormBlocksCast(caster, out error)) return false;
        if (skill.IsPassive) { error = "Kỹ năng bị động, không thể thi triển."; return false; }
        if (caster.IsDancing && (skill.CastBlockedWhileDancing || skill.Dance != null)) { error = "Đang thi triển kỹ năng!"; return false; }
        if (skill.RequiresComboFrom.Count > 0 && !skill.RequiresComboFrom.Any(id =>
                caster.ComboWindows.TryGetValue(id, out var w) && Time >= w.From - 1e-9 && Time <= w.Until + 1e-9))
        {
            error = skill.RequiresComboMessage.Length > 0 ? skill.RequiresComboMessage : "Cần thi triển chiêu dẫn trước đó!";
            return false;
        }
        int lv = caster.SkillLevels.GetValueOrDefault(skill.Id, 0);
        if (lv <= 0) { error = "Chưa học kỹ năng này."; return false; }
        skill = MatTichSkillMods.Apply(skill, caster, () => Rng.NextDouble() * 100);
        if (skill.Dance != null) skill = MatTichSkillMods.WithDanceTime(skill, caster.GetEffectiveStats().DanceTimeReducePct);
        if (skill.Cast?.RequiresMount == true && !caster.GetEffectiveStats().IsMounted)
        { error = "Kỹ năng chỉ có thể thi triển khi cưỡi ngựa!"; return false; }
        if (skill.Cast is { BlockedByCasterBuffs.Count: > 0 } bspec && caster.Buffs.ActiveBuffs.Any(b => bspec.BlockedByCasterBuffs.Contains(b.Def.Id)))
        { error = "Kỹ năng chỉ có thể thi triển khi cưỡi ngựa!"; return false; }
        if (!caster.FreeCasting)
        {
            if (caster.SkillCooldowns.GetValueOrDefault(skill.Id, 0) > 0) { error = "Kỹ năng đang hồi."; return false; }
            if (caster.CurrentMp < skill.ManaAtLevel(lv)) { error = "Không đủ nội lực."; return false; }
            if (skill.StaminaCost > 0 && StaminaOf(caster) < skill.StaminaCost) { error = "Không đủ thể lực."; return false; }
            if (skill.NoKhiCost > 0 && caster.NoKhi < skill.NoKhiCost) { error = $"Cần {skill.NoKhiCost} ô Nộ Khí để thi triển kỹ năng."; return false; }
            if (skill.ItemCost is { } ic && caster.Inventory != null && caster.Inventory.CountOf(ic.ItemId) < ic.CountFor(target))
            { error = ic.Message.Length > 0 ? ic.Message : "Không đủ vật phẩm để thi triển kỹ năng."; return false; }
            if (skill.CoCost is { } cc && caster.CoMau != null && caster.CoMau.Count(cc.Kind) < cc.CountAt(lv))
            { error = CoMauRules.NotEnoughMessage(cc.Kind); return false; }
        }
        if (skill.Effects.FirstOrDefault(e => e.Kind == SkillEffectKind.Trap && e.Trap is { MaxActive: > 0 }) is { } trapEff
            && Traps.Count(t => t.Owner == caster && t.Skill.Id == skill.Id) >= trapEff.Trap!.MaxActive)
        { error = $"Chỉ được đặt tối đa {trapEff.Trap.MaxActive} Cạm Bẫy!"; return false; }
        Register(caster);
        var spec = skill.Cast;
        if (spec?.Targeting == SkillTargeting.Unit && target == null) { error = "Cần chọn mục tiêu."; return false; }
        if (spec?.Targeting == SkillTargeting.Ally)
        {
            target ??= caster;
            if (!target.IsAlive || !target.IsPlayer || target.Team != caster.Team) { error = "Mục tiêu không hợp lệ."; return false; }
        }
        if (target != null && skill.TargetRequirements.FirstOrDefault(r => !r.IsMet(target, caster)) is { } failed)
        { error = failed.Message.Length > 0 ? failed.Message : "Mục tiêu không hợp lệ."; return false; }
        // vTmo/vpsa8/jhhh8: không trỏ vào Cương Thi của mình thì lệnh bị dừng (không tốn gì).
        if (skill.RequiresPet.Length > 0 && PetOf(caster, skill.RequiresPet) == null) { error = "Mục tiêu không hợp lệ."; return false; }
        // Lệnh mới thay lệnh cũ: đang gồng chiêu khác thì huỷ chiêu đó (như WC3 đổi order).
        InterruptChannel(caster);
        if (spec?.Targeting == SkillTargeting.Self) { target = null; tx = caster.X; tz = caster.Z; }
        if (target != null) { tx = target.X; tz = target.Z; }
        double ox = caster.X, oz = caster.Z, dx = tx - ox, dz = tz - oz, d = double.Hypot(dx, dz);
        double dirX, dirZ;
        if (d > 1e-6) { dirX = dx / d; dirZ = dz / d; }
        else { double r = caster.FacingDeg * Math.PI / 180.0; dirX = Math.Cos(r); dirZ = -Math.Sin(r); d = 0; }
        // Giới hạn điểm đích trong tầm thi triển (kỹ năng chọn điểm); dash tự giới hạn theo DashDistance
        bool hasDash = skill.Effects.Any(e => e.Kind == SkillEffectKind.Dash);
        double clamp = spec != null ? (spec.Targeting == SkillTargeting.Point ? spec.PointRange : 0)
            : (skill.Effects.Any(e => e.Shape == SkillShape.TargetCircle) ? skill.Range : 0);
        if (!hasDash && clamp > 0 && d > clamp) { tx = ox + dirX * clamp; tz = oz + dirZ * clamp; }

        if (!caster.FreeCasting)
        {
            caster.CurrentMp -= skill.ManaAtLevel(lv);
            double cd = skill.CooldownFor(caster);
            if (cd > 0) caster.SkillCooldowns[skill.Id] = cd;
            if (skill.StaminaCost > 0) SpendStamina(caster, skill.StaminaCost);
            if (skill.NoKhiCost > 0 && !(skill.NoKhiFreeChancePct > 0 && Rng.NextDouble() * 100 < skill.NoKhiFreeChancePct)) caster.AddNoKhi(-skill.NoKhiCost);
            if (skill.ItemCost is { } ic2 && caster.Inventory != null && !(ic2.ConsumeOnRelease && spec?.Gated == true))
                caster.Inventory.TryConsume(ic2.ItemId, ic2.CountFor(target));
            if (skill.CoCost is { } cc2 && caster.CoMau != null) caster.CoMau.Add(cc2.Kind, -cc2.CountAt(lv));
        }
        if (skill.NoKhiGain != 0) caster.AddNoKhi(skill.NoKhiGain);
        lv += skill.EffectLevelBonus;
        if (skill.EndsDance) EndDance(caster);
        if (skill.ComboOpenSeconds > 0)
            caster.ComboWindows[skill.Id] = (Time + skill.ComboOpenDelay, Time + skill.ComboOpenDelay + skill.ComboOpenSeconds);
        ReactiveBuffRules.OnCast(caster, skill.Id);
        if (spec?.Targeting != SkillTargeting.Self || d > 1e-6) caster.FaceTowards(tx, tz);
        if (spec != null && spec.Anim != "")
        {
            var st = caster.GetEffectiveStats();
            double animHaste = st.TocDoXuatChieuPct + (spec.AnimHasteTrapSpeed ? st.TrapSpeedPct : 0);
            PlayClip(caster, spec.Anim, spec.AnimSpeedFor(animHaste), Math.Max(0.58, spec.HoldSeconds));
        }
        else caster.TriggerAction("Spell", 0.58);

        var res = new SkillCastResult
        {
            CastId = _nextCastId++, CasterId = caster.Id, SkillId = skill.Id, Level = lv,
            OriginX = ox, OriginZ = oz, DirX = dirX, DirZ = dirZ, TargetX = tx, TargetZ = tz,
            TargetId = target?.Id ?? ""
        };
        caster.Buffs.BreakStealth();
        double castLoss = caster.Buffs.ActiveBuffs.Select(b => b.Def.CastHpLoss).DefaultIfEmpty(0).Max();
        if (castLoss > 0 && !caster.Invulnerable) caster.CurrentHp -= Math.Min(castLoss, Math.Max(0, caster.CurrentHp - 1));
        if (skill.ToggleBuff && skill.Effects.FirstOrDefault(e => e.Kind == SkillEffectKind.ApplyBuff)?.Buff is { } toggled
            && caster.Buffs.Remove(toggled.Id))
        {
            // fUvv: đang bật thì lần thi triển này chỉ gỡ buff.
            OnCast?.Invoke(res);
            result = res;
            error = "";
            return true;
        }
        var immediate = new List<PendingStrike>();
        bool gated = spec != null && spec.Gated;
        for (int i = 0; i < skill.Effects.Count; i++)
            if ((!gated || skill.Effects[i].FireAtCastStart) && !skill.IsProcOnlyEffect(i))
                BuildEffect(caster, skill, skill.Effects[i], i, lv, target, res, immediate);

        if (skill.Dance != null)
        {
            caster.DanceSkillId = skill.Id; caster.DanceCastId = res.CastId;
            // Thanh VaE của vũ đạo (Linh Miêu Vận 5 s, Mị Hoa 3 s...): độ dài cố định, tắt khi vũ đạo kết thúc.
            if (skill.Cast is { BarLabel.Length: > 0 } bs)
                OnChannel?.Invoke(new ChannelRecord(res.CastId, caster.Id, skill.Id, "dance", bs.BarSeconds, 0, null, bs.BarSeconds));
        }
        OnCast?.Invoke(res);
        if (spec != null && spec.HoldSeconds > 0) StartChannel(caster, skill, res, target, lv);
        if (spec != null && spec.FormSeconds > 0) StartForm(caster, skill, res.CastId);
        if (spec is { AnimSteps.Count: > 0 }) ScheduleAnimSteps(caster, spec, res.CastId);
        foreach (var p in immediate) { var rec = ExecuteStrike(p); if (rec != null) res.ImmediateStrikes.Add(rec); }
        if (skill.ControlImmuneIfCasterBuff.Length > 0 && caster.Buffs.ActiveBuffs.Any(b => b.Def.Id == skill.ControlImmuneIfCasterBuff))
            GrantCastControlImmunity(caster, skill, res, spec);
        if (skill.CastImmunity is { Enabled: true } ci) GrantCastImmunity(caster, skill, ci, res, spec);

        if (!string.IsNullOrEmpty(skill.HookName) && hooks != null && hooks.TryGetValue(skill.HookName, out var hook))
            hook.OnCast(caster, target, skill, lv, tx, tz);

        result = res;
        error = "";
        return true;
    }

    private void BuildEffect(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv,
        CombatEntity? target, SkillCastResult res, List<PendingStrike> immediate)
    {
        if (!eff.Enabled || (eff.InterruptOnly && !_firingInterrupt)) return;
        if (eff.ProcGate.Length > 0 && (RollProcs(caster, eff, lv, res).Count > 0) != (eff.ProcGate == "hit")) return;
        if (eff.ResetCooldownSkillIds.Count > 0)
            foreach (var sid in eff.ResetCooldownSkillIds) caster.SkillCooldowns.Remove(sid);
        if (eff.ZoneGroup == "tran_ky" && eff.Element is { } zEl)
            caster.LastZoneElement = zEl;
        if (eff.CaoCap is { } cc && caster.MatTichCaoCapLevel > 0)
        {
            int rl = caster.MatTichCaoCapLevel;
            if (cc.SelfControlImmuneSeconds > 0)
            {
                var imm = new BuffDefinition
                {
                    Id = $"buff_cc_imm_{skill.Id}", Name = $"{skill.Name} (Miễn khống chế)", IsDebuff = false,
                    Duration = cc.SelfControlImmuneSeconds,
                    Modifiers = new List<StatModifier> { new($"cc_imm_{skill.Id}", StatKey.ControlImmunePct, 100) }
                };
                caster.Buffs.Replace(imm, caster.Id);
                RaiseBuffGiven(caster, imm, res);
            }
            bool separateSelfBuff = eff.Kind != SkillEffectKind.ApplyBuff || (eff.Buff?.IsDebuff ?? false);
            if (separateSelfBuff && cc.SelfBuffMods.Count > 0)
            {
                double dur = cc.SelfBuffDuration > 0 ? cc.SelfBuffDuration
                    : (eff.BuffDurationBase + eff.BuffDurationPerLevel * lv > 0 ? eff.BuffDurationBase + eff.BuffDurationPerLevel * lv : 8.0);
                var sb = new BuffDefinition
                {
                    Id = $"buff_cc_self_{skill.Id}", Name = $"{skill.Name} (Cao Cấp)", IsDebuff = false, Duration = dur,
                    Modifiers = cc.SelfBuffMods.Select(m => new StatModifier($"cc_self_{skill.Id}", m.Stat, m.At(rl))).ToList()
                };
                caster.Buffs.Replace(sb, caster.Id);
                RaiseBuffGiven(caster, sb, res);
            }
        }
        switch (eff.Kind)
        {
            case SkillEffectKind.Heal: ApplyHeal(caster, eff, lv, res); break;
            case SkillEffectKind.ApplyBuff: ApplyBuffEffect(caster, eff, res, target); break;
            case SkillEffectKind.Summon: SpawnSummons(caster, skill, eff, res); break;
            case SkillEffectKind.RaiseCorpse: RaiseCorpseAt(caster, eff, lv, res); break;
            case SkillEffectKind.SummonPet: SummonPetAt(caster, eff, lv, res); break;
            case SkillEffectKind.SealCorpse: SealCorpseAt(caster, eff, res); break;
            case SkillEffectKind.Trap: PlaceTrap(caster, skill, eff, idx, lv, res); break;
            case SkillEffectKind.ClearTraps: ClearTraps(caster, eff, res); break;
            case SkillEffectKind.Dash: DashAndStrike(caster, skill, eff, idx, lv, target, res, immediate); break;
            default: ScheduleDamage(caster, skill, eff, idx, lv, target, res, immediate); break;
        }
        if (eff.RingWall is { } ring) CreateRingWall(caster, ring, lv, res.TargetX, res.TargetZ);
        if (eff.ReviveAlly is { } revive) TryOfferRevive(caster, revive, lv, res.TargetX, res.TargetZ);
    }

    private void ScheduleDamage(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv,
        CombatEntity? target, SkillCastResult res, List<PendingStrike> immediate)
    {
        double dmgMult = 1.0, stun = eff.StunSeconds, extraBuffDur = 0;
        ScheduleOriginCapture(caster, eff, res.CastId, idx);
        if (eff.PetDetonate is { } pd) dmgMult *= TryDetonatePet(caster, skill, pd, lv, target, res, immediate);
        int extraWaves = 0;
        bool kbGuaranteed = false;
        BuffDefinition? extraBuff = null;
        if (eff.SnapshotEnemyRadius > 0)
        {
            int wave = 0;
            foreach (var enemy in AllEntities().Where(e => e.IsAlive &&
                SkillHitShapeResolver.TeamMatches(caster, e, eff.TargetTeam) &&
                double.Hypot(e.X - res.OriginX, e.Z - res.OriginZ) <= eff.SnapshotEnemyRadius).ToArray())
            {
                // znp: mỗi mục tiêu tạo một zBh riêng, không gộp các vùng chồng nhau.
                var strike = new PendingStrike
                {
                    CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx,
                    Wave = wave++, Level = lv, Caster = caster, Skill = skill, DueAt = Time + eff.Delay,
                    OriginX = res.OriginX, OriginZ = res.OriginZ, CenterX = enemy.X, CenterZ = enemy.Z,
                    WaveProcResolved = true, ScatterLocked = true
                };
                foreach (var proc in RollProcs(caster, eff, lv, res))
                    strike.DamageMult *= proc.DamageMultFor(caster);
                AddStrike(strike, res, immediate);
                if (eff.SnapshotDebuff != null) GiveBuff(caster, enemy, eff.SnapshotDebuff, res);
            }
            return;
        }
        if (eff.CaoCap is { } ccDmg && caster.MatTichCaoCapLevel > 0 && ccDmg.DamageMultBase > 0)
            dmgMult *= ccDmg.DamageMultBase + ccDmg.DamageMultPerRl * caster.MatTichCaoCapLevel;
        double procMult = 1.0;
        if (!eff.ProcPerWave)
        {
            foreach (var proc in RollProcs(caster, eff, lv, res))
            {
                dmgMult *= proc.DamageMultFor(caster);
                procMult *= proc.DamageMultFor(caster);
                stun += proc.StunSeconds;
                extraWaves += proc.ExtraWaves;
                extraBuffDur += proc.ExtraDuration;
                if (proc.NoKhiGain != 0) caster.AddNoKhi(proc.NoKhiGain);
                if (proc.KnockbackGuaranteed) kbGuaranteed = true;
                if (proc.SelfBuff != null) GiveBuff(caster, caster, proc.SelfBuff, res);
                extraBuff ??= ProcTargetBuff(caster, skill, proc);
            }
        }
        int zoneId = 0;
        if (!string.IsNullOrEmpty(eff.ZoneGroup) && eff.ZoneMaxActive > 0)
        {
            int cap = eff.ZoneMaxActive + caster.Buffs.ActiveBuffs.Sum(b => b.Def.ExtraZoneCap);
            var activeIds = _pending
                .Where(x => x.Caster.Id == caster.Id && x.ZoneGroup == eff.ZoneGroup && x.ZoneInstanceId > 0)
                .Select(x => x.ZoneInstanceId).Distinct().OrderBy(id => id).ToList();
            while (activeIds.Count >= cap)
            {
                int oldest = activeIds[0];
                EndZone(oldest);
                activeIds.RemoveAt(0);
            }
            zoneId = _nextZoneId++;
        }
        if (eff.SpreadEven)
        {
            ScheduleSpread(caster, skill, eff, idx, lv, target, res, immediate, Math.Max(1, (eff.DurationWavesSeconds > 0 ? eff.BaseWavesFor(caster, lv) : eff.Waves) + extraWaves),
                dmgMult, stun - eff.StunSeconds, extraBuff);
            return;
        }
        if (eff.RingRadius > 0)
        {
            ScheduleRing(caster, skill, eff, idx, lv, target, res, immediate, dmgMult, stun - eff.StunSeconds, extraBuff);
            return;
        }
        if (eff.BranchAnglesDeg.Count > 0 || eff.LateralOffsets.Count > 0 ||
            eff.RandomBranchAngleRangesDeg.Count >= 4 && eff.BranchOriginDistance > 0)
        {
            ScheduleBranches(caster, skill, eff, idx, lv, target, res, immediate, dmgMult, stun - eff.StunSeconds, extraBuff);
            return;
        }
        int waves = Math.Max(1, eff.BaseWavesFor(caster, lv) + extraWaves);
        if (eff.RepeatWaveChancePct > 0)
        {
            // zF6/hR1f5 (Nx30): hết đợt thì lăn GetRandomReal(0,100) < Qy để thêm 1 đợt, Qy −= 10, tối đa 6 lần.
            double c = eff.RepeatWaveChancePct;
            for (int k = 0; k < eff.RepeatWaveMax && Rng.NextDouble() * 100 < c; k++, c -= eff.RepeatWaveChanceDecay) waves++;
        }
        if (eff.SecondStrikeBuff.Length > 0 && caster.Buffs.ActiveBuffs.FirstOrDefault(b => b.Def.Id == eff.SecondStrikeBuff) is { } second)
        {
            waves = 2;
            caster.NoteBuffProc(second, BuffProcKind.ExtraHit);
        }
        if (skill.Vfx.Steps.Any(step => step.RepeatFromCast && step.EffectIndex == idx))
            (res.Geometry ??= new()).ProjectileWaves = waves;
        double secondScale = eff.SecondStrikeScale;
        if (eff.SecondStrikeSkill.Length > 0)
            secondScale += eff.SecondStrikePerLevel * caster.SkillLevels.GetValueOrDefault(eff.SecondStrikeSkill);
        double delay = eff.Delay, interval = eff.WaveInterval;
        if (skill.Cast is { PulseTimerStep: > 0 } pulse && pulse.PulseEffectIndex == idx)
            delay = interval = pulse.PulsePeriod(interval);
        PendingStrike? previousLaunch = null;
        for (int w = 0; w < waves; w++)
        {
            double ox = res.OriginX, oz = res.OriginZ;
            if (eff.RepeatOriginRadius > 0)
            {
                if (w > 0)
                {
                    double angle = Rng.Next(-6, 7) * Math.PI / 12;
                    ox += eff.RepeatOriginRadius * (res.DirX * Math.Cos(angle) + res.DirZ * Math.Sin(angle));
                    oz += eff.RepeatOriginRadius * (res.DirZ * Math.Cos(angle) - res.DirX * Math.Sin(angle));
                }
                ((res.Geometry ??= new()).MissileOrigins ??= new(waves)).Add(new(ox, oz));
            }
            double cx = res.TargetX, cz = res.TargetZ;
            if (eff.CenterForward > 0)
            {
                cx = res.OriginX + res.DirX * eff.CenterForward;
                cz = res.OriginZ + res.DirZ * eff.CenterForward;
            }
            if (eff.RandomOriginFromCaster)
            {
                cx = caster.X;
                cz = caster.Z;
            }
            if (eff.AfterDash && res.Dashed)
            {
                cx = res.DashEndX + res.DirX * eff.DashForwardOffset;
                cz = res.DashEndZ + res.DirZ * eff.DashForwardOffset;
            }
            if (eff.WaveAdvance > 0)
                (cx, cz) = SkillHitShapeResolver.WaveCenter(eff, w, res.OriginX, res.OriginZ, res.DirX, res.DirZ);
            if (eff.WaveLateralStep != 0)
            {
                // Sweep perpendicular to the locked aim, centered on the selected point.
                double lateral = (w - (waves - 1) * 0.5) * eff.WaveLateralStep;
                cx -= res.DirZ * lateral;
                cz += res.DirX * lateral;
            }
            if (eff.ScatterRect.Count == 4)
            {
                cx = eff.ScatterRect[0] + Rng.NextDouble() * (eff.ScatterRect[2] - eff.ScatterRect[0]);
                cz = eff.ScatterRect[1] + Rng.NextDouble() * (eff.ScatterRect[3] - eff.ScatterRect[1]);
            }
            if (!eff.FollowCaster && eff.ScatterRadius > 0)
            {
                double a = Rng.NextDouble() * Math.PI * 2, r = Math.Sqrt(Rng.NextDouble()) * eff.ScatterRadius;
                cx += Math.Cos(a) * r; cz += Math.Sin(a) * r;
            }
            if (!eff.FollowCaster && eff.ScatterSquareHalf > 0)
            {
                double side = (Rng.NextDouble() * 2 - 1) * eff.ScatterSquareHalf;
                double along = (Rng.NextDouble() * 2 - 1) * eff.ScatterSquareHalf;
                if (eff.ScatterOriginOffset == 0) // gvds samples world X and Z independently.
                {
                    cx += side;
                    cz += along;
                }
                else
                {
                    cx += res.DirX * (eff.ScatterOriginOffset + along) - res.DirZ * side;
                    cz += res.DirZ * (eff.ScatterOriginOffset + along) + res.DirX * side;
                }
            }
            if (eff.RandomOriginAlongStep > 0 && eff.RandomOriginAnglesDeg.Count > 0)
            {
                int steps = (int)Math.Round((eff.RandomOriginAlongMax - eff.RandomOriginAlongMin) / eff.RandomOriginAlongStep);
                int pick = Rng.Next(Math.Max(1, steps + 1));
                double along = eff.RandomOriginAlongMin + pick * eff.RandomOriginAlongStep;
                double angle = eff.RandomOriginAnglesDeg[Rng.Next(eff.RandomOriginAnglesDeg.Count)] * Math.PI / 180.0;
                double dx = res.DirX * Math.Cos(angle) - res.DirZ * Math.Sin(angle);
                double dz = res.DirZ * Math.Cos(angle) + res.DirX * Math.Sin(angle);
                cx += res.DirX * eff.RandomOriginBaseAlong + dx * along;
                cz += res.DirZ * eff.RandomOriginBaseAlong + dz * along;
            }
            if (!eff.FollowCaster && (eff.AbsoluteWaveStepDeg != 0 && eff.WaveAdvance > 0 || eff.ScatterRect.Count == 4 ||
                eff.ScatterSquareHalf > 0 || eff.ScatterRadius > 0 ||
                eff.RandomOriginAlongStep > 0 && eff.RandomOriginAnglesDeg.Count > 0))
                ((res.Geometry ??= new()).Scatter ??= new(waves)).Add(new(cx, cz));
            bool randomOrigin = eff.RandomOriginFromCaster && eff.RandomOriginAlongStep > 0 &&
                eff.RandomOriginAnglesDeg.Count > 0;
            if (randomOrigin)
                ((res.Geometry ??= new()).MissileOrigins ??= new(waves)).Add(new(cx, cz));
            var p = new PendingStrike
            {
                CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Wave = w, TotalWaves = waves, Level = lv,
                DueAt = Time + (eff.AfterDash ? res.DashSeconds : 0) + delay + w * interval, Caster = caster, Skill = skill,
                OriginX = randomOrigin ? cx : ox, OriginZ = randomOrigin ? cz : oz, DirX = res.DirX, DirZ = res.DirZ,
                CenterX = cx, CenterZ = cz, DashStartX = res.OriginX, DashStartZ = res.OriginZ,
                Target = target, DamageMult = (w == 1 ? dmgMult * secondScale : dmgMult) / (eff.ProcFinalWaveOnly && w < waves - 1 ? procMult : 1.0), ExtraStun = stun - eff.StunSeconds, ExtraBuffDuration = extraBuffDur, ExtraBuff = extraBuff,
                KnockbackGuaranteed = kbGuaranteed, ZoneGroup = eff.ZoneGroup, ZoneInstanceId = zoneId,
                ReturnX = caster.X, ReturnZ = caster.Z
            };
            if (eff.UsePreviousFacing)
            {
                if (previousLaunch != null) previousLaunch.NextLaunch = p;
                previousLaunch = p;
            }
            ScheduleLaunchOriginCapture(p, eff);
            if (p.DueAt <= Time) immediate.Add(p);
            else { _pending.Add(p); res.ScheduledStrikes++; }
        }
    }

    /// <summary>Nơi đáp khi người chơi dùng Khinh Công ở điểm đạp, nhắm về (x, z); null = nhảy như thường.</summary>
    public Func<CombatEntity, double, double, (double X, double Z)?>? LeapLanding;

    private void LeapAcross(CombatEntity caster, double x, double z, SkillCastResult res)
    {
        double dx = x - res.OriginX, dz = z - res.OriginZ, meters = double.Hypot(dx, dz);
        double seconds = Math.Max(.06, meters / ExplorationRules.LeapSpeed);
        res.Dashed = true; res.DashEndX = x; res.DashEndZ = z;
        res.DashSeconds = seconds;
        res.DashJumpHeight = ExplorationRules.LeapPeak(meters);
        caster.FaceTowards(x, z);
        caster.EvadeTimer = Math.Max(caster.EvadeTimer, seconds);
        Fly(caster, x, z, seconds);
    }

    private void DashAndStrike(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv,
        CombatEntity? target, SkillCastResult res, List<PendingStrike> immediate)
    {
        if (eff.SwapWithTarget && target != null && target.IsAlive && !target.IsBoss)
        {
            double ox = caster.X, oz = caster.Z;
            double tx = target.X, tz = target.Z;
            caster.X = tx; caster.Z = tz;
            target.X = ox; target.Z = oz;
            res.Dashed = true; res.DashEndX = tx; res.DashEndZ = tz;
            foreach (var proc in RollProcs(caster, eff, lv))
                if (proc.TargetBuff != null) GiveBuff(caster, caster, proc.TargetBuff, res);
            return;
        }
        double step = Math.Min(eff.DashDistance, Math.Max(0, double.Hypot(res.TargetX - res.OriginX, res.TargetZ - res.OriginZ)));
        bool khinhCong = caster.IsPlayer && eff.DashJumpHeight > 0 && !eff.DashDamages;
        // Không nhắm đâu cả (đích ngay chân) thì lấy hướng mặt.
        double aim = step < 1e-6 ? 1 : 0;
        if (khinhCong && LeapLanding?.Invoke(caster, res.TargetX + res.DirX * aim, res.TargetZ + res.DirZ * aim) is { } landing)
        {
            LeapAcross(caster, landing.X, landing.Z, res);
            return;
        }
        if (eff.DashStep > 0) step = Math.Max(1, Math.Floor(step / eff.DashStep)) * eff.DashStep;
        else if (step < 1e-6) step = eff.DashDistance; // không có điểm đích: lướt theo hướng mặt
        double ex = res.OriginX + res.DirX * step, ez = res.OriginZ + res.DirZ * step;
        if (Pathing != null)
        {
            (ex, ez) = Pathing.ClampDash(res.OriginX, res.OriginZ, ex, ez, step);
        }
        res.Dashed = true; res.DashEndX = ex; res.DashEndZ = ez;
        double actualDist = double.Hypot(ex - res.OriginX, ez - res.OriginZ);
        double interval = eff.DashStep > 0 && eff.DashSpeed > 0 ? eff.DashStep / eff.DashSpeed : 0;
        double dashDur = interval > 0 ? Math.Max(1, Math.Ceiling(actualDist / eff.DashStep - 1e-9)) * interval
            : eff.DashSpeed > 0 ? Math.Max(0.06, actualDist / eff.DashSpeed) : eff.DashSeconds;
        res.DashSeconds = dashDur;
        res.DashJumpHeight = eff.DashJumpHeight;
        // Né (không có trong map gốc): cú nhảy Khinh Công của người chơi (nhảy vồng, không gây sát thương) bất tử suốt thời gian bay.
        if (khinhCong) caster.EvadeTimer = Math.Max(caster.EvadeTimer, dashDur);
        double dmgMult = 1.0;
        if (!eff.ProcPerWave) foreach (var proc in RollProcs(caster, eff, lv))
        {
            dmgMult *= proc.DamageMultFor(caster);
            if (proc.NoKhiGain != 0) caster.AddNoKhi(proc.NoKhiGain);
            if (eff.SwapWithTarget && proc.TargetBuff != null) GiveBuff(caster, caster, proc.TargetBuff, res);
        }
        if (dashDur > 0)
        {
            // Nhảy / lướt trong dashDur (map gốc Ven / Khinh Công zxl: V_G=48/flaj = 24m/s, đỉnh 5m).
            Displace(caster, ex - caster.X, ez - caster.Z, dashDur, interval);
            if (!eff.DashDamages) return;
            AddStrike(new PendingStrike
            {
                CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Level = lv,
                DueAt = Time + dashDur, Caster = caster, Skill = skill, OriginX = ex, OriginZ = ez,
                DirX = res.DirX, DirZ = res.DirZ, CenterX = ex, CenterZ = ez, DashStartX = ex, DashStartZ = ez,
                DamageMult = dmgMult
            }, res, immediate);
            return;
        }
        caster.X = ex; caster.Z = ez;
        if (!eff.DashDamages) return;
        immediate.Add(new PendingStrike
        {
            CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = idx, Level = lv,
            DueAt = Time, Caster = caster, Skill = skill, OriginX = res.OriginX, OriginZ = res.OriginZ,
            DirX = res.DirX, DirZ = res.DirZ, CenterX = ex, CenterZ = ez,
            DashStartX = res.OriginX, DashStartZ = res.OriginZ, DamageMult = dmgMult
        });
    }

    private void ApplyHeal(CombatEntity caster, SkillEffectDef eff, int lv, SkillCastResult res)
    {
        var healer = caster.GetEffectiveStats();
        double amount = eff.FlatBase + eff.FlatPerLevel * (lv - 1);
        if (eff.HealScaleBase != 0 || eff.HealScalePerLevel != 0)
            amount += (eff.HealScaleBase + eff.HealScalePerLevel * lv) * healer.NoiKich;
        if (eff.CaoCap is { } cc && caster.MatTichCaoCapLevel > 0 && cc.DamageMultBase > 0)
            amount *= cc.DamageMultBase + cc.DamageMultPerRl * caster.MatTichCaoCapLevel;
        double pct = eff.HealPctMaxHp + eff.HealPctMaxHpPerLevel * (lv - 1);
        if (eff.Procs.Any(p => p.BonusHealPctMaxHp > 0))
            pct += RollProcs(caster, eff, lv, res).Sum(p => p.BonusHealPctMaxHp);
        foreach (var e in HealTargets(caster, eff, res))
        {
            if (eff.CleansesPoison)
            {
                // vrblr applies the next tick before checking whether zEY removed uW.
                var stacks = new HashSet<(int, int)>();
                _pending.RemoveAll(p => p.Target == e && p.Effect?.CleansablePoison == true
                    && !stacks.Add((p.CastId, p.PoisonSourceStrike)));
            }
            double a = (amount + pct * (eff.HealPctOfCasterMaxHp ? healer.MaxHp : e.GetEffectiveStats().MaxHp)) * eff.HealMult;
            e.CurrentHp = Math.Min(e.GetEffectiveStats().MaxHp, e.CurrentHp + a);
            res.Heals.Add(new HealRecord(e.Id, a));
        }
    }

    private List<CombatEntity> HealTargets(CombatEntity caster, SkillEffectDef eff, SkillCastResult res)
        => SkillHitShapeResolver.Select(eff, caster, res.OriginX, res.OriginZ, res.DirX, res.DirZ,
            res.TargetX, res.TargetZ, null, AllEntities());

    private void ApplyBuffEffect(CombatEntity caster, SkillEffectDef eff, SkillCastResult res, CombatEntity? target)
    {
        // tnidv: thời gian và xác suất phụ hiệu của Phá Ma Chú lấy cấp ô 4 chứ không phải ô của chính chiêu.
        int lvB = eff.LevelFromSkillId.Length > 0 ? caster.SkillLevels.GetValueOrDefault(eff.LevelFromSkillId, 0) : res.Level;
        if (eff.CopyBuff is { } copy) { ApplyCopiedBuff(caster, copy, res); return; }
        if (eff.Buff == null)
        {
            // Hiệu lực chỉ gỡ buff (VDB Bắc Đẩu Trận / Lục Khí Hóa Ngọc Công gỡ dấu Tàn Ảnh Quyết HX6M).
            if (eff.RemoveTargetBuffIds.Count > 0)
                foreach (var r in HealTargets(caster, eff, res).ToList())
                    foreach (var id in eff.RemoveTargetBuffIds) r.Buffs.Remove(id);
            return;
        }
        if (eff.MatchLastZoneElement && caster.LastZoneElement == null)
        {
            // JASS xkhy: thi triển Phụ Kỳ Lệnh khi chưa có Trận Kỳ sẽ xóa bỏ trạng thái.
            caster.Buffs.Remove(eff.Buff.Id);
            return;
        }
        if (eff.ApplyToPet.Length > 0)
        {
            foreach (var pet in PetRecipients(caster, eff))
            {
                // Thi triển lại (zBs/zBQ/zms): gỡ rồi gắn lại, tính theo chỉ số gốc của thú.
                pet.Buffs.Remove(eff.Buff.Id);
                var pd = LeveledBuff(caster, eff, lvB);
                if (eff.Procs.Count > 0) pd = WithBuffProcs(caster, eff, lvB, pd);
                pd = WithPetPctMods(caster, pet, eff, lvB, pd);
                pet.Buffs.Replace(pd, caster.Id);
                if (eff.PetHealPctMaxHpOnApply > 0)
                {
                    double mx = pet.GetEffectiveStats().MaxHp;
                    pet.CurrentHp = Math.Min(mx, pet.CurrentHp + eff.PetHealPctMaxHpOnApply * mx);
                }
                RaiseBuffGiven(pet, pd, res);
            }
            return;
        }
        IEnumerable<CombatEntity> recipients;
        if (eff.Buff.IsDebuff && eff.TargetTeam == TargetTeam.Enemy)
            recipients = SkillHitShapeResolver.Select(eff, caster, res.OriginX, res.OriginZ, res.DirX, res.DirZ,
                res.TargetX, res.TargetZ, target, AllEntities());
        else if (eff.Shape == SkillShape.Single && eff.TargetTeam == TargetTeam.Ally)
            // Buff một đồng đội được chọn (Linh Cổ): đúng mục tiêu của lần thi triển, không lan ra xung quanh.
            recipients = SkillHitShapeResolver.Select(eff, caster, res.OriginX, res.OriginZ, res.DirX, res.DirZ,
                res.TargetX, res.TargetZ, target ?? caster, AllEntities());
        else
            recipients = HealTargets(caster, eff, res);
        if (eff.RemoveTargetBuffIds.Count > 0)
        {
            // Cổ phòng ngự loại trừ nhau (zEQ / zEs / zn0 gỡ ability của hai cổ còn lại).
            recipients = recipients.ToList();
            foreach (var r in recipients)
                foreach (var id in eff.RemoveTargetBuffIds) r.Buffs.Remove(id);
        }
        if (eff.CleanseDebuffChanceBase > 0 || eff.CleanseDebuffChancePerLevel > 0)
        {
            recipients = recipients.ToList();
            double ch = eff.CleanseDebuffChanceBase + eff.CleanseDebuffChancePerLevel * lvB;
            foreach (var r in recipients)
                if (Rng.NextDouble() * 100 <= ch)
                    foreach (var id in r.Buffs.ActiveBuffs.Where(b => b.Def.IsDebuff && b.Def.Dispellable
                        && (!eff.CleansePoisonOnly || b.Def.TickDamage > 0 && b.Def.TickDamageKind == DamageKind.Poison)).Select(b => b.Def.Id).ToList())
                        r.Buffs.Remove(id);
        }
        var def = LeveledBuff(caster, eff, lvB);
        if (eff.MatchLastZoneElement && caster.LastZoneElement is { } el)
        {
            def = CloneBuff(def);
            def.OverrideElement = el;
        }
        if (eff.Procs.Count > 0 && !eff.Buff.IsDebuff)
        {
            // Thi triển lại: bỏ buff cũ trước để phụ hiệu tính theo chỉ số gốc của bản thân.
            var list = recipients.ToList();
            foreach (var r in list) r.Buffs.Remove(def.Id);
            def = LeveledBuff(caster, eff, lvB);
            if (eff.MatchLastZoneElement && caster.LastZoneElement is { } el2) { def = CloneBuff(def); def.OverrideElement = el2; }
            def = WithBuffProcs(caster, eff, lvB, def);
            foreach (var r in list)
            {
                var rd = WithVictimStatPct(def, r);
                if (rd == null) continue;
                r.Buffs.Replace(rd, caster.Id); RaiseBuffGiven(r, rd, res);
            }
            GrantCasterKpFromReceivers(caster, eff, list, def, res);
            return;
        }
        if ((eff.BuffOwnStatMods.Count > 0 || (eff.CaoCap?.SelfOwnStatMods.Count > 0)) && !eff.Buff.IsDebuff)
        {
            var list = recipients.ToList();
            foreach (var r in list) r.Buffs.Remove(def.Id);
            def = LeveledBuff(caster, eff, lvB);
            if (eff.MatchLastZoneElement && caster.LastZoneElement is { } el3) { def = CloneBuff(def); def.OverrideElement = el3; }
            foreach (var r in list) { r.Buffs.Replace(def, caster.Id); RaiseBuffGiven(r, def, res); }
            return;
        }
        foreach (var r in recipients)
        {
            if (eff.BuffElementCycle.Count > 0 && r.Buffs.ActiveBuffs.FirstOrDefault(b => b.Def.Id == def.Id) is { Def.OverrideElement: { } cur } held)
            {
                int i = eff.BuffElementCycle.IndexOf(cur);
                if (i < 0) continue;
                var next = CloneBuff(held.Def);
                next.OverrideElement = eff.BuffElementCycle[(i + 1) % eff.BuffElementCycle.Count];
                double remaining = held.Remaining;
                r.Buffs.Replace(next, caster.Id);
                r.Buffs.ActiveBuffs.First(b => b.Def.Id == def.Id).Remaining = remaining;
                RaiseBuffGiven(r, next, res);
                continue;
            }
            if (eff.PullToCenter && eff.Buff.IsDebuff && !r.IsBoss)
                Displace(r, res.TargetX - r.X, res.TargetZ - r.Z, 0.1);
            GiveBuff(caster, r, def, res);
            if (eff.BuffStacksFromEnemiesRadius > 0 && r.Buffs.ActiveBuffs.FirstOrDefault(b => b.Def.Id == def.Id) is { } inst)
                inst.Stacks = AllEntities().Count(x => x.IsAlive && x.Team != caster.Team
                    && double.Hypot(x.X - res.TargetX, x.Z - res.TargetZ) <= eff.BuffStacksFromEnemiesRadius);
        }
    }

    /// <summary>zdv (NMK ô 7): người nhận có Xg &gt; 0 thì KP của người thi triển +15×Xg người nhận trong thời gian buff.</summary>
    private void GrantCasterKpFromReceivers(CombatEntity caster, SkillEffectDef eff, List<CombatEntity> receivers, BuffDefinition def, SkillCastResult res)
    {
        if (eff.CasterKpPerReceiverXg <= 0) return;
        foreach (var r in receivers)
        {
            double xg = r.GetEffectiveStats().SectGearSpecial;
            if (xg <= 0) continue;
            string id = def.Id + ":kp:" + r.Id;
            var b = new BuffDefinition
            {
                Id = id, Name = def.Name, Duration = def.Duration, Dispellable = false, IconPath = def.IconPath,
                Modifiers = { new StatModifier(id, StatKey.TiLePhatDongPhuPct, eff.CasterKpPerReceiverXg * xg) }
            };
            caster.Buffs.Replace(b, caster.Id);
        }
    }

    /// <summary>Tạo bản sao buff với chỉ số / thời gian / sát thương DoT theo cấp kỹ năng và tầng Mật Tịch Cao Cấp (rl).</summary>
    private BuffDefinition LeveledBuff(CombatEntity caster, SkillEffectDef eff, int lv)
    {
        var b = eff.Buff!;
        // JASS zV7 / zV8 scale only designated support effects, not every positive buff.
        var durationStat = b.IsDebuff ? null : SupportDuration.Stat(b.Id);
        bool hasRl = eff.CaoCap != null && caster.MatTichCaoCapLevel > 0;
        if (eff.BuffMods.Count == 0 && eff.BuffOwnStatMods.Count == 0
            && eff.BuffDurationBase == 0 && eff.BuffDurationPerLevel == 0
            && eff.BuffTickHealPctBase == 0 && eff.BuffTickHealPctPerLevel == 0
            && eff.BuffCleanseChanceBase == 0 && eff.BuffCleanseChancePerLevel == 0
            && !eff.BuffElementByLevel && eff.BuffDurationByLevel.Count == 0
            && eff.BuffTickMpCostBase == 0 && eff.BuffTickMpCostPerLevel == 0
            && eff.BuffAttackedReflectBase == 0 && eff.BuffAttackedReflectPerLevel == 0
            && eff.DotScaleBase == 0 && eff.DotScalePerLevel == 0
            && eff.DamageNegateBase == 0 && eff.DamageNegatePerLevel == 0
            && eff.DamageHalveBase == 0 && eff.DamageHalvePerLevel == 0
            && eff.BuffDrainPetPctBase == 0 && eff.BuffDrainPetPctPerLevel == 0
            && eff.BuffAuraPoisonNoiCongBase == 0 && eff.BuffAuraPoisonNoiCongPerLevel == 0
            && eff.BuffControlChargesBase == 0 && eff.BuffControlChargesPerLevel == 0
            && !hasRl && durationStat == null && eff.BuffDurationCap <= 0 && b.ScaledMods.Count == 0 && b.TagDamageBonus == null)
            return b;
        var c = CloneBuff(b);
        if ((c.ScaledMods.Count > 0 || c.TagDamageBonus != null) && c.ScaledModsLevelSkillId.Length == 0) c.ScaledModsLevel = lv;
        if (eff.BuffDurationBase != 0 || eff.BuffDurationPerLevel != 0)
        {
            c.Duration = eff.BuffDurationBase + eff.BuffDurationPerLevel * lv;
        }
        if (eff.BuffDurationByLevel.Count > 0)
            c.Duration = eff.BuffDurationByLevel[Math.Clamp(lv - 1, 0, eff.BuffDurationByLevel.Count - 1)];
        if (eff.BuffElementByLevel && lv > 0)
            c.OverrideElement = (ElementType)((lv - 1) % 5 + 1);
        if (eff.DamageNegateBase != 0 || eff.DamageNegatePerLevel != 0)
            c.DamageNegateChancePct = eff.DamageNegateBase + eff.DamageNegatePerLevel * lv;
        if (eff.DamageHalveBase != 0 || eff.DamageHalvePerLevel != 0)
            c.DamageHalveChancePct = eff.DamageHalveBase + eff.DamageHalvePerLevel * lv;
        if (eff.BuffDrainPetPctBase != 0 || eff.BuffDrainPetPctPerLevel != 0)
            c.DrainPetPct = eff.BuffDrainPetPctBase + eff.BuffDrainPetPctPerLevel * lv;
        if (eff.BuffTickHealPctBase != 0 || eff.BuffTickHealPctPerLevel != 0)
            c.TickHealPctMaxHp = eff.BuffTickHealPctBase + eff.BuffTickHealPctPerLevel * lv;
        if (eff.BuffCleanseChanceBase != 0 || eff.BuffCleanseChancePerLevel != 0)
            c.CleanseChancePct = eff.BuffCleanseChanceBase + eff.BuffCleanseChancePerLevel * lv;
        if (eff.BuffTickMpCostBase != 0 || eff.BuffTickMpCostPerLevel != 0)
            c.TickMpCost = eff.BuffTickMpCostBase + eff.BuffTickMpCostPerLevel * lv;
        if (eff.BuffAttackedReflectBase != 0 || eff.BuffAttackedReflectPerLevel != 0)
            c.AttackedReflectGanCotScale = (eff.BuffAttackedReflectBase + eff.BuffAttackedReflectPerLevel * lv) * eff.BuffAttackedReflectFactor;
        if (eff.BuffControlChargesBase != 0 || eff.BuffControlChargesPerLevel != 0)
            c.ControlCharges = eff.BuffControlChargesBase + eff.BuffControlChargesPerLevel * lv;
        CombatStats? casterStats = eff.BuffMods.Any(m => m.PerStat != null || m.PctOfStat) ? caster.GetEffectiveStats() : null;
        foreach (var m in eff.BuffMods) c.Modifiers.Add(new StatModifier(b.Id, m.Stat, m.ValueFor(lv, casterStats)));
        int basePot = caster.IsPlayer ? JassCombatCurves.StartingPotential : 0;
        if (eff.BuffAuraPoisonNoiCongBase != 0 || eff.BuffAuraPoisonNoiCongPerLevel != 0)
            c.AuraPoisonFlat = (eff.BuffAuraPoisonNoiCongBase + eff.BuffAuraPoisonNoiCongPerLevel * lv) * (caster.Potentials.NoiCong + basePot);
        if (eff.BuffOwnStatMods.Count > 0)
        {
            var st = caster.GetEffectiveStats();
            double ownMult = eff.BuffOwnStatModsBonusChancePct > 0 && Rng.NextDouble() * 100 < eff.BuffOwnStatModsBonusChancePct
                ? eff.BuffOwnStatModsBonusMult : 1;
            foreach (var m in eff.BuffOwnStatMods)
            {
                double cur = m.Stat switch
                {
                    StatKey.SucManh => caster.Potentials.SucManh + basePot,
                    StatKey.NoiCong => caster.Potentials.NoiCong + basePot,
                    StatKey.GanCot => caster.Potentials.GanCot + basePot,
                    StatKey.ThanPhap => caster.Potentials.ThanPhap + basePot,
                    _ => StatValue(st, m.Stat)
                };
                c.Modifiers.Add(new StatModifier(b.Id, m.Stat, Math.Floor(Math.Floor(m.At(lv) * cur) * ownMult)));
            }
        }
        if (eff.DotScaleBase != 0 || eff.DotScalePerLevel != 0)
        {
            double coef = eff.DotScaleBase + eff.DotScalePerLevel * lv;
            if (eff.DotPotentialKind == "NoiCong")
                c.TickDamage = coef * (caster.Potentials.NoiCong + basePot);
            else if (eff.DotPotentialKind == "SmTp")
                c.TickDamage = coef * (caster.Potentials.SucManh + caster.Potentials.ThanPhap + basePot * 2);
            else
            {
                var st = caster.GetEffectiveStats();
                double stat = eff.DamageKind == DamageKind.Physical ? st.NgoaiCong : st.NoiKich;
                c.TickDamage = coef * stat;
            }
            if (eff.DotPlusDocSat) c.TickDamage += caster.GetEffectiveStats().DocSat;
        }
        if (eff.PowerMult != 1) c.TickDamage *= eff.PowerMult;
        if (c.TickBonusIfBearerBuff.Length > 0)
            c.TickBonusMult = c.TickBonusBase + c.TickBonusPerLevel * caster.SkillLevels.GetValueOrDefault(c.TickBonusLevelSkillId);
        if (hasRl)
        {
            var cc = eff.CaoCap!;
            int rl = caster.MatTichCaoCapLevel;
            if (cc.ExtraDurationPerRl != 0) c.Duration += cc.ExtraDurationPerRl * rl;
            if (c.TickDamage > 0 && cc.DamageMultBase > 0) c.TickDamage *= cc.DamageMultBase + cc.DamageMultPerRl * rl;
            if (!b.IsDebuff)
            {
                foreach (var m in cc.SelfBuffMods) c.Modifiers.Add(new StatModifier(b.Id + ":rl", m.Stat, m.At(rl)));
                if (cc.SelfOwnStatMods.Count > 0)
                {
                    var st = caster.GetEffectiveStats();
                    foreach (var m in cc.SelfOwnStatMods)
                        c.Modifiers.Add(new StatModifier(b.Id + ":rl", m.Stat, Math.Floor(m.At(rl) * StatValue(st, m.Stat))));
                }
                if (cc.ThanPhapToNoiCongCapBase > 0 || cc.ThanPhapToNoiCongCapPerRl > 0)
                {
                    double effTp = caster.Potentials.ThanPhap + basePot;
                    double cap = cc.ThanPhapToNoiCongCapBase + cc.ThanPhapToNoiCongCapPerRl * rl;
                    c.Modifiers.Add(new StatModifier(b.Id + ":rl_tp", StatKey.NoiCong, Math.Min(effTp, cap)));
                }
            }
            else if (cc.TargetDebuffMods.Count > 0)
            {
                foreach (var m in cc.TargetDebuffMods) c.Modifiers.Add(new StatModifier(b.Id + ":rl", m.Stat, m.At(rl)));
            }
        }
        if (durationStat != null)
            c.Duration = SupportDuration.Scale(b.Id, c.Duration, durationStat.Value, caster.GetEffectiveStats());
        if (!b.IsDebuff && eff.BuffDurationCap > 0)
            c.Duration = Math.Min(eff.BuffDurationCap, c.Duration);
        return c;
    }

    private void GiveBuff(CombatEntity source, CombatEntity victim, BuffDefinition def, SkillCastResult? res)
    {
        if (def.SkipWhenZero && def.Modifiers.TrueForAll(m => m.Value == 0)
            && def.Control == ControlStatus.None && def.TickDamage == 0) return;
        if (def.NoRefresh && victim.Buffs.ActiveBuffs.Any(b => b.Def.Id == def.Id)) return;
        if (def.VictimStatPctMods.Count > 0 && !def.VictimStatPctMods.TrueForAll(m => m.Pct == 0)
            && victim.Buffs.ActiveBuffs.Any(b => b.Def.Id == def.Id)) return;
        if (WithVictimStatPct(def, victim) is not { } vdef) return;
        def = vdef;
        var resolved = ControlResistRules.Resolve(victim, def, Rng);
        if (resolved == null) return;
        victim.Buffs.Apply(resolved, source.Id);
        // zzQ (choáng) và zzj (phong bế) gỡ YeC2: điệu múa đang diễn ngưng.
        if ((resolved.Control & (ControlStatus.Stun | ControlStatus.Seal)) != 0) EndDance(victim);
        RaiseBuffGiven(victim, resolved, res);
    }

    /// <summary>VictimStatPctMods: ±floor(Pct × chỉ số hiện có của người nhận); mọi Pct = 0 (yếu quyết chưa khảm) thì buff
    /// chỉ dùng cho việc đó bị bỏ (null), còn lại giữ nguyên.</summary>
    private static BuffDefinition? WithVictimStatPct(BuffDefinition def, CombatEntity victim)
    {
        if (def.VictimStatPctMods.Count == 0) return def;
        if (def.VictimStatPctMods.TrueForAll(m => m.Pct == 0))
            return def.Modifiers.Count == 0 && def.Control == ControlStatus.None && def.TickDamage == 0 && def.TickInterval <= 0 && !def.LocksBossSkills ? null : def;
        var vs = victim.GetEffectiveStats();
        var c = def.CloneDefinition();
        foreach (var m in c.VictimStatPctMods)
        {
            double v = Math.Floor(m.Pct * StatValue(vs, m.Stat));
            c.Modifiers.Add(new StatModifier(c.Id, m.Stat, m.Add ? v : -v));
        }
        return c;
    }

    private void RaiseBuffGiven(CombatEntity victim, BuffDefinition def, SkillCastResult? res)
    {
        var inst = victim.Buffs.ActiveBuffs.LastOrDefault(b => b.Def.Id == def.Id);
        var rec = new BuffRecord(victim.Id, def.Id, def.Duration, true) { Stacks = inst?.Stacks ?? 1, Charges = inst?.Charges ?? 0, Element = def.OverrideElement?.ToString() ?? "" };
        res?.Buffs.Add(rec);
        RaiseBuff(rec);
    }

    private void SpawnSummons(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, SkillCastResult res)
    {
        var def = eff.Summon ?? new SummonDef { UnitId = eff.SummonUnitId ?? "", Count = 1 };
        for (int i = 0; i < Math.Max(1, def.Count); i++)
        {
            double a = i * (2 * Math.PI / Math.Max(1, def.Count));
            var s = new CombatEntity
            {
                Id = NewSpawnId("summon"), Name = def.UnitId, UnitTypeId = def.UnitId, Team = caster.Team,
                OwnerId = caster.Id, IsSummon = true, LifetimeRemaining = def.Lifetime,
                X = res.TargetX + Math.Cos(a) * 1.2, Z = res.TargetZ + Math.Sin(a) * 1.2
            };
            s.BaseStats = SummonStats?.Invoke(def.UnitId, caster) ?? new CombatStats { MaxHp = 1000, NgoaiCong = 60, NoiKich = 60, BaseAttackCooldown = 2.0 };
            s.CurrentHp = s.BaseStats.MaxHp;
            Register(s);
            Summons.Add(s);
            var rec = new SummonRecord(s.Id, caster.Id, skill.Id, def.UnitId, s.X, s.Z, def.Lifetime);
            res.Summons.Add(rec);
            OnSummon?.Invoke(rec, "created");
        }
    }

    private void PlaceTrap(CombatEntity caster, SkillDefinition skill, SkillEffectDef eff, int idx, int lv, SkillCastResult res)
    {
        var def = eff.Trap ?? new TrapDef();
        var t = new ActiveTrap
        {
            Id = NewSpawnId("trap"), Owner = caster, Skill = skill, Level = lv, EffectIndex = idx,
            X = res.TargetX, Z = res.TargetZ, Radius = def.TriggerRadius, Remaining = def.Lifetime
        };
        if (def.ForwardOffset > 0)
        {
            t.X = res.OriginX + res.DirX * def.ForwardOffset;
            t.Z = res.OriginZ + res.DirZ * def.ForwardOffset;
        }
        Traps.Add(t);
        var rec = ToRecord(t);
        res.Traps.Add(rec);
        OnTrap?.Invoke(rec, "created");
    }

    private void ClearTraps(CombatEntity caster, SkillEffectDef eff, SkillCastResult res)
    {
        foreach (var t in Traps.Where(t => t.Owner == caster && double.Hypot(t.X - res.TargetX, t.Z - res.TargetZ) <= eff.Radius).ToList())
        {
            Traps.Remove(t);
            OnTrap?.Invoke(ToRecord(t), "cleared");
        }
    }

    private void GrantCastImmunity(CombatEntity caster, SkillDefinition skill, CastImmunityDef ci, SkillCastResult res, SkillCastSpec? spec)
    {
        if (ci.Controls == ControlStatus.None && !ci.Knockback && ci.ControlImmunePct == 0) return;
        double last = _pending.Where(p => p.CastId == res.CastId).Select(p => p.DueAt).DefaultIfEmpty(Time).Max();
        double hold = ChannelOf(caster) is { } ch && ch.Skill == skill ? ch.Hold : spec?.HoldSeconds ?? 0;
        double seconds = ci.DashOnly ? res.DashSeconds : Math.Max(Math.Max(last - Time, res.DashSeconds), hold);
        if (ci.DashOnly && seconds <= 0) return;
        string id = CastImmunityBuffId(skill);
        var b = new BuffDefinition
        {
            Id = id, Name = skill.Name, Duration = Math.Max(seconds, 0.1), Dispellable = false, ImmuneControls = ci.Controls
        };
        if (ci.Knockback) b.Modifiers.Add(new StatModifier(id, StatKey.KnockbackResistPct, 1));
        if (ci.ControlImmunePct != 0) b.Modifiers.Add(new StatModifier(id, StatKey.ControlImmunePct, ci.ControlImmunePct));
        caster.Buffs.Replace(b, caster.Id);
        RaiseBuffGiven(caster, b, res);
    }

    internal static string CastImmunityBuffId(SkillDefinition skill) => "cast_immunity_" + skill.Id;

    private void GrantCastControlImmunity(CombatEntity caster, SkillDefinition skill, SkillCastResult res, SkillCastSpec? spec)
    {
        double seconds = skill.ControlImmuneSeconds;
        if (seconds <= 0)
        {
            double last = _pending.Where(p => p.CastId == res.CastId).Select(p => p.DueAt).DefaultIfEmpty(Time).Max();
            seconds = Math.Max(Math.Max(last - Time, res.DashSeconds), spec?.HoldSeconds ?? 0);
            seconds = Math.Max(seconds, 0.1);
        }
        var b = new BuffDefinition
        {
            Id = "cast_immune_" + skill.Id, Name = skill.Name + " (Miễn khống chế)", Duration = seconds, Dispellable = false,
            Modifiers = { new StatModifier("cast_immune_" + skill.Id, StatKey.ControlImmunePct, 100) }
        };
        caster.Buffs.Replace(b, caster.Id);
        RaiseBuffGiven(caster, b, res);
    }
}
