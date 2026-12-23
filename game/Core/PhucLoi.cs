using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một gói Phúc Lợi (JASS z_A, chuỗi Unubertip của ability Ukpe). Stone: 1 Mảnh, 2 Thiên Thạch, 3 Tinh Thạch.</summary>
public sealed record PhucLoiGift(int Tier, int LevelPower, int Stone, int StoneQty, int Gold, int SuMon, int HiepNghia,
    int GuildFund, int CongTrang, int TuChan, int NongTang, int LinhLuc, int LinhPhach);

/// <summary>Phúc Lợi: 11 gói theo cấp Lịch Duyệt, nhận một lần và đúng thứ tự, cùng một gói sau chuỗi Tân Thủ.</summary>
public static class PhucLoiRules
{
    private const string TanThuKey = "phuc_loi_tan_thu";
    private const int HatGiong = 136, LinhLucHoan = 191, NongTangPho = 192, TuChanYeuQuyet = 193, ThanHanhTan = 352, LinhPhachDon = 493;

    public static readonly IReadOnlyList<PhucLoiGift> Gifts = new PhucLoiGift[]
    {
        new(1, 20, 1, 20, 20, 500, 100, 5000, 0, 0, 0, 0, 0),
        new(2, 40, 1, 20, 20, 500, 100, 5000, 0, 0, 0, 0, 0),
        new(3, 70, 1, 20, 30, 500, 200, 10000, 0, 0, 0, 0, 0),
        new(4, 100, 2, 20, 40, 1000, 300, 10000, 0, 5, 0, 0, 0),
        new(5, 130, 2, 30, 50, 2000, 300, 20000, 0, 5, 3, 0, 0),
        new(6, 160, 3, 10, 60, 3000, 0, 20000, 5000, 5, 3, 0, 0),
        new(7, 190, 3, 20, 80, 4000, 0, 40000, 10000, 5, 3, 3, 1),
        new(8, 220, 3, 30, 100, 5000, 0, 60000, 15000, 5, 5, 3, 1),
        new(9, 250, 3, 40, 150, 6000, 0, 80000, 20000, 5, 7, 3, 1),
        new(10, 280, 3, 40, 200, 7000, 0, 80000, 20000, 5, 7, 3, 1),
        new(11, 310, 3, 40, 250, 8000, 0, 80000, 20000, 5, 7, 3, 1),
    };

    private static string Key(int tier) => $"phuc_loi_{tier}";
    public static bool Claimed(ProgressionState p, int tier) => p.ClaimedRewards.Contains(tier == 0 ? TanThuKey : Key(tier));

    /// <summary>116061: cấp + 30 × chuyển sinh.</summary>
    public static int LevelPower(int heroLevel, int chuyenSinh) => heroLevel + 30 * chuyenSinh;

    /// <summary>Lý do chưa nhận được; rỗng khi nhận được. Tier 0 = gói Tân Thủ.</summary>
    public static string Blocker(ProgressionState p, int heroLevel, int tier)
    {
        if (tier is < 0 or > LichDuyetRules.MaxLevel) return "Gói quà không hợp lệ.";
        if (Claimed(p, tier)) return "Đã nhận gói quà này.";
        if (tier == 0) return TanThuRules.IsDone(p.Repeatable) ? "" : "Cần hoàn thành chuỗi nhiệm vụ Tân Thủ.";
        if (LichDuyetRules.Level(p) < tier) return $"Cần Lịch Duyệt cấp {tier}.";
        if (tier > 1 && !Claimed(p, tier - 1)) return $"Hãy nhận gói bậc {tier - 1} trước.";
        int need = Gifts[tier - 1].LevelPower, have = LevelPower(heroLevel, p.ChuyenSinh);
        return have >= need ? "" : $"Cần cấp + 30 × chuyển sinh đạt {need} (hiện {have}).";
    }

