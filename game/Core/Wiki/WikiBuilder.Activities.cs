using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>Hoạt động lặp lại và theo giờ.</summary>
public static partial class WikiBuilder
{
    private static IEnumerable<WikiPage> ActivityPages(WikiContext c)
    {
        yield return HoatBatPage(c);
        yield return DaTauPage(c);
        yield return SuMonPage(c);
        yield return HiepKhachPage(c);
        yield return GuildPage(c);
        yield return YenTiecPage(c);
        yield return TuLinhPage(c);
        yield return CaoThuPage(c);
        yield return ChestPage(c);
        yield return ThanhHoaPage(c);
    }

    private static WikiPage HoatBatPage(WikiContext c)
    {
        var p = new WikiPage("act/hoatbat", Activities, "Hoạt Bát") { Subtitle = $"Một vòng {N(HoatBatRules.CycleLength)} điểm" };
        p.Text($"Chơi gì cũng được điểm. Đủ mốc thì mở rương, đủ {N(HoatBatRules.CycleLength)} điểm thì sang vòng mới. " +
               $"Mỗi 100 điểm còn được 1 Huân Chương Anh Hùng và {HoatBatRules.ChiChungPer100} Hiệp Nghĩa Chi Chứng.");
        foreach (var g in HoatBatGuide.Sources(c.Db, 12).GroupBy(s => s.Group))
            p.Heading(g.Key == HoatBatGuide.Dungeons ? "Phụ bản, vượt hết các ải ở chuyển sinh 12" : g.Key).Facts(g.Select(s => (StripNote(s.Name) + (s.ReqChuyenSinh > 0 ? $" (chuyển sinh {s.ReqChuyenSinh})" : ""), s.Points)).ToArray());
        return p;
    }

    private static WikiPage DaTauPage(WikiContext c)
    {
        var p = new WikiPage("act/datau", Activities, "Nhiệm vụ Dã Tẩu") { Subtitle = $"{DaTauRules.RoundLength} nhiệm vụ một lượt, làm lại không giới hạn" };
        p.Text("Dã Tẩu nhờ tìm một vật phẩm. Tìm được thì mang về đổi lấy kinh nghiệm, bạc và danh vọng. Nhiệm vụ thứ 20 và 30 của lượt thưởng lớn hơn hẳn.");
        p.List(
            $"Bật tự nhặt trong Cài Đặt thì vật phẩm Dã Tẩu trong {Num(AutoPickupRules.Range)} m tự vào túi.",
            "Một số vật phẩm do NPC giữ: gặp NPC có dòng \"Nhiệm Vụ Dã Tẩu\".",
            "Hủy nhiệm vụ khó thì mất 1 tích lũy, trừ khi còn lượt hủy miễn phí từ Lịch Duyệt.");
        p.Heading("Hệ số thưởng theo tích lũy").Facts(new[] { 0 }.Concat(DaTauRules.MilestoneThresholds).GroupBy(DaTauRules.RewardMultiplier)
            .Select(g => ($"Từ {g.First()}", $"× {Num(g.Key)}")).ToArray());
        p.Heading("Trang bị ở mốc tích lũy");
        for (int i = 0; i < DaTauRules.MilestoneThresholds.Length; i++)
            if (DaTauRules.MilestoneGear[i] > 0 && c.Item(DaTauRules.MilestoneGear[i]) is { } gear)
                p.Entry(gear.IconPath, gear.Name, $"Tích lũy {DaTauRules.MilestoneThresholds[i]}");
        p.Heading("Vật phẩm có thể được nhờ tìm");
        for (int s = 12; s <= 89; s++)
        {
            int item = DaTauRules.ItemIndex(s);
            if (c.ItemName(item) is not { Length: > 0 } name) continue;
            p.Entry(c.Item(item)?.IconPath ?? "", name, "", StoryQuestRules.StripColor(DaTauRules.Hint(s)).Trim());
        }
        return p;
    }

