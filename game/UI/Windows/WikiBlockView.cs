using System;
using System.Linq;
using Godot;
using VLKT.Core.Wiki;

namespace VLKT.UI;

/// <summary>Vẽ từng khối nội dung wiki.</summary>
internal static class WikiBlockView
{
    public static Control Create(WikiBlock b, Action<string> onLink, float labelWidth) => b.Kind switch
    {
        WikiBlockKind.Heading => Heading(b.Text),
        WikiBlockKind.List => List(b),
        WikiBlockKind.Facts => Facts(b, labelWidth),
        WikiBlockKind.Entry => Entry(b, onLink),
        _ => Wrapped(b.Text, VlktTheme.FontSmall, UiColors.Text),
    };

    public static Label Wrapped(string text, int size, Color color)
    {
        var l = ScreenKit.Text(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        return l;
    }

    public static TextureRect Icon(Texture2D tex, float size) => new()
    {
        Texture = tex, CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private static Control Heading(string text)
    {
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 2);
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6), MouseFilter = Control.MouseFilterEnum.Ignore });
        box.AddChild(Wrapped(text, VlktTheme.FontBody, UiColors.Accent));
        box.AddChild(new ColorRect { Color = new Color(UiColors.Jade, 0.5f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore });
        return box;
    }

    private static Control List(WikiBlock b)
    {
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 3);
        foreach (string item in b.Items)
        {
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 6);
            var dot = ScreenKit.Text("•", VlktTheme.FontSmall, UiColors.JadeLight);
            dot.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            row.AddChild(dot);
            row.AddChild(Wrapped(item, VlktTheme.FontSmall, UiColors.Text));
            box.AddChild(row);
        }
        return box;
    }

    private static Control Facts(WikiBlock b, float labelWidth)
    {
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 1);
        foreach (var ((label, value), i) in b.Facts.Select((f, i) => (f, i)))
        {
            var row = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(UiColors.JadeDeep, i % 2 == 0 ? 0.75f : 0.35f), Colors.Transparent, 2, 0, 8, 3));
            var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            h.AddThemeConstantOverride("separation", 10);
            var name = Wrapped(label, VlktTheme.FontSmall, UiColors.TextDim);
            name.CustomMinimumSize = new Vector2(labelWidth, 0);
            name.SizeFlagsHorizontal = Control.SizeFlags.Fill;
            h.AddChild(name);
            h.AddChild(Wrapped(value, VlktTheme.FontSmall, UiColors.Text));
            row.AddChild(h);
            box.AddChild(row);
        }
        return box;
    }

    private static Control Entry(WikiBlock b, Action<string> onLink)
    {
        bool link = b.Link.Length > 0;
        var normal = VlktTheme.Flat(UiColors.JadeDeep, UiColors.JadeDark, 4, 1, 8, 6);
        var card = new PanelContainer { MouseFilter = link ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore };
        card.AddThemeStyleboxOverride("panel", normal);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        card.AddChild(row);
        if (b.Icon.Length > 0 && UiAssets.Load(b.Icon) is { } tex) row.AddChild(Icon(tex, b.Text.Length > 0 || b.Meta.Length > 0 ? 38 : 26));
        var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        text.AddThemeConstantOverride("separation", 1);
        text.AddChild(Wrapped(b.Title, VlktTheme.FontSmall, link ? UiColors.Link : UiColors.GoldBright));
        if (b.Meta.Length > 0) text.AddChild(Wrapped(b.Meta, VlktTheme.FontTiny, UiColors.TextDim));
        if (b.Text.Length > 0) text.AddChild(Wrapped(b.Text, VlktTheme.FontSmall, UiColors.Text));
        row.AddChild(text);
        if (!link) return card;

        var arrow = ScreenKit.Text("›", VlktTheme.FontHeader, UiColors.Link);
        arrow.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        arrow.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.AddChild(arrow);
        card.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        var hover = VlktTheme.Flat(UiColors.JadeDark, UiColors.Accent, 4, 1, 8, 6);
        card.MouseEntered += () => card.AddThemeStyleboxOverride("panel", hover);
        card.MouseExited += () => card.AddThemeStyleboxOverride("panel", normal);
        card.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            card.AcceptEvent();
            // Trang cũ (kể cả thẻ này) bị gỡ khi mở trang mới, nên đợi xử lý chuột xong.
            Callable.From(() => onLink(b.Link)).CallDeferred();
        };
        return card;
    }
}
