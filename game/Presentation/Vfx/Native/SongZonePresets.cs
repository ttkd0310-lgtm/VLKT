using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Khung của năm khúc đánh quanh người (W, E, R, F, T): khí kình âm ỉ quanh người đàn, mỗi nhịp các cung khí toả ra với mép sắc dừng đúng bán kính
/// sát thương, và đòn hiện trên từng người trúng ngay ở nhịp đó. Mỗi khúc khác nhau ở màu, số lớp và cách khí chuyển động.
/// </summary>
public abstract class QiSongPreset : SongPreset
{
    protected static readonly Basis Flat = Basis.Identity;
    private readonly float _travel;

    /// <param name="travel">giây để cung khí chạy tới mép</param>
    protected QiSongPreset(float interval, float reach, float travel) : base(interval, reach, 0.35f, 0.6f) => _travel = travel;

    protected override void OnBeat() => NativeVfxJuice.Shake(Root, 0.03f);

    /// <summary>Giây để tới mép: nhịp nhanh thì khí chạy nhanh hơn để các nhịp không chồng lên nhau.</summary>
    protected float Travel => Math.Min(_travel, Interval * 0.7f);

    protected sealed override void Sing(float t)
    {
        if (Root.IsInsideTree()) Root.GlobalBasis = Basis.Identity;
        float live = Smooth(t / 0.5f) * (1 - Smooth((t - EndAt) / 0.3f)), age = t - BeatAt;
        float draw = Beats == 0 ? Smooth(t / Math.Max(0.3f, Interval)) : Smooth((age - Interval * 0.35f) / (Interval * 0.6f));
        Around(t, live, draw, Beats > 0 ? MathF.Exp(-age * 5) : 0);
        if (Beats > 0 && age < Travel + 0.5f) Spread(age, new VfxStream(Seed + 57, Beats));
        float since = t - StruckAt;
        if (since > 0.9f) return;
        for (int i = 0; i < Victims.Count; i++) Hit(Victims[i], since, new VfxStream(Seed + 331, Beats * 32 + i));
    }

    /// <param name="draw">0..1: lấy đà tới nhịp kế tiếp</param>
    /// <param name="flash">1 ngay lúc gảy rồi tắt</param>
    protected abstract void Around(float t, float live, float draw, float flash);
    protected abstract void Spread(float age, VfxStream rng);
    protected abstract void Hit(Vector3 foot, float age, VfxStream rng);

    /// <summary>Mép khí ở tuổi age: bung nhanh rồi chậm lại, dừng đúng Reach. Trả bán kính và phần đã tan.</summary>
    protected (float Radius, float Gone) Front(float age, float from = 0.7f, float fade = 0.35f)
    {
        float k = Sat(age / Travel);
        return (from + (Reach - from) * (1 - MathF.Pow(1 - k, 2.2f)), Sat((age - Travel * 0.7f) / (Travel * 0.3f + fade)));
    }
}

/// <summary>Nguyệt Thực Khúc: khí bạc cong như trăng khuyết treo trên đầu, bị khí đen nuốt dần tới nhịp; mỗi nhịp lưỡi liềm bạc toả ra, hai nhát đen viền bạc chéo qua người trúng, máu bay ngược về trăng.</summary>
public sealed class MoonSongPreset : QiSongPreset
{
    private const int Blades = 9, Blood = 5;
    private readonly SolidBatch _moon, _shade, _blades, _whirl, _cut, _blood;
    private readonly SparkBatch _dust;
    private readonly OmniLight3D? _light;

    public MoonSongPreset(float reach) : base(1.2f, reach, 0.42f)
    {
        _moon = Qi(2, QiLook.Moon, 0.62f, name: "Moon");
        _shade = Qi(2, QiLook.Eclipse, 0.75f, name: "Shade");
        _blades = Qi(Blades * 2, QiLook.Moon, 0.55f, name: "Blades");
        _whirl = Qi(3, QiLook.Moon, 0.35f, sweep: true, name: "Whirl");
        _cut = Qi(MaxVictims * 2, QiLook.Eclipse, 0.45f, sweep: true, name: "Cut");
        _blood = Solids(MaxVictims * Blood, ElementMeshes.Drop, BloodDrop, "Blood");
        _dust = Dust(50);
        _light = AddLight(new Color("dbe6f4"), 7);
    }

