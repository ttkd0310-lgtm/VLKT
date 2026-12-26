using Godot;

namespace VLKT.UI;

/// <summary>
/// Cài đặt đồ hoạ và giao diện, lưu ở <c>user://settings.cfg</c>. Âm lượng do AudioManager tự lưu riêng.
/// Gọi <see cref="Load"/> + <see cref="Apply"/> khi khởi động; mỗi lần đổi giá trị gọi <see cref="Apply"/> rồi <see cref="Save"/>.
/// </summary>
public static class UiSettings
{
    private const string Path = "user://settings.cfg";
    public static int InventoryTab { get; set; }
    public static int InventoryCollapsed { get; set; }
    public static bool Fullscreen { get; set; }
    public static bool VSync { get; set; } = true;
    public static float UiScale { get; set; } = 1f;
    public static bool ShowDamageNumbers { get; set; } = true;
    /// <summary>Hào quang kéo dài của buff / debuff trên người (loé + tên lúc nhận luôn hiện).</summary>
    public static bool ShowBuffAuras { get; set; } = true;
    /// <summary>Ngoại trang, vòng sáng và dáng vũ khí của người chơi khác.</summary>
    public static bool ShowOthersLook { get; set; } = true;
    public static bool ShowTutorial { get; set; } = true;   // tắt được trong Cài đặt
    public static bool TutorialDone { get; set; }
    /// <summary>Bật giao diện cảm ứng trên PC (chơi từ điện thoại qua Moonlight). Điện thoại thì luôn bật, xem <see cref="TouchMode"/>.</summary>
    public static bool TouchUi { get; set; }
    public static int MaxFps { get; set; }          // 0 = không giới hạn
    public static VLKT.Core.GraphicsQuality Quality { get; set; } = VLKT.Core.GraphicsQuality.High;

    /// <summary>Mức đồ hoạ đã áp dụng lần cuối (chỉ đổi trong <see cref="Apply"/>, nên chạy chụp màn hình vẫn giữ mức Cao).</summary>
    public static VLKT.Core.GraphicsQuality AppliedQuality { get; private set; } = VLKT.Core.GraphicsQuality.High;

    /// <summary>Báo cho phần đồ hoạ khi mức chất lượng vừa được áp dụng.</summary>
    public static event System.Action<VLKT.Core.GraphicsQuality>? QualityApplied;

    /// <summary>
    /// Lựa chọn "Mở rộng" của lần mở phòng trước. Đọc và ghi riêng vì cần trước khi giao diện khởi động.
    /// </summary>
    public static bool ReadExpansion()
    {
        var cfg = new ConfigFile();
        return cfg.Load(Path) == Error.Ok && (bool)cfg.GetValue("game", "expansion", false);
    }

    public static void SaveExpansion(bool on)
    {
        var cfg = new ConfigFile();
        cfg.Load(Path);   // giữ các mục khác
        cfg.SetValue("game", "expansion", on);
        cfg.Save(Path);
    }

    public static void Load()
    {
        Keybinds.Load();
        var cfg = new ConfigFile();
        if (TouchMode.OnDevice) { Quality = VLKT.Core.GraphicsQuality.Low; MaxFps = 60; }   // mặc định lần đầu trên điện thoại
        if (cfg.Load(Path) != Error.Ok) return;
        InventoryTab = Mathf.Clamp((int)cfg.GetValue("ui", "inventory_tab", 0), 0, 4);
        InventoryCollapsed = (int)cfg.GetValue("ui", "inventory_collapsed", 0) & 15;
        Fullscreen = (bool)cfg.GetValue("graphics", "fullscreen", false);
        VSync = (bool)cfg.GetValue("graphics", "vsync", true);
        MaxFps = (int)cfg.GetValue("graphics", "max_fps", MaxFps);
        Quality = (VLKT.Core.GraphicsQuality)Mathf.Clamp((int)cfg.GetValue("graphics", "quality", (int)Quality), 0, 2);
        UiScale = Mathf.Clamp((float)(double)cfg.GetValue("ui", "scale", 1.0), 0.75f, 2f);
        ShowDamageNumbers = (bool)cfg.GetValue("ui", "damage_numbers", true);
        ShowBuffAuras = (bool)cfg.GetValue("ui", "buff_auras", true);
        ShowOthersLook = (bool)cfg.GetValue("ui", "others_look", true);
        ShowTutorial = (bool)cfg.GetValue("ui", "show_tutorial", true);
        TouchUi = (bool)cfg.GetValue("ui", "touch", false);
        TutorialDone = (bool)cfg.GetValue("ui", "tutorial_done", false);
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.Load(Path);   // giữ mục [keys]
        cfg.SetValue("graphics", "fullscreen", Fullscreen);
        cfg.SetValue("graphics", "vsync", VSync);
        cfg.SetValue("graphics", "max_fps", MaxFps);
        cfg.SetValue("graphics", "quality", (int)Quality);
        cfg.SetValue("ui", "scale", (double)UiScale);
        cfg.SetValue("ui", "damage_numbers", ShowDamageNumbers);
        cfg.SetValue("ui", "buff_auras", ShowBuffAuras);
        cfg.SetValue("ui", "others_look", ShowOthersLook);
        cfg.SetValue("ui", "show_tutorial", ShowTutorial);
        cfg.SetValue("ui", "tutorial_done", TutorialDone);
        cfg.SetValue("ui", "touch", TouchUi);
        cfg.SetValue("ui", "inventory_tab", InventoryTab);
        cfg.SetValue("ui", "inventory_collapsed", InventoryCollapsed);
        cfg.Save(Path);
    }

