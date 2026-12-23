using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Nện đất quanh thú: đất nứt từ chân thú ra, phiến đá bật lên theo làn sóng chạy tới đúng mép vùng, bụi thấp chạy trước.
/// heavy = 0 thì chỉ có bụi và vụn đất (dậm chân), 1 thì có phiến đá và khe nứt.
/// </summary>
public sealed class PetQuakePreset : PetStrikePreset
{
    private const float Front = 0.26f;
    private readonly float _heavy;
    private readonly SolidBatch _slabs, _chips;
    private readonly BillboardBatch _dust;
    private ShaderMaterial? _crack;

    public PetQuakePreset(string unit, float heavy) : base(WaveRadius(unit))
    {
        _heavy = heavy;
        _slabs = Solids(34, ElementMeshes.Spike, SolidLook.Stone, "Slabs");
        _chips = Solids(48, ElementMeshes.Rock, SolidLook.Stone, "Chips");
        _dust = Mist(80, CorpseLooks.DustTint, CorpseLooks.DustUnder);
    }

    public override float Life => 0.95f;

    protected override void Begin()
    {
        if (_heavy <= 0) return;
        _crack = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Fissure), RenderPriority = -1 };
        _crack.SetShaderParameter("seed", Seed % 83 * 0.41f);
        _crack.SetShaderParameter("cell", 1.15f);
        _crack.SetShaderParameter("fluid", new Color("120d08"));
        _crack.SetShaderParameter("sheen", new Color("000000"));
        _crack.SetShaderParameter("damp", new Color("3a2c1c"));
        Root.AddChild(new MeshInstance3D { Name = "Crack", Mesh = CorpseKit.GroundSheet(Ground, Radius * 0.95f, 0.03f), MaterialOverride = _crack, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    protected override void DrawBlow(float t)
    {
        float front = Sat(t / Front), fade = 1 - Smooth((t - 0.45f) / 0.5f);
        _crack?.SetShaderParameter("open", Smooth(t / 0.12f) * (0.5f + 0.5f * fade));
        _crack?.SetShaderParameter("level", 0f);
        _crack?.SetShaderParameter("gain", Smooth(t / 0.05f) * fade);
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 34 && _heavy > 0; i++)
        {
            // Phiến đá mọc theo làn sóng, càng ra xa càng thấp; nghiêng ra ngoài như đất bị hất.
            float u = 0.16f + 0.8f * MathF.Sqrt((i + rng.Next()) / 34f), a = i * 2.4f + rng.Next() * 0.5f, seed = rng.Next(), born = Front * u;
            float rise = Smooth((t - born) / 0.07f) * (1 - Smooth((t - born - 0.22f) / 0.3f));
            float size = (0.7f + 0.8f * seed) * (1.15f - 0.55f * u) * _heavy;
            if (rise < 0.02f) continue;
            float r = u * Radius * 0.96f, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            var up = (Radial(a, 0, 0.55f + 0.5f * u) + Vector3.Up).Normalized();
            var side = up.Cross(Radial(a, 0, 1)).Normalized();
            if (side.LengthSquared() < 0.5f) side = Vector3.Right;
            _slabs.Emit(new Transform3D(new Basis(side * size * 1.35f, up * size * rise, side.Cross(up) * size * 0.8f), new Vector3(x, Ground(x, z) - 0.06f, z)), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 48; i++)
        {
            float u = MathF.Sqrt(rng.Next()), a = rng.Next() * MathF.Tau, seed = rng.Next(), age = t - Front * u, size = 0.05f + 0.13f * rng.Next() * (0.5f + 0.5f * _heavy);
            float up = 2f + 2.6f * rng.Next();
            if (age <= 0 || age * 4.6f > up) continue;
            float r = Math.Min(Radius, u * Radius + age * 0.9f), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _chips.Emit(Tumble(new Vector3(x, Ground(x, z) + up * age - 4.6f * age * age, z), size, seed, age, 9), new Color(seed, 0, 1, 0));
        }
        int n = Math.Max(18, Budget.Count(46));
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.4f, lag = i % 3 == 0 ? 0.45f + 0.35f * rng.Next() : 0.86f + 0.14f * rng.Next(), seed = rng.Next(), size = 0.55f + 0.65f * front + 0.3f * seed;
            float r = Math.Min(Radius - 0.33f * size, Radius * lag * (1 - (1 - front) * (1 - front))), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _dust.Emit(new Vector3(x, Ground(x, z) + 0.16f + 0.35f * seed * front, z), size, size, new Color(seed, 0.5f * Smooth(t / 0.04f) * (1 - Smooth((t - 0.25f) / 0.6f)), Sat(t / 0.9f), 0));
        }
        foreach (var v in Victims)
        {
            float age = t - Front * new Vector2(v.Feet.X - PetAt.X, v.Feet.Z - PetAt.Z).Length() / Radius;
            if (age <= 0) continue;
            float k = Sat(age / 0.4f);
            for (int i = 0; i < 4; i++) _dust.Emit(v.Feet + Radial(i * 1.6f, 0.25f + 0.7f * k, 0.25f + 0.25f * k), 0.5f + 0.5f * k, 0.5f + 0.5f * k, new Color(i * 0.23f, 0.55f * (1 - k), k, 0));
        }
    }
}