    private static readonly Vector3 High = new(0, 3.5f, 0);

    protected override void Around(float t, float live, float draw, float flash)
    {
        // Cung trăng dựng đứng quay mặt về camera.
        var face = Basis.Identity;
        if (Root.IsInsideTree() && Root.GetViewport()?.GetCamera3D() is { } cam)
        {
            var toward = (cam.GlobalPosition - Root.ToGlobal(High)).Normalized();
            var right = Vector3.Up.Cross(toward).Normalized();
            face = new Basis(right, toward, right.Cross(toward));
        }
        float sway = 0.12f * MathF.Sin(t * 0.9f);
        Arc(_moon, High, face, 2.5f + sway, 4.3f, 0.95f + 0.12f * flash, 0.05f, live * (1 - 0.55f * draw + flash), 0, 0.2f);
        Arc(_shade, High, face, 2.5f + sway + 3.6f * (1 - draw), 4.6f, 0.9f, 0.08f, live * draw, 0, 0.6f);
        for (int i = 0; i < 3; i++)
            Arc(_whirl, Vector3.Up * (0.35f + 0.5f * i), Basis.FromEuler(new Vector3(0.12f * i, 0, 0.1f)), -t * (1.6f + 0.3f * i) + i * 2.1f, -2.4f, 1.15f + 0.12f * i, 0.18f, live * (0.35f + 0.4f * draw), 0, i * 0.3f);
        for (int i = 0, n = Budget.Count(50); i < n; i++)
        {
            var rng = new VfxStream(Seed, i);
            float k = (rng.Next() + t * 0.4f) % 1;
            _dust.Emit(Radial(rng.Next() * MathF.Tau, 3.3f * (1 - k), 0.3f + 1.5f * rng.Next()), Vector3.Down, 0.012f, 0.05f, new Color("dfe8f2"), live * 0.7f * MathF.Sin(k * MathF.PI));
        }
        if (_light != null) { _light.Position = High; _light.LightEnergy = live * (0.5f - 0.35f * draw + 1.3f * flash); }
    }

    protected override void Spread(float age, VfxStream rng)
    {
        var (r, gone) = Front(age);
        float turn = rng.Next() * MathF.Tau;
        for (int i = 0; i < Blades; i++)
        {
            float a = turn + i * MathF.Tau / Blades, seed = rng.Next();
            // Mỗi lưỡi là một vầng trăng khuyết nhỏ, lưng trăng chạm đúng mép khí.
            float size = 0.45f + 0.55f * Smooth(age / Travel);
            Arc(_blades, Radial(a, 0.8f, r - size), Flat, a + 0.5f * MathF.Sin(age * 9), 3.5f, size, 0.35f, 1.1f, gone, seed);
            Arc(_blades, Radial(a + MathF.PI / Blades, 1.2f, r * 0.72f - size * 0.7f), Flat, a + MathF.PI / Blades - 0.4f, 3.3f, size * 0.7f, 0.3f, 0.7f, gone, 1 - seed);
        }
    }

    protected override void Hit(Vector3 foot, float age, VfxStream rng)
    {
        var chest = foot + Vector3.Up * 1.15f;
        float lean = rng.Next() * MathF.Tau;
        for (int i = 0; i < 2; i++)
        {
            float a = age - i * 0.07f, run = Smooth((a + 0.06f) / 0.2f);
            if (a < 0) continue;
            var tilt = new Basis(Vector3.Up, lean) * new Basis(Vector3.Right, i == 0 ? 0.75f : -0.75f);
            Arc(_cut, chest, tilt, -1.6f + 3.2f * run, 3.4f, 1.15f, 0.1f, 1.1f, Sat((a - 0.12f) / 0.32f), rng.Next());
        }
        for (int i = 0; i < Blood; i++)
        {
            float k = Sat((age - 0.03f * i) / 0.55f), seed = rng.Next(), size = 0.05f + 0.04f * rng.Next();
            if (k >= 1) continue;
            var side = new Vector3(rng.Next() - 0.5f, 1.2f, rng.Next() - 0.5f) * 1.6f;
            var at = chest.Lerp(High, k * k) + side * MathF.Sin(k * MathF.PI);
            _blood.Emit(new Transform3D(Basis.FromScale(new Vector3(1, 1.5f, 1) * size * (1 - 0.6f * k)), at), new Color(seed, 0.2f, 1, 0));
        }
    }
}

