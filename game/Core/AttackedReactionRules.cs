using System;

namespace VLKT.Core;

/// <summary>
/// Phản ứng khi một thực thể bị đánh thường (sự kiện "bị công kích" của map gốc).
/// Buff có AttackerStunChance (vd. Huyền Phong Triền Ý) có thể làm choáng kẻ đánh; Thủ Lĩnh miễn khống chế.
/// </summary>
public static class AttackedReactionRules
{
    /// <summary>Gọi khi attacker vung đòn đánh thường vào victim (kể cả khi bị né). Trả về buff choáng đã gắn, hoặc null.</summary>
    public static BuffDefinition? OnAttacked(CombatEntity attacker, CombatEntity victim, Random rng)
    {
        if (!attacker.IsAlive || !victim.IsAlive || ReferenceEquals(attacker, victim)) return null;
        // EVENT_PLAYER_UNIT_ATTACKED của bên bị đánh (vd. Khí Hóa Du Long gg0z/usea).
        ReactiveBuffRules.OnAttacked(victim, rng);
        // 1. Phản ứng tăng Nộ Khí của bên bị đánh (vd. Kim Lô Hộ Thể 30% +1 Nộ Khí, kể cả khi bị boss đánh).
        foreach (var b in victim.Buffs.ActiveBuffs)
        {
            var d = b.Def;
            if (d.AttackedNoKhiChance > 0 && d.AttackedNoKhiGain != 0 && rng.NextDouble() < d.AttackedNoKhiChance)
                victim.AddNoKhi(d.AttackedNoKhiGain);
        }
        // Bị động hồi Nộ Khí khi bị đánh (vd. TLVT ofq32: Sne > 0, 6+2L%).
        if (victim.SkillCatalog != null)
        {
            foreach (var (sid, lv) in victim.SkillLevels)
            {
                if (lv <= 0 || !victim.SkillCatalog.TryGetValue(sid, out var baseSk) || baseSk.AttackedNoKhi == null) continue;
                // Mật tịch (TLVT ofq32: +qo ô 6 vào tỉ lệ) đi qua MatTichSkillMods như các bị động khác.
                var an = MatTichSkillMods.Apply(baseSk, victim, () => rng.NextDouble() * 100).AttackedNoKhi!;
                if (an.RequireNonZero && victim.NoKhi <= 0) continue;
                if (victim.NoKhi >= victim.MaxNoKhi) continue;
                if (rng.NextDouble() * 100.0 <= an.ChanceBase + an.ChancePerLevel * lv) victim.AddNoKhi(an.Gain);
            }
        }
        if (attacker.IsBoss) return null;
        // 2. Phản ứng choáng ngược kẻ đánh thường (vd. Huyền Phong Triền Ý).
        foreach (var b in victim.Buffs.ActiveBuffs)
        {
            var d = b.Def;
            if (d.AttackerStunChance <= 0 || d.AttackerStunSeconds <= 0) continue;
            if (rng.NextDouble() >= d.AttackerStunChance) continue;
            bool root = d.AttackerControlKind == ControlStatus.Root;
            var stun = new BuffDefinition
            {
                Id = (root ? "root_" : "stun_") + d.Id, Name = root ? "Tê liệt" : "Choáng", IsDebuff = true,
                Duration = d.AttackerStunSeconds, Control = d.AttackerControlKind, ControlRatePct = d.AttackerControlRatePct
            };
            // Đi qua kháng khống chế như zzQ / zz5 của map gốc.
            var resolved = ControlResistRules.Resolve(attacker, stun, rng);
            if (resolved == null) return null;
            attacker.Buffs.Apply(resolved, victim.Id);
            if (resolved.Control != ControlStatus.None) victim.NoteBuffProc(b, BuffProcKind.AttackerControlled, attacker.Id);
            return resolved;
        }
        return null;
    }
}
