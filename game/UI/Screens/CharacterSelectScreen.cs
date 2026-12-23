using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

public enum FrontEndMode { Solo, Host, Join }

/// <summary>Danh sách nhân vật đã lưu (đọc từ saves/), xoá có xác nhận, nút tạo mới, khung Công cụ test.</summary>
public partial class CharacterSelectScreen : UiScreen
{
    public FrontEndMode Mode { get; set; }
    public string SaveRoot { get; set; } = "";
    public ContentDatabase Content { get; set; } = null!;
    public bool TestQuick { get; set; }
    /// <summary>Lựa chọn "Mở rộng" cho phòng sắp mở.</summary>
    public bool Expansion { get; set; }
    private Label _hint = null!;
    public Action? OnCreate;
    public Action<CharacterChoice, bool>? OnPlay;

    private VBoxContainer _list = null!;
    private VBoxContainer _detail = null!;
    private Button? _play;
    private IReadOnlyList<SaveSlotSummary> _slots = Array.Empty<SaveSlotSummary>();
    private SaveSlotSummary? _selected;
    private readonly ButtonGroup _group = new();

    protected override void Build()
    {
        var card = ScreenKit.Card(new Vector2(1040, 600), 20);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        root.AddChild(ScreenKit.Text("CHỌN NHÂN VẬT", VlktTheme.FontTitle, UiColors.Accent, true));
        root.AddChild(_hint = ScreenKit.Dim(ModeHint()));

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 18);

        var left = new VBoxContainer { CustomMinimumSize = new Vector2(420, 0) };
        left.AddThemeConstantOverride("separation", 8);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_list);
        left.AddChild(scroll);
        left.AddChild(ScreenKit.Big("+ Tạo nhân vật mới", () => OnCreate?.Invoke(), 400));
        cols.AddChild(left);

        _detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detail.AddThemeConstantOverride("separation", 10);
        cols.AddChild(_detail);
        root.AddChild(cols);

        var back = ScreenKit.Small("Quay lại (Esc)", () => OnBack?.Invoke(), 150);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        root.AddChild(back);
        card.AddChild(root);
        AddChild(ScreenKit.Centered(card));
        Reload();
    }

    private string ModeHint() => Mode switch
    {
        FrontEndMode.Host => "Bạn bè cùng Radmin VPN có thể tìm phòng. Khi bạn thoát, phòng này sẽ đóng.",
        FrontEndMode.Join => "Mang nhân vật trên máy bạn vào phòng. Tiến trình tự lưu trên máy bạn.",
        _ => "Chọn nhân vật để chơi một mình.",
    };

    private string PlayText() => Mode switch { FrontEndMode.Host => "Mở phòng", FrontEndMode.Join => "Kết nối", _ => "Vào game" }
        + (Expansion && Mode != FrontEndMode.Join ? " (Mở rộng)" : "");

    public void Reload()
    {
        _hint.Text = ModeHint();
        _slots = SaveSlotCatalog.List(SaveRoot);
        foreach (var c in _list.GetChildren()) c.QueueFree();
        var prev = _selected?.PlayerId;
        _selected = null;
        foreach (var s in _slots)
        {
            var b = new Button
            {
                ToggleMode = true, ButtonGroup = _group, Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, 62), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Text = $"{s.Name}\n{UiTextFormatter.Branch(Content, s.SectId, s.Branch)} · Cấp {s.Level}"
                       + (s.ChuyenSinh > 0 ? $" · Chuyển sinh {s.ChuyenSinh}" : ""),
            };
            var slot = s;
            b.Pressed += () => { _selected = slot; ShowDetail(); };
            _list.AddChild(b);
            if (s.PlayerId == prev || (prev == null && _selected == null)) { b.ButtonPressed = true; _selected = s; }
        }
        if (_slots.Count == 0)
            _list.AddChild(ScreenKit.Dim("Chưa có nhân vật nào. Hãy tạo nhân vật mới để bắt đầu hành trình."));
        if (_selected == null && _slots.Count > 0 && _list.GetChildCount() > 0 && _list.GetChild(0) is Button first) { first.ButtonPressed = true; _selected = _slots[0]; }
        ShowDetail();
    }

    private void ShowDetail()
    {
        foreach (var c in _detail.GetChildren()) { _detail.RemoveChild(c); c.QueueFree(); }
        _play = null;
        var (tools, check) = ScreenKit.TestToolsBox(TestQuick);
        check.Toggled += on => { TestQuick = on; };

        if (_selected == null)
        {
            _detail.AddChild(ScreenKit.Dim("Chọn một nhân vật ở danh sách bên trái, hoặc tạo mới."));
            AddExpansionBox();
            _detail.AddChild(tools);
            return;
        }
        var s = _selected;
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 14);
        var tex = SectArt.Portrait(s.SectId);
        if (tex != null)
            head.AddChild(new TextureRect { Texture = tex, CustomMinimumSize = new Vector2(190, 220), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        var info = new VBoxContainer();
        info.AddThemeConstantOverride("separation", 4);
        info.AddChild(ScreenKit.Text(s.Name, VlktTheme.FontTitle, UiColors.Accent, true));
        info.AddChild(ScreenKit.Text(UiTextFormatter.Sect(Content, s.SectId), VlktTheme.FontBody, UiColors.JadeLight));
        info.AddChild(ScreenKit.Text(UiTextFormatter.Branch(Content, s.SectId, s.Branch), VlktTheme.FontBody));
        info.AddChild(ScreenKit.Text($"Cấp {s.Level}" + (s.ChuyenSinh > 0 ? $" · Chuyển sinh {s.ChuyenSinh}" : ""), VlktTheme.FontBody));
        info.AddChild(ScreenKit.Dim($"Đang ở: {UiTextFormatter.Zone(s.ZoneId)}\nLưu lần cuối: {s.SavedAtUtc.ToLocalTime():dd/MM/yyyy HH:mm}"));
        head.AddChild(info);
        _detail.AddChild(head);
        AddExpansionBox();
        _detail.AddChild(tools);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var del = ScreenKit.Small("Xoá nhân vật", () => ConfirmDelete(s), 150);
        row.AddChild(del);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _play = ScreenKit.Big(PlayText(), () => Play(s), 240, true);
        row.AddChild(_play);
        _detail.AddChild(row);
    }

    private void AddExpansionBox()
    {
        if (Mode != FrontEndMode.Join) _detail.AddChild(ScreenKit.ExpansionBox(Expansion, on =>
        {
            Expansion = on;
            if (_play != null) _play.Text = PlayText();
        }));
    }

    private void Play(SaveSlotSummary s)
        => OnPlay?.Invoke(new CharacterChoice(s.PlayerId, s.Name, s.SectId, s.Branch, false), TestQuick);

    private void ConfirmDelete(SaveSlotSummary s)
        => ConfirmDialog.Ask($"Xoá nhân vật \"{s.Name}\"?\nDữ liệu được cất sang thư mục _deleted_ trong saves/, có thể khôi phục thủ công.",
            () => { SaveSlotCatalog.Archive(SaveRoot, s.PlayerId); Reload(); ToastService.Show($"Đã xoá {s.Name}.", ToastKind.Info); }, "Xoá");

    protected override void OnConfirm() { if (_selected != null) Play(_selected); }
}
