using Godot;
using VLKT.Core;
using VLKT.Presentation;

namespace VLKT.UI;

/// <summary>
/// Khung mục tiêu (trên-giữa): tên, cấp, loại (quái / boss / người chơi), thanh HP. Boss dùng thanh máu to, rộng hơn.
/// Tự ẩn khi không chọn gì hoặc thực thể không còn.
/// </summary>
public partial class TargetFrame : PanelContainer
{
    private readonly Label _name = ScreenKit.Text("", VlktTheme.FontBody, UiColors.Text, true);
    private readonly Label _tag = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.TextDim, false, HorizontalAlignment.Right);
    private readonly ElementIcon _element = new() { Visible = false };
    private readonly HudBar _hp = new(18) { Fill = HealthBarPainter.EnemyRed };
    private string _shownKey = "";

    public override void _Ready()
    {
        ThemeTypeVariation = "HudPanel";
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 2);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(_element); row.AddChild(_name); row.AddChild(_tag);
        v.AddChild(row); v.AddChild(_hp);
        AddChild(v);
    }

    public void Refresh(ActorInfoStore store, string selectedKey)
    {
        var a = selectedKey.Length == 0 ? null : store.Get(selectedKey);
        if (a == null || a.Kind == "L") { Visible = false; _shownKey = ""; return; }
        Visible = true;
        bool boss = a.Kind == "M" && a.IsBoss;
        bool elite = a.Kind == "M" && !boss && MobEliteRules.IsEliteName(a.Name);
        CustomMinimumSize = new Vector2(TouchMode.Active ? (boss ? 360 : 260) : boss ? 640 : 380, 0);
        _hp.CustomMinimumSize = new Vector2(0, boss ? 28 : 18);
        _hp.FontSize = boss ? VlktTheme.FontBody : VlktTheme.FontSmall;
        _hp.Fill = boss ? HealthBarPainter.BossRed : (a.Kind == "M" ? HealthBarPainter.EnemyRed : HealthBarPainter.FriendGreen);
        _hp.Frame = boss ? HealthBarPainter.BossFrame : elite ? HealthBarPainter.EliteFrame : null;
        _hp.Ticks = boss ? 10 : a.Kind == "M" ? 4 : 0;   // vạch chia giúp ước lượng % máu nhanh
        _name.AddThemeFontSizeOverride("font_size", boss ? VlktTheme.FontHeader : VlktTheme.FontBody);
        _name.AddThemeColorOverride("font_color", boss ? UiColors.Accent : elite ? VLKT.Presentation.EliteLook.NameColor : UiColors.Text);
        _element.Visible = a.Kind == "M" && a.Element != ElementType.VoHe;
        _element.Show(a.Element, boss ? VlktTheme.FontHeader : VlktTheme.FontBody);
        string cs = a.ChuyenSinh > 0 ? $"CS{a.ChuyenSinh} " : "";
        _name.Text = a.Kind == "M" ? $"{a.Name}  ({cs}Lv.{a.Level})" : a.Name;
        _tag.Text = a.Kind switch { "M" => boss ? "Thủ lĩnh" : elite ? "Tinh Anh" : "Quái", "P" => "Người chơi", "C" => "Đồng hành", _ => "" };
        _hp.Set(a.Hp, a.MaxHp);
        // Đổi mục tiêu: hiện ngay máu của mục tiêu mới, không chạy vệt sát thương từ mục tiêu cũ
        if (_shownKey != selectedKey) { _shownKey = selectedKey; _hp.Snap(); }
    }
}
