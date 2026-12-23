using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Lưỡi đao khí đen bay thẳng theo +X, bề ngang đúng bằng vùng quét. Các lưỡi liên tiếp nghiêng luân phiên trái phải, cao thấp như song đao múa;
/// cross = nhát kết, hai lưỡi dày bắt chéo chữ X.
/// </summary>
public sealed class DeathBladePreset : GuPreset
{
    /// <summary>Bề ngang vùng quét và quãng bay (mét), tốc độ (m/s) theo dữ liệu chiêu.</summary>
    private const float Width = 3.125f, FlySeconds = 10.9375f / 18f;
    private static int _beat;
    private readonly bool _cross;
    private readonly float _roll, _lift;
    private readonly SolidBatch _blades;
    private readonly BillboardBatch _smoke;

    public DeathBladePreset(bool cross)
    {
        _cross = cross;
        int beat = _beat++;
        _roll = (beat % 2 == 0 ? 1 : -1) * (0.42f + 0.12f * (beat % 3));
        _lift = 1.15f + 0.14f * (beat % 3 - 1);
        _blades = Shaded(cross ? 6 : 3, ElementMeshes.Crescent, CorpseShaders.DarkBlade, "Blades", 2);
        _smoke = Mist(cross ? 34 : 18, CorpseLooks.VoidTint, new("55604f"));
    }

    public override float Life => FlySeconds + 0.05f;

    protected override void Draw(float t)
    {
        float on = Smooth(t / 0.05f), gone = Smooth((t - FlySeconds + 0.1f) / 0.12f);
        if (_cross) { One(0.72f, 1.3f, 3.0f, 0.13f, on, gone, 0); One(-0.72f, 1.3f, 3.0f, 0.61f, on, gone, 3); }
        else One(_roll, _lift, 1.9f, _beat * 0.31f % 1, on, gone, 0);
        int n = _cross ? 34 : 18;
        for (int i = 0; i < n; i++)
        {
            // Đuôi khói xé dọc hai cánh lưỡi, càng xa càng loãng.
            float roll = _cross ? (i % 2 == 0 ? 0.72f : -0.72f) : _roll, side = ((i * 0.618f) % 1 - 0.5f) * 1.8f, k = (i * 0.37f + t * 3.4f) % 1, size = 0.38f + 0.55f * k;
            float back = 0.35f + 0.75f * side * side + Math.Min(1.9f, t * 9) * k;
            _smoke.Emit(new Vector3(-back, (_cross ? 1.3f : _lift) + side * 0.5f * Width * MathF.Tan(roll) * 0.8f, side * 0.5f * Width), size, size, new Color(i * 0.21f % 1, 0.6f * on * (1 - gone) * MathF.Sin(MathF.PI * Sat(0.1f + 0.9f * k)), 0.2f + 0.6f * k, 0));
        }
    }

    private void One(float roll, float lift, float thick, float seed, float on, float gone, int slot)
    {
        for (int i = 0; i < 3; i++)
            CorpseKit.Blade(_blades, new Vector3(-0.3f * i, lift, 0), Vector3.Right, roll, Width / MathF.Cos(roll), (seed + i * 0.17f) % 1, on * (1 - 0.45f * i), Math.Min(1, gone + 0.16f * i), thick);
    }
}

/// <summary>Vết chém đen trên thân người trúng, giọt độc văng theo hướng lưỡi bay.</summary>
public sealed class VenomSlashPreset : GuPreset
{
    private static int _beat;
    private readonly float _slant;
    private readonly SolidBatch _cuts, _drops;
    private readonly BillboardBatch _smoke;

    public VenomSlashPreset()
    {
        _slant = (_beat++ % 2 == 0 ? 1 : -1) * 0.85f;
        _cuts = Shaded(2, GuMeshes.Claw, GuShaders.Claw, "Cuts", 2);
        _cuts.Material.SetShaderParameter("core", new Color("0b0d0c"));
        _cuts.Material.SetShaderParameter("rim", new Color("59654c"));
        _drops = Solids(16, ElementMeshes.Drop, CorpseLooks.Venom, "Drops");
        _smoke = Mist(6, CorpseLooks.VoidTint, new("55604f"));
    }

