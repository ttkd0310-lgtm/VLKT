using System;
using Godot;

namespace VLKT.UI;

/// <summary>Tooltip giàu nội dung (BBCode), bám theo chuột, tự kẹp trong màn hình. Control nào cũng gắn được bằng Attach().</summary>
public partial class TooltipService : Control
{
    private PanelContainer _panel = null!;
    private RichTextLabel _text = null!;
    private Control? _owner;
    private Func<string>? _provider;
    private const float DefaultWidth = 260;
    private const double HoldSeconds = 0.45;
    private double _holdLeft;

    public static TooltipService? Instance { get; private set; }

    public override void _Ready()
    {
        Instance = this;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 100;
        _panel = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(240, 0) };
        _panel.AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(0.03f, 0.08f, 0.09f, 0.98f), UiColors.Jade, 4, 1, 10, 8));
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(DefaultWidth, 0) };
        _text.AddThemeFontSizeOverride("normal_font_size", VlktTheme.FontSmall);
        _text.AddThemeFontSizeOverride("bold_font_size", VlktTheme.FontSmall);
        _panel.AddChild(_text);
        AddChild(_panel);
    }

    /// <summary>Gắn tooltip: provider chạy mỗi lần rê chuột vào, trả BBCode (rỗng thì không hiện).</summary>
    /// <param name="width">Độ rộng chữ mong muốn (null/0 = mặc định 260), đọc lại mỗi lần rê chuột vào.</param>
    public static void Attach(Control c, Func<string> provider, Func<float>? width = null)
    {
        c.MouseEntered += () => Instance?.ShowFor(c, provider, width?.Invoke() ?? 0);
        c.MouseExited += () => Instance?.HideFor(c);
        c.TreeExiting += () => Instance?.HideFor(c);
    }

    public static void Attach(Control c, string bbcode) => Attach(c, () => bbcode);

    private void ShowFor(Control owner, Func<string> provider, float width)
    {
        // Cảm ứng: ô đồ có bảng thông tin riêng; nút khác chỉ hiện chú thích khi giữ ngón tay.
        if (TouchMode.Active)
        {
            if (owner is ItemSlot) return;
            _holdLeft = HoldSeconds;
        }
        _text.CustomMinimumSize = new Vector2(width > 0 ? width : DefaultWidth, 0);
        _owner = owner;
        _provider = provider;
        if (TouchMode.Active) return;
        Refresh();
    }

    private void HideFor(Control owner)
    {
        if (_owner != owner) return;
        _owner = null;
        _provider = null;
        _panel.Visible = false;
    }

    private void Refresh()
    {
        string s = _provider?.Invoke() ?? "";
        if (string.IsNullOrEmpty(s)) { _panel.Visible = false; return; }
        _text.Text = s;
        _panel.Visible = true;
        _panel.ResetSize();
        Reposition();
    }

    private void Reposition()
    {
        var vp = GetViewportRect().Size;
        var mouse = GetViewport().GetMousePosition();
        var size = _panel.Size;
        var pos = mouse + new Vector2(18, 20);
        if (pos.X + size.X > vp.X - 4) pos.X = mouse.X - size.X - 14;
        if (pos.Y + size.Y > vp.Y - 4) pos.Y = vp.Y - size.Y - 4;
        _panel.Position = new Vector2(Mathf.Max(4, pos.X), Mathf.Max(4, pos.Y));
    }

    public override void _Process(double delta)
    {
        if (TouchMode.Active && _provider != null)
        {
            if (!Input.IsMouseButtonPressed(MouseButton.Left)) { _provider = null; _owner = null; _panel.Visible = false; return; }
            if (_holdLeft > 0 && (_holdLeft -= delta) <= 0) Refresh();
        }
        if (!_panel.Visible) return;
        if (_owner == null || !IsInstanceValid(_owner) || !_owner.IsVisibleInTree()) { _panel.Visible = false; return; }
        Reposition();
    }
}
