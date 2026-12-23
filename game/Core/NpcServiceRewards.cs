using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Các nút nhận thưởng / đổi quà của NPC không mở lưới cửa hàng. Mọi con số lấy từ JASS của map gốc.</summary>
public static class NpcServiceRewards
{
    private const int Fh = RepeatableQuestConst.Fh, FZ = RepeatableQuestConst.FZ, DF = EventItemRules.DF;

    // ----- zLl (52): Dương Tôn Bảo tặng Đằng Vụ -----
    public const int DangVuLevel = 20, DangVuShopSlot = 39;
    public const string DangVuKey = "free_dang_vu_mount";

    public static RepeatableResult ClaimDangVu(RepeatableQuestEnv env, int b2, string? mountId)
    {
        if (b2 is not (3 or 4)) { env.Say("Chỉ có Dương Môn nhận được thú cưỡi!"); return env.Done(false); }
        if (env.Hero.ChuyenSinh == 0 && env.Hero.Level < DangVuLevel) { env.Say($"Cần cấp {DangVuLevel}!"); return env.Done(false); }
        if (string.IsNullOrEmpty(mountId)) { env.Say("Thiếu dữ liệu thú cưỡi Đằng Vụ."); return env.Done(false); }
        if (!env.Prog.ClaimedRewards.Add(DangVuKey)) { env.Say("Bạn đã nhận Thú Cưỡi Đằng Vụ rồi!"); return env.Done(false); }
        env.Inv.AddItem(mountId, 1, false);
        env.Say("Nhận được Thú Cưỡi Đằng Vụ!");
        return env.Done();
    }

    // ----- zKh (53): Mộc Quế Anh đổi Quân Công Bài. Bản gốc chặn 30 lần mỗi trận; ở đây không giới hạn. -----
    public const int QuanCongBai = 161, CongTrangMax = 45 * FZ;

    public static RepeatableResult ExchangeQuanCongBai(RepeatableQuestEnv env)
    {
        int roll = env.Rng.Next(1, env.Prog.CongTrang >= CongTrangMax ? 3 : 4);
        if (env.CountItem(QuanCongBai) < 1) { env.Say("Cần 1 Quân Công Bài!"); return env.Done(false); }
        env.TakeItem(QuanCongBai);
        switch (roll)
        {
            case 1: env.GiveExp(2L * DF); env.Say("Bạn nhận được 20 vạn kinh nghiệm!"); break;
            case 2: env.GiveBac(5L * Fh); env.Say("Bạn nhận được 5 lượng vàng!"); break;
            default: env.Prog.AddPoint("cong_trang", Fh); env.Say("Bạn nhận được 1000 công trạng!"); break;
        }
        env.Prog.AddPoint("quan_cong", 1);
        env.Say($"Quân công: {env.Prog.QuanCong}");
        return env.Done();
    }

    // ----- z_s (106): phúc lợi bang hội, mỗi cấp bang 2..10 một lần. Stone = ô thiên thạch 1..3 của Xp. -----
    public readonly record struct GuildWelfareTier(int Gold, int StoneSlot, int StoneQty, int Fund);

    public static readonly GuildWelfareTier[] GuildWelfare =
    {
        new(20, 1, 20, 10_000), new(30, 1, 30, 10_000), new(40, 2, 10, 20_000),
        new(50, 2, 20, 20_000), new(60, 2, 40, 40_000), new(70, 3, 10, 40_000),
        new(80, 3, 15, 40_000), new(90, 3, 20, 60_000), new(100, 3, 25, 60_000),
    };
    private static readonly string[] StoneNames = { "", "Mảnh Thiên Thạch", "Thiên Thạch", "Thiên Thạch Tinh Thạch" };

    private static string GuildWelfareKey(int tier) => $"phuc_loi_bang_{tier}";

