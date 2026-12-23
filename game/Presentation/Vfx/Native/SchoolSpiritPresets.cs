using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Anh Hùng Khí (cả đội): hào khí từ đất dựng lên quanh người như áo choàng căng gió, cứ vài giây một đợt khí cuộn từ chân lên vai rồi tan.
/// </summary>
public sealed class HeroSpiritPreset : BodyPreset
{
    private const float Beat = 2.6f;
    private static readonly SlashLook Valor = new(new("5a200c"), new("c67a34"), new("fbe3b8"), 0.05f, 0.45f);
    private readonly SolidBatch _cloak, _surge;

    public HeroSpiritPreset()
    {
        _cloak = Shaded(3, SongMeshes.Arc, SlashTrail.Shader, "Cloak", 2);
        _surge = Shaded(4, SongMeshes.Arc, SlashTrail.Shader, "Surge", 2);
        SlashTrail.Paint(_cloak, Valor);
        SlashTrail.Paint(_surge, Valor);
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        float h = BodyHeight, around = Girth(0.5f);
        // Áo choàng khí: ba dải dài ôm lệch tầng từ hông lên vai, trôi chậm.
        for (int i = 0, n = Amount(3); i < n; i++)
        {
            float a = -t * 0.9f + i * 2.1f;
            var mid = (Radial(a, 0, 1) + Vector3.Up * 0.18f * MathF.Sin(t * 0.8f + i)).Normalized();
            SlashTrail.Emit(_cloak, Vector3.Up * h * (0.36f + 0.17f * i), mid, Radial(a - MathF.PI / 2, 0.25f, 1), 3.3f, around + 0.32f, 0.24f * h, 1, 0, 0.5f * shown, i * 0.31f);
        }
        // Mỗi nhịp hai luồng đối nhau xoắn từ chân vượt qua đầu.
        float beat = t % Beat;
        int turn = (int)(t / Beat);
        for (int i = 0, n = Amount(4); i < n; i++)
        {
            float late = 0.14f * (i / 2), k = Sat((beat - late) / 1.1f), up = 1 - (1 - k) * (1 - k);
            if (k is <= 0 or >= 1) continue;
            float a = i % 2 * MathF.PI + turn * 1.3f + 3.6f * up;
            SlashTrail.Emit(_surge, Vector3.Up * h * (0.02f + 1.02f * up - 0.12f * (i / 2)), Radial(a, 0, 1), Radial(a + MathF.PI / 2, 0.34f, 1).Normalized(), 2.9f, around + 0.62f - 0.28f * up, 0.34f * h, Sat(k * 5), Smooth((k - 0.45f) / 0.55f), 0.95f * shown, (i * 0.27f + turn * 0.13f) % 1);
        }
    }
}

/// <summary>
/// Huyễn Thần Quyết: khí lướt quanh thân theo ba mặt phẳng lệch nhau; chốc chốc tách ra hai vệt bóng sang hai bên như người vừa lách khỏi đòn.
/// </summary>
public sealed class PhantomSpiritPreset : BodyPreset
{
    private const float Step = 1.4f;
    private static readonly QiLook Phantom = new(new("43202c"), new("bb7a6c"), new("fbe9dc"));
    private readonly SolidBatch _orbit, _slip;

    public PhantomSpiritPreset()
    {
        _orbit = Qi(3, Phantom, 0.20f, sweep: true, name: "Orbit");
        _slip = Shaded(6, SongMeshes.Arc, SlashTrail.Shader, "Slip", 2);
        SlashTrail.Paint(_slip, new SlashLook(new("43202c"), new("b67668"), new("fdeee2"), 0.1f, 0.6f));
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        float h = BodyHeight;
        for (int i = 0, n = Amount(3); i < n; i++)
            Arc(_orbit, Vector3.Up * h * (0.34f + 0.19f * i), Basis.FromEuler(new Vector3(0.42f * MathF.Cos(i * 2.1f), 0, 0.42f * MathF.Sin(i * 2.1f))), t * (3.0f + 0.5f * i) + i * 2.1f,
                3.0f, Girth(0.6f) + 0.36f, 0.08f * h, 0.5f * shown, 0, i * 0.37f);
        float age = t % Step;
        int turn = (int)(t / Step);
        if (age > 0.75f) return;
        float face = turn * 2.4f, open = 1 - MathF.Exp(-age * 9);
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 3; i++)
            {
                // Bóng người nghiêng: ba vệt dựng đứng từ vai xuống gối, càng ra ngoài càng nhạt.
                var outward = Radial(face, 0, side);
                float late = 0.05f * i, k = Sat((age - late) / 0.16f);
                var centre = outward * (0.25f + (0.45f + 0.26f * i) * open - h * 0.55f) + Vector3.Up * h * 0.52f;
                SlashTrail.Emit(_slip, centre, outward, Vector3.Down, 1.45f, h * 0.55f, 0.40f * h, k, Smooth((age - 0.2f - late) / 0.5f), (0.95f - 0.22f * i) * shown, (turn * 0.23f + i * 0.31f + side * 0.1f + 1) % 1);
            }
    }
}

