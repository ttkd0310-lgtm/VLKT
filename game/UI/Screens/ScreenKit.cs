using System;
using Godot;

namespace VLKT.UI;

/// <summary>Màn hình toàn khung hình ngoài game. Esc = quay lại, Enter = hành động chính.</summary>
public abstract partial class UiScreen : Control
{
    public Action? OnBack;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(ScreenKit.Backdrop());
        Build();
    }

    protected abstract void Build();

    /// <summary>Phím Enter khi không gõ trong ô nhập.</summary>
    protected virtual void OnConfirm() { }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || ConfirmDialog.IsOpen) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Escape && OnBack != null) { OnBack(); GetViewport().SetInputAsHandled(); }
        else if (key.Keycode is Key.Enter or Key.KpEnter) { OnConfirm(); GetViewport().SetInputAsHandled(); }
    }
}

/// <summary>Các mảnh dựng chung của màn hình ngoài game: nền, nhãn, nút, thẻ.</summary>
public static class ScreenKit
{
    /// <summary>Nền gradient ngọc bích tối + viền tối dần, không cần ảnh ngoài.</summary>
    public static Control Backdrop()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var grad = new Gradient();
        grad.SetColor(0, new Color(0.09f, 0.20f, 0.20f));
        grad.SetColor(1, new Color(0.02f, 0.05f, 0.06f));
        var bgTex = new GradientTexture2D { Gradient = grad, Fill = GradientTexture2D.FillEnum.Linear, FillFrom = new Vector2(0.5f, 0), FillTo = new Vector2(0.5f, 1), Width = 8, Height = 256 };
        var bg = new TextureRect { Texture = bgTex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
        bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(bg);

        var vg = new Gradient();
        vg.SetColor(0, new Color(0, 0, 0, 0));
        vg.SetColor(1, new Color(0, 0, 0, 0.7f));
        var vTex = new GradientTexture2D { Gradient = vg, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 256, Height = 256 };
        var vig = new TextureRect { Texture = vTex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
        vig.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(vig);
        return root;
    }

    public static Label Text(string text, int size, Color? color = null, bool outlined = false, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label { Text = text, HorizontalAlignment = align, AutowrapMode = TextServer.AutowrapMode.Off };
        if (outlined) l.ThemeTypeVariation = "OutlinedLabel";
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? UiColors.Text);
        return l;
    }

    public static Label Dim(string text, int size = VlktTheme.FontSmall)
    {
        var l = Text(text, size, UiColors.TextDim);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    public static Button Big(string text, Action onPressed, float minWidth = 320, bool primary = false)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(minWidth, 52), ThemeTypeVariation = "BigButton", FocusMode = Control.FocusModeEnum.All };
        if (primary) b.AddThemeColorOverride("font_color", UiColors.Accent);
        b.Pressed += onPressed;
        return b;
    }

    public static Button Small(string text, Action onPressed, float minWidth = 0)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(minWidth, 34) };
        b.Pressed += onPressed;
        return b;
    }

    /// <summary>Thẻ nền tối có viền ngọc.</summary>
    public static PanelContainer Card(Vector2? minSize = null, int pad = 14)
    {
        var p = new PanelContainer { CustomMinimumSize = minSize ?? Vector2.Zero };
        var sb = VlktTheme.Flat(UiColors.PanelDark, UiColors.JadeDark, 4, 2, pad, pad);
        p.AddThemeStyleboxOverride("panel", sb);
        return p;
    }

    /// <summary>Căn giữa một nội dung trong toàn khung hình.</summary>
    public static CenterContainer Centered(Control child)
    {
        var c = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        c.AddChild(child);
        return c;
    }

    public static MarginContainer Margin(Control child, int all)
    {
        var m = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        foreach (var s in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) m.AddThemeConstantOverride(s, all);
        m.AddChild(child);
        return m;
    }

    /// <summary>Khung "Công cụ test" gom mọi tuỳ chọn debug, có nhãn rõ ràng và mô tả từng thứ nó cho.</summary>
    /// <summary>Khung bật nội dung tự thiết kế, chỉ hiện khi chơi đơn hoặc làm chủ phòng (khách theo phòng).</summary>
    public static PanelContainer ExpansionBox(bool on, Action<bool> changed)
    {
        var card = Card(null, 10);
        card.AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(0.05f, 0.20f, 0.15f, 0.9f), UiColors.JadeLight, 4, 2, 10, 8));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        v.AddChild(Text("THẾ GIỚI LIỀN MẠCH", VlktTheme.FontSmall, UiColors.JadeLight));
        var check = new CheckBox { Text = "Mở rộng (bản thử)", ButtonPressed = on };
        check.Toggled += pressed => changed(pressed);
        v.AddChild(check);
        v.AddChild(Dim("16 vùng ngoài trời liền nhau, đi bộ qua lại không cần cổng; Đào Hoa Đảo đi bằng thuyền. Phần này không có trong map gốc. Bạn vào phòng sẽ tự chuyển theo.", VlktTheme.FontTiny));
        card.AddChild(v);
        return card;
    }

    public static (PanelContainer box, CheckBox check) TestToolsBox(bool initial, string extraWarning = "")
    {
        var card = Card(null, 10);
        card.AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(0.20f, 0.14f, 0.05f, 0.9f), UiColors.Warn, 4, 2, 10, 8));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        v.AddChild(Text("CÔNG CỤ TEST", VlktTheme.FontSmall, UiColors.Warn));
        var check = new CheckBox { Text = "Test Nhanh (không lưu)", ButtonPressed = initial };
        v.AddChild(check);
        v.AddChild(Dim("Cấp 100 · Chuyển sinh 4 · Mọi kỹ năng Lv.10 · 100.000 Bạc · 10.000 Vàng · trang bị +10 có đá khảm.", VlktTheme.FontTiny));
        if (extraWarning.Length > 0)
        {
            var w = Dim(extraWarning, VlktTheme.FontTiny);
            w.AddThemeColorOverride("font_color", UiColors.Warn);
            v.AddChild(w);
        }
        card.AddChild(v);
        return (card, check);
    }
}
