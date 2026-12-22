using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Điều kiện kích hoạt danh hiệu (nút bL4s của map gốc).</summary>
public enum TitleCond
{
    ChuyenSinh,     // CF ≥ n
    HoangKimQuest,  // z_J ≥ n: số chuỗi nhiệm vụ cốt truyện 1..7, 18 đã xong (StoryQuestRules)
    MilitaryRank,   // Ga ≥ n
    HoatBatMoc,     // F4[5] ≥ n: mốc tích lũy hoạt bát 6000·n
    SuMon,          // SDo[2k+1] ≥ 200
    DaTauMoc,       // SD1 ≥ 12
    DungeonClears,  // wL − FD ≥ 100
    GuildLevel,     // ci ≥ 10
    KyYeu,          // SDX[2k+1] = 1
    LichDuyet,      // zMcf: map gốc dùng cấp VIP, ở đây dùng cấp Lịch Duyệt + cấp độ / chuyển sinh
    KinhMach,       // DZv ≥ 2 (cảnh giới Võ Tướng)
    HoaCanh,        // N4 ≥ 1
    HiepKhachHanh,  // lQ ≥ n: số rương Hiệp Khách Hành đã nhận
}

public sealed record TitleDef(int Index, string Name, TitleCond Cond, int Need, string Condition, string Effect);

/// <summary>
/// Danh hiệu (map gốc: bảng D32, tên/mô tả ability BVci DH_TEXT, kích hoạt bL4s → zqb, thuộc tính vĩnh viễn zqx,
/// hiển thị SDK qua zq9). Mỗi danh hiệu đủ điều kiện phải bấm kích hoạt một lần, sau đó cộng thuộc tính vĩnh viễn.
/// </summary>
public static class TitleRules
{
    public const int Count = 48;
    public const int DaTauRefundTitle = 29;
    /// <summary>bG: hoàn trả 10% ngân lượng (zb0).</summary>
    public const double DaTauRefundPct = .1;
    /// <summary>F4[2] mốc hoạt bát: 6·Fh mỗi mốc, tối đa 6 mốc.</summary>
    public const int HoatBatPerMoc = 6000, HoatBatMaxMoc = 6;

    private static readonly string[] Names =
    {
        "Sồ Phượng Linh Vũ","Kinh Thế Độc Vũ","Hỗn Thiên Chấn Nguyên","Đỉnh Phong Vương Giả","Huyền Tinh Đại Thánh","Siêu Thần Nguyệt Linh",
        "Duy Ngã Độc Tôn","Nhất Đại Tông Sư","Tài Năng Thiên Phú","Danh Chấn Nhất Phương","Dương Uy Tứ Hải","Thần Châu Đại Hiệp",
        "Ngạo Thế Chủ Tể","Ngạo Thế Giang Hồ","Quần Hùng Bá Chủ","Võ Lâm Danh Túc","Tống Hiệu Úy","Tống Tiên Phong","Tống Đô Thống",
        "Tống Tướng Quân","Tống Nguyên Soái","Đại Nguyên Soái","Giang Hồ Danh Sĩ","Giang Đông Phàm Ảnh","Lãng Tích Thiên Nhai",
        "Cửu Châu Lôi Động","Ngũ Hổ Tướng Quân","Quái Hiệp Nhất Chi Mai","Có Tiền Mới Vui","Nhất Kiếm Phá Giang Sơn","Tiếu Ngạo Quần Anh",
        "Hạ Vũ","Kinh Hồng Xuất Tung","Vũ Ảnh","Kinh Thế Vô Song","Thiên Hạ Đệ Nhất","Vô Địch Thần Vương","Tàng Long","Uy Trấn Bát Hoang",
        "Kinh Mạch","Nhân Giả Vô Địch","Đỉnh Phong Hiệp Giả","Đỉnh Phong Bá Chủ","Thiên Hạ Quy Nhất","Vạn Cổ Chí Tôn","Hóa Cảnh",
        "Người Trong Giang Hồ","Long Hành Cửu Thiên",
    };

    private static readonly string[] Ranks = { "Hiệu Úy", "Tiên Phong", "Đô Thống", "Tướng Quân", "Nguyên Soái", "Đại Nguyên Soái" };
    // zMcf: cấp Lịch Duyệt và điều kiện cấp/chuyển sinh của 33..39, 45 (mô tả BVci).
    private static readonly (int Rank, string Req, int Level, int Cs)[] LichDuyetReq =
    {
        (4, "cấp độ 10", 10, 0), (5, "cấp độ 30", 30, 0), (6, "cấp độ 60", 60, 0), (7, "cấp độ 100", 100, 0),
        (8, "chuyển sinh 1", 0, 1), (9, "chuyển sinh 1", 0, 1), (10, "chuyển sinh 1", 0, 1),
    };

    /// <summary>zMcf: Cc ≥ lx và CF ≥ c8 (BVci) bên cạnh cấp Lịch Duyệt.</summary>
    public static (int Level, int Cs) LichDuyetCharacterReq(int index) => index == 45 ? (0, 2) : index is >= 33 and <= 39 ? (LichDuyetReq[index - 33].Level, LichDuyetReq[index - 33].Cs) : (0, 0);

