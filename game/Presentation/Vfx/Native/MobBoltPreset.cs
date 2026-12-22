using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Chất liệu đòn đánh xa của quái.</summary>
public enum MobBolt { Venom, Shadow, Fire, Wind, Frost, Arrow, Glaive, Boulder }

/// <summary>
/// Đạn đánh thường của quái: gốc ở đầu đạn, bay theo +X. Vệt sau lưng tính theo quãng đã bay (<see cref="Travelled"/>)
/// nên không mọc xuyên qua người bắn.
/// </summary>
public sealed class MobBoltPreset : MobAttackPreset
{
    public static readonly SolidLook Ice = new(new("a9cfe0"), new("dcf1f7"), new("d8f6ff"), 0.35f, 0.12f, 3f, 0.2f);
    public static readonly SolidLook Steel = new(new("9aa0a4"), new("5d5148"), new("f3f6f8"), 0.8f, 0.3f, 4f);
    private static readonly SolidLook Wood = new(new("6b4a2c"), new("8c6a42"), new("8c6a42"), 0f, 0.85f, 6f);
    private static readonly SolidLook Fletch = new(new("b9b2a2"), new("7d7466"), new("b9b2a2"), 0f, 0.8f, 5f);

    private readonly MobBolt _kind;
    private readonly SolidBatch? _solid, _tip, _tail, _core, _comet;
    private readonly BillboardBatch? _mist, _bubbles;
    private readonly SolidBatch? _qi;
    private readonly SparkBatch? _dust;

    /// <summary>Quãng đường đã bay (mét) và tốc độ, do nơi điều khiển đường bay đặt mỗi khung.</summary>
    public float Travelled { get; set; }
    public float Speed { get; set; } = 14;

    public MobBoltPreset(MobBolt kind)
    {
        _kind = kind;
        switch (kind)
        {
            case MobBolt.Venom:
                _solid = Solids(18, ElementMeshes.Drop, PoisonDrop, "Venom");
                _core = Cores(1, BoltLook.Venom);
                _comet = Comets(3, BoltLook.Venom);
                _bubbles = Bubbles(5);
                break;
            case MobBolt.Shadow:
                _core = Cores(1, BoltLook.Shadow);
                _comet = Comets(4, BoltLook.Shadow);
                _mist = Mist(7, new("12141b"), new("3d4c57"));
                _dust = Dust(16);
                break;
            case MobBolt.Fire:
                _core = Cores(1, BoltLook.Fire);
                _comet = Comets(4, BoltLook.Fire);
                _mist = Mist(5, new("2a2320"), new("a8481a"));
                _dust = Dust(26);
                break;
            case MobBolt.Wind:
                _qi = Qi(4, QiLook.Dew, 0.42f);
                _comet = Comets(2, BoltLook.Air, hollow: true);
                _dust = Dust(14);
                break;
            case MobBolt.Frost:
                _solid = Solids(10, ElementMeshes.Spike, Ice, "Ice");
                _comet = Comets(3, BoltLook.Frost, hollow: true);
                _dust = Dust(14);
                break;
            case MobBolt.Arrow:
                _solid = Solids(1, GuMeshes.Strand, Wood, "Shaft");
                _tip = Solids(1, ElementMeshes.Spike, Steel, "Head");
                _tail = Solids(3, ElementMeshes.Leaf, Fletch, "Fletching");
                _comet = Comets(1, BoltLook.Air, hollow: true);
                _dust = Dust(8);
                break;
            case MobBolt.Glaive:
                _solid = Solids(3, GuMeshes.Talon, Steel, "Blades");
                _qi = Qi(3, MobHitPreset.SteelQi, 0.3f, sweep: true);
                break;
            case MobBolt.Boulder:
                _solid = Solids(1, ElementMeshes.Rock, SolidLook.Stone, "Boulder");
                _comet = Comets(3, BoltLook.Dust, hollow: true);
                _tail = Solids(8, ElementMeshes.Rock, Soil, "Grit");
                break;
        }
    }