    private static WikiPage SuMonPage(WikiContext c)
    {
        var p = new WikiPage("act/sumon", Activities, "Nhiệm vụ Sư Môn") { Subtitle = "Nhận ở Chưởng Môn của phái" };
        p.Text("Mỗi lần nhận được chọn một trong ba việc. Thưởng kinh nghiệm, điểm cống hiến sư môn và danh vọng.");
        p.List(
            $"Săn quái: tối đa {SuMonRules.MaxSweepCount} con. Hạ một Tinh Anh cùng loại tính bằng {SuMonRules.EliteKillWorth} con.",
            $"Săn Tinh Anh: hạ {SuMonRules.EliteHuntCount} Tinh Anh, thưởng cao hơn.",
            "Săn boss: khó nhất, thưởng cao nhất.");
        p.Heading("Đáng chú ý").List(
            "Tích lũy 50 nhiệm vụ: nhận Mật Tịch Sơ Cấp.",
            "Từ 60 nhiệm vụ: nhận dần các cuốn Yếu Quyết.",
            "Có Lệnh Bài Sư Môn thì vào Mật Thất đánh Mộc Nhân để hoàn thành nhiệm vụ đang nhận.");
        p.Entry("", "Mật Tịch và Yếu Quyết", "", "", "grow/mattich").Entry("", "Mật Thất Sư Môn", "", "", DungeonId("mat_that_su_mon"));
        return p;
    }

    private static WikiPage HiepKhachPage(WikiContext c)
    {
        var p = new WikiPage("act/hiepkhach", Activities, "Hiệp Khách Hành") { Subtitle = $"{HiepKhachHanhRules.TaskNames.Length} việc, {HiepKhachHanhRules.Milestones.Length} rương" };
        p.Text($"Làm các việc dưới đây để tích điểm, đủ mốc {string.Join(", ", HiepKhachHanhRules.Milestones)} thì mở rương.");
        string[] names = { "", "Vượt ải hoạt động", "Boss thế giới", "Boss triệu hồi", "Thủ lĩnh và mốc lớn" };
        foreach (var g in HiepKhachHanhRules.TaskNames.Select((n, i) => (n, fg: i + 1)).GroupBy(t => HiepKhachHanhRules.Group(t.fg)).OrderBy(g => g.Key))
            p.Heading(names[g.Key]).Facts(g.Select(t => (t.n, HiepKhachHanhRules.Rule(t.fg) is var r && r.Max > 1 ? $"{r.Points} điểm, tối đa {r.Max} lần" : $"{r.Points} điểm")).ToArray());
        return p;
    }

    private static WikiPage GuildPage(WikiContext c)
    {
        var p = new WikiPage("act/guild", Activities, "Bang hội") { Subtitle = "Phúc lợi và nhiệm vụ bang" };
        p.Text($"Mở cửa sổ Bang Hội{c.Key("guild")}. Bang lên cấp bằng ngân quỹ. Sứ Giả Bang Hội phát phúc lợi và bán đồ theo cấp bang.");
        p.Heading($"Nhiệm vụ bang, cần bang cấp {GuildQuestRules.MinGuildLevel}").List(
            "Nộp vật phẩm được yêu cầu.",
            $"Hạ {GuildQuestRules.KillTarget} quái được chỉ định.",
            $"Hoàn thành một phụ bản được chỉ định: {string.Join(", ", GuildQuestRules.DungeonNames.Skip(1))}.",
            $"Mỗi việc cho 1 Lệnh Bài Bang Hội. Xong cả ba thì nhận thêm 5 lệnh bài, {c.ItemName(GuildQuestRules.SinhThanCang)} và {c.ItemName(GuildQuestRules.KinhMachKimNhan)}.");
        p.Entry("", "Yến Tiệc Bang Hội", "", "", "act/yentiec");
        return p;
    }

    private static WikiPage YenTiecPage(WikiContext c)
    {
        var p = new WikiPage("act/yentiec", Activities, "Yến Tiệc Bang Hội") { Subtitle = "Đứng gần bàn tiệc để nhận kinh nghiệm" };
        p.Text($"Đầu Bếp Bang Hội xuất hiện mỗi {Time(YenTiecRules.ChefPeriodSeconds)}, ở lại {Time(YenTiecRules.ChefLifetimeSeconds)}. Có Bộ Nấu Bếp và nguyên liệu thì gặp Đầu Bếp để mở tiệc.");
        p.List(
            $"Tiệc kéo dài {Time(YenTiecRules.Ticks * YenTiecRules.TickSeconds)}, cứ {Num(YenTiecRules.TickSeconds)} giây chia thưởng một lần cho người đứng gần.",
            $"Dâng thêm món để tăng thưởng: {string.Join(", ", YenTiecRules.DishNames.Skip(1))}.",
            $"Hết tiệc được {HoatBatRules.YenTiec} hoạt bát.");
        p.Heading("Đổi Lệnh Bài Bang Hội").Facts(
            ("Sách kỹ năng đồng hành sơ cấp", $"{YenTiecRules.Exchange(1).cost} lệnh bài và 1 {c.ItemName(YenTiecRules.KimNgocDiep)}"),
            ("Sách kỹ năng đồng hành cao cấp", $"{YenTiecRules.Exchange(2).cost} lệnh bài và 1 {c.ItemName(YenTiecRules.KimNgocDiep)}"),
            (c.ItemName(YenTiecRules.TuChanYeuQuyet), $"{YenTiecRules.Exchange(3).cost} lệnh bài"));
        return p;
    }