    public static IReadOnlyList<TitleDef> All { get; } = Build();

    public static TitleDef Get(int index) => All[index - 1];

    private static List<TitleDef> Build()
    {
        var l = new List<TitleDef>(Count);
        for (int i = 1; i <= Count; i++) l.Add(Make(i));
        return l;
    }

    private static TitleDef Make(int i)
    {
        string n = Names[i - 1];
        const string Dmg3 = "Sát thương nội ngoại công + 3%";
        return i switch
        {
            <= 8 => new(i, n, TitleCond.ChuyenSinh, i, $"Nhân vật đạt chuyển sinh {i}", Dmg3),
            >= 41 and <= 44 => new(i, n, TitleCond.ChuyenSinh, i - 32, $"Nhân vật đạt chuyển sinh {i - 32}", Dmg3),
            <= 16 => new(i, n, TitleCond.HoangKimQuest, i - 8, $"Hoàn thành {i - 8} nhiệm vụ hoàng kim", "Sinh lực tối đa + 2000"),
            <= 22 => new(i, n, TitleCond.MilitaryRank, i - 16, $"Công trạng đạt tới quân hàm {Ranks[i - 17]}", i switch
            {
                17 => "Điểm chính xác khi tấn công tăng 10%", 18 => "Điểm né tránh khi bị tấn công tăng 5%",
                19 => "Điểm phòng thủ bạo kích khi bị tấn công tăng 5%", 20 => "Điểm bạo kích khi tấn công tăng 10%",
                21 => "Khuếch đại sát thương gây ra 6%", _ => "Hấp thụ sát thương nhận vào 4%",
            }),
            <= 27 => new(i, n, TitleCond.HoatBatMoc, i - 22, $"Nhận thưởng mốc hoạt bát {HoatBatPerMoc * (i - 22)}", "Phá địch + 3%"),
            28 => new(i, n, TitleCond.SuMon, 200, "Tích lũy hoàn thành 200 nhiệm vụ sư môn", "Tất cả thuộc tính + 50"),
            29 => new(i, n, TitleCond.DaTauMoc, 12, "Nhận thưởng mốc 800 nhiệm vụ Dã Tẩu", "Hoàn trả 10% ngân lượng khi mua dược phẩm, đạo cụ và di chuyển bằng xa phu"),
            30 => new(i, n, TitleCond.DungeonClears, 100, "Tích lũy tham gia vượt qua 100 phụ bản bất kỳ", "Tỉ lệ né tránh và bạo kích tối đa + 3%"),
            31 => new(i, n, TitleCond.GuildLevel, 10, "Bang hội đạt cấp 10", "Vô cụ + 5%"),
            32 => new(i, n, TitleCond.KyYeu, 1, "Nhận thưởng tích lũy sử dụng 100 Kỷ Yếu", "Sinh lực tối đa + 10%, Nội lực tối đa + 10%"),
            <= 39 => new(i, n, TitleCond.LichDuyet, LichDuyetReq[i - 33].Rank, $"Lịch Duyệt đạt cấp {LichDuyetReq[i - 33].Rank} và nhân vật đạt {LichDuyetReq[i - 33].Req}", "Tất cả thuộc tính + 10"),
            40 => new(i, n, TitleCond.KinhMach, 2, "Kinh mạch đạt cảnh giới Võ Tướng", ""),
            45 => new(i, n, TitleCond.LichDuyet, 11, "Lịch Duyệt đạt cấp 11 và nhân vật đạt chuyển sinh 2", "Tất cả thuộc tính + 10"),
            46 => new(i, n, TitleCond.HoaCanh, 1, "Hóa cảnh tiến giai", ""),
            47 => new(i, n, TitleCond.HiepKhachHanh, 3, "Nhận thưởng Hiệp Khách Hành mốc 80", "Sát thương nội ngoại công + 15%"),
            _ => new(i, n, TitleCond.HiepKhachHanh, 7, "Nhận thưởng Hiệp Khách Hành mốc 240", "Phá địch + 5%, Vô cụ + 5%"),
        };
    }

    /// <summary>Mốc hoạt bát đã đạt (F4[5]); game không có bước nhận mốc riêng nên tính theo tổng tích lũy.</summary>
    public static int HoatBatMoc(ProgressionState p) => (int)Math.Min(HoatBatMaxMoc, Math.Max(p.TotalHoatBat, p.HoatBat) / HoatBatPerMoc);