/// <summary>Tĩnh Dạ Tư: khí sương nhạt, chậm và êm; mỗi nhịp ba lớp sóng khí thấp dựng đứng dâng ra tới mép, ba vòng khí khép quanh miệng và tay người trúng.</summary>
public sealed class DewSongPreset : QiSongPreset
{
    private const int Pieces = 8, Beads = 90, Pearls = 26, Haze = 26;
    private readonly SolidBatch _wall, _seal, _beads;
    private readonly BillboardBatch _mist, _pearls;
    private readonly SparkBatch _glow;

    public DewSongPreset(float reach) : base(1.5f, reach, 0.75f)
    {
        _wall = Qi(Pieces * 3, QiLook.Dew, 0.20f, stand: true, name: "Wall");
        _pearls = Bubbles(Pearls);
        _pearls.Material.SetShaderParameter("tint", new Color("9cc4c6"));
        _glow = Dust(60);
        _seal = Qi(MaxVictims * 3, QiLook.Dew, 0.30f, sweep: true, name: "Seal");
        _beads = Drops(Budget.Count(Beads));
        _mist = Mist(Haze, new("a9c4c6"), new("dcebe8"));
    }

    protected override void Around(float t, float live, float draw, float flash)
    {
        for (int i = 0; i < Pearls; i++)
        {
            // Bọt sương lớn trôi lên chậm quanh người đàn.
            var rng = new VfxStream(Seed + 21, i);
            float seed = rng.Next(), k = (seed + t * 0.16f) % 1, size = (0.16f + 0.26f * rng.Next()) * (1 + 0.35f * flash);
            _pearls.Emit(Radial(rng.Next() * MathF.Tau + t * 0.25f, 0.2f + 2.4f * k, 0.9f + 1.7f * rng.Next()), size, size, new Color(seed, live * MathF.Sin(k * MathF.PI), 0, 0));
        }
        for (int i = 0, n = Budget.Count(60); i < n; i++)
        {
            var rng = new VfxStream(Seed + 5, i);
            float k = (rng.Next() + t * 0.3f) % 1;
            _glow.Emit(Radial(rng.Next() * MathF.Tau, 0.1f + 1.9f * k, Reach * MathF.Sqrt(rng.Next()) * 0.95f), Vector3.Up, 0.014f, 0.10f + 0.3f * flash, new Color("dff3ee"), live * (0.5f + flash) * MathF.Sin(k * MathF.PI));
        }
        for (int i = 0, n = Budget.Count(Beads); i < n; i++)
        {
            // Giọt sương lơ lửng khắp vùng, tới nhịp thì cùng nảy lên và loé bạc.
            var rng = new VfxStream(Seed, i);
            float a = rng.Next() * MathF.Tau, r = Reach * MathF.Sqrt(0.04f + 0.94f * rng.Next()), h = 0.35f + 1.1f * rng.Next(), seed = rng.Next();
            var p = Radial(a + 0.03f * t, 0, r);
            float jump = 0.5f * flash * (1 - flash) * 4 * (0.5f + 0.5f * seed);
            _beads.Emit(new Transform3D(Basis.FromScale(Vector3.One * (0.06f + 0.08f * rng.Next()) * live * (1 + 0.5f * flash)), p with { Y = Floor(p.X, p.Z) + h + 0.08f * MathF.Sin(t * 1.3f + seed * 9) + jump }), new Color(seed, 0.1f + 0.9f * flash, 1, 0));
        }
        for (int i = 0; i < Haze; i++)
        {
            float a = i * 2.4f + t * 0.05f, r = Reach * MathF.Sqrt((i + 0.5f) / Haze) * 0.92f;
            var p = Radial(a, 0, r);
            _mist.Emit(p with { Y = Floor(p.X, p.Z) + 0.3f }, 4.6f, 1.7f, new Color(i * 0.071f, 0.085f * live, 0.4f, 0));
        }
    }