    private static WikiPage TuLinhPage(WikiContext c)
    {
        var p = new WikiPage("act/tulinh", Activities, "Cây Tứ Linh") { Subtitle = "Trồng trong thành, thu bốn loại quả" };
        p.Text($"Dùng {c.ItemName(TuLinhRules.Seed)} trong thành thị để trồng. Mỗi người chỉ có một cây, tồn tại {Time(TuLinhRules.LifetimeSeconds)}.");
        p.List(
            $"Tưới bằng {c.ItemName(TuLinhRules.TienLo)}, mỗi lần cách nhau {Time(TuLinhRules.NourishCooldownSeconds)}. Tưới đủ {TuLinhRules.MaxGrowth} lần thì thu hoạch.",
            "Không tưới đủ trước khi hết giờ thì cây héo mất.",
            $"Thu hoạch được {HoatBatRules.TuLinh} hoạt bát và một loại quả ngẫu nhiên.",
            $"Đủ {string.Join(", ", new[] { TuLinhRules.ThanhLongQua, TuLinhRules.HoaPhuongHoa, TuLinhRules.BachHoDiep, TuLinhRules.HuyenVuCan }.Select(c.ItemName))} thì đổi một {c.ItemName(TuLinhRules.TienLinhQua)} ở Lưu Điển.");
        p.Entry("", "Đồng Hành", "", "Tiên Linh Quả dùng để lên cấp đồng hành.", "grow/companion");
        return p;
    }

    private static WikiPage CaoThuPage(WikiContext c)
    {
        var p = new WikiPage("act/caothu", Activities, "Cao Thủ Môn Phái") { Subtitle = "Khiêu chiến cao thủ của mười phái" };
        if (c.Db.WorldBosses.CaoThu is not { } ct) return p;
        p.Text($"Cứ {Time(ct.PeriodSeconds)} có một cao thủ xuất hiện, chờ {Time(ct.NpcLifetimeSeconds)}. Nói chuyện để khiêu chiến, bạn có {Time(ct.FightLifetimeSeconds)} để thắng. " +
               "Cần chuyển sinh 1 trở lên. Thấy khó thì chọn Giảm Cấp Độ Cao Thủ trước khi đánh.");
        p.Heading("Danh sách");
        foreach (var e in ct.Entries) p.Entry("", c.UnitName(e.BossUnitId), "", Announced(c, e.Announce, new[] { e.Spawn }) + ".", BossId(e.BossUnitId));
        return p;
    }

    private static WikiPage ChestPage(WikiContext c)
    {
        var p = new WikiPage("act/chest", Activities, "Rương Tài Nguyên") { Subtitle = $"Mỗi {Time(ResourceChests.Period)}" };
        p.Text($"Mỗi đợt có 12 rương ở bốn vùng ngẫu nhiên, tồn tại {Time(ResourceChests.Lifetime)}. Mở rương được tài nguyên quân dụng, {HoatBatRules.ResourceChest} hoạt bát và có thể tăng kinh nghiệm nghề.");
        p.Heading("Các vùng có thể xuất hiện").List(ResourceChests.RegionNames);
        return p;
    }

    private static WikiPage ThanhHoaPage(WikiContext c)
    {
        var p = new WikiPage("act/thanhhoa", Activities, "Thánh Hỏa Đàn") { Subtitle = "Gom lửa năm màu" };
        p.Text($"Dùng các ngọn lửa {string.Join(", ", Enumerable.Range(ThanhHoaDanRules.FirstFlame, ThanhHoaDanRules.LastFlame - ThanhHoaDanRules.FirstFlame + 1).Select(c.ItemName).Where(n => n.Length > 0))} " +
               $"để tích lửa, mỗi màu tối đa {ThanhHoaDanRules.MaxPerColor}. Đủ năm màu thì đổi thưởng ở Thánh Hỏa Đàn.");
        return p;
    }
}
