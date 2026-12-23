using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>
/// Bước "đi tới nơi" của chuỗi cốt truyện: JASS Vvb(rect, function f) (TriggerRegisterEnterRegion), thân f có z_k.
/// Tọa độ là tọa độ JASS (x, y); thế giới game = (x/64, -y/64).
/// </summary>
public sealed class StoryRegionDef
{
    public string Fn { get; set; } = "";
    public string Rect { get; set; } = "";
    public int Chain { get; set; }
    public int Step { get; set; }
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public JsonElement Body { get; set; }

    public bool ContainsWorld(double wx, double wz)
    {
        (wx, wz) = WorldLayout.Unmap(wx, wz);
        double x = wx * 64, y = -wz * 64;
        return x >= X1 && x <= X2 && y >= Y1 && y <= Y2;
    }

    public (double X, double Z) CenterWorld => WorldLayout.Map((X1 + X2) / 2 / 64, -(Y1 + Y2) / 2 / 64);
}

/// <summary>Việc cần làm ở một bước (chuỗi, lY), suy ra từ chính cây lệnh JASS: ai cần gặp, quái nào cần hạ, cần bao nhiêu.</summary>
public sealed class StoryStepGoal
{
    /// <summary>Gặp NPC để sang bước (nhánh z_y có z_k).</summary>
    public List<TalkGoal> Talks { get; } = new();
    /// <summary>Hạ quái / boss để sang bước (nhánh zfx / zfw có z_k).</summary>
    public List<KillGoal> Kills { get; } = new();
    /// <summary>Bộ đếm E9 / m8 tăng khi hạ quái (Cập nhật nhiệm vụ x/N).</summary>
    public List<CounterGoal> Counters { get; } = new();
    /// <summary>Vật phẩm nhiệm vụ rơi riêng ở bước này (zo5 / zNT).</summary>
    public List<DropGoal> Drops { get; } = new();
    /// <summary>Boss nhiệm vụ triệu hồi ở bước này: gặp NPC (z_y) hoặc đủ bộ đếm (zfx / zfw).</summary>
    public List<SpawnGoal> Spawns { get; } = new();
    public StoryRegionDef? Region { get; set; }
    /// <summary>Vượt ải cuối phụ bản (zKY: Thiên Môn Trận ải 5).</summary>
    public string? Dungeon { get; set; }

    /// <param name="Prereq">Điều kiện bước của chuỗi khác trên cùng nhánh (vd lY[15] == 11: đã xong Tân Thủ).</param>
    public sealed record TalkGoal(string Npc, List<(int Item, int Count)> Items, int MinLevel, int MinCs, string? CounterTab, int CounterNeed,
        List<(int Chain, int Step)> Prereq);
    public sealed record KillGoal(List<string> Targets, bool Boss, double ChancePct);
    public sealed record CounterGoal(string Tab, List<string> Targets, int Need);
    public sealed record DropGoal(int Item, List<string> Targets, double ChancePct);
    public sealed record SpawnGoal(string Fn, string Unit, string? ByNpc);
}

/// <summary>Một dòng mục tiêu hiển thị trên bảng theo dõi / sổ nhiệm vụ. Target: mã unit (NPC / quái) hoặc "region:..." để chỉ đường.</summary>
public sealed record StoryObjectiveLine(string Text, bool Done, bool Blocked, string? Target);

/// <summary>Dữ liệu thế giới mà phần mô tả cần (tên NPC / quái / vật phẩm, số vật phẩm đang có, boss theo lịch).</summary>
public sealed class StoryObjectiveContext
{
    public Func<string, string> UnitName { get; init; } = id => id;
    public Func<int, string> ItemName { get; init; } = i => $"vật phẩm {i}";
    public Func<int, int> ItemCount { get; init; } = _ => 0;
    /// <summary>Boss thế giới theo lịch: trả mô tả nơi xuất hiện (vd "Linh Bảo Sơn"), null nếu không.</summary>
    public Func<string, string?> ScheduledBossPlace { get; init; } = _ => null;
    /// <summary>Vật phẩm thu thập thường rơi từ quái nào (CREEP_ROI_VATPHAM).</summary>
    public Func<int, IReadOnlyList<string>> CreepsDropping { get; init; } = _ => Array.Empty<string>();
}

