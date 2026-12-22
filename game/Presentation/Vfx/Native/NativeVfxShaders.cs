using System.Collections.Generic;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Shader của bộ VFX dựng thẳng trong Godot. Toán ánh sáng chuyển từ Eteru-ThreeJS-VFX (Apache-2.0):
/// combat/lightning.js (dischargeMesh), combat/surfaces.js (seal, sparks), combat/explosion.js (wave).
/// Màu nhân <c>intensity</c> để vượt ngưỡng glow HDR 1.25 của môi trường game.
/// </summary>
public static class NativeVfxShaders
{
    /// <summary>
    /// Thân sét: đường tâm ở không gian thế giới, mặt cắt nở ngang trong không gian mắt, vuông góc với tiếp tuyến chiếu
    /// (luôn quay mặt về camera, không cần billboard). UV.x = ±1 mặt cắt, UV.y = bán kính; UV2 = (gain, surge); NORMAL = tiếp tuyến.
    /// </summary>
    public const string Discharge = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color;
uniform vec3 edge : source_color;
uniform vec3 core : source_color;
uniform float intensity = 2.2;
varying vec3 bolt;
void vertex(){
  vec4 eye = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
  vec3 axis = mat3(MODELVIEW_MATRIX) * NORMAL;
  float scale = length(MODELVIEW_MATRIX[0].xyz);
  vec2 tangent = axis.xy - eye.xy * axis.z / min(-0.0001, eye.z);
  vec2 lateral = normalize(vec2(-tangent.y, tangent.x) + vec2(0.00001));
  eye.xy += lateral * UV.x * UV.y * scale;
  POSITION = PROJECTION_MATRIX * eye;
  bolt = vec3(UV.x, UV2);
}
void fragment(){
  float x = abs(bolt.x);
  float aa = clamp(0.51 * fwidth(bolt.x), 0.008, 0.49);
  float hot = 1.0 - smoothstep(0.028, 0.081 + aa, x);
  float skin = exp(-x * 10.4);
  float halo = exp(-x * 3.65) * (1.0 - smoothstep(0.56, 1.0, x));
  float surge = bolt.z;
  vec3 rgb = body * (0.86 + 0.25 * surge) + edge * skin * 1.35 + core * hot * (1.9 + surge);
  float light = hot + skin * 0.63 + halo * (0.48 + 0.38 * surge);
  ALBEDO = rgb * intensity;
  ALPHA = clamp(light * bolt.y, 0.0, 1.0);
}";

    /// <summary>Tia lửa: bát diện kéo dài theo hướng bay, màu từng hạt (đã nhân năng lượng) trong INSTANCE_CUSTOM.</summary>
    public const string Spark = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float intensity = 1.6;
varying vec4 tint;
void vertex(){ tint = INSTANCE_CUSTOM; }
void fragment(){ ALBEDO = tint.rgb * tint.a * intensity; ALPHA = 1.0; }";

    /// <summary>
    /// Ấn chú dưới đất (seal của Eteru): lục giác + vòng khía, quay theo <c>stamp</c>.
    /// flavor 0 = ấn lục giác đầy đủ, 1 = vòng đôi gọn (mốc ngắm), 2 = lưới tổ ong có sóng loang.
    /// </summary>
    public const string Seal = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color;
uniform vec3 edge : source_color;
uniform vec3 core : source_color;
uniform float gain = 1.0;
uniform float stamp = 0.0;
uniform float flavor = 0.0;
uniform float intensity = 1.8;
float ridge(float x, float k){ return exp(-abs(x) * k); }
void fragment(){
  vec2 v = (UV - 0.5) * 2.0;
  float d = length(v);
  if (d > 1.0) discard;
  float a = atan(v.y, v.x) + stamp;
  float s = 6.2831853 / 6.0;
  float hex = cos(floor(0.5 + a / s) * s - a) * d;
  float notches = step(0.73, cos(a * 42.0)) * smoothstep(0.72, 0.74, d) * (1.0 - smoothstep(0.85, 0.87, d));
  float inner = ridge(d - 0.53, 98.0) * 0.65 + ridge(hex - 0.51, 92.0) * 0.83;
  float outer = ridge(d - 0.92, 120.0) + ridge(d - 0.89, 105.0) * 0.52 + notches * 0.67;
  float flare = ridge(d - 0.9, 14.0) * 0.28 + ridge(hex - 0.52, 10.0) * 0.24;
  if (flavor > 0.5 && flavor < 1.5) {
    inner = 0.0; outer = ridge(d - 0.86, 76.0) + 0.47 * ridge(d - 0.68, 48.0);
    flare = 0.32 * ridge(d - 0.87, 12.0);
  }
  if (flavor > 1.5) {
    vec2 cell = v * 4.0;
    vec2 r = vec2(1.0, 1.732);
    vec2 x = mod(cell, r) - r * 0.5, y = mod(cell + r * 0.5, r) - r * 0.5;
    vec2 h = abs(dot(x, x) < dot(y, y) ? x : y);
    float dist = max(h.x, dot(h, vec2(0.5, 0.866)));
    inner = ridge(dist - 0.5, 57.0) * 0.36;
    float wave = fract(stamp * 1.65);
    flare = 0.22 + 0.22 * ridge(d - wave, 20.0);
    outer += ridge(d - 0.96, 75.0);
  }
  float light = inner + outer;
  vec3 col = mix(body, edge, clamp(light, 0.0, 1.0)) + core * pow(min(1.0, light), 3.0) * 0.8;
  ALBEDO = col * intensity;
  ALPHA = clamp(light + flare, 0.0, 1.0) * gain;
}";

