using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Kiểu vết trúng đòn đánh thường của quái: theo chất liệu đạn, hoặc cận chiến bằng vuốt / binh khí.</summary>
public enum MobHit { Venom, Shadow, Fire, Wind, Frost, Arrow, Glaive, Boulder, Claw, Blade }

/// <summary>
/// Đòn đánh thường của quái chạm người (gốc ở ngực nạn nhân). Hướng đánh lấy từ <see cref="GuPreset.SetSource"/>.
/// Nhỏ và ngắn: đòn này lặp liên tục, không loé, không rung.
/// </summary>
public sealed class MobHitPreset : MobAttackPreset
{
    public static readonly QiLook SteelQi = new(new("4f565c"), new("aeb6ba"), new("fbfdff"));
    /// <summary>Mặt trước thân nạn nhân (mét tính từ trục người): vết trúng nằm ngoài da, không chìm trong model.</summary>
    private const float Skin = 0.42f;
    private const float Floor = -1.15f;

    private readonly MobHit _kind;
    private readonly float _slant;
    private readonly bool _flip;
    private readonly SolidBatch? _solid, _drops, _qi, _burst;
    private readonly BillboardBatch? _mist, _bubbles;
    private readonly SparkBatch? _dust;

    public MobHitPreset(MobHit kind)
    {
        _kind = kind;
        var r = new VfxStream(Seed, 1);
        // Luôn nghiêng rõ sang một bên: nhát nằm ngang gần như biến mất khi nhìn từ phía hông.
        _slant = (0.35f + 0.55f * r.Next()) * (r.Next() < 0.5f ? -1 : 1);
        _flip = r.Next() < 0.5f;
        switch (kind)
        {
            case MobHit.Venom:
                _drops = Solids(16, ElementMeshes.Drop, PoisonDrop, "Venom");
                _burst = Bursts(4, BoltLook.Venom);
                _bubbles = Bubbles(7);
                break;
            case MobHit.Shadow:
                _burst = Bursts(5, BoltLook.Shadow);
                _mist = Mist(5, new("12141b"), new("3d4c57"));
                _qi = Qi(3, QiLook.Raven, 0.5f, sweep: true);
                _dust = Dust(18);
                break;
            case MobHit.Fire:
                _burst = Bursts(5, BoltLook.Fire);
                _mist = Mist(4, new("2a2320"), new("a8481a"));
                _dust = Dust(34);
                break;
            case MobHit.Wind:
                _qi = Qi(3, QiLook.Dew, 0.45f, sweep: true);
                _dust = Dust(18);
                break;
            case MobHit.Frost:
                _solid = Solids(14, ElementMeshes.Spike, MobBoltPreset.Ice, "Ice");
                _burst = Bursts(3, BoltLook.Frost);
                _dust = Dust(16);
                break;
            case MobHit.Arrow:
                _drops = Solids(6, ElementMeshes.Drop, BloodDrop, "Blood");
                _dust = Dust(12);
                break;
            case MobHit.Boulder:
                _solid = Solids(12, ElementMeshes.Rock, SolidLook.Stone, "Rubble");
                _burst = Bursts(5, BoltLook.Dust);
                break;
            case MobHit.Claw:
                _solid = Shaded(3, GuMeshes.Claw, GuShaders.Claw, "Claws", 2);
                _solid.Material.SetShaderParameter("core", new Color("3a0a08"));
                _solid.Material.SetShaderParameter("rim", new Color("c9584a"));
                _drops = Solids(9, ElementMeshes.Drop, BloodDrop, "Blood");
                break;
            default: // Glaive, Blade
                _qi = Qi(1, SteelQi, 0.34f, sweep: true);
                _drops = Solids(6, ElementMeshes.Drop, BloodDrop, "Blood");
                _dust = Dust(14);
                break;
        }
    }

    public override float Life => _kind switch
    {
        MobHit.Venom => 0.85f, MobHit.Shadow or MobHit.Frost or MobHit.Boulder => 0.7f, MobHit.Fire => 0.6f, _ => 0.5f,
    };

    protected override void Draw(float t)
    {
        KeepUpright();
        var from = LocalOrigin(Vector3.Left);
        var n = new Vector3(from.X, 0, from.Z);
        n = n.LengthSquared() > 1e-4f ? n.Normalized() : Vector3.Left; // từ nạn nhân về phía quái
        var side = Vector3.Up.Cross(n);
        var rng = new VfxStream(Seed, 12);
        switch (_kind)
        {
            case MobHit.Venom: Venom(t, n, side, rng); break;
            case MobHit.Shadow: Shadow(t, n, rng); break;
            case MobHit.Fire: Fire(t, n, side, rng); break;
            case MobHit.Wind: Wind(t, n, side, rng); break;
            case MobHit.Frost: Frost(t, n, side, rng); break;
            case MobHit.Arrow: Blood(t, n, side, rng, 6); Chips(t, n, side, rng, 12, new("b9ad98"), 0.6f); break;
            case MobHit.Boulder: Rubble(t, n, side, rng); break;
            case MobHit.Claw: Claw(t, n, side); Blood(t, n, side, rng, 9); break;
            default: Blade(t, n, side); Blood(t, n, side, rng, 6); Chips(t, n, side, rng, 14, new("e9c88f"), 1f); break;
        }
    }

