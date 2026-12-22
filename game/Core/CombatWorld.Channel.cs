using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>Một lần gồng đang diễn ra: nhân vật đứng yên; chiêu có cổng chỉ bùng phát khi gồng đủ thời gian.</summary>
public sealed class ActiveChannel
{
    public CombatEntity Caster = null!;
    public SkillDefinition Skill = null!;
    public SkillCastResult Result = null!;
    public CombatEntity? Target;
    public int Level;
    public double Elapsed;
    public bool Released;
    /// <summary>Hệ số thời gian gồng: 1 / (1 + tốc độ xuất chiêu) khi chiêu chịu ảnh hưởng tốc độ xuất chiêu.</summary>
    public double TimeScale = 1.0;
    public double Gate => Skill.Cast!.EffectiveGate * TimeScale;
    public bool MovedDuringSong => Skill.Cast!.HoldFromPulses &&
        (Caster.X != Result.OriginX || Caster.Z != Result.OriginZ);
    public double HoldOverride;
    /// <summary>Đồng hồ nhịp hồi Nộ Khí khi gồng (<see cref="SkillCastSpec.NoKhiTickSeconds"/>).</summary>
    public double NoKhiTickTimer;
    public double Hold => HoldOverride > 0 ? HoldOverride : Skill.Cast!.HoldSeconds * TimeScale;
}

/// <summary>Sự kiện gồng gửi cho client: "start" | "release" (bùng phát) | "end" (gồng xong) | "interrupt" (bị huỷ)
/// | "dance" / "danceend" (vũ đạo Thúy Yên). BarSeconds: độ dài thanh thi triển VaE (0 = bằng Seconds).</summary>
public sealed record ChannelRecord(int CastId, string CasterId, string SkillId, string Phase, double Seconds, double GateSeconds, CastGeometry? Geometry = null, double BarSeconds = 0,
    double Radius = 0);

public sealed partial class CombatWorld
{
    private readonly List<ActiveChannel> _channels = new();
    private bool _firingInterrupt;

    public event Action<ChannelRecord>? OnChannel;

    /// <summary>Kênh gồng hiện tại của thực thể, null nếu không gồng.</summary>
    public ActiveChannel? ChannelOf(CombatEntity e) => _channels.Find(c => c.Caster == e);

    public bool IsChanneling(CombatEntity e) => ChannelOf(e) != null;

    /// <summary>Huỷ gồng (người chơi ra lệnh khác, bị khống chế, tử vong). Chiêu có cổng chưa bùng phát thì mất hiệu ứng.</summary>
    public bool InterruptChannel(CombatEntity e, bool outOfMana = false)
    {
        var ch = ChannelOf(e);
        if (ch == null) return false;
        _channels.Remove(ch);
        e.IsChanneling = false;
        e.ActionLockTimer = 0;
        e.AnimState = "Stand";
        e.ActionSeq++;
        EndChannelBuffs(ch);
        RaiseChannel(ch, "interrupt");
        CancelCastOnInterrupt(ch, outOfMana);
        if (ch.Skill.Cast is { InterruptHealChancePct: > 0 } ih && Rng.NextDouble() * 100 <= ih.InterruptHealChancePct)
            HealPct(e, ih.InterruptHealPctMaxHp);
        if (ch.Skill.Cast is { EndHealPctMaxHp: > 0 } eh) HealPct(e, eh.EndHealPctMaxHp);
        return true;
    }

