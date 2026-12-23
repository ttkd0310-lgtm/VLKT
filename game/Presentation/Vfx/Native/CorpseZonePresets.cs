using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Thi Độc Thuật: đất nứt thành khe sâu, dịch độc sánh dâng trong khe, thi khí nặng cuộn thấp phủ tới đúng mép vùng.
/// Mỗi đợt khói dâng lên bám ngực từng người trong vùng rồi tụt xuống.
/// </summary>
public sealed class CorpseMiasmaPreset : GuZonePreset
{
    private const int Low = 34, High = 16, BubbleCount = 12, ClodCount = 26;
    private readonly BillboardBatch _low, _climb, _bubbles;
    private readonly SolidBatch _clods, _drops;
    private readonly OmniLight3D? _light;
    private ShaderMaterial? _crack;
    private Func<float, float, float>? _ground;

    public CorpseMiasmaPreset(float radius) : base(radius)
    {
        _clods = Solids(ClodCount, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _drops = Solids(24, ElementMeshes.Drop, CorpseLooks.Venom, "Venom");
        _low = Mist(Low, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _climb = Mist(High * 2, new("5a6448"), CorpseLooks.MiasmaUnder);
        _bubbles = Bubbles(BubbleCount);
        _bubbles.Material.SetShaderParameter("tint", new Color("9aa84a"));
        _light = AddLight(new Color("a8b860"), radius * 1.8f);
    }

    protected override float Outro => 0.9f;

    protected override void DrawZone(float t, float leave)
    {
        if (_ground == null)
        {
            _ground = GroundNow(12, Radius * 1.1f);
            _crack = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Fissure), RenderPriority = -1 };
            _crack.SetShaderParameter("seed", Seed % 97 * 0.31f);
            Root.AddChild(new MeshInstance3D { Name = "Fissure", Mesh = CorpseKit.GroundSheet(_ground, Radius, 0.025f), MaterialOverride = _crack, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        float beat = t - StruckAt, surge = beat is >= 0 and < 1 ? MathF.Sin(MathF.PI * MathF.Sqrt(beat)) : 0;
        float on = Smooth(t / 0.7f) * (1 - Smooth(leave));
        _crack!.SetShaderParameter("open", Smooth(t / 0.45f) * (1 - 0.8f * Smooth(leave)));
        _crack.SetShaderParameter("level", Smooth((t - 0.15f) / 0.6f) * (0.78f + 0.22f * surge) * (1 - leave));
        _crack.SetShaderParameter("gain", Smooth(t / 0.25f) * (1 - Smooth(leave)));
        _crack.SetShaderParameter("clock", t);
        if (_light != null) { _light.Position = new Vector3(0, 0.5f, 0); _light.LightEnergy = (0.35f + 0.45f * surge) * on; }
        DrawClods(t, leave);
        DrawLowMist(t, on, surge);
        DrawBubbles(t, on);
        DrawVictims(beat, on);
    }

    /// <summary>Tảng đất bị khe nứt hất lên rồi nằm lại nghiêng ngả bên mép khe.</summary>
    private void DrawClods(float t, float leave)
    {
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < ClodCount; i++)
        {
            var at = CorpseKit.Spread(i, ClodCount, Seed % 7) * Radius * 0.9f;
            float size = 0.08f + 0.24f * rng.Next() * rng.Next(), seed = rng.Next(), delay = 0.22f * at.Length() / Radius, u = Sat((t - delay) / 0.55f);
            float hop = 4 * u * (1 - u) * (0.25f + 0.4f * seed);
            float y = _ground!(at.X, at.Y) + hop - size * (0.15f + 1.2f * (1 - Smooth(u * 3)) + 1.2f * Smooth(leave));
            _clods.Emit(Tumble(new Vector3(at.X, y, at.Y), size, seed, u * 0.5f), new Color(seed, 0, 1, 0));
        }
    }

    private void DrawLowMist(float t, float on, float surge)
    {
        var rng = new VfxStream(Seed, 2);
        int n = Math.Max(12, Budget.Count(Low));
        for (int i = 0; i < n; i++)
        {
            float phase = rng.Next(), speed = 0.16f + 0.1f * rng.Next(), k = (phase + t * speed) % 1, seed = rng.Next();
            var from = CorpseKit.Spread(i, n, Seed % 5);
            // Trào lên từ khe, cuộn theo vòng chậm rồi đổ ra mép, không vượt mép vùng.
            float a = MathF.Atan2(from.Y, from.X) + (0.5f + 0.5f * seed) * k, r = Mathf.Lerp(from.Length() * 0.75f, 0.45f + 0.5f * from.Length(), k) * Radius;
            float size = Mathf.Lerp(0.8f, 1.7f, k), x = MathF.Cos(a) * Math.Min(r, Radius - size * 0.33f), z = MathF.Sin(a) * Math.Min(r, Radius - size * 0.33f);
            float h = 0.14f + (0.32f + 0.22f * surge) * MathF.Sin(MathF.PI * Math.Min(1, k * 1.3f));
            _low.Emit(new Vector3(x, _ground!(x, z) + h, z), size, size, new Color(seed, 0.85f * on * MathF.Sin(MathF.PI * k) * (1 + 0.25f * surge), k * 0.75f, 0));
        }
    }

    private void DrawBubbles(float t, float on)
    {
        var rng = new VfxStream(Seed, 4);
        for (int i = 0; i < BubbleCount; i++)
        {
            float every = 0.8f + 0.9f * rng.Next(), shift = rng.Next() * 3, k = (t + shift) / every, turn = MathF.Floor(k);
            var place = new VfxStream(Seed + (uint)(turn * 13), 40 + i);
            float a = place.Next() * MathF.Tau, r = Radius * 0.8f * MathF.Sqrt(place.Next()), size = (0.05f + 0.09f * place.Next()) * Smooth((k - turn) * 1.6f);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _bubbles.Emit(new Vector3(x, _ground!(x, z) + 0.05f + size * 0.35f, z), size, size, new Color(place.Next(), 0.9f * on, Sat((k - turn - 0.75f) * 4), 0));
        }
    }

    private void DrawVictims(float beat, float on)
    {
        if (beat is < 0 or > 1) return;
        int n = Math.Max(5, Budget.Count(High) / Math.Max(1, Victims.Count / 2)), v = 0;
        float climb = MathF.Sin(MathF.PI * MathF.Pow(beat, 0.6f));
        foreach (var at in LocalVictims())
        {
            var rng = new VfxStream(Seed, 60 + v++);
            float floor = _ground!(at.X, at.Z);
            for (int i = 0; i < Math.Min(n, High * 2 / Math.Max(1, Victims.Count)); i++)
            {
                float a = rng.Next() * MathF.Tau + beat * 1.6f, h = rng.Next(), size = 0.42f + 0.4f * rng.Next();
                _climb.Emit(new Vector3(at.X, floor, at.Z) + Radial(a, 0.15f + 1.25f * h * climb, 0.42f - 0.12f * h), size, size,
                    new Color(rng.Next(), 0.85f * on * climb, beat * 0.6f, 0));
            }
            for (int i = 0; i < 3; i++)
                Fling(_drops, new Vector3(at.X, floor + 0.7f, at.Z), Radial(rng.Next() * MathF.Tau, 1.4f + rng.Next(), 0.9f + 0.6f * rng.Next()), beat, 0.045f, floor, 0.1f, rng.Next());
        }
    }
}

/// <summary>
/// Thi Bộc Thuật: xác phồng lên trong tích tắc rồi vỡ thành thi khí và mảnh đất; khói phụt sát đất tới đúng mép vùng nổ, rồi đọng lại đặc và chậm.
/// </summary>
public sealed class CorpseBlastPreset : GuPreset
{
    private const float Swell = 0.13f;
    private readonly float _radius;
    private readonly SolidBatch _clods, _drops, _shards;
    private readonly BillboardBatch _core, _front, _splash;
    private readonly OmniLight3D? _light;
    private readonly List<Vector3> _victims = new();
    private ShaderMaterial? _crack;
    private Func<float, float, float>? _ground;

    public CorpseBlastPreset(float radius)
    {
        _radius = radius;
        _clods = Solids(40, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _shards = Solids(18, ElementMeshes.Spike, CorpseLooks.GraveSoil, "Shards");
        _drops = Solids(46, ElementMeshes.Drop, CorpseLooks.Venom, "Venom");
        _front = Mist(44, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _core = Mist(22, new("2f3526"), CorpseLooks.MiasmaUnder);
        _splash = Splashes(8, new("5c6c1c"), new("bcc878"));
        _light = AddLight(new Color("b8c060"), radius * 1.6f);
    }

    public override float Life => 3f;

    public override void Strike(IReadOnlyList<Vector3> victims) { _victims.Clear(); _victims.AddRange(victims.Take(8)); }

    protected override void Draw(float t)
    {
        if (_ground == null)
        {
            _ground = GroundNow(12, _radius * 1.1f);
            _crack = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Fissure), RenderPriority = -1 };
            _crack.SetShaderParameter("seed", Seed % 89 * 0.37f);
            _crack.SetShaderParameter("cell", 1.35f);
            Root.AddChild(new MeshInstance3D { Name = "Fissure", Mesh = CorpseKit.GroundSheet(_ground, _radius * 0.72f, 0.03f), MaterialOverride = _crack, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        float b = t - Swell, spread = 1 - MathF.Pow(1 - Sat(b / 0.5f), 3), fade = 1 - Smooth((t - 1.5f) / 1.5f);
        _crack!.SetShaderParameter("open", Smooth(b / 0.12f) * (0.4f + 0.6f * fade));
        _crack.SetShaderParameter("level", Smooth(b / 0.5f));
        _crack.SetShaderParameter("gain", Smooth(b / 0.08f) * fade);
        _crack.SetShaderParameter("clock", t);
        if (_light != null) { _light.Position = new Vector3(0, 1, 0); _light.LightEnergy = 1.5f * Smooth(b / 0.04f) * (1 - Smooth((b - 0.05f) / 0.35f)); }
        DrawCore(t, b, fade);
        if (b <= 0) return;
        DrawDebris(b);
        DrawFront(b, spread, fade);
        foreach (var world in _victims)
        {
            var at = Root.ToLocal(world);
            float hit = b - 0.4f * at.Length() / _radius;
            if (hit is > 0 and < 0.45f) _splash.Emit(new Vector3(at.X, _ground(at.X, at.Z) + 0.3f, at.Z), 1.1f, 1.3f, new Color(at.X * 0.37f % 1, 0.8f, hit / 0.45f, 0));
        }
    }

    private void DrawCore(float t, float b, float fade)
    {
        var rng = new VfxStream(Seed, 1);
        float swell = Smooth(t / Swell), burst = Smooth(b / 0.35f);
        for (int i = 0; i < 22; i++)
        {
            float a = rng.Next() * MathF.Tau, h = rng.Next(), seed = rng.Next();
            var p = Radial(a, 0.35f + 1.2f * h + 0.9f * burst * h, 0.28f * swell + (0.5f + 0.9f * seed) * burst);
            float size = 0.55f + 0.35f * swell + 1.1f * burst, k = Sat(b / 1.5f);
            _core.Emit(p + Vector3.Up * _ground!(0, 0) + Vector3.Down * (0.55f * k * h), size, size, new Color(seed, 0.75f * swell * (1 - Smooth(k)) * fade, k, 0));
        }
    }

    private void DrawDebris(float b)
    {
        var rng = new VfxStream(Seed, 2);
        for (int i = 0; i < 40; i++)
        {
            float a = i * 2.4f + rng.Next(), v = 2.2f + 4.6f * rng.Next(), up = 2.4f + 3.4f * rng.Next(), size = 0.06f + 0.16f * rng.Next() * rng.Next(), seed = rng.Next();
            float land = up / 4.6f, u = Math.Min(b, land), r = Math.Min(_radius * 0.96f, v * u);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r, y = Math.Max(0, up * u - 4.6f * u * u + 0.6f * (1 - u / land));
            float sink = Smooth((b - 1.8f) / 0.9f);
            _clods.Emit(Tumble(new Vector3(x, _ground!(x, z) + y + size * (0.2f - 1.3f * sink), z), size, seed, u, 7), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 46 && b < 0.9f; i++)
        {
            var v = Radial(rng.Next() * MathF.Tau, 1.5f + 3.8f * rng.Next(), 1.6f + 3.6f * rng.Next());
            Fling(_drops, Vector3.Up * (0.9f + _ground!(0, 0)), v, b, 0.05f + 0.05f * rng.Next(), _ground(0, 0), 0.12f, rng.Next());
        }
        // Phiến đất bật nghiêng ra ngoài quanh chỗ nổ.
        for (int i = 0; i < 18; i++)
        {
            float a = i * MathF.Tau / 18 + rng.Next() * 0.5f, r = 0.5f + 1.1f * rng.Next(), size = 0.3f + 0.45f * rng.Next(), seed = rng.Next();
            float rise = Smooth(b / 0.14f) * (1 - Smooth((b - 1.1f) / 1.1f)), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (rise < 0.02f) continue;
            var up = (Radial(a, 0, 0.9f) + Vector3.Up * 0.75f).Normalized();
            var side = up.Cross(Vector3.Up).Normalized();
            _shards.Emit(new Transform3D(new Basis(side * size * 1.1f, up * size * rise, side.Cross(up) * size * 0.8f), new Vector3(x, _ground!(x, z) - 0.05f, z)), new Color(seed, 0, 1, 0));
        }
    }

    private void DrawFront(float b, float spread, float fade)
    {
        var rng = new VfxStream(Seed, 3);
        int n = Math.Max(18, Budget.Count(44));
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.4f + rng.Next() * 0.6f, lag = 0.55f + 0.45f * MathF.Sqrt(rng.Next()), seed = rng.Next();
            float size = 0.7f + 0.95f * spread + 0.3f * seed, r = Math.Min(_radius - size * 0.34f, _radius * spread * lag);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r, h = 0.2f + 0.3f * seed + 0.25f * MathF.Sin(MathF.PI * Sat(b / 0.6f));
            _front.Emit(new Vector3(x, _ground!(x, z) + h, z), size, size, new Color(seed, 0.9f * Smooth(b / 0.08f) * fade, Sat(b / 2.8f) * 0.8f, 0));
        }
    }
}
