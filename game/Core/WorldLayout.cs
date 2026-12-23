using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VLKT.Core;

/// <summary>Một vùng chữ nhật của map gốc được dời nguyên khối (đơn vị ô địa hình WC3 = 2 m, gốc ở góc tây nam).
/// <paramref name="Island"/>: đất nối quanh vùng này là biển.</summary>
public sealed record WorldBlock(string Id, int SrcX, int SrcY, int Width, int Height, int DstX, int DstY, bool Island = false)
{
    public bool ContainsSrc(double tx, double ty, double margin = 0)
        => tx >= SrcX - margin && tx <= SrcX + Width + margin && ty >= SrcY - margin && ty <= SrcY + Height + margin;

    public bool ContainsDst(double tx, double ty, double margin = 0)
        => tx >= DstX - margin && tx <= DstX + Width + margin && ty >= DstY - margin && ty <= DstY + Height + margin;
}

/// <summary>Một đoạn lối đi trên địa hình nối (ô địa hình, vị trí mới); <paramref name="HalfWidth"/> là nửa bề rộng chỗ đi được.
/// <paramref name="OpensGate"/>: map gốc rào kín sau ô cổng này, đường phải mở lối qua hàng rào ở trong vùng.</summary>
public sealed record WorldRoad(double X1, double Y1, double X2, double Y2, double HalfWidth = 8, bool OpensGate = false)
{
    public double Distance(double tx, double ty) => WorldLayout.SegmentDistance(tx, ty, X1, Y1, X2, Y2);
}

/// <summary>Tuyến thuyền giữa hai bến: bước vào ô cổng <paramref name="OutPortal"/> ở điểm đầu (hay <paramref name="BackPortal"/> ở điểm cuối)
/// thì đi thuyền dọc các điểm này (ô địa hình, vị trí mới) thay vì dịch chuyển.</summary>
public sealed record WorldFerry(string OutPortal, string BackPortal, IReadOnlyList<(double X, double Y)> Points);

/// <summary>
/// Bố cục "thế giới liền mạch": dữ liệu gốc (địa hình, quái, NPC, nhiệm vụ, hằng số trong code) giữ nguyên toạ độ map WC3,
/// chỉ đổi sang vị trí mới lúc nạp / lúc dùng. Vùng đất mới nằm phía bắc map cũ (hàng ô từ 480 trở lên) nên không vị trí mới
/// nào trùng vị trí cũ: gọi <see cref="Map"/> nhiều lần cho cùng một điểm vẫn ra một kết quả.
/// <see cref="Active"/> = null là map gốc.
/// </summary>
public sealed class WorldLayout
{
    public const double TileMeters = 2.0;
    public const double HalfExtent = 480.0;
    /// <summary>Số ô mỗi chiều của map gốc.</summary>
    public const int SourceTiles = 480;
    /// <summary>Tham số dòng lệnh bật bố cục mới.</summary>
    public const string Argument = "the-gioi-lien-mach";

    /// <summary>Bố cục đang dùng; null = map gốc. Đặt một lần lúc khởi động, trước khi nạp dữ liệu.</summary>
    public static WorldLayout? Active { get; set; }

    /// <summary>
    /// Đọc lời từ chối của chủ phòng ("Sai phiên bản… Host=…, bạn=…"): phòng đó có bật bố cục mới không; null nếu không phải lời từ chối ấy.
    /// </summary>
    public static bool? HostUsesLayout(string rejection)
    {
        int host = rejection.IndexOf("Host=", StringComparison.Ordinal), mine = rejection.IndexOf(", bạn=", StringComparison.Ordinal);
        return host < 0 || mine < host ? null : LayoutId.IsMatch(rejection[host..mine]);
    }

    /// <summary>Id bố cục của mọi bản game, để gặp phòng chạy bản khác thì báo lệch phiên bản chứ không tắt nhầm công tắc.</summary>
    private static readonly Regex LayoutId = new(@"/lm\d+/");

