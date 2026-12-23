using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Sổ Nhiệm Vụ (J) chuẩn VLKT 2.396:
/// luôn hiển thị ĐẦY ĐỦ tất cả nhiệm vụ có thể nhận, đang làm, đã xong và các chuỗi nhiệm vụ kinh điển
/// (Nhiệm Vụ Tân Thủ, Nhiệm Vụ Hoàng Kim, Nhiệm Vụ Thế Giới) kèm NPC hướng dẫn, tiến độ và phần thưởng.
/// </summary>
public partial class QuestLogWindow : GameWindow
{
    /// <summary>Chuỗi cốt truyện JASS: Hoàng Kim (z_J) và Thế Giới.</summary>
    private static readonly int[] HoangKimChains = { 1, 2, 3, 4, 5, 6, 7, 18 };
    private static readonly int[] TheGioiChains = { 8, 9, 10, 11, 12, 13, 14 };

    private readonly MainController _main;
    private VBoxContainer _treeList = null!;
    private VBoxContainer _detailBox = null!;
    private string _selectedId = "";
    private string _quickGuideKey = "";

    public QuestLogWindow(MainController main)
    {
        _main = main;
        WindowId = "quests"; WindowTitle = "Nhiệm Vụ"; HotkeyHint = "J";
        HelpText = "Danh sách trái hiển thị toàn bộ nhiệm vụ có thể làm, đang làm và đã xong. Bấm từng mục để xem NPC hướng dẫn, tiến độ và phần thưởng.";
        SetContentSize(new Vector2(630, 560));
    }

    public static string RewardText(QuestDefinition q, ContentDatabase c)
    {
        var sb = new StringBuilder("Thưởng: ");
        var parts = new List<string>();
        if (q.RewardExp > 0) parts.Add($"{UiTextFormatter.Number(q.RewardExp)} kinh nghiệm");
        if (q.RewardSilver > 0) parts.Add($"{UiTextFormatter.Number(q.RewardSilver)} bạc");
        if (q.RewardSuMonPoints > 0) parts.Add($"{q.RewardSuMonPoints * SuMonRules.EarnRate} điểm sư môn");
        foreach (var id in q.RewardItems) parts.Add(c.Items.TryGetValue(id, out var it) ? it.Name : "vật phẩm");
        return parts.Count == 0 ? "Thưởng: không" : sb.Append(string.Join(", ", parts)).ToString();
    }

