using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public enum ChuyenSinhPath
{
    None = 0,
    Long,  // Thiên Long — cân bằng/ngoại công
    Phung, // Phượng Hoàng — nội công/tốc độ xuất chiêu
    Ho,    // Hổ Tử — sinh lực, nội lực, vô cụ
    Quy    // Ưng Tử — giữ mã Quy cho bản lưu cũ
}

public sealed class ProgressionState
{
    public int ChuyenSinh { get; set; } = 0; // 0 .. 12
    public ChuyenSinhPath CsPath { get; set; } = ChuyenSinhPath.None;
    public int SuMonLevel { get; set; } = 1;
    public int SuMonPoints { get; set; } = 0;
    public int DanhVong { get; set; } = 0;
    public int TichLuy { get; set; } = 0;        // Tích lũy Tàng Kiếm
    public int TuQuangPoints { get; set; } = 0;  // Tích lũy Tử Quang Các
    public Dictionary<string, int> CraftResources { get; set; } = new();
    public int MilitaryRank { get; set; }
    public int MilitaryExchanges { get; set; }
    public RepeatableQuestState Repeatable { get; set; } = new();
    /// <summary>Nhiệm vụ cốt truyện (JASS lY / E9 / m8 theo chuỗi), trừ chuỗi 15 nằm trong Repeatable.</summary>
    public StoryQuestState Story { get; set; } = new();
    /// <summary>Hiệp Khách Hành (ly / lT / lQ / l5).</summary>
    public HiepKhachHanhState HiepKhach { get; set; } = new();
    /// <summary>Cổ Mẫu (Ngũ Độc Cổ Sư): hệ, độ đói khát, số Cổ.</summary>
    public CoMauState CoMau { get; set; } = new();
    /// <summary>Linh Điêu (Thúy Yên Linh Nữ): cấp, độ đói khát, ngũ hành.</summary>
    public LinhDieuState LinhDieu { get; set; } = new();
    /// <summary>Khám phá của nội dung "Mở rộng": điểm đã tìm thấy, vùng đã tới, trang mật tịch.</summary>
    public ExplorationState Exploration { get; set; } = new();
    public Dictionary<string,int> GatherLevels { get; set; } = new();
    public Dictionary<string,int> GatherExperience { get; set; } = new();
    public Dictionary<int, int> MilitarySupplies { get; set; } = new();
    public int CongTrang { get; set; } = 0;      // Công trạng Chiến Trường (Đô Thống = 50000...)
    public int QuanCong { get; set; } = 0;       // Quân công
    public int HiepNghia { get; set; } = 0;      // Điểm Hiệp Nghĩa
    public int MocNhanPoints { get; set; } = 0;  // Tích lũy Mộc Nhân
    public int EventPoints { get; set; } = 0;    // Điểm Sự Kiện
    public Guid ActivityMatchId { get; set; }
    /// <summary>Số quái đã hạ chưa đủ đổi thành 1 điểm hoạt bát (0..15).</summary>
    public int ActivityKills { get; set; }
    /// <summary>Số vòng hoạt bát đã hoàn thành; vòng đang chơi là số này + 1.</summary>
    public int HoatBatCycles { get; set; }
    /// <summary>Huân Chương Anh Hùng đã đủ điểm nhưng chưa tới NPC nhận: 1 mỗi 100 điểm hoạt bát, không giới hạn.</summary>
    public int HeroMedalsPending { get; set; }
    public int HeroMedals { get; set; }
    /// <summary>wi: Hiệp Nghĩa Chi Chứng — Vsl cộng 10 mỗi khi điểm hoạt bát vượt thêm một mốc 100.
    /// Dùng để đổi thưởng ở Hoàn Nhan Y Y (z1i). Khác HiepNghia (cL[6], trần 180000).</summary>
    public int HiepNghiaChiChung { get; set; }

    public void EnterActivityMatch(Guid matchId)
    {
        if (matchId == Guid.Empty) throw new ArgumentException(nameof(matchId));
        if (ActivityMatchId == matchId) return;
        TotalHoatBat = Math.Max(TotalHoatBat, HoatBat);
        // Save cũ có thể dừng ở lúc đã nhận đủ rương của trận.
        if (ClaimedRewards.Contains(HoatBatRules.ClaimKey(HoatBatRules.CycleLength))) HoatBatRules.StartNextCycle(this);
        ActivityMatchId = matchId;
        Repeatable.EnterMatch(matchId);
        KyTran.EnterMatch();
    }

    public string ClaimHeroMedal()
    {
        if (HeroMedalsPending <= 0)
            return $"Chưa có huân chương để nhận, cần thêm {100 - HoatBat % 100} điểm hoạt bát.";
        int count = Math.Min(HeroMedalsPending, int.MaxValue - HeroMedals);
        if (count == 0) return "Không thể cộng thêm huân chương.";
        HeroMedals += count;
        HeroMedalsPending -= count;
        return $"Nhận {count} Huân Chương Anh Hùng, tổng {HeroMedals}.";
    }

    public NgoaiHinhState NgoaiHinh { get; set; } = new();
    public KyTranState KyTran { get; set; } = new();
    public Dictionary<int,int> GemStock { get; set; } = new();
    public long TotalHoatBat { get; set; }
    public int HoatBat { get; set; } = 0;        // Điểm trong vòng hoạt bát hiện tại, giữ qua các lần chơi
    public int NguSacChiTinh { get; set; } = 0;  // Ngũ Sắc Chi Tinh
    /// <summary>Gk: Ngọn Lửa đã tích theo màu 1..5 (Thánh Hỏa Đàn).</summary>
    public Dictionary<int, int> ThanhHoaFlames { get; set; } = new();
    /// <summary>cD: Túi Dụng Cụ 1..8 (Yến Tiệc Bang Hội).</summary>
    public Dictionary<int, int> ToolBag { get; set; } = new();
    /// <summary>cu: Lệnh Bài Bang Hội.</summary>
    public int GuildTokens { get; set; }
    public long ChanKhi { get; set; } = 0;

    public int GetPoint(string key) => key switch
    {
        "tang_kiem" => TichLuy,
        "tu_quang" => TuQuangPoints,
        "cong_trang" => CongTrang,
        "quan_cong" => QuanCong,
        "su_mon" => SuMonPoints,
        "hiep_nghia" => HiepNghia,
        "ngan_quy" => (int)Math.Min(int.MaxValue, GuildFund),
        "hoat_bat" => HoatBat,
        "moc_nhan" => MocNhanPoints,
        "su_kien" => EventPoints,
        "ngu_sac" => NguSacChiTinh,
        _ => TichLuy
    };

