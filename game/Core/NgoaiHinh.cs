using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public enum NgoaiHinhKind { ThuCuoi, DongHanh, NgoaiTrang, VongSang, VuKhi, HieuUngVuKhi }

/// <summary>Một món ngoại hình. Level &gt; 0: mở theo cấp Lịch Duyệt; Medals &gt; 0: đổi một lần bằng Huân Chương Anh Hùng.</summary>
public sealed record NgoaiHinhItem(NgoaiHinhKind Kind, int Id, string Name, int Level, int Medals);

/// <summary>
/// Thú cưỡi theo thứ tự bảng SVS của JASS (Vet). Rise = độ cao người cưỡi (wc3), AnimSpeed = nhịp chân thú,
/// ItemId = vật phẩm thú cưỡi có sẵn trong game (thú của Trại Ngựa không có).
/// </summary>
public sealed record ThuCuoiSpec(int Id, string Name, double Speed, int ReqLevel, int ReqChuyenSinh, int Rise, double AnimSpeed, string? ItemId = null);

/// <summary>Lựa chọn ngoại hình lưu theo nhân vật. Món mở theo cấp không lưu vào Owned.</summary>
public sealed class NgoaiHinhState
{
    public HashSet<string> Owned { get; set; } = new();
    public int Mount { get; set; }
    /// <summary>Thú của Trại Ngựa cưỡi gần nhất, để phím lên thú gọi lại sau khi đã tháo.</summary>
    public int LastMount { get; set; }
    /// <summary>Đang xuống thú: vẫn giữ con đã chọn hoặc đang trang bị nhưng không cưỡi, không nhận tốc chạy.</summary>
    public bool Dismounted { get; set; }
    public int Pet { get; set; }
    public int Aura { get; set; }
    public int Weapon { get; set; }
    public bool Glow { get; set; }
    public List<int> Outfits { get; set; } = new();
}

/// <summary>
/// Bách Thú Trai, Ngoại Trang, Vòng Sáng và Ảo Hóa Vũ Khí. Điều kiện cấp lấy từ JASS (VIP n → Lịch Duyệt n);
/// mốc nạp của sự kiện đổi thành Huân Chương Anh Hùng = mốc / 10. Chỉ thú cưỡi có tác dụng (tốc chạy), còn lại chỉ đổi hình.
/// </summary>
public static class NgoaiHinhRules
{
    public const int MaxOutfits = 4;
    public const int FirstPet = 24;
    /// <summary>Tiền tố id hình đồng hành trong snapshot, theo sau là chỉ số bảng Ar.</summary>
    public const string PetUnitPrefix = "look_";

    public static readonly IReadOnlyList<ThuCuoiSpec> Mounts = new ThuCuoiSpec[]
    {
        new(1, "Đằng Vụ", 200, 30, 0, 70, 1.8, "orig_39_thu_cuoi_dang_vu"),
        new(2, "Hốt Lôi Bác", 250, 70, 0, 70, 1.8, "orig_40_thu_cuoi_hot_loi_bac"),
        new(3, "Hãn Huyết Bảo Mã", 300, 0, 1, 70, 1.8, "orig_41_thu_cuoi_han_huyet_bao_ma"),
        new(4, "Lưu Quang", 350, 0, 2, 70, 1.8, "orig_42_thu_cuoi_luu_quang"),
        new(5, "Ô Vân Đạp Tuyết", 400, 0, 3, 70, 1.8, "orig_43_thu_cuoi_o_van_dap_tuyet"),
        new(6, "Phiêu Vũ", 450, 0, 4, 70, 1.8, "orig_44_thu_cuoi_phieu_vu"),
        new(7, "Xích Thố", 250, 30, 0, 70, 1.8, "mount_xich_tho"),
        new(8, "Hắc Vân", 300, 70, 0, 70, 1.8),
        new(9, "Thiên Lý Truy Phong", 350, 0, 1, 70, 1.8),
        new(10, "Bôn Tiêu", 400, 0, 2, 70, 1.8),
        new(11, "Huyền Lân", 450, 0, 3, 70, 1.8),
        new(12, "Vạn Lý Yên Vân Tráo", 500, 0, 4, 70, 1.8),
        new(13, "Long Mã", 550, 0, 5, 75, 1.3),
        new(14, "Mặc Kỳ Lân", 350, 0, 1, 75, 1.5),
        new(15, "Lưu Vân Kỳ Lân Thú", 450, 0, 3, 70, 1.5),
        new(16, "Ngọc Thố", 390, 0, 2, 60, 1.5, "orig_561_thu_cuoi_ngoc_tho"),
        new(17, "Tam Vĩ Hồ", 440, 0, 3, 75, 1.5, "orig_562_thu_cuoi_tam_vi_ho"),
        new(18, "Dạ Vũ", 550, 0, 5, 80, 1.4),
        new(19, "Tuyết Vũ Lạc Thần", 500, 0, 4, 80, 1.5),
        new(20, "Viêm Lân", 600, 0, 6, 80, 1.5),
        new(21, "Kim Mao Ngưu Bảo Bảo", 400, 0, 2, 95, 1.5),
    };

