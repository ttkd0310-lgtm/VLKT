using System;
using Godot;

namespace VLKT.UI;

/// <summary>
/// Giao diện cảm ứng: tự bật trên điện thoại, bật tay trong Cài đặt (chơi qua Moonlight), hoặc bằng tham số "touch-ui".
/// Chốt một lần khi khởi động vì HUD dựng khác hẳn; đổi trong Cài đặt có tác dụng ở lần mở game sau.
/// </summary>
public static class TouchMode
{
    public static bool Active { get; private set; }

    /// <summary>Đang ở trong thế giới: dùng thang lớn cho HUD. Ngoài game các màn cũ cần nhiều chỗ hơn.</summary>
    public static bool InGame { get; private set; }

    /// <summary>Chiều cao logic của HUD điện thoại; nút 50 đơn vị ≈ 8 mm trên máy 6,3 inch.</summary>
    public const float HudHeight = 480f;
    private const float FrontEndHeight = 800f;
    private const float MinHudWidth = 900f, MinFrontEndWidth = 1280f;

    public static bool OnDevice => OS.HasFeature("mobile");

    public static void Init() => Active = OnDevice || UiSettings.TouchUi || Array.IndexOf(OS.GetCmdlineUserArgs(), "touch-ui") >= 0;

    public static void EnterGame(Window window) { InGame = true; UiSettings.ApplyUiScale(window); }
    public static void LeaveGame(Window window) { InGame = false; UiSettings.ApplyUiScale(window); }

    /// <summary>Hệ số nội dung để chiều cao logic đúng bằng mức cần, trừ khi màn quá vuông thì ưu tiên đủ bề ngang.</summary>
    public static float ContentScale(Vector2I window, float stretch, float userScale)
    {
        float h = InGame ? HudHeight : FrontEndHeight, w = InGame ? MinHudWidth : MinFrontEndWidth;
        float scale = Mathf.Min(window.Y / (stretch * h), window.X / (stretch * w));
        // Cỡ giao diện của người chơi chỉ được chỉnh nhẹ: lớn hơn nữa thì cụm chiêu tràn màn hình.
        return scale * (InGame ? Mathf.Clamp(userScale, 0.85f, 1.1f) : 1f);
    }

    /// <summary>Lề chừa tai thỏ và góc bo, tính theo đơn vị logic (trái, trên, phải, dưới).</summary>
    public static Vector4 SafeMargins(Viewport vp)
    {
        const float min = 10f;
        if (!OnDevice) return new Vector4(min, min, min, min);
        var win = (Vector2)DisplayServer.WindowGetSize();
        var safe = DisplayServer.GetDisplaySafeArea();
        var logical = vp.GetVisibleRect().Size;
        if (win.X <= 0 || win.Y <= 0 || safe.Size.X <= 0) return new Vector4(min, min, min, min);
        float kx = logical.X / win.X, ky = logical.Y / win.Y;
        return new Vector4(
            Mathf.Max(min, safe.Position.X * kx), Mathf.Max(min, safe.Position.Y * ky),
            Mathf.Max(min, (win.X - safe.End.X) * kx), Mathf.Max(min, (win.Y - safe.End.Y) * ky));
    }
}
