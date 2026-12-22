using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Cổ trùng bám trên người trúng độc: vài con bò quanh khoảng thân đã chọn, bong bóng độc phồng rồi vỡ theo nhịp, giọt độc nhỏ xuống.
/// Nhịp vỡ theo nhịp độc báo tới (<see cref="NativePreset.Proc"/>); không có thì mỗi giây một nhịp.
/// </summary>
public sealed class GuCrawlPreset : BodyPreset
{
    /// <param name="Low">Mép dưới khoảng thân bị bám (0..1 theo chiều cao).</param>
    /// <param name="Webbed">Thêm sợi tơ quấn (độc của lưới tơ).</param>
    public sealed record Setup(int Count, float Low, float High, float Size, GuLook Look, bool Webbed = false);

    private readonly Setup _s;
    private readonly SolidBatch _bugs, _drops;
    private readonly SolidBatch? _silk;
    private readonly BillboardBatch _bubbles;

    public GuCrawlPreset(Setup s)
    {
        _s = s;
        _bugs = Insects(s.Count, GuMeshes.Beetle, s.Look, "Beetles");
        _drops = Solids(12, ElementMeshes.Drop, PoisonDrop, "Drops");
        _bubbles = Bubbles(8);
        if (s.Webbed) _silk = Silk(40);
    }

    protected override void DrawBody(float t, float shown)
    {
        var rng = new VfxStream(Seed, 1);
        float leave = Leaving(t);
        for (int i = 0; i < _s.Count; i++)
        {
            float a0 = rng.Next() * MathF.Tau, dir = rng.Next() < 0.5f ? -1 : 1, pace = 0.35f + 0.4f * rng.Next(), w = 0.5f + rng.Next(), ph = rng.Next() * 9;
            // Bò lên từ chân, dừng từng quãng ngắn; hết độc thì rơi xuống đất.
            float walk = t * pace + 0.22f * MathF.Sin(t * 2.3f + ph);
            float mid = Mathf.Lerp(_s.Low, _s.High, 0.5f + 0.45f * MathF.Sin(t * w * 0.7f + ph));
            float h = Mathf.Lerp(0.02f, mid, Smooth(t / 0.7f)) * (1 - leave * leave);
            float rise = MathF.Cos(t * w * 0.7f + ph) * 0.6f;
            float heading = dir > 0 ? rise : MathF.PI - rise;
            _bugs.Emit(OnSkin(a0 + dir * walk, h, heading, _s.Size * shown * BodyHeight / 2.1f, 0.01f + leave * 0.25f), new Color(rng.Next(), 0.05f, 1, 0));
        }
        float beat = ProcAt > 0 ? t - ProcAt : t % 1f;
        for (int i = 0; i < 6; i++)
        {
            float a = rng.Next() * MathF.Tau + MathF.Floor(t) * 1.7f, h = Mathf.Lerp(_s.Low, _s.High, rng.Next()), late = i * 0.07f;
            float age = Sat((beat + 0.35f - late) % 1f / 0.62f);
            float size = (0.07f + 0.08f * rng.Next()) * (0.35f + 0.65f * age);
            if (age < 1) _bubbles.Emit(Skin(a, h, 0.03f + 0.05f * age), size, size, new Color(rng.Next(), shown, age, 0));
            if (i >= 4) continue;
            float fall = (beat - late * 1.5f) / 0.55f;
            if (fall is > 0 and < 1)
                Fling(_drops, Skin(a, h, 0.04f), Radial(a, 0.5f, 0.35f), fall * 0.55f, 0.035f * shown, 0.01f, 0.25f, rng.Next());
        }
        if (_silk == null) return;
        for (int i = 0; i < 10; i++)
        {
            float a = rng.Next() * MathF.Tau, h = Mathf.Lerp(_s.Low, _s.High, rng.Next()), turn = 0.9f + 0.7f * rng.Next();
            Wrap(_silk, a, turn, h, h + 0.08f * (rng.Next() - 0.5f), 0.015f, 0.01f, 0.8f * shown, rng.Next());
        }
    }
}

/// <summary>
/// Mạch máu cổ (Thi Cổ): các mạch đỏ nổi từ ngực lan lên cổ, phập phồng theo nhịp tim; khi người mang gây sát thương và bị cắn trả thì mạch sáng rực,
/// giọt máu bật ra.
/// </summary>
public sealed class BloodVeinPreset : BodyPreset
{
    private const int Branches = 14, Steps = 8;
    private const float VeinWave = 1.1f;
    private readonly SolidBatch _veins, _drops, _gu;

