using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Phong Cổ: đàn cổ trùng bay theo gió thành luồng, phủ đúng bề rộng làn đạn (nút di chuyển theo đạn, hướng +X là hướng bay).
/// Đầu luồng là đĩa bán kính sát thương, đuôi thưa dần phía sau.
/// </summary>
public sealed class GuStreamPreset : GuPreset
{
    private const int Count = 110;
    private readonly float _radius;
    private readonly int _n;
    private readonly SolidBatch _bugs;
    private readonly BillboardBatch _mist;
    private readonly SparkBatch _wind;

    public GuStreamPreset(float radius)
    {
        _radius = radius;
        _n = Math.Max(30, Budget.Count(Count));
        _bugs = Insects(_n, GuMeshes.Fly, GuLook.Poison, "Swarm");
        _mist = Mist(12, new("46561f"), new("7c8f35"));
        _wind = Dust(26);
    }

    public override float Life => 1f;

    protected override void Draw(float t)
    {
        var ground = GroundNow(6, _radius * 2.2f);
        var rng = new VfxStream(Seed, 1);
        float spread = 0.25f + 0.75f * Smooth(t / 0.45f);
        for (int i = 0; i < _n; i++)
        {
            float a = rng.Next() * MathF.Tau, r = _radius * MathF.Sqrt(rng.Next()), w = (1.2f + 1.6f * rng.Next()) * (i % 2 == 0 ? 1 : -1), h = 0.3f + 1.25f * rng.Next();
            float back = i % 3 == 0 ? rng.Next() * _radius * 1.5f : 0, size = 0.22f + 0.13f * rng.Next(), seed = rng.Next();
            Vector3 At(float s)
            {
                float k = a + s * w, wob = 1 + 0.12f * MathF.Sin(s * 5 + a * 7);
                float x = MathF.Cos(k) * r * wob - back, z = Math.Clamp(MathF.Sin(k) * r * wob, -_radius, _radius) * spread * (1 - 0.25f * back / _radius);
                return new Vector3(x, h + 0.16f * MathF.Sin(s * 7 + a * 3), z);
            }
            var p = At(t);
            // Tốc độ đàn (4 m/s) cộng vào hướng nhìn để đầu trùng chủ yếu hướng về trước.
            var f = (At(t + 0.04f) - p) / 0.04f + Vector3.Right * 4;
            p.Y += ground(p.X, p.Z);
            _bugs.Emit(Pose(p, f, Vector3.Up, size * Smooth(t / 0.2f)), new Color(seed, 0.05f, 0, 1));
        }
        for (int i = 0; i < 12; i++)
        {
            float k = (rng.Next() + t * 0.7f) % 1, z = (rng.Next() * 2 - 1) * _radius * 0.8f * spread, x = _radius * (0.8f - 2.6f * k);
            _mist.Emit(new Vector3(x, ground(x, z) + 0.55f + 0.4f * rng.Next(), z), 1.7f, 1.7f, new Color(rng.Next(), 0.3f * MathF.Sin(k * MathF.PI) * Smooth(t / 0.3f), k, 0));
        }
        for (int i = 0, n = Budget.Count(26); i < n; i++)
        {
            float k = (rng.Next() + t * 1.6f) % 1, z = (rng.Next() * 2 - 1) * _radius * spread, x = _radius * (1 - 3 * k);
            _wind.Emit(new Vector3(x, ground(x, z) + 0.2f + 1.3f * rng.Next(), z), Vector3.Right, 0.007f, 0.32f, new Color("b9cf8a"), 0.35f * MathF.Sin(k * MathF.PI));
        }
    }
}

/// <summary>Phần chung của vùng cổ trùng nhiều đợt: nhớ các người trúng của đợt gần nhất và lúc tắt.</summary>
public abstract class GuZonePreset : GuPreset
{
    private const int MaxVictims = 8;
    protected readonly float Radius;
    protected readonly List<Vector3> Victims = new();
    private bool _struck;
    protected float StruckAt { get; private set; } = -100;
    private float _endAt = -1;