    public string Id { get; }
    public int TilesX { get; }
    public int TilesY { get; }
    public IReadOnlyList<WorldBlock> Blocks { get; }
    /// <summary>Cổng bước-vào của map gốc nay được thay bằng đường đi bộ.</summary>
    public IReadOnlySet<string> RemovedPortals { get; }
    /// <summary>Lối đi nối các vùng; điểm đầu và cuối của mỗi con đường nằm ở cổng cũ.</summary>
    public IReadOnlyList<WorldRoad> Roads { get; }
    /// <summary>Lòng sông nối nước giữa hai vùng.</summary>
    public IReadOnlyList<(double X1, double Y1, double X2, double Y2)> Rivers { get; }

    /// <summary>Đường ra các đảo.</summary>
    public IReadOnlyList<WorldFerry> Ferries { get; }

    public WorldLayout(string id, int tilesX, int tilesY, IReadOnlyList<WorldBlock> blocks, IEnumerable<string> removedPortals,
        IReadOnlyList<WorldRoad> roads, IReadOnlyList<(double, double, double, double)> rivers,
        IReadOnlyList<WorldFerry> ferries)
    {
        Id = id;
        TilesX = tilesX;
        TilesY = tilesY;
        Blocks = blocks;
        RemovedPortals = removedPortals.ToHashSet(StringComparer.Ordinal);
        Roads = roads;
        Rivers = rivers;
        Ferries = ferries;
    }

