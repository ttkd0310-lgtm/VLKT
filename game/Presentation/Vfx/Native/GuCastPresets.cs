using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Gọi cổ khi gồng (gắn vào bàn tay): đúng loài của chiêu bò ra từ tay áo, quanh bàn tay, đông dần tới lúc tung chiêu.
/// </summary>
public sealed class GuHandPreset : GuPreset
{
    private const int Count = 7;
    private readonly SolidBatch _bugs;
    private readonly SolidBatch? _silk;
    private readonly SparkBatch _dust;
    private readonly bool _flies;
    private readonly float _size;
    private readonly Color _glow;

    public GuHandPreset(Mesh mesh, GuLook look, bool flies, float size, bool silk = false)
    {
        _flies = flies; _size = size; _glow = look.Rim;
        _bugs = Insects(Count, mesh, look, "Bugs");
        _dust = Dust(16);
        if (silk) _silk = Silk(8);
    }

    public override float Life => 1.5f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < Count; i++)
        {
            float a = rng.Next() * MathF.Tau, w = (1.4f + 1.4f * rng.Next()) * (rng.Next() < 0.5f ? -1 : 1), tilt = rng.Next() * 2 - 1;
            float born = Smooth((t - i * 0.14f) / 0.3f);
            if (born <= 0) continue;
            float r = _flies ? 0.18f + 0.12f * rng.Next() : 0.085f, turn = a + t * w;
            var n = new Vector3(MathF.Cos(turn), tilt * 0.8f + 0.35f * MathF.Sin(t * 2 + a), MathF.Sin(turn)).Normalized();
            var f = new Vector3(-MathF.Sin(turn), 0.2f, MathF.Cos(turn)) * MathF.Sign(w);
            _bugs.Emit(Pose(n * r * born, f, _flies ? Vector3.Up : n, _size * born), new Color(rng.Next(), 0.1f, 1, _flies ? 1 : 0));
        }
        for (int i = 0, n = Budget.Count(16); i < n; i++)
        {
            float k = (rng.Next() + t * 0.8f) % 1;
            _dust.Emit(Radial(rng.Next() * MathF.Tau + t * 2, 0.25f * k - 0.1f, 0.24f * (1 - 0.6f * k)), Vector3.Up, 0.008f, 0.02f, _glow, 0.5f * Smooth(t / 0.4f) * MathF.Sin(k * MathF.PI));
        }
        if (_silk == null) return;
        for (int i = 0; i < 8; i++)
        {
            float a = rng.Next() * MathF.Tau + t * 1.8f, h = 0.2f * (rng.Next() - 0.5f);
            Thread(_silk, Radial(a, h, 0.11f), Radial(a + 1.3f, h + 0.05f, 0.11f + 0.05f * MathF.Sin(t * 4 + i)), 0.007f, 0.85f * Smooth((t - i * 0.1f) / 0.3f), rng.Next(), 4, 0.02f);
        }
    }
}

/// <summary>Cách cổ trùng đi từ tay người thi triển tới người nhận.</summary>
public enum GuRoute { Fly, Crawl }

/// <summary>
/// Thả cổ vào một người (gốc ở ngực người nhận). Fly: một con lớn và vài con nhỏ bay vòng cung tới rồi chui vào. Crawl: nhảy xuống đất,
/// bò tới chân rồi leo lên. Đường bay cong chuyển từ homingRibbons.js của Eteru-ThreeJS-VFX (Apache-2.0).
/// </summary>
public sealed class GuDeliverPreset : GuPreset
{
    private readonly GuRoute _route;
    private readonly int _count;
    private readonly float _travel, _size;
    private readonly SolidBatch _bugs, _drops;
    private readonly BillboardBatch? _bubbles;
    private readonly bool _bubbly;

    public GuDeliverPreset(GuRoute route, Mesh mesh, GuLook look, int count, float size, float travel, bool blood = false, bool bubbles = false)
    {
        _route = route; _count = count; _size = size; _travel = travel; _bubbly = bubbles;
        _bugs = Insects(count, mesh, look, "Gu", shadows: true);
        _drops = Solids(16, ElementMeshes.Drop, blood ? BloodDrop : look == GuLook.Jade ? MilkDrop : PoisonDrop, "Drops");
        if (bubbles) _bubbles = Bubbles(8);
    }

