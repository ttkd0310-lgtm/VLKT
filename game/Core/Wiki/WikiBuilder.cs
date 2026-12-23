using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>
/// Dựng toàn bộ wiki trong game. Số liệu luôn đọc từ dữ liệu và hằng số luật đang chạy (không chép tay) để sửa cân bằng
/// thì wiki tự đúng theo. Chỉ phần diễn giải là chữ viết sẵn. Mỗi mục nằm ở một tệp WikiBuilder.*.cs.
/// </summary>
public static partial class WikiBuilder
{
    public const string Start = "Bắt đầu", Sects = "Môn phái", Mechanics = "Cơ chế", Growth = "Phát triển", Bosses = "Boss",
        Dungeons = "Phụ bản", Activities = "Hoạt động", Quests = "Nhiệm vụ", Npcs = "NPC", Areas = "Khu vực và quái";

    public static readonly IReadOnlyList<string> Categories =
        new[] { Start, Sects, Mechanics, Growth, Bosses, Dungeons, Activities, Quests, Npcs, Areas };

    public const string HomeId = "start";

    public static WikiBook Build(WikiContext c)
    {
        var pages = new List<WikiPage>();
        pages.AddRange(StartPages(c));
        pages.AddRange(SectPages(c));
        pages.AddRange(MechanicPages(c));
        pages.AddRange(GrowthPages(c));
        pages.AddRange(BossPages(c));
        pages.AddRange(DungeonPages(c));
        pages.AddRange(ActivityPages(c));
        pages.AddRange(QuestPages(c));
        pages.AddRange(NpcPages(c));
        pages.AddRange(AreaPages(c));
        return new WikiBook(Categories, pages);
    }

    private static string N(long v) => WikiContext.N(v);
    private static string Pct(double fraction) => WikiContext.Pct(fraction);
    private static string Num(double v) => WikiContext.Num(v);
    private static string Time(double seconds) => WikiContext.Time(seconds);

    /// <summary>"Cấp 60" hoặc "Cấp 60, chuyển sinh 2".</summary>
    private static string LevelText(int level, int cs) => cs > 0 ? $"Cấp {level}, chuyển sinh {cs}" : $"Cấp {level}";

    private static IEnumerable<string> Lines(IEnumerable<StatModifier> mods) => mods.Select(StatText);

    /// <summary>Tên chỉ số trong bảng nhân vật có mục "% chính xác"; viết trong câu thì bỏ ký hiệu đầu.</summary>
    private static string StatText(StatModifier m) => StatLabels.Line(m) is var l && l.StartsWith("% ", System.StringComparison.Ordinal) ? Cap(l[2..]) : StatLabels.Line(m);

