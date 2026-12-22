using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Lịch Duyệt (N): cấp hiện tại và cách kiếm điểm, quyền lợi từng cấp, và nhận Phúc Lợi.
/// Các dòng dựng một lần rồi chỉ đổi chữ, để làm mới định kỳ không làm trượt cú bấm nút.
/// </summary>
public partial class LichDuyetWindow : GameWindow
{
    private readonly MainController _main;
    private readonly List<(Label points, ProgressBar bar, Label how)> _sources = new();
    private readonly List<(PanelContainer card, Label state)> _ranks = new();
    private readonly List<(Label state, Button claim)> _gifts = new();
    private Label _rank = null!, _next = null!;
    private ProgressBar _nextBar = null!;
    private Button _recall = null!;
    private TabContainer _tabs = null!;
    private double _tick;

    public LichDuyetWindow(MainController main)
    {
        _main = main;
        WindowId = "lichduyet"; WindowTitle = "Lịch Duyệt"; HotkeyHint = "N";
        HelpText = "Lịch Duyệt tăng nhờ chơi game, không mua được và không bao giờ tụt cấp. Mỗi cấp mở thêm quyền lợi và một gói Phúc Lợi.";
        SetContentSize(new Vector2(620, 560));
    }

    protected override void Build()
    {
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        Body.AddChild(root);

        var top = new HBoxContainer();
        _rank = ScreenKit.Text("", VlktTheme.FontHeader, UiColors.GoldBright, true);
        _rank.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        top.AddChild(_rank);
        _recall = ScreenKit.Small("Hồi thành", () => _main.Net.DoUiAction("lich_duyet_recall"), 150);
        TooltipService.Attach(_recall, "[b]Hồi thành về Biện Kinh[/b]\nKhông tốn Hồi Thành Phù. Niệm bị ngắt giống khi dùng phù.");
        top.AddChild(_recall);
        root.AddChild(top);
        _nextBar = Bar(10);
        root.AddChild(_nextBar);
        _next = Wrapped("", UiColors.Text);
        root.AddChild(_next);

        var shops = new HBoxContainer();
        shops.AddThemeConstantOverride("separation", 8);
        foreach (var (text, window, tip) in new[]
        {
            ("Ngoại Hình", "ngoaihinh", "[b]Ngoại Hình[/b]\nThú cưỡi, hình đồng hành, ngoại trang, vòng sáng và vũ khí mở theo cấp Lịch Duyệt."),
            ("Kỳ Trân Các", "kytrancac", "[b]Kỳ Trân Các[/b]\nMua vật phẩm hỗ trợ bằng Huân Chương Anh Hùng."),
        })
        {
            var open = ScreenKit.Small(text, () => _main.Ui.Windows.Open(window));
            open.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            TooltipService.Attach(open, tip);
            shops.AddChild(open);
        }
        root.AddChild(shops);

        _tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(_tabs);
        BuildSources(Tab("Cách tăng cấp"));
        BuildRanks(Tab("Quyền lợi"));
        BuildGifts(Tab("Phúc Lợi"));
    }

