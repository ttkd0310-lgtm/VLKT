using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Tiến độ Hiệp Khách Hành (JASS ly[1..39] lượt mỗi việc, lT điểm, lQ mốc đã nhận, l5 Linh Phách Đơn đã đổi).</summary>
public sealed class HiepKhachHanhState
{
    public Dictionary<int, int> Tasks { get; set; } = new();
    public int Points { get; set; }
    public int Claimed { get; set; }
    public int LinhPhachDon { get; set; }
}

/// <summary>
/// Hiệp Khách Hành (qi82t / yOh7k / ux45w): mỗi việc Fg đếm tới Fl lần (Fg ≤ 9: 5 lần × 2 điểm, Fg ≤ 19: 9 lần × 1 điểm,
/// còn lại 1 lần × 3 điểm). Mốc 30/50/80/120/160/200/240 điểm nhận lần lượt 7 rương; cứ 6·(l5+1) điểm đổi 1 Linh Phách Đơn (tối đa 40).
/// </summary>
public static class HiepKhachHanhRules
{
    /// <summary>Tên việc (tooltip ability IFOJ HIEP_KHACH_HANH theo cấp Fg-1).</summary>
    public static readonly string[] TaskNames =
    {
        "Vượt ải Tàng Kiếm Sơn Trang",
        "Vượt ải Tử Quang Các",
        "Vượt ải Sát Thủ Đường",
        "Vượt ải Thiên Môn Trận",
        "Vượt ải Thư Viện Thạch Cổ",
        "Vượt ải Lương Sơn Bạc",
        "Vượt ải Nhất Phẩm Đường",
        "Vượt ải Quang Minh Đỉnh",
        "Vượt ải Yến Tiệc Long Môn",
        "Vượt ải Cửu Tầng Yêu Tháp",
        "Đánh bại Boss Hoàng Kim CS0",
        "Đánh bại Boss Hoàng Kim CS1",
        "Đánh bại Boss Hoàng Kim CS2",
        "Đánh bại Boss Hoàng Kim CS3",
        "Đánh bại Boss Hoàng Kim CS4",
        "Đánh bại Boss Hoàng Kim CS5",
        "Đánh bại Boss Hoàng Kim CS6-7",
        "Đánh bại Boss Hoàng Kim CS8-9",
        "Đánh bại Boss Hoàng Kim CS10-11",
        "Đánh bại Thiên Diện",
        "Đánh bại Kỳ Lân Thú",
        "Đánh bại Ám Liệp",
        "Đánh bại Đỗ Bá Vương",
        "Đánh bại Cực Lạc Đồng Tử",
        "Đánh bại Trịnh Thiên Đức",
        "Đánh bại U Trạch Chi Ảnh",
        "Đánh bại Bạch Hổ",
        "Đánh bại Cùng Kỳ",
        "Đánh bại La Thiên Quỷ Tổ",
        "Đánh bại Xi Vưu",
        "Đánh bại Tần Thủy Hoàng",
        "Đánh bại Cao Thủ Môn Phái",
        "Đánh bại Hạo Hãn Kiếm Tôn",
        "Đánh bại Hỏa Phụng",
        "Đánh bại Môn Chủ Đậu Hạo",
        "Đánh bại Tống Giang",
        "Đánh bại Dương Đỉnh Thiên",
        "Đạt 100 tích lũy nhiệm vụ Sư Môn",
        "Vượt 10 ải Thái Hư Huyễn Cảnh",
    };

    public static readonly int[] Milestones = { 30, 50, 80, 120, 160, 200, 240 };
    public const int LinhPhachDonItem = 0x1ED, RuongItem = 0x1EE, ThuocItem = 0xF2;
    public const int MaxLinhPhachDon = 40;

    /// <summary>Nhóm việc (lu trong Vbd): 1 vượt ải hoạt động, 2 boss thế giới, 3 boss triệu hồi, 4 thủ lĩnh / mốc lớn.</summary>
    public static int Group(int fg) => fg switch { <= 10 or 39 => 1, <= 19 => 2, <= 28 => 3, _ => 4 };

    public static (int Max, int Points) Rule(int fg) => fg <= 9 ? (5, 2) : fg <= 19 ? (9, 1) : (1, 3);

    /// <summary>FS: số mốc đã đạt theo điểm.</summary>
    public static int Reached(int points) => Milestones.Count(m => points >= m);

    /// <summary>qi82t: ghi nhận một lần làm việc Fg. Trả thông báo hoặc null nếu việc đã đủ lượt.</summary>
    public static string? Record(HiepKhachHanhState st, int fg)
    {
        if (fg < 1 || fg > 39) return null;
        var (max, pts) = Rule(fg);
        int n = st.Tasks.GetValueOrDefault(fg);
        if (n >= max) return null;
        st.Tasks[fg] = n + 1;
        st.Points += pts;
        return "Cập nhật nhiệm vụ Hiệp Khách Hành.";
    }