    public void AddPoint(string key, int delta)
    {
        if (delta == 0) return;
        switch (key)
        {
            case "tang_kiem": TichLuy = Math.Max(0, TichLuy + delta); break;
            case "tu_quang": TuQuangPoints = Math.Max(0, TuQuangPoints + delta); break;
            case "cong_trang":
                CongTrang = (int)Math.Clamp((long)CongTrang + delta, 0, 450000);
                MilitaryRank = CongTrang switch {
                    >= 450000 => 6, >= 300000 => 5, >= 150000 => 4,
                    >= 50000 => 3, >= 20000 => 2, >= 10000 => 1, _ => 0
                };
                break;
            case "quan_cong": QuanCong = Math.Max(0, QuanCong + delta); break;
            case "su_mon": SuMonPoints = Math.Max(0, SuMonPoints + delta); break;
            case "hiep_nghia": HiepNghia = Math.Max(0, HiepNghia + delta); break;
            case "ngan_quy": GuildFund = Math.Max(0, GuildFund + delta); break;
            case "hoat_bat":
                long previous = Math.Max(TotalHoatBat, HoatBat);
                int gain = Math.Max(0, delta);
                TotalHoatBat = Math.Min(previous, long.MaxValue - gain) + gain;
                int hundredsBefore = HoatBat / 100;
                HoatBat = (int)Math.Clamp((long)HoatBat + delta, 0, int.MaxValue);
                // S2W: cứ đủ 100 điểm thì wi += 10. Độ dài vòng chia hết cho 100 nên phần dư không mất khi sang vòng.
                int crossed = HoatBat / 100 - hundredsBefore;
                if (delta > 0 && crossed > 0)
                {
                    HiepNghiaChiChung = (int)Math.Min(int.MaxValue, (long)HiepNghiaChiChung + (long)crossed * HoatBatRules.ChiChungPer100);
                    HeroMedalsPending = (int)Math.Min(int.MaxValue, (long)HeroMedalsPending + crossed);
                }
                break;
            case "moc_nhan": MocNhanPoints = Math.Max(0, MocNhanPoints + delta); break;
            case "su_kien": EventPoints = Math.Max(0, EventPoints + delta); break;
            case "ngu_sac": NguSacChiTinh = Math.Max(0, NguSacChiTinh + delta); break;
            default: TichLuy = Math.Max(0, TichLuy + delta); break;
        }
    }

    public bool TrySpendPoint(string key, int amount)
    {
        if (amount <= 0) return true;
        if (GetPoint(key) < amount) return false;
        AddPoint(key, -amount);
        return true;
    }

    // Hoá Cảnh (unlocks at Lv100, 6 levels x 10 meridians)
    public int HoaCanhLevel { get; set; } = 0;    // 0 .. 6
    public int HoaCanhMeridian { get; set; } = 0; // 0 .. 10
    public long HoaCanhExp { get; set; } = 0;

    // Kinh Mạch (4 đại mạch x 15 huyệt = 60 huyệt vị, 6 cảnh giới Đan Điền, tối đa 201 điểm)
    public int KinhMachPoints { get; set; } = 0;
    public int TotalKinhMachPointsEarned { get; set; } = 0;
    public long DanDienChanKhi { get; set; } = 0;
    public long KhiHaiCap { get; set; } = KinhMachCatalog.InitialKhiHaiCap;
    public int DanDienRealm { get; set; } = 1; // 1 (Võ Giả) .. 6 (Võ Thánh)
    public Dictionary<string, int> Acupoints { get; set; } = new(); // "nham_1".."xung_15" -> 1..6
    public Dictionary<string, int> KinhMachItemUses { get; set; } = new();

    // Kim Xà (Lv1..9: Cloak, Boots, Badge)
    public KimXaPiece[] KimXa { get; set; } = { new(), new(), new() };
    public int KimXaTier
    {
        get => KimXa.All(x => x.School == KimXa[0].School) ? KimXa.Min(x => x.Tier) : 0;
        set
        {
            // Legacy saves stored a set tier without a school. Preserve set bonuses only.
            if (value > 0 && KimXa.All(x => x.Tier == 0))
                KimXa = Enumerable.Repeat(new KimXaPiece(Math.Min(9,value)),3).ToArray();
        }
    }

    // Bang Hội (Lv1..10)
    public string GuildName { get; set; } = "";
    public Dictionary<string,DateTimeOffset> GuildBoostUntil { get; set; } = new();
    public int GuildLevel { get; set; } = 1;
    // wAkg: all 99 K2 rows sum to 10 at offsets 13/14; zlx gives 18 - 10.
    public int? GuildDaTauFactor { get; set; } = 8;
    public int GuildMemberBonus { get; set; } = 8;
    public int GuildMemberWeight { get; set; }
    public int GuildMemberDivisor { get; set; } = 10;
    public long GuildFund { get; set; } = 0;