    /// <summary>Huỷ đòn chưa tới của lần gồng bị ngắt; hiệu ứng FireOnInterrupt (đang bật) phát ngay, bỏ độ trễ gốc.</summary>
    private void CancelCastOnInterrupt(ActiveChannel ch, bool outOfMana)
    {
        int castId = ch.Result.CastId;
        if (ch.Skill.Cast!.CancelStrikesOnInterrupt) _pending.RemoveAll(p => p.CastId == castId);
        // Dừng các nhịp chưa phát, giữ đạn đã rời đàn.
        else if (ch.Skill.Cast.HoldFromPulses)
            _pending.RemoveAll(p => p.CastId == castId && !p.PulseCharged);
        // Chiêu có cổng: chỉ khi bị ngắt trước lúc bùng phát (qjkd: đổi lệnh trong lúc gồng).
        if (ch.Skill.Cast.Gated && ch.Released) return;
        var immediate = new List<PendingStrike>();
        for (int i = 0; i < ch.Skill.Effects.Count; i++)
        {
            var eff = ch.Skill.Effects[i];
            if (!eff.FireOnInterrupt || !eff.Enabled) continue;
            var now = eff.CloneWithDelay(0);
            _firingInterrupt = true;
            try
            {
                int fires = outOfMana ? Math.Max(1, eff.OutOfManaInterruptFires) : 1;
                for (int n = 0; n < fires; n++) BuildEffect(ch.Caster, ch.Skill, now, i, ch.Level, ch.Target, ch.Result, immediate);
            }
            finally { _firingInterrupt = false; }
        }
        foreach (var p in immediate) ExecuteStrike(p);
    }

    private void StartChannel(CombatEntity caster, SkillDefinition skill, SkillCastResult res, CombatEntity? target, int lv)
    {
        var spec = skill.Cast!;
        var ch = new ActiveChannel { Caster = caster, Skill = skill, Result = res, Target = target, Level = lv, Released = !spec.Gated };
        if (spec.HasteScaled)
        {
            double fastSec = caster.Buffs.ActiveBuffs.Where(b => b.Def.FastChannelSeconds > 0).Select(b => b.Def.FastChannelSeconds).DefaultIfEmpty(0).Min();
            if (fastSec > 0 && spec.HoldSeconds > 0) ch.TimeScale = fastSec / spec.HoldSeconds;
            else
            {
                var stats = caster.GetEffectiveStats();
                double haste = skill.Effects.Any(e=>e.Kind==SkillEffectKind.Trap)
                    ? stats.TrapSpeedPct + 0.5 * stats.TocDoXuatChieuPct : stats.TocDoXuatChieuPct;
                ch.TimeScale = 1.0 / (1.0 + Math.Max(0.0, haste));
            }
        }
        if (spec.HoldFromPulses && spec.PulseEffectIndex >= 0 && spec.PulseEffectIndex < skill.Effects.Count)
        {
            var pe = skill.Effects[spec.PulseEffectIndex];
            int waves = Math.Max(1, pe.BaseWavesFor(caster, lv));
            ch.HoldOverride = spec.PulseTimerStep > 0
                ? waves * spec.PulsePeriod(pe.WaveInterval)
                : pe.Delay + (waves - 1) * pe.WaveInterval + 1e-6;
            caster.ActionLockTimer = ch.Hold;
        }
        _channels.Add(ch);
        caster.IsChanneling = true;
        RaiseChannel(ch, "start");
    }

    private sealed record AnimStepEvent(CombatEntity Caster, int CastId, bool Channel, double At, string Anim, double Speed, double LockSeconds);
    private readonly List<AnimStepEvent> _animSteps = new();

    /// <summary>Đặt lịch các bước đổi động tác của lần thi triển (thời điểm tuyệt đối theo đồng hồ thế giới).</summary>
    private void ScheduleAnimSteps(CombatEntity caster, SkillCastSpec spec, int castId)
    {
        var ch = ChannelOf(caster);
        bool channel = ch != null && ch.Result.CastId == castId;
        double scale = channel ? ch!.TimeScale : 1.0;
        double hold = channel ? ch!.Hold : 0;
        foreach (var st in spec.AnimSteps)
        {
            if (st.Anim == "") continue;
            double speed = st.Speed > 0 ? st.Speed : spec.AnimSpeed;
            int n = st.Count > 0 ? st.Count : (channel && st.Every > 0 ? int.MaxValue : 1);
            for (int i = 0; i < n; i++)
            {
                double t = (st.At + i * st.Every) * scale;
                if (channel && t > hold + 1e-9) break;
                double lockSec = channel ? Math.Max(0.1, hold - t) : 0.58;
                _animSteps.Add(new AnimStepEvent(caster, castId, channel, Time + t, st.Anim, speed, lockSec));
                if (st.Every <= 0) break;
            }
        }
    }

