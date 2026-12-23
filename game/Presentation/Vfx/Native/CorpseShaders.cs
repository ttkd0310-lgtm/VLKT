namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Shader của phái luyện thi: da xác sống, dịch độc trong khe đất, bóng hồn, lá bùa cháy.
/// Khe nứt theo cạnh ô Voronoi và cách cháy giấy từ mép dựa trên groundCrack.js và mist.js của Eteru-ThreeJS-VFX, SunneV (Apache-2.0); viết lại cho Godot.
/// </summary>
public static class CorpseShaders
{
    /// <summary>Da xác sống: giữ hoạ tiết gốc, rút bớt màu về xám lạnh, viền nhạt; rot = phần đã mục (tối và lủng dần).</summary>
    public static string Pale(bool prepass) => @"
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled" + (prepass ? ", depth_prepass_alpha" : "") + @";
uniform sampler2D skin : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 tone : source_color = vec4(1.0);
uniform float cut = 0.0;
uniform float pallor = 0.3;
uniform float rot = 0.0;
" + ElementShaders.Noise + @"
void fragment(){
  vec4 c = texture(skin, UV) * tone;
  if (c.a < cut) discard;
  float grey = dot(c.rgb, vec3(0.30, 0.59, 0.11));
  vec3 cold = grey * vec3(0.88, 0.98, 0.98) + vec3(0.004, 0.010, 0.010);
  vec3 col = mix(c.rgb, cold, pallor + 0.45 * rot);
  float holes = fbm(UV * 14.0);
  if (rot > 0.02 && holes < rot * 0.62 - 0.12) discard;
  col *= 1.0 - 0.55 * rot * smoothstep(rot + 0.25, rot - 0.1, holes);
  ALBEDO = col;
  ROUGHNESS = 0.9;
  float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
  EMISSION = vec3(0.24, 0.34, 0.32) * rim * 0.22 * (1.0 - rot);
" + (prepass ? "  ALPHA = c.a;\n" : "") + @"}";

    /// <summary>
    /// Khe đất chứa dịch độc: khe chạy theo cạnh ô Voronoi, thưa và lệch cỡ; trong khe là dịch sánh bắt sáng dâng theo level, quanh khe đất ẩm sẫm.
    /// UV.x = khoảng cách tới tâm / bán kính. open = phần khe đã mở, blood &gt; 0 thì khe sáng màu glow (lòng đất) thay vì dịch độc.
    /// </summary>
    public const string Fissure = @"
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx, shadows_disabled;
uniform vec3 damp : source_color = vec3(0.060, 0.058, 0.040);
uniform vec3 wall : source_color = vec3(0.016, 0.014, 0.010);
uniform vec3 fluid : source_color = vec3(0.20, 0.225, 0.075);
uniform vec3 sheen : source_color = vec3(0.60, 0.64, 0.34);
uniform vec3 glow : source_color = vec3(0.70, 0.04, 0.02);
uniform float cell = 1.05;
uniform float open = 1.0;
uniform float level = 1.0;
uniform float gain = 1.0;
uniform float blood = 0.0;
uniform float seed = 0.0;
uniform float clock = 0.0;
varying vec2 flat_at;
" + ElementShaders.Noise + @"
vec2 hash2(vec2 p){ return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }
float edge(vec2 p){
  vec2 n = floor(p), f = fract(p), mg = vec2(0.0), mr = vec2(0.0);
  float md = 8.0;
  for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
    vec2 g = vec2(float(i), float(j)), r = g + 0.12 + 0.76 * hash2(n + g) - f;
    float d = dot(r, r);
    if (d < md) { md = d; mr = r; mg = g; }
  }
  md = 8.0;
  for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) {
    vec2 g = mg + vec2(float(i), float(j)), r = g + 0.12 + 0.76 * hash2(n + g) - f;
    if (dot(mr - r, mr - r) > 0.00001) md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
  }
  return md;
}
void vertex(){ flat_at = VERTEX.xz; }
void fragment(){
  vec2 p = flat_at / cell + seed * 7.13;
  vec2 bend = vec2(noise(p * 2.3), noise(p * 2.3 + 17.0)) - 0.5;
  float r = UV.x, ragged = noise(p * 1.7 + 5.0);
  float d = edge(p + bend * 0.55);
  float thick = noise(p * 0.75 + 31.0);
  float fade = 1.0 - smoothstep(0.62, 0.98, r + (ragged - 0.5) * 0.30);
  float w = (0.012 + 0.13 * smoothstep(0.34, 0.72, thick)) * fade * open;
  float inside = 1.0 - smoothstep(w * 0.75, w, d);
  float pool = 1.0 - smoothstep(w * mix(0.15, 0.82, level), w * mix(0.3, 0.92, level), d);
  float grit = noise(flat_at * 13.0);
  float wet = (1.0 - smoothstep(w, w + 0.26, d)) * fade * (0.55 + 0.45 * grit);
  vec2 flow = p * 3.4 + vec2(clock * 0.16, -clock * 0.11);
  float h = fbm(flow), hx = fbm(flow + vec2(0.06, 0.0)), hy = fbm(flow + vec2(0.0, 0.06));
  float a = max(inside, wet * 0.72) * gain * smoothstep(0.0, 0.25, open);
  if (a <= 0.01) discard;
  vec3 deep = mix(wall, fluid * (0.55 + 0.9 * h), pool * (1.0 - blood));
  vec3 col = mix(damp * (0.7 + 0.6 * grit), deep, inside);
  ALBEDO = col;
  float slick = pool * inside * (1.0 - blood);
  ROUGHNESS = mix(0.82 - 0.35 * wet, 0.10, slick);
  SPECULAR = mix(0.25, 0.75, slick);
  NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4((h - hx) * 5.0, 0.0, (h - hy) * 5.0, 0.0)).xyz * slick);
  float veins = smoothstep(0.56, 0.72, h);
  EMISSION = sheen * slick * (0.02 + 0.13 * veins)
    + glow * blood * inside * (0.06 + 1.5 * pow(smoothstep(w, 0.0, d), 1.6) * smoothstep(0.35, 0.75, h));
  ALPHA = clamp(a, 0.0, 1.0);
}";

    /// <summary>
    /// Bóng hồn bay: tấm dài dọc trục +X của instance (x từ -1 ở đuôi tới 0 ở đầu), luôn xoay mặt về camera. Đầu có hốc mắt và miệng, thân là khói kéo đuôi.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã tan, a = độ há miệng.
    /// </summary>
    public const string Wraith = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;
