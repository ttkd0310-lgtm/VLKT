using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Phẫn Cầm Chử Hạc: hai cánh khí trắng ngọc như cánh hạc xoay tít thành bánh xe, đầu cánh đúng mép đường sát thương. Hết đường thì hai cánh
/// khép dựng lên trời rồi tan thành lông. Gốc nút = tâm đòn, +X = hướng bay.
/// </summary>
public sealed class WingWheelPreset : SongPreset
{
    private const float Lift = 1.0f, End = 0.75f;
    private const int Trail = 26, Down = 20;
    private readonly float _half, _speed;
    private readonly SolidBatch _wings, _core, _feathers;
    private readonly OmniLight3D? _light;

    public WingWheelPreset(float width, float speed) : base(1, width / 2, End, End)
    {
        _half = width / 2; _speed = speed;
        _wings = Qi(6, QiLook.Jade, 0.46f, sweep: true, name: "Wings");
        _core = Qi(7, QiLook.Jade, 0.5f, sweep: true, name: "Core");
        _feathers = Plumes(Budget.Count(Trail) + Budget.Count(Down), SongMeshes.Feather, PlumeLook.WhiteDown, "Feathers");
        _light = AddLight(new Color("def2e6"), 7);
    }

    protected override void OnEnd() => NativeVfxJuice.Shake(Root, 0.06f);

    protected override void Sing(float t)
    {
        var ground = GroundNow(6, _half + 1);
        float end = MathF.Max(0, t - EndAt), fly = MathF.Min(t, EndAt), k = end / End, open = 0.35f + 0.65f * Smooth(t / 0.12f), spin = fly * 19 + end * 5;
        var at = new Vector3(end * 2.2f * (1 - 0.5f * k), ground(0, 0) + Lift, 0);
        float raise = Smooth(end / 0.35f);
        for (int side = 0; side < 2; side++)
            for (int layer = 0; layer < 3; layer++)
            {
                // Ba lớp cung lệch nhau như ba hàng lông của một cánh.
                var tilt = new Basis(Vector3.Right, (side == 0 ? 1 : -1) * (0.10f + 1.15f * raise));
                float r = _half * (1 - 0.2f * layer) * open * (1 - 0.25f * raise);
                Arc(_wings, at + Vector3.Up * (0.12f * layer + 1.2f * raise * k), raise > 0 ? tilt : new Basis(Vector3.Right, 0.06f), -spin + side * MathF.PI + layer * 0.22f, -2.3f, r, 0.45f, 1.05f - 0.22f * layer, k, side * 0.4f + layer * 0.17f);
            }
        for (int i = 0; i < 7; i++)
            Arc(_core, at + Vector3.Up * (i - 3) * 0.13f, Basis.FromEuler(new Vector3(0.25f * MathF.Sin(i * 2.1f), 0, 0.25f * MathF.Cos(i * 1.3f))), -spin * 1.4f + i * 0.9f, -3, (0.55f + 0.09f * i) * open, 0.25f, 0.9f, Sat(k * 1.6f), i * 0.13f);
        int n = Budget.Count(Trail);
        for (int i = 0; i < n; i++)
        {
            const float period = 0.5f;
            float clock = t / period + i / (float)n, age = (clock - MathF.Floor(clock)) * period, born = t - age;
            var rng = new VfxStream(Seed + 7, i * 31 + (int)clock);
            if (born < 0 || born > EndAt) continue;
            float z = (rng.Next() * 2 - 1) * _half * 0.9f, seed = rng.Next(), back = _speed * (fly - born) - 3 * age;
            _feathers.Emit(Tumble(new Vector3(-back, at.Y + 0.4f * seed - 0.6f * age, z), 0.4f, seed, age, 6), new Color(seed, 1 - age / period, 0.1f, 0));
        }
        if (end > 0)
            for (int i = 0, m = Budget.Count(Down); i < m; i++)
            {
                var rng = new VfxStream(Seed + 99, i);
                float seed = rng.Next(), a = rng.Next() * MathF.Tau, r = 0.4f + 2.2f * rng.Next() * Smooth(end / 0.4f);
                _feathers.Emit(Tumble(at + Radial(a, 0.6f + 2.2f * rng.Next() * raise - 0.5f * end, r), 0.45f, seed, end, 3), new Color(seed, 1 - Smooth((k - 0.4f) / 0.6f), 0.1f, 0));
            }
        if (_light != null) { _light.Position = at + Vector3.Up; _light.LightEnergy = 0.9f * open * (1 - k); }
    }
}

