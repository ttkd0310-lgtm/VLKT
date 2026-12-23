using System;

namespace VLKT.Core;

/// <summary>
/// Xa Phu dịch chuyển — port JASS zbb. Mỗi ô "Di Chuyển Tới ..." trong -NPC_SHOP_STRING mang chỉ số đích F6:
/// 1..10 = khu môn phái bb[F6] (sA5j: Dp, Df, Da, Dr, DW, Du, Dv, HC, iW, gk — thứ tự bq: Thiếu Lâm, Dương Môn,
/// Nga My, Võ Đang, Đường Môn, Cái Bang, Ngũ Độc, Côn Lôn, Thúy Yên, Minh Giáo), 11 = Phượng Tường b0[1..3],
/// 12 = Biện Kinh bx[1..4], 13 = Đại Lý LW. Toạ độ là tâm rect WC3 đổi sang mét Godot (X/64, Z = -Y/64).
/// Bản gốc nhớ cổng thành đã lên xe (b9/bw) để lúc về đặt đúng cổng đó, chưa có thì chọn ngẫu nhiên.
/// Bản này miễn phí mọi chuyến (yêu cầu của người chơi), bản gốc thu 400 + 400×chuyển sinh bạc.
/// </summary>
public static class XaPhuTeleport
{
    public sealed record Destination(string Name, string ZoneId, (double X, double Z)[] Points, int GateGroup);

    public const int NoGates = 0, BienKinhGates = 1, PhuongTuongGates = 2;

    /// <summary>Khoảng cách tối đa (m) từ người chơi tới tâm cổng để coi là đang lên xe ở cổng đó (Xa Phu đứng cách rect ~7m).</summary>
    public const double GateRadius = 1600 / 64d;

    private static (double X, double Z) Rect(double minX, double minY, double maxX, double maxY)
        => ((minX + maxX) / 2 / 64d, -(minY + maxY) / 2 / 64d);

    private static readonly (double X, double Z)[] SectAreas =
    {
        Rect(-4800, -21120, -4320, -20672),  // 1 Dp  Thiếu Lâm
        Rect(11392, -27424, 11872, -26976),  // 2 Df  Dương Môn
        Rect(15552, -16064, 16032, -15616),  // 3 Da  Nga My
        Rect(544, -14080, 1024, -13632),     // 4 Dr  Võ Đang
        Rect(19200, -24512, 19680, -24064),  // 5 DW  Đường Môn
        Rect(25472, -30144, 25952, -29696),  // 6 Du  Cái Bang
        Rect(20544, -9376, 21024, -8928),    // 7 Dv  Ngũ Độc
        Rect(12800, 9472, 13184, 9856),      // 8 HC  Côn Lôn
        Rect(-3264, 25792, -2784, 26240),    // 9 iW  Thúy Yên
        Rect(-13184, 15136, -12704, 15584),  // 10 gk Minh Giáo
    };

    private static readonly (double X, double Z)[] BienKinh =
    {
        Rect(-19104, -22272, -18496, -21696), // H  cổng Đông
        Rect(-24512, -22304, -23904, -21728), // z  cổng Tây
        Rect(-21792, -19616, -21184, -19040), // L  cổng Bắc
        Rect(-22016, -24896, -21408, -24320), // i  cổng Nam
    };

    private static readonly (double X, double Z)[] PhuongTuong =
    {
        Rect(3968, 4288, 4352, 4640),  // Hw
        Rect(6240, 5088, 6624, 5440),  // H0
        Rect(8512, 3936, 8832, 4224),  // Hb
    };

    private static readonly (double X, double Z)[] DaiLy = { Rect(20448, 4384, 20928, 4832) }; // LW

    private static readonly string[] SectNames =
        { "Thiếu Lâm", "Dương Môn", "Nga My", "Võ Đang", "Đường Môn", "Cái Bang", "Ngũ Độc", "Côn Lôn", "Thúy Yên", "Minh Giáo" };

    /// <summary>Ô cửa hàng Xa Phu (id trong -NPC_SHOP_STRING) → chỉ số đích F6 của zbb.</summary>
    public static int? JassIndexForSlot(int slotId) => slotId switch
    {
        >= 1 and <= 7 => slotId,
        8 => 12,
        9 => 13,
        65 => 11,
        66 => 8,
        673 => 9,
        756 => 10,
        _ => null
    };

    /// <summary>Ô "Di Chuyển Về Bổn Môn" (F6 = 20 của zbb: bb[bq]).</summary>
    public const int OwnSectSlot = 700;

    private static (double X, double Z)[] Placed(params (double X, double Z)[] points)
        => Array.ConvertAll(points, p => ((double X, double Z))WorldLayout.Map(p.X, p.Z));

    public static Destination? ForSlot(int slotId) => JassIndexForSlot(slotId) is int f ? ForJassIndex(f) : null;

    public static Destination? ForJassIndex(int f) => f switch
    {
        >= 1 and <= 10 => new(SectNames[f - 1], "toan_map", Placed(SectAreas[f - 1]), NoGates),
        11 => new("Phượng Tường", "toan_map", Placed(PhuongTuong), PhuongTuongGates),
        12 => new("Biện Kinh", "bien_kinh", Placed(BienKinh), BienKinhGates),
        13 => new("Đại Lý", "toan_map", Placed(DaiLy), NoGates),
        _ => null
    };

    /// <summary>Cổng (1-based) của nhóm gần vị trí (x, z) nhất trong <see cref="GateRadius"/>, 0 nếu không đứng ở cổng nào.</summary>
    public static int GateAt(int group, double x, double z)
    {
        var gates = group switch { BienKinhGates => BienKinh, PhuongTuongGates => PhuongTuong, _ => null };
        if (gates == null) return 0;
        (x, z) = WorldLayout.Unmap(x, z);
        int best = 0;
        double bestD = GateRadius;
        for (int k = 0; k < gates.Length; k++)
        {
            double d = Math.Sqrt((gates[k].X - x) * (gates[k].X - x) + (gates[k].Z - z) * (gates[k].Z - z));
            if (d <= bestD) { bestD = d; best = k + 1; }
        }
        return best;
    }

    /// <summary>Điểm đến: cổng đã nhớ nếu có, không thì ngẫu nhiên một cổng (giống JASS GetRandomInt).</summary>
    public static (double X, double Z) PickPoint(Destination dest, int rememberedGate, Random rng)
        => rememberedGate >= 1 && rememberedGate <= dest.Points.Length
            ? dest.Points[rememberedGate - 1]
            : dest.Points[rng.Next(dest.Points.Length)];
}
