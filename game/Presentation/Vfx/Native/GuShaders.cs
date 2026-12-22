namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Shader cho cổ trùng, tơ, kén, bong bóng độc và vết cào. Chân bước và cánh vỗ tính ngay trong vertex shader nên cả đàn chỉ tốn một lần vẽ.
/// Ý kén quấn sợi xoắn, mạng nhện nan + vòng và mạch lan theo nhịp tim lấy từ Eteru-ThreeJS-VFX của SunneV (Apache-2.0):
/// biomeShapes.js (cocoon, web), myceliumBloom.js; đường nét và màu viết lại cho Godot.
/// </summary>
public static class GuShaders
{
    private const string InsectBody = @"
uniform vec3 shell : source_color = vec3(0.08, 0.13, 0.05);
uniform vec3 mark : source_color = vec3(0.28, 0.4, 0.1);
uniform vec3 rim : source_color = vec3(0.66, 0.78, 0.23);
uniform vec3 wing : source_color = vec3(0.6, 0.65, 0.4);
uniform float gloss = 0.3;
uniform float gait = 17.0;
uniform float flap = 34.0;
uniform float ghost = 0.0;
uniform float pattern = 0.0;
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 obj;
varying vec4 part;
" + ElementShaders.Noise + @"
void vertex(){
  // r = seed, g = phát sáng, b = biên độ bước chân, a = biên độ vỗ cánh.
  inst = INSTANCE_CUSTOM; part = COLOR; obj = VERTEX;
  float side = COLOR.b * 2.0 - 1.0, phase = inst.r * 6.2831;
  if (COLOR.g > 0.25 && COLOR.g < 0.75) {
    float w = clock * gait + phase + COLOR.a * 6.2831;
    float reach = smoothstep(0.15, 0.6, abs(VERTEX.z));
    VERTEX.x += sin(w) * 0.13 * reach * inst.b;
    VERTEX.y += max(0.0, cos(w)) * 0.07 * reach * inst.b;
  } else if (COLOR.g > 0.75) {
    float a = (0.22 + 0.85 * sin(clock * flap * (0.85 + 0.3 * inst.r) + phase * 3.0)) * inst.a + (1.0 - inst.a) * 1.15;
    float span = abs(VERTEX.z);
    VERTEX.y += span * sin(a);
    VERTEX.z = side * span * cos(a);
    NORMAL = normalize(vec3(0.0, cos(a), -side * sin(a)));
  }
}
void fragment(){
  if (dot(NORMAL, VIEW) < 0.0) NORMAL = -NORMAL;
  float n = noise(obj.xz * 19.0 + inst.r * 31.0);
  float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.6);
  vec3 col = mix(shell, mark, part.r) * (0.75 + 0.5 * n) * (0.8 + 0.4 * fract(inst.r * 5.3));
  float a = 1.0;
  if (part.g > 0.75) {
    // Cánh: gân toả từ gốc, mắt cánh tròn, mép sẫm.
    float veins = smoothstep(0.75, 1.0, abs(sin(UV.y * 21.0))) * 0.35;
    float eye = smoothstep(0.17, 0.05, length(vec2(UV.x - 0.62, (UV.y - 0.5) * 0.8)));
    col = mix(wing, mark, clamp(veins + eye * 0.75 + smoothstep(0.82, 1.0, UV.x) * 0.7, 0.0, 1.0));
    ROUGHNESS = 0.85;
    edge = 0.12;
  } else {
    // Khe giữa hai cánh cứng và khấc ngang bụng.
    float seam = part.g < 0.25 ? smoothstep(0.022, 0.004, abs(obj.z)) * step(obj.x, 0.1) : 0.0;
    float notch = part.g < 0.25 ? smoothstep(0.6, 1.0, sin(obj.x * 44.0)) * 0.22 : 0.0;
    col *= 1.0 - 0.7 * seam - notch;
    // Hoa văn độc sáng nhợt trên bụng (chỉ loài có pattern): hai hàng mắt giả, vân loang quanh.
    if (part.g < 0.25 && pattern > 0.0) {
      vec2 cell = vec2(fract((obj.x + 0.85) * 6.2) - 0.5, abs(obj.z) * 6.2 - 0.75);
      float mask = step(obj.x, -0.08) * smoothstep(0.42, 0.5, obj.y);
      float ring = smoothstep(0.13, 0.05, abs(length(cell) - 0.27)) + smoothstep(0.12, 0.04, length(cell));
      float vein = smoothstep(0.62, 0.75, noise(obj.xz * 11.0)) * 0.35;
      col = mix(col, rim * 0.75, clamp(ring + vein, 0.0, 1.0) * mask * pattern);
    }
    ROUGHNESS = gloss + 0.2 * n;
    SPECULAR = 0.65;
  }
  ALBEDO = col;
  EMISSION = rim * (edge * 0.13 + inst.g * (0.35 + 0.65 * edge));
  a = mix(1.0, clamp(0.3 + 0.75 * edge, 0.0, 0.85), ghost);
";

