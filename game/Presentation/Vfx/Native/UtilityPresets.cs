using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Khói ẩn thân (gốc ở chân): cột khói tối cuộn xoáy quanh người, siết lại che kín trong 0.25 s rồi vọt lên và tan; bụi thấp toả ra dưới chân,
/// vài dải sáng tím bị cuốn theo.
/// </summary>
public sealed class SmokeVeilPreset : NativePreset
{
    private const int Puffs = 64, Skirt = 14, Wisps = 3, WispParts = 14;
    private const float Seconds = 1.6f;
    private readonly BillboardBatch _smoke;
    private readonly SparkBatch _sparks;

    public SmokeVeilPreset()
    {
        _smoke = AddSmoke(PuffCount + Budget.Count(Skirt), new Color(0.075f, 0.07f, 0.10f), new Color(0.22f, 0.18f, 0.33f));
        _sparks = AddSparks(Wisps * WispParts);
    }

    private int PuffCount => Math.Max(26, Budget.Count(Puffs));

    public override float Life => Seconds;

    public override void Tick(float t)
    {
        _smoke.Clear(); _sparks.Clear();
        _smoke.Material.SetShaderParameter(Interned.Name("clock"), t * 2.5f);
        int n = PuffCount;
        var rng = new VfxStream(Seed, 4);
        float close = Smooth(t / 0.25f), k = Sat(t / Seconds), rise = 1.1f * k * k;
        for (int i = 0; i < n; i++)
        {
            float u = (i + rng.Next()) / n, a = i * 2.39996f + t * (5.5f - 2.2f * u) * (1 - 0.45f * k), seed = rng.Next();
            // Thân cột: siết từ ngoài vào sát người, phình ở giữa rồi loe ra khi tan.
            float r = Mathf.Lerp(1.9f, 0.3f + 0.85f * MathF.Sin(MathF.PI * (0.18f + 0.78f * u)), close) + 0.7f * k * k + 0.15f * seed;
            float size = (0.6f + 0.55f * rng.Next()) * (0.7f + 0.3f * close + 0.6f * k);
            float gone = Smooth((k - 0.35f - 0.25f * seed) / 0.38f);
            _smoke.Emit(new Vector3(MathF.Cos(a) * r, 0.15f + 2.3f * u * close + rise, MathF.Sin(a) * r), size, size, new Color(seed, 0.95f * Smooth(t / 0.06f) * (1 - gone), k, 0));
        }
        int m = Budget.Count(Skirt);
        for (int i = 0; i < m; i++)
        {
            float a = i * MathF.Tau / m + rng.Next() * 0.4f + t, r = 0.6f + 1.7f * (1 - MathF.Exp(-t * 3)), size = 0.8f + 1.1f * k;
            _smoke.Emit(new Vector3(MathF.Cos(a) * r, 0.25f, MathF.Sin(a) * r), size, size, new Color(rng.Next(), 0.55f * Smooth(t / 0.1f) * (1 - Smooth(k * 1.3f)), k, 0));
        }
        int parts = Budget.Count(WispParts);
        for (int w = 0; w < Wisps; w++)
            for (int i = 0; i < parts; i++)
            {
                float u = i / (float)parts;
                Vector3 At(float v) { float a = w * MathF.Tau / Wisps + t * 7 - v * 2.2f; float r = 1.35f + 0.4f * k; return new Vector3(MathF.Cos(a) * r, 0.4f + 0.7f * w + 0.5f * k - 0.4f * v, MathF.Sin(a) * r); }
                var p = At(u);
                _sparks.Emit(p, At(u - 0.03f) - p, 0.022f * (1 - u), 0.24f, new Color("8a62ff"), 0.8f * (1 - u) * close * (1 - Smooth(k * 1.4f)));
            }
        _smoke.Flush(); _sparks.Flush();
    }
}

/// <summary>
/// Dịch chuyển tức thời (gốc ở chân): âm và dương hoá hai luồng xoắn ngược nhau quanh thân, một luồng mực đen, một luồng kim quang.
/// Điểm đi: hai luồng siết vào rồi vọt lên trời; điểm đến: từ trên rót xuống, chạm đất thì bung ra.
/// </summary>
public sealed class BlinkPreset : NativePreset
{
    private const int Strand = 46, InkPuffs = 40, Loose = 36;
    private const float Seconds = 0.8f;
    private static readonly Color Gold = new("ffc04a"), Pale = new("ffe6b0");
    private readonly bool _arrive;
    private readonly SparkBatch _sparks;
    private readonly BillboardBatch _ink;
    private readonly OmniLight3D? _light;

    public BlinkPreset(bool arrive)
    {
        _arrive = arrive;
        _ink = AddSmoke(Math.Max(18, Budget.Count(InkPuffs)), new Color(0.03f, 0.028f, 0.045f), new Color(0.09f, 0.08f, 0.14f));
        _sparks = AddSparks(2 * Strand + Loose);
        _light = AddLight(Gold, 4f);
        if (_light != null) _light.Position = new Vector3(0, 0.8f, 0);
    }