    // Mật Tịch & Danh Hiệu
    public List<string> UnlockedTitles { get; set; } = new();
    public string ActiveTitle { get; set; } = "";
    public int TranPhaiBookLevel { get; set; } = 0; // CS4+
    /// <summary>Bậc Mật Tịch môn phái (map gốc qL: 0 = chưa có, 1 = Sơ Cấp, 2 = Cao Cấp).</summary>
    public HashSet<int> JianghuTomes { get; set; } = new();
    /// <summary>Mật Tịch Giang Hồ: cấp từng cuốn (map gốc Ni[c8], 1..10). Cuốn có trong JianghuTomes mà thiếu ở đây coi là cấp 1.</summary>
    public Dictionary<int, int> JianghuTomeLevels { get; set; } = new();
    /// <summary>Cuốn Mật Tịch Giang Hồ đang dùng (map gốc DPI, 0 = không).</summary>
    public int JianghuEquipped { get; set; }
    /// <summary>Danh hiệu đã kích hoạt (D32), xem TitleRules.</summary>
    public List<int> Titles { get; set; } = new();
    /// <summary>SDK: danh hiệu đang hiển thị (0 = tắt).</summary>
    public int DisplayTitle { get; set; }
    /// <summary>wL − FD: số lần vượt qua phụ bản.</summary>
    public int DungeonClears { get; set; }
    /// <summary>Ah: tự động nuôi dưỡng Cây Tứ Linh (thiết lập ô 8 của map gốc).</summary>
    public bool TuLinhAuto { get; set; }
    public int MatTichTier { get; set; } = 0;
    /// <summary>Cấp tu luyện Mật Tịch môn phái (map gốc qV: 0..100). Mỗi 10 cấp mở 1 tầng kỹ năng ô 14.</summary>
    public int MatTichLevel { get; set; } = 0;
    public int MatTichChanceBonus { get; set; }
    public int MatTichPower { get; set; }
    public bool UsedAncientGinseng { get; set; }
    public int BatBaoUses { get; set; }
    public CompanionTraining CompanionTraining { get; set; } = new();
    public List<CompanionEssence> CompanionEssences { get; set; } = new();
    /// <summary>Cấp kỹ năng ô 14 theo JASS oJ0mi: DMp = qV / 10; nếu qL == 2 thì DMp = 10.</summary>
    public int MatTichSkillLevel => MatTichTier >= 2 ? 10 : Math.Clamp(MatTichLevel / 10, 0, 10);
    /// <summary>Tầng phụ Mật Tịch Cao Cấp theo JASS oJ0mi: rl[lk] = qV / 10 khi qL == 2 (0..10).</summary>
    public int MatTichCaoCapLevel => MatTichTier >= 2 ? Math.Clamp(MatTichLevel / 10, 0, 10) : 0;
    public HashSet<string> ClaimedRewards { get; set; } = new();
    /// <summary>Tầng Yêu Tháp đã thông quan nhưng chưa nhận thưởng ở Diệp Tử Thu.</summary>
    public List<int> YeuThapPending { get; set; } = new();
    /// <summary>S2y: số tầng Yêu Tháp đã vượt trong lượt leo hiện tại (tính theo chủ phòng).</summary>
    public int YeuThapCleared { get; set; }
    /// <summary>SzA: sát lục chi khí của phòng, theo nửa đạo (xem SatLucRules).</summary>
    public int SatLucChiKhi { get; set; }
    /// <summary>Yếu quyết đã nâng Cao Cấp (map gốc qn == 2), theo chỉ số 1..12.</summary>
    public List<int> YeuQuyetCaoCap { get; set; } = new();
    /// <summary>Yếu quyết đang khảm vào 5 ô mật tịch (map gốc ql[1..5]; 0 = trống).</summary>
    public List<int> YeuQuyetSlots { get; set; } = new();

    private const long HoaCanhExpRatio = 100;

    public static long ExpRequiredForLevel(int level) => 100L * level * level;

    public bool AddExp(CombatEntity hero, long amount, out int levelsGained)
    {
        levelsGained = 0;
        if (hero.Level >= 100)
        {
            // Vs7: ở cấp 100, cứ 100 kinh nghiệm thành 1 kinh nghiệm Hoá Cảnh; phần đổi được phải lớn hơn 1.
            long converted = amount / HoaCanhExpRatio;
            if (converted > 1) HoaCanhExp += converted;
            return true;
        }

        hero.Exp += amount;
        while (hero.Level < 100 && hero.Exp >= ExpRequiredForLevel(hero.Level))
        {
            hero.Exp -= ExpRequiredForLevel(hero.Level);
            hero.Level++;
            hero.Potentials.UnspentPoints += 4;
            hero.SkillPoints += 1;
            levelsGained++;
        }
        return levelsGained > 0;
    }

    public bool TryAdvanceHoaCanh(CombatEntity hero, Inventory inv, out string message)
    {
        if (hero.Level < 100 && ChuyenSinh == 0) { message = "Hoá Cảnh mở khi đạt cấp 100."; return false; }
        if (HoaCanhLevel >= 6) { message = "Đã đạt Hoá Cảnh tối đa (Cấp 6)."; return false; }
        if (HoaCanhMeridian >= 10) { message = "Dùng Hồi Tiên Đơn để tăng cấp Hóa Cảnh."; return false; }
        long needExp = 5000L * (HoaCanhLevel + 1);
        if (HoaCanhExp < needExp) { message = $"Cần {needExp} kinh nghiệm Hoá Cảnh."; return false; }

        HoaCanhExp -= needExp;
        HoaCanhMeridian++;
        message = HoaCanhMeridian == 10 ? "Đã mở đủ 10 mạch. Dùng Hồi Tiên Đơn để tăng cấp Hóa Cảnh."
            : $"Đột phá Hoá Cảnh thành công: Cấp {HoaCanhLevel}, Mạch {HoaCanhMeridian}/10.";
        return true;
    }

    public bool TryChuyenSinh(CombatEntity hero, ChuyenSinhPath path, out string message)
    {
        if (ChuyenSinh >= 12) { message = "Đã đạt Chuyển Sinh tối đa (CS12)."; return false; }
        if (hero.Level != 100) { message = "Cần đạt cấp 100 để Chuyển Sinh."; return false; }

        ChuyenSinh++;
        hero.ChuyenSinh = ChuyenSinh;
        if (CsPath == ChuyenSinhPath.None) CsPath = path == ChuyenSinhPath.None ? ChuyenSinhPath.Long : path;
        hero.Level = 40; // Per wiki: về cấp 40
        hero.Exp = 0;
        int addedKm = AddKinhMachPoints(KinhMachCatalog.PointsPerChuyenSinh);
        UnlockedTitles.Add($"Chuyển Sinh {ChuyenSinh}");
        message = $"Chuyển Sinh {ChuyenSinh} ({CsPath}) thành công! Về cấp 40, nhận +{addedKm} điểm Kinh Mạch.";
        return true;
    }

    public int AddKinhMachPoints(int amount)
    {
        if (amount <= 0) return 0;
        NormalizeKinhMachState();
        int totalNow = Math.Max(TotalKinhMachPointsEarned, KinhMachPoints + Acupoints.Values.Sum());
        int canAdd = Math.Max(0, KinhMachCatalog.MaxTotalKinhMachPoints - totalNow);
        int actual = Math.Min(amount, canAdd);
        if (actual <= 0) return 0;
        TotalKinhMachPointsEarned = totalNow + actual;
        KinhMachPoints += actual;
        return actual;
    }

