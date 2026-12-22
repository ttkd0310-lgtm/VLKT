using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>Khống chế kèm đòn đánh thường của quái (map gốc hhhs: zz5 / zzT / zzh), lăn riêng mỗi đòn.</summary>
public sealed class MobAttackControlDef
{
    public ControlStatus Control { get; set; } = ControlStatus.None;
    public double RatePct { get; set; }
    public double Seconds { get; set; }
    /// <summary>Chỉ có từ bậc chuyển sinh này (Thái Hư: ability được gắn khi độ khó tăng).</summary>
    public int MinChuyenSinh { get; set; }
}

/// <summary>
/// Đòn đánh thường của một loại quái (mob-attacks.json, sinh bởi tools/extract/src/build-mob-attacks.mjs):
/// nhịp vung, đạn bay theo UnitWeapons / UnitFunc và hiệu ứng kèm đòn theo hàm JASS hhhs.
/// </summary>
public sealed class MobAttackDef
{
    public string UnitId { get; set; } = "";
    public double DamagePoint { get; set; } = BasicAttackSwing.DefaultDamagePoint;
    public double Backswing { get; set; } = BasicAttackSwing.DefaultBackswing;
    public double RangeBuffer { get; set; } = BasicAttackSwing.DefaultRangeBuffer;

    /// <summary>Tốc độ đạn (m/s); 0 = cận chiến, đòn trúng ngay ở damage point.</summary>
    public double MissileSpeed { get; set; }
    /// <summary>Tên model đạn của map gốc; rỗng = đạn không có hình.</summary>
    public string Missile { get; set; } = "";
    /// <summary>Độ cong đường đạn (Missilearc của WC3).</summary>
    public double MissileArc { get; set; }

    /// <summary>Độc mỗi nhịp 1 giây = hệ số × công nội (z0B); 0 = không độc.</summary>
    public double PoisonScale { get; set; }
    public int PoisonTicks { get; set; }
    /// <summary>Đòn nội công kèm theo = hệ số × công nội; 0 = không có.</summary>
    public double InternalScale { get; set; }
    public List<MobAttackControlDef> Controls { get; set; } = new();

    /// <summary>Quái thú: vết đánh là vuốt / răng thay cho binh khí (chỉ dùng để vẽ).</summary>
    public bool Claws { get; set; }

    public bool IsRanged => MissileSpeed > 0;
    /// <summary>Đòn vật lý và đòn nội công / độc là hai phần riêng (quái có CREEP_NOI_CONG).</summary>
    public bool SplitsInternal => PoisonScale > 0 || InternalScale > 0;
    public bool HasOnHitEffects => PoisonScale > 0 || Controls.Count > 0;
}

public static class MobAttackCatalog
{
    private static readonly ConcurrentDictionary<string, MobAttackDef> ByUnit = new();

    public static void Register(MobAttackDef def) => ByUnit[def.UnitId] = def;

    public static MobAttackDef? For(string unitId)
        => !string.IsNullOrEmpty(unitId) && ByUnit.TryGetValue(unitId, out var d) ? d : null;
}

/// <summary>Đạn đánh thường của quái đang bay: đuổi mục tiêu tới khi chạm, không trượt (đạn homing của WC3).</summary>
public sealed class MobMissileFlight
{
    private sealed class Missile
    {
        public required CombatEntity Target;
        public double X, Z;
    }

    /// <summary>Mục tiêu ở quá xa (đã dịch chuyển / đổi màn): map gốc không tính sát thương ngoài 4000 đơn vị.</summary>
    public const double MaxDistance = 4000.0 / 64;

    private readonly List<Missile> _missiles = new();

    public bool Any => _missiles.Count > 0;
    public void Clear() => _missiles.Clear();
    public void Launch(CombatEntity mob, CombatEntity target) => _missiles.Add(new Missile { Target = target, X = mob.X, Z = mob.Z });

    /// <summary>Bay một bước; trả về các mục tiêu bị chạm trong bước này.</summary>
    public IReadOnlyList<CombatEntity> Advance(CombatEntity mob, double speed, double dt, Func<CombatEntity, bool> stillPresent)
    {
        if (_missiles.Count == 0) return Array.Empty<CombatEntity>();
        var landed = new List<CombatEntity>();
        for (int i = _missiles.Count - 1; i >= 0; i--)
        {
            var m = _missiles[i];
            double dx = m.Target.X - m.X, dz = m.Target.Z - m.Z, dist = double.Hypot(dx, dz);
            if (!m.Target.IsAlive || !stillPresent(m.Target)
                || double.Hypot(m.Target.X - mob.X, m.Target.Z - mob.Z) > MaxDistance) { _missiles.RemoveAt(i); continue; }
            double step = speed * dt;
            if (dist <= step + 1e-9) { _missiles.RemoveAt(i); landed.Add(m.Target); continue; }
            m.X += dx / dist * step;
            m.Z += dz / dist * step;
        }
        return landed;
    }
}
