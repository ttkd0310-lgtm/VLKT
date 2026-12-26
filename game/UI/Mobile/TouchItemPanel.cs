using System;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Bảng thông tin món đồ / kỹ năng trên điện thoại: chạm vào ô thì hiện chú thích của ô và các thao tác thành nút,
/// thay cho rê chuột, chuột phải, Shift và kéo thả.
/// </summary>
public partial class TouchItemPanel : PanelContainer
{
    private static TouchItemPanel? _instance;
    private const float MinWidth = 260f, MaxWidth = 340f;

    private readonly RichTextLabel _text = new() { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly HFlowContainer _actions = new();
    private ItemSlot? _slot;

    public override void _Ready()
    {
        _instance = this;
        Visible = false;
        TopLevel = true;
        ZIndex = 6;
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(0.03f, 0.08f, 0.09f, 0.98f), UiColors.Jade, 6, 2, 10, 8));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _text.AddThemeFontSizeOverride("normal_font_size", VlktTheme.FontSmall);
        _text.AddThemeFontSizeOverride("bold_font_size", VlktTheme.FontSmall);
        scroll.AddChild(_text);
        col.AddChild(scroll);
        _actions.AddThemeConstantOverride("h_separation", 6);
        _actions.AddThemeConstantOverride("v_separation", 6);
        col.AddChild(_actions);
        AddChild(col);
    }

    public override void _ExitTree() { if (_instance == this) _instance = null; }

    /// <summary>Đặt bảng vào chỗ trống bên phải cửa sổ; không đủ chỗ thì đè lên mép phải.</summary>
    public void Place(Vector2 vp, Vector4 safe, float freeLeft, float top)
    {
        float right = vp.X - safe.Z, width = Mathf.Clamp(right - freeLeft, MinWidth, MaxWidth);
        Position = new Vector2(right - width, top);
        Size = new Vector2(width, vp.Y - top - 8);
    }

    public void Clear() { _slot = null; Visible = false; }

    public static void Tap(ItemSlot slot) => _instance?.Show(slot);

    private void Show(ItemSlot slot)
    {
        slot.MarkSeen?.Invoke();
        string tip = slot.TooltipProvider?.Invoke() ?? "";
        bool onlySelect = slot.LeftClicked != null && slot.RightClicked == null && slot.ShiftLeftClicked == null
                          && slot.DraggedOutside == null && slot.DragData?.Source != "skill" && slot.TouchLeftLabel == "Chọn";
        // Ô chỉ để chọn (cường hoá, khảm, bán nhiều...): chọn ngay như bấm chuột trái, vẫn hiện thông tin.
        if (onlySelect) slot.LeftClicked!();
        if (tip.Length == 0) { Clear(); return; }
        _slot = slot;
        _text.Text = TouchTip(tip);
        foreach (var c in _actions.GetChildren()) { _actions.RemoveChild(c); c.QueueFree(); }
        if (slot.RightClicked != null) Button(RightLabel(tip), slot.RightClicked, true);
        if (slot.LeftClicked != null && !onlySelect) Button(slot.TouchLeftLabel, slot.LeftClicked, slot.RightClicked == null);
        if (slot.ShiftLeftClicked != null) Button("Tách", slot.ShiftLeftClicked);
        if (slot.DragData is { Source: "skill" } skill) AssignButtons(skill.Key);
        // Toạ độ ngoài màn hình = thả ra ngoài cửa sổ.
        if (slot.DraggedOutside is { } drop) Button("Vứt", () => drop(new Vector2(-10000, -10000)));
        Visible = true;
    }

    private void Button(string text, Action act, bool primary = false)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(92, 46), FocusMode = FocusModeEnum.None };
        if (primary) b.AddThemeColorOverride("font_color", UiColors.GoldBright);
        b.Pressed += () => { Clear(); act(); };
        _actions.AddChild(b);
    }

    /// <summary>Gán chiêu vào một nút: "1.3" là trang 1 nút thứ 3.</summary>
    private void AssignButtons(string skillId)
    {
        if (FindHud()?.Actions is not { } bar) return;
        var label = ScreenKit.Text("Gán vào nút (trang.nút):", VlktTheme.FontTiny, UiColors.TextDim);
        label.CustomMinimumSize = new Vector2(230, 0);
        _actions.AddChild(label);
        int page = 1;
        foreach (var slots in TouchSkillPages.Build(k => bar.SkillAt(k) != null))
        {
            int n = 1;
            foreach (string key in slots)
            {
                bool here = bar.SkillAt(key)?.Id == skillId;
                var b = new Button { Text = $"{page}.{n++}", Disabled = here, CustomMinimumSize = new Vector2(44, 40), FocusMode = FocusModeEnum.None };
                b.Pressed += () => { bar.AssignSkill(key, skillId); Clear(); ToastService.Show("Đã đổi nút chiêu.", ToastKind.Good, 1.5); };
                _actions.AddChild(b);
            }
            page++;
        }
    }

    private HudRoot? FindHud()
    {
        for (Node? n = this; n != null; n = n.GetParent())
            if (n is UiRoot ui) return ui.Main.Hud.NewHud;
        return null;
    }

    public override void _Process(double delta)
    {
        // Ô đã bị gỡ hoặc đổi nội dung (bán, dùng hết): thông tin cũ không còn đúng.
        if (Visible && (_slot == null || !IsInstanceValid(_slot) || !_slot.IsVisibleInTree())) Clear();
    }

    /// <summary>"Chuột phải: mặc" → nút "Mặc"; không ghi thì "Dùng".</summary>
    private static string RightLabel(string tip)
    {
        var m = Regex.Match(tip, @"Chuột phải(?::| để)\s*([^\[\n(.·]+)");
        string s = m.Success ? m.Groups[1].Value.Trim() : "Dùng";
        return s.Length == 0 ? "Dùng" : char.ToUpper(s[0]) + s[1..];
    }

    /// <summary>Bỏ các dòng chỉ cách dùng chuột và phím.</summary>
    private static string TouchTip(string tip) =>
        string.Join('\n', tip.Split('\n').Where(l => !Regex.IsMatch(l, @"[Cc]huột|Shift|[Kk]éo ")));
}