    public void NormalizeKinhMachState()
    {
        if (KhiHaiCap < KinhMachCatalog.InitialKhiHaiCap)
            KhiHaiCap = KinhMachCatalog.InitialKhiHaiCap;
        if (KhiHaiCap > KinhMachCatalog.MaxKhiHaiCap)
            KhiHaiCap = KinhMachCatalog.MaxKhiHaiCap;
        if (DanDienChanKhi < 0) DanDienChanKhi = 0;
        if (DanDienChanKhi > KhiHaiCap) DanDienChanKhi = KhiHaiCap;
        DanDienRealm = KinhMachCatalog.ComputeDanDienRealm(DanDienChanKhi);

        // Di trú save cũ (các khóa huyệt vị mẫu như "bach_hoi", "an_duong"...) → hoàn trả điểm
        var legacyKeys = Acupoints.Keys.Where(k => !KinhMachCatalog.ById.ContainsKey(k)).ToList();
        if (legacyKeys.Count > 0)
        {
            int refund = 0;
            foreach (var k in legacyKeys)
            {
                refund += Math.Max(0, Acupoints[k]);
                Acupoints.Remove(k);
            }
            KinhMachPoints += refund;
        }

        int inferredTotal = KinhMachPoints + Acupoints.Values.Sum();
        if (TotalKinhMachPointsEarned < inferredTotal)
            TotalKinhMachPointsEarned = Math.Min(KinhMachCatalog.MaxTotalKinhMachPoints, inferredTotal);
    }

    /// <summary>Cảnh giới sẽ lên nếu dung nạp lần này được; null nếu không lên cảnh giới.</summary>
    public int? RealmAfterAbsorb(bool bulk)
    {
        NormalizeKinhMachState();
        long step = Math.Min(bulk ? KinhMachCatalog.AbsorbStepBulk : KinhMachCatalog.AbsorbStepNormal, KhiHaiCap - DanDienChanKhi);
        if (step <= 0 || ChanKhi < step) return null;
        int realm = KinhMachCatalog.ComputeDanDienRealm(DanDienChanKhi + step);
        return realm > DanDienRealm ? realm : null;
    }

    public bool TryAbsorbChanKhi(bool bulk, out string message)
    {
        NormalizeKinhMachState();
        if (DanDienChanKhi >= KhiHaiCap)
        {
            message = KhiHaiCap >= KinhMachCatalog.MaxKhiHaiCap
                ? $"Đan Điền đã đạt giới hạn tối đa ({KinhMachCatalog.MaxKhiHaiCap:N0} chân khí)."
                : "Khí hải đã đầy! Dùng Kinh Mạch Đồng/Ngân/Kim Nhân để mở rộng khí hải.";
            return false;
        }

        long remainingCap = KhiHaiCap - DanDienChanKhi;
        long step = bulk
            ? Math.Min(KinhMachCatalog.AbsorbStepBulk, remainingCap)
            : Math.Min(KinhMachCatalog.AbsorbStepNormal, remainingCap);

        // Bản gốc (mW93w): nạp theo bội số FZ (25.000), bấm thường cần đủ 50.000 (hoặc phần còn lại)
        if (ChanKhi < step)
        {
            message = $"Không đủ chân khí (cần {step:N0}, hiện có {ChanKhi:N0}).";
            return false;
        }

        int oldRealm = DanDienRealm;
        ChanKhi -= step;
        DanDienChanKhi += step;
        DanDienRealm = KinhMachCatalog.ComputeDanDienRealm(DanDienChanKhi);

        if (DanDienRealm > oldRealm)
        {
            var r = KinhMachCatalog.GetRealmDef(DanDienRealm);
            message = $"Dung nạp {step:N0} chân khí — Đột phá cảnh giới Đan Điền: {r.Name} (tầng {DanDienRealm}/6)!";
        }
        else
        {
            message = $"Đã dung nạp {step:N0} chân khí vào Đan Điền ({DanDienChanKhi:N0} / {KhiHaiCap:N0}).";
        }
        return true;
    }

    public bool TryExpandKhiHai(long bonus, out string message)
    {
        NormalizeKinhMachState();
        if (bonus <= 0) { message = "Lượng mở rộng không hợp lệ."; return false; }
        if (KhiHaiCap >= KinhMachCatalog.MaxKhiHaiCap)
        {
            message = $"Khí hải đã đạt giới hạn tối đa ({KinhMachCatalog.MaxKhiHaiCap:N0} chân khí).";
            return false;
        }
        KhiHaiCap = Math.Min(KinhMachCatalog.MaxKhiHaiCap, KhiHaiCap + bonus);
        message = $"Khí hải đã mở rộng giới hạn đến {KhiHaiCap:N0} chân khí!";
        return true;
    }

    public bool TryUseKinhMachPointItem(string itemId, int maxUses, out string message)
    {
        NormalizeKinhMachState();
        int used = KinhMachItemUses.GetValueOrDefault(itemId, 0);
        if (used >= maxUses)
        {
            message = $"Vật phẩm này chỉ có thể sử dụng tối đa {maxUses} lần!";
            return false;
        }
        int added = AddKinhMachPoints(KinhMachCatalog.PointsPerItem);
        if (added <= 0)
        {
            message = $"Đã đạt giới hạn tối đa {KinhMachCatalog.MaxTotalKinhMachPoints} điểm Kinh Mạch.";
            return false;
        }
        KinhMachItemUses[itemId] = used + 1;
        message = $"Sử dụng vật phẩm, tăng {added} điểm Kinh Mạch!";
        return true;
    }

    public bool TryUpgradeAcupoint(string acupointId, out string message)
    {
        NormalizeKinhMachState();
        if (!KinhMachCatalog.ById.TryGetValue(acupointId, out var def))
        {
            message = $"Huyệt vị không tồn tại: {acupointId}.";
            return false;
        }
        if (KinhMachPoints <= 0)
        {
            message = "Cần 1 điểm Kinh Mạch!";
            return false;
        }
        int cur = Acupoints.GetValueOrDefault(acupointId, 0);
        if (cur >= KinhMachCatalog.MaxAcupointLevel)
        {
            message = $"{def.Name} đã đạt tầng tối đa (6/6).";
            return false;
        }
        int nextLevel = cur + 1;
        if (DanDienRealm < nextLevel)
        {
            var reqRealm = KinhMachCatalog.GetRealmDef(nextLevel);
            message = $"Cần nâng cấp cảnh giới Đan Điền lên {reqRealm.Name} (tầng {nextLevel})!";
            return false;
        }
        if (!KinhMachCatalog.MeetsPrerequisites(def, Acupoints, nextLevel))
        {
            message = $"Cần đả thông {KinhMachCatalog.FormatPrereqHint(def, nextLevel)}!";
            return false;
        }

        KinhMachPoints--;
        Acupoints[acupointId] = nextLevel;
        message = $"Đả thông {def.Name} lên tầng {nextLevel}/6.";
        return true;
    }