    public BloodVeinPreset()
    {
        _veins = Threads(Branches * Steps * 2, new("5e0c0c"), new("cc3a22"), "Veins");
        _veins.Material.SetShaderParameter("waves", VeinWave);
        _drops = Solids(10, ElementMeshes.Drop, BloodDrop, "Drops");
        _gu = Insects(1, GuMeshes.Beetle, GuLook.Blood, "Gu");
    }

    protected override void DrawBody(float t, float shown)
    {
        float since = t - ProcAt, bite = since is >= 0 and < 0.6f ? 1 - since / 0.6f : 0;
        float heart = MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 5.2f), 4);
        float reach = Smooth(t / 0.9f) * (1 - Leaving(t));
        var rng = new VfxStream(Seed, 2);
        for (int i = 0; i < Branches; i++)
        {
            // Toả từ tim (ngực trái) và từ lưng đối diện để nhìn hướng nào cũng thấy, nhánh ngoằn ngoèo.
            float a = i % 2 == 0 ? 0.35f : MathF.PI + 0.2f, h = 0.68f, way = MathF.Tau * i / Branches + rng.Next() * 0.4f;
            for (int k = 0; k < Steps; k++)
            {
                // Pha nối tiếp giữa các đoạn để nhịp máu chạy liền dọc nhánh.
                float seed = k * VeinWave / 40, side = rng.Next();
                way += (rng.Next() - 0.5f) * 1.1f;
                float na = a + MathF.Cos(way) * 0.24f, nh = Math.Clamp(h + MathF.Sin(way) * 0.034f, 0.44f, 0.84f);
                float grown = Sat(reach * (Steps + 0.5f) - k);
                if (grown > 0)
                {
                    var from = Skin(a, h, 0.012f);
                    var to = from.Lerp(Skin(na, nh, 0.012f), grown);
                    float r = (0.015f - 0.0014f * k) * (1 + 0.35f * heart + 0.7f * bite) * BodyHeight / 2.1f;
                    Thread(_veins, from, to, r, shown, seed, 7 + 10 * bite);
                    if (k is 2 or 4) Thread(_veins, to, Skin(na + (side - 0.5f) * 0.7f, nh + 0.05f, 0.01f), r * 0.6f, shown * grown, seed, 7);
                }
                a = na; h = nh;
            }
        }
        _gu.Emit(OnSkin(0.35f, 0.68f, 1.2f + 0.3f * MathF.Sin(t * 1.7f), 0.17f * shown * (1 + 0.12f * heart), 0.01f), new Color(0.3f, 0.12f * heart + 0.8f * bite, 0.25f, 0));
        if (bite <= 0) return;
        for (int i = 0; i < 10; i++)
        {
            float a = 0.35f + (rng.Next() - 0.5f) * 2.2f, h = 0.5f + rng.Next() * 0.3f;
            Fling(_drops, Skin(a, h, 0.03f), Radial(a, 0.6f + rng.Next(), 0.9f + rng.Next()), since, 0.04f, 0.01f, 0.4f, rng.Next());
        }
    }
}

/// <summary>Chỗ tơ của Tàm Cổ quấn trên người.</summary>
[Flags]
public enum SilkPlace { Back = 1, Ankles = 2, Wrists = 4 }

/// <summary>
/// Tơ Tàm Cổ: kén trên lưng lớn dần tới lúc nổ (theo thời gian buff còn lại), tơ trói cổ chân, tơ trói cổ tay; đủ cả hai thì có sợi nối chéo.
/// </summary>
public sealed class SilkBindPreset : BodyPreset
{
    private readonly SilkPlace _place;
    private readonly SolidBatch _silk;
    private readonly SolidBatch? _cocoon, _worm;
    private float _full = -1;

    public SilkBindPreset(SilkPlace place)
    {
        _place = place;
        _silk = Silk(300);
        if (!place.HasFlag(SilkPlace.Back)) return;
        _cocoon = Cocoons(1, new("e6ead2"), new("9cb67a"), 0.55f);
        _worm = Insects(7, GuMeshes.Grub, GuLook.Silkworm, "Silkworm");
    }