    private static List<(int Item, int Qty)> Items(PhucLoiGift g)
    {
        var l = new List<(int, int)> { (HatGiong, 1), (TuChanYeuQuyet, g.TuChan), (NongTangPho, g.NongTang), (LinhLucHoan, g.LinhLuc), (LinhPhachDon, g.LinhPhach) };
        return l.Where(x => x.Item2 > 0).ToList();
    }

    public static string Describe(int tier)
    {
        if (tier == 0) return "200.000 kinh nghiệm, 40 vàng, 15 Mảnh Thiên Thạch, 5 Thần Hành Tán";
        var g = Gifts[tier - 1];
        var l = new List<string> { $"{g.StoneQty} {StoneName(g.Stone)}", $"{g.Gold} vàng", $"{UiTextFormatter.Number(g.SuMon * SuMonRules.EarnRate)} cống hiến sư môn" };
        if (g.HiepNghia > 0) l.Add($"{g.HiepNghia} hiệp nghĩa");
        if (g.CongTrang > 0) l.Add($"{UiTextFormatter.Number(g.CongTrang)} công trạng");
        l.Add($"{UiTextFormatter.Number(g.GuildFund)} ngân quỹ bang hội");
        l.Add("1 Hạt Giống Tứ Linh");
        if (g.TuChan > 0) l.Add($"{g.TuChan} Tu Chân Yếu Quyết");
        if (g.NongTang > 0) l.Add($"{g.NongTang} Nông Tang Phổ");
        if (g.LinhLuc > 0) l.Add($"{g.LinhLuc} Linh Lực Hoàn");
        if (g.LinhPhach > 0) l.Add($"{g.LinhPhach} Linh Phách Đơn");
        return string.Join(", ", l);
    }

    private static string StoneName(int stone) => stone switch { 1 => "Mảnh Thiên Thạch", 2 => "Thiên Thạch", _ => "Thiên Thạch Tinh Thạch" };
    private static string StoneId(int stone) => stone switch
    {
        1 => EquipmentEnhanceLogic.StoneManhId, 2 => EquipmentEnhanceLogic.StoneThienThachId, _ => EquipmentEnhanceLogic.StoneTinhThachId,
    };

    /// <summary>Nhận quà: thiếu dữ liệu vật phẩm thì không phát gì, để không mất một phần thưởng.</summary>
    public static RepeatableResult Claim(RepeatableQuestEnv env, int tier)
    {
        var p = env.Prog;
        string why = Blocker(p, env.Hero.Level, tier);
        if (why.Length > 0) { env.Say(why); return env.Done(false); }
        var g = tier == 0 ? null : Gifts[tier - 1];
        var items = g == null ? new List<(int Item, int Qty)> { (ThanHanhTan, 5) } : Items(g);
        if (items.Any(x => env.ResolveItem(x.Item) == null))
        {
            env.Say("Thiếu dữ liệu vật phẩm Phúc Lợi, chưa phát quà.");
            return env.Done(false);
        }
        p.ClaimedRewards.Add(tier == 0 ? TanThuKey : Key(tier));
        foreach (var (item, qty) in items) env.GiveItem(item, qty);
        env.Inv.AddItem(StoneId(g?.Stone ?? 1), g?.StoneQty ?? 15, true);
        env.GiveBac((g?.Gold ?? 40) * (long)RepeatableQuestConst.Fh);
        if (g == null) env.GiveExp(2L * RepeatableQuestConst.DF);
        else
        {
            p.AddPoint("su_mon", g.SuMon * SuMonRules.EarnRate);
            p.AddPoint("hiep_nghia", g.HiepNghia);
            p.AddPoint("ngan_quy", g.GuildFund);
            p.AddPoint("cong_trang", g.CongTrang);
        }
        env.Say($"Nhận Phúc Lợi {(tier == 0 ? "Tân Thủ" : $"bậc {tier}")}: {Describe(tier)}.");
        return env.Done();
    }
}