public static class StoryObjectives
{
    private const string Tag = "Hoàn thành phụ bản";

    /// <summary>Tên nơi của trigger vùng, theo mô tả bước ngay trước (E4 tooltip) và đích cổng dịch chuyển của rect.</summary>
    public static readonly IReadOnlyDictionary<string, string> RegionPlace = new Dictionary<string, string>
    {
        ["uXu6"] = "Trúc Ty Động (cổng bên ngoài Đường Môn)",   // rect U → Do
        ["iecnq"] = "Long Nhãn Động",                             // rect S6 → SS
        ["wMmr"] = "Phong Đô Quỷ Thành",                          // rect Sc
        ["souma"] = "Thiên Sư Động",                              // rect Hd → HB
    };

    /// <summary>Đọc cả ba cây lệnh + trigger vùng thành bảng (chuỗi, bước) → việc cần làm.</summary>
    public static Dictionary<(int Chain, int Step), StoryStepGoal> Build(StoryQuestCatalog cat)
    {
        var map = new Dictionary<(int, int), StoryStepGoal>();
        var needs = new Dictionary<(int, int, string), int>();
        StoryStepGoal G(int c, int s) => map.TryGetValue((c, s), out var g) ? g : map[(c, s)] = new StoryStepGoal();

        void Walk(JsonElement block, List<JsonElement> path, string kind)
        {
            foreach (var st in block.EnumerateArray())
            {
                string t = st.GetProperty("t").GetString()!;
                if (t == "if")
                {
                    foreach (var br in st.GetProperty("br").EnumerateArray())
                    {
                        var p = new List<JsonElement>(path);
                        Atoms(br.GetProperty("c"), p);
                        Walk(br.GetProperty("b"), p, kind);
                    }
                    if (st.TryGetProperty("els", out var els)) Walk(els, path, kind);
                    continue;
                }
                var info = PathInfo.From(path);
                foreach (var (tab, chain, n) in info.CounterNeeds)
                {
                    var key = (chain, info.StepOf(chain) ?? -1, tab);
                    needs[key] = Math.Max(needs.GetValueOrDefault(key), n);
                }
                // set EG = zo5(...) / zNT(...): vật phẩm nhiệm vụ rơi khi hạ quái
                bool setCall = t == "set" && st.GetProperty("e").GetProperty("k").GetString() == "call";
                if (t == "call" || setCall)
                {
                    var call = t == "call" ? st : st.GetProperty("e");
                    string f = call.GetProperty("f").GetString()!;
                    var a = call.GetProperty("a");
                    if (f == "z_k")
                    {
                        int chain = (int)a[2].GetProperty("v").GetInt64();
                        if (info.StepOf(chain) is not int step) continue;
                        var g = G(chain, step);
                        if (kind == "talk" && info.Npc != null)
                        {
                            var cnt = info.CounterNeeds.FirstOrDefault(x => x.Chain == chain);
                            g.Talks.Add(new(info.Npc, info.Items, info.MinLevel, info.MinCs, cnt.Tab, cnt.Need,
                                info.Steps.Where(x => x.Chain != chain).ToList()));
                        }
                        else if (kind != "talk" && info.Targets.Count > 0)
                            g.Kills.Add(new(info.Targets, kind == "bossKill", info.Chance));
                        continue;
                    }
                    if (info.MainChain is not (int mc, int ms)) continue;
                    if ((f == "zo5" || f == "zNT") && info.Targets.Count > 0)
                    {
                        int item = (int)a[0].GetProperty("v").GetInt64();
                        double chance = f == "zo5" && a[3].GetProperty("k").GetString() is "int" or "real" ? a[3].GetProperty("v").GetDouble() : 100;
                        G(mc, ms).Drops.Add(new(item, info.Targets, chance));
                    }
                    else if (cat.Spawns.TryGetValue(f, out var sp))
                        G(mc, ms).Spawns.Add(new(f, sp.Unit, kind == "talk" ? info.Npc : null));
                }
                else if (t == "save" && kind != "talk" && info.Targets.Count > 0)
                {
                    // save E9[c] = E9[c] + 1 dưới điều kiện lw == quái: bộ đếm hạ quái
                    var v = st.GetProperty("v");
                    if (v.GetProperty("k").GetString() != "bin" || v.GetProperty("op").GetString() != "+") continue;
                    string tab = st.GetProperty("tab").GetString()!;
                    int chain = (int)st.GetProperty("i").GetProperty("v").GetInt64();
                    if (info.StepOf(chain) is not int step) continue;
                    var g = G(chain, step);
                    if (g.Counters.All(c => c.Tab != tab)) g.Counters.Add(new(tab, info.Targets, 0));
                }
            }
        }

        Walk(cat.Talk, new(), "talk");
        Walk(cat.CreepKill, new(), "creepKill");
        Walk(cat.BossKill, new(), "bossKill");

        foreach (var ((c, s), g) in map)
            for (int i = 0; i < g.Counters.Count; i++)
            {
                var k = g.Counters[i];
                int need = needs.GetValueOrDefault((c, s, k.Tab));
                g.Counters[i] = k with { Need = need > 0 ? need : 1 };
            }
        foreach (var r in cat.Regions) G(r.Chain, r.Step).Region = r;
        G(4, 24).Dungeon = "thien_mon_tran";
        return map;
    }

