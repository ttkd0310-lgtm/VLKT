namespace VLKT.Core;

/// <summary>Một nguồn điểm hoạt bát để giải thích cho người chơi. ReqChuyenSinh = 0 nếu ai cũng làm được.</summary>
public sealed record HoatBatSource(string Group, string Name, string Points, int ReqChuyenSinh = 0);

/// <summary>
/// Nội dung cửa sổ Hoạt Bát. Số điểm lấy từ hằng số luật hoặc chạy thử chính luật phụ bản, để lời giải thích
/// không lệch với điểm thật.
/// </summary>
public static class HoatBatGuide
{
    public const string Quests = "Nhiệm vụ", Dungeons = "Phụ bản (cả lượt)", Events = "Boss và hoạt động", Daily = "Đánh quái và thu thập";

    /// <summary>Tổng điểm khi vượt hết các ải của một phụ bản ở cấp chuyển sinh này.</summary>
    public static int DungeonTotal(DungeonDefinition def, int chuyenSinh)
    {
        var run = new DungeonInstance(def, DungeonDifficulty.Normal, Math.Max(chuyenSinh, def.ReqChuyenSinh));
        int total = 0;
        for (int i = run.ActiveStages.Count; i > 0; i--)
        {
            total += run.TakeStageActivity();
            run.CompleteCurrentStage();
        }
        return total;
    }

    public static IReadOnlyList<HoatBatSource> Sources(ContentDatabase db, int chuyenSinh)
    {
        var list = new List<HoatBatSource>
        {
            new(Quests, "Dã Tẩu", $"+{HoatBatRules.DaTau} mỗi nhiệm vụ, nhiệm vụ thứ 20 và 30 của lượt thêm +{HoatBatRules.DaTauBig}"),
            new(Quests, "Sư Môn", $"+{HoatBatRules.SuMon} mỗi nhiệm vụ, xong trong Mật Thất thì +{HoatBatRules.SuMonMatThat}"),
        };
        list.AddRange(db.Dungeons.Values
            .Select(d => (d, total: DungeonTotal(d, chuyenSinh)))
            .Where(x => x.total > 0)
            .OrderBy(x => x.d.ReqChuyenSinh).ThenBy(x => x.total)
            .Select(x => new HoatBatSource(Dungeons, x.d.Name, $"+{x.total}", x.d.ReqChuyenSinh)));

        var bosses = db.WorldBosses.KillRewards.Values.Select(k => k.Party?.HoatBat ?? 0).Where(n => n > 0).ToList();
        if (bosses.Count > 0) list.Add(new(Events, "Boss Hoàng Kim", $"+{bosses.Min()} đến +{bosses.Max()} tùy boss, cả đội đều nhận"));
        list.AddRange(new HoatBatSource[]
        {
            new(Events, "Boss Tần Lăng ngoài lăng", $"+{HoatBatRules.TombBoss}"),
            new(Events, "Cao Thủ Môn Phái", $"+{HoatBatRules.CaoThu(0)}, thêm 1 theo mỗi cấp chuyển sinh của cao thủ"),
            new(Events, "Boss triệu hồi ở Dã Trư Lâm", "bằng bậc của boss"),
            new(Events, "Yến Tiệc Bang Hội", $"+{HoatBatRules.YenTiec} khi tiệc kết thúc"),
            new(Events, "Thu hoạch cây Tứ Linh", $"+{HoatBatRules.TuLinh}"),
            new(Events, "Quà Tiết Hạ", $"+{HoatBatRules.TietHa}, nhận một lần"),
            new(Daily, "Hạ quái", $"+1 mỗi {HoatBatRules.KillsPerPoint} quái"),
            new(Daily, "Rương Tài Nguyên", $"+{HoatBatRules.ResourceChest} mỗi rương"),
        });
        return list;
    }

    /// <summary>Phần quà trong mô tả rương, mỗi món một phần tử và không còn thẻ màu.</summary>
    public static IReadOnlyList<string> ChestRewards(NpcShopSlotDef chest)
    {
        string text = System.Text.RegularExpressions.Regex.Replace(chest.TooltipBbcode, @"\[[^\]]*\]", "");
        int start = text.IndexOf("Phần thưởng:", StringComparison.Ordinal);
        return start < 0 ? Array.Empty<string>() : text[start..].Split('\n')
            .Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..].Trim()).ToList();
    }
}