    /// <summary>Côn trùng đặc, được đèn chiếu.</summary>
    public const string Insect = @"
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
" + InsectBody + "}";

    /// <summary>Cổ trùng vô ảnh: thân gần trong suốt, chỉ rõ ở đường viền.</summary>
    public const string GhostInsect = @"
shader_type spatial;
render_mode cull_back, blend_mix, depth_draw_always, shadows_disabled, diffuse_burley, specular_schlick_ggx;
" + InsectBody + @"
  ALPHA = a;
}";

    /// <summary>
    /// Sợi tơ / mạch: INSTANCE_CUSTOM r = seed, g = độ đục, b = tốc độ nhịp chạy dọc sợi, a = độ võng (tính theo bán kính sợi, về phía +Z của lưới).
    /// </summary>
    public const string Strand = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_back, depth_draw_never, shadows_disabled;
uniform vec3 tint : source_color = vec3(0.86, 0.9, 0.8);
uniform vec3 pulse : source_color = vec3(1.0, 1.0, 0.94);
uniform float waves = 9.0;
uniform float clock = 0.0;
varying vec4 inst;
varying float along;
void vertex(){
  inst = INSTANCE_CUSTOM; along = UV.y;
  VERTEX.z += inst.a * 4.0 * along * (1.0 - along);
}
void fragment(){
  float face = clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0);
  float beat = pow(0.5 + 0.5 * sin(along * waves - clock * inst.b + inst.r * 40.0), 6.0) * step(0.001, abs(inst.b));
  float fibre = 0.82 + 0.18 * sin(along * 90.0 + inst.r * 60.0);
  ALBEDO = mix(tint * (0.5 + 0.5 * face) * fibre, pulse, beat * 0.8);
  ALPHA = clamp(inst.g * (0.55 + 0.45 * face), 0.0, 1.0);
}";

    /// <summary>
    /// Kén tơ trên <see cref="GuMeshes.Shell"/>: hai họ sợi quấn chéo quanh vỏ mờ.
    /// INSTANCE_CUSTOM r = seed, g = độ đục, b = phần đã rách từ đỉnh (0..1), a = độ loé.
    /// </summary>
    public const string Cocoon = @"
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled, diffuse_burley, specular_schlick_ggx;
uniform vec3 tint : source_color = vec3(0.84, 0.9, 0.76);
uniform vec3 inner : source_color = vec3(0.5, 0.68, 0.38);
uniform float body = 0.16;
varying vec4 inst;
" + ElementShaders.Noise + @"
float wrap(float x, float w){ float f = abs(fract(x) - 0.5); return smoothstep(w, w * 0.35, f); }
void vertex(){
  inst = INSTANCE_CUSTOM;
  VERTEX += NORMAL * (noise(UV * vec2(9.0, 7.0) + inst.r * 9.0) - 0.5) * 0.07;
}
void fragment(){
  if (dot(NORMAL, VIEW) < 0.0) NORMAL = -NORMAL;
  float n = fbm(UV * vec2(6.0, 5.0) + inst.r * 17.0);
  float torn = 1.0 - inst.b * 1.15 + (n - 0.5) * 0.3 * step(0.001, inst.b);
  if (UV.y > torn) discard;
  float lines = max(wrap(UV.x * 3.0 + UV.y * 13.0 + n * 0.5, 0.11), wrap(-UV.x * 4.0 + UV.y * 17.0 + n * 0.6, 0.09) * 0.8);
  lines = max(lines, wrap(UV.x * 2.0 + UV.y * 31.0 - n, 0.1) * 0.5);
  float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.7);
  float lip = inst.b > 0.0 ? smoothstep(0.1, 0.0, torn - UV.y) : 0.0;
  ALBEDO = mix(inner, tint, clamp(lines + edge * 0.6 + lip, 0.0, 1.0));
  ROUGHNESS = 0.45;
  EMISSION = tint * (inst.a * (0.3 + 0.9 * edge) + 0.06 * lines);
  ALPHA = clamp(inst.g * (body + lines * 0.62 + edge * 0.38 + lip * 0.5 + inst.a * 0.2), 0.0, 0.95);
}";

    /// <summary>Bong bóng độc: màng mỏng sáng viền, đốm phản chiếu, vỡ thành vành khi già. INSTANCE_CUSTOM r = seed, g = độ đục, b = tuổi 0..1.</summary>
    public const string Bubble = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec3 tint : source_color = vec3(0.5, 0.66, 0.16);