    protected GuZonePreset(float radius) => Radius = radius;

    protected abstract float Outro { get; }

    public override float Life => _endAt >= 0 ? _endAt + Outro : Math.Max(1, Hold);

    public override bool FadesItself => true;

    public override void EndEarly(float t) { if (_endAt < 0) _endAt = t; }

    public override void Strike(IReadOnlyList<Vector3> victims)
    {
        Victims.Clear();
        Victims.AddRange(victims.Take(Budget.Detail < 0.5f ? MaxVictims / 2 : MaxVictims));
        _struck = true;
    }

    protected sealed override void Draw(float t)
    {
        if (_struck) { _struck = false; StruckAt = t; }
        float start = _endAt >= 0 ? _endAt : Hold > 0 ? Hold - Outro : float.MaxValue;
        DrawZone(t, Sat((t - start) / Outro));
    }

    protected abstract void DrawZone(float t, float leave);

    /// <summary>Vị trí nạn nhân trong toạ độ hiệu ứng (nút có thể đang di chuyển hoặc xoay).</summary>
    protected IEnumerable<Vector3> LocalVictims() => Root.IsInsideTree() ? Victims.Select(v => Root.ToLocal(v)) : Enumerable.Empty<Vector3>();
}

/// <summary>
/// Vạn Cổ Thực Thiên: hàng chục cổ trùng đội đất chui lên phủ kín vùng, bò không ngừng tới sát mép vùng, sương độc là là mặt đất.
/// Mỗi đợt có vài con nhảy lên cắn từng người trong vùng; hết giờ thì chui lại xuống đất.
/// </summary>
public sealed class GuSwarmZonePreset : GuZonePreset
{
    private const int Count = 170, Clods = 44, Leapers = 4;
    private readonly int _n;
    private readonly SolidBatch _bugs, _clods, _drops;
    private readonly BillboardBatch _mist, _bubbles;
    private Func<float, float, float>? _ground;

    public GuSwarmZonePreset(float radius) : base(radius)
    {
        _n = Math.Max(48, Budget.Count(Count));
        _bugs = Insects(_n + 8 * Leapers, GuMeshes.Beetle, GuLook.Poison, "Swarm", shadows: true);
        _clods = Solids(Clods, ElementMeshes.Rock, Soil, "Soil");
        _drops = Solids(8 * 6, ElementMeshes.Drop, PoisonDrop, "Drops");
        _mist = Mist(Math.Max(10, Budget.Count(22)), new("3c4a1c"), new("76892f"));
        _bubbles = Bubbles(14);
    }

    protected override float Outro => 0.6f;

