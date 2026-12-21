namespace VLKT.Core;

/// <summary>
/// Chế độ Hoạt Bát (JASS Vsl / zt1vb / rRoop / z1c / z1E):
/// điểm hoạt bát trong trận + tích lũy, cứ đủ 100 điểm trong trận thì +10 Hiệp Nghĩa Chi Chứng,
/// rương mốc hoạt bát (9 mốc 100..1500) hiện trên HUD khi đủ điều kiện nhận mốc kế tiếp.
/// </summary>
public static class HoatBatRules
{
    /// <summary>Vsl: S2f=true chặn mỗi lần cộng ở 15 điểm (phụ bản theo chuyển sinh).</summary>
    public const int CapPerGrant = 15;
    /// <summary>Vsl: mỗi 100 điểm hoạt bát trong trận → wi += 10.</summary>
    public const int ChiChungPer100 = 10;
    /// <summary>z1c: mốc 1200 và 1500 cần tích lũy FZ = 10000 hoạt bát.</summary>
    public const int HighMilestoneTotal = 10000;
    public const int HighMilestonePoints = 1200;

    /// <summary>
    /// Vsl(lk, BL, S2f): cộng điểm, trả về các dòng thông báo cho người chơi.
    /// </summary>
    public static List<string> Gain(ProgressionState p, int amount, bool capped = false)
    {
        var lines = new List<string>();
        if (capped && amount > CapPerGrant) amount = CapPerGrant;
        if (amount <= 0) return lines;
        int before = p.HiepNghiaChiChung;
        p.AddPoint("hoat_bat", amount);
        lines.Add($"Nhận được {amount} điểm hoạt bát");
        if (p.HiepNghiaChiChung > before)
            lines.Add($"Hoạt bát đã đạt 100 điểm (+{p.HiepNghiaChiChung - before} Hiệp Nghĩa Chi Chứng), có thể tới Hoàn Nhan Y Y ở Phượng Tường để đổi Huân Chương Anh Hùng và Túi Đá Quý!!!");
        return lines;
    }

    /// <summary>Các mốc "Nhận Thưởng Hoạt Bát" (shop slot có MatchReward) theo thứ tự điểm.</summary>
    public static List<NpcShopSlotDef> Milestones(NpcCatalogData catalog) =>
        catalog.ShopSlots.Values.Where(s => s.MatchReward != null).OrderBy(s => s.MatchReward!.Points).ToList();

    /// <summary>Mốc kế tiếp chưa nhận (F4 slot 4 + 1), kèm thứ tự 1..9 để chọn icon rương. Null khi đã nhận hết.</summary>
    public static (NpcShopSlotDef slot, int index)? NextMilestone(ProgressionState p, NpcCatalogData catalog)
    {
        var list = Milestones(catalog);
        for (int i = 0; i < list.Count; i++)
            if (!p.ClaimedRewards.Contains($"hoatbat_{list[i].MatchReward!.Points}"))
                return (list[i], i + 1);
        return null;
    }

    /// <summary>zt1vb: rương HUD chỉ hiện khi điểm trong trận đủ mốc kế tiếp (mốc ≥1200 còn cần tích lũy 10000).</summary>
    public static bool CanClaimNext(ProgressionState p, NpcCatalogData catalog)
    {
        if (NextMilestone(p, catalog) is not { } next) return false;
        int points = next.slot.MatchReward!.Points;
        if (p.HoatBat < points) return false;
        return points < HighMilestonePoints || Math.Max(p.TotalHoatBat, p.HoatBat) >= HighMilestoneTotal;
    }

    /// <summary>Dòng "Hoạt bát: trận/tích lũy" như cột Hoạt bát trên multiboard gốc.</summary>
    public static string Summary(ProgressionState p) =>
        $"{p.HoatBat:N0}/{Math.Max(p.TotalHoatBat, p.HoatBat):N0}";
}
