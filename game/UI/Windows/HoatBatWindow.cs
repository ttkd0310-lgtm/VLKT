using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Hoạt Bát: mở khi nhấp ô Hoạt bát trên màn hình. Giải thích cách hoạt động, liệt kê 9 rương (nhận tại chỗ) và nguồn điểm.
/// Dòng rương dựng một lần rồi chỉ đổi trạng thái, để làm mới định kỳ không làm trượt cú bấm nút.
/// </summary>
public partial class HoatBatWindow : GameWindow
{
    private readonly MainController _main;
    private readonly List<(int points, PanelContainer card, Label state)> _chests = new();
    private Label _cycle = null!, _next = null!, _totals = null!;
    private ProgressBar _bar = null!;
    private Button _claim = null!;
    private TabContainer _tabs = null!;
    private VBoxContainer _sources = null!;
    private int _sourcesFor = -1;
    private double _tick;

    public HoatBatWindow(MainController main)
    {
        _main = main;
        WindowId = "hoatbat"; WindowTitle = "Hoạt Bát";
        HelpText = "Chơi gì cũng được điểm hoạt bát, đủ mốc thì mở rương. Điểm giữ nguyên khi thoát game.";
        SetContentSize(new Vector2(620, 560));
    }

    protected override void Build()
    {
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        Body.AddChild(root);

        var top = new HBoxContainer();
        _cycle = ScreenKit.Text("", VlktTheme.FontHeader, UiColors.GoldBright, true);
        _cycle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_cycle);
        _claim = ScreenKit.Small("", () => { _main.Net.DoUiAction("hoat_bat_chest"); Refresh(); }, 170);
        top.AddChild(_claim);
        root.AddChild(top);
        _bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 10), MaxValue = HoatBatRules.CycleLength, MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(_bar);
        _next = Wrapped("", UiColors.Text);
        root.AddChild(_next);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(_tabs);
        BuildGuide(Tab("Cách hoạt động"));
        BuildChests(Tab("Rương thưởng"));
        _sources = Tab("Cách kiếm điểm");
    }

    private VBoxContainer Tab(string name)
    {
        var scroll = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);
        _tabs.AddChild(scroll);
        return list;
    }

    private static Label Wrapped(string text, Color color)
    {
        var l = ScreenKit.Text(text, VlktTheme.FontSmall, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return l;
    }

    private static (PanelContainer card, VBoxContainer text) Card(VBoxContainer list, string title)
    {
        var card = ScreenKit.Card(null, 8);
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 2);
        text.AddChild(ScreenKit.Text(title, VlktTheme.FontSmall, UiColors.GoldBright));
        card.AddChild(text);
        list.AddChild(card);
        return (card, text);
    }

    private void BuildGuide(VBoxContainer list)
    {
        string N(long v) => UiTextFormatter.Number(v);
        int length = HoatBatRules.CycleLength;
        foreach (var (title, body) in new[]
        {
            ("Hoạt bát là gì?", "Điểm thưởng cho việc chơi. Vượt phụ bản, làm nhiệm vụ, hạ boss hay đánh quái đều được điểm. Đủ điểm thì mở rương nhận quà."),
            ("Một vòng gồm 9 rương", $"Rương mở lần lượt từ 100 đến {N(length)} điểm. Nhận quà không trừ điểm. Có thể nhận ngay trong bảng này."),
            ("Sang vòng mới", $"Nhận rương {N(length)} thì 9 rương mở lại từ đầu, điểm dư được chuyển sang vòng sau. Không giới hạn số vòng."),
            ("Không mất điểm khi nghỉ", "Thoát game, vào lại hay sang phòng bạn bè đều giữ nguyên điểm và rương. Không cần cố cày trong một lần chơi."),
            ("Mỗi 100 điểm còn được thêm", $"• 1 Huân Chương Anh Hùng: nhận ở Hoàn Nhan Y Y (Phượng Tường), chưa nhận thì để dành.\n• {HoatBatRules.ChiChungPer100} Hiệp Nghĩa Chi Chứng: tự cộng, dùng để đổi vật phẩm ở Đặc Sứ Võ Lâm."),
            ("Điểm tích lũy", $"Là tổng điểm từ trước đến nay, không trở về 0. Mỗi {N(RebirthMilestone)} điểm nhận một mốc quà ở Đặc Sứ Võ Lâm ({TitleRules.HoatBatMaxMoc} mốc), đồng thời mở danh hiệu và tăng Lịch Duyệt."),
            ("Quà từ Lịch Duyệt", $"Mỗi lần sang vòng mới được cộng sẵn {LichDuyetRules.CycleHoatBat(1)} điểm cho mỗi cấp Lịch Duyệt."),
        })
            Card(list, title).text.AddChild(Wrapped(body, UiColors.Text));
        _totals = Wrapped("", UiColors.Good);
        Card(list, "Của bạn").text.AddChild(_totals);
    }

    private const int RebirthMilestone = TitleRules.HoatBatPerMoc;

    private void BuildChests(VBoxContainer list)
    {
        int index = 0;
        foreach (var chest in HoatBatRules.Milestones(_main.Content.NpcCatalog))
        {
            index++;
            int points = chest.MatchReward!.Points;
            var card = ScreenKit.Card(null, 8);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            row.AddChild(new TextureRect
            {
                Texture = UiAssets.Load($"icons/shop/BTNruonghoatbat{Math.Clamp(index, 1, 9)}.png"),
                CustomMinimumSize = new Vector2(36, 36),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            });
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeConstantOverride("separation", 2);
            var state = ScreenKit.Text("", VlktTheme.FontSmall, Colors.White);
            text.AddChild(state);
            text.AddChild(Wrapped(string.Join(", ", HoatBatGuide.ChestRewards(chest)), UiColors.Text));
            row.AddChild(text);
            card.AddChild(row);
            list.AddChild(card);
            _chests.Add((points, card, state));
        }
    }

    /// <summary>Điểm phụ bản đổi theo cấp chuyển sinh nên chỉ dựng lại khi cấp đổi.</summary>
    private void RefreshSources(int chuyenSinh)
    {
        if (_sourcesFor == chuyenSinh) return;
        _sourcesFor = chuyenSinh;
        foreach (var child in _sources.GetChildren()) { _sources.RemoveChild(child); child.QueueFree(); }
        foreach (var group in HoatBatGuide.Sources(_main.Content, chuyenSinh).GroupBy(s => s.Group))
        {
            var (_, text) = Card(_sources, group.Key);
            if (group.Key == HoatBatGuide.Dungeons)
                text.AddChild(Wrapped($"Tính ở cấp chuyển sinh {chuyenSinh} của bạn, chuyển sinh càng cao điểm càng nhiều. Cả đội đều nhận.", UiColors.TextDim));
            foreach (var s in group)
            {
                bool locked = s.ReqChuyenSinh > chuyenSinh;
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 10);
                var name = Wrapped(s.Name + (locked ? $" (cần chuyển sinh {s.ReqChuyenSinh})" : ""), locked ? UiColors.TextDim : UiColors.Text);
                var points = Wrapped(s.Points, locked ? UiColors.TextDim : UiColors.Good);
                // Tên phụ bản dài, còn các nhóm khác thì phần giải thích điểm mới dài.
                (group.Key == HoatBatGuide.Dungeons ? name : points).SizeFlagsStretchRatio = 2.2f;
                points.HorizontalAlignment = HorizontalAlignment.Right;
                row.AddChild(name);
                row.AddChild(points);
                text.AddChild(row);
            }
        }
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _cycle == null) return;
        var p = s.Progression;
        var catalog = _main.Content.NpcCatalog;
        int nextPoints = HoatBatRules.NextMilestone(p, catalog)?.slot.MatchReward!.Points ?? 0;
        bool ready = HoatBatRules.CanClaimNext(p, catalog);
        _cycle.Text = $"Vòng {p.HoatBatCycles + 1}  ·  {HoatBatRules.Summary(p)} điểm";
        _bar.Value = Math.Min(p.HoatBat, HoatBatRules.CycleLength);
        _next.Text = ready
            ? $"Rương {UiTextFormatter.Number(nextPoints)} điểm đã sẵn sàng, bấm nút để nhận."
            : $"Còn {UiTextFormatter.Number(nextPoints - p.HoatBat)} điểm nữa để mở rương {UiTextFormatter.Number(nextPoints)}.";
        _claim.Text = ready ? $"Nhận rương {UiTextFormatter.Number(nextPoints)}" : "Chưa đủ điểm";
        _claim.Disabled = !ready;
        _totals.Text = $"Tích lũy {UiTextFormatter.Number(Math.Max(p.TotalHoatBat, p.HoatBat))} điểm · {UiTextFormatter.Number(p.HeroMedalsPending)} Huân Chương Anh Hùng chờ nhận · " +
            $"{UiTextFormatter.Number(p.HiepNghiaChiChung)} Hiệp Nghĩa Chi Chứng";
        foreach (var (points, card, state) in _chests)
        {
            bool claimed = p.ClaimedRewards.Contains(HoatBatRules.ClaimKey(points)), enough = p.HoatBat >= points;
            state.Text = $"Rương {UiTextFormatter.Number(points)} điểm · " +
                (claimed ? "Đã nhận trong vòng này" : enough ? "Có thể nhận" : $"Còn {UiTextFormatter.Number(points - p.HoatBat)} điểm");
            state.Modulate = claimed ? UiColors.TextDim : enough ? UiColors.Good : UiColors.GoldBright;
            card.Modulate = claimed ? new Color(1, 1, 1, .6f) : Colors.White;
        }
        RefreshSources(Math.Max(p.ChuyenSinh, s.Entity.ChuyenSinh));
    }

    /// <summary>Chọn thẻ để chụp ảnh kiểm tra: 0 cách hoạt động, 1 rương, 2 cách kiếm điểm.</summary>
    public void SelectTab(int index) => _tabs.CurrentTab = index;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible || (_tick += delta) < .5) return;
        _tick = 0;
        Refresh();
    }
}
