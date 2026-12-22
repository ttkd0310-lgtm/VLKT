using System;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Kháng khống chế theo khuôn chung của các hàm zz? trong JASS (zzQ choáng, zzj điểm huyệt, zz5 tê liệt,
/// zzT chậm, zzh thọ thương, zzs hỗn loạn):
/// - Miễn: mục tiêu là boss; đang dính đúng loại đó (không làm mới); random(0,100) &lt; fT; riêng chậm MW, điểm huyệt aW, hỗn loạn WH.
/// - Thời gian: giây×10 / (1 + giảm riêng + OH), lấy phần nguyên theo 0,1s, kẹp 0,1–10s (choáng, tê liệt, chậm)
///   hoặc 0,1–5s (điểm huyệt, thọ thương). Hỗn loạn: giây / (1 + wB + OH), không kẹp,
///   rồi làm tròn xuống theo nhịp 0,3s của zze (tối thiểu một nhịp).
/// - Tỉ lệ: tỉ lệ / (1 + Xz + giảm tỉ lệ riêng), lăn random(0,100).
/// Đẩy lùi và đánh ngã không đi qua các hàm này nên giữ nguyên.
/// </summary>
public static class ControlResistRules
{
    /// <summary>Hậu tố Id của bản buff đã bỏ phần khống chế.</summary>
    public const string NoControlSuffix = "~nocontrol";

    private const ControlStatus Resisted =
        ControlStatus.Stun | ControlStatus.Seal | ControlStatus.Root | ControlStatus.Slow | ControlStatus.Wounded | ControlStatus.Confuse;

    /// <summary>Loại khống chế chính của buff theo thứ tự ưu tiên; None nếu buff không chịu luật kháng.</summary>
    public static ControlStatus PrimaryKind(BuffDefinition def)
    {
        if (!def.IsDebuff) return ControlStatus.None;
        foreach (var k in new[] { ControlStatus.Stun, ControlStatus.Seal, ControlStatus.Root, ControlStatus.Slow, ControlStatus.Wounded, ControlStatus.Confuse })
            if ((def.Control & k) != 0) return k;
        return ControlStatus.None;
    }

    /// <summary>
    /// Trả về buff sau kháng (thời gian đã đổi), bản đã bỏ khống chế, hoặc null nếu không còn gì để gắn.
    /// Buff không mang khống chế thuộc nhóm trên được trả nguyên.
    /// </summary>
    public static BuffDefinition? Resolve(CombatEntity victim, BuffDefinition def, Random rng)
    {
        var kind = PrimaryKind(def);
        if (kind == ControlStatus.None || (def.Control & Resisted) == 0) return def;
        if (victim.IsBoss) return WithoutControl(def);
        if (victim.IsChanneling && victim.Buffs.ActiveBuffs.Any(b => b.Def.ControlImmuneWhileChanneling))
            return WithoutControl(def);
        if (victim.Buffs.ActiveBuffs.Any(b => (b.Def.ImmuneControls & kind) != 0))
            return WithoutControl(def);
        if (victim.Buffs.ActiveBuffs.Any(b => b.Def.IsDebuff && (b.Def.Control & kind) != 0))
        {
            // Không làm mới: cùng Id thì bỏ hẳn (Apply sẽ kéo dài cả phần khống chế đang chạy).
            if (victim.Buffs.ActiveBuffs.Any(b => b.Def.Id == def.Id)) return null;
            return WithoutControl(def);
        }

        var st = victim.GetEffectiveStats();
        if (rng.NextDouble() * 100 < st.ControlImmunePct) return WithoutControl(def);
        double ownImmune = kind switch
        {
            ControlStatus.Slow => st.SlowImmunePct,
            ControlStatus.Seal => st.SealImmunePct,
            ControlStatus.Confuse => st.ConfuseImmunePct,
            _ => 0
        };
        if (ownImmune > 0 && rng.NextDouble() * 100 < ownImmune) return WithoutControl(def);
        foreach (var nb in victim.Buffs.ActiveBuffs)
            if ((nb.Def.NegateControls & kind) != 0 && nb.Def.NegateControlsChancePct > 0 && rng.NextDouble() * 100 <= nb.Def.NegateControlsChancePct)
            {
                victim.NoteBuffProc(nb, BuffProcKind.ControlNegated);
                return WithoutControl(def);
            }

        double rate = def.ControlRatePct / (1 + st.ControlRateReducePct + RateReduce(st, kind));
        if (rng.NextDouble() * 100 >= rate) return WithoutControl(def);
        // Yêu Cổ (zzU): khống chế đã qua lần lăn thì bị cổ cắn mất, trừ một lần; hết lần thì gỡ buff.
        if (victim.Buffs.ActiveBuffs.FirstOrDefault(b => b.Charges > 0) is { } guard)
        {
            guard.Charges--;
            victim.NoteBuffProc(guard, BuffProcKind.ControlNegated);
            if (guard.Charges == 0) victim.Buffs.Remove(guard.Def.Id);
            return WithoutControl(def);
        }

        double seconds = Duration(def.Duration, kind, st);
        if (Math.Abs(seconds - def.Duration) < 1e-9) return def;
        var copy = def.CloneDefinition();
        copy.Duration = seconds;
        return copy;
    }

    /// <summary>
    /// Khống chế không vào: trong JASS sát thương / DoT của kỹ năng vẫn chạy riêng, chỉ phần khống chế bị bỏ.
    /// Buff chỉ có khống chế (kể cả chỉ số làm chậm tốc chạy) thì bỏ hẳn.
    /// </summary>
    private static BuffDefinition? WithoutControl(BuffDefinition def)
    {
        // zzT: Aslo gắn cả hai phần chậm bằng cùng một lệnh.
        bool slow = (def.Control & ControlStatus.Slow) != 0;
        var rest = def.Modifiers.Where(m => m.Stat is not (StatKey.TocChay or StatKey.TocChayPct)
            && !(slow && m.Stat == StatKey.TocDanhPct)).ToList();
        if (def.TickDamage <= 0 && def.TickHeal <= 0 && rest.Count == 0) return null;
        var copy = def.CloneDefinition();
        // Id riêng để lần sau khống chế vẫn vào được (không bị gộp vào bản đã bỏ khống chế).
        copy.Id = def.Id + NoControlSuffix;
        copy.Control = ControlStatus.None;
        copy.Modifiers = rest;
        return copy;
    }

    /// <summary>Thời gian thật sau giảm và kẹp (thuần, để test).</summary>
    public static double Duration(double seconds, ControlStatus kind, CombatStats st)
    {
        double div = 1 + DurationReduce(st, kind) + st.ControlDurationReducePct;
        if (kind == ControlStatus.Confuse) return ConfuseWander.QuantizedDuration(seconds / div);
        double tenths = seconds * 10 / div;
        double max = kind is ControlStatus.Seal or ControlStatus.Wounded ? 50 : 100;
        tenths = Math.Clamp(tenths, 1, max);
        return Math.Truncate(tenths) * 0.1;
    }

    private static double DurationReduce(CombatStats st, ControlStatus kind) => kind switch
    {
        ControlStatus.Stun => st.StunDurationReducePct,
        ControlStatus.Seal => st.SealDurationReducePct,
        ControlStatus.Root => st.RootDurationReducePct,
        ControlStatus.Slow => st.SlowDurationReducePct,
        ControlStatus.Wounded => st.WoundDurationReducePct,
        ControlStatus.Confuse => st.ConfuseDurationReducePct,
        _ => 0
    };

    private static double RateReduce(CombatStats st, ControlStatus kind) => kind switch
    {
        ControlStatus.Stun => st.StunRateReducePct,
        ControlStatus.Seal => st.SealRateReducePct,
        ControlStatus.Root => st.RootRateReducePct,
        ControlStatus.Slow => st.SlowRateReducePct,
        ControlStatus.Wounded => st.WoundRateReducePct,
        ControlStatus.Confuse => st.ConfuseRateReducePct,
        _ => 0
    };
}