/// <summary>Phong Hoa Thiên Diệp: gió cuốn lá và cánh hoa chậm rãi khắp vùng làm chậm, thưa ở xa để không che trận; quanh người lá bay dày hơn.</summary>
public sealed class BlossomWindPreset : BodyPreset
{
    private const int Far = 96, Near = 16, Winds = 6;
    private static readonly PlumeLook Leaf = new(new("5d7f5e"), new("86a274"), new("b9c79a"), new("e6efd2"));
    private readonly float _radius;
    private readonly SolidBatch _wind, _petals, _leaves;
    private Func<float, float, float>? _ground;
    private Vector3 _groundAt;

    public BlossomWindPreset(float radius)
    {
        _radius = radius;
        _wind = Qi(Winds, QiLook.Dew, 0.16f, sweep: true, name: "Wind");
        _petals = Plumes(Far + Near, SongMeshes.Petal, PlumeLook.Peach, "Petals");
        _leaves = Plumes(Far + Near, SongMeshes.Petal, Leaf, "Leaves");
    }

    protected override float Outro => 0.8f;

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        if (!Root.IsInsideTree()) return;
        if (_ground == null || _groundAt.DistanceTo(Root.GlobalPosition) > 0.8f) { _ground = GroundNow(12, _radius); _groundAt = Root.GlobalPosition; }
        float open = Smooth(t / 0.9f);
        for (int i = 0; i < Winds; i++)
        {
            float cycle = 3.2f, k = (t / cycle + i / (float)Winds) % 1, r = _radius * (0.25f + 0.72f * k) * open;
            Arc(_wind, Vector3.Up * (0.7f + 0.25f * (i % 3)), Basis.FromEuler(new Vector3(0.04f, 0, 0.05f)), i * 2.4f + 1.6f * k + t * 0.35f, 1.15f, r, 0.22f, 0.5f * shown * MathF.Sin(MathF.PI * k), Smooth((k - 0.6f) / 0.4f), i * 0.17f);
        }
        int far = Amount(Budget.Count(Far));
        for (int i = 0; i < far + Near; i++)
        {
            var rng = new VfxStream(Seed, i);
            float seed = rng.Next(), k = (rng.Next() + t * (0.10f + 0.08f * seed)) % 1, start = rng.Next() * MathF.Tau;
            bool near = i >= far;
            // Bung đều theo diện tích: căn bậc hai của số ngẫu nhiên.
            float r = near ? 0.6f + 0.9f * seed : _radius * MathF.Sqrt(0.04f + 0.93f * rng.Next()) * open, a = start + t * (near ? 1.7f : 0.55f) + 0.8f * k;
            var p = Radial(a, 0, r);
            p.Y = _ground(p.X, p.Z) + (near ? 0.2f + BodyHeight * k : 0.25f + 1.9f * MathF.Sin(MathF.PI * k) * (0.4f + 0.6f * seed));
            (i % 5 < 2 ? _leaves : _petals).Emit(Tumble(p, 0.24f + 0.14f * seed, seed, t, 2.1f), new Color(seed, shown * Smooth(MathF.Sin(k * MathF.PI) * 2.2f), 0.1f, 0));
        }
    }
}

/// <summary>Màu mực của Võ Đang: đen thẫm và trắng giấy, không ánh kim.</summary>
internal static class InkLooks
{
    public static readonly SlashLook Dark = new(new("040406"), new("101217"), new("7e858d"), 1f, 0.55f);
    public static readonly SlashLook Pale = new(new("9a9c98"), new("d9dad4"), new("ffffff"), 0.7f, 0.4f);
    public static readonly Color Wash = new("0c0d12"), WashUnder = new("2c3038");
}