uniform vec3 core : source_color = vec3(0.62, 0.71, 0.68);
uniform vec3 body : source_color = vec3(0.27, 0.36, 0.35);
uniform vec3 deep : source_color = vec3(0.05, 0.08, 0.08);
uniform float clock = 0.0;
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 at = MODEL_MATRIX[3].xyz, axis = MODEL_MATRIX[0].xyz;
  float wide = length(MODEL_MATRIX[1].xyz);
  vec3 eye = INV_VIEW_MATRIX[3].xyz;
  vec3 side = cross(normalize(axis), normalize(eye - at));
  side = length(side) > 0.05 ? normalize(side) : INV_VIEW_MATRIX[1].xyz;
  if (side.y < 0.0) side = -side;
  float sway = sin(clock * 5.0 + inst.r * 30.0 + UV.x * 4.5) * 0.16 * (1.0 - UV.x);
  POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(at + axis * VERTEX.x + side * (VERTEX.y + sway) * wide, 1.0);
}
void fragment(){
  float u = UV.x, v = UV.y * 2.0 - 1.0;
  float n = fbm(vec2(u * 3.2 + clock * 2.1 + inst.r * 19.0, v * 2.4 + inst.r * 7.0));
  float wisps = fbm(vec2(u * 2.0 + clock * 1.5 + inst.r * 11.0, v * 7.5));
  float skull = 1.0 - smoothstep(0.35, 1.0, length(vec2((u - 0.82) * 5.2, v * (1.75 + 1.1 * smoothstep(0.80, 0.68, u)))) + (n - 0.5) * 0.35);
  float w = 0.60 * smoothstep(0.0, 0.62, u) * (1.0 - 0.35 * smoothstep(0.62, 0.78, u));
  float trail = (1.0 - smoothstep(w * 0.35, w, abs(v))) * smoothstep(0.0, 0.22, u) * (1.0 - smoothstep(0.80, 0.94, u));
  trail *= smoothstep(0.30, 0.66, wisps * 0.7 + n * 0.45 + u * 0.12);
  float a = max(skull, trail * 0.85);
  // Hốc mắt xếch và miệng kéo dài, mờ dần vào khói: thoáng thấy mặt người chứ không thành hình vẽ.
  float brow = 1.0 - smoothstep(0.1, 1.0, length(vec2((u - 0.862 + abs(v) * 0.05) * 21.0, (abs(v) - 0.21) * 6.5)));
  float maw = 1.0 - smoothstep(0.0, 1.0, length(vec2((u - 0.745) * mix(20.0, 9.0, inst.a), v * 6.5)));
  a *= smoothstep(inst.b * 1.2 - 0.25, inst.b * 1.2, n + 0.1) * inst.g;
  if (a <= 0.01) discard;
  vec3 col = mix(body, core, clamp(skull * 0.6 + n * 0.55 - 0.25, 0.0, 1.0));
  col = mix(col, deep, clamp(max(brow * 0.75, maw * 0.6), 0.0, 1.0));
  ALBEDO = mix(deep, col, smoothstep(0.05, 0.45, a));
  ALPHA = clamp(a, 0.0, 0.92);
}";

    /// <summary>
    /// Lá bùa giấy vàng úa chữ son trên tấm phẳng 1×1 (UV.y = 0 ở đỉnh), cháy dần từ mép dưới lên.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã cháy (0..1), a = độ sáng của chữ.
    /// </summary>
    public const string Talisman = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, shadows_disabled, depth_draw_always, fog_disabled;
