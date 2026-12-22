using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>
/// Màu thanh debuff trên đầu theo đúng cảm giác của hiệu ứng: độc xanh lục, băng/làm chậm xanh băng, thiêu đốt cam lửa,
/// choáng vàng, tê liệt/trói chân nâu đất, phong bế xám bạc, hỗn loạn hồng tím, thọ thương đỏ máu, suy yếu tím sẫm.
/// Thứ tự ưu tiên: loại khống chế → từ khóa trong tên → loại sát thương theo nhịp → suy yếu chỉ số.
/// </summary>
public static class DebuffOverheadColors
{
    public static readonly Color Poison = new(0.42f, 0.86f, 0.22f);
    public static readonly Color Ice = new(0.45f, 0.82f, 1.00f);
    public static readonly Color Fire = new(1.00f, 0.45f, 0.12f);
    public static readonly Color Lightning = new(0.62f, 0.62f, 1.00f);
    public static readonly Color Stun = new(1.00f, 0.86f, 0.20f);
    public static readonly Color Root = new(0.72f, 0.52f, 0.28f);
    public static readonly Color Seal = new(0.78f, 0.80f, 0.86f);
    public static readonly Color Confuse = new(0.95f, 0.38f, 0.85f);
    public static readonly Color Knock = new(0.90f, 0.60f, 0.30f);
    public static readonly Color Bleed = new(0.88f, 0.14f, 0.16f);
    public static readonly Color Internal = new(0.66f, 0.36f, 0.95f);
    public static readonly Color Weaken = new(0.60f, 0.30f, 0.58f);

    public static Color For(BuffDefinition def)
    {
        var c = def.Control;
        if ((c & ControlStatus.Stun) != 0) return Stun;
        if ((c & ControlStatus.Confuse) != 0) return Confuse;
        if ((c & ControlStatus.Seal) != 0) return Seal;
        if ((c & ControlStatus.Root) != 0) return Root;
        if ((c & (ControlStatus.Knockdown | ControlStatus.Knockback)) != 0) return Knock;
        if ((c & ControlStatus.Wounded) != 0) return Bleed;

        var n = def.Name.Normalize().ToLowerInvariant().Split(Separators, System.StringSplitOptions.RemoveEmptyEntries);
        if (Has(n, "độc", "cổ", "xà")) return Poison;
        if (Has(n, "thiêu", "hỏa", "viêm", "lửa", "nhiệt")) return Fire;
        if (Has(n, "băng", "hàn", "sương", "tuyết")) return Ice;
        if (Has(n, "lôi", "sét", "điện")) return Lightning;
        if ((c & ControlStatus.Slow) != 0 || Has(n, "chậm")) return Ice;

        if (def.TickDamage > 0)
            return def.TickDamageKind switch
            {
                DamageKind.Poison => Poison,
                DamageKind.Internal => Internal,
                _ => Bleed,
            };
        return Weaken;
    }

    private static readonly char[] Separators = { ' ', ':', '(', ')', '+', ',', '-', '/' };

    /// <summary>Khớp nguyên từ (để "cổ" không dính "Cổn Lôi").</summary>
    private static bool Has(string[] words, params string[] keys)
    {
        foreach (var w in words)
            foreach (var k in keys)
                if (w == k) return true;
        return false;
    }
}