    protected override void DrawZone(float t, float leave)
    {
        _ground ??= GroundNow(14, Radius);
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < _n; i++)
        {
            // Một phần tư số con tuần đúng mép vùng để thấy rõ vùng rộng tới đâu.
            bool rim = i % 4 == 0;
            float a = MathF.Tau * (i * 0.618034f % 1), r = rim ? Radius - 0.18f : (Radius - 0.5f) * MathF.Sqrt(rng.Next());
            float w = (0.35f + 0.5f * rng.Next()) * (rng.Next() < 0.5f ? -1 : 1), loop = 0.25f + 0.6f * rng.Next(), late = 0.28f * rng.Next(), seed = rng.Next();
            float size = 0.27f + 0.2f * rng.Next();
            Vector2 At(float s)
            {
                if (rim) { float k = a + s * w * 0.32f; float rr = r - 0.1f * (1 + MathF.Sin(s * 2.1f + a)); return new Vector2(MathF.Cos(k), MathF.Sin(k)) * rr; }
                float q = s * w * 1.7f + a * 5;
                var p = new Vector2(MathF.Cos(a), MathF.Sin(a)) * r + new Vector2(MathF.Cos(q) * loop, MathF.Sin(q * 0.8f + a) * loop);
                float d = p.Length(), max = Radius - 0.2f;
                return d > max ? p * (max / d) : p;
            }
            float up = Smooth((t - late) / 0.22f), down = Smooth((leave - 0.4f * rng.Next()) / 0.6f);
            var now = At(t); var next = At(t + 0.05f);
            float g = _ground(now.X, now.Y), show = up * (1 - down);
            var at = new Vector3(now.X, g - 0.22f * (1 - show), now.Y);
            var f = new Vector3(next.X - now.X, 0.6f * (1 - up) * 0.05f - 0.05f * down, next.Y - now.Y);
            _bugs.Emit(Pose(at, f, Vector3.Up, size * (0.4f + 0.6f * show) * (show > 0.01f ? 1 : 0)), new Color(seed, 0.03f, 1, 0));
            if (i >= Clods) continue;
            // Đất văng khi trùng chui lên và khi chui xuống.
            float dig = leave > 0 ? leave * 0.6f : t - late;
            if (dig is > 0 and < 0.7f)
                Fling(_clods, new Vector3(now.X, g + 0.02f, now.Y), Radial(a * 3, 1.5f + 1.3f * rng.Next(), 0.7f), dig, (0.05f + 0.07f * rng.Next()) * (1 - dig), g - 0.03f, 0, rng.Next());
            else rng.Next();
        }
        Mists(t, leave, ref rng);
        Bites(t, ref rng);
    }

    private void Mists(float t, float leave, ref VfxStream rng)
    {
        float air = Smooth(t / 0.8f) * (1 - leave);
        for (int i = 0, n = Math.Max(10, Budget.Count(22)); i < n; i++)
        {
            float a = rng.Next() * MathF.Tau + t * 0.07f, r = (Radius - 0.9f) * MathF.Sqrt(rng.Next()), s = 1.9f + 0.9f * rng.Next();
            var p = Radial(a, 0, r);
            _mist.Emit(new Vector3(p.X, _ground!(p.X, p.Z) + 0.3f, p.Z), s, s, new Color(rng.Next(), 0.42f * air, 0.4f, 0));
        }
        for (int i = 0; i < 14; i++)
        {
            float cycle = t * 0.8f + rng.Next(), age = cycle % 1, turn = MathF.Floor(cycle);
            float a = (i * 0.618f + turn * 0.37f) * MathF.Tau, r = (Radius - 0.4f) * MathF.Sqrt((i * 0.37f + turn * 0.23f) % 1);
            var p = Radial(a, 0, r);
            float s = (0.12f + 0.13f * rng.Next()) * (0.3f + 0.7f * age);
            _bubbles.Emit(new Vector3(p.X, _ground!(p.X, p.Z) + s * 0.45f, p.Z), s, s, new Color(rng.Next(), air, age, 0));
        }
    }

    private void Bites(float t, ref VfxStream rng)
    {
        float since = t - StruckAt;
        if (since is < 0 or > 0.85f) return;
        foreach (var v in LocalVictims())
        {
            for (int i = 0; i < Leapers; i++)
            {
                float a = rng.Next() * MathF.Tau, u = Sat((since - 0.03f * i) / 0.2f), h = 0.5f + 0.8f * rng.Next(), drop = Smooth((since - 0.6f) / 0.25f);
                var from = v + Radial(a, 0.05f, 1.1f);
                var bite = v + Radial(a, h, 0.33f);
                var p = from.Lerp(bite, u) + Vector3.Up * (0.45f * MathF.Sin(u * MathF.PI)) + Vector3.Down * (h * drop);
                var f = u < 1 ? bite - from + Vector3.Up * MathF.Cos(u * MathF.PI) : Vector3.Up;
                _bugs.Emit(Pose(p, f, u < 1 ? Vector3.Up : Radial(a, 0, 1), 0.36f * (1 - drop)), new Color(rng.Next(), 0.15f, 1.5f, 0));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = rng.Next() * MathF.Tau, age = since - 0.2f;
                if (age > 0) Fling(_drops, v + Radial(a, 0.6f + 0.6f * rng.Next(), 0.3f), Radial(a, 1 + rng.Next(), 0.9f), age, 0.05f * (1 - Sat(age / 0.6f)), v.Y, 0.3f, i * 0.16f);
                else rng.Next();
            }
        }
    }
}
