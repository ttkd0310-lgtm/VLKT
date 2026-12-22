using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>Xa Phu: tab 1 là các chuyến trực tiếp của thành / phái, tab 2 là mọi nơi còn lại.</summary>
public partial class NpcDialogWindow
{
    private int _xaPhuTab;

    private bool IsXaPhu => XaPhuAreas.IsCoachman(_binding?.UnitId ?? _rawUnitId);

    private void BuildXaPhuTabs()
    {
        var bar = new TabBar { TabCloseDisplayPolicy = TabBar.CloseButtonDisplayPolicy.ShowNever, FocusMode = Control.FocusModeEnum.None };
        bar.AddTab("Trực tiếp");
        bar.AddTab("Gián tiếp");
        bar.CurrentTab = _xaPhuTab;
        bar.TabChanged += tab => { _xaPhuTab = (int)tab; ScheduleRefresh(); };
        _content.AddChild(bar);
    }

    private void BuildXaPhuIndirect(PlayerSession s)
    {
        SetContentSize(new Vector2(500, 420));
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);
        _content.AddChild(scroll);

        var slots = XaPhuAreas.IndirectSlots(_activeSlots, s.Entity.X, s.Entity.Z);
        if (slots.Count > 0)
        {
            var sects = XaPhuGrid(list, "Môn phái");
            foreach (int id in slots)
                if (_main.Content.NpcCatalog.GetShopSlot(id) is { } slot)
                    sects.AddChild(XaPhuButton(XaPhuTeleport.ForSlot(id)!.Name, slot.IconPath, "shop_slot", id.ToString()));
        }
        var wild = XaPhuGrid(list, "Dã ngoại");
        foreach (var area in XaPhuAreas.All)
            wild.AddChild(XaPhuButton(area.Name, area.Icon, "xa_phu_area", area.Id));
    }

    private void BuildXaPhuDirect(PlayerSession s)
    {
        SetContentSize(new Vector2(500, 420));
        _content.AddChild(ScreenKit.Text("Chọn điểm đến", VlktTheme.FontBody, UiColors.Accent, true));

        var grid = new GridContainer { Columns = 2, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        _content.AddChild(grid);

        var slots = _activeSlots.Where(id => id > 0).ToList();
        GD.Print($"[XA_PHU_UI] {_binding?.Name}: {slots.Count} labeled direct destinations");
        foreach (int id in slots)
        {
            if (_main.Content.NpcCatalog.GetShopSlot(id) is not { } slot) continue;
            string name = id == XaPhuTeleport.OwnSectSlot
                ? "Về bổn môn"
                : XaPhuTeleport.ForSlot(id)?.Name ?? slot.Title.Replace("Di Chuyển Tới ", "");
            var button = CreateTravelDestinationButton(name);
            button.Pressed += () =>
            {
                _main.Net.DoUiAction("shop_slot", id.ToString(), "", 1);
                Manager?.Close(WindowId);
            };
            grid.AddChild(button);
        }
    }

    private static Button CreateTravelDestinationButton(string name)
    {
        var button = new Button
        {
            FocusMode = Control.FocusModeEnum.None,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 38),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Text = name,
        };
        button.AddThemeFontSizeOverride("font_size", 14);
        button.AddThemeColorOverride("font_color", new Color(1f, 0.82f, 0.32f));
        button.AddThemeColorOverride("font_hover_color", new Color(1f, 0.94f, 0.65f));
        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.14f, 0.16f, 0.78f),
            BorderColor = new Color(0.24f, 0.45f, 0.46f, 0.75f),
            BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
            CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5, CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 5, ContentMarginBottom = 5,
        };
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(0.11f, 0.28f, 0.30f, 0.95f);
        hover.BorderColor = new Color(0.85f, 0.72f, 0.32f, 0.95f);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        return button;
    }

    private static GridContainer XaPhuGrid(VBoxContainer list, string title)
    {
        list.AddChild(ScreenKit.Text(title, VlktTheme.FontSmall, UiColors.GoldBright, true));
        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        list.AddChild(grid);
        return grid;
    }

    private Button XaPhuButton(string name, string icon, string action, string arg)
    {
        var btn = ScreenKit.Small(name, () => { _main.Net.DoUiAction(action, arg); Manager?.Close(WindowId); });
        btn.Alignment = HorizontalAlignment.Left;
        btn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return btn;
    }
}