    /// <summary>Số ô túi trống cần cho rương mốc xc (dP &lt; 40 → 1, dP ≤ 38 → 2, mN ≤ 13 → 3).</summary>
    public static int SlotsNeeded(int xc) => xc switch { 2 or 6 => 1, 4 => 2, 7 => 3, _ => 0 };

    public static readonly string[] ChestNames =
    {
        "Rương Hiệp Khách Hành 30", "Rương Hiệp Khách Hành 50", "Rương Hiệp Khách Hành 80", "Rương Hiệp Khách Hành 120",
        "Rương Hiệp Khách Hành 160", "Rương Hiệp Khách Hành 200", "Rương Hiệp Khách Hành 240",
    };

    /// <summary>yOh7k: nhận rương mốc xc (1..7) theo đúng thứ tự.</summary>
    public static RepeatableResult Claim(RepeatableQuestEnv env, HiepKhachHanhState st, int xc, int freeSlots)
    {
        if (xc < 1 || xc > 7 || st.Claimed != xc - 1) { env.Say("Không đúng thứ tự nhận thưởng!"); return env.Done(false); }
        if (Reached(st.Points) < xc) { env.Say("Chưa đủ điểm để nhận thưởng!"); return env.Done(false); }
        int need = SlotsNeeded(xc);
        if (freeSlots < need)
        {
            env.Say(xc switch
            {
                4 => "Cần 2 ô trống trong hành trang!",
                7 => "Cần 3 ô trống trang bị trong hành trang!",
                _ => "Cần tối thiểu 1 ô trống trong hành trang!",
            });
            return env.Done(false);
        }
        const long FZ = RepeatableQuestConst.FZ, DF = 100_000;
        switch (xc)
        {
            case 1:   // Vsi 4·FZ điểm Tàng Kiếm, Gv +4·FZ điểm Tử Quang
                env.Prog.AddPoint("tang_kiem", (int)(4 * FZ));
                env.Prog.AddPoint("tu_quang", (int)(4 * FZ));
                break;
            case 2:   // 1 rương, 3·dF chân khí, 3·FZ công trạng
                env.GiveItem(RuongItem, 1);
                EventItemRules.GiveChanKhi(env.Prog, 3 * DF);
                env.Prog.AddPoint("cong_trang", (int)(3 * FZ));
                break;
            case 3:
                for (int t = 1; t <= 4; t++) EventNpcRules.AddGem(env.Prog, t, 5, 1);
                break;
            case 4:
                env.GiveItem(ThuocItem, 50);
                env.GiveItem(RuongItem, 1);
                break;
            case 5:   // Xp[3] +100 Thiên Thạch Tinh Thạch, đá quý cấp 6
                EventItemRules.GiveStone(env, 3, 100);
                for (int t = 1; t <= 4; t++) EventNpcRules.AddGem(env.Prog, t, 6, 1);
                break;
            case 6:
                env.GiveItem(RuongItem, 1);
                for (int t = 1; t <= 4; t++) EventNpcRules.AddGem(env.Prog, t, 7, 1);
                break;
            case 7:   // zok 9001..9003
                env.GiveItem(9001); env.GiveItem(9002); env.GiveItem(9003);
                break;
        }
        st.Claimed++;
        env.Say("Nhận được phần thưởng thưởng " + ChestNames[xc - 1]);
        env.GiveBac(4 * DF);
        return env.Done();
    }

    /// <summary>Mặt 2 (XC == 6): đổi Linh Phách Đơn, cần (l5+1)·6 điểm, điểm không bị trừ.</summary>
    public static RepeatableResult ExchangeLinhPhachDon(RepeatableQuestEnv env, HiepKhachHanhState st)
    {
        if (st.LinhPhachDon >= MaxLinhPhachDon) return env.Done(false);
        int need = (st.LinhPhachDon + 1) * 6;
        if (st.Points < need) { env.Say($"Yêu cầu {need} điểm để nhận Linh Phách Đơn"); return env.Done(false); }
        if (!env.HasFreeSlot) { env.Say("Cần tối thiểu 1 ô trống trong hành trang!"); return env.Done(false); }
        st.LinhPhachDon++;
        env.GiveItem(LinhPhachDonItem, 1);
        env.Say("Nhận được 1 Linh Phách Đơn");
        return env.Done();
    }

    // ---------------- Nguồn việc (các lời gọi Vbd trong JASS) ----------------

