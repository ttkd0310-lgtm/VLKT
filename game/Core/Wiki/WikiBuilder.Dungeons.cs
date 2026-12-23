using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VLKT.Core.Wiki;

/// <summary>Phụ bản: điều kiện vào, từng ải, boss, phần thưởng.</summary>
public static partial class WikiBuilder
{
    private static string DungeonId(string id) => "dungeon/" + id;

    private static string DungeonName(DungeonDefinition d) => StripNote(d.Name);

    /// <summary>Bỏ ghi chú trong ngoặc ở cuối tên ("Cửu Tầng Yêu Tháp (9 Tầng...)").</summary>
    private static string StripNote(string name) => Regex.Replace(name, @"\s*\([^()]*\)$", "");

    /// <summary>NPC mở phụ bản (ngoài cửa sổ Bản Đồ, nơi vào được mọi phụ bản).</summary>
    private static readonly Dictionary<string, string> DungeonNpc = new()
    {
        ["thu_vien_thach_co"] = "n02T", ["sat_thu_duong"] = "n070", ["thien_mon_tran"] = "n03V", ["tang_kiem"] = "n05L", ["thai_hu"] = "n067",
        ["luong_son_bac"] = "n02J", ["tu_quang_cac"] = "n06S", ["yen_tiec_long_mon"] = "n0AS", ["nhat_pham_duong"] = "n0B0", ["cuu_tang_yeu_thap"] = "n0AF",
        ["quang_minh_dinh"] = "n0ER",
    };

    private static string DungeonReq(DungeonDefinition d) => LevelText(d.ReqLevel, 0) is var lv && d.ReqChuyenSinh > 0
        ? $"Chuyển sinh {d.ReqChuyenSinh}" : d.LevelAlwaysRequired ? $"{lv}, kể cả khi đã chuyển sinh" : lv;

    internal static string StageTitle(DungeonStageDef s) => Readable(s.Name);

    /// <summary>"CS9" → "chuyển sinh 9" và các ký hiệu so sánh thành chữ.</summary>
    private static string Readable(string t)
    {
        t = Regex.Replace(t, @"\bCS(\d+)", "chuyển sinh $1");
        t = t.Replace("<=30% HP", "còn từ 30% sinh lực trở xuống").Replace(">= 30", "đạt 30").Replace(" — ", ": ");
        return Regex.Replace(t, @"(\d+)s\b", "$1 giây").Trim();
    }

    private static IEnumerable<WikiPage> DungeonPages(WikiContext c)
    {
        var all = c.Db.Dungeons.Values.OrderBy(d => d.ReqChuyenSinh).ThenBy(d => d.ReqLevel).ToList();
        var p = new WikiPage("dungeon", Dungeons, "Cách đi phụ bản") { Subtitle = "Luật chung và danh sách" };
        p.List(
            $"Mở Bản Đồ{c.Key("map")}, chọn phụ bản để vào. Nhiều phụ bản cũng vào được từ NPC.",
            "Người đã chuyển sinh thì chỉ xét cấp chuyển sinh, không xét cấp nhân vật (trừ nơi ghi rõ).",
            "Độ khó theo người có chuyển sinh thấp nhất trong đội còn đủ điều kiện vào.",
            "Phụ bản có thêm ải mở theo chuyển sinh của đội. Thưởng trả ngay sau mỗi ải và tăng theo chuyển sinh.",
            "Hết giờ thì phụ bản kết thúc, thưởng của các ải đã qua vẫn giữ.",
            "Mỗi người có phần đồ rơi riêng, không giành nhau. Đội càng đông, quái và boss càng nhiều sinh lực và đánh đau hơn.");
        p.Heading("Danh sách");
        foreach (var d in all) p.Entry("", DungeonName(d), DungeonReq(d), DungeonSummary(d), DungeonId(d.Id));
        yield return p;
        foreach (var d in all) yield return DungeonPage(c, d);
    }

    private static string DungeonSummary(DungeonDefinition d)
    {
        int bosses = d.Stages.SelectMany(StageBosses).Distinct().Count();
        return $"{d.Stages.Count} ải" + (bosses > 0 ? $", {bosses} boss" : "") + $", {DungeonTime(d)}.";
    }

    /// <summary>Khu mở không có đồng hồ; Yêu Tháp đếm giờ riêng cho từng tầng.</summary>
    private static string DungeonTime(DungeonDefinition d)
        => d.OpenZone ? "không giới hạn giờ"
            : d.Stages.Count > 0 && d.Stages.All(s => s.StageTimeLimitSeconds > 0) ? $"{Time(d.Stages[0].StageTimeLimitSeconds)} mỗi ải"
            : Time(d.TimeLimitSeconds);

    /// <summary>Tổng thưởng khi vượt hết các ải, từ chuyển sinh thấp nhất vào được tới chuyển sinh 12.</summary>
    private static (string, string)[] StageRewardRows(DungeonDefinition d)
    {
        long Total(string key, int cs) => new DungeonInstance(d, cs, cs).ActiveStages.Sum(s => s.Rewards?.GetValueOrDefault(key)?.At(cs) ?? 0);
        return d.Stages.SelectMany(s => s.Rewards?.Keys ?? Enumerable.Empty<string>()).Distinct()
            .Select(key => (key, low: Total(key, d.ReqChuyenSinh), high: Total(key, 12)))
            .Where(r => r.high > 0)
            .Select(r => (FirstUpper(DungeonStageRewards.Label(r.key)), r.low == r.high ? N(r.high) : $"{N(r.low)} đến {N(r.high)}, tăng theo chuyển sinh"))
            .ToArray();
    }

