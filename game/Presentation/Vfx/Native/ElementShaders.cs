namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Shader chất liệu ngũ hành cho <see cref="BillboardBatch"/> (mỗi instance: transform + INSTANCE_CUSTOM = seed, độ sáng/đục, tuổi, tuỳ ý).
/// Billboard dựng trong vertex shader từ MODEL_MATRIX của instance: quad 1×1 của QuadMesh, gốc ở đáy, cỡ lấy từ độ dài trục X/Y.
/// </summary>
public static class ElementShaders
{
    internal const string Noise = @"
float hash(vec2 p){ vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float noise(vec2 p){
  vec2 i = floor(p), f = fract(p);
  vec2 u = f * f * (3.0 - 2.0 * f);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float fbm(vec2 p){ float v = 0.0, a = 0.5; for (int i = 0; i < 4; i++){ v += a * noise(p); p = p * 2.07 + 3.1; a *= 0.5; } return v; }
";

    /// <summary>
    /// Ngọn lửa đứng: quay ngang theo camera, trục đứng nghiêng 55% về phía camera để camera nhìn từ trên xuống vẫn thấy ngọn lửa
    /// (billboard trụ thuần sẽ dẹp thành vệt mỏng); gốc vẫn bám mặt đất. thân giọt nước bị nhiễu cuộn lên xé thành lưỡi lửa,
    /// dải màu lõi vàng trắng → cam → đỏ thẫm → tắt; cộng màu HDR để glow bắt.
    /// INSTANCE_CUSTOM: r = seed, g = độ sáng, b = nhịp bùng (0..1, làm lửa cao và rách hơn).
    /// </summary>
    public const string Flame = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 core : source_color = vec3(1.0, 0.94, 0.72);
uniform vec3 body : source_color = vec3(1.0, 0.45, 0.08);
uniform vec3 tip : source_color = vec3(0.55, 0.06, 0.02);
uniform float intensity = 2.6;
uniform float clock = 0.0;
varying vec4 inst;
" + Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 c = MODEL_MATRIX[3].xyz;
  vec3 right = normalize(INV_VIEW_MATRIX[0].xyz);
  vec3 up = normalize(mix(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[1].xyz, 0.55));
  float sx = length(MODEL_MATRIX[0].xyz), sy = length(MODEL_MATRIX[1].xyz);
  vec3 w = c + right * VERTEX.x * sx + up * (VERTEX.y + 0.5) * sy;
  POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment(){
  float h = 1.0 - UV.y;
  float x = (UV.x - 0.5) * 2.0;
  float seed = inst.r * 17.0;
  float surge = inst.b;
  vec2 q = vec2(x * 1.6 + seed, h * 2.2 - clock * (2.4 + surge) + seed * 0.37);
  float n = fbm(q) + 0.5 * fbm(q * 2.3 + 5.0);
  float width = (1.0 - pow(h, 0.75 - 0.2 * surge)) * (0.75 + 0.25 * sin(h * 6.0 + clock * 9.0 + seed));
  width *= mix(0.72, 1.0, smoothstep(0.0, 0.16, h)); // chân bo tròn, không thành đáy tam giác
  float shape = width - abs(x) * 0.95 - (n - 0.55) * (0.6 + 0.5 * h);
  float a = smoothstep(0.0, 0.22, shape) * smoothstep(0.0, 0.08, h);
  if (a <= 0.002) discard;
  float heat = clamp(shape * 1.6 + (1.0 - h) * 0.35, 0.0, 1.0);
  vec3 col = mix(tip, body, smoothstep(0.08, 0.45, heat));
  col = mix(col, core, smoothstep(0.55, 0.95, heat));
  ALBEDO = col * a * inst.g * intensity;
}";

    /// <summary>
    /// Khói mờ trộn alpha (billboard cầu): đĩa mềm bị nhiễu ăn mòn viền, màu xám than; INSTANCE_CUSTOM: r = seed, g = độ đục, b = tuổi 0..1
    /// (khói nở và loãng dần theo tuổi).
    /// </summary>
    public const string Smoke = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 tint : source_color = vec3(0.16, 0.13, 0.12);
uniform vec3 underglow : source_color = vec3(0.9, 0.32, 0.08);
uniform float clock = 0.0;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
varying vec4 inst;
varying float eye_depth;
" + Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 c = MODEL_MATRIX[3].xyz;
  float s = length(MODEL_MATRIX[0].xyz);
  vec3 right = INV_VIEW_MATRIX[0].xyz, up = INV_VIEW_MATRIX[1].xyz;
  vec3 w = c + (right * VERTEX.x + up * VERTEX.y) * s;
  vec4 eye = VIEW_MATRIX * vec4(w, 1.0);
  eye_depth = -eye.z;
  POSITION = PROJECTION_MATRIX * eye;
}
void fragment(){
  vec2 v = (UV - 0.5) * 2.0;
  float seed = inst.r * 23.0;
  float n = fbm(v * 1.8 + vec2(seed, clock * 0.25 + seed * 0.5));
  float r = length(v);
  float a = (1.0 - smoothstep(0.25, 1.0, r + (n - 0.5) * 0.7)) * inst.g;
  // Mềm dần ở chỗ khói chạm đất hoặc chạm người, không để lộ vết cắt thẳng của tấm.
  vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_tex, SCREEN_UV).r, 1.0);
  a *= smoothstep(0.0, 0.4, -behind.z / behind.w - eye_depth);
  if (a <= 0.003) discard;
  float low = (1.0 - inst.b) * (1.0 - UV.y);
  ALBEDO = mix(tint * (0.7 + 0.6 * n), underglow, low * 0.45);
  ALPHA = clamp(a * (1.0 - inst.b * 0.6), 0.0, 1.0);
}";

    /// <summary>
    /// Vật có khối được đèn chiếu sáng (kiếm, đá, dây leo, lá, xích), dùng với <see cref="SolidBatch"/>. Thân mọc dần (co NORMAL·UV.x ở phần
    /// chưa mọc), ngọn đung đưa theo gió, vân màu bằng nhiễu, viền phát sáng khi có nhịp.
    /// INSTANCE_CUSTOM: r = seed, g = độ phát sáng, b = phần đã mọc, a = biên độ đung đưa (mét ở ngọn).
    /// </summary>
    public const string Solid = @"
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform vec3 tint : source_color = vec3(0.5);
uniform vec3 alt : source_color = vec3(0.6);
uniform vec3 glow : source_color = vec3(1.0);
uniform float metal = 0.0;
uniform float rough = 0.8;
uniform float grain = 6.0;
uniform float vary = 0.0;
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 obj;
varying float along;
varying float second;
" + Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  along = UV.y; obj = VERTEX; second = COLOR.r;
  float grown = smoothstep(0.0, 0.16, inst.b * 1.16 - along);
  VERTEX -= NORMAL * UV.x * (1.0 - grown);
  float s = inst.r * 6.2831;
  float bend = along * along * inst.a;
  VERTEX.x += sin(clock * 1.9 + s + along * 2.0) * bend;
  VERTEX.z += cos(clock * 1.5 + s * 1.7 + along * 1.6) * bend * 0.7;
}
void fragment(){
  if (dot(NORMAL, VIEW) < 0.0) NORMAL = -NORMAL;
  float n = fbm(obj.xy * grain + obj.zx * grain * 0.7 + inst.r * 13.0);
  vec3 base = mix(tint, alt, second) * (0.55 + 0.9 * n) * (0.85 + 0.3 * inst.r);
  if (vary > 0.0) {
    // Mỗi vật một sắc độ, có vật ngả xám; thớ ngang dọc thân và chân sẫm ẩm đất.
    float layer = noise(vec2(obj.y * 11.0 + n * 2.5, inst.r * 40.0));
    vec3 toned = mix(base, vec3(dot(base, vec3(0.33))), fract(inst.r * 7.3) * 0.65) * (0.55 + 0.95 * fract(inst.r * 3.7)) * (0.7 + 0.6 * layer);
    base = mix(base, toned * mix(0.5, 1.0, smoothstep(0.0, 0.4, along)), vary);
  }
  vec3 mirror = vec3(0.0);
  if (metal > 0.3) {
    // Vân thép mài dọc thân làm lệch pháp tuyến; cảnh không có đầu dò phản chiếu nên dựng trời, chân trời và đất bằng công thức.
    float brushed = noise(vec2((obj.x + obj.z) * 70.0, obj.y * 3.0 + inst.r * 9.0));
    vec3 bent = normalize(NORMAL + (brushed - 0.5) * 0.22 * vec3(1.0, 0.4, 0.0) + (n - 0.5) * 0.2);
    vec3 r = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, bent);
    float horizon = (r.y - 0.18) * 5.0;
    float sun = pow(clamp(dot(normalize(r), normalize(vec3(0.45, 0.75, 0.35))), 0.0, 1.0), 24.0);
    mirror = mix(vec3(0.05, 0.04, 0.035), vec3(0.55, 0.66, 0.85), smoothstep(-0.15, 0.75, r.y))
      + vec3(1.0, 0.86, 0.6) * exp(-horizon * horizon) * 0.9 + vec3(1.0, 0.95, 0.85) * sun * 2.2;
    base *= 0.8 + 0.4 * brushed;
  }
  ALBEDO = base;
  METALLIC = metal;
  ROUGHNESS = clamp(rough + (n - 0.5) * 0.3, 0.05, 1.0);
  float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5);
  EMISSION = glow * inst.g * (0.16 + 0.9 * rim) + base * mirror * metal;
}";

    /// <summary>
    /// Mặt nước thật bám địa hình: gợn sóng làm nghiêng pháp tuyến nên bắt sáng, vân sáng dưới nước (caustic), một đợt sóng lan từ tâm ra mép
    /// theo <c>wave_age</c>, bờ nước tan không đều (không có viền tròn). UV.x = khoảng cách tới tâm / bán kính.
    /// </summary>
    public const string Water = @"
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled, specular_schlick_ggx;
uniform vec3 deep : source_color = vec3(0.01, 0.10, 0.17);
uniform vec3 shallow : source_color = vec3(0.07, 0.42, 0.55);
uniform vec3 foam : source_color = vec3(0.75, 0.95, 1.0);
uniform float clock = 0.0;
uniform float gain = 1.0;
uniform float wave_age = 9.0;
uniform float wave_speed = 9.0;
uniform float seed = 0.0;
varying vec3 obj;
varying float edge;
" + Noise + @"
float crest(float r){ float d = (r - wave_age * wave_speed) / 0.7; return exp(-d * d) * exp(-wave_age * 1.4); }
float height(vec2 p){
  float r = length(p);
  float a = noise(p * 1.3 + vec2(clock * 0.55, seed)) + 0.6 * noise(p * 2.7 - vec2(clock * 0.8, clock * 0.4) + seed);
  float ring = 0.0;
  for (int i = 0; i < 4; i++){
    float t = clock * 0.6 + float(i) * 0.25, c = floor(t), f = t - c;
    vec2 o = (vec2(hash(vec2(c, float(i) + seed)), hash(vec2(float(i) + seed, c + 3.0))) - 0.5) * 10.0;
    float d = length(p - o) - f * 2.6;
    ring += sin(d * 9.0) * exp(-d * d * 5.0) * (1.0 - f);
  }
  return a * 0.075 + ring * 0.035 + crest(r) * 0.32;
}
void vertex(){
  obj = VERTEX; edge = UV.x;
  VERTEX.y += crest(length(VERTEX.xz)) * 0.3 * (1.0 - smoothstep(0.85, 1.0, UV.x)) * gain;
}
void fragment(){
  vec2 p = obj.xz;
  float mask = 1.0 - smoothstep(0.72, 0.98, edge + (fbm(p * 0.9 + seed) - 0.47) * 0.42);
  if (mask * gain <= 0.004) discard;
  float e = 0.06, h = height(p);
  vec3 n = normalize(vec3(h - height(p + vec2(e, 0.0)), e, h - height(p + vec2(0.0, e))));
  NORMAL = normalize(mat3(VIEW_MATRIX) * n);
  float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
  float c1 = 1.0 - abs(2.0 * noise(p * 1.7 + vec2(clock * 0.5, -clock * 0.3)) - 1.0);
  float c2 = 1.0 - abs(2.0 * noise(p * 1.9 - vec2(clock * 0.4, clock * 0.45) + 7.0) - 1.0);
  float caustic = pow(min(c1, c2), 7.0);
  float white = smoothstep(0.42, 1.1, crest(length(p)) * (0.25 + 1.5 * noise(p * 0.7 + seed) * noise(p * 3.1 + clock) * 2.0));
  ALBEDO = mix(deep, shallow, clamp(0.25 + h * 2.2 + fres * 0.5, 0.0, 1.0)) + foam * white * 0.6;
  EMISSION = foam * (caustic * 0.5 + white * 0.25) + shallow * 0.10;
  METALLIC = 0.0; ROUGHNESS = 0.07; SPECULAR = 0.7;
  ALPHA = clamp(mask * gain * (0.5 + 0.35 * fres + caustic * 0.35 + white * 0.4), 0.0, 1.0);
}";

    /// <summary>
    /// Tia nước bắn lên rồi rơi xuống (billboard đứng như <see cref="Flame"/>, trộn alpha): thân trong xanh, ngọn vỡ thành bọt trắng.
    /// INSTANCE_CUSTOM: r = seed, g = độ đục, b = nhịp đợt.
    /// </summary>
    public const string Splash = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 body : source_color = vec3(0.10, 0.45, 0.62);
