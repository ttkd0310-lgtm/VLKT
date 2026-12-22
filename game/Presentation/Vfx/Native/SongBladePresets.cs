using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Gồng Tùy Ý Khúc: giữa hai nhịp giọt nước tụ lại trước ngực thành một lưỡi liềm lớn dần; đúng nhịp thì lưỡi bay đi, nước bắn theo.
/// Gốc ở chân người đàn, +X = hướng bắn.
/// </summary>
public sealed class WaterDrawPreset : SongPreset
{
    private const int Gathered = 26, Sprayed = 26;
    private readonly SolidBatch _blade, _drops;
    private float _yaw;
    private int _shots;

    public WaterDrawPreset() : base(0.7f, 1, 0.3f, 0.35f)
    {
        _blade = Shaded(2, StringMeshes.Blade, StringShaders.Blade, "Film", 2);
        _drops = Drops(Budget.Count(Gathered) + Budget.Count(Sprayed));
    }

    protected override void OnBeat() => _shots = 0;

    public override void Shot(Vector3 direction)
    {
        // Chỉ làn đầu của nhịp là hướng chính, các làn sau là quạt đạn phụ.
        if (_shots++ > 0 || !Root.IsInsideTree()) return;
        var d = Root.GlobalBasis.Inverse() * direction;
        _yaw = MathF.Atan2(-d.Z, d.X);
    }

    protected override void Sing(float t)
    {
        float end = t - EndAt, live = end > 0 ? 1 - Smooth(end / 0.25f) : 1, age = t - BeatAt;
        var turn = new Basis(Vector3.Up, _yaw);
        var heart = new Vector3(0.8f, 1.2f, 0);
        float draw = Beats == 0 ? Smooth((t - 0.1f) / 0.55f) : Smooth((age - Interval * 0.12f) / (Interval * 0.8f));
        if (draw > 0.03f)
        {
            float w = 0.5f + 1.3f * draw;
            _blade.Emit(new Transform3D(turn * new Basis(Vector3.Right, 0.35f) * Basis.FromScale(new Vector3(w * 0.45f, 0.16f, w)), turn * heart), new Color(0.4f, 0.95f * draw * live, 0, 0));
            _blade.Emit(new Transform3D(turn * new Basis(Vector3.Right, -0.5f) * Basis.FromScale(new Vector3(w * 0.36f, 0.12f, w * 0.75f)), turn * (heart - Vector3.Right * 0.12f)), new Color(0.8f, 0.6f * draw * live, 0, 0));
        }
        for (int i = 0, n = Budget.Count(Gathered); i < n; i++)
        {
            // Giọt xoáy từ quanh người vào lưỡi nước.
            var rng = new VfxStream(Seed, i);
            float k = (rng.Next() + t * 1.5f) % 1, a = rng.Next() * MathF.Tau + k * 2.6f, r = 1.1f * (1 - k) + 0.1f;
            var at = heart + new Vector3(MathF.Cos(a) * r * 0.5f, MathF.Sin(a) * r * 0.75f, MathF.Sin(a * 1.3f) * r * 0.9f);
            Bead(_drops, turn * at, (0.025f + 0.045f * rng.Next()) * MathF.Sin(k * MathF.PI) * live, rng.Next(), 1.3f);
        }
        if (Beats == 0 || age > 0.6f) return;
        var spray = new VfxStream(Seed + 9, Beats);
        for (int k = 0, n = Budget.Count(Sprayed); k < n; k++)
        {
            var from = turn * (heart + new Vector3(0, 0, (spray.Next() * 2 - 1) * 0.8f));
            var v = turn * new Vector3(1.5f + 4f * spray.Next(), 0.4f + 1.6f * spray.Next(), (spray.Next() - 0.5f) * (_shots > 2 ? 7 : 2));
            Fling(_drops, from, v, age, (0.025f + 0.045f * spray.Next()) * (1 - age / 0.6f), 0, 0.15f, spray.Next());
        }
    }
}

/// <summary>
/// Lưỡi nước của Tùy Ý Khúc: liềm mỏng rộng đúng làn sát thương, mũi là chỗ gây sát thương (gốc nút, +X = hướng bay), kéo theo
/// giọt nước rơi lại phía sau. Hết đường thì vỡ thành giọt văng tiếp.
/// </summary>
public sealed class WaterBladePreset : SongPreset
{
    private const float Lift = 0.95f, Fade = 0.4f;
    private const int Trail = 70;
    private readonly float _width, _speed;
    private readonly SolidBatch _blade, _drops;

    public WaterBladePreset(float width, float speed) : base(1, width / 2, Fade, Fade)
    {
        _width = width; _speed = speed;
        _blade = Shaded(2, StringMeshes.Blade, StringShaders.Blade, "Blade", 2);
        _drops = Drops(Budget.Count(Trail));
    }

