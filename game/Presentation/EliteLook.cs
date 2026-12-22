using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Quái Tinh Anh có viền sáng, ánh sáng, tên và khung thanh máu xanh lam.
/// </summary>
public static class EliteLook
{
    public const string AuraNodeName = "EliteAura";
    /// <summary>Màu chủ đạo: xanh lam của map gốc (|cff0078d7), nâng sáng để đọc được trên nền tối.</summary>
    public static readonly Color NameColor = new(0.30f, 0.66f, 1.00f);
    public static readonly Color GlowColor = new(0.16f, 0.52f, 1.00f);

    private static Shader? _rimShader;
    private static ShaderMaterial? _rimMaterial;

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

    public static OmniLight3D CreateAura(float radius) => new()
    {
        Name = AuraNodeName,
        LightColor = GlowColor,
        LightEnergy = 1.4f,
        OmniRange = radius * 2.2f,
        ShadowEnabled = false,
        Position = new Vector3(0, 1.0f, 0)
    };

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