    private void TickAnimSteps()
    {
        if (_animSteps.Count == 0) return;
        foreach (var ev in _animSteps.ToArray())
        {
            if (ev.At > Time + 1e-9) continue;
            _animSteps.Remove(ev);
            if (!ev.Caster.IsAlive) continue;
            if (ev.Channel && ChannelOf(ev.Caster)?.Result.CastId != ev.CastId) continue; // gồng đã ngắt hoặc đã xong
            PlayClip(ev.Caster, ev.Anim, ev.Speed, ev.LockSeconds);
        }
    }

    private void TickChannels(double dt)
    {
        TickAnimSteps();
        foreach (var ch in _channels.ToArray())
        {
            var e = ch.Caster;
            if (!e.IsAlive || !e.Buffs.CanCast || ch.MovedDuringSong) { InterruptChannel(e); continue; }
            ch.Elapsed += dt;
            var spec = ch.Skill.Cast!;
            if (spec.NoKhiTickSeconds > 0 && !TickNoKhi(ch, dt)) { EndChannel(ch); continue; }
            if (!ch.Released && ch.Elapsed >= ch.Gate) Release(ch);
            if (ch.Elapsed < ch.Hold) continue;
            EndChannel(ch);
        }
    }

    private void EndChannel(ActiveChannel ch)
    {
        var e = ch.Caster;
        var spec = ch.Skill.Cast!;
        _channels.Remove(ch);
        e.IsChanneling = false;
        // Gồng không cổng xong trọn: map gốc SetUnitAnimation clip kết (Đào Hoa Chương "attack", Phong Cổ "spell one").
        if (!spec.Gated && spec.EndAnim != "") PlayClip(e, spec.EndAnim, 1.0, 0.8);
        else FinishPose(e, spec);
        EndChannelBuffs(ch);
        RaiseChannel(ch, "end");
        if (spec.EndHealPctMaxHp > 0) HealPct(e, spec.EndHealPctMaxHp);
    }

    /// <summary>Chu kỳ nhịp hồi Nộ Khí: NoKhiTickSeconds / (1 + tốc độ xuất chiêu), không dưới NoKhiTickMinSeconds (TLVT gyvv F9=.4/(1+Bu) ≥ .1875).</summary>
    public static double NoKhiTickPeriod(SkillCastSpec spec, double tocDoXuatChieuPct) =>
        Math.Max(spec.NoKhiTickMinSeconds, spec.NoKhiTickSeconds / (1.0 + Math.Max(0.0, tocDoXuatChieuPct)));

    /// <summary>Gồng tích Nộ Khí: mỗi nhịp +1 ô và lăn các proc NoKhiGain của Effects[0]; trả false khi đã đầy ô (map gốc dừng gồng).</summary>
    private bool TickNoKhi(ActiveChannel ch, double dt)
    {
        var e = ch.Caster;
        if (e.NoKhi >= e.MaxNoKhi) return false;
        double period = NoKhiTickPeriod(ch.Skill.Cast!, e.GetEffectiveStats().TocDoXuatChieuPct);
        ch.NoKhiTickTimer += dt;
        while (ch.NoKhiTickTimer >= period && e.NoKhi < e.MaxNoKhi)
        {
            ch.NoKhiTickTimer -= period;
            e.AddNoKhi(1);
            if (ch.Skill.Effects.Count > 0 && e.NoKhi < e.MaxNoKhi)
                foreach (var proc in RollProcs(e, ch.Skill.Effects[0], ch.Level))
                    if (proc.NoKhiGain != 0) e.AddNoKhi(proc.NoKhiGain);
        }
        return true;
    }

