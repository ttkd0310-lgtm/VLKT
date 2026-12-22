namespace VLKT.Presentation.Vfx.Native;

/// <summary>Shader cho khúc đàn: khí kình, cánh hoa và lông vũ bay kèm, màng nước ôm người.</summary>
public static class SongShaders
{
    private const string Head = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, shadows_disabled, fog_disabled, ";

    /// <summary>
    /// Cánh hoa, lông vũ (lưới <see cref="SongMeshes"/>). INSTANCE_CUSTOM: r = seed, g = độ đục, b = độ sáng thêm.
    /// </summary>
    public const string Plume = Head + @"depth_draw_always;
uniform vec3 body : source_color = vec3(0.9);
uniform vec3 alt : source_color = vec3(0.8);
uniform vec3 tip : source_color = vec3(1.0);
uniform vec3 rim : source_color = vec3(1.0);
uniform float barbs = 0.0;
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 eye;
varying vec3 sun;
varying float tipped;
void vertex(){
  inst = INSTANCE_CUSTOM;
  tipped = COLOR.g;
  eye = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
  sun = normalize(mat3(VIEW_MATRIX) * vec3(0.35, 0.8, 0.45));
}
void fragment(){
  vec3 v = normalize(-eye), n = normalize(cross(dFdx(eye), dFdy(eye)));
  if (dot(n, v) < 0.0) n = -n;
  float lit = 0.60 + 0.45 * clamp(dot(n, sun) * 0.6 + 0.4, 0.0, 1.0);
  float edge = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 2.5);
  vec3 col = mix(mix(body, alt, fract(inst.r * 7.3)), tip, tipped);
  float k = abs(UV.x * 2.0 - 1.0);
  float vein = 1.0 - smoothstep(0.0, 0.10, k);
  col *= 1.0 - barbs * 0.16 * (0.5 + 0.5 * sin((UV.y * 60.0 - k * 9.0)));
  col = mix(col, rim, clamp(vein * 0.25 + edge * 0.55, 0.0, 1.0)) * lit + rim * inst.b * 0.5;
  if (inst.g <= 0.01) discard;
  ALBEDO = col; ALPHA = clamp(inst.g, 0.0, 1.0);
}";

    /// <summary>
    /// Khí kình: cung khí mép sắc sáng, thân là vệt nhiễu chảy lùi, đuôi tan dần (lưới <see cref="SongMeshes.Arc"/>).
    /// Tâm cung ở gốc, bán kính mép sắc = tỉ lệ X/Z, tỉ lệ Y = độ cao dựng lên. sweep = 0: hai sừng nhọn đều như lưỡi liềm, 1: đầu sáng đuôi mờ
    /// như vệt kiếm; stand = 1: dải dựng đứng thành tường khí. INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã tan, a = góc cung (rad, âm = quét ngược).
    /// Cách tô (lõi, mép sắc, sợi khói theo fbm) chuyển từ ribbonSlash.js và crescentWave.js của Eteru-ThreeJS-VFX, SunneV (Apache-2.0).
    /// </summary>
    public const string Qi = Head + @"depth_draw_never;
uniform vec3 shadow : source_color = vec3(0.16, 0.22, 0.32);
uniform vec3 mid : source_color = vec3(0.55, 0.68, 0.80);
uniform vec3 high : source_color = vec3(0.96, 0.98, 1.0);
uniform float wide = 0.4;
uniform float sweep = 0.0;
uniform float stand = 0.0;
uniform float clock = 0.0;
varying vec4 inst;
varying float taper;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  float u = UV.x, v = UV.y;
  float both = pow(max(0.0, sin(u * 3.14159)), 0.7);
  float trail = smoothstep(0.0, 0.62, u) * sqrt(max(0.0, 1.0 - pow(clamp((u - 0.62) / 0.38, 0.0, 1.0), 2.0)));
  taper = mix(both, trail, sweep);
  float a = (u - 0.5) * inst.a;
  float r = 1.0 - wide * taper * (1.0 - v) * mix(1.0, 0.45, stand);
  float ruffle = noise(vec2(u * 6.0 + inst.r * 31.0, clock * 2.2)) - 0.5;
  float y = mix((1.0 - v) * 0.6, v * (0.8 + 0.5 * ruffle), stand) * taper;
  VERTEX = vec3(cos(a) * r, y, sin(a) * r);
}
void fragment(){
  float u = UV.x, v = UV.y, seed = inst.r * 37.0;
  float n = fbm(vec2(u * 7.0 - clock * 3.2 + seed, v * 3.5 + seed));
  float strands = fbm(vec2(u * 3.5 - clock * 1.6 + seed, v * 13.0 + seed * 1.7));
  float core = smoothstep(0.30, 0.98, v);
  float razor = smoothstep(0.86, 0.975, v) * smoothstep(0.05, 0.6, taper);
  float wisp = smoothstep(0.42, 0.80, strands * 0.75 + n * 0.35 + v * 0.30);
  float a = (core * 0.42 + wisp * 0.55) * smoothstep(0.0, 0.3, v) * smoothstep(0.0, 0.35, taper);
  a = max(a, razor);
  a *= smoothstep(inst.b * 1.3 - 0.25, inst.b * 1.3, n + 0.12 + 0.12 * v);
  a *= inst.g;
  if (a <= 0.004) discard;
  float heat = v * 0.6 + n * 0.45;
  vec3 col = heat < 0.5 ? mix(shadow, mid, heat * 2.0) : mix(mid, high, clamp(heat * 2.0 - 1.0, 0.0, 1.0));
  ALBEDO = mix(col, high * 1.2, razor * 0.9);
  ALPHA = clamp(a, 0.0, 1.0);
}";

    /// <summary>
    /// Màng nước mỏng ôm sát người (lưới <see cref="GuMeshes.Shell"/>), giữa trong veo để vẫn thấy rõ người.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = tuổi gợn sóng (0..1, 1 = hết), a = góc bị đánh (rad).
    /// </summary>
    public const string Film = Head + @"depth_draw_never;
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 eye;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  VERTEX *= 1.0 + 0.07 * (noise(vec2(UV.x * 9.0, UV.y * 6.0 - clock * 1.3)) - 0.5);
  eye = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
  NORMAL = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}
