namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Shader cho các khối rỗng có thể nhìn từ mọi phía (cột lửa nhiều vỏ, vương miện nước, hố đất), dùng với <see cref="SolidBatch"/>.
/// Hình và nhịp chuyển từ Eteru-ThreeJS-VFX của SunneV (Apache-2.0): infernoPlume.js, waterSplash.js, craterSurface.js; đã đổi màu, cỡ và cách trộn cho Godot.
/// </summary>
public static class ElementVolumeShaders
{
    /// <summary>
    /// Một vỏ của cột lửa (lưới <see cref="ElementMeshes.Tube"/>): xoắn quanh trục, viền phập phồng, nhiễu cuộn lên xé vỏ thành lưỡi lửa.
    /// Nhiều vỏ lồng nhau xoắn ngược chiều thành cột đặc. INSTANCE_CUSTOM: r = seed, g = độ hiện, b = tuổi (giây), a = tốc độ xoắn (dấu = chiều).
    /// </summary>
    public const string FlameShell = @"
shader_type spatial;
render_mode blend_premul_alpha, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 core : source_color = vec3(1.0, 0.90, 0.58);
uniform vec3 body : source_color = vec3(1.0, 0.36, 0.05);
uniform vec3 tip : source_color = vec3(0.42, 0.04, 0.01);
uniform float intensity = 1.7;
varying vec4 inst;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  float h = UV.y, time = inst.b, seed = inst.r * 17.0;
  float turn = h * inst.a * 0.75 - time * inst.a + seed;
  float mirror = abs(UV.x * 2.0 - 1.0);
  float fringe = fbm(vec2(mirror * 5.0 + seed, h * 5.0 - time * 5.0));
  // Chân bó lại, phình ở một phần ba dưới, thắt dần lên ngọn.
  float profile = mix(0.62, 1.0, smoothstep(0.0, 0.3, h)) * (1.0 - 0.62 * smoothstep(0.3, 1.0, h));
  float r = profile * (0.66 + 0.5 * fringe + 0.07 * sin(UV.x * 18.8495 + h * 8.0 - time * 11.0));
  float c = cos(turn), s = sin(turn);
  VERTEX.xz = vec2(VERTEX.x * c - VERTEX.z * s, VERTEX.x * s + VERTEX.z * c) * r;
  NORMAL = normalize(vec3(NORMAL.x * c - NORMAL.z * s, 0.0, NORMAL.x * s + NORMAL.z * c));
}
void fragment(){
  float h = UV.y, time = inst.b, seed = inst.r * 17.0;
  float rim = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
  vec2 stream = vec2(abs(UV.x * 2.0 - 1.0) * 3.4 + time * 0.8, h * 4.2 - time * 6.0) + seed;
  float flow = fbm(stream);
  float n = fbm(stream * vec2(2.1, 1.3) + vec2(flow * 1.9, -flow * 1.8)) * 0.52 + flow * 0.48;
  float facing = 1.0 - rim;
  float tongue = smoothstep(0.50, 0.74, n + (1.0 - h) * 0.16 - h * 0.12);
  float fade = smoothstep(0.0, 0.05, h) * (1.0 - smoothstep(0.45, 1.0, h + (n - 0.5) * 0.9)) * smoothstep(0.0, 0.45, facing);
  float a = tongue * fade * inst.g;
  if (a <= 0.004) discard;
  float heat = clamp((n - 0.46) * 2.6 + (1.0 - h) * 0.25, 0.0, 1.0);
  vec3 col = mix(tip, body, smoothstep(0.05, 0.42, heat));
  col = mix(col, core, smoothstep(0.55, 0.95, heat));
  // Cộng sáng là chính, chỉ che nền một phần: lửa trong suốt mà vẫn có màu trên nền sáng.
  ALBEDO = col * intensity * a * (0.35 + 1.1 * heat);
  ALPHA = a * 0.38;
}";

    /// <summary>
    /// Vương miện nước khi có vật đập mặt nước (lưới <see cref="ElementMeshes.Tube"/>): thành nước loe ra, mép rách thành ngón, bọt trắng ở mép.
    /// INSTANCE_CUSTOM: r = seed, g = độ hiện, b = pha 0..1 (dâng rồi sập), a = số ngón.
    /// </summary>
    public const string WaterCrown = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color = vec3(0.07, 0.36, 0.52);
