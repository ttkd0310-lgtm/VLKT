using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>Môn phái: một trang cho mỗi nhánh, liệt kê đủ kỹ năng theo thứ tự ô.</summary>
public static partial class WikiBuilder
{
    private static string BranchId(string sect, string branch) => $"sect/{sect}/{branch}";

    private static IEnumerable<WikiPage> SectPages(WikiContext c)
    {
        var overview = new WikiPage("sect", Sects, "So sánh các nhánh") { Subtitle = "Vũ khí, hệ và kiểu sát thương" };
        overview.Text("Mỗi môn phái mang một hệ ngũ hành và có từ một đến ba nhánh. Nhánh quyết định vũ khí, bộ kỹ năng và tiềm năng nên cộng.");
        var pages = new List<WikiPage>();
        foreach (var s in c.Db.Sects.Values)
        {
            overview.Heading($"{s.Name}, hệ {UiTextFormatter.Element(s.Element)}");
            foreach (var b in s.Branches)
            {
                var page = BranchPage(c, s, b);
                pages.Add(page);
                overview.Entry(page.Icon, b.Name, $"{b.WeaponType} · {KindName(b.PrimaryDamageKind)}", "", page.Id);
            }
        }
        yield return overview;
        foreach (var p in pages) yield return p;
    }

    private static string KindName(DamageKind k) => k switch
    {
        DamageKind.Physical => "Ngoại công", DamageKind.Internal => "Nội công", _ => "Độc sát",
    };

    private static WikiPage BranchPage(WikiContext c, SectDefinition s, SectBranchDef b)
    {
        var skills = c.Db.Skills.Values.Where(k => k.SectId == s.Id && k.Branch == b.Id).OrderBy(k => k.Slot).ToList();
        var page = new WikiPage(BranchId(s.Id, b.Id), Sects, b.Name)
        {
            Group = s.Name, Subtitle = $"{s.Name} · hệ {UiTextFormatter.Element(s.Element)}",
            Icon = skills.Where(k => k.IconPath.Length > 0).OrderBy(k => k.IsPassive || k.Slot == 0).FirstOrDefault()?.IconPath ?? "",
        };
        page.Facts(
            ("Vũ khí", b.WeaponType),
            ("Sát thương chính", KindName(b.PrimaryDamageKind)),
            ("Hệ", UiTextFormatter.Element(s.Element)),
            ("Khắc", Counters(s.Element)),
            ("Bị khắc bởi", CounteredBy(s.Element)));

        var rules = b.PotentialRules.Count > 0 ? b.PotentialRules : s.PotentialRules;
        page.Heading("Tiềm năng nên cộng");
        page.Text(KindAdvice(b.PrimaryDamageKind) + (rules.Count > 0 ? " Riêng nhánh này còn được:" : ""));
        page.List(rules.Select(r => $"Mỗi {(r.Step > 1 ? $"{r.Step} điểm" : "điểm")} {StatLabels.Name(r.Potential)}: {StatText(new StatModifier("", r.Stat, r.PerPoint))}."));

        var growth = ProgressionState.MatTichGrowthFor(s.Id, b.Id);
        page.List($"Mật Tịch của nhánh tăng: {string.Join(", ", new[] { (growth.Sm, StatKey.SucManh), (growth.Gc, StatKey.GanCot), (growth.Nc, StatKey.NoiCong), (growth.Tp, StatKey.ThanPhap) }.Where(g => g.Item1 > 0).OrderByDescending(g => g.Item1).Select(g => StatLabels.Name(g.Item2)))}.");

        page.Heading("Kỹ năng chủ động");
        foreach (var k in skills.Where(k => !k.IsPassive)) AddSkill(page, c, k);
        page.Heading("Kỹ năng bị động");
        foreach (var k in skills.Where(k => k.IsPassive)) AddSkill(page, c, k);
        return page;
    }