    /// <summary>Sóng xung kích phẳng (wave của Eteru, explosion.js): mép trắng mảnh + dải nhiễu fbm + nan hoa toả ra.</summary>
    public const string Wave = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color;
uniform vec3 edge : source_color;
uniform vec3 core : source_color;
uniform float age = 0.0;
uniform float seed = 0.0;
uniform float gain = 1.0;
uniform float nova = 0.0;
uniform float tilted = 0.0;
uniform float intensity = 1.8;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){
  vec2 i = floor(p), f = fract(p);
  vec2 u = f * f * (3.0 - 2.0 * f);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float fbm(vec2 p){ float v = 0.0, a = 0.5; for (int i = 0; i < 3; i++){ v += a * noise(p); p *= 2.03; a *= 0.5; } return v; }
void fragment(){
  vec2 plane = (UV - 0.5) * 2.4;
  float r = length(plane);
  if (r > 1.17) discard;
  vec2 dir = plane / max(0.001, r);
  float f = fbm(plane * 7.0 - dir * age * 6.0 + seed);
  float rush = fbm(dir * 22.0 + r * 5.0 + age);
  float wave = exp(-abs(r - 1.0) * 83.0);
  float inner = exp(-abs(r - 0.82 - 0.076 * f) * 112.0);
  float flame = exp(-abs(r - 0.71 - 0.29 * f) * 12.0) * rush;
  float spokes = pow(rush, 4.0) * smoothstep(0.31, 0.77, r) * (1.0 - smoothstep(0.83, 1.12, r));
  float power = wave * (0.75 + f) + inner * 0.43 + flame * 0.87 + spokes * (1.0 + nova * 1.56);
  vec3 col = mix(body, edge, clamp(f + 0.47 * tilted, 0.0, 1.0)) + core * (wave + inner * 0.69 + spokes * 2.0);
  ALBEDO = col * intensity;
  ALPHA = gain * min(1.0, power);
}";

    /// <summary>
    /// Quả cầu năng lượng: lõi Fresnel + gân điện chạy trên bề mặt (nhiễu 3D theo thời gian riêng <c>clock</c>).
    /// Dùng cho cầu sét (đạn) và khối tụ lực khi gồng.
    /// </summary>
    public const string Orb = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color;
uniform vec3 edge : source_color;
uniform vec3 core : source_color;
uniform float gain = 1.0;
uniform float clock = 0.0;
uniform float intensity = 2.0;
varying vec3 local;
void vertex(){ local = VERTEX; }
void fragment(){
  float rim = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
  vec3 q = normalize(local) * 3.1 + vec3(0.0, clock * 1.7, clock * 0.6);
  q += sin(q.zxy * 1.9 + clock * 3.0) * 0.55;
  float veins = exp(-abs(dot(sin(q * 2.2), cos(q.yzx * 1.7))) * 9.0);
  float centre = pow(1.0 - rim, 3.0);
  vec3 col = body * (0.35 + rim) + edge * pow(rim, 2.2) * 1.6 + core * (centre * 1.4 + veins * 1.2);
  ALBEDO = col * intensity;
  ALPHA = clamp((0.18 + rim * 0.9 + veins * 0.7 + centre * 0.6) * gain, 0.0, 1.0);
}";

    /// <summary>
    /// Dải gió xoắn: UV.x chạy dọc dải, UV.y ngang; nhiễu trôi theo <c>clock</c> và mép mềm hai bên.
    /// <c>reveal</c> cắt đầu dải (dải mọc ra), <c>gain</c> làm mờ.
    /// </summary>
    public const string Ribbon = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color;
uniform vec3 edge : source_color;
uniform float gain = 1.0;
uniform float clock = 0.0;
uniform float reveal = 1.0;
uniform float intensity = 1.5;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){
  vec2 i = floor(p), f = fract(p);
  vec2 u = f * f * (3.0 - 2.0 * f);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
void fragment(){
  float along = UV.x, across = abs(UV.y - 0.5) * 2.0;
  if (along > reveal) discard;
  float streak = noise(vec2(along * 9.0 - clock * 3.4, UV.y * 3.0)) * 0.65 + noise(vec2(along * 23.0 - clock * 6.1, UV.y * 7.0)) * 0.35;
  float soft = (1.0 - smoothstep(0.35, 1.0, across)) * smoothstep(0.0, 0.12, along) * (1.0 - smoothstep(reveal - 0.18, reveal, along));
  float line = exp(-across * 6.0);
  vec3 col = mix(body, edge, line);
  ALBEDO = col * intensity;
  ALPHA = clamp(soft * (0.25 + streak * 0.9) * gain, 0.0, 1.0);
}";

    /// <summary>Đốm loé (endpoint flare của arcLightning.js): billboard với lõi Gauss exp(-r²·5.5).</summary>
    public const string Flare = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 core : source_color;
uniform vec3 edge : source_color;
uniform float gain = 1.0;
uniform float intensity = 2.4;
void vertex(){
  MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
  MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0, 0, 0), vec4(0, length(MODEL_MATRIX[1].xyz), 0, 0), vec4(0, 0, length(MODEL_MATRIX[2].xyz), 0), vec4(0, 0, 0, 1));
  // Kéo riêng độ sâu về phía camera nửa cỡ tấm, để mặt đất không cắt ngang đốm loé.
  vec4 eye = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
  vec4 clip = PROJECTION_MATRIX * eye;
  eye.z = min(-0.1, eye.z + length(MODEL_MATRIX[0].xyz) * 0.6);
  vec4 near = PROJECTION_MATRIX * eye;
  clip.z = near.z / near.w * clip.w;
  POSITION = clip;
}
void fragment(){
  vec2 v = (UV - 0.5) * 2.0;
  float r2 = dot(v, v);
  float glow = exp(-r2 * 5.5);
  float star = exp(-abs(v.x * v.y) * 60.0) * exp(-r2 * 1.5) * 0.6;
  ALBEDO = mix(edge, core, glow) * intensity;
  ALPHA = clamp((glow + star) * gain, 0.0, 1.0);
}";

    /// <summary>
    /// Một cụm mây giông (billow trong sky.js của Eteru), billboard trộn alpha: viền rách bằng fbm, đỉnh sáng đáy tối,
    /// <c>flash</c> thắp sáng lòng mây bằng màu sét khi tia giáng xuống.
    /// </summary>
    public const string Cloud = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 dark : source_color = vec3(0.03, 0.07, 0.14);