/// <summary>
/// Bích Hải Tuyệt Âm: một đợt thuỷ triều kình, tường nước cuộn đầu rộng đúng đường sát thương, phía trên ba lưỡi khí nước xếp tầng, bọt tung ngược về sau.
/// Hết đường thì vỡ tung về trước. Gốc nút = mũi sóng, +X = hướng bay.
/// </summary>
public sealed class TideWavePreset : SongPreset
{
    private const float End = 0.55f;
    private const int Spray = 90, Burst = 60, Foam = 9;
    private readonly float _width;
    private readonly SolidBatch _wall, _blades, _drops;
    private readonly BillboardBatch _foam;

    public TideWavePreset(float width) : base(1, width / 2, End, End)
    {
        _width = width;
        _wall = Shaded(3, StringMeshes.Breaker, StringShaders.Breaker, "Wall", 1);
        _blades = Shaded(3, StringMeshes.Blade, StringShaders.Blade, "Blades", 2);
        _drops = Drops(Budget.Count(Spray) + Budget.Count(Burst));
        _foam = Splashes(Foam, new("6f9aa3"), new("eef8f5"));
    }

    protected override void OnEnd() => NativeVfxJuice.Shake(Root, 0.07f);

    protected override void Sing(float t)
    {
        var ground = GroundNow(8, _width / 2 + 1);
        float end = MathF.Max(0, t - EndAt), k = end / End, rise = Smooth(t / 0.22f), w = _width * (0.5f + 0.5f * Smooth(t / 0.18f)), seed = Seed % 97 / 97f;
        float tall = (1.7f + 0.5f * seed) * rise * (1 - 0.5f * k), ahead = end * 3;
        if (k < 1)
        {
            // Bức sóng chính rộng trọn đường, hai đoạn sau thấp hơn cho lưng sóng dày.
            void Wall(float x, float z, float wide, float high, float opacity, float s) =>
                _wall.Emit(new Transform3D(Basis.FromScale(new Vector3(1.5f, high, wide)), new Vector3(ahead + x, ground(x, z), z)), new Color(s, opacity, k, 0));
            Wall(-0.4f, 0, w, tall, 1, seed);
            Wall(-1.0f, -w * 0.12f, w * 0.6f, tall * 0.8f, 0.7f, 0.31f);
            Wall(-1.5f, w * 0.10f, w * 0.5f, tall * 0.55f, 0.55f, 0.57f);
            for (int i = 0; i < 3; i++)
            {
                float wide = w * (1 - 0.17f * i);
                _blades.Emit(new Transform3D(new Basis(Vector3.Back, 0.10f * i) * Basis.FromScale(new Vector3(wide * 0.42f, 0.4f, wide)), new Vector3(ahead - 0.35f * i, ground(0, 0) + tall * (0.35f + 0.33f * i), 0)), new Color(i * 0.3f + 0.1f, (0.95f - 0.15f * i) * rise, k, 0));
            }
            for (int i = 0; i < Foam; i++)
            {
                float z = ((i + 0.5f) / Foam - 0.5f) * w * 0.92f, x = -0.9f - 1.6f * MathF.Pow(2 * z / w, 2);
                _foam.Emit(new Vector3(ahead + x, ground(x, z) - 0.05f, z), 1.5f, tall * (0.75f + 0.25f * MathF.Sin(t * 9 + i * 2)), new Color(i * 0.11f, 0.4f * (1 - k), 0, 0));
            }
        }
        int n = Budget.Count(Spray);
        for (int i = 0; i < n; i++)
        {
            const float period = 0.45f;
            float clock = t / period + i / (float)n, age = (clock - MathF.Floor(clock)) * period;
            var rng = new VfxStream(Seed + 7, i * 31 + (int)clock);
            if (t - age < 0 || t - age > EndAt) continue;
            float z = (rng.Next() - 0.5f) * w * 0.94f, side = 2 * z / w;
            // Gốc nút đang tiến nên giọt rời đầu sóng sẽ lùi về sau so với nút.
            Fling(_drops, new Vector3(-0.3f - 1.2f * side * side, ground(0, z) + tall * (0.6f + 0.4f * rng.Next()), z), new Vector3(-5 + 4 * rng.Next(), 1 + 2.6f * rng.Next(), (rng.Next() - 0.5f) * 1.5f), age, 0.035f + 0.07f * rng.Next(), ground(0, z), 0.15f, rng.Next());
        }
        if (end <= 0) return;
        for (int i = 0, m = Budget.Count(Burst); i < m; i++)
        {
            var rng = new VfxStream(Seed + 99, i);
            float z = (rng.Next() - 0.5f) * _width * 0.94f;
            Fling(_drops, new Vector3(-0.5f, ground(0, z) + tall * rng.Next(), z), new Vector3(2 + 5 * rng.Next(), 1.5f + 3.5f * rng.Next(), (rng.Next() - 0.5f) * 2), end, 0.05f + 0.08f * rng.Next(), ground(0, z), 0.15f, rng.Next());
        }
    }
}