varying vec4 inst;
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 c = MODEL_MATRIX[3].xyz;
  float s = length(MODEL_MATRIX[0].xyz);
  POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(c + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * s, 1.0);
}
void fragment(){
  vec2 v = (UV - 0.5) * 2.0;
  float r = length(v), pop = smoothstep(0.82, 1.0, inst.b);
  float film = smoothstep(0.35, 0.9, r) * smoothstep(1.0, 0.93, r);
  float spot = smoothstep(0.2, 0.05, length(v - vec2(-0.35, -0.4)));
  float holes = step(pop, 0.5 + 0.5 * sin(atan(v.y, v.x) * 9.0 + inst.r * 20.0) + 0.02);
  ALBEDO = mix(tint, vec3(0.95, 1.0, 0.8), spot + film * 0.2);
  ALPHA = clamp((0.14 * step(r, 0.95) * (1.0 - pop) + film * 0.75 * holes + spot * 0.8 * (1.0 - pop)) * inst.g, 0.0, 1.0);
}";

    /// <summary>
    /// Vệt cào trên <see cref="GuMeshes.Claw"/>: lộ dần từ trên xuống, lõi sẫm, mép ướt độc. INSTANCE_CUSTOM r = seed, g = độ đục, b = phần đã lộ, a = phần đã tan.
    /// </summary>
    public const string Claw = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec3 core : source_color = vec3(0.05, 0.08, 0.03);
uniform vec3 rim : source_color = vec3(0.44, 0.56, 0.13);
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){ inst = INSTANCE_CUSTOM; }
void fragment(){
  float down = 1.0 - UV.y;
  float n = fbm(vec2(UV.x * 6.0, UV.y * 9.0) + inst.r * 21.0);
  if (down > inst.b || n < inst.a * 0.9) discard;
  float edge = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 1.3);
  float tip = smoothstep(0.16, 0.0, inst.b - down) * step(inst.b, 0.999);
  ALBEDO = mix(core, rim, clamp(edge * 0.95 + tip + smoothstep(0.12, 0.0, n - inst.a * 0.9) * step(0.01, inst.a), 0.0, 1.0));
  ALPHA = inst.g;
}";
}