    private static void Atoms(JsonElement c, List<JsonElement> outList)
    {
        if (c.GetProperty("k").GetString() == "and") { Atoms(c.GetProperty("l"), outList); Atoms(c.GetProperty("r"), outList); }
        else outList.Add(c);
    }

    private sealed class PathInfo
    {
        public readonly List<(int Chain, int Step)> Steps = new();
        public string? Npc;
        public readonly List<string> Targets = new();
        public readonly List<(int, int)> Items = new();
        public int MinLevel, MinCs;
        public double Chance = 100;
        public readonly List<(string Tab, int Chain, int Need)> CounterNeeds = new();

        public int? StepOf(int chain) => Steps.Where(s => s.Chain == chain).Select(s => (int?)s.Step).FirstOrDefault();
        /// <summary>Bước chính của nhánh: lY đầu tiên không phải Tân Thủ (điều kiện "đã xong Tân Thủ" đi kèm bước 0).</summary>
        public (int, int)? MainChain => Steps.Count == 0 ? null : Steps.FirstOrDefault(s => s.Chain != 15) is { Chain: > 0 } m ? m : Steps[0];

        public static PathInfo From(List<JsonElement> path)
        {
            var p = new PathInfo();
            foreach (var a in path) p.Add(a);
            return p;
        }

        private static bool IsRaw(JsonElement e, out string v)
        {
            v = e.GetProperty("k").GetString() == "raw" ? e.GetProperty("v").GetString()! : "";
            return v != "";
        }

        private static bool IsInt(JsonElement e, out long v)
        {
            v = e.GetProperty("k").GetString() == "int" ? e.GetProperty("v").GetInt64() : 0;
            return e.GetProperty("k").GetString() == "int";
        }

        private static string? VarName(JsonElement e) => e.GetProperty("k").GetString() == "var" ? e.GetProperty("n").GetString() : null;
        private static string? IdxName(JsonElement e) => e.GetProperty("k").GetString() == "idx" ? e.GetProperty("n").GetString() : null;