    protected override void Build()
    {
        var split = new HBoxContainer();
        split.AddThemeConstantOverride("separation", 8);
        Body.AddChild(split);

        // Cột trái: Danh sách đầy đủ Nhiệm Vụ
        var leftCard = new PanelContainer { ThemeTypeVariation = "InsetPanel", CustomMinimumSize = new Vector2(262, 0) };
        var leftV = new VBoxContainer();
        leftV.AddThemeConstantOverride("separation", 6);
        leftV.AddChild(ScreenKit.Text("Nhiệm Vụ", VlktTheme.FontBody, UiColors.GoldBright, true, HorizontalAlignment.Center));
        leftV.AddChild(new ColorRect { Color = new Color(UiColors.Jade, 0.45f), CustomMinimumSize = new Vector2(0, 1) });
        var sc = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _treeList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _treeList.AddThemeConstantOverride("separation", 2);
        sc.AddChild(_treeList);
        leftV.AddChild(sc);
        leftCard.AddChild(leftV);
        split.AddChild(leftCard);

        // Cột phải: Thông Tin chi tiết + 3 nút nhanh
        var rightCard = new PanelContainer { ThemeTypeVariation = "InsetPanel", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var rightV = new VBoxContainer();
        rightV.AddThemeConstantOverride("separation", 6);
        rightV.AddChild(ScreenKit.Text("Thông Tin", VlktTheme.FontBody, UiColors.GoldBright, true, HorizontalAlignment.Center));
        rightV.AddChild(new ColorRect { Color = new Color(UiColors.Jade, 0.45f), CustomMinimumSize = new Vector2(0, 1) });

        var detailScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _detailBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _detailBox.AddThemeConstantOverride("separation", 8);
        detailScroll.AddChild(_detailBox);
        rightV.AddChild(detailScroll);

        rightV.AddChild(new ColorRect { Color = new Color(UiColors.Jade, 0.35f), CustomMinimumSize = new Vector2(0, 1) });
        var quickBox = new VBoxContainer();
        quickBox.AddThemeConstantOverride("separation", 4);
        quickBox.AddChild(MakeQuickBtn("[ Nhiệm Vụ Dã Tẩu ]", "da_tau"));
        quickBox.AddChild(MakeQuickBtn("[ Nhiệm Vụ Sư Môn ]", "su_mon"));
        quickBox.AddChild(MakeQuickBtn("[ Nhiệm Vụ Bang Hội ]", "bang_hoi"));
        quickBox.AddChild(MakeQuickBtn("[ Hiệp Khách Hành ]", "hkh"));
        rightV.AddChild(quickBox);

        rightCard.AddChild(rightV);
        split.AddChild(rightCard);
    }

    private Button MakeQuickBtn(string text, string key)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 30), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        b.AddThemeColorOverride("font_color", UiColors.GoldBright);
        b.Pressed += () => { _quickGuideKey = key; _selectedId = ""; Refresh(); };
        return b;
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _treeList == null) return;
        foreach (var c in _treeList.GetChildren()) { _treeList.RemoveChild(c); c.QueueFree(); }
        foreach (var c in _detailBox.GetChildren()) { _detailBox.RemoveChild(c); c.QueueFree(); }

        var allDbQuests = _main.Content.Quests.Values.OrderBy(q => q.ReqLevel).ToList();
        var progressById = s.Quests.ToDictionary(q => q.QuestId);

        // Tự chọn nhiệm vụ đầu tiên đang làm hoặc có thể nhận để khung Thông Tin không bao giờ trống
        if (string.IsNullOrEmpty(_selectedId) && string.IsNullOrEmpty(_quickGuideKey) && !TanThuRules.IsDone(s.Progression.Repeatable))
            _selectedId = TanThuChainId;
        if (string.IsNullOrEmpty(_selectedId) && string.IsNullOrEmpty(_quickGuideKey))
        {
            var firstActive = allDbQuests.FirstOrDefault(q => progressById.TryGetValue(q.Id, out var p) && !p.TurnedIn);
            var firstAvail = allDbQuests.FirstOrDefault(q => !progressById.ContainsKey(q.Id));
            _selectedId = firstActive?.Id ?? firstAvail?.Id ?? allDbQuests.FirstOrDefault()?.Id ?? "story:1";
        }

        // 1. Nhiệm Vụ Tân Thủ (từ dữ liệu game thật — luôn hiển thị cả Có thể nhận, Đang làm, Đã xong)
        _treeList.AddChild(ScreenKit.Text("Nhiệm Vụ Tân Thủ:", VlktTheme.FontSmall, UiColors.GoldBright, true));
        AddTanThuChainButton(s);
        foreach (var q in allDbQuests)
        {
            progressById.TryGetValue(q.Id, out var prog);
            bool selected = _selectedId == q.Id;
            string prefix;
            Color col;
            if (prog != null && prog.TurnedIn) { prefix = "✔ "; col = UiColors.TextDim; }
            else if (prog != null && prog.Completed) { prefix = "★ "; col = UiColors.Good; }
            else if (prog != null) { prefix = "▶ "; col = UiColors.GoldBright; }
            else if (s.Entity.Level >= q.ReqLevel) { prefix = "! "; col = UiColors.Link; }
            else { prefix = "▸ "; col = UiColors.TextDim; }

            AddTreeButton(q.Id, prefix + q.Title, selected ? UiColors.GoldBright : col, selected);
        }

        // 2-3. Nhiệm Vụ Hoàng Kim / Thế Giới: chuỗi cốt truyện chạy theo JASS (story-quests.json)
        void Chains(string header, int[] ids)
        {
            if (_main.Content.Story is not { } story) return;
            _treeList.AddChild(ScreenKit.Text(header, VlktTheme.FontSmall, UiColors.GoldBright, true));
            foreach (int c in ids)
            {
                if (!story.Chains.TryGetValue(c, out var def)) continue;
                string id = "story:" + c;
                int step = StoryQuestRules.GetStep(s.Progression, c);
                bool selected = _selectedId == id;
                string prefix = step >= def.Steps ? "✔ " : step > 0 ? "▶ " : s.Entity.Level >= def.Level ? "! " : "▸ ";
                Color col = step >= def.Steps ? UiColors.TextDim : step > 0 ? UiColors.GoldBright : s.Entity.Level >= def.Level ? UiColors.Link : UiColors.TextDim;
                AddTreeButton(id, prefix + def.Name, selected ? UiColors.GoldBright : col, selected);
            }
        }
        Chains("Nhiệm Vụ Hoàng Kim:", HoangKimChains);
        Chains("Nhiệm Vụ Thế Giới:", TheGioiChains);

        // Cột phải: Thông Tin chi tiết
        if (!string.IsNullOrEmpty(_quickGuideKey))
            RenderQuickGuide(_quickGuideKey);
        else if (_selectedId == TanThuChainId)
            RenderTanThuChainDetail(s);
        else if (_main.Content.Quests.TryGetValue(_selectedId, out var dbQuest))
            RenderRealQuestDetail(dbQuest, progressById.GetValueOrDefault(dbQuest.Id), s);
        else if (_selectedId.StartsWith("story:") && int.TryParse(_selectedId[6..], out int chain))
            RenderStoryDetail(chain, s);
    }

    private void AddTreeButton(string id, string label, Color color, bool selected)
    {
        var b = new Button
        {
            Text = label,
            Alignment = HorizontalAlignment.Left,
            Flat = !selected,
            CustomMinimumSize = new Vector2(0, 26),
            FocusMode = FocusModeEnum.None,
            ClipText = true
        };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        b.AddThemeColorOverride("font_color", color);
        b.Pressed += () => { _selectedId = id; _quickGuideKey = ""; Refresh(); };
        _treeList.AddChild(b);
    }

    private void RenderRealQuestDetail(QuestDefinition q, QuestProgress? prog, PlayerSession s)
    {
        _detailBox.AddChild(ScreenKit.Text(q.Title, VlktTheme.FontBody + 2, UiColors.GoldBright, true));

        // Nhãn trạng thái rõ ràng
        string statusText;
        Color statusColor;
        if (prog != null && prog.TurnedIn) { statusText = "Trạng thái: Đã hoàn thành"; statusColor = UiColors.TextDim; }
        else if (prog != null && prog.Completed) { statusText = "Trạng thái: Đủ điều kiện — Quay lại NPC trả nhiệm vụ!"; statusColor = UiColors.Good; }
        else if (prog != null) { statusText = "Trạng thái: Đang thực hiện"; statusColor = UiColors.GoldBright; }
        else if (s.Entity.Level >= q.ReqLevel) { statusText = $"Trạng thái: Có thể nhận ngay (yêu cầu Cấp {q.ReqLevel})"; statusColor = UiColors.Link; }
        else { statusText = $"Trạng thái: Chưa đủ cấp (cần Cấp {q.ReqLevel})"; statusColor = UiColors.Warn; }
        _detailBox.AddChild(ScreenKit.Text(statusText, VlktTheme.FontSmall, statusColor, true));

        var npcDef = _main.Content.Npcs.GetValueOrDefault(q.GiverNpcId);
        string npcName = npcDef?.Name ?? "Sứ Giả Tân Thủ";
        string zoneName = npcDef != null ? UiTextFormatter.Zone(npcDef.ZoneId) : "Biện Kinh";
        var npcLbl = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false };
        string actionHint = prog == null ? "tiếp nhận nhiệm vụ" : prog.Completed ? "trả nhiệm vụ và nhận thưởng" : "báo cáo khi hoàn thành";
        npcLbl.Text = $"Tới gặp [color=#{UiColors.Hex(UiColors.Good)}][b]{npcName}[/b][/color] ({zoneName}) để {actionHint}.";
        _detailBox.AddChild(npcLbl);

        var desc = ScreenKit.Text(q.Description, VlktTheme.FontSmall, UiColors.Text, false);
        desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _detailBox.AddChild(desc);

        _detailBox.AddChild(ScreenKit.Text("Mục tiêu:", VlktTheme.FontSmall, UiColors.Accent, true));
        foreach (var o in q.Objectives)
        {
            string key = $"{o.Kind}:{o.TargetId}";
            int have = prog == null ? 0 : System.Math.Min(prog.Counts.GetValueOrDefault(key, prog.Counts.GetValueOrDefault(o.TargetId, 0)), o.RequiredCount);
            bool ok = prog != null && (prog.TurnedIn || have >= o.RequiredCount);
            _detailBox.AddChild(ScreenKit.Text($"  {(ok ? "✔" : "•")} {ObjectiveName(o)}: {have}/{o.RequiredCount}", VlktTheme.FontSmall, ok ? UiColors.Good : UiColors.Text, false));
        }

        var rew = ScreenKit.Text(RewardText(q, _main.Content), VlktTheme.FontSmall, UiColors.GoldBright, false);
        rew.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _detailBox.AddChild(rew);

        if (npcDef != null)
        {
            var talkBtn = ScreenKit.Small($"Gặp {npcName}", () => _main.Hud.OpenNpcDialog(npcDef.Id), 170);
            _detailBox.AddChild(talkBtn);
        }
    }

    private void RenderStoryDetail(int chain, PlayerSession s)
    {
        if (_main.Content.Story?.Chains.TryGetValue(chain, out var def) != true) return;
        int step = StoryQuestRules.GetStep(s.Progression, chain);
        _detailBox.AddChild(ScreenKit.Text(def!.Name, VlktTheme.FontBody + 2, UiColors.GoldBright, true));
        string status = step >= def.Steps ? "Trạng thái: Đã hoàn thành"
            : step > 0 ? $"Trạng thái: Đang làm (bước {step}/{def.Steps})"
            : s.Entity.Level >= def.Level ? $"Trạng thái: Có thể nhận (yêu cầu Cấp {def.Level})" : $"Trạng thái: Chưa đủ cấp (cần Cấp {def.Level})";
        _detailBox.AddChild(ScreenKit.Text(status, VlktTheme.FontSmall, step >= def.Steps ? UiColors.TextDim : UiColors.Good, true));
        if (step == 0 && def.Npc != "")
        {
            var npcLbl = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false };
            npcLbl.Text = $"Tới gặp [color=#{UiColors.Hex(UiColors.Good)}][b]{def.Npc}[/b][/color] tại [color=#{UiColors.Hex(UiColors.Link)}]{def.Location}[/color] để tiếp nhận nhiệm vụ.";
            _detailBox.AddChild(npcLbl);
        }
        for (int i = 0; i < System.Math.Min(step, def.StepText.Count); i++)
        {
            bool cur = i == step - 1 && step < def.Steps;
            var t = ScreenKit.Text((cur ? "▶ " : "✔ ") + StoryQuestRules.StripColor(def.StepText[i]), VlktTheme.FontSmall, cur ? UiColors.Text : UiColors.TextDim, false);
            t.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _detailBox.AddChild(t);
        }
        if (step < def.Steps && _main.Hud.NewHud?.Quests.Guide is { } guide && _main.Content.Story is { } cat)
        {
            // Việc cần làm ở bước hiện tại (suy từ cây lệnh JASS): gặp ai, hạ gì, bao nhiêu, điều kiện cấp / chuyển sinh.
            var lines = StoryObjectives.Describe(cat, chain, s.Progression, s.Entity.Level, s.Entity.ChuyenSinh, guide.Context(s));
            if (lines.Count > 0)
            {
                _detailBox.AddChild(ScreenKit.Text(step == 0 ? "Cách nhận:" : "Việc cần làm:", VlktTheme.FontSmall, UiColors.Accent, true));
                foreach (var l in lines)
                {
                    var t = ScreenKit.Text($"  {(l.Done ? "✔" : "•")} {l.Text}", VlktTheme.FontSmall, l.Done ? UiColors.Good : l.Blocked ? UiColors.Warn : UiColors.Text, false);
                    t.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    _detailBox.AddChild(t);
                }
            }
        }
        _detailBox.AddChild(ScreenKit.Small("Mở Bản Đồ", () => _main.Ui.Windows.Open("map"), 130));
    }

    private void RenderHiepKhach(PlayerSession s)
    {
        var st = s.Progression.HiepKhach;
        _detailBox.AddChild(ScreenKit.Text("Hiệp Khách Hành", VlktTheme.FontBody + 2, UiColors.GoldBright, true));
        _detailBox.AddChild(ScreenKit.Text($"Điểm: {st.Points}   Nhận Linh Phách Đơn: {st.LinhPhachDon}/{HiepKhachHanhRules.MaxLinhPhachDon}", VlktTheme.FontSmall, UiColors.Accent, true));
        int reached = HiepKhachHanhRules.Reached(st.Points);
        for (int xc = 1; xc <= 7; xc++)
        {
            int k = xc;
            string name = HiepKhachHanhRules.ChestNames[xc - 1];
            if (xc <= st.Claimed) _detailBox.AddChild(ScreenKit.Text("✔ " + name, VlktTheme.FontSmall, UiColors.TextDim, false));
            else if (xc == st.Claimed + 1 && reached >= xc)
                _detailBox.AddChild(ScreenKit.Small("Nhận " + name, () => { _main.Net.DoUiAction("hkh", "claim", "", k); Refresh(); }, 230));
            else _detailBox.AddChild(ScreenKit.Text("▸ " + name, VlktTheme.FontSmall, UiColors.Text, false));
        }
        if (st.LinhPhachDon < HiepKhachHanhRules.MaxLinhPhachDon)
            _detailBox.AddChild(ScreenKit.Small($"Đổi Linh Phách Đơn ({(st.LinhPhachDon + 1) * 6} điểm)", () => { _main.Net.DoUiAction("hkh", "lpd"); Refresh(); }, 230));
        for (int fg = 1; fg <= 39; fg++)
        {
            var (max, pts) = HiepKhachHanhRules.Rule(fg);
            int n = st.Tasks.GetValueOrDefault(fg);
            _detailBox.AddChild(ScreenKit.Text($"{HiepKhachHanhRules.TaskNames[fg - 1]}: {n}/{max} (+{pts * n})", VlktTheme.FontSmall, n >= max ? UiColors.Good : UiColors.Text, false));
        }
    }

    private void RenderQuickGuide(string key)
    {
        if (key == "hkh" && _main.Net.LocalSession is { } hs) { RenderHiepKhach(hs); return; }
        var (title, npc, desc) = key switch
        {
            "da_tau" => ("Nhiệm Vụ Dã Tẩu", "Dã Tẩu (Biện Kinh)", "Chuỗi nhiệm vụ tuần hoàn giúp nhận Kinh Nghiệm, Bạc và Tích Lũy liên tục mỗi ngày."),
            "su_mon" => ("Nhiệm Vụ Sư Môn", "Chưởng Môn / Sứ Giả Sư Môn", "Chọn 1 trong 3 nhiệm vụ: quét quái, săn thủ lĩnh hoặc hạ Tinh Anh. Đồng đội đứng gần có cùng mục tiêu được tính chung. Mỗi nhiệm vụ được 2 tích lũy. Không giới hạn số nhiệm vụ."),
            _ => ("Nhiệm Vụ Bang Hội", "Sứ Giả Bang Hội", "Tới gặp Sứ Giả Bang Hội tiếp nhận nhiệm vụ cống hiến để nâng cấp Bang Hội và nhận Lệnh Bài."),
        };
        _detailBox.AddChild(ScreenKit.Text(title, VlktTheme.FontBody + 2, UiColors.GoldBright, true));
        var npcLbl = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false };
        npcLbl.Text = $"Tới gặp [color=#{UiColors.Hex(UiColors.Good)}][b]{npc}[/b][/color] tiếp nhận nhiệm vụ.";
        _detailBox.AddChild(npcLbl);
        var d = ScreenKit.Text(desc, VlktTheme.FontSmall, UiColors.Text, false);
        d.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _detailBox.AddChild(d);
        if (key == "su_mon" && _main.Net.LocalSession is { } sm)
        {
            var st = sm.Progression.Repeatable;
            _detailBox.AddChild(ScreenKit.Text(SuMonRules.TaskText(_main.Net.BuildRepeatableEnv(sm)), VlktTheme.FontSmall, UiColors.Good, false));
            bool hunting = st.SuMonActive && st.SuMonRemaining > 0;
            _detailBox.AddChild(ScreenKit.Small(hunting ? "Tới bãi quái" : "Về sư môn", () => _main.Net.DoUiAction("su_mon_go", hunting ? "target" : "master"), 180));
        }
    }

    private string ObjectiveName(QuestObjectiveDef o) => o.Kind switch
    {
        "kill" => "Hạ " + (_main.Content.Mobs.GetValueOrDefault(o.TargetId)?.Name ?? "quái"),
        "collect" => "Thu thập " + (_main.Content.Items.GetValueOrDefault(o.TargetId)?.Name ?? "vật phẩm"),
        "talk" => "Gặp " + (_main.Content.Npcs.GetValueOrDefault(o.TargetId)?.Name ?? "NPC"),
        "dungeon" => "Hoàn thành " + UiTextFormatter.Dungeon(_main.Content, o.TargetId),
        _ => "Mục tiêu",
    };
}
