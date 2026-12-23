using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Xích vàng phong bế một vùng: các kiếm cọc cắm quanh mép, xích từ cọc vọt lên trời rồi quật xuống tâm, căng thẳng và khoá lại
/// bằng một tiếng loé, giữ một lúc rồi rút xuống đất. Mắt xích có khối, được đèn chiếu.
/// </summary>
public sealed class ChainSealPreset : NativePreset
{
    private const int Chains = 8, Sparks = 70, Puffs = 12;
    private const float Throw = 0.26f, Lock = 0.42f, Release = 1.5f, End = 1.9f, LinkHalf = 0.115f;
    private readonly float _radius;
    private readonly int _chains, _links;
    private readonly NativePalette _p = NativePalette.Metal;
    private readonly SolidBatch _chain, _stakes;
    private readonly SparkBatch _sparks;
    private readonly BillboardBatch _dust;
    private readonly SurfacePart _flash;
    private readonly OmniLight3D? _light;
    private HeightPatch? _ground;
    private bool _placed, _locked;

    public ChainSealPreset(float radius)
    {
        _radius = radius;
        _chains = Math.Max(5, Budget.Count(Chains));
        _links = (int)MathF.Ceiling(radius * 1.12f / (LinkHalf * 1.45f));
        _chain = AddSolids(_chains * _links, ElementMeshes.Link, SolidLook.GoldChain, "Chains");
        _stakes = AddSolids(_chains, ElementMeshes.Sword, SolidLook.GoldSword, "Stakes");
        _dust = AddSmoke(Math.Max(_chains, Budget.Count(Puffs)), new Color(0.42f, 0.35f, 0.22f), new Color(0.7f, 0.5f, 0.2f));
        _flash = AddFlare(_p, 2f);
        _sparks = AddSparks(Sparks);
        _light = AddLight(_p.Light, radius + 2.5f);
        if (_light != null) _light.Position = new Vector3(0, 1.3f, 0);
    }

    public override float Life => End;

    public override void Tick(float t)
    {
        if (!_placed && Root.IsInsideTree()) { _placed = true; _ground = SampleGround(12, _radius + 0.5f); }
        if (!_locked && t >= Lock) { _locked = true; NativeVfxJuice.Shake(Root, 0.05f); }
        _chain.Clear(); _stakes.Clear(); _sparks.Clear(); _dust.Clear();
        _dust.Material.SetShaderParameter(Interned.Name("clock"), t);
        float since = t - Lock, flash = since < 0 ? 0 : MathF.Exp(-since * 7), sink = Smooth((t - Release) / (End - Release));
        for (int c = 0; c < _chains; c++) Chain(c, t, since, flash, sink);
        var hub = new Vector3(0, 0.75f, 0);
        _flash.Node.Position = hub;
        _flash.Show(1f + 0.7f * Sat(since / 0.15f), 0.75f * flash);
        if (since > 0) Burst(hub, since);
        if (_light != null) _light.LightEnergy = (0.7f * Smooth(t / 0.15f) + 3f * flash) * (1 - sink);
        _chain.Flush(); _stakes.Flush(); _sparks.Flush(); _dust.Flush();
    }

    private void Chain(int c, float t, float since, float flash, float sink)
    {
        var rng = new VfxStream(Seed, 60 + c);
        float a = (c + 0.3f * (rng.Next() - 0.5f)) * MathF.Tau / _chains, x = MathF.Cos(a) * _radius, z = MathF.Sin(a) * _radius;
        var foot = new Vector3(x, _ground?.At(x, z) ?? 0, z);
        float plant = Smooth(t / 0.08f);
        var tilt = new Basis(new Vector3(MathF.Sin(a), 0, -MathF.Cos(a)), 0.3f) * new Basis(Vector3.Up, -a + MathF.PI / 2);
        _stakes.Emit(new Transform3D(tilt.Scaled(Vector3.One * 1.05f), foot + Vector3.Up * (-0.2f + 1.6f * (1 - plant) - 1.2f * sink)), new Color(rng.Next(), 0.5f + 2f * flash, 1, 0));
        float puff = 0.5f + 0.9f * t;
        _dust.Emit(foot + Vector3.Up * 0.25f, puff, puff, new Color(rng.Next(), 0.45f * plant * (1 - Smooth(t / 0.9f)), Sat(t), 0));

        // Cung Bézier bậc hai: đỉnh cung cao lúc quăng, hạ xuống thành đường căng lúc khoá, rung tắt dần sau đó.
        float cast = Smooth(t / Throw), taut = Smooth((t - Throw * 0.6f) / (Lock - Throw * 0.6f));
        float twang = since > 0 ? 0.1f * MathF.Exp(-since * 6) * MathF.Sin(since * 55 + c) : 0;
        var start = foot + Vector3.Up * 0.78f;
        var end = new Vector3(MathF.Cos(a) * 0.12f, 0.75f, MathF.Sin(a) * 0.12f);
        var mid = start.Lerp(end, 0.5f) + Vector3.Up * (3.4f * (1 - taut) - 0.1f * taut + twang);
        Vector3 At(float u) => start * ((1 - u) * (1 - u)) + mid * (2 * u * (1 - u)) + end * (u * u);
        for (int i = 0; i < _links; i++)
        {
            float u = (i + 0.5f) / _links;
            if (u > cast) break;
            var p = At(u);
            var d = (At(MathF.Min(1, u + 0.02f)) - At(MathF.Max(0, u - 0.02f))).Normalized();
            // Mắt lẻ xoay 90° quanh trục xích để móc vào mắt chẵn.
            var side = d.Cross(Vector3.Up).Normalized();
            var up = side.Cross(d);
            var basis = i % 2 == 0 ? new Basis(side, up, -d) : new Basis(up, -side, -d);
            _chain.Emit(new Transform3D(basis.Scaled(Vector3.One * LinkHalf), p - Vector3.Up * 1.2f * sink), new Color(u, 0.25f + 1.8f * flash, 1, 0));
        }
    }

    private void Burst(Vector3 hub, float since)
    {
        if (since > 0.6f) return;
        int n = Budget.Count(Sparks);
        var rng = new VfxStream(Seed, 8);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.39996f, v = 1.6f + 3.2f * rng.Next(), up = 1 + 3 * rng.Next();
            var d = new Vector3(MathF.Cos(a) * v, up - 9.8f * since, MathF.Sin(a) * v);
            var p = hub + new Vector3(d.X * since, up * since - 4.9f * since * since, d.Z * since);
            if (p.Y > 0) _sparks.Emit(p, d, 0.013f, 0.11f, i % 3 == 0 ? _p.Core : _p.Spark, 1.5f * (1 - since / 0.6f));
        }
    }
}