uniform vec3 mid : source_color = vec3(0.09, 0.14, 0.22);
uniform vec3 lit : source_color = vec3(0.26, 0.33, 0.46);
uniform vec3 glow : source_color;
uniform float gain = 1.0;
uniform float flash = 0.0;
uniform float seed = 0.0;
uniform float clock = 0.0;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p){
  vec2 i = floor(p), f = fract(p);
  vec2 u = f * f * (3.0 - 2.0 * f);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float fbm(vec2 p){ float v = 0.0, a = 0.5; for (int i = 0; i < 4; i++){ v += a * noise(p); p = p * 2.03 + 1.7; a *= 0.5; } return v; }
void vertex(){
  MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
  MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0, 0, 0), vec4(0, length(MODEL_MATRIX[1].xyz), 0, 0), vec4(0, 0, length(MODEL_MATRIX[2].xyz), 0), vec4(0, 0, 0, 1));
}
void fragment(){
  vec2 v = (UV - 0.5) * 2.0;
  float n = fbm(v * 2.2 + vec2(seed, seed * 0.37) + vec2(clock * 0.12, -clock * 0.07));
  float r = length(v * vec2(1.0, 1.25));
  float shape = (1.0 - smoothstep(0.3, 0.95, r + (n - 0.5) * 0.5)) * (1.0 - smoothstep(0.8, 1.0, max(abs(v.x), abs(v.y))));
  if (shape <= 0.002) discard;
  float top = clamp(0.5 - v.y * 0.45 + (n - 0.5) * 0.7, 0.0, 1.0);
  vec3 col = mix(dark, mid, top);
  col = mix(col, lit, pow(top, 3.0) * 0.6);
  col += glow * flash * (0.3 + n) * (1.0 - r * 0.7) * 0.7;
  ALBEDO = col;
  ALPHA = clamp(shape * gain * 0.9, 0.0, 1.0);
}";

    private static readonly Dictionary<string, Shader> Cache = new();

    public static Shader Get(string code)
    {
        if (!Cache.TryGetValue(code, out var s)) Cache[code] = s = new Shader { Code = code };
        return s;
    }

    /// <summary>Vật liệu mới (uniform riêng cho từng hiệu ứng) từ shader dùng chung.</summary>
    public static ShaderMaterial Material(string code, NativePalette p)
    {
        var m = new ShaderMaterial { Shader = Get(code), RenderPriority = 2 };
        m.SetShaderParameter("body", p.Body);
        m.SetShaderParameter("edge", p.Edge);
        m.SetShaderParameter("core", p.Core);
        return m;
    }
}

