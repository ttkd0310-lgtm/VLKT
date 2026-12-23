using System;

namespace VLKT.Core;

/// <summary>
/// Giờ và mưa chung của nội dung "Mở rộng" (tự thiết kế). Host giữ một số duy nhất: tổng số giờ trong game đã trôi qua;
/// giờ, ngày, đêm và mưa đều tính từ số đó nên máy nào cũng ra giống nhau.
/// </summary>
public static class WorldClock
{
    /// <summary>Một ngày trong game dài 12 phút thật, và phòng mở lúc 16 giờ 30: giữ như phần hình ảnh đã có.</summary>
    public const double DaySeconds = 720, StartHours = 16.5;
    public const double NightFrom = 19.5, NightTo = 5;
    /// <summary>Mưa mạnh từ mức này mới tính là đang mưa.</summary>
    public const double RainFrom = .3;

    /// <summary>Tinh Anh xuất hiện dồn dập gấp đôi về đêm (ban ngày 150 giây một con, tối đa 3 con).</summary>
    public const double EliteNightRate = 2;
    public const int EliteNightMax = 6;
    /// <summary>Mỗi lần hái thuốc dưới mưa được thêm chừng này.</summary>
    public const int RainHerbBonus = 1;

    public static double Advance(double hours, double seconds) => hours + seconds * 24 / DaySeconds;
    public static double Hour(double hours) => hours % 24;
    public static int Day(double hours) => (int)(hours / 24);
    public static bool IsNight(double hours) => Hour(hours) is >= NightFrom or < NightTo;
    public static bool IsRaining(double hours) => Shower(hours) >= RainFrom;

    /// <summary>
    /// Độ mạnh của mưa 0..1. Ngày đầu có mưa trưa nhẹ và mưa tối; các ngày sau đổi theo vòng 5 ngày để không hôm nào cũng như nhau.
    /// </summary>
    public static double Shower(double hours)
    {
        double h = Hour(hours);
        double evening = Window(h, 19.65, 20.05, 21.65, 22.25), noon = Window(h, 12.7, 13.15, 13.65, 14.1);
        return (Day(hours) % 5) switch
        {
            1 => evening,
            2 => 0,
            3 => Window(h, 9, 10, 15, 16),
            _ => evening + .58 * noon,
        };
    }

    private static double Window(double h, double a, double b, double c, double d) => Smooth(a, b, h) * (1 - Smooth(c, d, h));

    private static double Smooth(double from, double to, double x)
    {
        double t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static double EliteInterval(double hours, double daySeconds) => IsNight(hours) ? daySeconds / EliteNightRate : daySeconds;
    public static int EliteMax(double hours, int dayMax) => IsNight(hours) ? EliteNightMax : dayMax;
    public static int HerbBonus(double hours, string skillKey) => skillKey == "KjFc" && IsRaining(hours) ? RainHerbBonus : 0;

    /// <summary>Dòng chữ trên bản đồ nhỏ: giờ và ảnh hưởng đang có.</summary>
    public static string Describe(double hours)
    {
        double h = Hour(hours);
        string text = $"{(int)h:00}:{(int)(h % 1 * 60):00}";
        if (IsNight(hours)) text += $" · Đêm: Tinh Anh ×{EliteNightRate:0}";
        if (IsRaining(hours)) text += $" · Mưa: hái thuốc +{RainHerbBonus}";
        return text;
    }
}