    /// <summary>Mảnh / giọt toé ra phía quái rồi rơi.</summary>
    private static Vector3 Spray(Vector3 n, Vector3 side, VfxStream rng, float out_, float up)
        => n * (out_ * (0.35f + rng.Next())) + side * ((rng.Next() - 0.5f) * 2.6f) + Vector3.Up * (up * (rng.Next() - 0.15f));

    private void Blood(float t, Vector3 n, Vector3 side, VfxStream rng, int count)
    {
        for (int i = 0; i < count; i++)
            Fling(_drops!, n * Skin + side * ((rng.Next() - 0.5f) * 0.3f), Spray(n, side, rng, 1.3f, 1.9f), Math.Max(0, t - 0.03f),
                (0.028f + 0.022f * rng.Next()) * Smooth((t - 0.03f) / 0.03f) * (1 - Sat(t / 0.5f)), Floor, 0.12f, rng.Next());
    }

    private void Chips(float t, Vector3 n, Vector3 side, VfxStream rng, int count, Color color, float power)
    {
        for (int i = 0, m = Budget.Count(count); i < m; i++)
        {
            var v = Spray(n, side, rng, 2.4f, 2.6f);
            float life = 0.14f + 0.2f * rng.Next(), k = t / life;
            if (k < 1) _dust!.Emit(n * Skin + v * (2 * Drag(t)) + Vector3.Down * (3 * t * t), v, 0.007f, 0.08f * (1 - k) + 0.01f, color, power * (1 - k));
        }
    }

    private void Puff(float t, Vector3 at, VfxStream rng, int count, float reach, float size, float opacity, float rise)
    {
        for (int i = 0; i < count; i++)
        {
            float a = rng.Next() * MathF.Tau, k = Sat(t / (Life * (0.7f + 0.3f * rng.Next()))), open = 1 - (1 - k) * (1 - k);
            var p = at + Radial(a, 0.35f * (rng.Next() - 0.5f) + rise * k, reach * open);
            float s = size * (0.55f + 0.75f * open);
            _mist!.Emit(p, s, s, new Color(rng.Next(), opacity * (1 - k), k, 0));
        }
    }

    private void Venom(float t, Vector3 n, Vector3 side, VfxStream rng)
    {
        for (int i = 0; i < 16; i++)
            Fling(_drops!, n * Skin, Spray(n, side, rng, 1.5f, 2.6f), t, (0.05f + 0.06f * rng.Next()) * (1 - Sat(t / 0.8f)), Floor, 0.3f, rng.Next());
        // Nọc ngấm vào người: sủi bọt quanh ngực rồi vỡ.
        for (int i = 0; i < 7; i++)
        {
            float a = rng.Next() * MathF.Tau, age = Sat((t - 0.06f - 0.05f * i) / 0.45f), s = (0.07f + 0.1f * rng.Next()) * (0.4f + 0.6f * age);
            if (age is > 0 and < 1) _bubbles!.Emit(Radial(a, 0.6f * (rng.Next() - 0.6f) + 0.25f * age, 0.46f), s, s, new Color(rng.Next(), 1, age, 0));
        }
        Bloom(_burst!, t, 0.55f, 4, n * Skin, n * 0.25f + Vector3.Down * 0.15f, 0.34f, 0.85f, rng);
    }

    private void Shadow(float t, Vector3 n, VfxStream rng)
    {
        Bloom(_burst!, t, 0.6f, 5, n * Skin, n * 0.2f + Vector3.Up * 0.35f, 0.4f, 0.9f, rng);
        Puff(t, n * Skin, rng, 5, 0.5f, 0.85f, 0.45f, 0.35f);
        for (int i = 0; i < 3; i++)
        {
            float k = Sat((t - 0.03f * i) / 0.42f);
            Arc(_qi!, n * (Skin + 0.05f), new Basis(n, i * 0.25f) * new Basis(n.Cross(Vector3.Up).Normalized(), MathF.PI / 2 + 0.3f * (i - 1)), t * 9 + i * 2.1f, 2.2f, 0.28f + 0.5f * k, 0.06f, 0.9f * Smooth(k * 6), k, rng.Next());
        }
        for (int i = 0, m = Budget.Count(18); i < m; i++)
        {
            float a = rng.Next() * MathF.Tau, k = Sat(t / 0.55f);
            _dust!.Emit(Radial(a + 1.6f * k, 0.8f * (rng.Next() - 0.5f) + 0.5f * k, 0.4f + 0.35f * k), Vector3.Up, 0.011f, 0.05f, new("9fb4b8"), 0.8f * (1 - k));
        }
    }