    public static RepeatableResult ClaimGuildWelfare(RepeatableQuestEnv env)
    {
        if (string.IsNullOrWhiteSpace(env.Prog.GuildName)) { env.Say("Bạn chưa gia nhập bang hội!"); return env.Done(false); }
        int tier = 1;
        while (tier <= GuildWelfare.Length && env.Prog.ClaimedRewards.Contains(GuildWelfareKey(tier))) tier++;
        if (tier > GuildWelfare.Length) { env.Say("Bạn đã nhận tất cả phần thưởng!"); return env.Done(false); }
        if (tier >= env.Prog.GuildLevel)
        {
            env.Say($"Không đủ điều kiện nhận thưởng! Phần kế tiếp cần bang hội cấp {tier + 1} (hiện cấp {env.Prog.GuildLevel}).");
            return env.Done(false);
        }
        var r = GuildWelfare[tier - 1];
        env.Prog.ClaimedRewards.Add(GuildWelfareKey(tier));
        env.GiveBac((long)r.Gold * Fh);
        EventItemRules.GiveStone(env, r.StoneSlot, r.StoneQty);
        env.Prog.AddPoint("ngan_quy", r.Fund);
        env.Say($"Nhận thưởng bang hội cấp {tier + 1}: {r.Gold} vàng, {r.StoneQty} {StoneNames[r.StoneSlot]}, ngân quỹ bang +{r.Fund:N0}!");
        return env.Done();
    }

    // ----- du9s (112): Viên Vân Phi bán vũ khí Tinh Khắc theo nhánh -----
    public const int TinhKhacGold = 900;

    public static int TinhKhacWeaponOf(int b2) => b2 switch
    {
        1 => 7301, 2 => 7303, 3 => 7304, 4 => 7305, 5 => 7306, 6 => 7308, 7 => 7307, 8 => 7309, 9 => 7310, 10 => 7302,
        11 => 7311, 12 => 7312, 13 => 7313, 14 => 7314, 15 => 7307, 16 => 7315, 17 => 7316, 18 => 7317, 19 => 7314,
        _ => 0,
    };

    public static RepeatableResult BuyTinhKhac(RepeatableQuestEnv env, int b2, Func<string, string?> itemName)
    {
        string id = $"map_equip_{TinhKhacWeaponOf(b2)}";
        if (itemName(id) is not { } name) { env.Say("Cần gia nhập môn phái trước!"); return env.Done(false); }
        if (!env.SpendBac((long)TinhKhacGold * Fh)) { env.Say("Không đủ ngân lượng!"); return env.Done(false); }
        env.Inv.AddItem(id, 1, false);
        env.Say($"Mua thành công {name} (-{TinhKhacGold} vàng)!");
        return env.Done();
    }

    // ----- zXi (132): Diệp Tử Thu trả thưởng Yêu Tháp theo từng tầng đã thông quan -----
    public const int YeuThapFloors = 9;

    /// <summary>Ghi nhận một tầng vừa thông quan; người trọng thương vẫn được tính. Mỗi lần thông quan được nhận một lần.</summary>
    public static void RecordYeuThapFloor(ProgressionState p, int floor)
    {
        if (floor is >= 1 and <= YeuThapFloors) p.YeuThapPending.Add(floor);
    }

    /// <summary>bookUsed = đã dùng Yêu Đế Thánh Kinh của tầng đó (w2 khác 0) thì không phát lại.</summary>
    public static RepeatableResult ClaimYeuThap(RepeatableQuestEnv env, Func<string, bool> bookUsed)
    {
        if (env.Prog.YeuThapPending.Count == 0) { env.Say("Chưa có tầng Yêu Tháp nào vừa thông quan để nhận thưởng!"); return env.Done(false); }
        int floor = env.Prog.YeuThapPending.Min();
        env.Prog.YeuThapPending.Remove(floor);
        env.GiveBac((floor + 1) * 3L * Fh);
        env.GiveDanhVong(floor * 50);
        EventItemRules.GiveChanKhi(env.Prog, (floor + 2) * 4L * Fh);
        int book = 441 + floor;
        bool newBook = env.ResolveItem(book) is { } id && !bookUsed(id);
        if (newBook) env.GiveItem(book);
        env.GiveItem(floor <= 3 ? 396 : floor <= 6 ? 397 : 398);
        env.Say($"Bạn nhận được phần thưởng Yêu Tháp tầng {floor}: {(floor + 1) * 3} vàng, {floor * 50} danh vọng, {(floor + 2) * 4 * Fh:N0} chân khí, " +
                $"Kinh Mạch {(floor <= 3 ? "Đồng" : floor <= 6 ? "Ngân" : "Kim")} Nhân{(newBook ? $", Yêu Đế Thánh Kinh (tầng {floor})" : "")}!");
        if (env.Prog.YeuThapPending.Count > 0) env.Say($"Còn {env.Prog.YeuThapPending.Count} phần thưởng chưa nhận.");
        return env.Done();
    }
}
