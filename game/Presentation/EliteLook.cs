using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Dáng vẻ quái Tinh Anh: map gốc chỉ có tên xanh lam + hiệu ứng hào quang Endurance Aura (model gốc của WC3, không có trong
/// dữ liệu map nên không chuyển được). Ở đây bù bằng: vòng hào quang xanh lam xoay dưới chân, viền sáng xanh quanh model,
/// ánh sáng xanh nhẹ, tên xanh lam và khung thanh máu xanh. Tất cả là nút con của actor nên tự mất khi actor bị xóa.
/// </summary>
public static class EliteLook
{
    public const string AuraNodeName = "EliteAura";
    /// <summary>Màu chủ đạo: xanh lam của map gốc (|cff0078d7), nâng sáng để đọc được trên nền tối.</summary>
    public static readonly Color NameColor = new(0.30f, 0.66f, 1.00f);
    public static readonly Color GlowColor = new(0.16f, 0.52f, 1.00f);

    private static Shader? _groundShader, _rimShader;
    private static ShaderMaterial? _rimMaterial;

    private const string GroundShaderCode = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
uniform vec4 tint : source_color = vec4(0.16, 0.52, 1.0, 1.0);
uniform float intensity = 1.8;
void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    float a = atan(p.y, p.x);
    float t = TIME;
    float pulse = 0.8 + 0.2 * sin(t * 3.0);
    float outer = smoothstep(0.055, 0.0, abs(r - 0.88));
    float inner = smoothstep(0.03, 0.0, abs(r - 0.60)) * 0.8;
    float dash = step(0.45, fract(a * 12.0 / 6.2831853 + t * 0.35)) * smoothstep(0.045, 0.0, abs(r - 0.74));
    float rays = pow(max(0.0, cos(a * 6.0 - t * 1.4)), 10.0) * smoothstep(0.88, 0.35, r) * smoothstep(0.15, 0.4, r) * 0.45;
    float fill = smoothstep(1.0, 0.0, r) * 0.22;
    float v = (outer * pulse + inner + dash * 0.9 + rays + fill) * step(r, 1.0);
    ALBEDO = tint.rgb * intensity;
    ALPHA = clamp(v, 0.0, 1.0);
}";

    private const string RimShaderCode = @"
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;
uniform vec4 rim_color : source_color = vec4(0.2, 0.58, 1.0, 1.0);
uniform float rim_power = 2.4;
uniform float strength = 1.5;
void fragment() {
    float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), rim_power);
    float pulse = 0.75 + 0.25 * sin(TIME * 2.5);
    ALBEDO = rim_color.rgb * strength * pulse;
    ALPHA = clamp(f, 0.0, 1.0);
}";

    /// <summary>Vòng hào quang dưới chân + ánh sáng xanh. radius tính bằng mét.</summary>
    public static Node3D CreateAura(float radius)
    {
        _groundShader ??= new Shader { Code = GroundShaderCode };
        var root = new Node3D { Name = AuraNodeName };
        var mat = new ShaderMaterial { Shader = _groundShader };
        mat.SetShaderParameter("tint", GlowColor);
        root.AddChild(new MeshInstance3D
        {
            Name = "Ground",
            Mesh = new PlaneMesh { Size = new Vector2(radius * 2f, radius * 2f) },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0, 0.07f, 0)
        });
        root.AddChild(new OmniLight3D
        {
            Name = "Glow",
            LightColor = GlowColor,
            LightEnergy = 1.4f,
            OmniRange = radius * 2.2f,
            ShadowEnabled = false,
            Position = new Vector3(0, 1.0f, 0)
        });
        return root;
    }

    /// <summary>Phủ viền sáng xanh (Fresnel) lên mọi mesh của model, kể cả mesh có khung xương.</summary>
    public static void ApplyRim(Node model)
    {
        _rimShader ??= new Shader { Code = RimShaderCode };
        _rimMaterial ??= new ShaderMaterial { Shader = _rimShader };
        ApplyRimRecursive(model, _rimMaterial);
    }

    private static void ApplyRimRecursive(Node n, Material mat)
    {
        if (n is MeshInstance3D mi && mi.MaterialOverlay == null) mi.MaterialOverlay = mat;
        foreach (Node c in n.GetChildren()) ApplyRimRecursive(c, mat);
    }
}