    public bool TryResetKinhMach(out string message)
    {
        NormalizeKinhMachState();
        int spent = Acupoints.Values.Sum();
        if (spent <= 0)
        {
            message = "Chưa có huyệt vị nào được đả thông để tẩy điểm.";
            return false;
        }
        Acupoints.Clear();
        KinhMachPoints += spent;
        message = $"Đã tẩy điểm Kinh Mạch và hoàn trả {spent} điểm!";
        return true;
    }

    public List<StatModifier> GetProgressionModifiers(string? sectId = null, string? branchId = null)
    {
        var mods = new List<StatModifier>();
        mods.AddRange(CompanionTraining.Modifiers());
        if (UsedAncientGinseng)
            foreach (var key in new[] { StatKey.SucManh, StatKey.NoiCong, StatKey.ThanPhap, StatKey.GanCot })
                mods.Add(new StatModifier("nhan_sam_van_nam", key, 100));
        mods.AddRange(JianghuTomeRules.Modifiers(this));
        mods.AddRange(TitleRules.Modifiers(this));
        if (ChuyenSinh > 0)
        {
            // Theo bản gốc z1K (war3map.deob.j:91097): mọi hướng +35*CS cả 4 tiềm năng + hiệu ứng theo nhánh
            int allPot = 35 * ChuyenSinh;
            mods.Add(new StatModifier("chuyensinh", StatKey.SucManh, allPot));
            mods.Add(new StatModifier("chuyensinh", StatKey.GanCot, allPot));
            mods.Add(new StatModifier("chuyensinh", StatKey.NoiCong, allPot));
            mods.Add(new StatModifier("chuyensinh", StatKey.ThanPhap, allPot));
            switch (CsPath)
            {
                case ChuyenSinhPath.Long:
                    mods.Add(new StatModifier("chuyensinh", StatKey.TangStNgoaiPct, 0.16 + 0.06 * ChuyenSinh));
                    mods.Add(new StatModifier("chuyensinh", StatKey.TangStNoiPct, 0.16 + 0.06 * ChuyenSinh));
                    mods.Add(new StatModifier("chuyensinh", StatKey.ChinhXacPct, 0.06 + 0.04 * ChuyenSinh)); // JASS 91110: Od
                    break;
                case ChuyenSinhPath.Phung:
                    mods.Add(new StatModifier("chuyensinh", StatKey.TiLePhatDongPhuPct, 0.08 + 0.02 * ChuyenSinh));
                    mods.Add(new StatModifier("chuyensinh", StatKey.TocDoXuatChieuPct, 0.16 + 0.04 * ChuyenSinh));
                    break;
                case ChuyenSinhPath.Ho:
                    mods.Add(new StatModifier("chuyensinh", StatKey.MaxHpPct, 0.12 + 0.04 * ChuyenSinh));
                    mods.Add(new StatModifier("chuyensinh", StatKey.MaxMpPct, 0.12 + 0.04 * ChuyenSinh));
                    mods.Add(new StatModifier("chuyensinh", StatKey.VoCuPct, 0.06 + 0.04 * ChuyenSinh));
                    break;
                case ChuyenSinhPath.Quy:
                    mods.Add(new StatModifier("chuyensinh", StatKey.PhaDichPct, 0.06 + 0.04 * ChuyenSinh));
                    mods.Add(new StatModifier("chuyensinh", StatKey.ControlRateReducePct, 0.06 + 0.04 * ChuyenSinh));
                    break;
            }
        }
        if (HoaCanhLevel > 0 || HoaCanhMeridian > 0)
        {
            // Theo bản gốc zGL (war3map.deob.j:110016):
            // Mạch 1: +4000 MaxHp | Mạch 2: +5% Vô cụ | Mạch 9: +8% ST Ngoại/Nội | Mạch 10: +5% Phá địch | Đột phá cấp: +5% Giảm ST Ngoại/Nội
            int m1 = HoaCanhLevel + (HoaCanhMeridian >= 1 ? 1 : 0);
            int m2 = HoaCanhLevel + (HoaCanhMeridian >= 2 ? 1 : 0);
            int m9 = HoaCanhLevel + (HoaCanhMeridian >= 9 ? 1 : 0);
            int m10 = HoaCanhLevel + (HoaCanhMeridian >= 10 ? 1 : 0);
            if (m1 > 0) mods.Add(new StatModifier("hoacanh", StatKey.MaxHp, m1 * 4000));
            if (m2 > 0) mods.Add(new StatModifier("hoacanh", StatKey.VoCuPct, m2 * 0.05));
            if (m9 > 0)
            {
                mods.Add(new StatModifier("hoacanh", StatKey.TangStNgoaiPct, m9 * 0.08));
                mods.Add(new StatModifier("hoacanh", StatKey.TangStNoiPct, m9 * 0.08));
            }
            if (m10 > 0) mods.Add(new StatModifier("hoacanh", StatKey.PhaDichPct, m10 * 0.05));
            if (HoaCanhLevel > 0)
            {
                mods.Add(new StatModifier("hoacanh", StatKey.GiamStNgoaiPct, HoaCanhLevel * 0.05));
                mods.Add(new StatModifier("hoacanh", StatKey.GiamStNoiPct, HoaCanhLevel * 0.05));
            }
        }
        if (Acupoints.Count > 0)
        {
            mods.AddRange(KinhMachCatalog.BuildModifiers(Acupoints, sectId, branchId));
        }
        mods.AddRange(KimXaRule.Modifiers(KimXa,KimXaTier));
        // Cộng tiềm năng từ cấp tu luyện Mật Tịch theo JASS z_7: floor(qH * 0.5 * lx), lx = qV (Sơ Cấp) hoặc 100 + qV (Cao Cấp).
        if (MatTichTier > 0 && MatTichLevel > 0)
        {
            int lx = MatTichTier >= 2 ? 100 + MatTichLevel : MatTichLevel;
            var (sm, tp, nc, gc) = MatTichGrowthFor(sectId, branchId);
            if (sm > 0) mods.Add(new StatModifier("mattich", StatKey.SucManh, Math.Floor(sm * 0.5 * lx)));
            if (tp > 0) mods.Add(new StatModifier("mattich", StatKey.ThanPhap, Math.Floor(tp * 0.5 * lx)));
            if (nc > 0) mods.Add(new StatModifier("mattich", StatKey.NoiCong, Math.Floor(nc * 0.5 * lx)));
            if (gc > 0) mods.Add(new StatModifier("mattich", StatKey.GanCot, Math.Floor(gc * 0.5 * lx)));
        }
        return mods;
    }