/// <summary>Bảng màu một hiệu ứng: thân, viền, lõi nóng, tia lửa, ánh đèn.</summary>
public sealed record NativePalette(Color Body, Color Edge, Color Core, Color Spark, Color Light)
{
    /// <summary>Lôi của Côn Lôn: lõi trắng, viền xanh lam nhạt, quầng xanh chàm pha chút tím; tia lửa trắng xanh.</summary>
    public static readonly NativePalette Thunder = new(
        new Color("3d4fd8"), new Color("9fd0ff"), new Color("ffffff"), new Color("d6ecff"), new Color("a9c6ff"));

    /// <summary>Phong: xanh ngọc nhạt, viền trắng.</summary>
    public static readonly NativePalette Wind = new(
        new Color("2f9fb8"), new Color("bdf6ff"), new Color("f4ffff"), new Color("d8fbff"), new Color("8fe8ff"));

    /// <summary>Đất/ấn: vàng đất #E9C46A cho ấn chú dưới chân.</summary>
    public static readonly NativePalette Earth = new(
        new Color("8a5a1c"), new Color("e9c46a"), new Color("fff1c4"), new Color("ffd98a"), new Color("e9c46a"));

    /// <summary>Hỏa: thân đỏ thẫm, viền cam, lõi vàng trắng, than hồng cam, đèn cam ấm.</summary>
    public static readonly NativePalette Fire = new(
        new Color("8c1c06"), new Color("ff6a14"), new Color("fff0c2"), new Color("ffa040"), new Color("ff7a2a"));

    /// <summary>Kim: vàng kim, viền vàng nhạt, lõi trắng ấm.</summary>
    public static readonly NativePalette Metal = new(
        new Color("8a6a12"), new Color("ffd75a"), new Color("fff8dc"), new Color("ffe58a"), new Color("ffd98a"));

    /// <summary>Thủy: xanh nước sâu, viền xanh ngọc, bọt trắng.</summary>
    public static readonly NativePalette Water = new(
        new Color("0a4f86"), new Color("4fc3f0"), new Color("eefbff"), new Color("b6ecff"), new Color("6fc8ff"));

    /// <summary>Mộc: xanh lá đậm, viền lá non, lõi vàng chanh nhạt.</summary>
    public static readonly NativePalette Wood = new(
        new Color("1f6b1c"), new Color("7fe04a"), new Color("f3ffd2"), new Color("c4ff7a"), new Color("9be86a"));

    /// <summary>Càn khôn (âm dương): chàm đậm và vàng trắng.</summary>
    public static readonly NativePalette Cosmos = new(
        new Color("2a2f8f"), new Color("9fb2ff"), new Color("fff8e6"), new Color("ffe2a0"), new Color("c8ccff"));

    /// <summary>
    /// Quang cầu ngũ hành (Kim, Thủy, Mộc, Hỏa, Thổ): lõi cùng tông với thân thay vì trắng, để năm quả bay cạnh nhau vẫn phân biệt được hệ.
    /// </summary>
    public static readonly NativePalette[] ElementOrbs =
    {
        Orb("d8b860", "fff0c0"), Orb("0a4fd0", "2f9bff"), Orb("127a12", "4fe03a"), Orb("b01004", "ff4210"), Orb("7a3c08", "d8821c"),
    };

    private static NativePalette Orb(string body, string edge)
    {
        var e = new Color(edge);
        return new NativePalette(new Color(body), e, e.Lerp(Colors.White, 0.3f), e, e);
    }

    /// <summary>Năm bảng màu theo thứ tự Kim, Thủy, Mộc, Hỏa, Thổ.</summary>
    public static readonly NativePalette[] FiveElements = { Metal, Water, Wood, Fire, Earth };
}