    protected override void DrawBody(float t, float shown)
    {
        var rng = new VfxStream(Seed, 3);
        if (_cocoon != null) Back(t, shown, ref rng);
        float wrap = Smooth(t / 0.8f);
        if (_place.HasFlag(SilkPlace.Ankles))
        {
            Ring(t, 0.04f, 0.15f, wrap, shown, ref rng);
            // Tơ ghì chân xuống đất.
            for (int i = 0; i < 9; i++)
            {
                float a = MathF.Tau * i / 9 + rng.Next() * 0.4f;
                var foot = Radial(a + 0.2f, 0.015f, Girth(0) + 0.22f + 0.22f * rng.Next());
                var knot = Skin(a, 0.1f + 0.08f * rng.Next(), 0.01f);
                Thread(_silk, knot, knot.Lerp(foot, wrap), 0.011f, 0.85f * shown, rng.Next(), 0, 0.03f);
            }
        }
        if (_place.HasFlag(SilkPlace.Wrists)) Ring(t, 0.4f, 0.52f, wrap, shown, ref rng);
        if (!_place.HasFlag(SilkPlace.Ankles) || !_place.HasFlag(SilkPlace.Wrists)) return;
        for (int i = 0; i < 6; i++)
        {
            float a = MathF.Tau * i / 6 + rng.Next() * 0.4f;
            Wrap(_silk, a, 1.3f * (i % 2 == 0 ? 1 : -1) * wrap, 0.14f, 0.44f, 0.03f, 0.012f, 0.75f * shown, rng.Next());
        }
    }

    private void Ring(float t, float low, float high, float wrap, float shown, ref VfxStream rng)
    {
        // Mỗi vòng quấn hơn một vòng thân, chéo nhau; giật nhẹ như đang siết.
        for (int i = 0; i < 6; i++)
        {
            float a = rng.Next() * MathF.Tau, h = Mathf.Lerp(low, high, i / 5f), pull = 0.008f * MathF.Sin(t * 3 + i);
            Wrap(_silk, a, (i % 2 == 0 ? 1 : -1) * (4.6f + 2f * rng.Next()) * wrap, h, h + 0.05f * (rng.Next() - 0.5f), 0.012f * (i % 3) + pull, 0.009f + 0.003f * (i % 2), 0.9f * shown, rng.Next(), 0.035f);
        }
    }

    /// <summary>Kén bám sau lưng, căng dần; hai giây cuối phập phồng mạnh.</summary>
    private void Back(float t, float shown, ref VfxStream rng)
    {
        if (_full < 0 && Remaining > 0) _full = Math.Max(1f, t + Remaining);
        float left = Remaining >= 0 ? Remaining : 12, total = _full > 0 ? _full : 12;
        float ripe = Sat(1 - left / total), urgent = Sat((2.2f - left) / 2.2f);
        float throb = MathF.Sin(t * (3 + 10 * urgent)) * (0.03f + 0.09f * urgent);
        float size = (0.1f + 0.14f * ripe) * (1 + throb) * shown * BodyHeight / 2.1f;
        const float back = MathF.PI;
        var at = Stooped ? Radial(back, 1.02f * BodyHeight + size * 0.6f, Girth(0.5f) * 0.7f) : Skin(back, 0.76f, size * 0.45f);
        _cocoon!.Emit(new Transform3D(new Basis(Vector3.Back, -0.22f).Scaled(new Vector3(size, size * 1.45f, size)), at), new Color(0.4f, shown, 0, 0.25f * urgent * (0.5f + throb * 5)));
        for (int i = 0; i < 7; i++)
        {
            float a = back + (i - 3) * 0.42f;
            Thread(_silk, at + new Vector3(0, (rng.Next() - 0.5f) * size, 0), Skin(a, (Stooped ? 0.8f : 0.62f) + 0.24f * rng.Next(), 0.01f), 0.011f, 0.8f * shown, rng.Next(), 0, 0.01f);
        }
        // Con tằm bò quanh kén nhả tơ.
        for (int k = 0; k < 7; k++)
        {
            float w = t * 0.9f - k * 0.13f, hump = 0.025f * MathF.Max(0, MathF.Sin(t * 6 - k * 0.9f));
            var o = new Vector3(-MathF.Abs(MathF.Cos(w)) * 0.8f, MathF.Sin(w * 0.7f) * 0.9f, MathF.Sin(w)) * size;
            var n = new Vector3(-MathF.Abs(MathF.Cos(w)) - 0.2f, 0, MathF.Sin(w)).Normalized();
            _worm!.Emit(Pose(at + o + n * (0.02f + hump), new Vector3(0.2f, MathF.Cos(w * 0.7f), MathF.Cos(w)), n, 0.075f * shown * (k == 0 ? 0.85f : 1 - 0.05f * MathF.Abs(k - 3))), new Color(0.5f, 0.05f, 0, 0));
        }
    }
}