    private static string FirstUpper(string t) => t.Length == 0 ? t : char.ToUpper(t[0]) + t[1..];

    private static WikiPage DungeonPage(WikiContext c, DungeonDefinition d)
    {
        var p = new WikiPage(DungeonId(d.Id), Dungeons, DungeonName(d))
        {
            Group = d.ReqChuyenSinh == 0 ? "Chưa chuyển sinh" : $"Chuyển sinh {d.ReqChuyenSinh}", Subtitle = DungeonSummary(d),
        };
        string npc = DungeonNpc.GetValueOrDefault(d.Id, "");
        string where = npc.Length > 0 ? c.Where(npc, 1) : "";
        p.Facts(
            ("Điều kiện", DungeonReq(d)),
            ("Thời gian", FirstUpper(DungeonTime(d))),
            ("Vào từ", $"Cửa sổ Bản Đồ{c.Key("map")}" + (npc.Length > 0 ? $" hoặc NPC {c.UnitName(npc)}" + (where.Length > 0 ? $" ({where})" : "") : "")),
            ("Ghi chú", d.Id == "mat_that_su_mon" ? "Mở ở Chưởng Môn khi đang có nhiệm vụ Sư Môn, tốn 1 Lệnh Bài Sư Môn." : ""));
        p.Heading("Thưởng khi vượt hết các ải").Facts(StageRewardRows(d)
            .Append(("Hiệp nghĩa", d.Stages.Any(s => s.HiepNghiaRolls is { Count: > 0 }) ? "Có cơ may nhận thêm 100 mỗi lần tung" : ""))
            .Append(("Hoạt bát", HoatBatGuide.DungeonTotal(d, 12) is > 0 and var most ? $"{HoatBatGuide.DungeonTotal(d, d.ReqChuyenSinh)} đến {most} khi vượt hết các ải, tăng theo chuyển sinh" : "")).ToArray());

        p.Heading("Từng ải");
        foreach (var run in MergeStages(d.Stages))
        {
            var s = run[0];
            string title = run.Count == 1 ? StageTitle(s) : $"Ải {s.StageIndex} đến {run[^1].StageIndex}: {AfterColon(StageTitle(s))}";
            var meta = new List<string>();
            if (System.Math.Max(s.MinChuyenSinh, s.MemberMinChuyenSinh) is var need && need > d.ReqChuyenSinh) meta.Add($"từ chuyển sinh {need}");
            p.Entry("", title, string.Join(", ", meta), Readable(s.ObjectiveText) + (s.ObjectiveText.EndsWith('!') || s.ObjectiveText.EndsWith('.') ? "" : "."));
        }
        var bosses = d.Stages.SelectMany(StageBosses).Distinct().Where(b => c.UnitName(b).Length > 0).ToList();
        if (bosses.Count > 0) p.Heading("Boss");
        foreach (var b in bosses) p.Entry("", c.UnitName(b), "", MobSkillCatalog.For(b) != null ? "Xem chiêu thức và đồ rơi." : "Xem đồ rơi.", BossId(b));
        foreach (string t in d.Stages.SelectMany(s => new[] { s.MobDropTableId, s.HasAnyBoss ? "" : s.DropTableId }).Where(t => t.Length > 0).Distinct())
            c.AddDrops(p, t, "Rơi ở " + StageRange(d, t));
        foreach (string t in d.Stages.Select(s => s.ChestDropTableId).Where(t => t.Length > 0).Distinct()) c.AddDrops(p, t, "Bảo rương");
        return p;
    }

    /// <summary>"ải 1 đến 10", "ải 3, 6, 9": các ải dùng bảng rơi này.</summary>
    private static string StageRange(DungeonDefinition d, string table)
    {
        var at = d.Stages.Where(s => s.MobDropTableId == table || !s.HasAnyBoss && s.DropTableId == table).Select(s => s.StageIndex).ToList();
        return at.Count > 2 && at[^1] - at[0] == at.Count - 1 ? $"ải {at[0]} đến {at[^1]}" : "ải " + string.Join(", ", at);
    }

    private static string AfterColon(string t) => t.IndexOf(": ", System.StringComparison.Ordinal) is >= 0 and var i ? t[(i + 2)..] : t;

    /// <summary>Gộp các ải liền nhau cùng việc (Sát Thủ Đường 18 ải, Thái Hư 10 ải) thành một dòng.</summary>
    private static List<List<DungeonStageDef>> MergeStages(List<DungeonStageDef> stages)
    {
        var runs = new List<List<DungeonStageDef>>();
        foreach (var s in stages)
            if (runs.Count > 0 && runs[^1][0] is var f && f.ObjectiveText == s.ObjectiveText && f.MinChuyenSinh == s.MinChuyenSinh && f.MemberMinChuyenSinh == s.MemberMinChuyenSinh
                && AfterColon(f.Name) == AfterColon(s.Name)) runs[^1].Add(s);
            else runs.Add(new() { s });
        return runs;
    }
}
