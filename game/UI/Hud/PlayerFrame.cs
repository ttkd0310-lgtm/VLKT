using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Khung nhân vật (trên-trái) chuẩn VLKT 2.396:
/// chân dung/biểu tượng môn phái, tên & Cấp/Chuyển, thanh HP/MP, hàng buff và bảng chỉ số nhanh chữ nổi bên dưới.
/// </summary>
public partial class PlayerFrame : VBoxContainer
{
    private readonly TextureRect _portrait = new()
    {
        CustomMinimumSize = new Vector2(58, 64),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore
    };
    private readonly Label _name = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
    private readonly Label _sub = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Text, true);
    private readonly HudBar _hp = new(19) { Fill = HealthBarPainter.PlayerHp, LowPulse = true };
    private readonly HudBar _mp = new(15) { Fill = HealthBarPainter.PlayerMp, FontSize = VlktTheme.FontTiny + 1 };
    private readonly StaminaBar _stamina = new();
    private readonly BuffRow _buffs = new();

    // Chỉ số nhanh chữ nổi góc trên-trái như bản gốc
    private readonly Label _statHp = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Good, true);
    private readonly Label _statNgoai = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.GoldBright, true);
    private readonly Label _statNoi = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.GoldBright, true);
    private readonly Label _statDef = ScreenKit.Text("", VlktTheme.FontTiny + 1, UiColors.Text, true);
    private string _sectShown = "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);

        var card = new PanelContainer { ThemeTypeVariation = "HudPanel", CustomMinimumSize = new Vector2(TouchMode.Active ? 250 : 304, 0), MouseFilter = MouseFilterEnum.Ignore };
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);

        var portraitFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        portraitFrame.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.JadeDeep, UiColors.JadeLight, 6, 2, 2, 2));
        portraitFrame.AddChild(_portrait);
        row.AddChild(portraitFrame);

        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 2);
        col.AddChild(_name);
        col.AddChild(_sub);
        col.AddChild(_hp);
        col.AddChild(_mp);
        col.AddChild(_stamina);
        row.AddChild(col);

        v.AddChild(row);
        v.AddChild(_buffs);
        card.AddChild(v);
        AddChild(card);

        // Khối chỉ số nhanh nổi bên dưới khung nhân vật (nền rất mờ để đọc rõ trên mọi địa hình)
        var statsCard = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        statsCard.AddThemeStyleboxOverride("panel", VlktTheme.Flat(new Color(0.02f, 0.06f, 0.07f, 0.42f), new Color(UiColors.Jade, 0.28f), 4, 1, 8, 4));
        var sv = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        sv.AddThemeConstantOverride("separation", 1);
        sv.AddChild(_statHp);
        sv.AddChild(_statNgoai);
        sv.AddChild(_statNoi);
        sv.AddChild(_statDef);
        statsCard.AddChild(sv);
        statsCard.Visible = !TouchMode.Active;   // màn điện thoại chật: chỉ số xem trong Nhân Vật
        AddChild(statsCard);
    }

    /// <summary>Thể lực Khinh Công từ snapshot host (phần nguyên = điểm đầy, phần lẻ = tiến độ hồi).</summary>
    public void SetStamina(double progress) => _stamina.Set(progress);

    public void Refresh(PlayerSession s, ContentDatabase content)
    {
        var e = s.Entity;
        var st = e.GetEffectiveStats();
        if (_sectShown != e.SectId)
        {
            _sectShown = e.SectId;
            _portrait.Texture = SectArt.Portrait(e.SectId);
        }
        _name.Text = $"{e.Name}  ·  {UiTextFormatter.Sect(content, e.SectId)}";
        _sub.Text = $"Cấp: {e.Level}  -  Chuyển: {s.Progression.ChuyenSinh}";
        _hp.Set(e.CurrentHp, st.MaxHp);
        _mp.Set(e.CurrentMp, st.MaxMp);
        _buffs.Refresh(e, content);

        int hpPct = st.MaxHp > 0 ? Mathf.Clamp((int)System.Math.Round(e.CurrentHp * 100.0 / st.MaxHp), 0, 100) : 0;
        _statHp.Text = $"Sinh lực: {UiTextFormatter.Number((long)e.CurrentHp)} ({hpPct}%)";
        _statNgoai.Text = $"Ngoại công: {UiTextFormatter.Number((long)st.NgoaiCong)}";
        _statNoi.Text = $"Nội công: {UiTextFormatter.Number((long)st.NoiKich)}";
        _statDef.Text = $"Ngoại phòng: {UiTextFormatter.Number((long)st.NgoaiPhong)}  ·  Nội phòng: {UiTextFormatter.Number((long)st.NoiPhong)}";
    }
}
