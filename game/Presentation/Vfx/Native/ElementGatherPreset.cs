using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Tụ khí một hệ khi gồng (gốc ở chân): vật của hệ (tiểu kiếm, giọt nước, lá, lửa, đá) xoáy quanh người, bốc dần từ đất lên ngang ngực,
/// tia sáng cùng màu hút vào, đèn thấp sáng dần. Không vẽ vòng dưới đất. Duy trì tới khi người gọi huỷ.
/// </summary>
public sealed class ElementGatherPreset : NativePreset
{
    private const float WindUp = 1.2f, Reach = 1.15f;
    private const int Sparks = 60;
    private readonly VfxElement _element;
    private readonly NativePalette _p;
    private readonly SolidBatch? _solids;
    private readonly BillboardBatch? _boards;
    private readonly SparkBatch _sparks;
    private readonly OmniLight3D? _light;
    private readonly int _count;

    public ElementGatherPreset(VfxElement element)
    {
        _element = element;
        _p = NativePalette.FiveElements[(int)element];
        _count = element switch { VfxElement.Metal => 7, VfxElement.Wood => 26, VfxElement.Earth => 14, _ => 12 };
        switch (element)
        {
            case VfxElement.Metal: _solids = AddSolids(_count, ElementMeshes.Sword, SolidLook.GoldSword, "Swords"); break;
            case VfxElement.Wood: _solids = AddSolids(_count, ElementMeshes.Leaf, SolidLook.LeafGreen, "Leaves"); break;
            case VfxElement.Earth: _solids = AddSolids(_count, ElementMeshes.Rock, SolidLook.Stone, "Rocks"); break;
            case VfxElement.Fire: _boards = AddBillboards(_count, ElementShaders.Flame, "Flames", 2); break;
            default: _boards = AddBillboards(_count, ElementShaders.Splash, "Jets", 2); break;
        }
        _sparks = AddSparks(Sparks);
        _light = AddLight(_p.Light, 4f);
        if (_light != null) _light.Position = new Vector3(0, 0.25f, 0);
    }

    public override float Life => 1.5f;

    public override void Tick(float t)
    {
        _solids?.Clear(); _boards?.Clear(); _sparks.Clear();
        _solids?.Material.SetShaderParameter(Interned.Name("clock"), t);
        _boards?.Material.SetShaderParameter(Interned.Name("clock"), t + Seed % 31);
        float wind = Sat(t / WindUp), gain = Smooth(t / 0.25f);
        for (int i = 0; i < _count; i++) Item(i, t, wind, gain);
        int n = Budget.Count(Sparks);
        var rng = new VfxStream(Seed, 12);
        for (int i = 0; i < n; i++)
        {
            float k = (rng.Next() + t * 0.95f) % 1, a = rng.Next() * MathF.Tau + k * 2.6f + t;
            float r = 0.2f + 1.7f * (1 - k), h = 0.08f + 1.15f * k * k;
            var p = new Vector3(MathF.Cos(a) * r, h, MathF.Sin(a) * r);
            var d = new Vector3(-MathF.Cos(a) - MathF.Sin(a) * 1.3f, k, -MathF.Sin(a) + MathF.Cos(a) * 1.3f);
            _sparks.Emit(p, d, 0.011f, 0.11f, i % 3 == 0 ? _p.Spark : _p.Edge, gain * (0.3f + 0.4f * wind) * MathF.Sin(k * MathF.PI));
        }
        if (_light != null) _light.LightEnergy = gain * (0.4f + 0.6f * wind) * (0.92f + 0.08f * MathF.Sin(t * 9));
        _solids?.Flush(); _boards?.Flush(); _sparks.Flush();
    }

    private void Item(int i, float t, float wind, float gain)
    {
        var rng = new VfxStream(Seed, 40 + i);
        float seed = rng.Next(), spin = t * (1.4f + 1.8f * wind), a = i * MathF.Tau / _count + spin;
        var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
        switch (_element)
        {
            case VfxElement.Metal:
            {
                // Tiểu kiếm trồi khỏi đất, mũi chúc xuống, chao nhẹ khi quay.
                var basis = new Basis(new Vector3(o.Z, 0, -o.X), 0.22f) * new Basis(Vector3.Up, -a);
                _solids!.Emit(new Transform3D(basis.Scaled(Vector3.One * 0.75f * gain), o * Reach + Vector3.Up * (-0.4f + 0.95f * Smooth(wind) + 0.06f * MathF.Sin(t * 4 + i))),
                    new Color(seed, 0.4f + 1.1f * wind, 1, 0));
                break;
            }
            case VfxElement.Wood or VfxElement.Earth:
            {
                bool leaf = _element == VfxElement.Wood;
                float r = Reach * (0.7f + 0.5f * seed), h = 0.12f + (0.3f + 1.2f * rng.Next()) * Smooth(wind) + 0.08f * MathF.Sin(t * 3 + i);
                float size = (leaf ? 0.17f + 0.08f * seed : 0.13f + 0.14f * rng.Next()) * gain;
                var basis = new Basis(new Vector3(seed, 0.6f, 1 - seed).Normalized(), t * (leaf ? 5f : 2.2f) + i);
                _solids!.Emit(new Transform3D(basis.Scaled(Vector3.One * size), o * r + Vector3.Up * h), new Color(seed, 0.1f + 0.35f * wind, 1, 0));
                break;
            }
            default:
            {
                float h = (0.4f + 0.35f * seed) * gain * (0.6f + 0.7f * wind);
                _boards!.Emit(o * Reach * (0.9f + 0.15f * seed), 0.62f, h, new Color(seed, 0.85f * gain, 0.4f * wind, 0));
                break;
            }
        }
    }
}