/// <summary>Tàn Ảnh Quyết, lúc ẩn đi: ba nét mực quấn từ chân lên đầu xoá dần thân người, mực loang ra rồi tan.</summary>
public sealed class InkVanishPreset : GuPreset
{
    private readonly SolidBatch _strokes, _drops;
    private readonly BillboardBatch _wash;

    public InkVanishPreset()
    {
        _strokes = Shaded(4, SongMeshes.Arc, SlashTrail.Shader, "Strokes", 2);
        SlashTrail.Paint(_strokes, InkLooks.Dark);
        _drops = Solids(16, ElementMeshes.Drop, new SolidLook(new("0c0c10"), new("0c0c10"), new("6d7684"), 0.2f, 0.15f, 2f), "Drops");
        _wash = Mist(30, InkLooks.Wash, InkLooks.WashUnder);
    }

    public override float Life => 1.1f;

    protected override void Draw(float t)
    {
        KeepUpright();
        for (int i = 0; i < 4; i++)
        {
            float age = t - 0.08f * i, k = Sat(age / 0.24f);
            if (age <= 0) continue;
            float turn = i * 1.9f + Seed % 7;
            var mid = Radial(turn, 0.16f, 1).Normalized();
            var toward = (Radial(turn + MathF.PI / 2, 0.22f, 1) - mid * mid.Dot(Radial(turn + MathF.PI / 2, 0.22f, 1))).Normalized();
            SlashTrail.Emit(_strokes, Vector3.Up * (0.3f + 0.48f * i), mid, toward, 4.6f, 0.85f - 0.06f * i, 0.62f, k, Smooth((age - 0.3f) / 0.42f), 0.95f, (i * 0.27f + Seed % 11 / 11f) % 1);
        }
        var rng = new VfxStream(Seed, 3);
        for (int i = 0; i < 30; i++)
        {
            float u = (i + 0.5f) / 30, k = Sat((t - 0.22f * u) / 0.8f), a = i * 2.4f + 1.6f * k, size = 0.55f + 0.5f * rng.Next() + 0.5f * k;
            _wash.Emit(Radial(a, 0.15f + 1.8f * u + 0.35f * k, 0.32f + 0.65f * k * k), size, size, new Color(rng.Next(), 0.85f * Smooth(k * 9) * (1 - Smooth(k)), k, 0));
        }
        for (int i = 0; i < 16; i++)
            Fling(_drops, Vector3.Up * (0.5f + 1.2f * rng.Next()), Radial(rng.Next() * MathF.Tau, 1.2f * rng.Next(), 1.2f + 1.6f * rng.Next()), Math.Max(0, t - 0.2f), t < 0.2f ? 0 : 0.03f + 0.05f * rng.Next(), 0.02f, 0.05f, rng.Next());
    }
}

/// <summary>Tàn ảnh bám người suốt dấu Tàn Ảnh Quyết: khói mực mỏng kéo dưới gối, thỉnh thoảng một nét mực lướt ngang hông.</summary>
public sealed class InkShadowPreset : BodyPreset
{
    private const int Puffs = 14;
    private const float Every = 2.4f;
    private readonly SolidBatch _stroke;
    private readonly BillboardBatch _wash;

    public InkShadowPreset()
    {
        _stroke = Shaded(1, SongMeshes.Arc, SlashTrail.Shader, "Stroke", 2);
        SlashTrail.Paint(_stroke, InkLooks.Dark);
        _wash = Mist(Puffs, InkLooks.Wash, InkLooks.WashUnder);
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        for (int i = 0, n = Amount(Puffs); i < n; i++)
        {
            float phase = i * 0.618f % 1, k = (phase + t * 0.45f) % 1, size = (0.16f + 0.16f * k) * BodyHeight;
            _wash.Emit(Radial(i * 2.4f + 1.2f * k, BodyHeight * (0.06f + 0.26f * k), Girth(0.1f) + 0.12f + 0.16f * k), size, size, new Color(phase, 0.75f * shown * MathF.Sin(MathF.PI * k), k * 0.7f, 0));
        }
        float age = t % Every;
        int turn = (int)(t / Every);
        SlashTrail.Emit(_stroke, Vector3.Up * BodyHeight * 0.5f, Radial(turn * 2.4f, 0, 1), Radial(turn * 2.4f + MathF.PI / 2, 0, 1), 3.4f, Girth(0.5f) + 0.35f, 0.16f * BodyHeight, Sat(age / 0.3f), Smooth((age - 0.35f) / 0.5f), 0.8f * shown, turn * 0.31f % 1);
    }
}

