using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// CÔNG CỤ TEST (F8): đổi nhanh sang bất kỳ phái/nhánh và mở bất kỳ phụ bản nào không cần điều kiện.
/// Chỉ dùng được khi nhân vật đang ở chế độ Test Nhanh; ngoài chế độ này cửa sổ chỉ giải thích vì sao bị khoá.
/// </summary>
public partial class DebugSectWindow : GameWindow
{
    private readonly MainController _main;
    private readonly VBoxContainer _list = new();
    private readonly VBoxContainer _dungeons = new();

    public DebugSectWindow(MainController main)
    {
        _main = main;
        WindowId = "test_sect"; WindowTitle = "Công cụ test — Phái & Phụ bản"; HotkeyHint = "F8";
        HelpText = "Đổi nhanh phái/nhánh (cấp 100, CS 4) hoặc mở ngay bất kỳ phụ bản nào (Thường / Địa Ngục) không cần điều kiện.";
        SetContentSize(new Vector2(640, 620));
    }

    protected override void Build()
    {
        var tabs = new TabContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        var scSects = new ScrollContainer { Name = "Đổi phái", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _list.AddThemeConstantOverride("separation", 8);
        scSects.AddChild(_list);

        var scDungeons = new ScrollContainer { Name = "Phụ bản", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _dungeons.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _dungeons.AddThemeConstantOverride("separation", 8);
        scDungeons.AddChild(_dungeons);

        tabs.AddChild(scSects);
        tabs.AddChild(scDungeons);
        Body.AddChild(tabs);
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _list == null) return;
        foreach (var c in _list.GetChildren()) { _list.RemoveChild(c); c.QueueFree(); }
        foreach (var c in _dungeons.GetChildren()) { _dungeons.RemoveChild(c); c.QueueFree(); }
        var warn = ScreenKit.Text("CÔNG CỤ TEST — không phải tính năng của game", VlktTheme.FontBody, UiColors.Warn, true);
        _list.AddChild(warn);
        var warnDg = ScreenKit.Text("CÔNG CỤ TEST — mở mọi phụ bản bỏ qua điều kiện cấp & Chuyển Sinh", VlktTheme.FontBody, UiColors.Warn, true);
        _dungeons.AddChild(warnDg);
        if (!s.IsDebugTestMode)
        {
            var l = ScreenKit.Text("Chỉ dùng được khi nhân vật tạo với “Chế độ Test Nhanh” (bật ở màn tạo nhân vật).", VlktTheme.FontSmall, UiColors.Text, false);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(540, 0);
            _list.AddChild(l);
            var l2 = ScreenKit.Text("Chỉ dùng được khi nhân vật tạo với “Chế độ Test Nhanh” (bật ở màn tạo nhân vật).", VlktTheme.FontSmall, UiColors.Text, false);
            l2.AutowrapMode = TextServer.AutowrapMode.WordSmart; l2.CustomMinimumSize = new Vector2(540, 0);
            _dungeons.AddChild(l2);
            return;
        }
        foreach (var sect in _main.Content.Sects.Values)
        {
            bool cur = s.Entity.SectId == sect.Id;
            var card = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
            var v = new VBoxContainer();
            v.AddChild(ScreenKit.Text($"{sect.Name} · hệ {UiTextFormatter.Element(sect.Element)}{(cur ? "  (đang dùng)" : "")}", VlktTheme.FontBody, cur ? UiColors.Good : UiColors.Accent, false));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            foreach (var br in sect.Branches)
            {
                string sid = sect.Id, bid = br.Id;
                bool on = cur && s.Entity.Branch == bid;
                var b = new Button { Text = on ? $"{br.Name} ✓" : br.Name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
                b.Pressed += () => { _main.Net.SendSwitchSectDebug(sid, bid); Manager?.Close(WindowId); };
                row.AddChild(b);
            }
            v.AddChild(row);
            card.AddChild(v);
            _list.AddChild(card);
        }

        var activeDg = _main.Net.LocalDungeonState;
        if (activeDg != null && !activeDg.Completed && !activeDg.Failed)
        {
            var activeBox = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
            var av = new VBoxContainer();
            av.AddThemeConstantOverride("separation", 6);
            var bar = new HBoxContainer();
            bar.AddChild(ScreenKit.Text($"Đang trong phụ bản: {activeDg.Name} (Ải {activeDg.Stage}/{activeDg.StageCount})", VlktTheme.FontSmall, UiColors.Good, false));
            ((Label)bar.GetChild(0)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var leave = new Button { Text = "Rời phụ bản", FocusMode = Control.FocusModeEnum.None };
            leave.Pressed += () => { _main.Net.DoUiAction("leave_dungeon"); Manager?.Close(WindowId); };
            bar.AddChild(leave);
            av.AddChild(bar);

            if (activeDg.StageCount > 1)
            {
                var jumpFlow = new HFlowContainer();
                jumpFlow.AddThemeConstantOverride("h_separation", 4);
                jumpFlow.AddThemeConstantOverride("v_separation", 4);
                jumpFlow.AddChild(ScreenKit.Text("Nhảy nhanh:", VlktTheme.FontSmall, UiColors.TextDim, false));
                for (int i = 0; i < activeDg.StageCount; i++)
                {
                    int targetIdx = i;
                    bool isCur = activeDg.Stage == i + 1;
                    var jb = new Button
                    {
                        Text = isCur ? $"Ải {i + 1} ✓" : $"Ải {i + 1}",
                        Disabled = isCur,
                        FocusMode = Control.FocusModeEnum.None
                    };
                    jb.Pressed += () => { _main.Net.DoUiAction("dungeon_jump_stage", "", "", targetIdx); Manager?.Close(WindowId); };
                    jumpFlow.AddChild(jb);
                }
                av.AddChild(jumpFlow);
            }
            activeBox.AddChild(av);
            _dungeons.AddChild(activeBox);
        }

        foreach (var d in _main.Content.Dungeons.Values.OrderBy(d => d.ReqChuyenSinh).ThenBy(d => d.ReqLevel))
        {
            var card = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
            var cv = new VBoxContainer();
            cv.AddThemeConstantOverride("separation", 6);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            info.AddChild(ScreenKit.Text($"{d.Name}  [{d.Id}]", VlktTheme.FontBody, UiColors.Accent, false));
            info.AddChild(ScreenKit.Text($"Gốc: {UiTextFormatter.LevelReq(d.ReqLevel, d.ReqChuyenSinh)} · {d.Stages.Count} ải", VlktTheme.FontSmall, UiColors.TextDim, false));
            row.AddChild(info);

            var stagePick = new OptionButton
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None,
                ClipText = true
            };
            for (int i = 0; i < d.Stages.Count; i++)
            {
                var st = d.Stages[i];
                string bossPart = string.IsNullOrWhiteSpace(st.BossName) ? "" : $" — {st.BossName}";
                string csTag = st.MinChuyenSinh > 0 ? $" [CS{st.MinChuyenSinh}+]" : "";
                stagePick.AddItem($"{i + 1}. {st.Name}{bossPart}{csTag}", i);
            }

            string did = d.Id;
            var enter = new Button { Text = "Vào", FocusMode = Control.FocusModeEnum.None };
            enter.Pressed += () =>
            {
                _main.Net.DoUiAction("dungeon", did, "", Math.Max(0, stagePick.Selected));
                Manager?.Close(WindowId);
            };
            row.AddChild(enter);
            cv.AddChild(row);

            if (d.Stages.Count > 1)
            {
                var pickRow = new HBoxContainer();
                pickRow.AddThemeConstantOverride("separation", 6);
                pickRow.AddChild(ScreenKit.Text("Vào thẳng:", VlktTheme.FontSmall, UiColors.TextDim, false));
                pickRow.AddChild(stagePick);
                cv.AddChild(pickRow);
            }
            card.AddChild(cv);
            _dungeons.AddChild(card);
        }
    }
}