    // DML theo B2: chỉnh độ cao ngồi của từng dáng nhân vật.
    private static readonly int[] RiderRise = { 0, 60, 50, 0, 0, -30, 55, -40, 50, 50, 50, 60, -75, 50, 60, 50, 60, 50, 50, 60 };

    private static readonly string[] OutfitNames =
    {
        "Tinh Hải Kiếm", "Tuế Nguyệt", "Thiên Vương Kỳ", "U Minh Sa", "Trường Kiếm Đông Doanh", "Lãng Tiểu Trúc", "Khinh Yên Sa",
        "Cánh Ngũ Sắc", "Lãng Khách Mão", "Hỗn Thiên Lăng", "Phá Ma Chùy", "Phù Ngọc Phi Huỳnh", "Bảo Liên", "Kim Mộc Hồ Lô",
        "Bội Đao", "Cổ Kiếm", "Kim Long Quán", "Tề Thiên Chiến Kỳ", "Huyết Tinh Đao Phiên", "Thuần Quân", "Xích Quỷ Diện",
        "Thắng Tà", "Hắc Vũ", "Lục Đạo Quang Cầu", "Trạm Lư", "Tai Hồ Ly", "Đuôi Hồ Ly", "Chiến Kỳ Thiên Hạ Vô Song",
        "Ô Nha Vũ Y", "Huyết Sát", "Hoàng Kim Thần Giáp", "Quân Lâm Miện", "Kim Thiền", "Thanh Liên", "Thiên Dực Khải",
        "Kim Long Khải", "Khai Thiên Tịch Địa", "Thanh Linh Cổ Cầm", "Tinh Huy", "Mũ Rơm", "Nón Lá",
    };
    // Dương: cấp cần có; âm: số huân chương (mốc sự kiện 600 → 60, 200 → 20).
    private static readonly int[] OutfitReq =
    {
        1, 2, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 1, 2, 3, 4, 5, 6, 7, 7, 8, 9, 9, 9, -60, -60, -60,
        10, 10, 10, 9, 8, 10, 11, 11, 11, 11, 11, -20, -20,
    };
    private static readonly string[] AuraNames =
    {
        "Thanh Loan", "Hỏa Diễm", "Thủy Cung", "Lôi Đình", "Tử Mặc", "Đạo Nguyên", "Điệp Vũ", "Thần Đạo", "Vạn Thế",
        "Phi Long", "Thánh Quang", "Kiếm Huyễn", "Thanh Minh",
    };
    private static readonly int[] AuraReq = { 4, 5, 6, 7, 8, 9, 7, 8, 9, 10, 10, 11, 11 };
    private static readonly string[] PetNames =
    {
        "Nại Nại", "Cát Tường", "Hồ Mị Mị", "Hồng Ngư", "Đại Bạch", "Miêu Bảo Bảo", "Nguyệt Hà", "Linh Nhi", "Nguyệt Dao",
        "Trà Diệp Đản (1)", "Trà Diệp Đản (2)", "Lục Nhĩ Mị Hầu", "Mẫu Đơn", "Tiểu Nguyệt", "Tiểu Bảo", "Tiểu Hắc", "Băng Phượng", "Thố Nam Tước",
    };
    private static readonly int[] PetReq = { 1, 2, 3, 4, 5, 6, 7, 8, 9, -20, -20, -100, 10, -20, -50, -80, 11, -100 };
    // Thứ tự bày trong Bách Thú Trai của map gốc.
    private static readonly (int Id, int Req)[] StableReq =
    {
        (7, 3), (8, 4), (9, 5), (10, 6), (11, 7), (12, 8), (13, 9), (18, 10), (20, 11), (14, -40), (15, -80), (19, -100), (21, -50),
    };

    public static readonly IReadOnlyList<NgoaiHinhItem> All = Build();