void fragment(){
  vec3 n = normalize(NORMAL), v = normalize(-eye);
  if (dot(n, v) < 0.0) n = -n;
  float fres = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 2.4);
  float a = UV.x * 6.28318, folds = fbm(vec2(cos(a) * 1.6 + 5.0, sin(a) * 1.6 + UV.y * 3.0 + clock * 0.9));
  float vein = pow(clamp(1.0 - 9.0 * abs(folds - 0.5), 0.0, 1.0), 2.0);
  float away = length(vec2(abs(mod(a - inst.a + 3.14159, 6.28318) - 3.14159), (UV.y - 0.6) * 3.2));
  float ripple = (1.0 - inst.b) * (1.0 - smoothstep(0.0, 0.32, abs(away - inst.b * 2.4)));
  ALBEDO = mix(vec3(0.42, 0.66, 0.70), vec3(0.93, 0.98, 0.96), clamp(fres * 0.7 + vein * 0.6 + ripple, 0.0, 1.0));
  ALPHA = clamp((0.03 + 0.42 * fres + 0.20 * vein + 0.75 * ripple) * inst.g * smoothstep(0.0, 0.08, UV.y), 0.0, 0.85);
}";

    /// <summary>
    /// Vòm sóng âm (lưới <see cref="SongMeshes.Dome"/>): trong veo ở giữa, sáng ở chân và viền, gợn âm chạy từ đỉnh xuống.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã tan, a = phần đường đã đi.
    /// </summary>
    public const string Dome = Head + @"depth_draw_never;
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 eye;
varying vec3 obj;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  obj = VERTEX;
  eye = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
  NORMAL = normalize(MODEL_NORMAL_MATRIX * vec3(VERTEX));
}
void fragment(){
  vec3 n = normalize(NORMAL), v = normalize(-eye);
  float fres = pow(1.0 - abs(dot(n, v)), 4.5) * (1.0 - 0.8 * smoothstep(0.1, 0.5, UV.y));
  // Lấy nhiễu theo toạ độ vật nên không có đường nối quanh vòng.
  float warp = fbm(obj.xz * 2.6 + vec2(inst.r * 19.0, obj.y * 2.0));
  float grain = fbm(obj.xz * 7.0 + obj.y * 4.0 + inst.r * 7.0);
  float band = 0.5 + 0.5 * sin((UV.y + (warp - 0.5) * 0.10) * 105.0 + inst.a * 22.0);
  float ripple = smoothstep(0.80, 1.0, band) * smoothstep(0.38, 0.66, grain);
  float foot = pow(1.0 - UV.y, 5.0);
  float a = 0.30 * fres + ripple * (0.06 + 0.40 * foot + 0.30 * fres) * smoothstep(1.0, 0.55, UV.y) + 0.20 * foot * grain;
  a *= smoothstep(inst.b * 1.3 - 0.35, inst.b * 1.3, warp + 0.15);
  a *= inst.g * (1.0 - 0.4 * inst.b);
  if (a <= 0.004) discard;
  ALBEDO = mix(vec3(0.48, 0.68, 0.70), vec3(0.97, 0.99, 0.95), clamp(ripple + fres + foot * 0.4, 0.0, 1.0));
  ALPHA = clamp(a, 0.0, 0.8);
}";

    /// <summary>
    /// Hồn: ngọn khói trắng nhiều sợi vút khỏi thân người. Tấm luôn quay về camera, đứng thẳng.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục.
    /// </summary>
    public const string Soul = Head + @"depth_draw_never;
uniform float clock = 0.0;
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 c = MODEL_MATRIX[3].xyz;
  vec2 s = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz));
  POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(c + INV_VIEW_MATRIX[0].xyz * VERTEX.x * s.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y * s.y, 1.0);
}
void fragment(){
  vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y);
  float n = fbm(vec2(p.x * 1.6 + inst.r * 23.0, p.y * 2.4 - clock * 2.6));
  float strands = fbm(vec2((p.x + (n - 0.5) * 0.9) * 6.0 + inst.r * 11.0, p.y * 1.5 - clock * 1.8));
  p.x += (n - 0.5) * 1.1 * p.y;
  // Ngọn khói: phình ở ngực, vút nhọn lên trên, chân tan vào xác.
  float half_ = 0.62 * pow(max(0.0, sin(3.14159 * pow(clamp(p.y, 0.0, 1.0), 0.6))), 0.8);
  float shape = (1.0 - smoothstep(half_ * 0.2, half_ + 0.02, abs(p.x))) * smoothstep(0.0, 0.25, p.y);
  float edge = smoothstep(0.42, 0.72, strands);
  float a = shape * (0.12 + 0.95 * edge) * inst.g;
  if (a <= 0.004) discard;
  ALBEDO = mix(vec3(0.66, 0.82, 0.82), vec3(0.98, 1.0, 0.96), clamp(edge * 0.7 + n * 0.5, 0.0, 1.0));
  ALPHA = clamp(a, 0.0, 0.85);
}";
}
