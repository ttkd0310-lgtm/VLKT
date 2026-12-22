namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Shader cho tiếng đàn hoá nước (Nga My Tục Gia): lưỡi nước và sóng vỡ.
/// Cách tô mặt nước (nếp gấp nhiễu, gân sáng, bọt ở mép, loé theo pháp tuyến) chuyển từ tidalCrest.js, lưỡi liềm từ crescentWave.js
/// của Eteru-ThreeJS-VFX, SunneV (Apache-2.0); màu và hình viết lại cho Godot.
/// </summary>
public static class StringShaders
{
    /// <summary>Mặt nước dùng chung: st = toạ độ dòng chảy, crest = -1..1 (đáy..đỉnh sóng), trả màu + độ đục trước khi cắt mép.</summary>
    private const string WaterLook = @"
uniform vec3 deep : source_color = vec3(0.10, 0.27, 0.33);
uniform vec3 mid : source_color = vec3(0.42, 0.66, 0.70);
uniform vec3 high : source_color = vec3(0.93, 0.98, 0.96);
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 eye;
" + ElementShaders.Noise + @"
vec4 water(vec2 st, float crest, vec3 n, float bias){
  vec3 v = normalize(-eye);
  if (dot(n, v) < 0.0) n = -n;
  float folds = fbm(st);
  float grain = fbm(st * vec2(3.4, 5.1) + folds * 3.0);
  float veins = pow(clamp(1.0 - 7.0 * abs(folds - grain), 0.0, 1.0), 2.0);
  float foam = smoothstep(0.70, 1.02, crest + 0.8 * (grain - 0.5) + bias);
  float fres = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 2.1);
  vec3 bent = normalize(n + 0.5 * vec3(grain - 0.5, folds - 0.5, veins * 0.3));
  vec3 sun = normalize(mat3(VIEW_MATRIX_COPY) * vec3(0.35, 0.8, 0.45));
  float glint = pow(clamp(dot(bent, normalize(v + sun)), 0.0, 1.0), 40.0);
  float thin = clamp(0.3 + crest * 0.2 + 0.35 * folds + 0.3 * veins + 0.35 * fres, 0.0, 1.0);
  vec3 col = mix(deep, mid, thin);
  col = mix(col, high, clamp(0.85 * foam + 0.4 * fres + 0.3 * veins, 0.0, 1.0)) + high * glint * 0.9;
  return vec4(col, clamp(0.42 + 0.35 * fres + 0.45 * foam + 0.3 * veins + glint, 0.0, 1.0));
}
";
    private static string Water => WaterLook.Replace("mat3(VIEW_MATRIX_COPY)", "sun_basis").Replace("vec4 water(", "varying mat3 sun_basis;\nvec4 water(");

    private const string Head = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
";

    /// <summary>
    /// Lưỡi nước mỏng (lưới <see cref="StringMeshes.Blade"/>): mép trước sắc và sáng, lưng trong veo có gân, đuôi rách thành ngón.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã tan (0..1).
    /// </summary>
    public static readonly string Blade = Head + Water + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  sun_basis = mat3(VIEW_MATRIX);
  VERTEX.y += (noise(vec2(UV.x * 7.0 + inst.r * 31.0, UV.y * 2.0 + clock * 3.0)) - 0.5) * 0.35 * (1.0 - UV.y);
  eye = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment(){
  vec3 n = normalize(cross(dFdx(eye), dFdy(eye)));
  float s = UV.x, front = UV.y, horn = sin(clamp(s, 0.0, 1.0) * 3.14159), seed = inst.r * 37.0;
  // Dòng nước chảy từ mép trước ra sau, kéo sợi theo hướng bay.
  vec2 st = vec2(s * 11.0 + seed, front * 1.5 + clock * 5.0);
  float razor = smoothstep(0.90, 0.985, front);
  vec4 c = water(st, mix(-0.5, 0.45, front), n, razor * 0.8);
  float strand = fbm(vec2(s * 21.0 + seed, front * 1.1 + clock * 3.4));
  float tail = smoothstep(0.0, 0.2, front * 1.25 - 0.32 * (1.0 - horn) + (strand - 0.55) * 1.15);
  float gone = inst.b * 1.35;
  float torn = smoothstep(gone - 0.2, gone, fbm(vec2(s * 9.0 + seed, front * 4.0)) + 0.15 + front * 0.1);
  float a = c.a * tail * mix(1.0, torn, step(0.001, inst.b)) * smoothstep(0.0, 0.06, horn);
  a = max(a, razor * smoothstep(0.0, 0.12, horn) * torn);
  a *= inst.g;
  if (a <= 0.004) discard;
  ALBEDO = mix(c.rgb, high * 1.25, razor);
  ALPHA = clamp(a, 0.0, 1.0);
}";

    /// <summary>
    /// Đoạn sóng cuộn thấp (lưới <see cref="StringMeshes.Breaker"/>, +X = hướng lan). INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã vỡ (0..1),
    /// a = độ cong để đoạn sóng ôm theo vòng tròn.
    /// </summary>
    public static readonly string Breaker = Head + Water + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  sun_basis = mat3(VIEW_MATRIX);
  float n = noise(vec2(UV.x * 3.0 + inst.r * 41.0, clock * 1.6));
  VERTEX.y *= 0.65 + 0.6 * n;
  VERTEX.x += (n - 0.5) * 0.35 * UV.y - inst.a * VERTEX.z * VERTEX.z;
  eye = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment(){
  vec3 n = normalize(NORMAL);
  float v = UV.y, seed = inst.r * 29.0, horn = sin(UV.x * 3.14159);
  vec4 c = water(vec2(UV.x * 5.0 + seed, v * 2.2 - clock * 2.6), v * 1.1 - 0.35, n, 0.12);
  float lip = fbm(vec2(UV.x * 13.0 + seed, v * 3.0 - clock * 2.0));
  float edge = smoothstep(0.0, 0.6, horn - 0.12 + (lip - 0.5) * 0.8) * smoothstep(0.0, 0.25, v) * (1.0 - smoothstep(0.70, 0.98, v + (lip - 0.5) * 0.6));
  float torn = smoothstep(inst.b * 1.3 - 0.2, inst.b * 1.3, lip + 0.12);
  float a = c.a * edge * mix(1.0, torn, step(0.001, inst.b)) * inst.g;
  if (a <= 0.004) discard;
  ALBEDO = c.rgb; ALPHA = clamp(a, 0.0, 0.95);
}";
}
