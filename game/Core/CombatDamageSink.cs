using System;

namespace VLKT.Core;

/// <summary>
/// Cổng sát thương duy nhất phía host: trừ máu, ghi người gây, phát sự kiện chết.
/// Mọi nguồn (đòn tức thì, đợt trễ, bẫy, triệu hồi, độc tick) đều đi qua đây.
/// </summary>
public sealed class CombatDamageSink
{
    /// <summary>killer có thể null (nguồn không xác định); skillId có thể rỗng cho độc/đòn thường.</summary>
    public event Action<CombatEntity?, CombatEntity, string>? OnKilled;
    public event Action<CombatEntity?, CombatEntity, double, string>? OnDamaged;

    /// <summary>Tra entity theo id (độc tick chỉ lưu id nguồn).</summary>
    public Func<string, CombatEntity?>? ResolveEntity { get; set; }

    /// <summary>Số ngẫu nhiên [0,1) của thế giới chiến đấu, dùng cho các lần lăn trong nhịp buff.</summary>
    public Func<double>? Roll { get; set; }

    /// <summary>Hệ số theo nguồn cho nhịp độc (zF3 của Cương Thi lên mục tiêu Dẫn Hồn).</summary>
    public Func<CombatEntity?, CombatEntity, string, double>? DotMult { get; set; }

    /// <summary>Nhịp buff cần tới thế giới (thú cưng, hào quang quanh người mang).</summary>
    public Action<CombatEntity, BuffInstance>? OnBuffTick { get; set; }

    /// <summary>Trừ máu; trả về true nếu nạn nhân chết ở lần này. Chủ triệu hồi được tính là người gây.</summary>
    public bool Apply(CombatEntity? source, CombatEntity victim, double amount, string skillId)
    {
        if (!victim.IsAlive || victim.Invulnerable || amount <= 0) return false; // SetUnitInvulnerable chặn mọi sát thương
        var credited = ResolveCredit(source);
        if (credited is { OneHitKill: true } && !victim.IsPlayer && !victim.IsStaticDummy)
            amount = Math.Max(amount, victim.CurrentHp);
        victim.CurrentHp = Math.Max(0, victim.CurrentHp - amount);
        OnDamaged?.Invoke(credited, victim, amount, skillId);
        ReflectDealtDamage(source, victim, skillId);
        if (victim.IsAlive) return false;
        OnKilled?.Invoke(credited, victim, skillId);
        return true;
    }

    /// <summary>
    /// Thi Cổ (S6H trong hàm sát thương chung): người mang buff DealtDamageReflectFlat gây sát thương thì tự nhận lại
    /// tổng giá trị đó, nhân eKg3 = 0,6 khi bên bị đánh là nhân vật. Bản thân đòn phản không phản tiếp (Dsw).
    /// </summary>
    private void ReflectDealtDamage(CombatEntity? source, CombatEntity victim, string skillId)
    {
        if (source == null || skillId == "reflect" || !source.IsAlive || ReferenceEquals(source, victim)) return;
        double flat = 0;
        foreach (var b in source.Buffs.ActiveBuffs) flat += b.Def.DealtDamageReflectFlat;
        if (flat <= 0 || source.Invulnerable) return;
        if (victim.IsPlayer) flat *= ReflectHeroFactor;
        foreach (var b in source.Buffs.ActiveBuffs)
            if (b.Def.DealtDamageReflectFlat > 0) { source.NoteBuffProc(b, BuffProcKind.Reflect, victim.Id); break; }
        Apply(victim, source, flat, "reflect");
    }

    /// <summary>eKg3 của map gốc.</summary>
    public const double ReflectHeroFactor = 0.6;

    /// <summary>Nhịp độc: map gốc gây bằng VrK nên cũng qua bước hóa giải của bộ xử lý sát thương (Tục Mệnh Quyết XfsF, Ab...).</summary>
    public bool ApplyDotTick(string sourceId, CombatEntity victim, double amount, string buffId)
    {
        var source = string.IsNullOrEmpty(sourceId) ? null : ResolveEntity?.Invoke(sourceId);
        if (DotMult != null) amount *= DotMult(source, victim, buffId);
        if (Roll != null) amount = DamageNegateRules.Apply(victim, amount, Roll);
        if (amount <= 0) return false;
        return Apply(source, victim, amount, buffId);
    }

    private CombatEntity? ResolveCredit(CombatEntity? source)
    {
        if (source is { IsSummon: true } && !string.IsNullOrEmpty(source.OwnerId))
            return ResolveEntity?.Invoke(source.OwnerId) ?? source;
        return source;
    }
}
