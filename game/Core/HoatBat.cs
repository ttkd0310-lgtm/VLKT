namespace VLKT.Core;

/// <summary>
/// Chế độ Hoạt Bát (JASS Vsl / zt1vb / rRoop / z1c / z1E): 9 rương mốc 100..1500, cứ đủ 100 điểm thì
/// +10 Hiệp Nghĩa Chi Chứng và 1 Huân Chương Anh Hùng.
/// Khác bản gốc có chủ ý: điểm tính theo vòng và giữ qua các lần chơi thay vì mất theo trận. Nhận rương 1500 thì
/// sang vòng mới, điểm dư chuyển tiếp, không giới hạn số vòng, không cần tích lũy 10000 và không chặn 15 điểm mỗi lần cộng.
/// </summary>
public static class HoatBatRules
{
    /// <summary>Rương cuối; nhận xong thì sang vòng mới. Phải chia hết cho 100.</summary>
    public const int CycleLength = 1500;
    /// <summary>Số quái cho 1 điểm (thiết kế của bản Godot): 400 điểm = 6400 quái như điều kiện hạ quái của mốc 400 gốc.</summary>
    public const int KillsPerPoint = 16;
    // Điểm của từng nguồn (JASS Vsl ở nơi trao thưởng); cửa sổ Hoạt Bát đọc cùng các số này.
    public const int DaTau = 3, DaTauBig = 10, SuMon = 4, SuMonMatThat = 5, ResourceChest = 1, TombBoss = 8, YenTiec = 10, TuLinh = 10, TietHa = 4;
    /// <summary>zX8: 6 + cấp chuyển sinh của cao thủ, không chặn ở 15 như bản gốc.</summary>
    public static int CaoThu(int bossChuyenSinh) => 6 + bossChuyenSinh;
    /// <summary>Vsl: mỗi 100 điểm hoạt bát → wi += 10.</summary>
    public const int ChiChungPer100 = 10;

    public static string ClaimKey(int points) => $"hoatbat_{points}";

    /// <summary>Vsl(lk, BL): cộng điểm, trả về các dòng thông báo cho người chơi.</summary>
    public static List<string> Gain(ProgressionState p, int amount)
    {
        var lines = new List<string>();
        if (amount <= 0) return lines;
        int before = p.HiepNghiaChiChung;
        p.AddPoint("hoat_bat", amount);
        lines.Add($"Nhận được {amount} điểm hoạt bát");
        if (p.HiepNghiaChiChung > before)
            lines.Add($"Hoạt bát đã đạt 100 điểm (+{p.HiepNghiaChiChung - before} Hiệp Nghĩa Chi Chứng), có thể tới Hoàn Nhan Y Y ở Phượng Tường để đổi Huân Chương Anh Hùng và Túi Đá Quý!!!");
        return lines;
    }

    /// <summary>Tính một quái đã hạ; đủ 16 quái thì cộng 1 điểm. Chỉ trả thông báo khi điểm này chạm mốc 100.</summary>
    public static IEnumerable<string> RecordKill(ProgressionState p)
    {
        if (++p.ActivityKills < KillsPerPoint) return Array.Empty<string>();
        p.ActivityKills = 0;
        return Gain(p, 1).Skip(1);
    }

    /// <summary>
    /// Sang vòng mới: mở lại 9 rương, chuyển tiếp điểm dư và cộng quà theo cấp Lịch Duyệt. Trả về số điểm quà.
    /// Quà gắn với vòng, không gắn với lần vào game, để thoát ra vào lại không sinh điểm.
    /// </summary>
    public static int StartNextCycle(ProgressionState p)
    {
        int gift = LichDuyetRules.CycleHoatBat(LichDuyetRules.Level(p));
        p.HoatBat = Math.Max(0, p.HoatBat - CycleLength);
        p.ClaimedRewards.RemoveWhere(key => key.StartsWith("hoatbat_", StringComparison.Ordinal));
        p.HoatBatCycles++;
        if (gift > 0) Gain(p, gift);
        return gift;
    }

    /// <summary>Các mốc "Nhận Thưởng Hoạt Bát" (shop slot có MatchReward) theo thứ tự điểm.</summary>
    public static List<NpcShopSlotDef> Milestones(NpcCatalogData catalog) =>
        catalog.ShopSlots.Values.Where(s => s.MatchReward != null).OrderBy(s => s.MatchReward!.Points).ToList();

    /// <summary>Mốc kế tiếp chưa nhận (F4 slot 4 + 1), kèm thứ tự 1..9 để chọn icon rương. Null khi không có dữ liệu mốc.</summary>
    public static (NpcShopSlotDef slot, int index)? NextMilestone(ProgressionState p, NpcCatalogData catalog)
    {
        var list = Milestones(catalog);
        for (int i = 0; i < list.Count; i++)
            if (!p.ClaimedRewards.Contains(ClaimKey(list[i].MatchReward!.Points)))
                return (list[i], i + 1);
        return null;
    }

    /// <summary>zt1vb: rương HUD sáng khi điểm của vòng đủ mốc kế tiếp.</summary>
    public static bool CanClaimNext(ProgressionState p, NpcCatalogData catalog) =>
        NextMilestone(p, catalog) is { } next && p.HoatBat >= next.slot.MatchReward!.Points;

    /// <summary>Điểm của vòng trên độ dài vòng, vd. "640/1.500".</summary>
    public static string Summary(ProgressionState p) => $"{UiTextFormatter.Number(p.HoatBat)}/{UiTextFormatter.Number(CycleLength)}";
}