    /// <summary>
    /// Thế giới của công tắc "Mở rộng": mười sáu vùng ngoài trời liền nhau, Đào Hoa Đảo ra bằng thuyền; hang động và phó bản vẫn ở map cũ, đi bằng cổng.
    /// Đổi bất cứ con số nào ở đây thì phải đổi Id, vì Id nằm trong bước bắt tay giữa chủ phòng và bạn chơi.
    /// </summary>
    public static readonly WorldLayout Expanded = new("lm4", 704, 992,
        new[]
        {
            new WorldBlock("bien_kinh", 8, 4, 128, 128, 374, 656),
            new WorldBlock("nga_my", 309, 80, 102, 60, 334, 801),
            new WorldBlock("thieu_lam", 154, 4, 62, 91, 459, 807),
            new WorldBlock("vo_dang", 231, 69, 63, 92, 243, 807),
            new WorldBlock("giang_tan", 6, 151, 130, 56, 218, 730),
            new WorldBlock("duong_mon", 231, 4, 111, 50, 194, 912),
            new WorldBlock("diem_thuong", 357, 4, 54, 61, 528, 666),
            new WorldBlock("cai_bang", 426, 4, 48, 122, 366, 508),
            new WorldBlock("tay_song_bac", 154, 109, 63, 75, 556, 565),
            new WorldBlock("tay_song_nam", 154, 195, 63, 49, 465, 576),
            new WorldBlock("dai_ly", 379, 212, 46, 87, 610, 668),
            new WorldBlock("ngu_doc", 380, 155, 94, 49, 547, 781),
            new WorldBlock("dao_hoa_dao", 181, 420, 51, 49, 394, 906, Island: true),
            new WorldBlock("phuong_tuong", 264, 258, 52, 91, 138, 716),
            new WorldBlock("quang_minh_dinh", 68, 356, 83, 56, 27, 776),
            new WorldBlock("con_lon", 328, 308, 30, 37, 152, 833),
        },
        new[]
        {
            "P->D2", "M->Di",   // Biện Kinh <-> Thiếu Lâm
            "w->Dg", "b->Dl",   // Biện Kinh <-> Nga My
            "N->DF", "p->Dc",   // Biện Kinh <-> Dương Môn
            "f->DE", "W->Dd",   // Biện Kinh <-> Giang Tân
            "h->DA", "T->DC",   // Nga My <-> Võ Đang
            "Q->D9", "j->Dx",   // Võ Đang <-> Giang Tân
            "r->DL", "v->DH",   // Biện Kinh <-> Điểm Thương Sơn
            "u->DV", "a->Dz",   // Biện Kinh <-> Cái Bang
            "t->DO", "k->Dn", "S8->Sz", "SV->SL",   // Điểm Thương Sơn <-> Tây Song Bắc, Tây Song Bắc <-> Tây Song Nam
            "Y->DX", "Z->DK",   // Điểm Thương Sơn <-> Đại Lý
            "Dy->DT", "Dh->D5", // Đại Lý <-> Ngũ Độc
            "ln->gk", "lo->l1", "HX->HC", "HK->HA", // Phượng Tường <-> Quang Minh Đỉnh, Côn Lôn
        },
        new WorldRoad[]
        {
            new(436.6, 784, 432.9, 801),
            new(496.1, 784, 471.1, 807),
            // Đường lớn đông - tây từ cổng tây bắc Biện Kinh, qua ngã tư (320, 793) tới Võ Đang và cổng tây Giang Tân
            new(380, 780.5, 376, 793, 5, OpensGate: true),
            new(376, 793, 320, 793, 5),
            new(320, 793, 277, 796, 5),
            new(277, 796, 277, 807, 5),
            new(277, 796, 205, 792, 5),
            new(205, 792, 205, 772, 5),
            new(205, 772, 218, 771, 5),
            // Đường núi bắc - nam giữa Võ Đang và Nga My, lên Dương Môn
            new(320, 793, 320, 844, 5),
            new(320, 844, 320, 920, 5),
            new(320, 920, 305, 920, 5),
            new(306, 844, 320, 844, 5),
            new(320, 844, 334, 844, 5),
            // Cổng tây Biện Kinh, men phía nam Giang Tân tới cổng nam
            new(374, 725, 362, 722, 5),
            new(362, 722, 231, 722, 5),
            new(231, 722, 231, 730, 5),
            // Biện Kinh - Điểm Thương Sơn
            new(501, 717, 529, 717, 5),
            // Điểm Thương Sơn xuống Tây Song Bắc (hai cổng) và Tây Song Nam
            new(542, 667, 542, 632, 5),
            new(542, 632, 542, 615, 5),
            new(542, 615, 539, 594, 5),
            new(539, 594, 527, 594, 5),
            new(542, 632, 556, 632, 5),
            new(542, 615, 556, 615, 5),
            // Cổng nam Biện Kinh - Cái Bang
            new(434, 657, 428, 642, 5),
            new(428, 642, 428, 531, 5),
            new(428, 531, 413, 531, 5),
            // Điểm Thương Sơn - Đại Lý (cổng tây, cổng đông), nhánh lên Ngũ Độc
            new(581, 684, 596, 684, 5),
            new(596, 684, 596, 702, 5),
            new(596, 702, 610, 702, 5),
            new(596, 702, 596, 768, 5),
            new(596, 768, 636, 768, 5),
            new(636, 768, 636, 782, 5),
            new(596, 684, 596, 654, 5),
            new(596, 654, 670, 654, 5),
            new(670, 654, 670, 678, 5),
            new(670, 678, 655, 678, 5),
            // Giang Tân - Phượng Tường: map gốc không có lối nào giữa hai nửa bản đồ, đường này là mới
            new(205, 792, 200, 808, 5),
            // Phượng Tường - Quang Minh Đỉnh, Phượng Tường - Côn Lôn
            new(139, 761, 98, 761, 5),
            new(98, 761, 98, 777, 5),
            new(189, 804, 200, 808, 5),
            new(200, 808, 200, 820, 5),
            new(200, 820, 165, 820, 5),
            new(165, 820, 165, 834, 5),
        },
        new[]
        {
            (408.0, 784.0, 407.0, 801.0), (462.0, 784.0, 453.0, 798.0), (453.0, 798.0, 445.0, 820.0),
            // Nhánh sông tây bắc Biện Kinh dừng thành hồ giữa Biện Kinh và Giang Tân
            (374.0, 746.0, 362.0, 748.0), (362.0, 748.0, 361.0, 768.0),
            // Sông, suối giữa các vùng phía nam và phía đông
            (502.0, 695.0, 528.0, 685.0), (522.0, 625.0, 517.0, 656.0), (517.0, 656.0, 515.0, 690.0),
            (502.0, 736.0, 524.0, 746.0), (524.0, 746.0, 547.0, 786.0), (387.0, 656.0, 387.0, 644.0),
            (387.0, 644.0, 354.0, 642.0), (354.0, 642.0, 350.0, 596.0), (462.0, 656.0, 454.0, 642.0),
            (454.0, 642.0, 448.0, 556.0),
        },
        new[]
        {
            // Bến hồ Nga My - bãi nam Đào Hoa Đảo
            new WorldFerry("iu->iv", "ir->ia", new[] { (422.4, 840.9), (427.0, 847.0), (427.0, 872.0), (421.0, 890.0), (410.0, 902.0), (405.1, 907.4) }),
        });