    private void Fire(float t, Vector3 n, Vector3 side, VfxStream rng)
    {
        Bloom(_burst!, t, 0.5f, 5, n * Skin, n * 0.2f + Vector3.Up * 0.4f, 0.44f, 1, rng);
        Puff(t, n * Skin + Vector3.Up * 0.25f, rng, 4, 0.35f, 0.7f, 0.35f, 0.7f);
        Chips(t * 0.7f, n, side, rng, 34, new("ff9a3a"), 2);
    }

    private void Wind(float t, Vector3 n, Vector3 side, VfxStream rng)
    {
        for (int i = 0; i < 3; i++)
        {
            float k = Sat((t - 0.05f * i) / 0.3f), roll = _slant + (i - 1) * 0.95f;
            Cut(_qi!, n, side, roll, i % 2 == 0 != _flip, k, 0.75f - 0.12f * i, 0.8f, rng.Next());
        }
        Chips(t, n, side, rng, 18, new("dbeee8"), 0.7f);
    }

    private void Frost(float t, Vector3 n, Vector3 side, VfxStream rng)
    {
        for (int i = 0; i < 14; i++)
        {
            var v = Spray(n, side, rng, 2, 2.4f);
            var p = n * Skin + v * t + Vector3.Down * (4.6f * t * t);
            if (p.Y > Floor) MobBoltPreset.Shard(_solid!, p, v + Vector3.Down * (9.2f * t), (0.2f + 0.24f * rng.Next()) * (1 - Sat(t / 0.65f)), 0.6f, rng.Next(), 0.3f);
        }
        Bloom(_burst!, t, 0.45f, 3, n * Skin, n * 0.25f + Vector3.Down * 0.1f, 0.3f, 0.4f, rng);
        Chips(t * 0.8f, n, side, rng, 16, new("bfe4f2"), 0.9f);
    }

    private void Rubble(float t, Vector3 n, Vector3 side, VfxStream rng)
    {
        for (int i = 0; i < 12; i++)
        {
            var v = Spray(n, side, rng, 1.8f, 2.8f);
            var p = n * Skin + v * t + Vector3.Down * (4.6f * t * t);
            float s = (0.08f + 0.16f * rng.Next()) * (1 - Smooth((t - 0.4f) / 0.3f));
            if (p.Y > Floor) _solid!.Emit(Tumble(p, s, rng.Next(), t, 8), new Color(rng.Next(), 0, 1, 0));
        }
        Bloom(_burst!, t, 0.65f, 5, n * Skin, n * 0.3f, 0.46f, 0.7f, rng);
    }

    /// <summary>Ba vệt vuốt cào chéo, vệt giữa dài hơn, lộ dần theo tay quét.</summary>
    private void Claw(float t, Vector3 n, Vector3 side)
    {
        var up = (Vector3.Up * MathF.Cos(_slant) + side * MathF.Sin(_slant)).Normalized();
        var x = up.Cross(n) * (_flip ? -1 : 1);
        for (int i = 0; i < 3; i++)
        {
            float late = i * 0.016f, len = 0.98f - 0.17f * MathF.Abs(i - 1);
            float open = Sat((t - late) / 0.09f), gone = Smooth((t - 0.16f - late) / 0.32f);
            _solid!.Emit(new Transform3D(new Basis(x * len, up * len, x.Cross(up) * len), n * (Skin + 0.06f - 0.05f * MathF.Abs(i - 1)) + x * ((i - 1) * 0.19f)),
                new Color(i * 0.27f + 0.1f, 1, Math.Max(0.001f, open), gone));
        }
    }

    private void Blade(float t, Vector3 n, Vector3 side) => Cut(_qi!, n, side, Readable(n, side, _slant), _flip, Sat(t / 0.42f), 0.95f, 1, 0.4f);

    /// <summary>Chọn bên nghiêng mà camera nhìn thấy bản lưỡi, tránh nhát chém chỉ còn là một sợi khi nhìn đúng cạnh.</summary>
    private float Readable(Vector3 n, Vector3 side, float roll)
    {
        if (!Root.IsInsideTree() || Root.GetViewport().GetCamera3D() is not { } cam) return roll;
        float Seen(float r) => Mathf.Abs((side * MathF.Cos(r) + Vector3.Up * MathF.Sin(r)).Cross(n).Dot(cam.GlobalBasis.Z));
        return Seen(roll) >= Seen(-roll) ? roll : -roll;
    }

    /// <summary>Một nhát quét qua thân: tâm cung ở phía quái, lưỡi đi vòng qua ngực người trúng.</summary>
    private static void Cut(SolidBatch batch, Vector3 n, Vector3 side, float roll, bool flip, float k, float radius, float opacity, float seed)
    {
        if (k <= 0) return;
        var z = side * MathF.Cos(roll) + Vector3.Up * MathF.Sin(roll);
        var x = -n;
        float swing = 1 - MathF.Pow(1 - Sat(k * 2.4f), 2), dir = flip ? -1 : 1, span = 0.5f + 1.7f * swing;
        Arc(batch, n * (radius + Skin - 0.08f), new Basis(x, z.Cross(x), z), dir * (1.05f * swing - 0.85f), span * dir, radius, 0.05f, opacity, Smooth((k - 0.4f) / 0.6f), seed);
    }
}
