using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>Một bàn tiệc bang hội đang mở (JASS z1B/ywtc7). Toạ độ WC3.</summary>
public sealed class YenTiecFeast
{
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>S2G: số lượt 10s còn lại (30 lúc mở).</summary>
    public int TicksLeft { get; set; } = YenTiecRules.Ticks;
    public double TickTimer { get; set; } = YenTiecRules.TickSeconds;
    /// <summary>S2u[1..5]: món đã dâng.</summary>
    public bool[] Dishes { get; } = new bool[6];
    /// <summary>S2N: số món đã dâng.</summary>
    public int DishCount { get; set; }
    /// <summary>Szl: 0.3 khi dùng Thiên Đao Tửu.</summary>
    public double Bonus { get; set; }
}

public readonly record struct YenTiecTickReward(long Exp, long ChanKhi, int CongHien);
public readonly record struct YenTiecEndReward(int HoatBat, bool Seed, int GuildTokens, bool DieuGiay);

/// <summary>
/// Yến Tiệc Bang Hội (JASS es51/z1O/z1B/ywtc7/z1n/z1o). Túi Dụng Cụ (cD 1..8): 1 Bộ Nấu Bếp, 2 Bàn Tiệc, 3 Bộ Đồ Ăn,
/// 4..8 năm món ăn; vật phẩm $B6..$BD dùng thì cộng vào túi. Thiết lập tốn 1 mỗi loại 1..3, bàn tiệc mở 300s (30 × 10s),
/// người chủ đứng trong 1500 nhận thưởng mỗi 10s; dâng tối đa 5 món, kết thúc nhận 2^(món−1) Lệnh Bài Bang Hội.
/// </summary>
public static class YenTiecRules
{
    public const int Ticks = 30;
    public const double TickSeconds = 10;
    public const double Range = 1500;              // $5DC
    public const int FirstToolItem = 182;          // $B6 → túi 1
    public const int LastToolItem = 189;           // $BD → túi 8
    public const int KimNgocDiep = 190, TuChanYeuQuyet = 193, HatGiongTuLinh = 136, DieuGiay = 455, ThienDaoTuu = 215;
    public const double ChefPeriodSeconds = 1045;  // Vvf($415, es51)
    public const double ChefLifetimeSeconds = 600; // z1m(..., $258)
    public static readonly (double minX, double minY, double maxX, double maxY) La = (-22272, -28352, -21952, -28032);
    public static readonly string[] DishNames = { "", "Minh Mạng Chi Tửu", "Lợn Cắp Nách", "Bò Kobe", "Thịt Nguội", "Dê Bảy Nở" };

    public static (double x, double y) LaCenter => ((La.minX + La.maxX) / 2, (La.minY + La.maxY) / 2);

    /// <summary>z1B: bàn tiệc của người chơi lk (1..6) đặt quanh tâm La, bán kính 300, góc 60·lk.</summary>
    public static (double x, double y) TablePosition(int playerIndex)
    {
        var (cx, cy) = LaCenter;
        double a = 60 * playerIndex * Math.PI / 180;
        return (cx + 300 * Math.Cos(a), cy + 300 * Math.Sin(a));
    }

    /// <summary>z1O: thiếu đồ thì trả lỗi; đủ thì trừ túi 1..3.</summary>
    public static string? TrySetup(Dictionary<int, int> bag, bool hasFeast)
    {
        if (hasFeast) return "Yến tiệc vẫn đang được mở!";
        for (int i = 1; i <= 3; i++)
            if (bag.GetValueOrDefault(i) <= 0)
                return "Cần Bàn Tiệc, Bộ Nấu Bếp và Bộ Đồ Ăn trong Túi Dụng Cụ để thiết lập yến tiệc bang hội!";
        for (int i = 1; i <= 3; i++) bag[i]--;
        return null;
    }

    /// <summary>ywtc7: thưởng một lượt khi người chủ ở trong 1500.</summary>
    public static YenTiecTickReward TickReward(YenTiecFeast f, int chuyenSinh, double expBonusPct)
    {
        double ov = 1 + f.Bonus;
        long exp = (long)((15 + 2 * f.DishCount) * RepeatableQuestConst.Fh * ov * (1 + expBonusPct));
        long ck = (long)((200 + 300 * chuyenSinh) * ov);
        int ch = (int)(10 * (1 + chuyenSinh) * ov);
        return new(exp, ck, ch);
    }

    /// <summary>ywtc7 khi S2G về 0.</summary>
    public static YenTiecEndReward EndReward(YenTiecFeast f, Random rng) =>
        new(HoatBatRules.YenTiec, rng.NextDouble() * 100 <= 30, f.DishCount > 0 ? 1 << (f.DishCount - 1) : 0, rng.Next(0, 101) <= 30);

    /// <summary>z1n: dâng món đầu tiên chưa dâng mà có trong túi (4..8) hoặc hành trang (takeItem($B9..$BD)).</summary>
    public static string Offer(YenTiecFeast f, Dictionary<int, int> bag, Func<int, bool> takeItem)
    {
        if (f.DishCount >= 5) return "Bạn đã dâng đủ 5 món ăn lên bàn tiệc!";
        for (int d = 1; d <= 5; d++)
        {
            if (f.Dishes[d]) continue;
            bool ok;
            if (bag.GetValueOrDefault(d + 3) > 0) { bag[d + 3]--; ok = true; }
            else ok = takeItem(FirstToolItem + 2 + d); // $B9..$BD
            if (!ok) continue;
            f.Dishes[d] = true;
            f.DishCount++;
            return $"Bạn đã dâng lên {DishNames[d]}, số món ăn đã dâng: {f.DishCount}";
        }
        return $"Số món ăn đã dâng: {f.DishCount}";
    }

    /// <summary>z1o: đổi Lệnh Bài Bang Hội (1 sơ cấp, 2 cao cấp, 3 Tu Chân Yếu Quyết: gốc 3 lệnh bài, giảm nửa còn 2).</summary>
    public static (int cost, bool needsKimNgocDiep, int firstItem, int lastItem) Exchange(int kind) => kind switch
    {
        1 => (10, true, 105, 111),
        2 => (40, true, 112, 118),
        _ => (2, false, TuChanYeuQuyet, TuChanYeuQuyet),
    };
}