    public override float Life => 0.4f;

    protected override void Draw(float t)
    {
        float born = Smooth(t / 0.08f);
        var rng = new VfxStream(Seed, 11);
        switch (_kind)
        {
            case MobBolt.Venom: Venom(t, born, rng); break;
            case MobBolt.Shadow: Shadow(t, born, rng); break;
            case MobBolt.Fire: Fire(t, born, rng); break;
            case MobBolt.Wind: Wind(t, born, rng); break;
            case MobBolt.Frost: Frost(t, born, rng); break;
            case MobBolt.Arrow: Arrow(born, t, rng); break;
            case MobBolt.Glaive: Glaive(t, born); break;
            case MobBolt.Boulder: Boulder(t, born, rng); break;
        }
    }

    /// <summary>Điểm trên vệt: k = 0 ở đầu đạn, 1 ở cuối vệt dài length (cắt bớt khi vừa rời miệng).</summary>
    private Vector3 Trail(float k, float length, float spread, float angle)
    {
        float r = spread * MathF.Sqrt(k);
        return new Vector3(-k * Math.Min(length, Travelled), MathF.Cos(angle) * r, MathF.Sin(angle) * r);
    }

    private void Haze(VfxStream rng, float t, int count, float length, float size, float opacity)
    {
        for (int i = 0; i < count; i++)
        {
            float k = (rng.Next() + t * 1.9f) % 1, a = rng.Next() * MathF.Tau;
            _mist!.Emit(Trail(k, length, 0.16f, a), size * (0.6f + 0.8f * k), size * (0.6f + 0.8f * k), new Color(rng.Next(), opacity * (1 - k) * Smooth(k / 0.1f + 0.3f), k, 0));
        }
    }

    private void Motes(VfxStream rng, float t, int count, float length, float spread, Color color, float power)
    {
        for (int i = 0, n = Budget.Count(count); i < n; i++)
        {
            float k = (rng.Next() + t * 2.3f) % 1, a = rng.Next() * MathF.Tau + t * 2;
            _dust!.Emit(Trail(k, length, spread, a), Vector3.Right, 0.012f, 0.05f, color, power * (1 - k));
        }
    }

    // Cục nọc nhớt: khối chính méo qua lại, giọt nhỏ bám quanh, giọt rời rơi dần xuống đất phía sau.
    private void Venom(float t, float born, VfxStream rng)
    {
        float w = MathF.Sin(t * 21 + Seed % 7);
        Ball(_core!, Vector3.Zero, new Vector3(0.23f + 0.03f * w, 0.16f - 0.02f * w, 0.17f) * born, Seed % 97 / 97f, 1.15f);
        for (int i = 0; i < 5; i++)
        {
            float a = rng.Next() * MathF.Tau + t * (5 + 3 * rng.Next()), s = (0.09f + 0.07f * rng.Next()) * born;
            _solid!.Emit(new Transform3D(Basis.FromScale(Vector3.One * s), new Vector3(-0.12f - 0.16f * rng.Next(), MathF.Cos(a) * 0.17f, MathF.Sin(a) * 0.17f)), new Color(rng.Next(), 0.3f, 1, 0));
        }
        for (int i = 0; i < 12; i++)
        {
            float age = (rng.Next() + t * 1.7f) % 1 * 0.55f, back = age * Speed * 0.5f, side = (rng.Next() - 0.5f) * 0.9f;
            float s = (0.045f + 0.05f * rng.Next()) * (1 - age / 0.6f);
            if (back > Travelled) continue;
            _solid!.Emit(new Transform3D(Basis.FromScale(new Vector3(s * 1.5f, s, s)), new Vector3(-0.15f - back, -4.6f * age * age, side * age)), new Color(rng.Next(), 0.25f, 1, 0));
        }
        Shroud(_comet!, 3, 0.3f * born, Math.Min(1.5f, Travelled + 0.3f), 0.85f, Seed % 97 / 97f);
        for (int i = 0; i < 5; i++)
        {
            float k = (rng.Next() + t * 1.3f) % 1, s = 0.08f + 0.09f * rng.Next();
            _bubbles!.Emit(Trail(k, 1.3f, 0.22f, rng.Next() * MathF.Tau) + Vector3.Up * (0.15f * k), s, s, new Color(rng.Next(), born, k, 0));
        }
    }