    /// <summary>Giá trị hiện có so với Need (bL4s). Hệ thống chưa có trong game trả 0.</summary>
    public static int Progress(ProgressionState p, TitleDef d) => d.Cond switch
    {
        TitleCond.ChuyenSinh => p.ChuyenSinh,
        TitleCond.MilitaryRank => p.MilitaryRank,
        TitleCond.HoatBatMoc => HoatBatMoc(p),
        TitleCond.SuMon => p.Repeatable.SuMonPoints,
        TitleCond.DaTauMoc => p.Repeatable.DaTauMilestone,
        TitleCond.DungeonClears => p.DungeonClears,
        TitleCond.GuildLevel => string.IsNullOrWhiteSpace(p.GuildName) ? 0 : p.GuildLevel,
        TitleCond.KyYeu => p.Repeatable.KyYeuClaimed ? 1 : 0,
        TitleCond.KinhMach => p.DanDienRealm,
        TitleCond.HoaCanh => p.HoaCanhLevel,
        TitleCond.HoangKimQuest => StoryQuestRules.HoangKimDone(p),
        TitleCond.HiepKhachHanh => p.HiepKhach.Claimed,
        TitleCond.LichDuyet => LichDuyetRules.Level(p),
        _ => 0,
    };

    public static bool Eligible(ProgressionState p, int index, int heroLevel = int.MaxValue)
    {
        var d = Get(index);
        if (Progress(p, d) < d.Need) return false;
        if (d.Cond != TitleCond.LichDuyet) return true;
        var (lv, cs) = LichDuyetCharacterReq(index);
        return heroLevel >= lv && p.ChuyenSinh >= cs;
    }

    public static bool Owns(ProgressionState p, int index) => p.Titles.Contains(index);

    /// <summary>zqb: kích hoạt danh hiệu đủ điều kiện.</summary>
    public static string Activate(ProgressionState p, int index, int heroLevel = int.MaxValue)
    {
        if (index < 1 || index > Count) return "Danh hiệu không hợp lệ.";
        var d = Get(index);
        if (Owns(p, index)) return "";
        if (!Eligible(p, index, heroLevel)) return $"Chưa đủ điều kiện: {d.Condition}.";
        p.Titles.Add(index);
        p.Titles.Sort();
        return $"Kích hoạt Danh hiệu {d.Name} nhận được thuộc tính vĩnh viễn!";
    }

    /// <summary>zq9: chọn danh hiệu hiển thị; chọn lại danh hiệu đang hiện thì tắt.</summary>
    public static string Display(ProgressionState p, int index)
    {
        if (p.DisplayTitle == index || index == 0)
        {
            p.DisplayTitle = 0; p.ActiveTitle = "";
            return "Tắt hiển thị danh hiệu!";
        }
        if (!Owns(p, index)) return "Chưa kích hoạt danh hiệu này.";
        p.DisplayTitle = index;
        p.ActiveTitle = Get(index).Name;
        return $"Hiển thị Danh hiệu {Get(index).Name}!";
    }

    public static bool HasPriceRefund(ProgressionState p) => Owns(p, DaTauRefundTitle);

    /// <summary>zb0: giá × (1 − bG), làm tròn xuống như R2I.</summary>
    public static long ApplyRefund(ProgressionState p, long price) => HasPriceRefund(p) ? (long)(price * (1 - DaTauRefundPct)) : price;

    public static List<StatModifier> Modifiers(ProgressionState p)
    {
        var m = new List<StatModifier>();
        foreach (int i in p.Titles.Distinct()) m.AddRange(TitleModifiers(i));
        return m;
    }

    private static readonly StatKey[] AllPotentials = { StatKey.SucManh, StatKey.GanCot, StatKey.NoiCong, StatKey.ThanPhap };

    /// <summary>zqx.</summary>
    public static List<StatModifier> TitleModifiers(int i)
    {
        var m = new List<StatModifier>();
        void A(StatKey k, double v) => m.Add(new StatModifier("danh_hieu", k, v));
        void Pot(double v) { foreach (var k in AllPotentials) A(k, v); }
        switch (i)
        {
            case <= 8 or (>= 41 and <= 44): A(StatKey.TangStNgoaiPct, .03); A(StatKey.TangStNoiPct, .03); break;
            case <= 16: A(StatKey.MaxHp, 2000); break;
            case 17: A(StatKey.ChinhXacPct, .1); break;
            case 18: A(StatKey.NeTranhPct, .05); break;
            case 19: A(StatKey.PhongThuBaoKichPct, .05); break;
            case 20: A(StatKey.BaoKichPct, .1); break;
            case 21: A(StatKey.DamageAmplificationPct, .06); break;
            case 22: A(StatKey.MienDichPct, .04); break;
            case <= 27: A(StatKey.PhaDichPct, .03); break;
            case 28: Pot(50); break;
            case 30: A(StatKey.DodgeCapBonus, 3); A(StatKey.CritCapBonus, 3); break;
            case 31: A(StatKey.VoCuPct, .05); break;
            case 32: A(StatKey.MaxHpPct, .1); A(StatKey.MaxMpPct, .1); break;
            case (>= 33 and <= 39) or 45: Pot(10); break;
            case 47: A(StatKey.TangStNgoaiPct, .15); A(StatKey.TangStNoiPct, .15); break;
            case 48: A(StatKey.PhaDichPct, .05); A(StatKey.VoCuPct, .05); break;
        }
        return m;
    }
}
