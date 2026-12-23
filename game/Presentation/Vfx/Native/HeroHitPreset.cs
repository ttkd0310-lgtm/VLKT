using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Đòn tay của nhân vật chạm người (gốc ở ngực nạn nhân, hướng đánh lấy từ <see cref="GuPreset.SetSource"/>). Lặp mỗi nhát đánh thường nên ngắn,
/// không loé, không rung. Vuốt, tên, gió, mực dùng chung hình đã có; xem <see cref="For"/>.
/// </summary>
public sealed class HeroHitPreset : MobAttackPreset
{
    private enum Shape { Slash, Thrust, Blunt, Palm, DragonClaw }

    private const float Skin = 0.42f, Floor = -1.15f;
    private static readonly BoltLook Force = new(new("4d4030"), new("9a8361"), new("d6c29a"), new("f6ecd2"), 0.55f);
    private static readonly BoltLook Gold = new(new("55310c"), new("b27c2e"), new("e6bd6c"), new("fdf0cb"), 0.45f);

    private readonly Shape _shape;
    private readonly float _roll;
    private readonly bool _flip;
    private readonly SolidBatch? _slash, _burst, _claws, _drops;
    private readonly SparkBatch? _dust;

    private HeroHitPreset(Shape shape)
    {
        _shape = shape;
        var r = new VfxStream(Seed, 1);
        _roll = 0.35f + 0.6f * r.Next();
        _flip = r.Next() < 0.5f;
        if (shape is Shape.Slash or Shape.Thrust or Shape.Blunt or Shape.DragonClaw)
        {
            _slash = Shaded(3, SongMeshes.Arc, SlashTrail.Shader, "Slash", 2);
            SlashTrail.Paint(_slash, shape switch { Shape.Blunt => SlashLook.Bone, Shape.DragonClaw => SlashLook.Amber, _ => SlashLook.Steel });
        }
        if (shape is Shape.Slash or Shape.Thrust or Shape.DragonClaw) _drops = Solids(8, ElementMeshes.Drop, BloodDrop, "Blood");
        if (shape is Shape.Blunt or Shape.Palm or Shape.DragonClaw) _burst = Bursts(6, shape == Shape.Blunt ? Force : Gold);
        if (shape == Shape.DragonClaw)
        {
            _claws = Shaded(4, GuMeshes.Claw, GuShaders.Claw, "Claws", 3);
            _claws.Material.SetShaderParameter("core", new Color("3b1c08"));
            _claws.Material.SetShaderParameter("rim", new Color("eec27a"));
        }
        if (shape is Shape.Slash or Shape.Thrust) _dust = Dust(12);
    }

    /// <summary>Hình trúng đòn đánh thường theo loại vũ khí của nhánh.</summary>
    public static NativePreset For(HeroStrike strike) => strike switch
    {
        HeroStrike.Slash => new HeroHitPreset(Shape.Slash),
        HeroStrike.Thrust => new HeroHitPreset(Shape.Thrust),
        HeroStrike.Blunt => new HeroHitPreset(Shape.Blunt),
        HeroStrike.Claw => new MobHitPreset(MobHit.Claw),
        HeroStrike.Pierce => new MobHitPreset(MobHit.Arrow),
        HeroStrike.Ink => new BrushHitPreset(gilded: false),
        _ => new MobHitPreset(MobHit.Wind),
    };

    /// <summary>Thất Bảo Thần Chiếu: chưởng lực vàng ấm nổ gọn trên ngực, đẩy xuyên ra sau lưng.</summary>
    public static HeroHitPreset Palm() => new(Shape.Palm);

    /// <summary>Long Trảo Thủ: bốn vuốt rồng cào chéo qua người, bản lớn phủ vùng trúng 1,56 m.</summary>
    public static HeroHitPreset DragonClaw() => new(Shape.DragonClaw);

