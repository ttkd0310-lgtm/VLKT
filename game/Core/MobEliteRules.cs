using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Quái Tinh Anh theo map gốc (zzl, gọi từ tC09 khi quái hồi sinh):
/// - Tên đổi thành qF + "[ Tinh Anh ] " + tên cũ, với qF = "|cff0078d7" (chữ xanh lam).
/// - Công ×1,6, giáp ×2, máu ×4.
/// - Nhận ability 'Dl9M' Boss_Tinh_Anh: Endurance Aura (AOae), bán kính 900wc3, +30% tốc chạy và +30% tốc đánh
///   cho chính nó và quái đồng minh xung quanh (buff B026).
/// Ở bản này mọi quái mang tiền tố "[ Tinh Anh ]" (tC09) hoặc "★" (sự kiện Tinh Anh ngẫu nhiên) đều được coi là Tinh Anh.
/// </summary>
public static class MobEliteRules
{
    public const string AuraBuffId = "tinh_anh_hao_quang";
    public const double AuraRadius = 900.0 / 64.0;
    public const double AuraMoveSpeedPct = 0.3, AuraAttackSpeedPct = 0.3;

    /// <summary>Màu tên Tinh Anh của map gốc (qF = |cff0078d7).</summary>
    public const string JassNameColorHex = "0078d7";

    /// <summary>Client chỉ nhận tên quái qua snapshot nên nhận diện Tinh Anh theo tiền tố tên.</summary>
    public static bool IsEliteName(string? name)
        => !string.IsNullOrEmpty(name)
           && (name.StartsWith("★", StringComparison.Ordinal) || name.Contains("[ Tinh Anh ]", StringComparison.Ordinal));

    /// <summary>Hào quang: cập nhật buff cho quái (kể cả chính nó) trong bán kính của các Tinh Anh còn sống.</summary>
    public static void ApplyAura(IReadOnlyList<CombatEntity> list)
    {
        List<CombatEntity>? elites = null;
        foreach (var e in list)
            if (e.IsElite && e.IsAlive && !e.IsPlayer) (elites ??= new()).Add(e);
        foreach (var e in list)
        {
            if (e.IsPlayer || !e.IsAlive) continue;
            bool inAura = false;
            if (elites != null)
                foreach (var el in elites)
                    if (el.Team == e.Team && double.Hypot(el.X - e.X, el.Z - e.Z) <= AuraRadius) { inAura = true; break; }
            bool has = false;
            var buffs = e.Buffs.ActiveBuffs;
            for (int i = 0; i < buffs.Count && !has; i++) has = buffs[i].Def.Id == AuraBuffId;
            if (inAura && !has) e.Buffs.Apply(Aura, e.Id);
            else if (!inAura && has) e.Buffs.Remove(AuraBuffId);
        }
    }

    public static readonly BuffDefinition Aura = new()
    {
        Id = AuraBuffId, Name = "Hào Quang Tinh Anh", Dispellable = false, Duration = 1e9,
        Modifiers = new List<StatModifier>
        {
            new(AuraBuffId, StatKey.TocChayPct, AuraMoveSpeedPct),
            new(AuraBuffId, StatKey.TocDanhPct, AuraAttackSpeedPct)
        }
    };
}