    /// <summary>Áp dụng các giá trị hiện tại lên cửa sổ game (bỏ qua khi chạy chụp màn hình để ảnh ổn định).</summary>
    public static void Apply(Window window)
    {
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = MaxFps;
        AppliedQuality = Quality;
        QualityApplied?.Invoke(Quality);
        ApplyUiScale(window);
        GD.Print($"[UI_SETTINGS] fullscreen={Fullscreen} vsync={VSync} fps={MaxFps} quality={Quality} scale={UiScale} dmg={ShowDamageNumbers}");
        if (!TouchMode.OnDevice) DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    /// <summary>Kích thước thiết kế của giao diện (project.godot: viewport 1920×1080, stretch canvas_items).</summary>
    private const float DesignWidth = 1920f, DesignHeight = 1080f;
    /// <summary>Bù tối đa khi cửa sổ nhỏ: giữ chiều cao logic ≥ 900 để các khung HUD vẫn vừa màn.</summary>
    private const float MaxSmallWindowBoost = DesignHeight / 900f;
    /// <summary>Chiều rộng logic tối thiểu mặc định cho hàng đáy HUD (thanh kỹ năng + thanh menu + giờ báo danh).</summary>
    private const float MinLogicalWidth = 1800f;
    /// <summary>
    /// Chiều rộng logic thực tế hàng đáy HUD cần (HudRoot đo từ kích thước tối thiểu của hàng, kể cả lề).
    /// Thêm nút vào thanh kỹ năng/menu sẽ tự nâng giá trị này để giao diện co lại vừa cửa sổ thay vì tràn khỏi cạnh phải.
    /// </summary>
    public static float RequiredHudWidth { get; set; } = MinLogicalWidth;

    /// <summary>
    /// Hệ số bù để giao diện không co nhỏ quá khi cửa sổ nhỏ hơn 1080p (stretch canvas_items tự co theo cửa sổ),
    /// nhưng vẫn giữ đủ chỗ cho HUD: chiều cao logic ≥ 900, chiều rộng logic ≥ 1800.
    /// Ví dụ 1600×900 → ~1,07; 1366×768 → ~1,07; ≥1080p → 1.
    /// </summary>
    public static float SmallWindowBoost(Vector2I windowSize)
    {
        if (windowSize.X <= 0 || windowSize.Y <= 0) return 1f;
        float stretch = Mathf.Min(windowSize.X / DesignWidth, windowSize.Y / DesignHeight);
        if (stretch >= 1f) return 1f;
        float widthLimit = windowSize.X / (stretch * MinLogicalWidth);
        return Mathf.Max(1f, Mathf.Min(Mathf.Min(1f / stretch, MaxSmallWindowBoost), widthLimit));
    }

    /// <summary>
    /// Thang lớn nhất mà hàng đáy HUD (rộng <paramref name="requiredWidth"/> đơn vị logic) còn nằm gọn trong cửa sổ.
    /// Với stretch canvas_items + aspect expand, chiều rộng logic = cửa sổ.X / (stretch × thang).
    /// </summary>
    public static float FitWidthScale(Vector2I windowSize, float requiredWidth)
    {
        if (windowSize.X <= 0 || windowSize.Y <= 0 || requiredWidth <= 0f) return float.MaxValue;
        float stretch = Mathf.Min(windowSize.X / DesignWidth, windowSize.Y / DesignHeight);
        return windowSize.X / (stretch * requiredWidth);
    }

    /// <summary>
    /// Thang giao diện = thang người chơi chọn × hệ số bù cửa sổ nhỏ, nhưng không vượt mức làm hàng đáy HUD tràn khỏi cửa sổ.
    /// Gọi lại khi cửa sổ đổi kích thước hoặc hàng đáy đổi bề rộng.
    /// </summary>
    public static void ApplyUiScale(Window window)
        => window.ContentScaleFactor = TouchMode.Active && window.Size.X > 0 && window.Size.Y > 0
            ? TouchMode.ContentScale(window.Size, Mathf.Min(window.Size.X / DesignWidth, window.Size.Y / DesignHeight), UiScale)
            : Mathf.Min(UiScale * SmallWindowBoost(window.Size), FitWidthScale(window.Size, RequiredHudWidth));
}