    public override float Life => 0.6f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var from = LocalOrigin(Vector3.Left);
        var n = new Vector3(from.X, 0, from.Z).Normalized();
        if (n.LengthSquared() < 0.5f) n = Vector3.Left;
        var side = Vector3.Up.Cross(n);
        var up = (Vector3.Up * MathF.Cos(_slant) + side * MathF.Sin(_slant)).Normalized();
        var x = up.Cross(n);
        for (int i = 0; i < 2; i++)
        {
            float len = i == 0 ? 1.75f : 1.05f, open = Sat((t - 0.03f * i) / 0.09f), gone = Smooth((t - 0.2f) / 0.38f);
            _cuts.Emit(new Transform3D(new Basis(x * len * 1.5f, up * len, x.Cross(up) * len), n * 0.3f + x * (0.2f * i)), new Color(0.2f + i * 0.4f, 1, Math.Max(0.001f, open), gone));
        }
        var rng = new VfxStream(Seed, 5);
        for (int i = 0; i < 16; i++)
        {
            float k = rng.Next() - 0.5f, out_ = 1.6f + 2.2f * rng.Next();
            Fling(_drops, up * (k * 1.3f) - n * 0.15f, -n * out_ + side * (rng.Next() - 0.5f) * 2 + Vector3.Up * (0.5f + 1.4f * rng.Next()), t - 0.03f, 0.055f * (1 - Sat(t / 0.6f)), -1.15f, 0.2f, i * 0.07f);
        }
        for (int i = 0; i < 6; i++)
        {
            float k = Sat(t / 0.5f), size = 0.35f + 0.4f * k;
            _smoke.Emit(up * ((i / 5f - 0.5f) * 1.2f) + n * 0.3f - n * 0.5f * k, size, size, new Color(i * 0.19f, 0.55f * (1 - k) * Smooth(t / 0.05f), k, 0));
        }
    }
}

/// <summary>Âm Phong Bát Diện: vết chém đen còn hở trên thân, mỗi giây một nhịp khói đen rỉ ra rồi loãng.</summary>
public sealed class SeepingCutPreset : BodyPreset
{
    private readonly SolidBatch _cut;
    private readonly BillboardBatch _smoke;

    public SeepingCutPreset()
    {
        _cut = Shaded(2, GuMeshes.Claw, GuShaders.Claw, "Cut", 2);
        _cut.Material.SetShaderParameter("core", new Color("0b0d0c"));
        _cut.Material.SetShaderParameter("rim", new Color("39422f"));
        _smoke = Mist(18, CorpseLooks.VoidTint, new("55604f"));
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        for (int c = 0; c < 2; c++)
        {
            float a = Seed % 7 + c * 2.6f, h = 0.62f - 0.12f * c, beat = t % 1, slant = c == 0 ? 0.8f : -0.7f, len = (0.42f - 0.08f * c) * BodyHeight;
            var n = Radial(a, 0, 1);
            var side = Vector3.Up.Cross(n);
            var up = (Vector3.Up * MathF.Cos(slant) + side * MathF.Sin(slant)).Normalized();
            var x = up.Cross(n);
            var at = Skin(a, h, 0.03f);
            _cut.Emit(new Transform3D(new Basis(x * len, up * len, x.Cross(up) * len), at), new Color(0.2f + 0.5f * c, 0.95f * shown, 1, 0.8f * (1 - shown)));
            for (int i = 0; i < 9; i++)
            {
                float k = beat * 1.15f - 0.03f * i;
                if (k is <= 0 or >= 1) continue;
                float along = (i / 8f - 0.5f) * 0.8f * len, size = (0.07f + 0.17f * k) * BodyHeight;
                _smoke.Emit(at + up * along + n * (0.1f + 0.3f * k) + Vector3.Up * (0.45f * k), size, size, new Color(i * 0.23f % 1, 0.55f * shown * MathF.Sin(MathF.PI * MathF.Sqrt(k)), k * 0.8f, 0));
            }
        }
    }
}
