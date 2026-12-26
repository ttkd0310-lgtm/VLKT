using System;
using Godot;

namespace VLKT.UI;

/// <summary>Cài đặt: âm thanh, đồ hoạ, giao diện. Đổi tới đâu áp dụng và lưu tới đó (<c>user://settings.cfg</c>).</summary>
public partial class SettingsWindow : GameWindow
{
    private readonly MainController _main;

    public SettingsWindow(MainController main)
    {
        _main = main;
        WindowId = "settings"; WindowTitle = "Cài đặt";
        HelpText = "Thay đổi được lưu ngay và giữ lại cho lần chơi sau.";
        SetContentSize(new Vector2(560, 620));
    }

    protected override void Build()
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        if (TouchMode.Active)
        {
            // Màn hình điện thoại thấp: cuộn danh sách thay vì co chữ nhỏ lại.
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 360) };
            col.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            scroll.AddChild(col);
            Body.AddChild(scroll);
        }
        else Body.AddChild(col);
        var a = _main.Audio.Settings;

        col.AddChild(ScreenKit.Text("Âm thanh", VlktTheme.FontHeader, UiColors.Accent, true));
        col.AddChild(MuteCheck());
        col.AddChild(Slider("Tổng", a.MasterVolume, v => _main.Audio.SetMasterVolume(v)));
        col.AddChild(Slider("Nhạc nền", a.MusicVolume, v => _main.Audio.SetMusicVolume(v)));
        col.AddChild(Slider("Hiệu ứng", a.SfxVolume, v => _main.Audio.SetSfxVolume(v)));
        col.AddChild(Slider("Giao diện", a.UiVolume, v => _main.Audio.SetUiVolume(v)));

        col.AddChild(ScreenKit.Text("Đồ hoạ", VlktTheme.FontHeader, UiColors.Accent, true));
        col.AddChild(Check("Toàn màn hình", UiSettings.Fullscreen, v => UiSettings.Fullscreen = v));
        col.AddChild(Check("Đồng bộ dọc (VSync)", UiSettings.VSync, v => UiSettings.VSync = v));
        var fps = new OptionButton();
        int[] fpsValues = { 0, 30, 60, 120, 144 };
        foreach (var f in fpsValues) fps.AddItem(f == 0 ? "Không giới hạn" : $"{f} FPS");
        fps.Selected = Math.Max(0, Array.IndexOf(fpsValues, UiSettings.MaxFps));
        fps.ItemSelected += i => { UiSettings.MaxFps = fpsValues[i]; Commit(); };
        col.AddChild(Row("Giới hạn khung hình", fps));
        var quality = new OptionButton();
        string[] qualityNames = { "Thấp", "Trung bình", "Cao" };
        foreach (var q in qualityNames) quality.AddItem(q);
        quality.Selected = (int)UiSettings.Quality;
        quality.ItemSelected += i => { UiSettings.Quality = (VLKT.Core.GraphicsQuality)(int)i; Commit(); };
        col.AddChild(Row("Chất lượng đồ hoạ", quality));

        col.AddChild(ScreenKit.Text("Giao diện", VlktTheme.FontHeader, UiColors.Accent, true));
        var scale = new OptionButton();
        float[] scales = { 0.85f, 1f, 1.25f, 1.5f, 2f };
        foreach (var s in scales) scale.AddItem($"{s * 100:F0}%");
        scale.Selected = Math.Max(0, Array.FindIndex(scales, s => Mathf.IsEqualApprox(s, UiSettings.UiScale)));
        scale.ItemSelected += i => { UiSettings.UiScale = scales[i]; Commit(); };
        col.AddChild(Row("Cỡ giao diện", scale));
        if (!TouchMode.OnDevice)
            col.AddChild(Check("Giao diện cảm ứng (chơi bằng điện thoại qua Moonlight)", UiSettings.TouchUi, v =>
            {
                UiSettings.TouchUi = v;
                ToastService.Show("Mở lại game để đổi giao diện.", ToastKind.Info, 4);
            }));
        col.AddChild(Check("Hiện hướng dẫn lần đầu", UiSettings.ShowTutorial, v => { UiSettings.ShowTutorial = v; if (v) UiSettings.TutorialDone = false; }));
        col.AddChild(ScreenKit.Small("Đổi phím tắt...", () => _main.Ui.Windows.Open("keybinds"), 200));
        col.AddChild(Check("Hiện số sát thương", UiSettings.ShowDamageNumbers, v => UiSettings.ShowDamageNumbers = v));
        col.AddChild(Check("Hào quang buff / debuff trên người", UiSettings.ShowBuffAuras, v => UiSettings.ShowBuffAuras = v));
        col.AddChild(Check("Ngoại trang và vòng sáng của người khác", UiSettings.ShowOthersLook, v => UiSettings.ShowOthersLook = v));
    }

    private void Commit() { UiSettings.Apply(GetWindow()); UiSettings.Save(); }

    private static Control Row(string label, Control c)
    {
        var h = new HBoxContainer();
        var l = ScreenKit.Text(label, VlktTheme.FontBody); l.CustomMinimumSize = new Vector2(190, 0);
        h.AddChild(l); c.SizeFlagsHorizontal = SizeFlags.ExpandFill; h.AddChild(c);
        return h;
    }

    private Control Check(string text, bool value, Action<bool> set)
    {
        var c = new CheckBox { Text = text, ButtonPressed = value };
        c.Toggled += v => { set(v); Commit(); };
        return c;
    }

    private Control MuteCheck()
    {
        var audio = _main.Audio;
        var c = new CheckBox { Text = "Tắt tiếng (Ctrl+S)", ButtonPressed = audio.IsMuted };
        c.Toggled += audio.SetMuted;
        // Ctrl+S có thể đổi trạng thái khi bảng đã dựng xong.
        audio.MutedChanged += c.SetPressedNoSignal;
        c.TreeExiting += () => audio.MutedChanged -= c.SetPressedNoSignal;
        return c;
    }

    private static Control Slider(string label, float value, Action<float> set)
    {
        var s = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = value, CustomMinimumSize = new Vector2(240, 24) };
        s.ValueChanged += v => set((float)v);
        return Row(label, s);
    }
}