/// <summary>Vết trảo nhiễm độc (Phi Sa): ba vết cào hở trên ngực, mép rỉ độc, giọt nhỏ xuống đều.</summary>
public sealed class ClawWoundPreset : BodyPreset
{
    private readonly SolidBatch _cuts, _drops;

    public ClawWoundPreset()
    {
        _cuts = Shaded(3, GuMeshes.Claw, GuShaders.Claw, "Cuts", 2);
        _drops = Solids(8, ElementMeshes.Drop, PoisonDrop, "Drops");
    }

    protected override void DrawBody(float t, float shown)
    {
        float s = BodyHeight / 2.1f;
        for (int i = 0; i < 3; i++)
        {
            float a = (i - 1) * 0.42f;
            var n = Radial(a, 0, 1);
            var up = (Vector3.Up + new Vector3(-n.Z, 0, n.X) * 0.45f).Normalized();
            var x = up.Cross(n).Normalized();
            float len = 0.5f * s;
            _cuts.Emit(new Transform3D(new Basis(x * len, up * len, n * len), Skin(a, 0.6f, 0.02f)), new Color(i * 0.31f, shown, Sat(t / 0.15f + 0.01f), 0));
        }
        var rng = new VfxStream(Seed, 4);
        for (int i = 0; i < 8; i++)
        {
            float a = (rng.Next() - 0.5f) * 1.1f, fall = (t * 1.1f + rng.Next()) % 1;
            Fling(_drops, Skin(a, 0.5f + 0.15f * rng.Next(), 0.03f), Radial(a, 0, 0.12f), fall * 0.62f, 0.035f * shown, 0.01f, 0.2f, rng.Next());
        }
    }
}

/// <summary>Trói bằng hương cổ: bướm đêm đậu và lượn quanh chân, phấn vàng nhạt rơi xuống phủ dần.</summary>
public sealed class MothPowderPreset : BodyPreset
{
    private const int Count = 9, Powder = 60;
    private readonly SolidBatch _moths;
    private readonly SparkBatch _dust;
    private readonly BillboardBatch _haze;

    public MothPowderPreset()
    {
        _moths = Insects(Count, GuMeshes.Moth, GuLook.Moth, "Moths");
        _dust = Dust(Powder);
        _haze = Mist(5, new("b9bd7e"), new("d8dc9c"));
    }

    protected override void DrawBody(float t, float shown)
    {
        var rng = new VfxStream(Seed, 5);
        float leave = Leaving(t);
        for (int i = 0; i < Count; i++)
        {
            float a = rng.Next() * MathF.Tau, h = 0.08f + 0.5f * rng.Next(), w = 1.3f + rng.Next(), seed = rng.Next();
            bool perched = i % 3 != 0;
            float land = perched ? Smooth(t / 0.7f) * (1 - leave) : 0;
            float turn = a + (1 - land) * (t * w * 1.6f + 2);
            var fly = Radial(turn, (h + 0.05f * MathF.Sin(t * 5 + a)) * BodyHeight + leave * 0.8f, Girth(h) + 0.3f + leave * 0.6f);
            var at = fly.Lerp(Skin(turn, h, 0.02f), land);
            var up = Vector3.Up.Lerp(Radial(turn, 0, 1), land).Normalized();
            var f = Radial(turn + MathF.PI / 2, 0, 1).Lerp(Vector3.Up, land);
            _moths.Emit(Pose(at, f, up, 0.24f * shown), new Color(seed, 0.04f, 0, 1 - 0.75f * land));
        }
        for (int i = 0, n = Budget.Count(Powder); i < n; i++)
        {
            float k = (rng.Next() + t * 0.5f) % 1, a = rng.Next() * MathF.Tau + t * 0.6f;
            _dust.Emit(Radial(a, (0.75f - 0.72f * k) * BodyHeight, Girth(0.5f) + 0.05f + 0.3f * rng.Next()), Vector3.Down, 0.012f, 0.014f, new Color("d6d98a"), shown * 0.4f * MathF.Sin(k * MathF.PI));
        }
        for (int i = 0; i < 5; i++)
            _haze.Emit(Radial(rng.Next() * MathF.Tau + t * 0.3f, 0.18f + 0.1f * i, 0.3f), 0.9f, 0.9f, new Color(rng.Next(), 0.2f * shown, 0.5f, 0));
    }
}