    /// <summary>Gồng đủ thời gian: dựng và thi hành mọi hiệu ứng của chiêu tại điểm đã chọn lúc bắt đầu.</summary>
    private void Release(ActiveChannel ch)
    {
        ch.Released = true;
        if (ch.Skill.ItemCost is { ConsumeOnRelease: true } ic && ch.Caster.Inventory != null && !ch.Caster.FreeCasting)
            ch.Caster.Inventory.TryConsume(ic.ItemId, ic.CountFor(ch.Target));
        var immediate = new List<PendingStrike>();
        for (int i = 0; i < ch.Skill.Effects.Count; i++)
            if (!ch.Skill.IsProcOnlyEffect(i) && !ch.Skill.Effects[i].FireAtCastStart)
                BuildEffect(ch.Caster, ch.Skill, ch.Skill.Effects[i], i, ch.Level, ch.Target, ch.Result, immediate);
        RaiseChannel(ch, "release");
        foreach (var p in immediate) ExecuteStrike(p);
        if (ch.Skill.Cast!.EndAnim != "") PlayClip(ch.Caster, ch.Skill.Cast.EndAnim, 1.0, 0.8);
    }

    private static void EndChannelBuffs(ActiveChannel ch)
    {
        if (ch.Skill.CastImmunity != null) ch.Caster.Buffs.Remove(CastImmunityBuffId(ch.Skill));
        if (ch.Skill.Cast?.BuffEndsWithChannel != true) return;
        foreach (var eff in ch.Skill.Effects)
            if (eff.Kind == SkillEffectKind.ApplyBuff && eff.Buff is { IsDebuff: false } b) ch.Caster.Buffs.Remove(b.Id);
    }

    private static void FinishPose(CombatEntity e, SkillCastSpec spec)
    {
        if (e.AnimState.StartsWith("Clip:" + spec.EndAnim + "*") && spec.EndAnim != "") return;
        e.ActionLockTimer = 0;
        e.AnimState = "Stand";
    }

    private static void PlayClip(CombatEntity e, string clip, double speed, double lockSeconds)
    {
        e.AnimState = SkillCastSpec.ClipState(clip, speed);
        e.ActionSeq++;
        e.ActionLockTimer = lockSeconds;
    }

    private void RaiseChannel(ActiveChannel ch, string phase)
    {
        double bar = BarSecondsFor(ch.Caster, ch.Skill);
        // Cầm khúc có bộ đếm nhịp: sự kiện "start" mang SN6 (VaE), Vac đóng thanh khi hết nhịp.
        double seconds = phase == "start" && ch.Skill.Cast is { PulseTimerStep: > 0 } && bar > 0 ? bar : ch.Hold;
        OnChannel?.Invoke(new ChannelRecord(ch.Result.CastId, ch.Caster.Id, ch.Skill.Id, phase, seconds, ch.Gate, phase == "release" ? ch.Result.Geometry : null, bar,
            phase == "start" ? PulseRadius(ch.Skill) : 0));
    }

    /// <summary>Bán kính thật của đòn mỗi nhịp cầm khúc (đã cộng mật tịch) để hình vẽ rộng đúng vùng trúng; 0 = không phải cầm khúc.</summary>
    private static double PulseRadius(SkillDefinition skill) =>
        skill.Cast is { HoldFromPulses: true, PulseEffectIndex: >= 0 } spec ? skill.Effects.ElementAtOrDefault(spec.PulseEffectIndex)?.Radius ?? 0 : 0;

    /// <summary>Độ dài thanh thi triển (VaE): cầm khúc NMD = SN6 = 10 + 0,5 × cấp Dư Âm (dài hơn số nhịp × F9, nên thanh tắt ở ~96%);
    /// có BarSeconds thì dùng số đó; 0 = bằng thời gian gồng.</summary>
    public static double BarSecondsFor(CombatEntity caster, SkillDefinition skill)
    {
        var spec = skill.Cast;
        if (spec == null) return 0;
        // Cầm khúc có bộ đếm nhịp: VaE nhận SN6, Vac đóng thanh khi hết nhịp.
        if ((spec.BarFromPulses || spec.PulseTimerStep > 0) && spec.PulseEffectIndex >= 0 && spec.PulseEffectIndex < skill.Effects.Count)
        {
            double duration = skill.Effects[spec.PulseEffectIndex].DurationSecondsFor(caster);
            if (duration > 0) return duration;
            if (spec.PulseTimerStep > 0 && spec.BarSeconds <= 0) return spec.ChannelSeconds;
        }
        return spec.BarSeconds;
    }
}