    protected override void Spread(float age, VfxStream rng)
    {
        for (int layer = 0; layer < 3; layer++)
        {
            float a = age - layer * 0.12f;
            if (a < 0) continue;
            var (r, gone) = Front(a, 1f, 0.45f);
            float turn = rng.Next() * MathF.Tau;
            for (int i = 0; i < Pieces; i++)
            {
                float angle = turn + i * MathF.Tau / Pieces, seed = rng.Next();
                var p = Radial(angle, 0, r);
                Arc(_wall, Vector3.Up * Floor(p.X, p.Z), Flat, angle, MathF.Tau / Pieces * 1.5f, r, 1.1f - 0.25f * layer, 0.85f - 0.22f * layer, gone, seed);
            }
        }
    }

    protected override void Hit(Vector3 foot, float age, VfxStream rng)
    {
        float close = Smooth(age / 0.3f), gone = Sat((age - 0.4f) / 0.45f);
        for (int i = 0; i < 3; i++)
            Arc(_seal, foot + Vector3.Up * (0.95f + 0.38f * i), Basis.FromEuler(new Vector3(0.3f * (rng.Next() - 0.5f), 0, 0.3f)), (i % 2 == 0 ? 1 : -1) * 7 * age + i * 2, i % 2 == 0 ? -4.4f : 4.4f, Mathf.Lerp(1.5f, 0.42f, close), 0.16f, 1, gone, rng.Next());
    }
}

/// <summary>Dương Quan Tam Điệp: gió hồng ba lớp chồng nhau từ gối lên đầu, xoáy ra tới mép cách nhau 0,08 giây, cuốn theo cánh đào; quanh đầu người trúng khí xoáy ngược chiều.</summary>
public sealed class PetalSongPreset : QiSongPreset
{
    private const int Arms = 3, Orbiting = 70, Blown = 150, PerVictim = 7;
    private readonly SolidBatch _gust, _breeze, _daze, _petals;

    public PetalSongPreset(float reach) : base(1.5f, reach, 0.5f)
    {
        _gust = Qi(Arms * 3, QiLook.Peach, 0.38f, sweep: true, name: "Gust");
        _breeze = Qi(2, QiLook.Peach, 0.34f, sweep: true, name: "Breeze");
        _daze = Qi(MaxVictims * 2, QiLook.Peach, 0.42f, sweep: true, name: "Daze");
        _petals = Plumes(Budget.Count(Orbiting) + Budget.Count(Blown) + MaxVictims * PerVictim, SongMeshes.Petal, PlumeLook.Peach, "Petals");
    }

    protected override void Around(float t, float live, float draw, float flash)
    {
        for (int i = 0; i < 2; i++)
            Arc(_breeze, Vector3.Up * (0.4f + 1.1f * i), Basis.FromEuler(new Vector3(0.14f, 0, 0.24f * (i - 0.5f))), t * (2 + 0.25f * i) + i * 1.9f, 2.7f, 1.45f + 0.15f * MathF.Sin(i * 2) - 0.25f * draw, 0.22f, live * (0.25f + 0.35f * draw), 0, i * 0.27f);
        for (int i = 0, n = Budget.Count(Orbiting); i < n; i++)
        {
            var rng = new VfxStream(Seed, i);
            float seed = rng.Next(), k = (seed + t * 0.22f) % 1, a = rng.Next() * MathF.Tau + t * (1.6f + rng.Next());
            _petals.Emit(Tumble(Radial(a, 0.1f + 2.8f * k, (0.8f + 0.9f * k) * (0.8f + 0.5f * rng.Next()) + 0.25f - 0.25f * draw), 0.20f + 0.12f * seed, seed, t), new Color(seed, live * MathF.Sin(k * MathF.PI), 0.15f * draw, 0));
        }
    }

