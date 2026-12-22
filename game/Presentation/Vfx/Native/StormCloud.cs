using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Đám mây giông trên đầu (biến thể cloud trong combat/sky.js của Eteru): 9 cụm mây xếp theo góc vàng, xoay chậm,
/// bán kính rải sqrt(j/8); lòng mây loé theo nhịp sét; dưới đáy rơi các vệt mưa điện. Gốc toạ độ là tâm đáy mây.
/// </summary>
public sealed class StormCloud
{
    private const int Billows = 9;
    private readonly Node3D _root = new() { Name = "StormCloud" };
    private readonly MeshInstance3D[] _billows;
    private readonly ShaderMaterial[] _mats;
    private readonly float[] _size, _lift, _phase;
    private readonly float _radius;
    private readonly uint _seed;

    public StormCloud(Node3D parent, float height, float radius, uint seed, NativePalette bolt)
    {
        _radius = radius;
        _seed = seed;
        _root.Position = new Vector3(0, height, 0);
        parent.AddChild(_root);
        int n = Math.Max(5, NativeVfxJuice.Budget.Count(Billows));
        _billows = new MeshInstance3D[n];
        _mats = new ShaderMaterial[n];
        _size = new float[n]; _lift = new float[n]; _phase = new float[n];
        var rng = new VfxStream(seed, 23);
        var quad = new QuadMesh { Size = Vector2.One * 2 };
        for (int j = 0; j < n; j++)
        {
            _size[j] = (1.68f + rng.Next() * 0.84f) * radius / 2.65f;
            _lift[j] = 0.36f + rng.Next() * 0.52f;
            _phase[j] = rng.Next() * 10;
            _mats[j] = new ShaderMaterial { Shader = NativeVfxShaders.Get(NativeVfxShaders.Cloud), RenderPriority = 1 };
            _mats[j].SetShaderParameter("glow", bolt.Edge);
            _mats[j].SetShaderParameter("seed", _phase[j] * 3.1f);
            _billows[j] = new MeshInstance3D
            {
                Name = $"Billow{j}", Mesh = quad, MaterialOverride = _mats[j],
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 4f,
            };
            _root.AddChild(_billows[j]);
        }
    }

    /// <summary>gain: độ hiện của mây (0..1). flash: độ loé khi sét giáng (0..1). sparks: vệt mưa điện (toạ độ của nút cha).</summary>
    public void Update(float t, float gain, float flash, SparkBatch sparks, NativePalette bolt)
    {
        _root.Visible = gain > 0.003f;
        if (!_root.Visible) return;
        // Nhịp chớp ngầm trong mây như Eteru: max(0, sin(age·39))^6.
        float pulse = MathF.Pow(Math.Max(0, MathF.Sin(t * 39)), 6) * 0.35f;
        for (int j = 0; j < _billows.Length; j++)
        {
            float a = j * 2.39996f + t * 0.26f;
            float reach = MathF.Sqrt(j / 8f) * _radius * (1 + 0.3f * (1 - gain));
            float s = _size[j] * (0.63f + 0.37f * gain) * 1.42f;
            _billows[j].Position = new Vector3(MathF.Cos(a) * reach, _lift[j] + 0.2f * MathF.Cos(a * 2.3f), MathF.Sin(a) * reach * 0.8f);
            _billows[j].Scale = new Vector3(s, s * 0.62f, s);
            _mats[j].SetShaderParameter(Interned.Name("gain"), gain * 0.94f);
            _mats[j].SetShaderParameter(Interned.Name("flash"), Math.Clamp(flash + pulse * (0.5f + 0.5f * MathF.Sin(_phase[j] + t * 7)), 0, 1));
            _mats[j].SetShaderParameter(Interned.Name("clock"), t + _phase[j]);
        }
        var rng = new VfxStream(_seed, 39);
        int count = NativeVfxJuice.Budget.Count(60);
        var basePos = _root.Position;
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.39996f + t * 0.83f, f = (rng.Next() + t * 1.63f) % 1;
            float d = _radius * 0.95f * MathF.Sqrt(rng.Next());
            var p = basePos + new Vector3(d * MathF.Cos(a), -f * 2.43f, d * MathF.Sin(a));
            sparks.Emit(p, new Vector3(0.08f, -1, 0.014f), 0.007f, 0.13f, bolt.Spark, gain * (1 - f) * 0.7f);
        }
    }
}