    protected override void Sing(float t)
    {
        var ground = GroundNow(6, _width);
        float end = MathF.Max(0, t - EndAt), fly = MathF.Min(t, EndAt), k = end / Fade, on = Smooth(t / 0.06f);
        // Lưỡi mở ra từ ngực người đàn rồi đủ bề rộng sau 0,1 s.
        float w = _width * (0.45f + 0.55f * Smooth(t / 0.1f)), y = ground(0, 0) + Lift, ahead = end * 3.5f;
        if (k < 1)
        {
            _blade.Emit(new Transform3D(Basis.FromScale(new Vector3(w * 0.42f, 0.24f, w)), new Vector3(ahead, y, 0)), new Color(Seed % 97 / 97f, on, k, 0));
            // Lớp nước thứ hai mỏng, hẹp hơn và chậm nửa bước cho lưỡi có chiều sâu.
            _blade.Emit(new Transform3D(new Basis(Vector3.Right, 0.16f) * Basis.FromScale(new Vector3(w * 0.36f, 0.2f, w * 0.72f)), new Vector3(ahead - 0.5f, y - 0.16f, 0)), new Color(Seed % 89 / 89f, on * 0.55f, k, 0));
        }
        int n = Budget.Count(Trail);
        for (int i = 0; i < n; i++)
        {
            // Mỗi giọt rời lưỡi ở một lúc riêng, giữ một phần tốc độ rồi rơi.
            var rng = new VfxStream(Seed, 40 + i);
            float period = 0.42f, clock = t / period + i / (float)n, turnAt = MathF.Floor(clock), age = (clock - turnAt) * period, born = t - age;
            var cast = new VfxStream(Seed + 7, i * 31 + (int)turnAt);
            float s = cast.Next() * 2 - 1, keep = 0.25f + 0.35f * cast.Next(), size = 0.03f + 0.06f * cast.Next();
            if (born < 0 || born > EndAt) continue;
            float moved = _speed * (MathF.Min(t, EndAt) - born), x = -0.8f * s * s - moved + _speed * keep * age;
            float h = y + (0.5f + 1.4f * cast.Next()) * age - 4.9f * age * age;
            float floor = ground(x, 0);
            if (h < floor) continue;
            var dir = new Vector3(_speed * keep, -9.8f * age, 0).Normalized();
            var side = dir.Cross(Vector3.Back);
            float d = size * (1 - age / period * 0.6f);
            _drops.Emit(new Transform3D(new Basis(dir * d * 2.2f, side * d, Vector3.Back * d), new Vector3(x, h, s * w * 0.47f)), new Color(rng.Next(), 0.12f, 1, 0));
        }
    }
}

/// <summary>Lưỡi nước cứa qua người trúng đòn có hướng (Q, D, X): nhát mỏng xuyên theo hướng đánh, giọt văng ra sau lưng. Gắn vào ngực nạn nhân.</summary>
public sealed class WaterCutPreset : SongPreset
{
    private const int Sprays = 20;
    private readonly float _size;
    private readonly SolidBatch _cut, _drops, _crown;

    /// <param name="size">cỡ nhát và tia nước so với Tùy Ý Khúc</param>
    /// <param name="jade">màu khí ngọc (đòn của Phẫn Cầm Chử Hạc) thay cho màu nước</param>
    public WaterCutPreset(float size = 1, bool jade = false) : base(1, 1.5f, 0.2f, 0.2f)
    {
        _size = size;
        _cut = Shaded(2, StringMeshes.Blade, StringShaders.Blade, "Cut", 2);
        _drops = Drops(Budget.Count(Sprays));
        _crown = Shaded(1, ElementMeshes.Tube, ElementVolumeShaders.WaterCrown, "Burst", 1);
        _crown.Material.SetShaderParameter("body", new Color(jade ? "9cc3ad" : "6d9aa3"));
        if (!jade) return;
        _cut.Material.SetShaderParameter("deep", new Color("4f7d69"));
        _cut.Material.SetShaderParameter("mid", new Color("a9cdb9"));
    }

    public override float Life => 0.6f;

    protected override void Sing(float t)
    {
        KeepUpright();
        var d = -LocalOrigin(Vector3.Left);
        d.Y = 0;
        d = d.LengthSquared() > 1e-4f ? d.Normalized() : Vector3.Right;
        var rng = new VfxStream(Seed, 3);
        var aim = new Basis(d, Vector3.Up, d.Cross(Vector3.Up));
        float tilt = (rng.Next() < 0.5f ? -1 : 1) * (0.45f + 0.35f * rng.Next()), run = 1 - MathF.Exp(-t * 11);
        var blade = aim * new Basis(Vector3.Right, tilt) * Basis.FromScale(new Vector3(0.75f, 0.14f, 1.75f) * _size);
        _cut.Emit(new Transform3D(blade, d * (-0.25f + 1.15f * run)), new Color(rng.Next(), 1, Sat((t - 0.08f) / 0.26f), 0));
        // Vành nước bật ra sau lưng theo hướng đạn: miệng vành hướng d.
        float phase = Sat(t / 0.36f);
        if (phase < 1)
            _crown.Emit(new Transform3D(new Basis(aim.Z * 0.42f * _size, d * 1.15f * _size, aim.Y * 0.42f * _size), d * 0.1f), new Color(rng.Next(), 0.9f, 0.12f + 0.88f * phase, 7));
        for (int i = 0, n = Budget.Count(Sprays); i < n; i++)
        {
            var v = d * (2.4f + 4.2f * rng.Next()) + Vector3.Up * (0.4f + 2.4f * rng.Next()) + aim.Z * (rng.Next() - 0.5f) * 3.4f * _size;
            Fling(_drops, d * 0.2f + Vector3.Up * (rng.Next() - 0.5f) * 0.5f, v, t, (0.04f + 0.07f * rng.Next()) * (1 - 0.6f * t / 0.6f), -1.2f, 0.15f, rng.Next());
        }
    }
}