    private static (double tx, double ty) ToTile(double x, double z)
        => ((x + HalfExtent) / TileMeters, (HalfExtent - z) / TileMeters);

    /// <summary>Toạ độ map gốc (mét) → vị trí trong bố cục đang dùng. Điểm không thuộc vùng được dời thì giữ nguyên.</summary>
    public static (double x, double z) Map(double x, double z) => Active?.Forward(x, z) ?? (x, z);

    /// <summary>Vị trí đang dùng → toạ độ map gốc, để so với rect / điểm lấy từ JASS. Điểm trên địa hình nối giữ nguyên.</summary>
    public static (double x, double z) Unmap(double x, double z) => Active?.Backward(x, z) ?? (x, z);

    /// <summary>
    /// Vị trí ghi vào bản lưu: luôn theo toạ độ map gốc để bản lưu dùng được ở cả hai bố cục.
    /// Đứng trên địa hình nối (map gốc không có) thì lấy điểm gần nhất trong vùng bên cạnh.
    /// </summary>
    public static (double x, double z) ForSave(double x, double z) => Active?.BackwardClamped(x, z) ?? (x, z);

    public (double x, double z) Forward(double x, double z)
    {
        var (tx, ty) = ToTile(x, z);
        foreach (var b in Blocks)
            if (b.ContainsSrc(tx, ty)) return Shift(x, z, b.DstX - b.SrcX, b.DstY - b.SrcY);
        return (x, z);
    }

    public (double x, double z) Backward(double x, double z)
    {
        var (tx, ty) = ToTile(x, z);
        foreach (var b in Blocks)
            if (b.ContainsDst(tx, ty)) return Shift(x, z, b.SrcX - b.DstX, b.SrcY - b.DstY);
        return (x, z);
    }

    public (double x, double z) BackwardClamped(double x, double z)
    {
        var (tx, ty) = ToTile(x, z);
        if (ty <= SourceTiles) return (x, z);
        var b = Blocks.MinBy(k => RectDistance(k, tx, ty))!;
        const double inset = 1.0;
        tx = Math.Clamp(tx, b.DstX + inset, b.DstX + b.Width - inset);
        ty = Math.Clamp(ty, b.DstY + inset, b.DstY + b.Height - inset);
        return Shift(tx * TileMeters - HalfExtent, HalfExtent - ty * TileMeters, b.SrcX - b.DstX, b.SrcY - b.DstY);
    }

    private static (double x, double z) Shift(double x, double z, int dtx, int dty)
        => (x + dtx * TileMeters, z - dty * TileMeters);

    public static double SegmentDistance(double px, double py, double x1, double y1, double x2, double y2)
    {
        double dx = x2 - x1, dy = y2 - y1;
        double t = Math.Clamp(((px - x1) * dx + (py - y1) * dy) / (dx * dx + dy * dy), 0, 1);
        return double.Hypot(px - x1 - t * dx, py - y1 - t * dy);
    }

    /// <summary>Khoảng cách (ô) từ điểm tới vùng ở vị trí mới; 0 nếu nằm trong.</summary>
    public static double RectDistance(WorldBlock b, double tx, double ty)
    {
        double dx = Math.Max(Math.Max(b.DstX - tx, tx - b.DstX - b.Width), 0);
        double dy = Math.Max(Math.Max(b.DstY - ty, ty - b.DstY - b.Height), 0);
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