    private static string KindAdvice(DamageKind k) => k switch
    {
        DamageKind.Physical => "Nhánh ngoại công lấy Sức mạnh làm gốc để tăng sát thương, thêm Gân cốt để đứng được lâu.",
        DamageKind.Internal => "Nhánh nội công lấy Nội công làm gốc để tăng sát thương và nội lực, thêm Gân cốt để đứng được lâu.",
        _ => "Nhánh dùng độc gây sát thương bằng Độc sát, không bị phòng thủ hay ngũ hành cản.",
    };

    private static void AddSkill(WikiPage page, WikiContext c, SkillDefinition k)
    {
        var meta = new List<string>();
        if (k.IsTranPhai) meta.Add("Trấn phái");
        if (k.IsMatTich) meta.Add("Mật tịch");
        if (k.Hotkey.Length > 0 && !k.IsPassive) meta.Add($"Ô {k.Hotkey}");
        if (!k.IsPassive)
        {
            if (k.Cooldown > 0) meta.Add($"Hồi {Num(k.Cooldown)} giây");
            if (k.ManaCost > 0) meta.Add($"{Num(k.ManaCost)} nội lực" + (k.ManaCostPerLevel > 0 ? $" (+{Num(k.ManaCostPerLevel)} mỗi cấp)" : ""));
            if (k.NoKhiCost > 0) meta.Add($"{k.NoKhiCost} nộ khí");
            if (k.Range > 0) meta.Add($"Tầm {Num(System.Math.Round(k.Range))} m");
        }
        if (SkillRequirement(c, k) is { Length: > 0 } req) meta.Add(req);
        page.Entry(k.IconPath, k.Name, string.Join(" · ", meta), SkillText(k));
    }

    private static string SkillRequirement(WikiContext c, SkillDefinition k)
    {
        if (k.IsMatTich) return "mở khi Mật Tịch đạt cấp 10";
        var l = new List<string>();
        if (k.RequiredLevelBase > 0) l.Add($"cấp {k.RequiredLevelBase}" + (k.RequiredChuyenSinh > 0 ? $" chuyển sinh {k.RequiredChuyenSinh}" : ""));
        if (k.PrereqSkillId is { } pre && c.Db.Skills.TryGetValue(pre, out var p)) l.Add($"{p.Name} cấp {k.PrereqLevel}");
        return l.Count > 0 ? "Cần " + string.Join(", ", l) : "";
    }

    /// <summary>Mô tả gốc của chiêu, bố cục lại thành dòng như tooltip kỹ năng.</summary>
    private static string SkillText(SkillDefinition k)
    {
        var layout = SkillDescriptionLayout.Parse(k.Description);
        var l = new List<string>();
        if (layout.Flavor.Length > 0) l.Add(layout.Flavor);
        foreach (var b in layout.Blocks)
        {
            if (b.Title.Length > 0) l.Add(b.IsProc ? $"{b.Title} (tỉ lệ phát động {b.Chance}):" : $"{b.Title}:");
            l.AddRange(b.Lines.Select(x => x.Kind == SkillDescLineKind.MatTich ? $"• Mật Tịch Cao Cấp: {x.Text}" : $"• {x.Text}"));
        }
        l.AddRange(layout.Notes.Select(n => $"Lưu ý: {n}"));
        return string.Join('\n', l);
    }

    private static readonly ElementType[] Five = { ElementType.Kim, ElementType.Moc, ElementType.Tho, ElementType.Thuy, ElementType.Hoa };

    /// <summary>Hệ mà hệ này đánh đau hơn, hỏi thẳng công thức sát thương.</summary>
    private static string Counters(ElementType e)
        => string.Join(", ", Five.Where(d => d != e && DamageCalculator.GetElementMultiplier(e, d) > 1).Select(UiTextFormatter.Element));

    private static string CounteredBy(ElementType e)
        => string.Join(", ", Five.Where(a => a != e && DamageCalculator.GetElementMultiplier(a, e) > 1).Select(UiTextFormatter.Element));
}