    public override float Life => _shape is Shape.Slash or Shape.Thrust ? 0.45f : 0.6f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var from = LocalOrigin(Vector3.Left);
        var n = new Vector3(from.X, 0, from.Z);
        n = n.LengthSquared() > 1e-4f ? n.Normalized() : Vector3.Left; // từ nạn nhân về phía người đánh
        var side = Vector3.Up.Cross(n) * (_flip ? -1 : 1);
        var rng = new VfxStream(Seed, 12);
        switch (_shape)
        {
            case Shape.Slash: Swing(t, n, side, 2.1f, 1.25f, 0.62f); break;
            case Shape.Thrust: Pierce(t, n, side); break;
            case Shape.Blunt:
                Swing(t, n, side, 1.5f, 1.2f, 0.75f);
                Bloom(_burst!, t, 0.5f, 5, n * Skin, -n * 0.3f + Vector3.Up * 0.1f, 0.36f, 0.75f, rng);
                break;
            case Shape.Palm:
                Bloom(_burst!, t, 0.42f, 3, n * Skin, n * 0.12f, 0.40f, 0.95f, rng);
                Bloom(_burst!, Math.Max(0, t - 0.05f), 0.5f, 3, -n * 0.45f, -n * 0.9f, 0.34f, t < 0.05f ? 0 : 0.7f, rng);
                break;
            default:
                Rake(t, n, side);
                Swing(t, n, side, 1.9f, 1.55f, 0.8f);
                Bloom(_burst!, t, 0.5f, 4, n * Skin, -n * 0.35f, 0.42f, 0.55f, rng);
                break;
        }
        if (_drops != null)
            for (int i = 0; i < 8; i++)
            {
                var v = n * (0.4f + rng.Next()) + side * ((rng.Next() - 0.2f) * 2.4f) + Vector3.Up * (2.0f * rng.Next() - 0.2f);
                Fling(_drops, n * Skin, v, Math.Max(0, t - 0.04f), (0.028f + 0.022f * rng.Next()) * Smooth((t - 0.04f) / 0.03f) * (1 - Sat(t / Life)), Floor, 0.12f, rng.Next());
            }
        if (_dust != null)
            for (int i = 0, m = Budget.Count(12); i < m; i++)
            {
                var v = side * (1.5f + 2 * rng.Next()) + n * rng.Next() + Vector3.Up * (2.4f * rng.Next() - 0.8f);
                float k = Math.Max(0, t - 0.05f) / (0.12f + 0.16f * rng.Next());
                if (k is > 0 and < 1) _dust.Emit(n * Skin + v * (t - 0.05f), v, 0.007f, 0.08f * (1 - k) + 0.01f, new Color("efe2c6"), 0.9f * (1 - k));
            }
    }

    /// <summary>Một nhát vung ngang chéo: lưỡi đi vòng từ phía người đánh qua trước ngực.</summary>
    private void Swing(float t, Vector3 n, Vector3 side, float span, float radius, float width)
    {
        float k = Sat(t / 0.11f), swept = 1 - (1 - k) * (1 - k);
        var toward = (side * MathF.Cos(_roll) + Vector3.Down * MathF.Sin(_roll)).Normalized();
        for (int i = 0; i < 2; i++)
            SlashTrail.Emit(_slash!, n * (radius + Skin - 0.12f), -n, toward, span, radius * (1 - 0.08f * i), width * (1 - 0.35f * i), swept - 0.08f * i, Smooth((t - 0.12f - 0.02f * i) / 0.26f), 1 - 0.4f * i, (Seed % 23 / 23f + i * 0.31f) % 1);
    }

    /// <summary>Đâm thẳng: hai vệt gần như thẳng chụm vào ngực rồi vọt ra sau lưng.</summary>
    private void Pierce(float t, Vector3 n, Vector3 side)
    {
        float k = Sat(t / 0.09f), gone = Smooth((t - 0.10f) / 0.24f);
        for (int i = 0; i < 2; i++)
            SlashTrail.EmitInto(_slash!, -n * (0.75f - 0.2f * i) + Vector3.Up * 0.05f, side * (i == 0 ? 1 : -1) + Vector3.Up * 0.4f, -n, 0.42f, 5.2f - i, 0.34f - 0.1f * i, k, gone, 1 - 0.35f * i, (Seed % 23 / 23f + i * 0.31f) % 1);
    }

    private void Rake(float t, Vector3 n, Vector3 side)
    {
        var up = (Vector3.Up * MathF.Cos(_roll) - side * MathF.Sin(_roll)).Normalized();
        var x = up.Cross(n);
        for (int i = 0; i < 4; i++)
        {
            float off = i - 1.5f, late = i * 0.018f, len = 1.75f - 0.22f * MathF.Abs(off);
            _claws!.Emit(new Transform3D(new Basis(x * len, up * len, x.Cross(up) * len), n * (Skin + 0.10f - 0.04f * MathF.Abs(off)) + x * (off * 0.30f)),
                new Color(i * 0.23f + 0.1f, 1, Math.Max(0.001f, Sat((t - late) / 0.1f)), Smooth((t - 0.2f - late) / 0.34f)));
        }
    }
}