    public override float Life => _travel + 0.75f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var from = LocalOrigin(new Vector3(-3, 0, 0));
        // Đất dưới chân người nhận: ngực cao cỡ 1,2 m so với đất.
        float floor = Root.IsInsideTree() ? GroundNow(1, 0.5f)(0, 0) : -1.2f;
        var rng = new VfxStream(Seed, 2);
        for (int i = 0; i < _count; i++)
        {
            float late = i * 0.045f, u = Sat((t - late) / _travel), a = rng.Next() * MathF.Tau, seed = rng.Next();
            float gone = Smooth((t - late - _travel) / 0.12f);
            if (t < late || gone >= 1) continue;
            float s = _size * (i == 0 ? 1 : 0.55f) * (1 - gone);
            var p = At(from, floor, u, a, i);
            var f = At(from, floor, Math.Min(1, u + 0.03f), a, i) - At(from, floor, Math.Max(0, u - 0.03f), a, i);
            bool wall = _route == GuRoute.Crawl && u > 0.78f;
            var up = wall ? new Vector3(from.X, 0, from.Z).Normalized() : Vector3.Up;
            _bugs.Emit(Pose(p, f, up, s), new Color(seed, 0.12f, 1.6f, _route == GuRoute.Fly ? 1 : 0));
        }
        float since = t - _travel;
        if (since < 0) return;
        for (int i = 0; i < 12; i++)
        {
            float a = rng.Next() * MathF.Tau;
            Fling(_drops, Radial(a, 0, 0.25f), Radial(a, 0.8f + 1.2f * rng.Next(), 0.8f + rng.Next()), since, 0.045f * (1 - Sat(since / 0.7f)), floor, 0.3f, rng.Next());
        }
        if (!_bubbly) return;
        for (int i = 0; i < 8; i++)
        {
            float a = rng.Next() * MathF.Tau, age = Sat((since - i * 0.04f) / 0.5f), size = 0.1f + 0.14f * rng.Next();
            if (age is > 0 and < 1) _bubbles!.Emit(Radial(a, 0.35f * (rng.Next() - 0.4f) + 0.2f * age, 0.32f), size * (0.4f + 0.6f * age), size * (0.4f + 0.6f * age), new Color(rng.Next(), 1, age, 0));
        }
    }

    private Vector3 At(Vector3 from, float floor, float u, float a, int i)
    {
        if (_route == GuRoute.Fly)
        {
            float env = MathF.Sin(u * MathF.PI), w = a + u * (1.1f + 0.15f * i) * MathF.Tau;
            var ahead = (-from).Normalized();
            var side = ahead.Cross(Vector3.Up).Normalized();
            return from * (1 - Smooth(u)) + (side * MathF.Cos(w) + Vector3.Up * (0.6f + MathF.Sin(w))) * (env * 0.42f);
        }
        // Rơi khỏi tay, bò ngoằn ngoèo trên đất, leo thẳng lên ngực.
        var foot = new Vector3(from.X, 0, from.Z).Normalized() * 0.34f + Vector3.Up * floor;
        var land = new Vector3(from.X * 0.86f, floor, from.Z * 0.86f);
        if (u < 0.2f) { float k = u / 0.2f; return from.Lerp(land, k) + Vector3.Up * (0.3f * MathF.Sin(k * MathF.PI)); }
        if (u < 0.78f)
        {
            float k = (u - 0.2f) / 0.58f;
            var side = land.Cross(Vector3.Up).Normalized();
            return land.Lerp(foot, k) + side * ((MathF.Sin(k * 11 + i * 2) * 0.16f + (i - _count * 0.5f) * 0.12f) * MathF.Sin(k * MathF.PI));
        }
        return foot.Lerp(new Vector3(foot.X * 0.8f, 0, foot.Z * 0.8f), (u - 0.78f) / 0.22f);
    }
}

/// <summary>Tơ Tàm Cổ phóng từ tay tới ngực mục tiêu, căng ra, con tằm trườn theo sợi rồi sợi rút vào người.</summary>
public sealed class SilkThreadPreset : GuPreset
{
    private const float Shoot = 0.14f, Keep = 0.55f;
    private readonly SolidBatch _silk, _worm;

    public SilkThreadPreset()
    {
        _silk = Silk(40);
        _worm = Insects(7, GuMeshes.Grub, GuLook.Silkworm, "Silkworm");
    }

