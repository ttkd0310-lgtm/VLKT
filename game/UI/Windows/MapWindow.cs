using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;
using VLKT.World;

namespace VLKT.UI;

/// <summary>Bản Đồ & Phụ Bản (M): dịch chuyển giữa các khu vực và vào 15 phụ bản (thường / địa ngục) với yêu cầu rõ ràng.</summary>
public partial class MapWindow : GameWindow
{
    private readonly MainController _main;
    private readonly VBoxContainer _zones = new(), _dungeons = new(), _exploration = new();

    public MapWindow(MainController main)
    {
        _main = main;
        WindowId = "map"; WindowTitle = "Bản Đồ & Phụ Bản"; HotkeyHint = "M";
        HelpText = "Chọn khu vực để dịch chuyển. Phụ bản: số đỏ là yêu cầu bạn chưa đạt. Địa Ngục là chế độ khó cần Chuyển Sinh cao hơn.";
        SetContentSize(new Vector2(640, 600));
    }

    protected override void Build()
    {
        var tabs = new TabContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        var z = new ScrollContainer { Name = "Khu vực", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _zones.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; z.AddChild(_zones);
        var d = new ScrollContainer { Name = "Phụ bản", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _dungeons.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; d.AddChild(_dungeons);
        tabs.AddChild(z); tabs.AddChild(d);
        if (_main.Net.Exploration != null)
        {
            var k = new ScrollContainer { Name = "Khám phá", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            _exploration.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; k.AddChild(_exploration);
            tabs.AddChild(k);
        }
        Body.AddChild(tabs);
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _zones == null) return;
        foreach (var c in _zones.GetChildren()) { _zones.RemoveChild(c); c.QueueFree(); }
        foreach (var c in _dungeons.GetChildren()) { _dungeons.RemoveChild(c); c.QueueFree(); }
        foreach (var zone in WorldManager.Zones.Where(z => !z.IsDungeon))
        {
            bool here = s.ZoneId == zone.Id;
            var row = new HBoxContainer();
            row.AddChild(ScreenKit.Text(zone.DisplayName + (zone.IsSafeZone ? "  (an toàn)" : ""), VlktTheme.FontBody, here ? UiColors.Good : UiColors.Text, false));
            ((Label)row.GetChild(0)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var b = new Button { Text = here ? "Đang ở đây" : "Dịch chuyển", Disabled = here, FocusMode = Control.FocusModeEnum.None };
            string id = zone.Id;
            b.Pressed += () => { _main.TeleportLocalPlayerToZone(id); Manager?.Close(WindowId); };
            row.AddChild(b);
            _zones.AddChild(row);
        }
        if (_main.Net.Exploration is { } map)
            ExplorationTab.Fill(_exploration, map, s.Progression, tome => _main.Net.DoUiAction("kham_pha", "doi_trang", n: tome));
        var activeDg = _main.Net.LocalDungeonState;
        if (activeDg != null && !activeDg.Completed && !activeDg.Failed)
        {
            var bar = new HBoxContainer();
            bar.AddChild(ScreenKit.Text($"Đang trong phụ bản: {activeDg.Name} (Ải {activeDg.Stage}/{activeDg.StageCount})", VlktTheme.FontSmall, UiColors.Good, false));
            ((Label)bar.GetChild(0)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var leave = new Button { Text = "Rời phụ bản", FocusMode = Control.FocusModeEnum.None };
            leave.Pressed += () => { _main.Net.DoUiAction("leave_dungeon"); Manager?.Close(WindowId); };
            bar.AddChild(leave);
            _dungeons.AddChild(bar);
        }
        foreach (var d in _main.Content.Dungeons.Values.OrderBy(d => d.ReqChuyenSinh).ThenBy(d => d.ReqLevel))
            _dungeons.AddChild(DungeonRow(d, s));
    }

    private Control DungeonRow(DungeonDefinition d, PlayerSession s)
    {
        var card = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        info.AddChild(ScreenKit.Text(d.Name, VlktTheme.FontBody, UiColors.Accent, false));
        bool metNormal = s.Progression.ChuyenSinh >= d.ReqChuyenSinh && ((s.Progression.ChuyenSinh > 0 && !d.LevelAlwaysRequired) || s.Entity.Level >= d.ReqLevel);
        bool ok = s.IsDebugTestMode || metNormal;
        int stages = d.Stages.Count(st => st.MinChuyenSinh <= Math.Max(s.Progression.ChuyenSinh, d.ReqChuyenSinh));
        string testNote = s.IsDebugTestMode && !metNormal ? " · Test: mở khóa" : "";
        info.AddChild(ScreenKit.Text($"Yêu cầu {UiTextFormatter.LevelReq(d.ReqLevel, d.ReqChuyenSinh)} · {stages} ải · {UiTextFormatter.Duration(d.TimeLimitSeconds)}{testNote}", VlktTheme.FontSmall, ok ? UiColors.TextDim : UiColors.Error, false));
        row.AddChild(info);
        string did = d.Id;
        var enter = new Button { Text = "Vào", Disabled = !ok, FocusMode = Control.FocusModeEnum.None };
        enter.Pressed += () => { _main.Net.DoUiAction("dungeon", did); Manager?.Close(WindowId); };
        row.AddChild(enter);
        card.AddChild(row);
        return card;
    }
}