uniform vec3 paper : source_color = vec3(0.56, 0.44, 0.24);
uniform vec3 ink : source_color = vec3(0.50, 0.05, 0.03);
uniform vec3 ember : source_color = vec3(1.0, 0.45, 0.12);
varying vec4 inst;
" + ElementShaders.Noise + @"
float bar(vec2 p, vec2 a, vec2 b, float w){
  vec2 k = b - a, q = p - a;
  return 1.0 - smoothstep(w * 0.6, w, length(q - k * clamp(dot(q, k) / dot(k, k), 0.0, 1.0)));
}
void vertex(){
  inst = INSTANCE_CUSTOM;
  VERTEX.z += 0.12 * sin(UV.y * 3.1 + inst.r * 20.0) * (0.4 + UV.y);
}
void fragment(){
  vec2 p = vec2(UV.x - 0.5, UV.y);
  float glyph = bar(p, vec2(-0.26, 0.17), vec2(0.26, 0.15), 0.045);
  glyph = max(glyph, bar(p, vec2(0.0, 0.10), vec2(0.01, 0.42), 0.045));
  glyph = max(glyph, bar(p, vec2(-0.24, 0.29), vec2(0.23, 0.31), 0.035));
  glyph = max(glyph, bar(p, vec2(-0.20, 0.40), vec2(0.21, 0.42), 0.040));
  glyph = max(glyph, bar(p, vec2(-0.20, 0.40), vec2(-0.24, 0.60), 0.035));
  glyph = max(glyph, bar(p, vec2(0.21, 0.42), vec2(0.10, 0.62), 0.035));
  glyph = max(glyph, bar(p, vec2(0.10, 0.62), vec2(-0.16, 0.72), 0.035));
  glyph = max(glyph, bar(p, vec2(-0.16, 0.72), vec2(0.20, 0.86), 0.050));
  float frame = max(smoothstep(0.415, 0.43, abs(p.x)) - smoothstep(0.45, 0.465, abs(p.x)), 0.0);
  float fibre = fbm(UV * vec2(9.0, 22.0) + inst.r * 13.0);
  vec3 col = paper * (0.72 + 0.5 * fibre);
  col = mix(col, ink * (0.8 + inst.a * 1.1), max(glyph, frame * 0.8) * (0.75 + 0.3 * fibre));
  float burn = (1.0 - UV.y) * 0.75 + fbm(UV * 5.0 + inst.r * 31.0) * 0.45 - inst.b * 1.35;
  if (burn < 0.0 || inst.g <= 0.01) discard;
  float hot = 1.0 - smoothstep(0.0, 0.07, burn);
  float char_ring = 1.0 - smoothstep(0.03, 0.17, burn);
  hot *= step(0.001, inst.b); char_ring *= step(0.001, inst.b);
  ALBEDO = mix(col, vec3(0.03, 0.02, 0.015), char_ring) + ember * hot * 2.2;
  ALPHA = clamp(inst.g, 0.0, 1.0);
}";

    /// <summary>
    /// Lửa ma: giọt khí lạnh trôi chậm, thân lục lam nửa trong, lõi nhạt, mép sẫm nên vẫn rõ trên nền sáng; ngọn dài lượn chứ không rách như lửa thường.
    /// Cùng cách đặt và INSTANCE_CUSTOM với <see cref="ElementShaders.Flame"/>.
    /// </summary>
    public const string Wisp = @"
