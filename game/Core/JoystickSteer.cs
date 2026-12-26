namespace VLKT.Core;

/// <summary>
/// Đổi hướng gạt joystick thành một đích đi gần nhân vật. Đích luôn nằm trên đoạn đường trống, nên nhân vật
/// không tự tìm đường vòng ra sau tường; gạt chéo vào tường thì trượt dọc theo tường.
/// </summary>
public static class JoystickSteer
{
    /// <summary>Khoảng cách đích phía trước: đủ xa để đi liền mạch giữa hai lệnh (10 lệnh/giây).</summary>
    public const double ReachMeters = 4.0;
    /// <summary>Đường thẳng còn trống chừng này là đi thẳng, không cần lách.</summary>
    public const double ClearMeters = 1.0;
    /// <summary>Đích gần hơn chừng này thì coi như bị chặn hẳn.</summary>
    public const double MinMeters = 0.3;
    private static readonly double[] SlideDegrees = { 25, -25, 45, -45, 65, -65 };

    /// <summary>Đích đi theo hướng (dirX, dirZ), null khi hướng rỗng hoặc bị chặn.</summary>
    public static (double x, double z)? Goal(PathingMap? map, double x, double z, double dirX, double dirZ)
    {
        double len = double.Hypot(dirX, dirZ);
        if (len < 1e-6) return null;
        dirX /= len; dirZ /= len;
        if (map == null) return (x + dirX * ReachMeters, z + dirZ * ReachMeters);

        var best = map.ClampDash(x, z, x + dirX * ReachMeters, z + dirZ * ReachMeters, ReachMeters);
        double bestScore = double.Hypot(best.x - x, best.z - z);
        if (bestScore >= ClearMeters) return best;
        foreach (double deg in SlideDegrees)
        {
            double a = deg * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            double dx = dirX * cos - dirZ * sin, dz = dirX * sin + dirZ * cos;
            var g = map.ClampDash(x, z, x + dx * ReachMeters, z + dz * ReachMeters, ReachMeters);
            // Chỉ tính phần tiến theo hướng đang gạt, để ưu tiên lách ít nhất.
            double score = double.Hypot(g.x - x, g.z - z) * cos;
            if (score > bestScore + 1e-6) { bestScore = score; best = g; }
        }
        return double.Hypot(best.x - x, best.z - z) < MinMeters ? null : best;
    }
}

/// <summary>Chia các ô kỹ năng thành trang 5 ô cho giao diện cảm ứng.</summary>
public static class TouchSkillPages
{
    public const int PerPage = 5;
    /// <summary>Thứ tự ô khi lật trang. Ô C (Khinh Công) có nút riêng nên không nằm trong trang.</summary>
    public static readonly string[] Order = { "Q", "W", "E", "R", "D", "F", "Z", "X", "T", "G", "S" };

    /// <summary>Các trang chỉ gồm ô đang có chiêu; luôn có ít nhất một trang.</summary>
    public static List<string[]> Build(Func<string, bool> hasSkill)
    {
        var pages = Order.Where(hasSkill).Chunk(PerPage).ToList();
        if (pages.Count == 0) pages.Add(Array.Empty<string>());
        return pages;
    }
}