/// <summary>
/// Càn Khôn Quyết, mỗi đòn trong ba đòn (gốc ở tâm đòn): hai nét bút lớn một đen một trắng vung ngược chiều nhau, cong ôm vào nhau, phủ đúng vùng trúng.
/// </summary>
public sealed class InkCleavePreset : GuPreset
{
    private readonly float _radius;
    private readonly SolidBatch _dark, _pale, _drops;
    private readonly BillboardBatch _wash;
    private Func<float, float, float>? _ground;

    public InkCleavePreset(float radius)
    {
        _radius = radius;
        _dark = Shaded(2, SongMeshes.Arc, SlashTrail.Shader, "Dark", 2);
        SlashTrail.Paint(_dark, InkLooks.Dark);
        _pale = Shaded(2, SongMeshes.Arc, SlashTrail.Shader, "Pale", 3);
        SlashTrail.Paint(_pale, InkLooks.Pale);
        _drops = Solids(26, ElementMeshes.Drop, new SolidLook(new("0c0c10"), new("0c0c10"), new("6d7684"), 0.2f, 0.15f, 2f), "Drops");
        _wash = Mist(18, InkLooks.Wash, InkLooks.WashUnder);
    }

    public override float Life => 0.65f;

    protected override void Draw(float t)
    {
        _ground ??= GroundNow(8, _radius);
        var rng = new VfxStream(Seed, 1);
        float turn = rng.Next() * MathF.Tau, slant = 0.35f + 0.3f * rng.Next();
        for (int half = 0; half < 2; half++)
        {
            float a = turn + half * MathF.PI, k = Sat((t - 0.04f * half) / 0.17f), swept = 1 - (1 - k) * (1 - k);
            // Mỗi nét là nửa vòng cung bán kính bằng nửa vùng, hai nét nối đuôi nhau thành chữ S.
            var mid = (Radial(a + MathF.PI / 2, 0, 1) + Vector3.Up * slant).Normalized();
            var toward = Radial(a, 0, 1);
            var centre = Radial(a, 0, _radius * 0.46f) + Vector3.Up * (0.85f + 0.25f * half);
            var batch = half == 0 ? _dark : _pale;
            for (int i = 0; i < 2; i++)
                SlashTrail.Emit(batch, centre, mid, toward, 3.0f, _radius * (0.52f - 0.09f * i), 0.95f - 0.3f * i, swept - 0.08f * i, Smooth((t - 0.22f - 0.03f * i) / 0.36f), 1 - 0.35f * i, (Seed % 17 / 17f + half * 0.41f + i * 0.2f) % 1);
        }
        for (int i = 0; i < 26; i++)
        {
            float u = rng.Next(), a = turn + rng.Next() * MathF.Tau, r = _radius * 0.7f * MathF.Sqrt(u), age = t - 0.1f * u;
            var spot = Radial(a, 0, r);
            float y = _ground(spot.X, spot.Z);
            Fling(_drops, spot with { Y = y + 0.8f }, Radial(a + 1.4f, 1.6f * rng.Next(), 1.5f + 2 * rng.Next()), Math.Max(0, age), age <= 0 ? 0 : 0.04f + 0.06f * u, y, 0.05f, i * 0.037f);
        }
        for (int i = 0; i < 18; i++)
        {
            float k = Sat((t - 0.08f) / 0.55f), a = i * 2.4f, r = _radius * (0.2f + 0.65f * ((i + 0.5f) / 18)), size = 0.55f + 0.6f * k;
            var p = Radial(a + 0.5f * k, 0, r);
            _wash.Emit(p with { Y = _ground(p.X, p.Z) + 0.35f }, size, size, new Color(i * 0.23f % 1, 0.45f * Smooth(k * 8) * (1 - k), k, 0));
        }
    }
}