    private void Shadow(float t, float born, VfxStream rng)
    {
        Ball(_core!, Vector3.Zero, Vector3.One * (0.17f * born), Seed % 97 / 97f, 0.9f);
        Shroud(_comet!, 4, 0.4f * born, Math.Min(2.2f, Travelled + 0.3f), 0.95f, Seed % 97 / 97f);
        Haze(rng, t, 7, 2.3f, 0.5f, 0.45f * born);
        Motes(rng, t, 16, 2.2f, 0.26f, new("9fb4b8"), 0.7f * born);
    }

    private void Fire(float t, float born, VfxStream rng)
    {
        Ball(_core!, Vector3.Zero, Vector3.One * (0.2f * born), Seed % 97 / 97f, 1.5f);
        Shroud(_comet!, 4, 0.42f * born, Math.Min(1.9f, Travelled + 0.3f), 1, Seed % 97 / 97f);
        Haze(rng, t, 5, 2.6f, 0.45f, 0.3f * born);
        // Tàn lửa xoáy quanh lõi rồi tụt lại phía sau.
        for (int i = 0, n = Budget.Count(26); i < n; i++)
        {
            float k = (t * 1.6f + i * 0.618f) % 1, a = t * 7 + i * 2.39996f, r = 0.17f + 0.2f * k;
            _dust!.Emit(new Vector3(-k * Math.Min(2.1f, Travelled), MathF.Cos(a) * r, MathF.Sin(a) * r), Vector3.Right, 0.008f, 0.06f + 0.05f * k, i % 2 == 0 ? new("ff9a3a") : new("ffd27a"), 1.9f * (1 - k) * born);
        }
    }

    // Lưỡi gió nghiêng, mỗi viên một góc, đuôi là vài lưỡi mờ dần.
    private void Wind(float t, float born, VfxStream rng)
    {
        float roll = 0.7f + 0.9f * rng.Next();
        for (int i = 0; i < 4; i++)
        {
            // Lưỡi đầu sắc, ba lưỡi sau lệch góc và mờ nhanh: một luồng gió, không phải dãy liềm đều nhau.
            float k = i / 4f, back = Math.Min(Travelled, 0.3f * i * (0.7f + 0.6f * rng.Next()) + 0.05f * MathF.Sin(t * 13 + i));
            Arc(_qi!, new Vector3(-0.75f - back, 0, 0), new Basis(Vector3.Right, roll + 0.75f * i * (rng.Next() - 0.5f)), 0, 2.3f - 0.9f * k, 0.85f - 0.4f * k, 0.1f, (i == 0 ? 1 : 0.42f - 0.3f * k) * born, 0.05f + 0.5f * k, rng.Next());
        }
        Shroud(_comet!, 2, 0.34f * born, Math.Min(1.9f, Travelled + 0.3f), 0.4f, Seed % 97 / 97f);
        Motes(rng, t, 14, 1.9f, 0.42f, new("dbeee8"), 0.6f * born);
    }

