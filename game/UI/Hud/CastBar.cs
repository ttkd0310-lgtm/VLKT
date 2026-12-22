using Godot;

namespace VLKT.UI;

/// <summary>
/// Thanh thi triển (khung VLKT_CASTINGBAR, 51 hình). Hiện khi gọi <see cref="Begin"/>, tự tắt khi hết giờ hoặc <see cref="Cancel"/>.
/// Bật theo sự kiện gồng của chính người chơi (SkillVfxDirector.LocalChannel).
/// </summary>
public partial class CastBar : Control
{
    private const int FrameCount = 51;
    private readonly TextureRect _frame = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _name = ScreenKit.Text("", VlktTheme.FontSmall, Colors.White, true, HorizontalAlignment.Center);
    private double _total, _elapsed;
    private string _skillName = "";
    private int _tenths;
    private readonly Texture2D?[] _frames = new Texture2D?[FrameCount];

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(360, 90);
        Visible = false;
        _frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_frame);
        _name.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _name.GrowHorizontal = GrowDirection.Both;
        AddChild(_name);
    }

    /// <summary>Nhãn của thanh đang hiện; rỗng khi tắt.</summary>
    public string CurrentLabel => Visible ? _skillName : "";

    /// <param name="elapsed">Phần đã chạy (thanh bắt đầu giữa chừng, ví dụ máy khách nhận trạng thái trễ).</param>
    public void Begin(string skillName, double seconds, double elapsed = 0)
    {
        if (seconds <= 0 || elapsed >= seconds) return;
        _total = seconds; _elapsed = System.Math.Max(0, elapsed);
        _skillName = skillName;
        _tenths = -1;
        UpdateCountdown();
        Visible = true;
        SetFrame((int)(_elapsed / _total * (FrameCount - 1)));
    }

    public void Cancel() => Visible = false;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _elapsed += delta;
        if (_elapsed >= _total) { Visible = false; return; }
        UpdateCountdown();
        SetFrame((int)(_elapsed / _total * (FrameCount - 1)));
    }

    private void UpdateCountdown()
    {
        int remaining = (int)System.Math.Ceiling((_total - _elapsed) * 10 - 0.0001);
        if (_tenths == remaining) return;
        _tenths = remaining;
        _name.Text = $"{_skillName}  ·  {remaining / 10.0:0.0} s";
    }

    private void SetFrame(int i)
    {
        _frames[i] ??= UiAssets.Load($"ui/castbar/VLKT_CASTINGBAR{i}.png");
        _frame.Texture = _frames[i];
    }
}