    protected override void Spread(float age, VfxStream rng)
    {
        float turn = rng.Next() * MathF.Tau;
        for (int layer = 0; layer < 3; layer++)
        {
            float a = age - layer * 0.08f, seed = rng.Next();
            if (a < 0) continue;
            var (r, gone) = Front(a);
            for (int i = 0; i < Arms; i++)
                Arc(_gust, Vector3.Up * (0.4f + 0.7f * layer), Flat, turn + i * MathF.Tau / Arms + layer * 0.5f + 1.6f * Sat(a / Travel), 1.9f, r, 0.35f, 0.95f, gone, (seed + i * 0.21f) % 1);
        }
        for (int i = 0, n = Budget.Count(Blown); i < n; i++)
        {
            float seed = rng.Next(), a = age - (i % 3) * 0.08f, start = rng.Next() * MathF.Tau, lag = 0.45f + 0.53f * MathF.Sqrt(rng.Next());
            if (a < 0) continue;
            var (r, gone) = Front(a, 0.7f, 0.5f);
            _petals.Emit(Tumble(Radial(start + 1.9f * Sat(a / Travel), 0.3f + 0.7f * (i % 3) + 0.5f * seed - 0.6f * gone, r * lag), 0.20f + 0.14f * seed, seed, age, 7), new Color(seed, 1 - gone, 0.15f, 0));
        }
    }

    protected override void Hit(Vector3 foot, float age, VfxStream rng)
    {
        float gone = Sat((age - 0.4f) / 0.45f), start = rng.Next() * MathF.Tau;
        for (int i = 0; i < 2; i++)
            Arc(_daze, foot + Vector3.Up * (1.45f + 0.4f * i), Basis.FromEuler(new Vector3(0.2f, 0, 0.2f * (i * 2 - 1))), start + i * 3.1f - 9 * age, -3.6f, 0.75f - 0.1f * i, 0.2f, 1, gone, rng.Next());
        for (int i = 0; i < PerVictim; i++)
        {
            float seed = rng.Next();
            _petals.Emit(Tumble(foot + Radial(start + i * 1.26f - 8 * age, 1.5f + 0.5f * seed, 0.6f + 0.2f * seed), 0.24f, seed, age, 5), new Color(seed, 1 - gone, 0.1f, 0));
        }
    }
}

/// <summary>
/// Ô Dạ Đề: khói đêm và lông đen lượn quanh người đàn. Mỗi nhịp sáu đôi cánh lông vũ xoè ra, vỗ bay tới mép rồi rã thành lông rơi;
/// một đôi cánh ập từ trên xuống từng người trúng.
/// </summary>
public sealed class RavenSongPreset : QiSongPreset
{
    private const int Pairs = 6, Quills = 12, HitQuills = 5, Orbiting = 40, Shed = 40, Night = 12, Smoke = 3;
    private readonly SolidBatch _cut, _feathers;
    private readonly BillboardBatch _night;

    public RavenSongPreset(float reach) : base(1.5f, reach, 0.6f)
    {
        _cut = Qi(MaxVictims, QiLook.Raven, 0.5f, sweep: true, name: "Cut");
        _feathers = Plumes(Pairs * 2 * Quills + MaxVictims * 2 * HitQuills + Budget.Count(Orbiting) + Budget.Count(Shed), SongMeshes.Feather, PlumeLook.Raven, "Feathers");
        _night = Mist(Night + Pairs * Smoke, new("171b24"), new("3b4757"));
    }

    protected override void Around(float t, float live, float draw, float flash)
    {
        for (int i = 0; i < Night; i++)
        {
            float a = i * 2.4f - t * (0.5f + 0.04f * i), r = 0.9f + 0.09f * i - 0.2f * draw;
            _night.Emit(Radial(a, 0.3f + 0.13f * i, r), 1.5f, 1.1f, new Color(i * 0.083f, live * (0.22f + 0.12f * draw), 0.5f, 0));
        }
        for (int i = 0, n = Budget.Count(Orbiting); i < n; i++)
        {
            // Lông lượn thành dòng quanh người, đầu lông xuôi theo chiều bay.
            var rng = new VfxStream(Seed, i);
            float seed = rng.Next(), k = (seed + t * 0.2f) % 1, a = rng.Next() * MathF.Tau - t * (1.5f + 0.5f * rng.Next()), r = 1.05f + 0.75f * rng.Next() - 0.25f * draw;
            var along = new Vector3(MathF.Sin(a), 0.25f * MathF.Sin(t * 2 + seed * 9), -MathF.Cos(a));
            _feathers.Emit(Pose(Radial(a, 0.15f + 2.4f * k, r), along, Radial(a, 0.8f, 1).Normalized(), 0.5f + 0.25f * seed), new Color(seed, live * MathF.Sin(k * MathF.PI), 0.1f * draw, 0));
        }
    }

