using Godot;
using VLKT.Presentation.Vfx.Native;

namespace VLKT.Presentation.Vfx;

/// <summary>Hình khối thay thế khi thiếu model gốc, và các phần bổ trợ (vòng trận pháp, tia, cột sáng).</summary>
public static class VfxProcedural
{
    private static StandardMaterial3D Glow(Color c, float energy = 2.5f, float alpha = 0.8f) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        AlbedoColor = new Color(c.R * energy, c.G * energy, c.B * energy, alpha),
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };

    /// <summary>
    /// Sóng xung kích phẳng sát đất (shader Wave: mép mảnh + dải nhiễu + nan hoa), chỉ dùng khi thiếu model gốc.
    /// Nở rất nhanh ở 15% đầu đời rồi tắt dần theo đường cong, thay cho vòng torus đặc màu cũ.
    /// </summary>
    public static Node3D Ring(Color tint, float radius, float life)
    {
        var palette = new NativePalette(tint.Darkened(0.45f), tint, tint.Lerp(Colors.White, 0.7f), tint, tint);
        var mat = NativeVfxShaders.Material(NativeVfxShaders.Wave, palette);
        mat.SetShaderParameter("seed", (float)GD.RandRange(0.0, 40.0));
        mat.SetShaderParameter("intensity", 1.4f);
        mat.SetShaderParameter("gain", 0.85f);
        // Lưới 2.4: mép sóng (r = 1 trong shader) nằm đúng ở bán kính = Scale của nút.
        var mi = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(2.4f, 2.4f) }, MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Scale = Vector3.One * (radius * 0.25f),
        };
        mi.Ready += () =>
        {
            var tw = mi.CreateTween().SetParallel(true);
            tw.TweenProperty(mi, "scale", Vector3.One * radius, Mathf.Max(0.12f, life * 0.15f))
                .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(mat, "shader_parameter/age", 1f, life);
            tw.TweenProperty(mat, "shader_parameter/gain", 0f, life).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        };
        return mi;
    }

    /// <summary>Cột sáng dựng đứng (sét giáng, trụ trận).</summary>
    public static Node3D Pillar(Color tint, float radius, float height, float life)
    {
        var mi = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = radius * 0.4f, BottomRadius = radius, Height = height },
            MaterialOverride = Glow(tint, 3f, 0.9f),
            Position = new Vector3(0, height / 2f, 0)
        };
        mi.Ready += () => mi.CreateTween().TweenProperty(mi.MaterialOverride, "albedo_color:a", 0f, life);
        return mi;
    }

    /// <summary>Quả cầu năng lượng (đạn thay thế).</summary>
    public static Node3D Orb(Color tint, float radius) => new MeshInstance3D
    {
        Mesh = new SphereMesh { Radius = radius, Height = radius * 2f },
        MaterialOverride = Glow(tint, 3f, 1f)
    };

    /// <summary>Vệt chém hình quạt nằm ngang.</summary>
    public static Node3D Slash(Color tint, float radius, float life)
    {
        var mi = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = radius * 0.7f, OuterRadius = radius, Rings = 16, RingSegments = 4 },
            MaterialOverride = Glow(tint, 3f, 0.9f),
            Scale = new Vector3(1f, 0.04f, 1f)
        };
        mi.Ready += () => mi.CreateTween().TweenProperty(mi.MaterialOverride, "albedo_color:a", 0f, life);
        return mi;
    }

    public static OmniLight3D Light(Color tint, float energy, float range, float life)
    {
        var l = new OmniLight3D { LightColor = tint, LightEnergy = energy, OmniRange = range, ShadowEnabled = false };
        l.Ready += () => l.CreateTween().TweenProperty(l, "light_energy", 0f, life);
        return l;
    }
}