shader_type spatial;
render_mode blend_premul_alpha, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 core : source_color = vec3(0.90, 1.0, 0.95);
uniform vec3 body : source_color = vec3(0.25, 0.62, 0.57);
uniform vec3 tip : source_color = vec3(0.05, 0.22, 0.26);
uniform float intensity = 1.5;
uniform float clock = 0.0;
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 c = MODEL_MATRIX[3].xyz;
  vec3 right = normalize(INV_VIEW_MATRIX[0].xyz);
  vec3 up = normalize(mix(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[1].xyz, 0.55));
  float sx = length(MODEL_MATRIX[0].xyz), sy = length(MODEL_MATRIX[1].xyz);
  POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(c + right * VERTEX.x * sx * 1.7 + up * (VERTEX.y + 0.5) * sy, 1.0);
}
void fragment(){
  float h = 1.0 - UV.y, seed = inst.r * 17.0;
  float x = (UV.x - 0.5) * 2.0 + (sin(h * 4.5 - clock * 4.0 + seed) * 0.16 + (noise(vec2(h * 3.0 - clock * 2.0, seed)) - 0.5) * 0.5) * h * h;
  // Thân tròn ở dưới, thắt dần thành ngọn dài.
  float wide = 0.62 * sqrt(max(0.0, h * 5.0)) * step(h, 0.2) + 0.62 * pow(max(0.0, 1.0 - (h - 0.2) / 0.8), 0.85) * step(0.2, h);
  float n = fbm(vec2(x * 1.4 + seed, h * 2.0 - clock * 1.7));
  float d = 1.0 - abs(x) / max(wide, 0.001) + (n - 0.5) * 0.7 * h;
  float a = smoothstep(0.0, 0.75, d) * (1.0 - smoothstep(0.45, 0.98, h));
  if (a <= 0.004) discard;
  float heat = smoothstep(0.35, 1.0, d) * (1.0 - smoothstep(0.12, 0.62, h));
  vec3 col = mix(tip, body, smoothstep(0.05, 0.55, d + 0.25 * inst.b));
  col = mix(col, core, heat * (0.75 + 0.25 * inst.b));
  a *= clamp(inst.g, 0.0, 1.0);
  ALBEDO = col * a * intensity;
  ALPHA = a * 0.72;
}";

    /// <summary>
    /// Lưỡi khí có thân trên <see cref="ElementMeshes.Crescent"/>: thân sẫm đặc, cạnh vát bắt sáng như thép tôi, mép trước mỏng và sáng, đuôi rách tơi như khói.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = phần đã tan.
    /// </summary>
    public const string DarkBlade = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color = vec3(0.020, 0.024, 0.026);
uniform vec3 steel : source_color = vec3(0.20, 0.23, 0.22);
uniform vec3 edge : source_color = vec3(0.56, 0.64, 0.52);
uniform float clock = 0.0;
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){ inst = INSTANCE_CUSTOM; }
void fragment(){
  float lead = clamp(UV.y, 0.0, 1.0), horn = sin(clamp(UV.x, 0.0, 1.0) * 3.14159);
  float strands = fbm(vec2(UV.x * 24.0 + inst.r * 17.0, lead * 1.6 + clock * 3.2));
  float n = fbm(vec2(UV.x * 6.0 + inst.r * 31.0, lead * 3.0 + clock * 2.0));
  float solid = smoothstep(0.30, 0.62, lead + (strands - 0.5) * 0.75);
  float a = solid * smoothstep(0.0, 0.22, horn) * inst.g;
  a *= smoothstep(inst.b * 1.25 - 0.2, inst.b * 1.25, n + 0.12 + lead * 0.12);
  if (a <= 0.01) discard;
  float bevel = smoothstep(0.60, 0.74, lead) * (1.0 - smoothstep(0.80, 0.90, lead));
  float glint = pow(max(0.0, sin(UV.x * 5.2 + inst.r * 6.0 + clock * 7.0)), 6.0);
  float rim = smoothstep(0.93, 0.99, lead);
  ALBEDO = body * (0.7 + 0.8 * n) + steel * bevel * (0.35 + 1.3 * glint) + edge * rim * (0.8 + 0.7 * glint);
  ALPHA = clamp(a, 0.0, 1.0);
}";
}
