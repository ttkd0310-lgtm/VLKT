using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Lớp nhấn khi chạm, chuyển từ Eteru combat/accents.js (contact) và explosion.js: tia lửa văng theo parabol có trọng lực,
/// chùm "kim" sáng loé 0.19 s, vết cháy in đất (decal) nguội dần.
/// </summary>
public static class StrikeAccents
{
    /// <summary>
    /// Tia lửa văng ra từ điểm chạm (contact của Eteru): mỗi hạt có thời điểm bắn, tốc độ, độ sâu riêng theo seed;
    /// rơi theo g = 9.8 và không xuống dưới mặt đất. energy: cỡ đòn (nhân quãng văng và độ dày).
    /// </summary>
    public static void ContactSparks(SparkBatch sparks, Vector3 end, float age, float energy, int count, uint seed, NativePalette p, float hold = 0.23f)
    {
        if (age < 0 || age > hold + 0.69f) return;
        var rng = new VfxStream(seed, 23);
        float u = VfxEase.Sat(age / 0.62f);
        float power = 1 - VfxEase.Smooth(Math.Max(0, age - hold) / 0.52f);
        for (int i = 0; i < count; i++)
        {
            float s = rng.Next(), q = age - rng.Next() * 0.042f, depth = rng.Next(), turn = rng.Next();
            if (q < 0 || q > 0.26f + 0.38f * s) continue;
            float speed = 1.5f + 3.1f * s, a = i * 2.39996f + turn;
            var d = new Vector3(MathF.Cos(a) * (0.35f + depth * 0.63f), 0.31f + depth * 0.9f, MathF.Sin(a) * (0.35f + depth * 0.63f));
            var pos = end + d * (energy * speed * q * (1 - 0.64f * q));
            pos.Y = Math.Max(end.Y + 0.035f, pos.Y - 4.9f * q * q);
            d.Y -= q * 1.7f;
            sparks.Emit(pos, d, (0.011f + s * 0.016f) * energy, (0.043f + s * 0.15f) * (1 - u) * energy, i % 3 == 0 ? p.Core : p.Spark, 1.4f * power);
        }
    }

    /// <summary>Chùm kim sáng toả ra từ điểm chạm trong 0.19 s đầu (needles của Eteru, cường độ 4 lúc đầu).</summary>
    public static void Needles(SparkBatch sparks, Vector3 end, float age, float energy, int count, uint seed, NativePalette p)
    {
        if (age < 0) return;
        float flash = 2.4f * (1 - VfxEase.Smooth(age / 0.19f));
        if (flash < 0.01f) return;
        var rng = new VfxStream(seed, 57);
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.39996f + rng.Next();
            var ray = new Vector3(MathF.Cos(a), 0.25f + rng.Next() * 0.9f, MathF.Sin(a));
            sparks.Emit(end, ray, 0.028f * energy, 0.74f * energy, p.Core, flash);
        }
    }

    private static ImageTexture? _scorch;

    /// <summary>Vết cháy in lên mặt đất (Decal bám địa hình); null nếu mức đồ hoạ tắt decal.</summary>
    public static Decal? AddScorch(Node3D parent, float radius, Color glow)
    {
        if (!NativeVfxJuice.Budget.Decals) return null;
        _scorch ??= BuildScorchTexture();
        var d = new Decal
        {
            Name = "Scorch", Size = new Vector3(radius * 2, 1.2f, radius * 2), TextureAlbedo = _scorch, TextureEmission = _scorch,
            EmissionEnergy = 0, AlbedoMix = 1, Modulate = new Color(glow.R, glow.G, glow.B, 0), UpperFade = 0.3f, LowerFade = 0.3f,
            CullMask = 1,
        };
        parent.AddChild(d);
        return d;
    }

    /// <summary>Cháy sém: nóng (phát sáng màu chiêu) trong 0.4 s đầu rồi nguội thành vết đen mờ dần tới <paramref name="fadeEnd"/>.</summary>
    public static void UpdateScorch(Decal? d, float age, float fadeEnd, Color glow)
    {
        if (d == null) return;
        if (age < 0) { d.Visible = false; return; }
        d.Visible = true;
        float alpha = VfxEase.Smooth(age / 0.06f) * (1 - VfxEase.Smooth((age - fadeEnd * 0.55f) / (fadeEnd * 0.45f)));
        float heat = 1 - VfxEase.Smooth(age / 0.4f);
        // Albedo của texture là tro đen; modulate kéo về màu chiêu khi còn nóng.
        d.Modulate = new Color(Mathf.Lerp(1, glow.R, heat), Mathf.Lerp(1, glow.G, heat), Mathf.Lerp(1, glow.B, heat), alpha);
        d.EmissionEnergy = 1.6f * heat;
    }

    /// <summary>Texture vết cháy 128²: tâm đậm, mép rách bằng nhiễu giá trị, thêm các vệt nứt toả ra.</summary>
    private static ImageTexture BuildScorchTexture()
    {
        const int n = 128;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var rng = new VfxStream(9127, 1);
        var cracks = new float[9];
        for (int i = 0; i < cracks.Length; i++) cracks[i] = rng.Next() * MathF.Tau;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                float r = MathF.Sqrt(u * u + v * v), a = MathF.Atan2(v, u);
                float edge = 0.62f + 0.16f * MathF.Sin(a * 5 + 1.3f) * MathF.Sin(a * 3 - 0.4f) + 0.08f * Noise(u * 9, v * 9);
                float body = 1 - VfxEase.Smooth((r - edge * 0.55f) / (edge * 0.45f));
                float crack = 0;
                foreach (float c in cracks)
                {
                    float da = MathF.Abs(MathF.IEEERemainder(a - c - 0.15f * MathF.Sin(r * 11), MathF.Tau));
                    crack = MathF.Max(crack, MathF.Exp(-da * r * 90) * (1 - VfxEase.Smooth((r - 0.5f) / 0.45f)));
                }
                float alpha = Math.Clamp(body * (0.55f + 0.45f * Noise(u * 17 + 3, v * 17)) + crack * 0.8f, 0, 1);
                float ash = 0.05f + 0.06f * Noise(u * 23, v * 23);
                img.SetPixel(x, y, new Color(ash + crack * 0.9f, ash + crack * 0.9f, ash + crack * 0.9f, alpha));
            }
        return ImageTexture.CreateFromImage(img);
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / 4294967296f;
        }
    }

    private static float Noise(float x, float y)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }
}
