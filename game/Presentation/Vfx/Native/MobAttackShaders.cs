using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Bốn màu của một chất liệu đạn: phần nguội, thân, mép sáng, lõi nóng.</summary>
public sealed record BoltLook(Color Low, Color Body, Color Edge, Color Core, float Dense)
{
    public static readonly BoltLook Venom = new(new("161f07"), new("3c540f"), new("7d9a26"), new("c3d65a"), 0.9f);
    public static readonly BoltLook Fire = new(new("2a0a05"), new("b3330a"), new("ff8a24"), new("ffe2a0"), 0.45f);
    public static readonly BoltLook Shadow = new(new("030408"), new("0c1119"), new("26343f"), new("7f979c"), 0.95f);
    public static readonly BoltLook Frost = new(new("48718a"), new("8fbdd2"), new("d6eef6"), new("ffffff"), 0.5f);
    public static readonly BoltLook Dust = new(new("3a3024"), new("6d5d48"), new("a08c6c"), new("cbb893"), 0.85f);
    public static readonly BoltLook Air = new(new("6c8f90"), new("a8c9c6"), new("e4f3ee"), new("ffffff"), 0.35f);
}

/// <summary>
/// Shader đạn và vụ vỡ của đòn đánh thường, dùng với <see cref="SolidBatch"/> trên lưới cầu <see cref="GuMeshes.Shell"/>.
/// Vân lõi, thân khí sau đạn và mây nổ cuộn chuyển từ combat/flight.js, combat/volume.js, combat/explosion.js của
/// Eteru-ThreeJS-VFX, SunneV (Apache-2.0); thay phép dò tia thể tích bằng vỏ cầu bị nhiễu xé để nhẹ cho nhiều quái cùng đánh.
/// </summary>
public static class MobAttackShaders
{
    private const string Palette = @"
uniform vec3 low : source_color;
uniform vec3 body : source_color;
uniform vec3 edge : source_color;
uniform vec3 core : source_color;
uniform float dense = 0.6;
uniform float hollow = 0.0;
uniform float clock = 0.0;
varying vec4 inst;
varying vec3 dir;
";

    /// <summary>Lõi đạn: khối cầu méo sống động, vân nóng chảy len giữa phần nguội. INSTANCE_CUSTOM: r = seed, g = độ sáng.</summary>
    public const string Core = @"
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
" + Palette + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  dir = NORMAL;
  float a = clock * 7.0 + inst.r * 40.0;
  VERTEX *= 1.0 + 0.08 * sin(a + NORMAL.y * 7.0) * sin(NORMAL.z * 9.0 + a * 0.65) + 0.05 * cos(NORMAL.x * 13.0 - a);
}
void fragment(){
  vec2 q = vec2(dir.x + 0.28 * dir.z, dir.y + 0.58 * dir.z);
  float heat = fbm(q * 2.7 + vec2(inst.r * 31.0, clock * 1.55));
  float lava = fbm(q * 4.8 + vec2(heat * 2.7 - clock, heat * 2.0 - clock * 0.43));
  float vein = pow(max(0.0, 1.0 - abs(lava - 0.46) * 7.0), 2.0);
  float rim = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.0);
  vec3 col = mix(low, body, smoothstep(0.15, 0.55, lava));
  col = mix(col, edge, clamp(smoothstep(0.39, 0.8, lava) + 0.18 * vein, 0.0, 1.0));
  ALBEDO = (col + core * (0.7 * vein + 0.6 * rim)) * inst.g;
}";

    /// <summary>
    /// Thân khí ôm lõi và kéo thành đuôi về -X, bị nhiễu chảy ngược xé rách. INSTANCE_CUSTOM: r = seed, g = độ đục, b = độ rách, a = đuôi dài gấp mấy bán kính.
    /// </summary>
    public const string Comet = @"
