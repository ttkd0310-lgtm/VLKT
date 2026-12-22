using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VLKT.Core.Wiki;

/// <summary>Nhiệm vụ cốt truyện: hướng dẫn từng bước, dùng chính phần mô tả mục tiêu của Sổ Nhiệm Vụ.</summary>
public static partial class WikiBuilder
{
    private const int TanThuChain = 15;

    private static IEnumerable<WikiPage> QuestPages(WikiContext c)
    {
        var p = new WikiPage("quest", Quests, "Danh sách chuỗi nhiệm vụ") { Subtitle = "Người giao, cấp và số bước" };
        p.Text($"Sổ Nhiệm Vụ{c.Key("quests")} chỉ hiện bước đang làm. Ở đây có đủ các bước để chuẩn bị trước.");
        p.Text($"Các chuỗi Hoàng Kim cho thêm {KinhMachCatalog.PointsPerGoldenQuest} điểm Kinh Mạch khi hoàn thành.");
        var pages = new List<WikiPage>();
        if (c.Db.Story is { } story)
        {
            var ctx = QuestContext(c);
            foreach (var (id, chain) in story.Chains.Where(k => k.Value.Name.Length > 0).OrderBy(k => k.Key == TanThuChain ? 0 : 1).ThenBy(k => k.Value.Level).ThenBy(k => k.Key))
            {
                var page = QuestPage(c, story, id, chain, ctx);
                pages.Add(page);
                p.Entry("", page.Title, page.Subtitle, chain.Npc.Length > 0 ? $"Nhận ở {chain.Npc}." : "", page.Id);
            }
        }
        yield return p;
        foreach (var q in pages) yield return q;
    }

    private static StoryObjectiveContext QuestContext(WikiContext c)
    {
        var place = new Dictionary<string, string>();
        void Add(string unit, string announce) { if (WikiContext.AnnouncedPlace(announce) is { Length: > 0 } a) place.TryAdd(unit, a); }
        foreach (var h in c.Db.WorldBosses.HoangKim) Add(h.UnitId, h.Announce);
        foreach (var o in c.Db.WorldBosses.Once) Add(o.UnitId, o.Announce);
        foreach (var f in c.Db.WorldBosses.FollowUps) Add(f.UnitId, f.Announce);
        var droppedBy = StealData.ItemByUnit.ToLookup(k => k.Value, k => k.Key);
        return new StoryObjectiveContext
        {
            UnitName = c.UnitName, ItemName = c.ItemName, ScheduledBossPlace = u => place.GetValueOrDefault(u),
            CreepsDropping = i => droppedBy[i].ToList(),
        };
    }

    private static WikiPage QuestPage(WikiContext c, StoryQuestCatalog story, int id, StoryChainDef chain, StoryObjectiveContext ctx)
    {
        bool gold = StoryQuestCatalog.HoangKimChains.Contains(id);
        var p = new WikiPage($"quest/{id}", Quests, StoryQuestRules.StripColor(chain.Name))
        {
            Group = gold ? "Nhiệm vụ Hoàng Kim" : "Nhiệm vụ khác", Subtitle = $"Từ cấp {System.Math.Max(1, chain.Level)}, {chain.Steps} bước",
        };
        p.Facts(("Người giao", chain.Npc), ("Nơi", chain.Location), ("Cần cấp", N(System.Math.Max(1, chain.Level))));
        p.Heading("Các bước");
        for (int step = 0; step < chain.Steps; step++)
        {
            var tasks = Tasks(story, id, step, ctx);
            string told = step > 0 && step - 1 < chain.StepText.Count ? StoryQuestRules.StripColor(chain.StepText[step - 1]).Trim() : "";
            if (id == TanThuChain && step > 0 && step - 1 < TanThuRules.StepText.Length) told = TanThuRules.StepText[step - 1];
            string body = string.Join('\n', tasks.Select(t => "• " + t));
            if (body.Length + told.Length == 0) continue;
            p.Entry("", $"Bước {step + 1}", "", body.Length > 0 && told.Length > 0 ? $"{body}\n{told}" : body + told);
        }
        if (id != TanThuChain && StoryQuestRules.StepSilver(id, 1) is > 0 and var first)
        {
            long last = StoryQuestRules.StepSilver(id, chain.Steps);
            p.Heading("Thưởng").List(
                $"Mỗi bước: 100 danh vọng và {(first == last ? N(Paid(first)) : $"{N(Paid(first))} đến {N(Paid(last))}")} bạc, kèm kinh nghiệm.",
                gold ? $"Xong chuỗi: {KinhMachCatalog.PointsPerGoldenQuest} điểm Kinh Mạch." : "");
        }
        return p;
    }

    private static long Paid(long silver) => (long)System.Math.Round(silver * 1.3);

    /// <summary>Việc của một bước như Sổ Nhiệm Vụ hiện, bỏ phần tiến độ ("0/10" thành "10").</summary>
    private static List<string> Tasks(StoryQuestCatalog story, int chain, int step, StoryObjectiveContext ctx)
    {
        var state = new ProgressionState();
        state.Story.Step[chain] = step;
        if (chain == TanThuChain) state.Repeatable.TanThuStage = step;
        return StoryObjectives.Describe(story, chain, state, 0, 0, ctx)
            .Select(l => Regex.Replace(Regex.Replace(l.Text, @": 0/(\d+)", ": $1"), @" \(hiện 0\)", "").Trim())
            .Where(t => t.Length > 0).Distinct().ToList();
    }
}
