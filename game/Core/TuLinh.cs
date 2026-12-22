using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>Cây Tứ Linh của một người chơi (JASS z18/mU91/cnbo). Toạ độ Godot.</summary>
public sealed class TuLinhTree
{
    public double X { get; set; }
    public double Z { get; set; }
    /// <summary>At: giây còn lại (900 lúc trồng).</summary>
    public double Remaining { get; set; } = TuLinhRules.LifetimeSeconds;
    /// <summary>AU: số lần tưới 0..5.</summary>
    public int Growth { get; set; }
    /// <summary>Ak: đếm 60s để nhắc thời gian còn lại.</summary>
    public double NoticeTimer { get; set; } = 60;
    /// <summary>Hồi chiêu Nuôi Dưỡng (YndM: 60s).</summary>
    public double NourishCooldown { get; set; }
    /// <summary>AY: đếm 15s, chế độ tự động ra lệnh "taunt" (YndM) cho cây.</summary>
    public double AutoTimer { get; set; } = TuLinhRules.AutoIntervalSeconds;
}

/// <summary>Kết quả thu hoạch (cnbo khi AU đạt 5).</summary>
public readonly record struct TuLinhHarvest(long Bac, long Exp, long ChanKhi, int FruitItem, int ExtraItem, int HoatBat);

/// <summary>
/// Trồng Cây Tứ Linh: dùng Hạt Giống ($88) trong thành thị (rect Lp/Lf/in) trồng một cây sống 900s; mỗi lần nuôi dưỡng tốn
/// 1 Tiên Lộ ($8D), đủ 5 lần thì thu hoạch. Quả Tứ Linh ($89..$8C) dùng ra bạc/vật phẩm/Thiên Thạch; đủ 4 quả đổi Tiên Linh Quả ($87).
/// </summary>
public static class TuLinhRules
{
    public const double LifetimeSeconds = 900; // $384
    /// <summary>YndM Nuôi Dưỡng (ANcl): hồi chiêu 60s.</summary>
    public const double NourishCooldownSeconds = 60;
    /// <summary>mU91: mỗi 15 nhịp 1s, nếu bật tự động (Ah) thì cây tự thi triển YndM.</summary>
    public const double AutoIntervalSeconds = 15;
    public const int MaxGrowth = 5;
    public const int Seed = 136, TienLo = 141, TienLinhQua = 135;
    public const int ThanhLongQua = 137, HoaPhuongHoa = 138, BachHoDiep = 139, HuyenVuCan = 140;
    public const int DaiNhanSam = 152, LinhLucHoan = 191, ButMuc = 453;

    /// <summary>Lp, Lf, in (toạ độ WC3): VeO nới mỗi cạnh 32.</summary>
    public static readonly (double minX, double minY, double maxX, double maxY)[] CityRects =
    {
        (-24928, -25408, -18112, -18592),
        (17792, 3840, 23616, 7616),
        (3424, 2176, 9568, 5856),
    };

    public static bool InCity(double wc3X, double wc3Y)
    {
        foreach (var r in CityRects)
            if (wc3X > r.minX - 32 && wc3X < r.maxX + 32 && wc3Y > r.minY - 32 && wc3Y < r.maxY + 32) return true;
        return false;
    }

    /// <summary>z1V($88): trả lỗi hoặc null nếu trồng được.</summary>
    public static string? CanPlant(TuLinhTree? existing, double wc3X, double wc3Y)
    {
        if (!InCity(wc3X, wc3Y)) return "Cây Tứ Linh chỉ có thể trồng ở các thành thị!";
        if (existing != null) return "Trong mỗi khoảng thời gian chỉ có thể trồng 1 cây Tứ Linh!";
        return null;
    }

    /// <summary>mU91 mỗi giây: trả thông báo nhắc (mỗi 60s) và cây có chết không.</summary>
    public static (string? notice, bool died) Tick(TuLinhTree t, double dt)
    {
        string? notice = null;
        t.NoticeTimer -= dt;
        if (t.NoticeTimer <= 0)
        {
            t.NoticeTimer += 60;
            notice = $"Thời gian tồn tại Cây Tứ Linh còn lại {(int)Math.Ceiling(t.Remaining)} giây! [Tưới: {t.Growth}/5]";
        }
        t.Remaining -= dt;
        t.NourishCooldown = Math.Max(0, t.NourishCooldown - dt);
        return (notice, t.Remaining <= 0);
    }

    /// <summary>
    /// mU91 + Ah (tự động trồng cây Tứ Linh, thiết lập ô 8): mỗi 15s ra lệnh YndM; nếu kỹ năng đã hồi thì thi triển
    /// (vào hồi chiêu 60s) và trả true để người gọi trừ 1 Tiên Lộ rồi Nourish (cnbo: không có Tiên Lộ thì không gì xảy ra).
    /// </summary>
    public static bool AutoTick(TuLinhTree t, bool auto, double dt)
    {
        t.AutoTimer -= dt;
        if (t.AutoTimer > 0) return false;
        t.AutoTimer += AutoIntervalSeconds;
        if (!auto || t.NourishCooldown > 0) return false;
        t.NourishCooldown = NourishCooldownSeconds;
        return true;
    }

    /// <summary>cnbo sau khi đã trừ 1 Tiên Lộ: +1 độ phát triển; đủ 5 thì thu hoạch.</summary>
    public static TuLinhHarvest? Nourish(TuLinhTree t, int chuyenSinh, Random rng)
    {
        t.Growth++;
        if (t.Growth < MaxGrowth) return null;
        long bac = rng.Next(5, 11) * (long)RepeatableQuestConst.Fh;
        long exp = 15L * RepeatableQuestConst.FZ;
        long chanKhi = 2L * RepeatableQuestConst.Fh + chuyenSinh * 800L;
        int fruit = rng.Next(ThanhLongQua, HuyenVuCan + 1);
        return new TuLinhHarvest(bac, exp, chanKhi, fruit, ButMuc, HoatBatRules.TuLinh);
    }

    /// <summary>Scale của cây (.2 + .2 × AU).</summary>
    public static double Scale(int growth) => .2 + .2 * growth;

    /// <summary>Thiên Thạch nhận khi dùng Huyền Vũ Căn: GetRandomInt(3, 5 + CF).</summary>
    public static int HuyenVuCanStones(int chuyenSinh, Random rng) => rng.Next(3, 5 + chuyenSinh + 1);

    /// <summary>Bạc khi dùng Thanh Long Quả: (7 + CF) × Fh.</summary>
    public static long ThanhLongQuaBac(int chuyenSinh) => (7L + chuyenSinh) * RepeatableQuestConst.Fh;
}
