using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Trúng độc của Cương Thi: dịch độc rịn trên người chảy thành giọt, bọt sủi vỡ từng nhịp một giây (nhịp độc), hơi độc mỏng quanh chân.</summary>
public sealed class PetVenomPreset : BodyPreset
{
    private const int Drips = 7, Pops = 8;
    private readonly SolidBatch _drops;
    private readonly BillboardBatch _bubbles, _mist;

    public PetVenomPreset()
    {
        _drops = Solids(Drips, ElementMeshes.Drop, CorpseLooks.Venom, "Drips");
        _bubbles = Bubbles(Pops);
        _bubbles.Material.SetShaderParameter("tint", new Color("8d9a4c"));
        _mist = Mist(9, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        for (int i = 0; i < Drips; i++)
        {
            // Giọt bám da trượt xuống rồi rơi.
            float k = (i * 0.618f + t * 0.7f) % 1, a = i * 2.4f + Seed % 7, h = 0.72f - 0.3f * (i % 3) * 0.5f, slide = Smooth(k / 0.6f) * 0.12f, fall = Math.Max(0, k - 0.6f);
            float size = 0.055f * BodyHeight * Smooth(k / 0.25f) * shown;
            var p = Skin(a, h - slide, 0.01f) + Vector3.Down * (2.6f * BodyHeight * fall * fall * 2);
            if (p.Y > 0.02f && size > 0.005f) _drops.Emit(new Transform3D(Basis.FromScale(new Vector3(size, size * 1.7f, size)), p), new Color(i * 0.15f, 0.08f, 1, 0));
        }
        for (int i = 0; i < Pops; i++)
        {
            float k = (t - 0.07f * i) % 1, a = i * 2.4f + MathF.Floor(t) * 1.3f, size = (0.045f + 0.02f * (i % 3)) * BodyHeight * Smooth(k / 0.3f);
            if (k > 0) _bubbles.Emit(Skin(a, 0.35f + 0.45f * (i * 0.37f % 1), 0.02f), size, size, new Color(i * 0.21f % 1, 0.85f * shown, Sat(k * 3 - 1.4f), 0));
        }
        for (int i = 0; i < 9; i++)
        {
            float k = (i * 0.618f + t * 0.5f) % 1, a = i * 2.4f + 0.7f * k, size = (0.2f + 0.16f * k) * BodyHeight;
            _mist.Emit(Radial(a, (0.08f + 0.25f * k) * BodyHeight, Girth(0.3f) + 0.08f * BodyHeight * k), size, size, new Color(i * 0.13f, 0.6f * shown * MathF.Sin(MathF.PI * k), 0.6f * k, 0));
        }
    }
}