    /// <summary>Một đôi cánh xoè từ gốc root, bay theo forward: lông xếp nan quạt, đầu cánh xa nhất cách gốc size mét.</summary>
    private void Wings(Vector3 root, Vector3 forward, Vector3 up, float size, float flap, int quills, float opacity, float loose, float seed)
    {
        if (opacity < 0.02f) return;
        var f = forward.Normalized();
        var side = f.Cross(up).Normalized();
        var top = side.Cross(f);
        for (int s = -1; s <= 1; s += 2)
            for (int q = 0; q < quills; q++)
            {
                float k = q / (float)(quills - 1), spread = Mathf.Lerp(1.45f, -0.75f, k);
                // Lông ngoài cùng chĩa ngang ra trước, lông trong quặp về sau; vỗ thì cả cánh gập lên xuống.
                var outward = side * s * MathF.Cos(flap) + top * MathF.Sin(flap);
                var dir = outward * MathF.Cos(spread - 0.9f) + f * MathF.Sin(spread - 0.9f);
                var bone = root + outward * size * 0.34f * (1 - k) + f * size * 0.10f * (1 - k) + top * (0.02f * q);
                var drift = (top * (0.3f - 1.4f * loose) + dir * 0.8f) * loose * (0.4f + 0.6f * k);
                _feathers.Emit(Pose(bone + drift, dir, top + side * s * 0.25f, size * (0.70f - 0.20f * k)), new Color((seed + q * 0.13f) % 1, opacity, 0.12f, 0));
            }
    }

    protected override void Spread(float age, VfxStream rng)
    {
        var (r, gone) = Front(age, 0.9f);
        float turn = rng.Next() * MathF.Tau, flap = 0.38f * MathF.Cos(age * 13) + 0.05f;
        for (int i = 0; i < Pairs; i++)
        {
            float a = turn + i * MathF.Tau / Pairs, seed = rng.Next(), size = 1.5f + 1.3f * Smooth(age / Travel), y = 1.1f + 0.35f * MathF.Sin(i * 2.6f);
            var f = Radial(a, 0, 1);
            Wings(f * (r - size * 0.45f) + Vector3.Up * y, f, Vector3.Up, size, flap, Quills, 1 - gone, gone, seed);
            // Khói đêm kéo theo sau đôi cánh.
            for (int p = 0; p < Smoke; p++)
                _night.Emit(f * (r - size * 0.5f - 0.55f * p) + Vector3.Up * (y - 0.2f), 1.9f - 0.25f * p, 1.2f, new Color((seed + p * 0.3f) % 1, 0.30f * (1 - gone) * (1 - p / (float)Smoke), 0.5f, 0));
        }
        for (int i = 0, n = Budget.Count(Shed); i < n; i++)
        {
            float seed = rng.Next(), born = (0.1f + 0.8f * rng.Next()) * Travel, a = turn + (i % Pairs + 0.5f * (rng.Next() - 0.5f)) * MathF.Tau / Pairs, old = age - born;
            if (old < 0) continue;
            _feathers.Emit(Tumble(Radial(a, 1.2f - 0.9f * old, Front(born, 0.9f).Radius * 0.9f + 0.8f * old), 0.45f, seed, age, 4), new Color(seed, 1 - Sat(old / 0.7f), 0, 0));
        }
    }

    protected override void Hit(Vector3 foot, float age, VfxStream rng)
    {
        float yaw = rng.Next() * MathF.Tau, seed = rng.Next(), gone = Sat((age - 0.3f) / 0.45f), fold = Smooth(age / 0.25f);
        var f = Radial(yaw, -0.9f, 1).Normalized();
        Wings(foot + Vector3.Up * (2.0f - 0.75f * fold) - Radial(yaw, 0, 0.35f), f, Radial(yaw, 1.1f, 1), 1.35f, 0.9f - 1.5f * fold, HitQuills, 1 - gone, gone, seed);
        Arc(_cut, foot + Vector3.Up * 1.2f, new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, 0.9f), -1.4f + 2.8f * fold, 3, 1.15f, 0.12f, 1, Sat((age - 0.12f) / 0.35f), seed);
    }
}