uniform vec3 foam : source_color = vec3(0.86, 0.97, 1.0);
uniform float clock = 0.0;
varying vec4 inst;
" + Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  vec3 c = MODEL_MATRIX[3].xyz;
  vec3 right = normalize(INV_VIEW_MATRIX[0].xyz);
  vec3 up = normalize(mix(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[1].xyz, 0.55));
  float sx = length(MODEL_MATRIX[0].xyz), sy = length(MODEL_MATRIX[1].xyz);
  POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(c + right * VERTEX.x * sx + up * (VERTEX.y + 0.5) * sy, 1.0);
}
void fragment(){
  float h = 1.0 - UV.y, x = (UV.x - 0.5) * 2.0, seed = inst.r * 19.0;
  // Màn nước hất lên: thân trong xanh, mép trên rách thành ngón, chỉ ngón và giọt rời mới trắng.
  float fingers = noise(vec2(x * 1.5 + seed, clock * 1.4 + seed)) * 0.85 + noise(vec2(x * 4.0 - seed, clock * 2.2)) * 0.15;
  float top = (0.25 + 0.75 * fingers) * sqrt(max(0.0, 1.0 - x * x));
  float strands = fbm(vec2(x * 2.4 + seed, h * 2.6 - clock * 2.0));
  float shape = top - h + (strands - 0.5) * 1.1 * h;
  float sheet = smoothstep(0.0, 0.42, shape) * (0.22 + 0.55 * smoothstep(0.45, 0.75, strands));
  float lip = smoothstep(0.02, 0.16, shape) * (1.0 - smoothstep(0.16, 0.45, shape)) * smoothstep(0.42, 0.7, strands);
  float drops = smoothstep(0.80, 0.93, noise(vec2(x * 11.0 + seed, h * 11.0 - clock * 4.0))) * (1.0 - smoothstep(0.0, 0.35, h - top)) * step(top, h) * (1.0 - x * x);
  float a = clamp(sheet + lip * 0.35 + drops, 0.0, 1.0) * smoothstep(0.0, 0.25, h);
  if (a <= 0.004) discard;
  float white = clamp(lip * 0.8 + drops + smoothstep(0.62, 0.85, strands) * 0.35, 0.0, 1.0);
  ALBEDO = mix(body, foam, white);
  ALPHA = clamp(a * inst.g * 0.85, 0.0, 1.0);
}";

    /// <summary>
    /// Nền đất của trận, bám địa hình (lưới của <c>FormationPreset.GroundDisc</c>, UV.x = khoảng cách tới tâm / bán kính): mảng màu loang lổ
    /// (rêu, đất xới) và khe nứt ngoằn ngoèo có ánh sáng dưới đáy, rực lên khi đợt sóng đi qua. Bờ tan theo nhiễu, không có viền tròn.
    /// </summary>
    public const string Ground = @"
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec3 tint : source_color = vec3(0.2);
uniform vec3 alt : source_color = vec3(0.3);
uniform vec3 glow : source_color = vec3(1.0, 0.5, 0.15);
uniform float cover = 0.6;
uniform float crack = 0.0;
uniform float gain = 1.0;
uniform float reach = 1.0;
uniform float pulse = 0.0;
uniform float wave_at = 9.0;
uniform float seed = 0.0;
varying vec3 obj;
varying float edge;
" + Noise + @"
vec2 cell(vec2 p){ return vec2(hash(p + seed), hash(p.yx + 17.3 + seed)); }
float seam(vec2 p){
  vec2 n = floor(p), f = fract(p), best = vec2(0.0), at = vec2(0.0);
  float near = 8.0;
  for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++){
    vec2 g = vec2(float(i), float(j)), r = g + cell(n + g) - f;
    float d = dot(r, r);
    if (d < near){ near = d; best = r; at = g; }
  }
  near = 8.0;
  for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++){
    vec2 g = at + vec2(float(i), float(j)), r = g + cell(n + g) - f;
    vec2 q = r - best;
    if (dot(q, q) > 0.0001) near = min(near, dot(0.5 * (best + r), normalize(q)));
  }
  return near;
}
void vertex(){ obj = VERTEX; edge = UV.x; }
void fragment(){
  vec2 p = obj.xz;
  float ragged = edge + (fbm(p * 0.7 + seed) - 0.47) * 0.55;
  float mask = (1.0 - smoothstep(0.62, 0.95, ragged)) * smoothstep(0.0, 0.15, reach * 1.2 - ragged) * gain;
  if (mask <= 0.004) discard;
  float n = fbm(p * 3.1 + 5.0), patchy = smoothstep(0.36, 0.6, fbm(p * 0.6 + seed * 1.3));
  float line = 0.0, halo = 0.0;
  if (crack > 0.0){
    float d = seam(p * 0.55 + (vec2(noise(p * 1.7), noise(p * 1.7 + 9.0)) - 0.5) * 0.34);
    float width = 0.02 + 0.055 * patchy * (0.3 + n);
    float live = smoothstep(0.40, 0.56, fbm(p * 0.5 + seed + 21.0));
    line = (1.0 - smoothstep(width * 0.35, width, d)) * live * crack;
    halo = exp(-d * 16.0) * live * crack;
  }
  float front = exp(-pow((edge - wave_at) * 5.0, 2.0));
  float hot = 0.05 + 0.25 * pulse + 0.9 * front;
  ALBEDO = mix(mix(tint, alt, n), tint * 0.12, line);
  EMISSION = glow * (line * line * hot * 1.1 + halo * hot * 0.16);
  ROUGHNESS = 0.95;
  ALPHA = clamp(mask * max(cover * patchy * (0.45 + 0.75 * n), max(line, halo * 0.45 * min(1.0, hot))), 0.0, 1.0);
}";

    /// <summary>
    /// Kiếm khí hình lưỡi liềm (lưới <see cref="ElementMeshes.Crescent"/>, dùng với <see cref="SolidBatch"/>): mép trước sáng gắt, thân sau xé thành sợi.
    /// INSTANCE_CUSTOM: r = seed, g = độ sáng.
    /// </summary>
    public const string Slash = @"
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 core : source_color = vec3(1.0, 0.95, 0.8);
uniform vec3 body : source_color = vec3(1.0, 0.68, 0.2);
uniform float clock = 0.0;
varying vec4 inst;
" + Noise + @"
void vertex(){ inst = INSTANCE_CUSTOM; }
void fragment(){
  // Mép trước gắt, thân sau là vệt nhiễu cuộn lùi, hai sừng nhọn dần (crescentWave.js của Eteru, Apache-2.0).
  float lead = clamp(UV.y, 0.0, 1.0), horn = sin(clamp(UV.x, 0.0, 1.0) * 3.14159);
  float n = fbm(vec2(UV.x * 7.0 + inst.r * 31.0, lead * 4.0 + clock * 4.5));
  float strands = fbm(vec2(UV.x * 22.0 + inst.r * 17.0, lead * 1.4 + clock * 3.0));
  float front = pow(lead, 9.0) * horn;
  float wake = smoothstep(0.62, 1.05, n * 0.35 + strands * 0.55 + lead * 0.5) * smoothstep(0.0, 0.5, lead) * horn;
  ALBEDO = (body * wake * 0.85 + core * front * 1.5) * inst.g;
}";

    /// <summary>
    /// Nét mực bút lông (tấm phẳng dọc +X, UV.x = 0 ở đuôi, 1 ở đầu nét): đầu đậm và tù, thân đặc, đuôi khô xơ thành từng sợi lông bút,
    /// mép và đầu nét ánh kim. INSTANCE_CUSTOM: r = seed, g = độ đục.
    /// </summary>
    public const string Ink = @"
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec3 ink : source_color = vec3(0.02, 0.018, 0.025);
uniform vec3 gold : source_color = vec3(1.0, 0.72, 0.25);
varying vec4 inst;
" + Noise + @"
void vertex(){ inst = INSTANCE_CUSTOM; }
void fragment(){
  float u = UV.x, seed = inst.r * 37.0;
  float v = (UV.y - 0.5) * 2.0 + (noise(vec2(u * 3.0, seed)) - 0.5) * 0.35;
  float wide = (0.35 + 0.6 * smoothstep(0.0, 0.7, u)) * sqrt(max(0.0, 1.0 - pow(max(0.0, u - 0.8) / 0.2, 2.0)));
  float ragged = wide - abs(v) + (noise(vec2(u * 26.0 + seed, v * 6.0)) - 0.5) * 0.14;
  float bristle = noise(vec2(u * 2.2 + seed, v * 13.0 + seed)) * 0.7 + noise(vec2(u * 7.0, v * 29.0 + seed)) * 0.3;
  float dry = smoothstep(-0.12, 0.12, bristle - (0.78 - u * 1.15));
  float a = smoothstep(0.0, 0.07, ragged) * dry * inst.g;
  if (a <= 0.004) discard;
  float rim = (1.0 - smoothstep(0.03, 0.2, ragged)) * smoothstep(0.35, 0.9, u);
  float fleck = smoothstep(0.80, 0.9, noise(vec2(u * 34.0 + seed, v * 17.0)));
  ALBEDO = ink + gold * (rim * 1.5 + fleck * 0.8);
  ALPHA = clamp(a, 0.0, 1.0);
}";
}
