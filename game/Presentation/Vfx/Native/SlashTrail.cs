using System;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Màu vệt chém: đuôi tối, thân, mép sắc; Solid = độ đặc của thân (0 = khí mỏng, 1 = lưỡi đặc); Edge = độ rõ của mép sắc (0 = lửa, không có mép).</summary>
public sealed record SlashLook(Color Shadow, Color Mid, Color High, float Solid = 0.4f, float Edge = 1f)
{
    public static readonly SlashLook Steel = new(new("39444c"), new("a9b9c2"), new("ffffff"), 0.35f);
    public static readonly SlashLook Amber = new(new("2e1508"), new("8a5528"), new("f3dcb4"), 0.35f);
    public static readonly SlashLook Bone = new(new("3d3427"), new("a8987a"), new("f6ecd4"), 0.5f);
    public static readonly SlashLook Venom = new(new("161b0a"), new("3d4519"), new("858552"), 0.75f, 0.7f);
    public static readonly SlashLook Reaper = new(new("030304"), new("120607"), new("a32214"), 1f);
    public static readonly SlashLook Ghost = new(new("0a1114"), new("5f7d79"), new("eef7f1"), 0.45f);
    public static readonly SlashLook Ember = new(new("6a1c06"), new("e8691e"), new("ffc878"), 0f, 0f);
}