shader_type spatial;
render_mode blend_premul_alpha, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
" + Palette + @"
varying float back;
" + ElementShaders.Noise + @"
void vertex(){
  inst = INSTANCE_CUSTOM;
  dir = NORMAL;
  float s = inst.r * 23.0;
  back = clamp(-VERTEX.x * 0.5 + 0.35, 0.0, 1.0) * step(VERTEX.x, 0.7);
  float along = max(0.0, -VERTEX.x);
  float thin = 1.0 - 0.72 * smoothstep(0.0, 1.0, along);
  VERTEX.yz *= thin * (1.0 + 0.35 * (noise(vec2(along * 4.0 - clock * 5.0 + s, atan(NORMAL.z, NORMAL.y) * 1.3)) - 0.5));
  VERTEX.x = VERTEX.x > 0.0 ? VERTEX.x * 0.85 : VERTEX.x * inst.a;
  VERTEX.y += 0.28 * along * sin(along * 5.0 - clock * 9.0 + s);
  VERTEX.z += 0.28 * along * cos(along * 4.3 - clock * 7.7 + s * 1.7);
}
void fragment(){
  float around = abs(atan(dir.z, dir.y)) / 3.14159, s = inst.r * 23.0;
  vec2 flow = vec2(back * 2.6 - clock * 3.4 + s, around * 4.0 + s);
  float n = fbm(flow), f = fbm(flow * vec2(1.4, 3.1) + vec2(n * 2.0, -n));
  float facing = abs(dot(normalize(NORMAL), normalize(VIEW)));
  float torn = f + 0.30 * (1.0 - back) - 0.42 * back - 0.35 * inst.b;
  float a = smoothstep(0.24, 0.52, torn) * smoothstep(0.05, 0.75, facing) * (1.0 - smoothstep(0.72, 1.0, back)) * inst.g;
  // Vật rắn (băng, đá, tên) phải lộ ra: khí chỉ bắt đầu dày từ sau lưng nó.
  a *= mix(1.0, smoothstep(0.30, 0.62, back), hollow);
  if (a <= 0.004) discard;
  float heat = clamp((1.0 - back) * 0.62 + (f - 0.45) * 1.5 + 0.12 * facing, 0.0, 1.0);
  vec3 col = mix(low, body, smoothstep(0.05, 0.42, heat));
  col = mix(col, edge, smoothstep(0.42, 0.78, heat));
  col = mix(col, core, smoothstep(0.80, 1.0, heat) * 0.8);
  ALBEDO = col * a * mix(1.7, 1.0, dense);
  ALPHA = a * dense;
}";

    /// <summary>
    /// Đám vỡ cuộn: vỏ cầu phồng thành múi, lửa / nọc còn nóng ở khe, nguội rồi thủng dần. INSTANCE_CUSTOM: r = seed, g = độ đục, b = tuổi 0..1.
    /// </summary>
    public const string Burst = @"
shader_type spatial;
render_mode blend_premul_alpha, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
" + Palette + @"
varying float lobe;
" + ElementShaders.Noise + @"
float roll(vec3 p, float s){
  vec3 q = p * 3.4 + vec3(s, -clock * 1.6 + s, s * 0.43);
  q += sin(q.zxy * 1.28 + clock * 2.4) * 0.66;
  return 0.5 + 0.17 * dot(sin(q), cos(q.zxy + sin(q.yzx * 1.43))) + 0.05 * dot(sin(q * 2.3), cos(q.yzx * 2.1));
}
void vertex(){
  inst = INSTANCE_CUSTOM;
  dir = NORMAL;
  lobe = roll(NORMAL, inst.r * 19.0);
  VERTEX *= 0.62 + 0.75 * lobe;
}
void fragment(){
  float s = inst.r * 19.0, age = inst.b;
  float n = roll(dir, s), g = fbm(vec2(dir.x + dir.z * 0.6, dir.y - dir.z * 0.4) * 3.4 + vec2(s, -clock * 1.3));
  float facing = abs(dot(normalize(NORMAL), normalize(VIEW)));
  float a = smoothstep(age * 1.1 - 0.22, age * 1.1 + 0.08, 0.55 * n + 0.6 * g) * smoothstep(0.0, 0.6, facing) * inst.g;
  if (a <= 0.004) discard;
  float heat = clamp(0.95 - 1.25 * age + (g - 0.5) * 1.3 - (n - 0.5) * 0.7, 0.0, 1.0);
  vec3 col = mix(low, body, smoothstep(0.08, 0.45, heat));
  col = mix(col, edge, smoothstep(0.45, 0.82, heat));
  col = mix(col, core, smoothstep(0.84, 1.0, heat));
  float solid = mix(dense, 0.9, smoothstep(0.3, 0.9, age));
  ALBEDO = col * a * mix(1.8, 1.0, solid);
  ALPHA = a * solid * 0.85;
}";
}