    /// <summary>zCw: hạ boss thế giới → việc 11..19.</summary>
    public static readonly IReadOnlyDictionary<string, int> WorldBossTask = new Dictionary<string, int>
    {
        ["n08H"] = 11, ["n082"] = 11, ["n083"] = 11, ["n03X"] = 11, ["n084"] = 11, ["n085"] = 11, ["n086"] = 11, ["n087"] = 11,
        ["n088"] = 12, ["n089"] = 12,
        ["n08A"] = 13, ["n03A"] = 13, ["n08B"] = 13,
        ["n08C"] = 14, ["n054"] = 14,
        ["n08E"] = 15, ["n08D"] = 15,
        ["n08F"] = 16, ["n0C4"] = 16, ["n0B4"] = 16,
        ["n08G"] = 17, ["n0B5"] = 17, ["n0C5"] = 17, ["n0C6"] = 17,
        ["n0E5"] = 18, ["n0E6"] = 18,
        ["n0FC"] = 19, ["n0FD"] = 19,
    };

    /// <summary>zXD (qs[1..11], boss triệu hồi) và thủ lĩnh hoạt động (zXW / zXs / zCm / zCz / zXK / zKr).</summary>
    public static readonly IReadOnlyDictionary<string, int> UnitTask = new Dictionary<string, int>
    {
        ["n0E1"] = 23, ["n0E2"] = 24, ["n0E3"] = 25, ["n0E4"] = 26, ["n0DY"] = 20, ["n0DZ"] = 21, ["n0E0"] = 22,
        ["n0FA"] = 27, ["n0FB"] = 28,
        ["n0BS"] = 29,   // VAj La Thiên Quỷ Tổ (Quỷ Môn Hồi Lang)
        ["n0FE"] = 30,   // VqD Xi Vưu
        ["n0FF"] = 33,   // SLp[7] Hạo Hãn Kiếm Tôn (Tàng Kiếm)
        ["n0E9"] = 34,   // SLQ[9] Hỏa Phụng (Tử Quang Các)
        ["n0E8"] = 35,   // S2V[6] Môn Chủ Đậu Hạo (Thư Viện Thạch Cổ)
        ["n0BY"] = 36,   // Sld[11] Cập Thời Vũ Tống Giang (Lương Sơn Bạc)
        ["n0F3"] = 37,   // SFt[12] Dương Đỉnh Thiên (Quang Minh Đỉnh)
    };

    /// <summary>Việc cho mỗi lần hạ một boss (JASS Vbd trong hàm hạ quái). Cao Thủ Môn Phái (zXH) xử lý riêng → 32.</summary>
    public static int? TaskForKill(string unitId) =>
        WorldBossTask.TryGetValue(unitId, out int a) ? a : UnitTask.TryGetValue(unitId, out int b) ? b : null;

    /// <summary>
    /// Vượt ải hoạt động: ải (theo phụ bản của game) trùng chỗ JASS gọi Vbd trong khối "if cS==N"
    /// (cùng chỗ thưởng thêm hoạt bát 9+SLK và Hỏa Diệm).
    /// </summary>
    public static int? TaskForStage(string dungeonId, int stage) => (dungeonId, stage) switch
    {
        ("tang_kiem", 7) => 1,            // zX5 cS==6 (Cửu Tuyệt Kiếm Ma, ải 7 của game vì mê cung là ải 6)
        ("tu_quang_cac", 6) => 2,         // zCc cS==6
        ("sat_thu_duong", 18) => 3,       // zXr cS==18
        ("thien_mon_tran", 5) => 4,       // zKJ cS==5
        ("thu_vien_thach_co", 5) => 5,    // zC8 cS==5
        ("luong_son_bac", 9) => 6,        // zXm cS==5 (ải 9 của game)
        ("nhat_pham_duong", 5) => 7,      // zKm cS==4 (Lý Thăng Dương, ải 5 của game)
        ("quang_minh_dinh", 11) => 8,     // zKu SFh==SF5 (thủ lĩnh cuối)
        ("yen_tiec_long_mon", 7) => 9,    // z1T cS==7
        ("thai_hu", 10) => 39,            // zKC cS==10
        ("tan_lang", 3) => 31,            // zK2 cS==4 (Tần Thủy Hoàng, ải cuối của game)
        _ => null,
    };

    /// <summary>zXi: Cửu Tầng Yêu Tháp, chỉ tính khi thông tầng kế tiếp theo thứ tự (ly[10]+1 == SiL).</summary>
    public static bool YeuThapCounts(HiepKhachHanhState st, int floor) => st.Tasks.GetValueOrDefault(10) + 1 == floor;

    /// <summary>z1W / z1a: Sư Môn tích lũy 100 lần hoặc đạt mốc thứ 10 → việc 38 (một lần).</summary>
    public static bool SuMonCounts(RepeatableQuestState rq) => rq.SuMonPoints >= 100;   // SDo == 100 / Ft = SDo/10 ≥ 10
}