    private static NgoaiHinhItem[] Build()
    {
        static NgoaiHinhItem Item(NgoaiHinhKind k, int id, string name, int req) => new(k, id, name, Math.Max(0, req), Math.Max(0, -req));
        var l = new List<NgoaiHinhItem>();
        l.AddRange(StableReq.Select(x => Item(NgoaiHinhKind.ThuCuoi, x.Id, Mounts[x.Id - 1].Name, x.Req)));
        l.AddRange(PetNames.Select((n, i) => Item(NgoaiHinhKind.DongHanh, FirstPet + i, n, PetReq[i])));
        l.AddRange(OutfitNames.Select((n, i) => Item(NgoaiHinhKind.NgoaiTrang, i + 1, n, OutfitReq[i])));
        l.AddRange(AuraNames.Select((n, i) => Item(NgoaiHinhKind.VongSang, i + 1, n, AuraReq[i])));
        for (int i = 1; i <= 3; i++) l.Add(Item(NgoaiHinhKind.VuKhi, i, $"Dáng vũ khí {i}", 3 + i));
        l.Add(Item(NgoaiHinhKind.HieuUngVuKhi, 1, "Hiệu ứng vũ khí", 7));
        return l.ToArray();
    }

    public static string KindName(NgoaiHinhKind kind) => kind switch
    {
        NgoaiHinhKind.ThuCuoi => "thú cưỡi", NgoaiHinhKind.DongHanh => "hình dạng đồng hành", NgoaiHinhKind.NgoaiTrang => "ngoại trang",
        NgoaiHinhKind.VongSang => "vòng sáng", _ => "vũ khí",
    };

    public static NgoaiHinhItem? Find(NgoaiHinhKind kind, int id) => All.FirstOrDefault(x => x.Kind == kind && x.Id == id);
    public static ThuCuoiSpec? Mount(int id) => id >= 1 && id <= Mounts.Count ? Mounts[id - 1] : null;
    public static ThuCuoiSpec? MountOfItem(string? itemId) => itemId == null ? null : Mounts.FirstOrDefault(m => m.ItemId == itemId);

    /// <summary>struct991.f6: độ cao người cưỡi (wc3) theo thú và theo nhánh B2.</summary>
    public static int RideHeight(int mountId, int b2) => (Mount(mountId)?.Rise ?? 0) + (b2 >= 0 && b2 < RiderRise.Length ? RiderRise[b2] : 0);

    private static string Key(NgoaiHinhItem i) => $"{i.Kind}:{i.Id}";
    public static bool Unlocked(ProgressionState p, NgoaiHinhItem item) => Unlocked(p, item, LichDuyetRules.Level(p));
    private static bool Unlocked(ProgressionState p, NgoaiHinhItem item, int level) =>
        item.Medals > 0 ? p.NgoaiHinh.Owned.Contains(Key(item)) : level >= item.Level;

    /// <summary>zzJ: thú cần cấp hoặc số lần chuyển sinh; Dương Môn được bớt 10 cấp.</summary>
    public static bool CanRide(CombatEntity hero, ThuCuoiSpec m) => m.ReqChuyenSinh > 0
        ? hero.ChuyenSinh >= m.ReqChuyenSinh
        : hero.Level >= m.ReqLevel - (hero.SectId == "duong_gia" ? 10 : 0);

    public static string RideRequirement(ThuCuoiSpec m) => m.ReqChuyenSinh > 0 ? $"chuyển sinh {m.ReqChuyenSinh}" : $"cấp {m.ReqLevel}";

    /// <summary>Dương Môn chỉ nhận 50% tốc chạy của thú.</summary>
    public static double RideSpeed(CombatEntity hero, ThuCuoiSpec m) => m.Speed * (hero.SectId == "duong_gia" ? .5 : 1);

    /// <summary>Thú của Trại Ngựa đang cưỡi, null nếu chưa chọn hoặc nhân vật chưa đủ điều kiện.</summary>
    public static ThuCuoiSpec? ActiveMount(ProgressionState p, CombatEntity hero) =>
        p.NgoaiHinh.Dismounted ? null : Rideable(p, hero, p.NgoaiHinh.Mount);

    /// <summary>Thú của Trại Ngựa này nếu đã mở và nhân vật đủ điều kiện cưỡi.</summary>
    private static ThuCuoiSpec? Rideable(ProgressionState p, CombatEntity hero, int id) =>
        Find(NgoaiHinhKind.ThuCuoi, id) is { } item && Mount(id) is { } m && Unlocked(p, item) && CanRide(hero, m) ? m : null;

