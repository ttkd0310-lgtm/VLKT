using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Phần "cảm giác đòn" dùng chung cho VFX dựng sẵn: ngân sách theo mức đồ hoạ, đèn chớp có giới hạn số lượng,
/// rung camera theo khoảng cách. Không đổi Engine.TimeScale (host co-op mô phỏng theo thời gian thật).
/// </summary>
public static class NativeVfxJuice
{
    private static int _lights;

    /// <summary>Độ cao mặt đất thế giới tại (x, z); null trong phòng thử (đất phẳng y = 0). Gán khi vào bản đồ.</summary>
    public static Func<float, float, float>? GroundHeight { get; set; }

    /// <summary>Ngân sách theo mức đồ hoạ đang áp dụng.</summary>
    public static VfxQualityBudget Budget => VfxQualityBudget.For(VLKT.UI.UiSettings.AppliedQuality);

    /// <summary>
    /// Đèn chớp không đổ bóng gắn vào <paramref name="parent"/>; null khi đã đủ số đèn của mức đồ hoạ.
    /// Tự trả suất khi rời cây cảnh.
    /// </summary>
    public static OmniLight3D? TryLight(Node3D parent, Color color, float range)
    {
        if (_lights >= Budget.MaxLights) return null;
        var l = new OmniLight3D { LightColor = color, OmniRange = range, LightEnergy = 0, ShadowEnabled = false, OmniAttenuation = 1.6f };
        _lights++;
        l.TreeExiting += () => _lights = Math.Max(0, _lights - 1);
        parent.AddChild(l);
        return l;
    }

    /// <summary>
    /// Rung camera đang dùng: mạnh nhất trong bán kính 6, tắt dần tới 30 (đòn xa của người khác hầu như không rung).
    /// amount ~0.1 nhẹ, ~0.35 đòn nặng.
    /// </summary>
    public static void Shake(Node3D source, float amount)
    {
        if (!Budget.CameraShake || !source.IsInsideTree()) return;
        var cam = source.GetViewport()?.GetCamera3D();
        if (cam == null) return;
        float d = cam.GlobalPosition.DistanceTo(source.GlobalPosition);
        float k = 1 - VfxEase.Smooth((d - 14) / 26);
        if (k <= 0.01f) return;
        CameraShaker.For(cam).Add(amount * k);
    }
}