    public override float Life => Seconds;

    /// <summary>Điểm trên luồng xoắn: v = 0 ở chân, 1 ở ngọn; half = 0 dương, 1 âm.</summary>
    private Vector3 Helix(float v, int half, float t, float k)
    {
        float a = half * MathF.PI + v * 6.5f + t * 11;
        float r = _arrive ? (0.5f + 0.25f * MathF.Sin(v * MathF.PI)) * (1 + 1.5f * Smooth((k - 0.35f) / 0.6f) * (1 - v)) : 0.95f * (1 - 0.8f * Smooth(k * 1.3f)) + 0.12f;
        float y = _arrive ? v * 3.4f * (1 - 0.72f * Smooth(k * 1.6f)) : v * 2.3f + 3.2f * k * k * (0.4f + v);
        return new Vector3(MathF.Cos(a) * r, 0.08f + y, MathF.Sin(a) * r);
    }

    public override void Tick(float t)
    {
        _sparks.Clear(); _ink.Clear();
        _ink.Material.SetShaderParameter(Interned.Name("clock"), t * 2);
        float k = Sat(t / Seconds), fade = 1 - Smooth((k - 0.45f) / 0.55f);
        int n = Math.Max(16, Budget.Count(Strand));
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                var p = Helix(u, 0, t - 0.018f * layer, k);
                float body = MathF.Sin(MathF.PI * (0.06f + 0.92f * u));
                _sparks.Emit(p, Helix(u + 0.02f, 0, t - 0.018f * layer, k) - p, (layer == 0 ? 0.05f : 0.022f) * body, 0.17f, layer == 0 ? Gold : Pale, 0.75f * fade * body);
            }
        int m = Math.Max(18, Budget.Count(InkPuffs));
        var rng = new VfxStream(Seed, 3);
        for (int i = 0; i < m; i++)
        {
            float u = (i + 0.5f) / m, size = (0.36f + 0.2f * rng.Next()) * (0.75f + 0.6f * MathF.Sin(u * MathF.PI)) * (1 + 0.8f * k);
            _ink.Emit(Helix(u, 1, t, k), size, size, new Color(rng.Next(), 0.95f * Smooth(t / 0.04f) * fade, 0.3f * k, 0));
        }
        int loose = Budget.Count(Loose);
        for (int i = 0; i < loose; i++)
        {
            float a = i * 2.39996f, r = _arrive ? 0.4f + 1.5f * (1 - MathF.Exp(-t * 5)) * rng.Next() : 1.5f * (1 - Smooth(k * 1.5f)) * rng.Next() + 0.1f;
            float y = 0.08f + (_arrive ? 0.7f * rng.Next() * (1 - k) : 2f * rng.Next() + 2f * k * k);
            _sparks.Emit(new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r), Vector3.Up, 0.01f, 0.06f, Pale, fade * 0.7f);
        }
        if (_light != null) _light.LightEnergy = 1.7f * MathF.Exp(-t * 4);
        _sparks.Flush(); _ink.Flush();
    }
}

/// <summary>
/// Bút phong bay (hướng tới là +X): một nét mực bút lông đầu tù, đuôi khô xơ, mép ánh kim, quệt trong không trung; giọt mực văng dọc nét
/// và một đốm kim quang ở đầu bút. Nét dài tối đa 3 m và không dài hơn quãng đã bay. Duy trì tới khi người gọi huỷ.
/// </summary>
public sealed class BrushStrokePreset : NativePreset
{
    private const int Blots = 16, Glints = 18;
    private const float Length = 3f, Speed = 10f, Width = 0.95f;
    private readonly NativePalette _p = NativePalette.Metal;
    private readonly SolidBatch _stroke, _blots;
    private readonly SparkBatch _sparks;
    private readonly SurfacePart _tip;
    private readonly float _seed;

    public BrushStrokePreset()
    {
        _seed = Seed % 101 / 101f;
        _stroke = AddShaded(2, ElementMeshes.Stroke, ElementShaders.Ink, "Stroke", 1);
        _blots = AddSolids(Budget.Count(Blots), ElementMeshes.Drop, SolidLook.InkDrop, "Blots", shadows: false);
        _sparks = AddSparks(Glints);
        _tip = AddFlare(_p, 1f);
    }

    public override float Life => 1f;