    public static bool IsRiding(ProgressionState p, CombatEntity hero, bool wearsMount) =>
        !p.NgoaiHinh.Dismounted && (wearsMount || ActiveMount(p, hero) != null);

    /// <summary>
    /// Thú sẽ lên khi bấm phím: con đang chọn, rồi thú đang trang bị (Id 0), rồi con cưỡi gần nhất, cuối cùng là con nhanh nhất đang cưỡi được.
    /// null = chưa có con nào.
    /// </summary>
    public static int? MountToRide(ProgressionState p, CombatEntity hero, bool wearsMount)
    {
        if (Rideable(p, hero, p.NgoaiHinh.Mount) is { } chosen) return chosen.Id;
        if (wearsMount) return 0;
        if (Rideable(p, hero, p.NgoaiHinh.LastMount) is { } last) return last.Id;
        return StableReq.Select(x => Rideable(p, hero, x.Id)).Where(m => m != null).MaxBy(m => m!.Speed)?.Id;
    }

    /// <summary>Lên hoặc xuống thú.</summary>
    public static bool ToggleRide(ProgressionState p, CombatEntity hero, bool wearsMount, out string message)
    {
        var s = p.NgoaiHinh;
        if (IsRiding(p, hero, wearsMount))
        {
            s.Dismounted = true;
            message = hero.SectId == "duong_gia" ? "Đã xuống thú. Các chiêu kỵ của Dương Môn cần cưỡi thú mới dùng được." : "Đã xuống thú.";
            return true;
        }
        if (MountToRide(p, hero, wearsMount) is not { } id)
        {
            message = $"Chưa có thú cưỡi. {FirstMountHint}";
            return false;
        }
        s.Dismounted = false;
        if (id > 0) s.Mount = s.LastMount = id;
        message = id > 0 ? $"Đang cưỡi {Mount(id)!.Name}." : "Đang cưỡi thú đã trang bị.";
        return true;
    }

    /// <summary>Cách có con thú đầu tiên của Trại Ngựa.</summary>
    public static string FirstMountHint
    {
        get
        {
            var (id, level) = StableReq[0];
            return $"{Mount(id)!.Name} mở ở Lịch Duyệt cấp {level} và cần {RideRequirement(Mount(id)!)}.";
        }
    }

    public static bool IsActive(ProgressionState p, NgoaiHinhItem item)
    {
        var s = p.NgoaiHinh;
        return item.Kind switch
        {
            NgoaiHinhKind.ThuCuoi => s.Mount == item.Id && !s.Dismounted,
            NgoaiHinhKind.DongHanh => s.Pet == item.Id,
            NgoaiHinhKind.NgoaiTrang => s.Outfits.Contains(item.Id),
            NgoaiHinhKind.VongSang => s.Aura == item.Id,
            NgoaiHinhKind.VuKhi => s.Weapon == item.Id,
            _ => s.Glow,
        };
    }

    /// <summary>Dùng hoặc tháo một món; bấm lại món đang dùng thì tháo.</summary>
    public static bool Toggle(ProgressionState p, CombatEntity hero, NgoaiHinhKind kind, int id, out string message)
    {
        if (Find(kind, id) is not { } item) { message = "Không có món ngoại hình này."; return false; }
        var s = p.NgoaiHinh;
        bool on = !IsActive(p, item);
        if (on)
        {
            if (!Unlocked(p, item))
            {
                message = item.Medals > 0 ? $"Cần đổi {item.Name} bằng {item.Medals} Huân Chương Anh Hùng trước." : $"Cần Lịch Duyệt cấp {item.Level} để dùng {item.Name}.";
                return false;
            }
            if (kind == NgoaiHinhKind.ThuCuoi && Mount(id) is { } m && !CanRide(hero, m))
            {
                message = $"{m.Name} cần {RideRequirement(m)}.";
                return false;
            }
            if (kind == NgoaiHinhKind.NgoaiTrang && s.Outfits.Count >= MaxOutfits)
            {
                message = $"Chỉ mặc cùng lúc tối đa {MaxOutfits} ngoại trang. Hãy tháo bớt một món.";
                return false;
            }
        }
        switch (kind)
        {
            case NgoaiHinhKind.ThuCuoi:
                s.Mount = on ? id : 0;
                s.LastMount = id;
                s.Dismounted = false;
                break;
            case NgoaiHinhKind.DongHanh: s.Pet = on ? id : 0; break;
            case NgoaiHinhKind.VongSang: s.Aura = on ? id : 0; break;
            case NgoaiHinhKind.VuKhi: s.Weapon = on ? id : 0; break;
            case NgoaiHinhKind.HieuUngVuKhi: s.Glow = on; break;
            default: s.Outfits = on ? s.Outfits.Append(id).ToList() : s.Outfits.Where(x => x != id).ToList(); break;
        }
        message = on ? $"Đang dùng {item.Name}." : $"Đã tháo {item.Name}.";
        return true;
    }