    private VBoxContainer Tab(string name)
    {
        var scroll = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);
        _tabs.AddChild(scroll);
        return list;
    }

    private static Label Wrapped(string text, Color color)
    {
        var l = ScreenKit.Text(text, VlktTheme.FontSmall, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return l;
    }

    private static ProgressBar Bar(float height) =>
        new() { ShowPercentage = false, CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

    private static (PanelContainer card, VBoxContainer text, HBoxContainer row) Row(VBoxContainer list)
    {
        var card = ScreenKit.Card(null, 8);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 2);
        row.AddChild(text);
        card.AddChild(row);
        list.AddChild(card);
        return (card, text, row);
    }

    private void BuildSources(VBoxContainer list)
    {
        foreach (var src in LichDuyetRules.Sources(new ProgressionState()))
        {
            var (_, text, row) = Row(list);
            var points = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.GoldBright);
            var bar = Bar(6);
            var how = Wrapped("", UiColors.TextDim);
            text.AddChild(points);
            text.AddChild(bar);
            text.AddChild(how);
            string window = src.Window;
            var open = ScreenKit.Small("Mở", () => _main.Ui.Windows.Open(window), 64);
            open.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(open);
            _sources.Add((points, bar, how));
        }
    }

    private void BuildRanks(VBoxContainer list)
    {
        for (int level = 1; level <= LichDuyetRules.MaxLevel; level++)
        {
            var (card, text, _) = Row(list);
            var state = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Text);
            text.AddChild(state);
            text.AddChild(Wrapped(string.Join("\n", LichDuyetRules.PerksAt(level).Select(x => "• " + x)), UiColors.Text));
            _ranks.Add((card, state));
        }
    }

    private void BuildGifts(VBoxContainer list)
    {
        for (int tier = 0; tier <= LichDuyetRules.MaxLevel; tier++)
        {
            int n = tier;
            var (_, text, row) = Row(list);
            text.AddChild(ScreenKit.Text(tier == 0 ? "Quà Tân Thủ" : $"Phúc Lợi bậc {tier}", VlktTheme.FontSmall, UiColors.GoldBright));
            text.AddChild(Wrapped(PhucLoiRules.Describe(tier), UiColors.Text));
            var state = Wrapped("", UiColors.TextDim);
            text.AddChild(state);
            var claim = ScreenKit.Small("Nhận", () => _main.Net.DoUiAction("phuc_loi", "", "", n), 90);
            claim.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(claim);
            _gifts.Add((state, claim));
        }
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _rank == null) return;
        var p = s.Progression;
        var sources = LichDuyetRules.Sources(p);
        int score = sources.Sum(x => x.Points), level = LichDuyetRules.LevelForScore(score);
        RefreshHeader(score, level);
        for (int i = 0; i < sources.Count; i++)
        {
            var (points, bar, how) = _sources[i];
            points.Text = $"{sources[i].Name}: {UiTextFormatter.Number(sources[i].Points)}/{UiTextFormatter.Number(sources[i].MaxPoints)} điểm";
            bar.MaxValue = sources[i].MaxPoints;
            bar.Value = sources[i].Points;
            how.Text = sources[i].Points >= sources[i].MaxPoints ? "Đã đạt tối đa." : sources[i].HowTo;
        }
        for (int i = 0; i < _ranks.Count; i++)
        {
            int rank = i + 1;
            bool current = rank == level, open = rank <= level;
            _ranks[i].state.Text = $"Cấp {rank} · {UiTextFormatter.Number(LichDuyetRules.Threshold(rank))} điểm · " +
                (current ? "Cấp hiện tại" : open ? "Đã đạt" : $"Còn {UiTextFormatter.Number(LichDuyetRules.Threshold(rank) - score)} điểm");
            _ranks[i].state.Modulate = current ? UiColors.GoldBright : open ? UiColors.Good : UiColors.TextDim;
            _ranks[i].card.Modulate = open || rank == level + 1 ? Colors.White : new Color(1, 1, 1, .65f);
        }
        RefreshGifts(p, s.Entity.Level);
    }

    private void RefreshHeader(int score, int level)
    {
        _rank.Text = $"Cấp {level}/{LichDuyetRules.MaxLevel}  ·  {UiTextFormatter.Number(score)} điểm";
        bool max = level >= LichDuyetRules.MaxLevel;
        int from = level == 0 ? 0 : LichDuyetRules.Threshold(level), to = max ? from : LichDuyetRules.Threshold(level + 1);
        _nextBar.MaxValue = max ? 1 : to - from;
        _nextBar.Value = max ? 1 : score - from;
        _next.Text = max ? "Đã đạt cấp cao nhất." : $"Còn {UiTextFormatter.Number(to - score)} điểm nữa để lên cấp {level + 1}.";
        bool recall = level >= LichDuyetRules.RecallLevel;
        _recall.Disabled = !recall;
        _recall.Text = recall ? $"Hồi thành ({LichDuyetRules.RecallSeconds(level):0.#} giây)" : $"Hồi thành (cấp {LichDuyetRules.RecallLevel})";
    }

    private void RefreshGifts(ProgressionState p, int heroLevel)
    {
        int ready = 0;
        for (int tier = 0; tier < _gifts.Count; tier++)
        {
            string why = PhucLoiRules.Blocker(p, heroLevel, tier);
            bool claimed = PhucLoiRules.Claimed(p, tier);
            if (why.Length == 0) ready++;
            _gifts[tier].state.Text = claimed ? "" : why.Length > 0 ? why : "Có thể nhận.";
            _gifts[tier].state.Visible = !claimed;
            _gifts[tier].state.Modulate = why.Length == 0 ? UiColors.Good : Colors.White;
            _gifts[tier].claim.Text = claimed ? "Đã nhận" : "Nhận";
            _gifts[tier].claim.Disabled = why.Length > 0;
        }
        _tabs.SetTabTitle(2, ready > 0 ? $"Phúc Lợi ({ready})" : "Phúc Lợi");
    }

    /// <summary>Chọn thẻ để chụp ảnh kiểm tra giao diện: 0 cách tăng, 1 quyền lợi, 2 phúc lợi.</summary>
    public void SelectTab(int index) => _tabs.CurrentTab = index;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible || (_tick += delta) < .5) return;
        _tick = 0;
        Refresh();
    }
}