    private void Frost(float t, float born, VfxStream rng)
    {
        Shard(_solid!, new Vector3(-0.42f, 0, 0), Vector3.Right, 0.72f * born, 0.55f, 0.3f, 0.35f);
        for (int i = 0; i < 9; i++)
        {
            float k = (rng.Next() + t * 1.5f) % 1, a = rng.Next() * MathF.Tau + t * 4;
            var d = new Vector3(1, 0.5f * MathF.Cos(a * 1.7f), 0.5f * MathF.Sin(a * 1.7f)).Normalized();
            Shard(_solid!, Trail(k, 1.4f, 0.26f, a), d, (0.24f - 0.16f * k) * born, 0.6f, rng.Next(), 0.25f);
        }
        Shroud(_comet!, 3, 0.3f * born, Math.Min(1.9f, Travelled + 0.3f), 0.55f, Seed % 97 / 97f);
        Motes(rng, t, 14, 2, 0.24f, new("e6f8ff"), 1.1f * born);
    }

    private void Arrow(float born, float t, VfxStream rng)
    {
        const float length = 0.95f;
        float spin = t * 9;
        var back = Vector3.Left * length;
        _solid!.Emit(new Transform3D(new Basis(Vector3.Up * 0.016f, Vector3.Right * length * born, Vector3.Forward * -0.016f), back), new Color(0.4f, 0, 1, 0));
        Shard(_tip!, Vector3.Left * 0.05f, Vector3.Right, 0.2f * born, 0.8f, 0.2f, 0.1f);
        for (int i = 0; i < 3; i++)
        {
            float a = spin + i * MathF.Tau / 3;
            var o = new Vector3(0, MathF.Cos(a), MathF.Sin(a));
            _tail!.Emit(new Transform3D(new Basis(Vector3.Right * 0.24f, o * 0.2f, Vector3.Right.Cross(o) * 0.24f), back + Vector3.Right * 0.14f + o * 0.045f), new Color(i * 0.3f, 0, 1, 0));
        }
        Motes(rng, t, 8, 1.6f, 0.05f, new("cfd3cf"), 0.35f * born);
        Shroud(_comet!, 1, 0.085f, Math.Min(2.4f, Travelled + 0.2f), 0.5f * born, Seed % 97 / 97f);
    }

    private void Glaive(float t, float born)
    {
        float spin = -t * 26;
        var tilt = new Basis(Vector3.Right, 0.35f);
        for (int i = 0; i < 3; i++)
        {
            float a = spin + i * MathF.Tau / 3;
            var o = tilt * new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            var up = tilt * Vector3.Up;
            _solid!.Emit(new Transform3D(new Basis(up.Cross(o) * 0.42f, o * 0.42f, up * 0.2f) * Basis.FromScale(Vector3.One * born), Vector3.Zero), new Color(i * 0.3f, 0.15f, 1, 0));
            Arc(_qi!, Vector3.Zero, tilt, a, -1.5f, 0.46f, 0.02f, 0.55f * born, 0.15f, i * 0.31f);
        }
    }

    private void Boulder(float t, float born, VfxStream rng)
    {
        _solid!.Emit(Tumble(Vector3.Zero, 0.62f * born, 0.37f, t, 6), new Color(0.4f, 0, 1, 0));
        for (int i = 0; i < 8; i++)
        {
            float k = (rng.Next() + t * 1.6f) % 1;
            _tail!.Emit(Tumble(Trail(k, 1.6f, 0.3f, rng.Next() * MathF.Tau) + Vector3.Down * (0.5f * k * k), 0.09f * (1 - k), rng.Next(), t, 9), new Color(rng.Next(), 0, 1, 0));
        }
        Shroud(_comet!, 3, 0.36f * born, Math.Min(2, Travelled + 0.3f), 0.6f, Seed % 97 / 97f);
    }

    /// <summary>Mảnh nhọn dài length hướng theo dir, gốc ở at.</summary>
    public static void Shard(SolidBatch batch, Vector3 at, Vector3 dir, float length, float girth, float seed, float glow)
    {
        if (length < 0.01f) return;
        var y = dir.Normalized();
        var x = y.Cross(Mathf.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        batch.Emit(new Transform3D(new Basis(x * length * girth, y * length, x.Cross(y) * length * girth), at), new Color(seed, glow, 1, 0));
    }
}
