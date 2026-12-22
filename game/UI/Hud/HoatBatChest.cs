using System;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Rương Hoạt Bát trên HUD (JASS frame F3 + rRoop + zt1vb) và điểm của vòng hoạt bát hiện tại.
/// Rương sáng và nhấp nháy khi đủ điểm nhận mốc kế tiếp; nhấp vào ô để mở cửa sổ Hoạt Bát.
/// </summary>
public partial class HoatBatChest : PanelContainer
{
    public Action? Open;

    private readonly TextureButton _icon = new()
    {
        CustomMinimumSize = new Vector2(30, 30),
        IgnoreTextureSize = true,
        StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
        FocusMode = FocusModeEnum.None,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };
    private readonly Label _title = ScreenKit.Text("Hoạt bát", VlktTheme.FontTiny, new Color(0.90f, 0.93f, 0.96f), true);
    private readonly Label _value = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
    private int _iconIndex = -1;
    private bool? _ready;
    private string _tip = "";
    private Tween? _pulse;

    public override void _Ready()
    {
        ThemeTypeVariation = "HudPanel";
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(132, 34);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(_icon);
        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        col.AddThemeConstantOverride("separation", -4);
        col.AddChild(_title);
        col.AddChild(_value);
        row.AddChild(col);
        AddChild(row);
        MouseDefaultCursorShape = CursorShape.PointingHand;
        _icon.MouseDefaultCursorShape = CursorShape.PointingHand;
        _icon.Pressed += () => Open?.Invoke();
        GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            AcceptEvent();
            Open?.Invoke();
        };
        TooltipService.Attach(this, () => _tip);
        TooltipService.Attach(_icon, () => _tip);
        SetIcon(1);
        SetReady(false);
    }

    public void Refresh(PlayerSession s, ContentDatabase content)
    {
        var p = s.Progression;
        _title.Text = $"Hoạt bát · Vòng {p.HoatBatCycles + 1}";
        _value.Text = HoatBatRules.Summary(p);
        var next = HoatBatRules.NextMilestone(p, content.NpcCatalog);
        bool ready = HoatBatRules.CanClaimNext(p, content.NpcCatalog);
        if (next is { } n) SetIcon(n.index);
        SetReady(ready);
        string head = $"[b]Hoạt Bát[/b]\nVòng {p.HoatBatCycles + 1}: {HoatBatRules.Summary(p)} · Tích lũy: {UiTextFormatter.Number(Math.Max(p.TotalHoatBat, p.HoatBat))}\n" +
                      $"Hiệp Nghĩa Chi Chứng: {UiTextFormatter.Number(p.HiepNghiaChiChung)} (+10 mỗi 100 điểm)\n" +
                      (p.HeroMedalsPending > 0 ? $"Huân Chương Anh Hùng chờ nhận ở NPC: {UiTextFormatter.Number(p.HeroMedalsPending)}\n" : "");
        _tip = next is not { } m
            ? head + "Thiếu dữ liệu thưởng Hoạt Bát."
            : head + $"Mốc kế tiếp: {UiTextFormatter.Number(m.slot.MatchReward!.Points)} hoạt bát" +
              (ready ? "\n[color=#7CFC9A]Có rương chờ nhận![/color]" : "") +
              "\nNhấp để xem cách hoạt động, quà từng rương và cách kiếm điểm.";
    }

    private void SetIcon(int index)
    {
        if (index == _iconIndex) return;
        _iconIndex = index;
        _icon.TextureNormal = UiAssets.Load($"icons/shop/BTNruonghoatbat{Math.Clamp(index, 1, 9)}.png");
    }

    private void SetReady(bool ready)
    {
        if (_ready == ready) return;
        _ready = ready;
        _pulse?.Kill();
        _pulse = null;
        _icon.SelfModulate = Colors.White;
        if (!ready) { _icon.Modulate = new Color(0.55f, 0.55f, 0.55f); return; }
        _icon.Modulate = Colors.White;
        _pulse = CreateTween().SetLoops();
        _pulse.TweenProperty(_icon, "self_modulate", new Color(1.6f, 1.4f, 0.8f), 0.5);
        _pulse.TweenProperty(_icon, "self_modulate", Colors.White, 0.5);
    }
}