    /// <summary>Hệ số tăng trưởng tiềm năng qH[lk*4+1..4] (SM, TP, NC, GC) trích trực tiếp từ JASS (dòng 118060–122335).</summary>
    public static (int Sm, int Tp, int Nc, int Gc) MatTichGrowthFor(string? sectId, string? branchId) => (sectId, branchId) switch
    {
        ("thieu_lam", "vo_tong") => (0, 0, 2, 1),
        ("thieu_lam", "thien_tong") => (0, 0, 2, 1),
        ("thieu_lam", _) => (2, 0, 0, 1),
        ("duong_gia", "cung_ky") => (2, 1, 0, 0),
        ("duong_gia", _) => (2, 0, 0, 1),
        ("nga_my", _) => (0, 0, 2, 1),
        ("vo_dang", "tuc_gia") => (2, 1, 0, 0),
        ("vo_dang", _) => (0, 1, 2, 0),
        ("duong_mon", _) => (0, 2, 1, 0),
        ("cai_bang", "tinh_y") => (2, 1, 0, 0),
        ("cai_bang", _) => (0, 2, 0, 1),
        ("ngu_doc", "co_su") => (0, 1, 2, 0),
        ("ngu_doc", _) => (0, 2, 1, 0),
        ("con_lon", _) => (0, 0, 2, 1),
        ("thuy_yen", "linh_nu") => (0, 0, 2, 1),
        ("thuy_yen", _) => (2, 1, 0, 0),
        ("minh_giao", "tran_binh") => (0, 0, 2, 1),
        ("minh_giao", _) => (2, 1, 0, 0),
        _ => (0, 0, 2, 1)
    };
}

public sealed class DungeonSpawnPoint
{
    public double X { get; set; }
    public double Z { get; set; }
    public double Spread { get; set; } = 3.0;
    /// <summary>Kích thước vùng chữ nhật (rect gốc); khác 0 thì chọn ngẫu nhiên đều trong vùng thay cho <see cref="Spread"/>.</summary>
    public double Width { get; set; }
    public double Depth { get; set; }
    public string UnitId { get; set; } = "";
    public int Count { get; set; } = 1;
}

public sealed class DungeonBossSpawnDef
{
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public double Hp { get; set; } = 10000;
    public string DropTableId { get; set; } = "";
    public double? SpawnX { get; set; }
    public double? SpawnZ { get; set; }
    /// <summary>Độ trễ xuất hiện (giây) sau khi bắt đầu ải (vd Lỗ Trí Thâm 180s, Lâm Xung 420s ở Lương Sơn Bạc ải 3).</summary>
    public double SpawnDelaySeconds { get; set; } = 0;
    /// <summary>Các boss này đều đã ngã trước giờ hẹn thì đồng hồ ải nhảy tới giờ hẹn của boss này (lu1l1).</summary>
    public List<string>? SkipWhenDead { get; set; }
}

public sealed partial class DungeonStageDef
{
    public int StageIndex { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Mô tả nhiệm vụ chính xác của ải (hiển thị trên HUD & kênh chat).</summary>
    public string ObjectiveText { get; set; } = "";
    public string BossUnitId { get; set; } = "";
    public string BossName { get; set; } = "";
    public double BossHp { get; set; } = 10000;
    /// <summary>Các Boss bổ sung trong cùng ải (song Boss, tam Boss, hoặc Boss xuất hiện nối tiếp theo thời gian).</summary>
    public List<DungeonBossSpawnDef>? ExtraBosses { get; set; }
    public string MobUnitId { get; set; } = "";
    /// <summary>Danh sách quái chọn ngẫu nhiên mỗi ải (vd Thái Hư Huyễn Cảnh ải 1-10 chọn 1 trong 8 loại).</summary>
    public List<string>? MobPoolUnitIds { get; set; }
    /// <summary>Số lượng quái xuất hiện đồng thời trên sân (không giới hạn 16).</summary>
    public int MobCount { get; set; } = 0;
    /// <summary>Số quái cần tiêu diệt để qua bước quái (0 = mặc định bằng MobCount nếu MobsRequiredToClear).</summary>
    public int MobKillTarget { get; set; } = 0;
    /// <summary>Chu kỳ hồi sinh quái (giây) nếu quái cần hồi sinh cho đủ MobKillTarget (vd 5s ở Tàng Kiếm ải 1, Nhất Phẩm Đường, Thư Viện Thạch Cổ ải 1).</summary>
    public double MobRespawnSeconds { get; set; } = 0;
    /// <summary>True = Boss xuất hiện ngay đầu ải (cùng quái hộ vệ nếu có); False = phải diệt hết MobKillTarget rồi Boss mới xuất hiện.</summary>
    public bool BossSpawnsWithWave { get; set; } = false;
    /// <summary>True = Boss chỉ xuất hiện khi người chơi dùng vật triệu hồi trong ải, không tự ra đầu ải hay khi diệt hết quái.</summary>
    public bool BossSummonedByPlayer { get; set; } = false;
    /// <summary>True = bắt buộc phải diệt đủ MobKillTarget mới qua ải/ra Boss; False = quái hộ vệ là tùy chọn, chỉ cần diệt Boss.</summary>
    public bool? MobsRequiredToClear { get; set; }
    /// <summary>Số lần phải tiêu diệt Boss chính (mặc định 1; vd Bá Kiều Tử Quang Các ải 2 = 3 lần).</summary>
    public int BossRespawnCount { get; set; } = 1;
    /// <summary>Độ trễ triệu hồi Boss sau khi đủ điều kiện (vd 10s ở Lương Sơn Bạc, 30s cho Hạo Hãn Kiếm Tôn).</summary>
    public double BossSpawnDelaySeconds { get; set; } = 0;
    /// <summary>Giới hạn thời gian riêng của đợt quái (vd 120s cho mỗi đợt Cọp Rừng Lương Sơn Bạc ải 2; hết giờ reset đợt).</summary>
    public double WaveTimeoutSeconds { get; set; } = 0;
    /// <summary>Mã cơ chế đặc thù chuẩn bản gốc JASS (vd tqc_ai1_li_yen, tqc_ai5_tiet_hoanh, tmt_ai1_tu_mon...).</summary>
    public string MechanicType { get; set; } = "";
    /// <summary>Bảo Rương xuất hiện sau khi hoàn thành ải (vd Bảo Rương Lý Đại Chủy, Bảo Rương Tử Quang Các, Bảo Rương Nhất Phẩm Đường).</summary>
    public string ChestUnitId { get; set; } = "";
    public int ChestCount { get; set; } = 0;
    public string ChestDropTableId { get; set; } = "";
    public string DropTableId { get; set; } = "";
    /// <summary>Bảng drop riêng cho quái lính trong ải (tách khỏi bảng drop Boss <see cref="DropTableId"/>).</summary>
    public string MobDropTableId { get; set; } = "";
    /// <summary>Yêu cầu Chuyển Sinh tối thiểu để kích hoạt ải này (0 = luôn có).</summary>
    public int MinChuyenSinh { get; set; } = 0;
    public double? PlayerSpawnX { get; set; }
    public double? PlayerSpawnZ { get; set; }
    /// <summary>Danh sách tọa độ/đảo chính xác từ JASS để sinh quái/vật thể (tránh sinh rải vòng tròn rơi xuống nước).</summary>
    public List<DungeonSpawnPoint>? MobSpawnPoints { get; set; }
    public double? MobCenterX { get; set; }
    public double? MobCenterZ { get; set; }
    public double MobSpreadRadius { get; set; } = 10.0;
    public double? BossSpawnX { get; set; }
    public double? BossSpawnZ { get; set; }

    public bool HasAnyBoss => !string.IsNullOrWhiteSpace(BossUnitId) || (ExtraBosses is { Count: > 0 });
    public int EffectiveBossCount => (string.IsNullOrWhiteSpace(BossUnitId) ? 0 : Math.Max(1, BossRespawnCount)) + (ExtraBosses?.Count ?? 0);
    public bool EffectiveMobsRequired => MobsRequiredToClear ?? !BossSpawnsWithWave;
    public int EffectiveMobKillTarget => EffectiveMobsRequired ? (MobKillTarget > 0 ? MobKillTarget : MobCount) : 0;
}

public sealed partial class DungeonDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ZoneId { get; set; } = "";
    public double EntryX { get; set; }
    public double EntryZ { get; set; }
    public int ReqLevel { get; set; } = 50;
    /// <summary>Đã chuyển sinh vẫn phải đủ cấp (Tàng Kiếm).</summary>
    public bool LevelAlwaysRequired { get; set; }
    public int ReqChuyenSinh { get; set; } = 0;
    public double TimeLimitSeconds { get; set; } = 1800; // 30m
    public List<DungeonStageDef> Stages { get; set; } = new();
}

