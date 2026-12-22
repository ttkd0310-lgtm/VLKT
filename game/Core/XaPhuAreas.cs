using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Điểm đến của tab "Gián tiếp" ở Xa Phu: các vùng dã ngoại bình thường phải chạy bộ hoặc qua cổng mới tới.
/// Toạ độ WC3 lấy từ JASS: 10 rect của Thần Hành Thái Bảo (zbN), đầu ra các cổng bước-vào (sv3h8),
/// hoặc NPC đứng tại vùng đó khi vùng không có cổng riêng.
/// </summary>
public static class XaPhuAreas
{
    /// <summary><paramref name="Gate"/>: tâm ô cổng nguồn dẫn vào vùng, để nhiệm vụ cốt truyện gắn với việc bước qua cổng vẫn được tính.</summary>
    public sealed record Area(string Id, string Name, string Icon, (double X, double Z) Point, (double X, double Z)? Gate);

    /// <summary>Đứng trong bán kính này (m) quanh điểm đến thì coi như đang ở đó, không cần liệt kê.</summary>
    public const double HereRadius = 40;

    private static Area Wc3(string id, string name, double x, double y, string icon = "")
        => new(id, name, icon == "" ? "" : $"icons/shop/MapXaPhu_{icon}.png", (x / 64d, -y / 64d), null);

    private static Area Gated(string id, string name, double x, double z, double gateX, double gateZ)
        => new(id, name, "", (x, z), (gateX, gateZ));

    public static readonly IReadOnlyList<Area> All = new[]
    {
        // zbN: DE, DA, iN, ip, DO, Sz, Hs, Dq, Sc, D2
        Wc3("giang_tan_thon", "Giang Tân Thôn", -28336, -10928, "giangtanthon"),
        Wc3("phuc_nguu_son", "Phục Ngưu Sơn", 6448, -17072, "phucnguuson"),
        Wc3("kiem_mon_quan", "Kiếm Môn Quan", 13552, -18752, "kiemmonquan"),
        Wc3("dai_thao_nguyen", "Đại Thảo Nguyên", 5072, -28656, "daithaonguyen"),
        Wc3("tay_song_ban_nap_bac", "Tây Song Bản Nạp Bắc", -10544, -8208, "taysongbannapbac"),
        Wc3("tay_song_ban_nap_nam", "Tây Song Bản Nạp Nam", -3376, -3600, "taysongbannapnam"),
        Wc3("luong_son_bac", "Lương Sơn Bạc", 28864, -15056, "luongsonbac"),
        Wc3("ngu_doc_me_cung", "Ngũ Độc Mê Cung", 29008, -5584, "ngudocmecung"),
        Wc3("phong_do_quy_thanh", "Phong Đô Quỷ Thành", -20912, -9104, "phongdoquythanh"),
        Wc3("chan_nui_thieu_lam", "Chân Núi Thiếu Lâm", -9392, -29808, "channuithieulam"),
        // Đầu ra cổng bước-vào (mét Godot, map-portals.json)
        Gated("linh_bao_son", "Linh Bảo Sơn", -220.75, 222.75, -147.75, 470.75),
        Gated("da_tru_lam", "Dã Trư Lâm", 461.75, 425.75, -343.75, 470.25),
        Gated("diem_thuong_son", "Điểm Thương Sơn", 240.75, 372.75, -210.25, 349.75),
        Gated("vu_lang_son", "Vũ Lăng Sơn", 330.75, 314.75, -338.75, 217.75),
        Gated("van_mong_trach", "Vân Mộng Trạch", 457.25, 162.75, 279.75, -11.75),
        Gated("dao_hoa_dao", "Đào Hoa Đảo", -90.25, -364.25, 314.75, 240.25),
        Gated("mat_that_thieu_lam", "Mật Thất Thiếu Lâm", 236.75, 170.25, -170.25, 314.75),
        Gated("mieu_linh", "Miêu Lĩnh", 363.25, 36.25, 340.25, 435.75),
        Gated("truc_ty_dong", "Trúc Ty Động", -17.25, 46.75, 339.25, 400.25),
        Gated("phung_nhan_dong", "Phụng Nhãn Động", 236.25, 45.25, 335.25, -14.75),
        Gated("thien_tam_thap", "Thiên Tầm Tháp", 144.75, 47.25, 288.75, -110.25),
        Gated("long_nhan_dong", "Long Nhãn Động", -215.25, 43.25, -50.25, 115.75),
        Gated("phong_ma_dong", "Phong Ma Động", -381.75, 35.75, -346.75, 68.25),
        Gated("quy_mon_hoi_lang", "Quỷ Môn Hồi Lang", -232.75, -51.25, -210.75, 102.25),
        Gated("tan_lang", "Tần Lăng", -97.25, -48.75, 99.75, -213.25),
        Gated("thien_su_dong", "Thiên Sư Động", -458.25, -68.75, 49.25, -215.75),
        // Không có cổng riêng: NPC đứng tại vùng; Nhị Long Sơn là rìa trại Sơn Tặc, cách boss Nhị Long Lĩnh hơn 50 m
        Wc3("nhan_mon_quan", "Nhạn Môn Quan", 7104, -25152),
        Wc3("bo_lac_vuong_ky", "Bộ Lạc Vương Kỳ", 3264, -25600),
        Wc3("hanh_hoa_thon", "Hạnh Hoa Thôn", -29248, -28032),
        Wc3("nhi_long_son", "Nhị Long Sơn", -18000, -27400),
        Wc3("long_mon_khach_diem", "Long Môn Khách Điếm", 9024, 9536),
        Wc3("quang_minh_dinh", "Quang Minh Đỉnh", -17664, 17088),
    };

    public static Area? Find(string id) => All.FirstOrDefault(a => a.Id == id);

    public static bool IsCoachman(string? unitId) => unitId is "n01T" or "n01U" or "n0BD" or "n08Z";

    /// <summary>Ô chuyến môn phái / thành không có sẵn ở Xa Phu này, trừ nơi đang đứng: phải đổi xe mới tới được.</summary>
    public static List<int> IndirectSlots(IReadOnlyCollection<int> directSlots, double x, double z)
        => new[] { 8, 9, 65, 1, 2, 3, 4, 5, 6, 7, 66, 673, 756 }
            .Where(id => !directSlots.Contains(id)
                && !XaPhuTeleport.ForSlot(id)!.Points.Any(p => double.Hypot(p.X - x, p.Z - z) <= HereRadius))
            .ToList();
}
