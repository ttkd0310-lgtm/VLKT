using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Lệnh tấn công-di chuyển kiểu WC3 (phím A rồi click đất): anh hùng đi tới điểm đã chọn,
/// trên đường hễ có quái địch trong tầm tự tìm mục tiêu thì đánh; giết xong đi tiếp tới điểm đó.
/// </summary>
public static class AttackMoveRules
{
    /// <summary>Tầm tự tìm mục tiêu (acquire) của mọi unit anh hùng H000..H00I trong map gốc: 600 đơn vị WC3.</summary>
    public const double HeroAcquireRangeWc3 = 600;

    public static double HeroAcquireRangeMeters => HeroAcquireRangeWc3 / PathingMap.Wc3PerGodotMeter;

    /// <summary>Tới cách điểm đích chừng này (m) thì coi như đã tới và kết thúc lệnh.</summary>
    public const double ArriveRadiusMeters = 1.0;

    /// <summary>
    /// Quái gần anh hùng nhất trong tầm tìm mục tiêu (tính tâm–tâm); bỏ qua quái chết và quái bất tử.
    /// Trả về id quái, hoặc null nếu không có.
    /// </summary>
    public static string? PickTarget(CombatEntity hero, IEnumerable<KeyValuePair<string, CombatEntity>> candidates, double acquireRange)
    {
        string? best = null;
        double bestSq = acquireRange * acquireRange;
        foreach (var (id, mob) in candidates)
        {
            if (!mob.IsAlive || mob.Invulnerable) continue;
            double dx = mob.X - hero.X, dz = mob.Z - hero.Z;
            double dSq = dx * dx + dz * dz;
            if (dSq > bestSq) continue;
            bestSq = dSq;
            best = id;
        }
        return best;
    }

    public static bool HasArrived(CombatEntity hero, double destX, double destZ)
    {
        double dx = destX - hero.X, dz = destZ - hero.Z;
        return dx * dx + dz * dz <= ArriveRadiusMeters * ArriveRadiusMeters;
    }
}