/// <summary>Mê Tâm Phiêu Hương: hương khí trắng hồng xoắn từ đất lên đỡ người đàn đang lơ lửng; mỗi nhịp năm dải hương cong mở ra như chong chóng, đầu dải chạm đúng mép, quấn xoắn lên người trúng.</summary>
public sealed class ScentSongPreset : QiSongPreset
{
    private const int Arms = 5, Puffs = 15, Loose = 60;
    private readonly SolidBatch _lift, _arms, _coil, _petals;
    private readonly BillboardBatch _haze;

    public ScentSongPreset(float reach) : base(1, reach, 0.7f)
    {
        _lift = Qi(7, QiLook.Scent, 0.42f, sweep: true, name: "Lift");
        _arms = Qi(Arms * 2, QiLook.Scent, 0.30f, sweep: true, name: "Arms");
        _coil = Qi(MaxVictims * 3, QiLook.Scent, 0.42f, sweep: true, name: "Coil");
        _petals = Plumes(Budget.Count(Loose), SongMeshes.Petal, PlumeLook.Peach, "Petals");
        _haze = Mist(Puffs, new("dccfcd"), new("f6e8e4"));
    }

    protected override void Around(float t, float live, float draw, float flash)
    {
        for (int i = 0; i < 7; i++)
        {
            float k = (i / 7f + t * 0.28f) % 1;
            Arc(_lift, Vector3.Up * (0.05f + 1.75f * k), Basis.FromEuler(new Vector3(0.12f, 0, 0.1f)), t * 2.6f + i * 2.4f, 3.4f, 1.55f - 0.75f * k + 0.2f * flash, 0.25f, live * MathF.Sin(k * MathF.PI) * (0.8f + 0.3f * draw), 0, i * 0.14f);
        }
    }

    protected override void Spread(float age, VfxStream rng)
    {
        float turn = rng.Next() * MathF.Tau, k = Sat(age / Travel);
        for (int layer = 0; layer < 2; layer++)
        {
            float a = age - layer * 0.1f;
            if (a < 0) continue;
            var (r, gone) = Front(a, 0.9f, 0.5f);
            for (int i = 0; i < Arms; i++)
            {
                // Cung lệch tâm: đuôi còn ở chân người đàn, điểm xa nhất nằm đúng ở mép vùng.
                float angle = turn + i * MathF.Tau / Arms + 1.4f * k - layer * 0.3f, half = r * 0.54f;
                var p = Radial(angle, 0, r - half);
                Arc(_arms, p with { Y = Floor(p.X, p.Z) + 0.4f + 0.3f * layer + 0.1f * MathF.Sin(age * 6 + i) }, Flat, angle - 0.95f, 3.1f, half, 0.5f, 0.95f - 0.35f * layer, gone, rng.Next());
            }
        }
        for (int i = 0; i < Puffs; i++)
        {
            var (r, gone) = Front(age, 0.9f, 0.5f);
            var p = Radial(turn + i * MathF.Tau / Puffs + 0.6f * k, 0, r * (0.7f + 0.2f * rng.Next()));
            _haze.Emit(p with { Y = Floor(p.X, p.Z) + 0.4f }, 3.6f, 1.6f, new Color(rng.Next(), 0.20f * (1 - gone) * k, 0.5f, 0));
        }
        for (int i = 0, n = Budget.Count(Loose); i < n; i++)
        {
            var (r, gone) = Front(age, 0.9f, 0.5f);
            float seed = rng.Next();
            var p = Radial(rng.Next() * MathF.Tau + 1.2f * k, 0, r * (0.55f + 0.42f * rng.Next()));
            _petals.Emit(Tumble(p with { Y = Floor(p.X, p.Z) + 0.3f + 0.9f * seed }, 0.21f, seed, age, 3), new Color(seed, 1 - gone, 0.1f, 0));
        }
    }

    protected override void Hit(Vector3 foot, float age, VfxStream rng)
    {
        float start = rng.Next() * MathF.Tau, gone = Sat((age - 0.35f) / 0.45f);
        for (int i = 0; i < 3; i++)
            Arc(_coil, foot + Vector3.Up * (0.35f + 0.55f * i + 0.5f * age), Basis.FromEuler(new Vector3(0.25f, 0, 0.2f * (i - 1))), start + i * 2.1f + 8 * age, 3.8f, 0.95f - 0.15f * i - 0.2f * Smooth(age / 0.3f), 0.22f, 1, gone, rng.Next());
    }
}