    public override void Tick(float t)
    {
        _stroke.Clear(); _blots.Clear(); _sparks.Clear();
        float reach = MathF.Min(Length, 0.4f + Speed * t), gain = Smooth(t / 0.04f);
        // Nét chính nghiêng 25° như tay quệt, thêm một nét mảnh lệch pha cho có lớp.
        _stroke.Emit(new Transform3D(new Basis(Vector3.Right, 0.45f).ScaledLocal(new Vector3(reach, Width, Width)), new Vector3(0.1f, 0, 0)), new Color(_seed, gain, 1, 0));
        _stroke.Emit(new Transform3D(new Basis(Vector3.Right, -0.6f).ScaledLocal(new Vector3(reach * 0.72f, Width * 0.4f, Width * 0.4f)), new Vector3(-0.15f, 0.22f, 0.12f)), new Color(1 - _seed, gain * 0.85f, 1, 0));
        _tip.Show(0.4f, 0.3f * gain);
        var rng = new VfxStream(Seed, 6);
        int n = Budget.Count(Blots);
        for (int i = 0; i < n; i++)
        {
            float u = (rng.Next() + t * 2.4f) % 1, a = rng.Next() * MathF.Tau, r = 0.15f + 0.5f * u, size = (0.04f + 0.07f * rng.Next()) * (1 - u) * gain;
            _blots.Emit(new Transform3D(Basis.Identity.Scaled(new Vector3(size * 1.7f, size, size)), new Vector3(-u * reach, MathF.Sin(a) * r - 0.5f * u * u, MathF.Cos(a) * r)), new Color(rng.Next(), 0, 1, 0));
        }
        int g = Budget.Count(Glints);
        for (int i = 0; i < g; i++)
        {
            float u = (rng.Next() + t * 2.8f) % 1, a = rng.Next() * MathF.Tau, r = 0.1f + 0.35f * u;
            _sparks.Emit(new Vector3(-u * reach, MathF.Sin(a) * r, MathF.Cos(a) * r), Vector3.Right, 0.01f, 0.1f, _p.Edge, gain * (1 - u) * 0.9f);
        }
        _stroke.Flush(); _blots.Flush(); _sparks.Flush();
    }
}

/// <summary>Bút phong trúng người (gốc ở ngực): hai nét mực gạch chéo bung ra, giọt mực toé, vài tia kim quang.</summary>
public sealed class BrushHitPreset : NativePreset
{
    private const int Rays = 14, Blots = 14;
    private const float Seconds = 0.5f;
    private readonly bool _gilded;
    private readonly NativePalette _p = NativePalette.Metal;
    private readonly SolidBatch _stroke, _blots;
    private readonly SparkBatch _sparks;

    /// <param name="gilded">true: mép nét ánh kim và tia kim quang (Minh Giáo Trận Kỳ); false: mực thuần (Võ Đang).</param>
    public BrushHitPreset(bool gilded = true)
    {
        _gilded = gilded;
        _stroke = AddShaded(2, ElementMeshes.Stroke, ElementShaders.Ink, "Stroke", 1);
        if (!gilded) _stroke.Material.SetShaderParameter("gold", new Color("5a5f68"));
        _blots = AddSolids(Budget.Count(Blots), ElementMeshes.Drop, SolidLook.InkDrop, "Blots", shadows: false);
        _sparks = AddSparks(Rays);
    }

    public override float Life => Seconds;

    public override void Tick(float t)
    {
        _stroke.Clear(); _blots.Clear(); _sparks.Clear();
        float k = Sat(t / Seconds), open = 1 - MathF.Exp(-t * 14), fade = 1 - Smooth((k - 0.4f) / 0.6f);
        var rng = new VfxStream(Seed, 7);
        float turn = rng.Next() * MathF.Tau;
        for (int i = 0; i < 2; i++)
        {
            var basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Back, i == 0 ? 0.7f : MathF.PI - 0.6f);
            float length = 1.7f * open;
            _stroke.Emit(new Transform3D(basis.ScaledLocal(new Vector3(length, 0.5f, 0.5f)), basis.X * length * 0.5f), new Color(rng.Next(), fade, 1, 0));
        }
        int n = _gilded ? Budget.Count(Rays) : 0, m = Budget.Count(Blots);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.39996f;
            var d = new Vector3(MathF.Cos(a), rng.Next() * 1.8f - 0.9f, MathF.Sin(a)).Normalized();
            _sparks.Emit(d * open * (0.35f + 0.5f * rng.Next()), d, 0.012f, 0.1f * (1 - k), _p.Edge, 1f * (1 - k));
        }
        for (int i = 0; i < m; i++)
        {
            var d = new Vector3(rng.Next() - 0.5f, rng.Next() * 0.8f, rng.Next() - 0.5f) * 5.5f;
            float size = (0.05f + 0.08f * rng.Next()) * (1 - k);
            _blots.Emit(new Transform3D(Basis.Identity.Scaled(Vector3.One * size), d * t + Vector3.Down * 6 * t * t), new Color(rng.Next(), 0, 1, 0));
        }
        _stroke.Flush(); _blots.Flush(); _sparks.Flush();
    }
}
