using System;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Thanh đỉnh giữa chuẩn VLKT 2.396:
/// Trái: 6 phím tắt nhanh (TAB, H, U, N, M, J, P) · Giữa: Banner Lực Chiến đỏ son (có số +/- bay lên) · Phải: Bạc & Vàng.
/// </summary>
public partial class CurrencyPanel : HBoxContainer
{
    public Action<string>? OnQuickMenu;

    private readonly Label _power = ScreenKit.Text("", VlktTheme.FontHeader, Colors.White, true, HorizontalAlignment.Center);
    private readonly Label _silver = ScreenKit.Text("", VlktTheme.FontBody, new Color(0.90f, 0.93f, 0.96f), true);
    private readonly Label _gold = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
    private long _lastPower = -1;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 12);

        // 7 phím tắt nhanh trên đỉnh (chuẩn vị trí bản gốc: TAB, H, U, N, M, J, P), thêm WIKI
        var quickBox = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        quickBox.AddThemeConstantOverride("separation", 4);
        AddQuick(quickBox, "activity", "TAB", "Thời Gian Hoạt Động (TAB)");
        AddQuick(quickBox, "guild", "H", "Bang Hội (H)");
        AddQuick(quickBox, "progression", "U", "Tiến Cấp (U)");
        AddQuick(quickBox, "lichduyet", "N", "Lịch Duyệt & Phúc Lợi (N)");
        AddQuick(quickBox, "map", "M", "Bản Đồ & Phụ Bản (M)");
        AddQuick(quickBox, "quests", "J", "Nhiệm Vụ (J)");
        AddQuick(quickBox, "settings", "P", "Cài Đặt (P)");
        AddQuick(quickBox, "wiki", "WIKI", "Wiki tra cứu (F5)");
        AddChild(quickBox);

        // Banner Lực Chiến đỏ son ở tâm
        var powerBanner = new PanelContainer { ThemeTypeVariation = "CrimsonBanner", MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(186, 36) };
        var pRow = new HBoxContainer { Alignment = AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        pRow.AddThemeConstantOverride("separation", 8);
        var pLabel = ScreenKit.Text("Lực chiến", VlktTheme.FontBody, UiColors.GoldBright, true);
        pRow.AddChild(pLabel);
        pRow.AddChild(_power);
        powerBanner.AddChild(pRow);
        TooltipService.Attach(powerBanner, "[b]Lực chiến[/b]\nTổng hợp sinh lực, ngoại/nội công, phòng thủ và cấp chuyển sinh.");
        AddChild(powerBanner);

        // 2 ô tiền tệ Bạc / Vàng dạng thẻ ngọc dùng icon PNG gốc của game
        AddChild(MakeCurrencyPill(UiAssets.SilverIconPath, _silver, "[b]Bạc[/b]\nTiền giao dịch cơ bản dùng mua dược phẩm, cường hoá và dịch vụ."));
        AddChild(MakeCurrencyPill(UiAssets.GoldIconPath, _gold, "[b]Vàng[/b]\nTiền quý dùng cho vật phẩm cao cấp và mở rộng."));
    }

    private void AddQuick(HBoxContainer parent, string id, string label, string tip)
    {
        var b = new Button
        {
            Text = label,
            CustomMinimumSize = new Vector2(label.Length > 2 ? 42 : 30, 30),
            FocusMode = FocusModeEnum.None,
            ThemeTypeVariation = "SlotButton"
        };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontTiny);
        b.AddThemeColorOverride("font_color", UiColors.GoldBright);
        b.Pressed += () => OnQuickMenu?.Invoke(id);
        TooltipService.Attach(b, $"[b]{tip}[/b]");
        parent.AddChild(b);
    }

    private static PanelContainer MakeCurrencyPill(string iconPath, Label value, string tip)
    {
        var pill = new PanelContainer { ThemeTypeVariation = "HudPanel", MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(114, 34) };
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);
        var ic = new TextureRect
        {
            Texture = UiAssets.Load(iconPath),
            CustomMinimumSize = new Vector2(22, 22),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        row.AddChild(ic);
        row.AddChild(value);
        pill.AddChild(row);
        TooltipService.Attach(pill, tip);
        return pill;
    }

    public void Refresh(PlayerSession s)
    {
        long power = CombatPowerCalculator.Calculate(s.Entity.GetEffectiveStats(), s.Progression);
        _power.Text = UiTextFormatter.Number(power);
        _silver.Text = UiTextFormatter.Number(s.Inventory.Silver);
        _gold.Text = UiTextFormatter.Number(s.Inventory.Gold);
        if (_lastPower >= 0 && power != _lastPower) Popup(power - _lastPower);
        _lastPower = power;
    }

    /// <summary>Số chênh lực chiến bay lên rồi mờ dần.</summary>
    private void Popup(long delta)
    {
        var l = ScreenKit.Text((delta > 0 ? "+" : "") + UiTextFormatter.Number(delta), VlktTheme.FontHeader, delta > 0 ? UiColors.Good : UiColors.Error, true);
        l.MouseFilter = MouseFilterEnum.Ignore;
        l.TopLevel = true;
        AddChild(l);
        l.GlobalPosition = _power.GlobalPosition + new Vector2(10, 26);
        var t = CreateTween().SetParallel();
        t.TweenProperty(l, "global_position:y", l.GlobalPosition.Y + 34, 1.4);
        t.TweenProperty(l, "modulate:a", 0.0f, 1.4).SetDelay(0.6);
        t.Chain().TweenCallback(Callable.From(() => l.QueueFree()));
    }
}