    public override float Life => 1f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var from = LocalOrigin(new Vector3(-3, 0, 0));
        float head = Sat(t / Shoot), tail = Smooth((t - Keep) / 0.25f);
        var side = from.Cross(Vector3.Up).Normalized();
        Vector3 On(float u, int k)
        {
            float w = u * 9 + k * 2.1f - t * 6, r = 0.07f * MathF.Sin(u * MathF.PI);
            return from * (1 - u) + (side * MathF.Cos(w) + Vector3.Up * MathF.Sin(w)) * r + Vector3.Down * (0.22f * MathF.Sin(u * MathF.PI) * Sat((t - Shoot) * 4));
        }
        for (int k = 0; k < 3; k++)
            for (int j = 0; j < 8; j++)
            {
                float a = Math.Max(tail, j / 8f), b = Math.Min(head, (j + 1) / 8f);
                if (b > a) Thread(_silk, On(a, k), On(b, k), 0.016f, 0.9f, k * 0.3f, 9);
            }
        var rng = new VfxStream(Seed, 3);
        float wrap = Smooth((t - Shoot) / 0.3f), fade = 1 - Smooth((t - 0.75f) / 0.25f);
        for (int i = 0; i < 14; i++)
        {
            float a = rng.Next() * MathF.Tau, h = 0.6f * (rng.Next() - 0.5f);
            Thread(_silk, Radial(a, h, 0.36f), Radial(a + 1.1f * wrap, h + 0.08f, 0.36f), 0.012f, 0.85f * wrap * fade, rng.Next(), 0, -0.06f);
        }
        float crawl = Sat((t - 0.08f) / 0.5f);
        for (int k = 0; k < 7; k++)
        {
            float u = Math.Clamp(crawl * 1.05f - k * 0.1f / Math.Max(0.5f, from.Length()), 0, 1);
            float hump = 0.05f * MathF.Max(0, MathF.Sin(t * 16 - k * 0.9f));
            _worm.Emit(Pose(On(u, 0) + Vector3.Up * (hump - 0.04f), -from, Vector3.Up, 0.15f * (k == 0 ? 0.85f : 1) * (1 - Smooth((t - 0.6f) / 0.15f))), new Color(0.4f, 0.06f, 0, 0));
        }
    }
}

/// <summary>
/// Kén Tàm Cổ nổ tại chỗ người trúng (gốc ở mặt đất): kén căng rồi vỡ tức thì, tơ và giọt độc bắn toả ra đúng bán kính sát thương,
/// tơ rơi xuống nằm trên đất rồi tan.
/// </summary>
public sealed class SilkBurstPreset : GuPreset
{
    private const int Rays = 34, Joints = 6, Drops = 60;
    private readonly float _radius;
    private readonly SolidBatch _silk, _shell, _drops;
    private readonly BillboardBatch _mist;
    private Func<float, float, float>? _ground;

    public SilkBurstPreset(float radius)
    {
        _radius = radius;
        _silk = Silk(Rays * Joints);
        _shell = Cocoons(1, new("eef2dc"), new("a8c088"), 0.45f);
        _drops = Solids(Budget.Count(Drops), ElementMeshes.Drop, MilkDrop, "Drops");
        _mist = Mist(14, new("8f9c74"), new("b4c096"));
    }

    public override float Life => 1.6f;