/// <summary>
/// Vệt chém bám theo quỹ đạo vũ khí: dải cong lộ dần từ đuôi tới mũi, bề rộng luôn xoay về máy quay nên nhìn góc nào cũng đủ bản,
/// mép ngoài sắc, thân có rãnh tối và sợi chạy dọc, tan rách từ đuôi. Cách nở theo tiếp tuyến 3D, rãnh và sợi phản chiếu chuyển từ
/// bladeShaders.js và ribbonSlash.js của Eteru-ThreeJS-VFX, SunneV (Apache-2.0).
/// </summary>
public static class SlashTrail
{
    /// <summary>
    /// Vẽ trên <see cref="SongMeshes.Arc"/> (UV.x dọc cung, UV.y từ mép trong ra mép sắc). Cột X/Z = bán kính, độ dài cột Y = bản rộng (mét).
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = 0..1 phần đã quét rồi 1..2 phần đã tan, a = góc cung (rad).
    /// </summary>
    public const string Shader = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled, skip_vertex_transform;
uniform vec3 shadow : source_color = vec3(0.2);
uniform vec3 mid : source_color = vec3(0.6);
uniform vec3 high : source_color = vec3(1.0);
uniform float solid = 0.4;
uniform float edge = 1.0;
uniform float clock = 0.0;
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  float head = clamp(inst.b, 0.0, 1.0), gone = clamp(inst.b - 1.0, 0.0, 1.0);
  float a = (UV.x * head - 0.5) * inst.a;
  vec3 at = (MODEL_MATRIX * vec4(cos(a), 0.0, sin(a), 1.0)).xyz;
  vec3 along = normalize(mat3(MODEL_MATRIX) * vec3(-sin(a), 0.0, cos(a)));
  vec3 face = MODEL_MATRIX[1].xyz;
  // Phía mép sắc chọn một lần cho cả dải, nên dải không bị xoắn ở chỗ tiếp tuyến đổi chiều so với máy quay.
  float outer = dot(face, CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz) < 0.0 ? -1.0 : 1.0;
  vec3 side = cross(normalize(CAMERA_POSITION_WORLD - at), along);
  side *= outer / max(0.05, length(side));
  float taper = smoothstep(0.0, 0.6, UV.x) * sqrt(max(0.0, 1.0 - pow(clamp((UV.x - 0.78) / 0.22, 0.0, 1.0), 2.0)));
  at += side * (UV.y - 0.8) * length(face) * taper * (1.0 - 0.4 * gone);
  VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
  NORMAL = vec3(0.0, 0.0, 1.0);
}
void fragment(){
  float u = UV.x, v = UV.y, seed = inst.r * 41.0, gone = clamp(inst.b - 1.0, 0.0, 1.0);
  float n = fbm(vec2(u * 7.0 - clock * 2.6 + seed, v * 3.0 + seed));
  float fibre = fbm(vec2(u * 3.2 - clock * 1.4 + seed, v * 15.0 + seed * 1.3));
  float bent = v + 0.10 * (n - 0.5);
  float razor = smoothstep(mix(0.80, 0.89, solid), mix(0.90, 0.95, solid), bent) * smoothstep(0.12, 0.65, u) * edge;
  float torn = smoothstep(0.36, 0.72, fibre + 0.42 * v + 0.22 * u - 0.12);
  float a = max(torn * (0.62 + 0.38 * solid), smoothstep(0.30, 0.75, bent) * mix(0.35, 0.95, solid));
  a = max(a, razor) * smoothstep(0.0, 0.22, v) * (1.0 - smoothstep(0.97, 1.0, v)) * smoothstep(0.0, 0.30, u);
  // Không có mép thì rìa ngoài rách thành lưỡi lửa.
  a *= mix(smoothstep(0.0, 0.45, 1.0 - v + (fibre + n - 1.0) * 0.9), 1.0, edge);
  a *= smoothstep(gone * 1.5 - 0.3, gone * 1.5, n * 0.75 + 0.2 * v + 0.35 * u);
  a *= inst.g;
  if (a <= 0.004) discard;
  float heat = v * 0.72 + (fibre - 0.5) * 0.7 + 0.12 * u;
  vec3 col = heat < 0.5 ? mix(shadow, mid, heat * 2.0) : mix(mid, high, clamp((heat * 2.0 - 1.0) * (1.0 - 0.9 * solid), 0.0, 1.0));
  // Rãnh tối tách thân khỏi mép, vệt loé chạy dọc lưỡi.
  col *= 1.0 - 0.45 * exp(-abs(bent - 0.70) * 24.0);
  float glint = pow(max(0.0, sin(u * 6.0 - clock * 9.0 + seed)), 5.0);
  ALBEDO = mix(col, high * (1.05 + 0.45 * glint), razor * 0.92);
  ALPHA = clamp(a, 0.0, 1.0);
}";

    public static void Paint(SolidBatch batch, SlashLook look)
    {
        batch.Material.SetShaderParameter("shadow", look.Shadow);
        batch.Material.SetShaderParameter("mid", look.Mid);
        batch.Material.SetShaderParameter("high", look.High);
        batch.Material.SetShaderParameter("solid", look.Solid);
        batch.Material.SetShaderParameter("edge", look.Edge);
    }

    /// <summary>
    /// Một vệt chém quanh centre: giữa cung nằm ở hướng mid, vũ khí đi về phía toward (hai hướng vuông góc nhau).
    /// swept = 0..1 phần đã quét, gone = 0..1 phần đã tan.
    /// </summary>
    public static void Emit(SolidBatch batch, Vector3 centre, Vector3 mid, Vector3 toward, float span, float radius, float width, float swept, float gone, float opacity, float seed)
    {
        if (opacity < 0.01f || swept <= 0.01f || gone >= 1) return;
        var x = mid.Normalized();
        var y = toward.Cross(x).Normalized();
        batch.Emit(new Transform3D(new Basis(x * radius, y * width, x.Cross(y) * radius), centre), new Color(seed, opacity, Math.Min(1, swept) + gone, span));
    }

    /// <summary>Vệt chém có mũi dừng đúng ở end: end nằm trên cung bán kính radius, lúc chạm vũ khí đang đi theo hướng arrive.</summary>
    public static void EmitInto(SolidBatch batch, Vector3 end, Vector3 outward, Vector3 arrive, float span, float radius, float width, float swept, float gone, float opacity, float seed)
    {
        var o = outward.Normalized();
        var axis = o.Cross(arrive).Normalized();
        float half = -span / 2;
        Emit(batch, end - o * radius, o.Rotated(axis, half), arrive.Normalized().Rotated(axis, half), span, radius, width, swept, gone, opacity, seed);
    }
}