        private void Add(JsonElement a)
        {
            string k = a.GetProperty("k").GetString()!;
            if (k == "or")
            {
                // (lw=='n01D') or (lw=='n01E')
                var tmp = new List<JsonElement>();
                void Or(JsonElement x) { if (x.GetProperty("k").GetString() == "or") { Or(x.GetProperty("l")); Or(x.GetProperty("r")); } else tmp.Add(x); }
                Or(a);
                foreach (var x in tmp) Add(x);
                return;
            }
            if (k == "call")
            {
                string f = a.GetProperty("f").GetString()!;
                var args = a.GetProperty("a");
                if (f == "VpV") Items.Add(((int)args[1].GetProperty("v").GetInt64(), (int)args[2].GetProperty("v").GetInt64()));
                else if (f == "Vpz")
                {
                    for (int i = 1; i + 1 < args.GetArrayLength(); i += 2)
                    {
                        int it = (int)args[i].GetProperty("v").GetInt64();
                        if (it != 0) Items.Add((it, (int)args[i + 1].GetProperty("v").GetInt64()));
                    }
                }
                return;
            }
            if (k != "bin") return;
            string op = a.GetProperty("op").GetString()!;
            var l = a.GetProperty("l");
            var r = a.GetProperty("r");
            if (l.GetProperty("k").GetString() == "q" && IsInt(r, out long n) && IsInt(l.GetProperty("i"), out long chain))
            {
                string tab = l.GetProperty("tab").GetString()!;
                if (tab == "lY" && op == "==") Steps.Add(((int)chain, (int)n));
                else if (tab != "lY" && op is ">=" or "==") CounterNeeds.Add((tab, (int)chain, (int)n));
                return;
            }
            if (VarName(l) == "Szw" && op == "==" && IsRaw(r, out var npc)) { Npc = npc; return; }
            if (VarName(l) == "lw" && op == "==" && IsRaw(r, out var unit)) { Targets.Add(unit); return; }
            if (IdxName(l) == "Cc" && op == ">=" && IsInt(r, out long lv)) { MinLevel = (int)lv; return; }
            if (IdxName(l) == "CF" && op == ">=" && IsInt(r, out long cs)) { MinCs = (int)cs; return; }
            if (l.GetProperty("k").GetString() == "call" && l.GetProperty("f").GetString() == "GetRandomReal" && op == "<=" && IsInt(r, out long pct))
                Chance = pct;
        }
    }

    /// <summary>Bước đầu (lY = 0): NPC nhận nhiệm vụ và điều kiện. Dùng cho dấu '!' trên đầu NPC.</summary>
    public static bool CanTalk(StoryStepGoal.TalkGoal t, ProgressionState p, int level, int cs) =>
        level >= t.MinLevel && cs >= t.MinCs && t.Prereq.All(x => StoryQuestRules.GetStep(p, x.Chain) == x.Step);

    /// <summary>
    /// Dấu trên đầu NPC gốc (mã unit): '!' có chuỗi nhận được ngay ở đây, '?' là NPC cần gặp ở bước đang làm, '\0' không có.
    /// Chuỗi Tân Thủ (15) do <see cref="TanThuRules.MarkerNpc"/> lo.
    /// </summary>
    public static char Marker(StoryQuestCatalog cat, string npc, ProgressionState p, int level, int cs)
    {
        bool start = false;
        foreach (var (id, def) in cat.Chains)
        {
            if (id == 15) continue;
            int step = StoryQuestRules.GetStep(p, id);
            if (step >= def.Steps || !cat.Goals.TryGetValue((id, step), out var g)) continue;
            foreach (var t in g.Talks)
            {
                if (t.Npc != npc) continue;
                if (step > 0) return '?';
                if (CanTalk(t, p, level, cs)) start = true;
            }
            if (step > 0 && g.Spawns.Any(s => s.ByNpc == npc)) return '?';
        }
        return start ? '!' : '\0';
    }