public sealed class DungeonInstance
{
    /// <summary>Món OncePerRun đã rơi trong lượt này, nhớ riêng từng người vì mỗi người có lượt tung riêng.</summary>
    internal HashSet<(string Owner, string ItemId)> AwardedDrops { get; } = new();
    public string InstanceId { get; } = Guid.NewGuid().ToString("N")[..8];
    public DungeonDefinition Def { get; }
    public int EffectiveChuyenSinh { get; }
    public IReadOnlyList<DungeonStageDef> ActiveStages { get; }
    public int CurrentStageIndex { get; private set; }
    public int TotalWaveMobs { get; private set; }
    public int RemainingWaveMobs { get; private set; }
    public int TotalBosses { get; private set; }
    public int RemainingBosses { get; private set; }
    public bool BossSpawned { get; private set; }
    public bool WaitingForNextStage { get; private set; }
    public double RemainingSeconds { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public bool IsCompleted { get; private set; }
    public bool IsFailed { get; private set; }

    public bool HasNextStage => CurrentStageIndex + 1 < ActiveStages.Count;
    public DungeonStageDef? NextStage => HasNextStage ? ActiveStages[CurrentStageIndex + 1] : null;

    /// <param name="highestMemberCs">Chuyển sinh cao nhất trong đội; ải đòi cao hơn mức này thì không ai vào được nên bỏ. -1 = không xét.</param>
    public DungeonInstance(DungeonDefinition def, int effectiveChuyenSinh = -1, int highestMemberCs = -1)
    {
        Def = def;
        EffectiveChuyenSinh = effectiveChuyenSinh >= 0 ? effectiveChuyenSinh : def.ReqChuyenSinh;

        var filtered = new List<DungeonStageDef>();
        foreach (var st in def.Stages)
        {
            if (st.MinChuyenSinh > 0 && EffectiveChuyenSinh < st.MinChuyenSinh) continue;
            if (highestMemberCs >= 0 && highestMemberCs < st.MemberMinChuyenSinh) continue;
            filtered.Add(st);
        }
        if (filtered.Count == 0 && def.Stages.Count > 0)
            filtered.Add(def.Stages[0]);
        ActiveStages = filtered;
        RemainingSeconds = def.TimeLimitSeconds;
    }

    public bool CanEnter(CombatEntity hero, out string reason, bool bypassRequirements = false)
    {
        if (bypassRequirements) { reason = "OK"; return true; }
        if (hero.ChuyenSinh < Def.ReqChuyenSinh) { reason = $"Cần Chuyển Sinh {Def.ReqChuyenSinh}."; return false; }
        if ((hero.ChuyenSinh == 0 || Def.LevelAlwaysRequired) && hero.Level < Def.ReqLevel) { reason = $"Cần cấp {Def.ReqLevel}."; return false; }
        reason = "OK";
        return true;
    }

    public DungeonStageDef? CurrentStage => CurrentStageIndex < ActiveStages.Count ? ActiveStages[CurrentStageIndex] : null;

    public void BeginCurrentStage(int waveMobCount, int bossCount = -1, bool bossAlreadySpawned = false)
    {
        TotalWaveMobs = Math.Max(0, waveMobCount);
        RemainingWaveMobs = TotalWaveMobs;
        var stg = CurrentStage;
        int resolvedBosses = bossCount >= 0 ? bossCount : (stg?.EffectiveBossCount ?? 0);
        TotalBosses = Math.Max(0, resolvedBosses);
        RemainingBosses = TotalBosses;
        BossSpawned = bossAlreadySpawned || (TotalBosses > 0 && TotalWaveMobs == 0 && stg?.BossSummonedByPlayer != true);
        WaitingForNextStage = false;
        if (stg is { StageTimeLimitSeconds: > 0 }) RemainingSeconds = stg.StageTimeLimitSeconds;
    }

    /// <summary>Ải có BossSummonedByPlayer: Boss vừa được gọi ra, hoặc vừa biến mất vì hết giờ.</summary>
    public void SetSummonedBoss(bool present)
    {
        if (CurrentStage?.BossSummonedByPlayer == true) BossSpawned = present;
    }

    /// <summary>Ghi nhận 1 quái yêu cầu bị hạ. Trả về true nếu vừa hoàn thành toàn bộ chỉ tiêu quái (để gọi Boss hoặc qua ải nếu ải không có Boss).</summary>
    public bool RecordWaveMobKilled()
    {
        if (IsCompleted || IsFailed) return false;
        if (RemainingWaveMobs <= 0) return false;
        RemainingWaveMobs--;
        if (RemainingWaveMobs == 0)
        {
            if (TotalBosses > 0 && !BossSpawned)
            {
                BossSpawned = true;
                return true;
            }
            // Nếu ải không có Boss, hoặc Boss đã bị tiêu diệt xong trước đó -> sẵn sàng qua ải
            return TotalBosses == 0 || RemainingBosses == 0;
        }
        return false;
    }

    /// <summary>Ghi nhận 1 Boss của ải bị hạ. Trả về true khi toàn bộ Boss và quái yêu cầu của ải đã hoàn tất.</summary>
    public bool RecordBossKilled()
    {
        if (IsCompleted || IsFailed) return false;
        if (RemainingBosses > 0) RemainingBosses--;
        return RemainingBosses == 0 && RemainingWaveMobs == 0;
    }

    public void Tick(double dt)
    {
        if (IsCompleted || IsFailed) return;
        ElapsedSeconds += dt;
        if (WaitingForNextStage && CurrentStage is { StageTimeLimitSeconds: > 0 }) return;
        RemainingSeconds -= dt;
        if (RemainingSeconds <= 0)
        {
            RemainingSeconds = 0;
            if (Def.TimeoutCompletes) TimedOut = true;
            else IsFailed = true;
        }
    }

    /// <summary>Hết giờ ở phụ bản có <see cref="DungeonDefinition.TimeoutCompletes"/>: chờ máy chủ kết thúc bình thường.</summary>
    public bool TimedOut { get; private set; }

    /// <summary>Rút đồng hồ xuống tối đa <paramref name="seconds"/> giây; trả về true nếu có rút.</summary>
    public bool CutTimeTo(double seconds)
    {
        if (IsCompleted || IsFailed || WaitingForNextStage || RemainingSeconds <= seconds) return false;
        RemainingSeconds = seconds;
        return true;
    }

    /// <summary>Cả tổ đội đều trọng thương: phụ bản thất bại ngay (theo bản gốc: "Tất cả người chơi đều trọng thương, khiêu chiến thất bại").</summary>
    public void FailByWipe()
    {
        if (IsCompleted || IsFailed) return;
        IsFailed = true;
    }

    /// <summary>Đánh dấu ải hiện tại đã dọn xong và đang chờ người chơi nhặt đồ + giao tiếp NPC để sang ải tiếp theo.</summary>
    public bool MarkStageClearedPendingAdvance()
    {
        if (IsCompleted || IsFailed || !HasNextStage) return false;
        WaitingForNextStage = true;
        return true;
    }

    // Vsl gốc chặn mỗi lần cộng ở 15 điểm; bản Godot cố ý bỏ mức chặn. Ải thưởng thêm có thể đứng trước ải cuối.
    private int lastActivityStage = -1;
    public int TakeStageActivity()
    {
        if (IsFailed || IsCompleted || WaitingForNextStage || CurrentStage == null ||
            CurrentStageIndex <= lastActivityStage) return 0;
        lastActivityStage = CurrentStageIndex;
        int cs = Math.Clamp(EffectiveChuyenSinh, Def.ReqChuyenSinh, 12);
        int stage = CurrentStageIndex + 1;
        int Award(int amount, int bonusAt, int tier) => amount + (stage == bonusAt ? 9+tier : 0);
        // zKD and zKG count the initial, pre-rebirth tier as 1.
        return Def.Id switch
        {
            "sat_thu_duong" => Award(2+cs/2,18,cs),
            "tang_kiem" when stage != 6 => Award(5+cs+1,7,cs+1),
            "thai_hu" when stage<=15 => Award(4+(cs+1)/2,10,cs+1),
            "thien_mon_tran" when stage<=5 => Award(6+cs,5,cs),
            "thu_vien_thach_co" when stage<=6 => Award(6+cs,5,cs),
            "nhat_pham_duong" when stage >= 2 => Award(6+cs,5,cs),
            // The four wave-only stages precede the boss of the second encounter.
            "luong_son_bac" when stage==1 || stage is >=6 and <=13 => Award(6+cs,9,cs),
            // zCc(1..7): 6+SL5 mỗi ải, ải 6 thêm 9+SL5.
            "tu_quang_cac" => Award(6+cs,6,cs),
            // z1T(S2B): 7 mỗi đợt, đợt 7 thêm 15.
            "yen_tiec_long_mon" => 7 + (stage == 7 ? 15 : 0),
            // zKu: 5+SFU mỗi thủ lĩnh, thủ lĩnh cuối (SFh==SF5) thêm 9+SFU.
            "quang_minh_dinh" => 5+cs + (HasNextStage ? 0 : 9+cs),
            // zXf(1..5) từ Dạ Hành Nữ Vương (đèn 2); La Thiên Quỷ Tổ (cS==4) thêm 17.
            "quy_mon_hoi_lang" when stage >= 2 => 10 + (stage == 5 ? 17 : 0),
            // zK2(2..4): 8 mỗi tầng, Tần Thủy Hoàng (cS==4) thêm 16. zK2(1) là boss Tần Lăng ngoài (TombBossSchedule).
            "tan_lang" => 8 + (stage == 3 ? 16 : 0),
            _ => 0
        };
    }

    public bool CompleteCurrentStage()
    {
        if (IsCompleted || IsFailed) return false;
        WaitingForNextStage = false;
        CurrentStageIndex++;
        TotalWaveMobs = 0;
        RemainingWaveMobs = 0;
        TotalBosses = 0;
        RemainingBosses = 0;
        BossSpawned = false;
        if (CurrentStageIndex >= ActiveStages.Count)
        {
            IsCompleted = true;
        }
        return true;
    }

    /// <summary>Nhảy thẳng tới ải chỉ định (0-based, dùng cho công cụ test debug).</summary>
    public bool JumpToStage(int stageIndex)
    {
        if (stageIndex < 0 || stageIndex >= ActiveStages.Count) return false;
        WaitingForNextStage = false;
        CurrentStageIndex = stageIndex;
        TotalWaveMobs = 0;
        RemainingWaveMobs = 0;
        TotalBosses = 0;
        RemainingBosses = 0;
        BossSpawned = false;
        IsCompleted = false;
        IsFailed = false;
        return true;
    }
}
