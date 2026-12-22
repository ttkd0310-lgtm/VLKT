using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>NPC theo việc họ làm, và khu vực luyện cấp.</summary>
public static partial class WikiBuilder
{
    private const string TalkOption = "Nhiệm Vụ", DaTauOption = "Nhiệm Vụ Dã Tẩu";

    private static IEnumerable<WikiPage> NpcPages(WikiContext c)
    {
        var groups = new (string Id, string Title, string Text, List<NpcUnitBindingDef> List)[]
        {
            ("npc/sect", "Chưởng môn và sư phụ", "Nhận nhiệm vụ Sư Môn, trang bị phái, bảo điển trấn phái và mật tịch.", new()),
            ("npc/shop", "Cửa hàng và thợ chế tạo", "Mua bán, đổi điểm, nâng trang bị.", new()),
            ("npc/activity", "Phụ bản và hoạt động", "Mở phụ bản, khiêu chiến và nhận thưởng.", new()),
            ("npc/travel", "Đi lại", "Xa phu đưa đi nhanh giữa các vùng.", new()),
            ("npc/quest", "NPC nhiệm vụ", "Giao hoặc nhận nhiệm vụ cốt truyện. Người có ghi Dã Tẩu đôi khi giữ vật phẩm Dã Tẩu cần.", new()),
        };
        foreach (var n in c.Db.NpcCatalog.NpcsByUnitId.Values)
        {
            var titles = OptionTitles(c, n);
            int g = n.Name.StartsWith("Xa Phu", System.StringComparison.Ordinal) || n.Name.Contains("Đới Tung") ? 3
                : titles.Any(t => t.Contains("Sư Môn")) ? 0
                : titles.Any(t => t is not (TalkOption or DaTauOption)) || n.DirectShopSlots.Count > 0
                    ? Wares(c, n).Count > 0 || titles.Any(t => t.Contains("Tẩy") || t.Contains("Ghép") || t.Contains("Khảm") || t.Contains("Thủ Khố")) ? 1 : 2
                : 4;
            groups[g].List.Add(n);
        }
        foreach (var (id, title, text, list) in groups)
        {
            if (list.Count == 0) continue;
            var p = new WikiPage(id, Npcs, title) { Subtitle = $"{list.Count} người" };
            p.Text(text);
            foreach (var n in list.OrderBy(n => n.Name, System.StringComparer.Ordinal)) AddNpc(p, c, n);
            yield return p;
        }
    }

    private static List<string> OptionTitles(WikiContext c, NpcUnitBindingDef n) => n.MenuOptionIds
        .Select(o => c.Db.NpcCatalog.GetMenuOption(o)?.Title ?? "").Where(t => t.Length > 0).Distinct().ToList();

    /// <summary>Tên mọi món NPC bán hoặc đổi.</summary>
    private static List<string> Wares(WikiContext c, NpcUnitBindingDef n) => n.DirectShopSlots
        .Concat(n.MenuOptionIds.SelectMany(o => c.Db.NpcCatalog.GetOptionGrid(o, n.UnitId)?.Slots ?? new()))
        .Where(s => s > 0).Select(s => c.Db.NpcCatalog.GetShopSlot(s)?.Title ?? "").Where(t => t.Length > 0).Distinct().ToList();

    private static void AddNpc(WikiPage p, WikiContext c, NpcUnitBindingDef n)
    {
        var titles = OptionTitles(c, n);
        var wares = Wares(c, n);
        const int shown = 8;
        var text = new List<string>();
        var jobs = titles.Where(t => t != TalkOption || titles.Count == 1).ToList();
        if (jobs.Count > 0) text.Add(string.Join(", ", jobs) + ".");
        if (wares.Count > 0) text.Add("Có: " + string.Join(", ", wares.Take(shown)) + (wares.Count > shown ? $" và {wares.Count - shown} món khác" : "") + ".");
        p.Entry("", n.Name.Replace("[Chưởng Môn] ", ""), c.Where(n.UnitId, 1), string.Join('\n', text), "", string.Join(", ", wares.Skip(shown)));
    }

    private static IEnumerable<WikiPage> AreaPages(WikiContext c)
    {
        var p = new WikiPage("area/leveling", Areas, "Luyện cấp ở đâu") { Subtitle = "Quái ngoài trời theo cấp" };
        p.Text($"Chọn quái ngang hoặc cao hơn cấp của bạn một chút. Vật phẩm ghi kèm là món quái đó rơi, Dã Tẩu hay yêu cầu những món này. Đi nhanh bằng Bản Đồ{c.Key("map")} hoặc Xa Phu.");
        var units = (c.Db.Sandbox?.Units.Values ?? Enumerable.Empty<MobCatalogEntry>())
            .Where(u => !u.IsBoss && u.GrantsExperience && !c.Db.NpcCatalog.NpcsByUnitId.ContainsKey(u.UnitId) && c.UnitName(u.UnitId).Length > 0 && (c.Spawns(u.UnitId).Any() || StealData.ItemByUnit.ContainsKey(u.UnitId)))
            .OrderBy(u => u.ChuyenSinh).ThenBy(u => u.Level).ToList();
        foreach (var g in units.GroupBy(u => (u.ChuyenSinh, Tier: u.ChuyenSinh > 0 ? 0 : (u.Level - 1) / 20)))
        {
            p.Heading(g.Key.ChuyenSinh > 0 ? $"Chuyển sinh {g.Key.ChuyenSinh}" : $"Cấp {g.Key.Tier * 20 + 1} đến {g.Key.Tier * 20 + 20}");
            foreach (var u in g)
            {
                string item = StealData.ItemByUnit.TryGetValue(u.UnitId, out int i) ? c.ItemName(i) : "";
                p.Entry(StealData.ItemByUnit.ContainsKey(u.UnitId) ? c.Item(i)?.IconPath ?? "" : "", c.UnitName(u.UnitId), LevelText(u.Level, u.ChuyenSinh),
                    string.Join('\n', new[] { Cap(c.Where(u.UnitId)), item.Length > 0 ? $"Rơi {item}." : "" }.Where(t => t.Length > 0)));
            }
        }
        yield return p;

        var a = new WikiPage("area/places", Areas, "Các vùng trên bản đồ") { Subtitle = "Đi bằng Xa Phu hoặc cổng dịch chuyển" };
        a.Text("Danh sách những nơi đi thẳng tới được, và quái hoặc boss đứng quanh đó.");
        foreach (var area in XaPhuAreas.All)
        {
            var near = (c.Db.Sandbox?.Units.Values ?? Enumerable.Empty<MobCatalogEntry>())
                .Where(u => u.GrantsExperience && !c.Db.NpcCatalog.NpcsByUnitId.ContainsKey(u.UnitId) && c.Spawns(u.UnitId).Any(s => double.Hypot(s.X - area.Point.X, s.Z - area.Point.Z) < 100))
                .OrderBy(u => u.ChuyenSinh).ThenBy(u => u.Level).Select(u => $"{c.UnitName(u.UnitId)} ({LevelText(u.Level, u.ChuyenSinh).ToLowerInvariant()})").Distinct().Take(8).ToList();
            a.Entry(area.Icon, area.Name, "", near.Count > 0 ? string.Join(", ", near) + "." : "");
        }
        yield return a;
    }
}