    /// <summary>Mô tả việc cần làm ở bước hiện tại của chuỗi (mỗi dòng: chữ, đã xong?, bị chặn?, mục tiêu chỉ đường).</summary>
    public static List<StoryObjectiveLine> Describe(StoryQuestCatalog cat, int chain, ProgressionState p, int level, int cs, StoryObjectiveContext ctx)
    {
        var lines = new List<StoryObjectiveLine>();
        int step = StoryQuestRules.GetStep(p, chain);
        if (!cat.Goals.TryGetValue((chain, step), out var g)) return lines;
        string N(string id) => ctx.UnitName(id);
        string Names(IEnumerable<string> ids) => string.Join(" / ", ids.Distinct().Select(N));
        // Boss nhiệm vụ do NPC gọi ra / hiện khi đủ số quái / boss thế giới theo lịch: chỉ đường tới chỗ gọi hoặc chỗ boss.
        string SpawnHint(List<string> targets)
        {
            var sp = g.Spawns.FirstOrDefault(s => targets.Contains(s.Unit));
            if (sp?.ByNpc is { } by) return $" (gặp {N(by)} để gọi ra)";
            if (sp != null) return " (xuất hiện khi đủ số quái)";
            string? place = targets.Select(ctx.ScheduledBossPlace).FirstOrDefault(x => x != null);
            return place != null ? $" (boss thế giới, xuất hiện định kỳ tại {place})" : "";
        }
        string Guide(List<string> targets) => g.Spawns.FirstOrDefault(s => targets.Contains(s.Unit))?.ByNpc ?? targets[0];
        int Cnt(string tab) => tab == "m8" ? p.Story.Count2.GetValueOrDefault(chain) : chain == 15 ? p.Repeatable.TanThuRabbits : p.Story.Count.GetValueOrDefault(chain);

        foreach (var c in g.Counters)
        {
            int have = Math.Min(Cnt(c.Tab), c.Need);
            lines.Add(new($"Hạ {Names(c.Targets)}: {have}/{c.Need}{SpawnHint(c.Targets)}", have >= c.Need, false, Guide(c.Targets)));
        }
        var talkItems = g.Talks.SelectMany(t => t.Items).Select(i => i.Item).ToHashSet();
        foreach (var d in g.Drops)
        {
            if (talkItems.Contains(d.Item)) continue;   // hiện ở dòng vật phẩm của NPC bên dưới
            lines.Add(new($"Hạ {Names(d.Targets)} để lấy {ctx.ItemName(d.Item)}", false, false, d.Targets[0]));
        }
        foreach (var t in g.Talks)
        {
            foreach (var (item, need) in t.Items)
            {
                int have = Math.Min(ctx.ItemCount(item), need);
                var drop = g.Drops.FirstOrDefault(d => d.Item == item);
                IReadOnlyList<string> from = drop?.Targets ?? ctx.CreepsDropping(item);
                string? bossAt = from.Select(ctx.ScheduledBossPlace).FirstOrDefault(x => x != null);
                string src = from.Count == 0 ? ""
                    : bossAt != null ? $" (rơi từ {Names(from.Take(3))}, boss thế giới xuất hiện định kỳ tại {bossAt})"
                    : $" (rơi từ {Names(from.Take(3))})";
                lines.Add(new($"Thu thập {ctx.ItemName(item)}: {have}/{need}{src}", have >= need, false, have >= need ? null : from.FirstOrDefault()));
            }
            if (t.MinLevel > level) lines.Add(new($"Cần đạt cấp {t.MinLevel} (hiện {level})", false, true, null));
            if (t.MinCs > cs) lines.Add(new($"Cần Chuyển Sinh {t.MinCs} (hiện {cs})", false, true, null));
            lines.Add(new(t.Items.Count > 0 ? $"Mang tới {N(t.Npc)}" : $"Gặp {N(t.Npc)}", false, false, t.Npc));
        }
        foreach (var k in g.Kills)
        {
            if (g.Counters.Count > 0 && k.Targets.All(t => g.Counters.Any(c => c.Targets.Contains(t)))) continue; // dòng đếm phía trên đã đủ
            string extra = SpawnHint(k.Targets);
            if (extra == "" && k.ChancePct < 100) extra = $" ({k.ChancePct:0}% mỗi lần hạ)";
            lines.Add(new($"Hạ {Names(k.Targets)}{extra}", false, false, Guide(k.Targets)));
        }
        if (g.Kills.Count == 0)
            foreach (var s in g.Spawns.Where(s => s.ByNpc == null))
                lines.Add(new($"{N(s.Unit)} sẽ xuất hiện, hạ để tiếp tục", false, false, s.Unit));
        if (g.Region is { } r)
            lines.Add(new($"Đi vào {RegionPlace.GetValueOrDefault(r.Fn, "nơi được đánh dấu")} (sao vàng trên bản đồ nhỏ)", false, false, "region:" + r.Fn));
        if (g.Dungeon != null) lines.Add(new($"{Tag} Thiên Môn Trận (hạ trận chủ ải 5)", false, false, null));
        return lines;
    }
}