    /// <summary>Tháo toàn bộ ngoại trang.</summary>
    public static bool ClearOutfits(ProgressionState p, out string message)
    {
        bool any = p.NgoaiHinh.Outfits.Count > 0;
        p.NgoaiHinh.Outfits = new List<int>();
        message = any ? "Đã tháo hết ngoại trang." : "Không mặc ngoại trang nào.";
        return any;
    }

    public static bool Buy(ProgressionState p, NgoaiHinhKind kind, int id, out string message)
    {
        if (Find(kind, id) is not { Medals: > 0 } item) { message = "Món này mở theo cấp Lịch Duyệt, không đổi bằng huân chương."; return false; }
        if (Unlocked(p, item)) { message = $"Đã sở hữu {item.Name}."; return false; }
        if (p.HeroMedals < item.Medals) { message = $"Cần {item.Medals} Huân Chương Anh Hùng, đang có {p.HeroMedals}."; return false; }
        p.HeroMedals -= item.Medals;
        p.NgoaiHinh.Owned.Add(Key(item));
        message = $"Đã đổi {item.Name} với {item.Medals} Huân Chương Anh Hùng.";
        return true;
    }

    /// <summary>Hình đang hiện của nhân vật, chỉ gồm các món còn đủ điều kiện. Thú của Trại Ngựa thay thú đang trang bị.</summary>
    public static NgoaiHinhLook LookOf(ProgressionState p, CombatEntity hero, string? mountItemId)
    {
        int level = LichDuyetRules.Level(p);
        var s = p.NgoaiHinh;
        int Keep(NgoaiHinhKind kind, int id) => Find(kind, id) is { } item && Unlocked(p, item, level) ? id : 0;
        return new NgoaiHinhLook(
            s.Dismounted ? 0 : ActiveMount(p, hero)?.Id ?? MountOfItem(mountItemId)?.Id ?? 0,
            Keep(NgoaiHinhKind.VongSang, s.Aura), Keep(NgoaiHinhKind.VuKhi, s.Weapon),
            s.Glow && Keep(NgoaiHinhKind.HieuUngVuKhi, 1) > 0,
            s.Outfits.Distinct().Where(o => Keep(NgoaiHinhKind.NgoaiTrang, o) > 0).Take(MaxOutfits).ToArray());
    }

    /// <summary>Hình dạng đồng hành đang chọn (chỉ số bảng Ar), 0 = hình gốc.</summary>
    public static int PetOf(ProgressionState p) =>
        Find(NgoaiHinhKind.DongHanh, p.NgoaiHinh.Pet) is { } item && Unlocked(p, item) ? item.Id : 0;

    /// <summary>Tên các món mở ở đúng cấp này, gom theo loại, để hiện trong bảng quyền lợi.</summary>
    public static IEnumerable<string> UnlocksAt(int level) => All.Where(i => i.Level == level && i.Medals == 0)
        .GroupBy(i => KindName(i.Kind)).Select(g => $"Mở {g.Key}: {string.Join(", ", g.Select(i => i.Name))}");
}

/// <summary>Hình nhân vật gửi cho mọi người trong phòng, dạng "thú.vòng.vũ khí.hiệu ứng.món,món" (không chứa '|' hay ';').</summary>
public sealed record NgoaiHinhLook(int Mount, int Aura, int Weapon, bool Glow, int[] Outfits)
{
    public static readonly NgoaiHinhLook None = new(0, 0, 0, false, Array.Empty<int>());

    public string Encode() => Mount == 0 && Aura == 0 && Weapon == 0 && !Glow && Outfits.Length == 0
        ? "" : $"{Mount}.{Aura}.{Weapon}.{(Glow ? 1 : 0)}.{string.Join(',', Outfits)}";

    public static NgoaiHinhLook Parse(string? text)
    {
        var f = (text ?? "").Split('.');
        if (f.Length != 5) return None;
        static int N(string x) => int.TryParse(x, out int v) ? Math.Max(0, v) : 0;
        return new(N(f[0]), N(f[1]), N(f[2]), f[3] == "1",
            f[4].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(N).Where(x => x > 0).Take(NgoaiHinhRules.MaxOutfits).ToArray());
    }
}