    protected override void Draw(float t)
    {
        _ground ??= GroundNow(10, _radius);
        const float mid = 1.1f;
        if (t < 0.3f)
        {
            float swell = 0.55f + 0.75f * Smooth(t / 0.07f), torn = Sat((t - 0.06f) / 0.24f);
            _shell.Emit(new Transform3D(Basis.FromScale(new Vector3(0.62f, 0.9f, 0.62f) * swell), Vector3.Up * mid), new Color(0.3f, 1 - torn * 0.6f, torn, 0.8f * (1 - torn)));
        }
        float fly = 1 - MathF.Pow(1 - Sat((t - 0.04f) / 0.32f), 2.4f), settle = Smooth((t - 0.3f) / 0.45f), fade = 1 - Smooth((t - 1f) / 0.6f);
        var rng = new VfxStream(Seed, 4);
        for (int i = 0; i < Rays; i++)
        {
            float a = MathF.Tau * (i + 0.7f * rng.Next()) / Rays, far = _radius * (i % 3 == 0 ? 1f : 0.55f + 0.43f * rng.Next()), lift = 0.4f + 1.5f * rng.Next(), seed = rng.Next(), bend = (rng.Next() - 0.5f) * 0.5f;
            Vector3 On(float u)
            {
                float r = far * fly * u, w = a + bend * u * u;
                float g = _ground(MathF.Cos(w) * r, MathF.Sin(w) * r) + 0.03f;
                float air = mid * (1 - u) + lift * MathF.Sin(u * MathF.PI * 0.85f);
                return new Vector3(MathF.Cos(w) * r, Mathf.Lerp(air, g, settle), MathF.Sin(w) * r);
            }
            const float step = 0.85f / Joints;
            for (int k = 0; k < Joints; k++)
                Thread(_silk, On(0.15f + k * step), On(0.15f + (k + 1) * step), 0.022f - 0.0022f * k, 0.9f * fade * Smooth(t / 0.06f), seed + k * 0.1f, settle < 1 ? 8 : 0);
        }
        for (int i = 0, n = Budget.Count(Drops); i < n; i++)
        {
            float a = rng.Next() * MathF.Tau, r = _radius * MathF.Sqrt(rng.Next()), up = 2.2f + 1.8f * rng.Next();
            // Thời gian bay để rơi đúng khoảng cách r (g/2 = 4,6).
            float land = (up + MathF.Sqrt(up * up + 4 * 4.6f * mid)) / 9.2f;
            float g = _ground(MathF.Cos(a) * r, MathF.Sin(a) * r);
            if (t < land) Fling(_drops, Vector3.Up * mid, Radial(a, up, r / land), t, 0.05f + 0.05f * rng.Next(), g, 0.25f, rng.Next());
            else _drops.Emit(new Transform3D(Basis.FromScale(new Vector3(0.13f, 0.02f, 0.13f) * fade), Radial(a, g + 0.02f, r)), new Color(rng.Next(), 0.15f, 1, 0));
        }
        for (int i = 0; i < 14; i++)
        {
            float a = rng.Next() * MathF.Tau, r = _radius * 0.75f * MathF.Sqrt(rng.Next()) * fly;
            _mist.Emit(Radial(a, _ground(MathF.Cos(a) * r, MathF.Sin(a) * r) + 0.45f, r), 2.2f, 2.2f, new Color(rng.Next(), 0.22f * Smooth(t / 0.15f) * fade, Sat(t / 1.4f), 0));
        }
    }
}

/// <summary>
/// Một nhát trảo (gốc ở ngực người trúng): ba vệt cào có khối quét nhanh qua thân, mỗi nhát một hướng, để lại vệt rỉ độc rồi tan. Không loé sáng.
/// </summary>
public sealed class ClawMarkPreset : GuPreset
{
    private static int _beat;
    private static readonly float[] Slants = { -0.75f, 0.7f, -0.12f };
    private readonly float _slant;
    private readonly bool _flip;
    private readonly SolidBatch _cuts, _drops;

    public ClawMarkPreset()
    {
        int beat = _beat++ % Slants.Length;
        _slant = Slants[beat]; _flip = beat == 1;
        _cuts = Shaded(3, GuMeshes.Claw, GuShaders.Claw, "Claws", 2);
        _drops = Solids(14, ElementMeshes.Drop, PoisonDrop, "Drops");
    }

    public override float Life => 0.62f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var from = LocalOrigin(Vector3.Left);
        var n = new Vector3(from.X, 0, from.Z).Normalized();
        var side = Vector3.Up.Cross(n);
        var up = (Vector3.Up * MathF.Cos(_slant) + side * MathF.Sin(_slant)).Normalized();
        var x = up.Cross(n) * (_flip ? -1 : 1);
        for (int i = 0; i < 3; i++)
        {
            float late = i * 0.018f, len = 1.45f - 0.2f * MathF.Abs(i - 1);
            float open = Sat((t - late) / 0.11f), gone = Smooth((t - 0.22f - late) / 0.38f);
            var at = n * (0.42f - 0.05f * MathF.Abs(i - 1)) + x * ((i - 1) * 0.27f);
            _cuts.Emit(new Transform3D(new Basis(x * len, up * len, x.Cross(up) * len), at), new Color(i * 0.27f + 0.1f, 1, Math.Max(0.001f, open), gone));
        }
        var rng = new VfxStream(Seed, 5);
        for (int i = 0; i < 14; i++)
        {
            float k = rng.Next() - 0.5f, late = (0.5f - k) * 0.1f, age = t - late;
            if (age < 0) { rng.Next(); rng.Next(); continue; }
            Fling(_drops, n * 0.4f + up * (k * 1.2f), n * (0.4f + rng.Next()) - up * (1.2f + 1.4f * rng.Next()), age, 0.05f * (1 - Sat(age / 0.6f)), -1.15f, 0.25f, i * 0.07f);
        }
    }
}