/// <summary>Khung chung của đạn và vết trúng đòn đánh thường: các lô dùng <see cref="MobAttackShaders"/>.</summary>
public abstract class MobAttackPreset : GuPreset
{
    private SolidBatch Tinted(int capacity, string shader, BoltLook look, string name, int priority)
    {
        var s = Shaded(capacity, GuMeshes.Shell, shader, name, priority);
        s.Material.SetShaderParameter("low", look.Low);
        s.Material.SetShaderParameter("body", look.Body);
        s.Material.SetShaderParameter("edge", look.Edge);
        s.Material.SetShaderParameter("core", look.Core);
        s.Material.SetShaderParameter("dense", look.Dense);
        return s;
    }

    protected SolidBatch Cores(int capacity, BoltLook look) => Tinted(capacity, MobAttackShaders.Core, look, "Core", 0);
    /// <param name="hollow">true khi đầu đạn là vật rắn: khí chỉ kéo phía sau, không trùm lên vật.</param>
    protected SolidBatch Comets(int capacity, BoltLook look, bool hollow = false)
    {
        var s = Tinted(capacity, MobAttackShaders.Comet, look, "Comet", 1);
        s.Material.SetShaderParameter("hollow", hollow ? 1f : 0f);
        return s;
    }

    protected SolidBatch Bursts(int capacity, BoltLook look) => Tinted(capacity, MobAttackShaders.Burst, look, "Burst", 1);

    protected static void Ball(SolidBatch batch, Vector3 at, Vector3 radii, float seed, float gain)
        => batch.Emit(new Transform3D(Basis.FromScale(radii), at), new Color(seed, gain, 0, 0));

    /// <summary>Vỏ khí lồng nhau quanh đầu đạn; tail = độ dài đuôi (mét), không dài hơn quãng đã bay.</summary>
    protected static void Shroud(SolidBatch batch, int layers, float radius, float tail, float opacity, float seed)
    {
        for (int i = 0; i < layers; i++)
        {
            float r = radius * (1 - 0.22f * i);
            batch.Emit(new Transform3D(new Basis(Vector3.Right, i * 1.9f).Scaled(Vector3.One * r), Vector3.Zero),
                new Color((seed + i * 0.37f) % 1, opacity * (1 - 0.18f * i), 0.15f + 0.2f * i, Math.Max(1, tail * (1 - 0.2f * i) / r)));
        }
    }

    /// <summary>Đám vỡ phồng nhanh rồi chậm lại (lực cản), trôi theo drift và tan.</summary>
    protected static void Bloom(SolidBatch batch, float t, float life, int lobes, Vector3 at, Vector3 drift, float radius, float opacity, VfxStream rng)
    {
        for (int i = 0; i < lobes; i++)
        {
            float late = 0.02f * i, age = Sat((t - late) / (life * (0.75f + 0.25f * rng.Next()))), open = 1 - MathF.Exp(-5.5f * age);
            var o = new Vector3(rng.Next() - 0.5f, rng.Next() - 0.4f, rng.Next() - 0.5f) * (radius * 1.1f * open);
            float r = radius * (i == 0 ? 1 : 0.5f + 0.3f * rng.Next()) * (0.25f + 0.75f * open), seed = rng.Next();
            if (t >= late && age < 1) batch.Emit(new Transform3D(Basis.FromScale(Vector3.One * r), at + o + drift * open), new Color(seed, opacity, age, 0));
        }
    }

    /// <summary>Quãng văng có lực cản: vọt nhanh lúc đầu rồi chững lại.</summary>
    protected static float Drag(float t, float k = 3.6f) => (1 - MathF.Exp(-t * k)) / k;
}