uniform vec3 foam : source_color = vec3(0.86, 0.97, 1.0);
varying vec4 inst;
varying float lobe;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  float a = UV.x * 6.28318, seed = inst.r * 6.28318;
  float finger = 0.5 + 0.5 * cos(a * inst.a + seed);
  lobe = 0.72 + 0.28 * finger * (0.7 + 0.3 * sin(a * 2.0 + seed * 3.0));
  float rise = sin(clamp(inst.b, 0.0, 1.0) * 3.14159);
  float r = (0.35 + 0.75 * smoothstep(0.0, 0.75, inst.b)) * mix(0.6, 1.15, UV.y * UV.y);
  VERTEX = vec3(VERTEX.x * r, UV.y * rise * lobe, VERTEX.z * r);
}
void fragment(){
  float h = UV.y, mirror = abs(UV.x * 2.0 - 1.0), seed = inst.r * 19.0;
  float rim = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
  // Màng nước chảy dọc: sợi mảnh trong veo, mép trên rách tròn rồi rụng thành giọt.
  float n = fbm(vec2(mirror * 7.0 + seed, h * 2.2 - inst.b * 2.0));
  float runs = noise(vec2(mirror * 26.0 + seed * 2.0, h * 2.0 - inst.b * 3.0));
  float top = h + (0.5 - n) * 0.75 + inst.b * 0.18;
  float torn = 1.0 - smoothstep(0.72, 0.88, top);
  float lip = smoothstep(0.52, 0.74, top) * torn;
  float beads = smoothstep(0.80, 0.90, noise(vec2(mirror * 30.0 + seed, h * 13.0 - inst.b * 5.0))) * step(0.55, h) * (1.0 - smoothstep(0.85, 1.0, h));
  float a = (torn * (0.16 + 0.22 * rim + 0.22 * smoothstep(0.5, 0.85, runs)) + lip * 0.38 + beads * 0.7) * smoothstep(0.0, 0.14, h) * (1.0 - smoothstep(0.62, 1.0, inst.b)) * inst.g;
  if (a <= 0.004) discard;
  ALBEDO = mix(body * (0.9 + 0.9 * runs), foam, clamp(lip * 0.6 + beads + smoothstep(0.7, 0.95, runs) * 0.3, 0.0, 1.0));
  ALPHA = clamp(a, 0.0, 0.85);
}";

    /// <summary>
    /// Hố đất (lưới <see cref="ElementMeshes.Crater"/>): lòng tối, miệng hố đất đá sáng hơn, lòng còn nóng lúc vừa bị đâm.
    /// INSTANCE_CUSTOM: r = seed, g = độ nóng.
    /// </summary>
    public const string Crater = @"
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;
uniform vec3 pit : source_color = vec3(0.05, 0.035, 0.025);
uniform vec3 lip : source_color = vec3(0.42, 0.33, 0.24);
uniform vec3 hot : source_color = vec3(0.95, 0.42, 0.10);
varying vec4 inst;
varying vec3 obj;
" + ElementShaders.Noise + @"
void vertex(){ inst = INSTANCE_CUSTOM; obj = VERTEX; }
void fragment(){
  if (dot(NORMAL, VIEW) < 0.0) NORMAL = -NORMAL;
  float stone = noise(obj.xz * 9.0 + inst.r * 31.0) * 0.6 + noise(obj.xz * 27.0) * 0.4;
  float r = length(obj.xz), up = smoothstep(0.55, 1.0, r + (stone - 0.5) * 0.35);
  ALBEDO = mix(pit, lip, up) * (0.55 + 0.9 * stone);
  float inner = 1.0 - smoothstep(0.1, 0.75, r);
  EMISSION = hot * inst.g * inner * (0.15 + 0.9 * smoothstep(0.5, 0.8, stone));
  ROUGHNESS = 0.95;
}";
}