    private static IEnumerable<WikiPage> StartPages(WikiContext c)
    {
        var home = new WikiPage(HomeId, Start, "Chào mừng đến wiki") { Subtitle = "Tra cứu mọi thứ trong game mà không cần thoát ra" };
        home.Text("Chọn một mục ở cột bên trái, hoặc gõ vào ô tìm kiếm. Gõ không dấu cũng được, ví dụ \"boss hoang kim\" hay \"tang kiem\". " +
                "Có thể tìm cả tên vật phẩm để biết boss hay phụ bản nào rơi, hoặc NPC nào bán.")
            .Text("Số liệu trong wiki lấy trực tiếp từ dữ liệu game đang chạy nên luôn khớp với trận bạn đang chơi.")
            .Heading("Nên đọc trước")
            .Entry("", "Phím điều khiển", "", "Di chuyển, dùng chiêu và mở các cửa sổ.", "start/keys")
            .Entry("", "Lộ trình cho người mới", "", "Nên làm gì từ cấp 1 đến chuyển sinh đầu tiên.", "start/path")
            .Entry("", "Ngũ hành tương khắc", "", "Vì sao cùng một chiêu lại đánh con này đau, con kia không.", "mech/element")
            .Entry("", "Tiềm năng", "", "Cộng điểm vào đâu cho đúng môn phái.", "mech/potential")
            .Entry("", "Nội dung Mở rộng", "", "Khám phá, sự kiện dọc đường, thiên kiếp, ngự kiếm.", "start/mo-rong")
            .Heading("Trong wiki có gì");
        var about = new (string Cat, string Text)[]
        {
            (Sects, $"{c.Db.Sects.Count} môn phái, {c.Db.Sects.Values.Sum(s => s.Branches.Count)} nhánh và toàn bộ kỹ năng."),
            (Mechanics, "Sát thương, ngũ hành, tiềm năng, trạng thái xấu, kinh nghiệm, trọng thương."),
            (Growth, "Chuyển sinh, hóa cảnh, kinh mạch, mật tịch, cường hóa, danh hiệu."),
            (Bosses, "Nơi và giờ xuất hiện, chiêu thức, phần thưởng của từng boss."),
            (Dungeons, "Điều kiện vào, cách qua từng ải, đồ rơi."),
            (Activities, "Hoạt bát, Dã Tẩu, Sư Môn, bang hội và các hoạt động theo giờ."),
            (Quests, "Hướng dẫn từng bước các chuỗi nhiệm vụ cốt truyện."),
            (Npcs, "NPC nào làm gì, bán gì, đứng ở đâu."),
            (Areas, "Đi đâu để luyện cấp, quái nào rơi vật phẩm Dã Tẩu."),
        };
        foreach (var (cat, text) in about) home.Entry("", cat, "", text, "cat:" + cat);
        yield return home;
        yield return ExpansionPage(c);

        var keys = new WikiPage("start/keys", Start, "Phím điều khiển") { Subtitle = "Đổi được trong Cài Đặt" };
        keys.Heading("Chuột").List(
            "Chuột phải xuống đất: chạy tới đó.",
            "Chuột phải vào quái: tấn công.",
            "Bấm vào NPC: nói chuyện, mua bán, nhận nhiệm vụ.");
        if (c.Keys.Count > 0) keys.Heading("Bàn phím").Facts(c.Keys.Where(k => k.Key.Length > 0).Select(k => (k.Label, k.Key)).ToArray());
        keys.Heading("Lệnh chat").Text("Gõ vào khung chat. Các lệnh thử nghiệm chỉ chạy khi bật chế độ Test.");
        keys.Facts(ChatCommandHelp.Commands.Select(k => (k.Syntax, k.Meaning)).ToArray());
        yield return keys;

        var path = new WikiPage("start/path", Start, "Lộ trình cho người mới") { Subtitle = "Từ cấp 1 đến chuyển sinh" };
        path.Heading("Cấp 1 đến 30: làm quen").List(
                $"Gặp Dã Tẩu ở Biện Kinh để làm chuỗi Tân Thủ. Xong chuỗi thì nhận gói Phúc Lợi Tân Thủ{c.Key("lichduyet")}: {PhucLoiRules.Describe(0)}.",
                $"Mỗi cấp được 4 điểm tiềm năng và 1 điểm kỹ năng. Cộng tiềm năng ở cửa sổ Nhân Vật{c.Key("character")}, kỹ năng ở cửa sổ Kỹ Năng{c.Key("skills")}.",
                "Nhận nhiệm vụ Dã Tẩu và Sư Môn đều đặn, đây là nguồn kinh nghiệm và bạc ổn định nhất.")
            .Heading("Cấp 30 đến 100: có trang bị và đồng đội").List(
                $"Mở Bản Đồ{c.Key("map")} để xem phụ bản nào đã đủ cấp vào. Tàng Kiếm Sơn Trang và Thái Hư Huyễn Cảnh không cần chuyển sinh.",
                "Cường hóa trang bị luôn thành công, chỉ tốn vàng và đá, nên cứ nâng món đang mặc.",
                "Làm các chuỗi nhiệm vụ hoàng kim để lấy bạc, danh vọng và điểm kinh mạch.")
            .Heading("Cấp 100: chuyển sinh").List(
                "Đạt cấp 100 thì gặp Thế Ngoại Cao Nhân chọn hướng rồi chuyển sinh. Bạn về cấp 40 nhưng mạnh hơn hẳn và mở phụ bản mới.",
                "Ở cấp 100, kinh nghiệm thừa được đổi thành kinh nghiệm Hóa Cảnh.")
            .Heading("Đọc thêm")
            .Entry("", "Phúc Lợi và Lịch Duyệt", "", "Quà miễn phí theo mức độ chơi.", "grow/lichduyet")
            .Entry("", "Chuyển sinh", "", "Bốn hướng và chỉ số mỗi hướng.", "grow/rebirth")
            .Entry("", "Luyện cấp ở đâu", "", "Quái theo cấp và nơi đứng.", "area/leveling");
        yield return path;
    }
}
