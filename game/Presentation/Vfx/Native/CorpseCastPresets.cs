using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

public enum CorpseMatter { Ghost, Miasma, Blood }

/// <summary>Gồng chiêu lên Cương Thi: khí từ đất bị hút về hai bàn tay người thi triển, đặc dần. Gắn vào người thi triển.</summary>
public sealed class CorpseGatherPreset : GuPreset
{
    private readonly CorpseMatter _matter;
    private readonly BillboardBatch _mist;
    private readonly BillboardBatch? _flame;
    private BoneAnchor? _right, _left;
    private bool _searched;

    public CorpseGatherPreset(CorpseMatter matter)
    {
        _matter = matter;
        _mist = matter switch
        {
            CorpseMatter.Blood => Mist(34, CorpseLooks.BloodTint, CorpseLooks.BloodUnder),
            CorpseMatter.Ghost => Mist(34, new("2c4644"), new("7fb8ac")),
            _ => Mist(34, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder),
        };
        if (matter == CorpseMatter.Ghost) _flame = Boards(14, CorpseShaders.Wisp, "Flame", 2).Ghostly(1.4f);
        if (matter == CorpseMatter.Blood) _flame = Boards(14, ElementShaders.Flame, "Flame", 2).Tint(new("ff7a4a"), new("a8120a"), new("3a0204"), 1.3f);
    }

    public override float Life => 1.2f;

    protected override void Draw(float t)
    {
        KeepUpright();
        if (!_searched && Root.IsInsideTree())
        {
            _searched = true;
            for (Node? n = Root.GetParent(); n != null && _right == null; n = n.GetParent())
                if (n is Node3D a and not Vfx.Mdx.MdxEffect && a.FindChild("*", true, false) != null) (_right, _left) = (BoneAnchor.Hand(a, true), BoneAnchor.Hand(a, false));
        }
        float full = Smooth(t / 1.4f);
        var ground = GroundNow(4, 2);
        for (int h = 0; h < 2; h++)
        {
            var bone = h == 0 ? _right : _left;
            var hand = bone is { Alive: true } ? Root.ToLocal(bone.World) : new Vector3(0.35f, 1.25f, h == 0 ? 0.35f : -0.35f);
            var rng = new VfxStream(Seed, 1 + h);
            for (int i = 0; i < 13; i++)
            {
                // Mỗi cuộn khí trườn từ đất cách một mét rưỡi, xoắn quanh thân rồi tụ vào tay.
                float phase = rng.Next(), k = (phase + t * (0.7f + 0.3f * rng.Next())) % 1, a = rng.Next() * MathF.Tau + 2.6f * k, u = k * k;
                var from = Radial(a, 0, 1.5f - 0.4f * k);
                from.Y = ground(from.X, from.Z) + 0.15f;
                float size = Mathf.Lerp(0.95f, 0.24f, u);
                _mist.Emit(from.Lerp(hand, u), size, size, new Color(phase, 0.75f * Smooth(t / 0.3f) * MathF.Sin(MathF.PI * Sat(k * 1.05f)), 0.35f, 0));
            }
            float ball = 0.16f + 0.2f * full;
            for (int i = 0; i < 4; i++) _mist.Emit(hand + Radial(t * 5 + i * 1.57f, 0.05f, 0.07f * full), ball * 1.4f, ball * 1.4f, new Color(i * 0.23f, 0.75f * full, 0.2f, 0));
            for (int i = 0; i < 5 && _flame != null; i++)
            {
                float a = t * 3 + i * 1.26f;
                _flame.Emit(hand + Radial(a, -0.4f * ball, 0.05f), ball * 0.8f, ball * (1.5f + 0.3f * MathF.Sin(t * 9 + i)), new Color(i * 0.19f + h * 0.4f, 0.75f * full, 0.2f, 0));
            }
        }
    }
}

/// <summary>Ngự Thi Thuật lúc gồng: thi khí bò sát đất về giữa vùng tìm xác, đốm lửa ma le lói trên mặt đất, đất run nhẹ.</summary>
public sealed class CorpseCallPreset : GuPreset
{
    private readonly float _radius;
    private readonly BillboardBatch _mist, _flames;
    private readonly SolidBatch _clods;

    public CorpseCallPreset(float radius)
    {
        _radius = radius;
        _mist = Mist(30, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _flames = Boards(9, CorpseShaders.Wisp, "Flames", 2).Ghostly(1.5f);
        _clods = Solids(22, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
    }

    public override float Life => 1.6f;

    protected override void Draw(float t)
    {
        var ground = GroundNow(8, _radius);
        var rng = new VfxStream(Seed, 1);
        float on = Smooth(t / 0.4f), press = Smooth(t / 1.5f);
        for (int i = 0; i < 30; i++)
        {
            float phase = rng.Next(), k = (phase + t * 0.6f) % 1, a = i * 2.4f + 0.9f * k, r = _radius * (1 - 0.82f * Smooth(k)), size = 0.65f + 0.5f * (1 - k);
            float x = MathF.Cos(a) * (r - 0.2f), z = MathF.Sin(a) * (r - 0.2f);
            _mist.Emit(new Vector3(x, ground(x, z) + 0.2f + 0.25f * k * press, z), size, size, new Color(phase, 1.25f * on * MathF.Sin(MathF.PI * k), 0.3f, 0));
        }
        for (int i = 0; i < 9; i++)
        {
            var p = CorpseKit.Spread(i, 9, Seed % 5) * 0.95f;
            float born = 0.15f + 0.09f * i, flick = 0.75f + 0.25f * MathF.Sin(t * 7 + i * 2.1f), size = (0.12f + 0.1f * press) * Smooth((t - born) / 0.3f);
            _flames.Emit(new Vector3(p.X, ground(p.X, p.Y), p.Y), size, size * 2.1f * flick, new Color(i * 0.11f, 0.85f * on, 0, 0));
        }
        for (int i = 0; i < 22; i++)
        {
            var p = CorpseKit.Spread(i, 22, 1.3f) * 1.35f;
            float size = 0.06f + 0.12f * rng.Next(), seed = rng.Next(), jump = MathF.Abs(MathF.Sin(t * (11 + 5 * seed) + seed * 40)) * 0.09f * press;
            _clods.Emit(Tumble(new Vector3(p.X, ground(p.X, p.Y) + jump - size * 0.3f * (2 - on), p.Y), size, seed, jump * 3), new Color(seed, 0, 1, 0));
        }
    }
}

/// <summary>
/// Xác đứng dậy: lá bùa cháy rơi vào ngực, lửa ma chạy từ ngực ra khắp thân, đất mộ quanh chân vỡ thành tảng bật lên rồi đổ xuống.
/// </summary>
public sealed class CorpseRisePreset : GuPreset
{
    private readonly SolidBatch _slabs, _clods, _paper;
    private readonly BillboardBatch _dust, _flames;
    private readonly OmniLight3D? _light;

    public CorpseRisePreset()
    {
        _slabs = Solids(22, ElementMeshes.Spike, CorpseLooks.GraveSoil, "Slabs");
        _clods = Solids(44, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _paper = Shaded(1, CorpseKit.Paper, CorpseShaders.Talisman, "Talisman", 3);
        _dust = Mist(34, CorpseLooks.DustTint, CorpseLooks.DustUnder);
        _flames = Boards(26, CorpseShaders.Wisp, "Flames", 2).Ghostly(1.6f);
        _light = AddLight(CorpseLooks.GhostLight, 4.5f);
    }

    public override float Life => 1.9f;

    protected override void Draw(float t)
    {
        var ground = GroundNow(8, 2.6f);
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 22; i++)
        {
            float ring = i % 3, a = i * MathF.Tau / 22 + 0.3f * rng.Next(), r = 0.75f + 0.42f * ring + 0.2f * rng.Next(), seed = rng.Next(), born = 0.05f * ring;
            float rise = Smooth((t - born) / 0.12f) * (1 - Smooth((t - 0.75f - 0.3f * seed) / 0.7f)), size = (0.95f - 0.2f * ring) * (0.55f + 0.6f * seed);
            if (rise < 0.02f) continue;
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            var up = (Radial(a, 0, 0.8f) + Vector3.Up).Normalized();
            var side = up.Cross(Radial(a, 0, 1)).Normalized();
            _slabs.Emit(new Transform3D(new Basis(side * size * 1.5f, up * size * rise, side.Cross(up) * size * 0.75f), new Vector3(x, ground(x, z) - 0.08f, z)), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 44; i++)
        {
            float a = i * 2.4f + rng.Next(), v = 0.6f + 1.8f * rng.Next(), up = 2.6f + 3.2f * rng.Next(), size = 0.05f + 0.15f * rng.Next() * rng.Next(), seed = rng.Next(), land = up / 4.6f, u = Math.Min(t, land);
            float x = MathF.Cos(a) * (0.35f + v * u), z = MathF.Sin(a) * (0.35f + v * u), sink = Smooth((t - 1.3f) / 0.5f);
            _clods.Emit(Tumble(new Vector3(x, ground(x, z) + up * u - 4.6f * u * u + size * (0.2f - 1.3f * sink), z), size, seed, u, 8), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 34; i++)
        {
            float a = i * 2.4f, k = Sat(t / 1.5f), seed = rng.Next(), size = 0.6f + 1.0f * k + 0.3f * seed, r = 0.4f + (0.9f + 0.7f * seed) * (1 - MathF.Pow(1 - k, 2));
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _dust.Emit(new Vector3(x, ground(x, z) + 0.2f + (0.5f + 0.9f * seed) * k, z), size, size, new Color(seed, 0.6f * Smooth(t / 0.08f) * (1 - Smooth(k)), k, 0));
        }
        float fall = Sat(t / 0.28f);
        CorpseKit.Talisman(_paper, new Vector3(0.15f, 2.5f - 1.1f * fall * fall, 0), 0.6f + t * 3, 0.62f, Smooth(t / 0.05f), Sat((t - 0.12f) / 0.45f), 1, 0.35f * fall);
        // Lửa chạy từ ngực ra tay chân trong nửa giây rồi lụi.
        for (int i = 0; i < 26; i++)
        {
            float h = i / 26f, far = MathF.Abs(h - 0.62f) * 1.3f, k = (t - 0.2f - 0.4f * far) / 0.55f, a = i * 2.4f + t * 2;
            if (k is <= 0 or >= 1) continue;
            float env = MathF.Sin(MathF.PI * k), size = 0.3f + 0.12f * rng.Next();
            _flames.Emit(Radial(a, 0.15f + 1.75f * h, 0.36f), size * env, size * 2 * env, new Color(i * 0.17f % 1, 0.85f * env, 0.3f, 0));
        }
        if (_light != null) { _light.Position = Vector3.Up * 1.2f; _light.LightEnergy = 1.7f * Smooth((t - 0.15f) / 0.15f) * (1 - Smooth((t - 0.45f) / 0.7f)); }
    }
}

/// <summary>Gọi xác hoặc phong ấn không thành: lá bùa bắt lửa cháy rụi, khói xì ra rồi tan.</summary>
public sealed class CorpseFizzlePreset : GuPreset
{
    private readonly SolidBatch _paper;
    private readonly BillboardBatch _smoke;

    public CorpseFizzlePreset()
    {
        _paper = Shaded(1, CorpseKit.Paper, CorpseShaders.Talisman, "Talisman", 2);
        _smoke = Mist(12, new("3d3d3a"), new("6b675c"));
    }

    public override float Life => 1.1f;

    protected override void Draw(float t)
    {
        float y = GroundNow(3, 1)(0, 0) + 0.95f - 0.25f * t;
        CorpseKit.Talisman(_paper, new Vector3(0, y, 0), 0.5f + 0.8f * t, 0.6f, Smooth(t / 0.08f), Sat(t / 0.6f), 0.2f, 0.5f * t);
        for (int i = 0; i < 12; i++)
        {
            float k = Sat((t - 0.12f - 0.03f * i) / 0.8f), size = 0.25f + 0.55f * k;
            _smoke.Emit(Radial(i * 2.4f, y + 0.1f + 0.7f * k, 0.12f + 0.25f * k), size, size, new Color(i * 0.13f, 0.5f * MathF.Sin(MathF.PI * k), k, 0));
        }
    }
}

/// <summary>U Minh Phong Ma Quyết lúc gồng: thi khí bị rút khỏi xác, xoắn chặt dần quanh một lá bùa đang liền lại từ tro.</summary>
public sealed class CorpseDrawPreset : GuPreset
{
    private const float Height = 1.9f, Seconds = 1.5f;
    private readonly float _radius;
    private readonly SolidBatch _paper;
    private readonly BillboardBatch _mist, _flames;

    public CorpseDrawPreset(float radius)
    {
        _radius = radius;
        _paper = Shaded(1, CorpseKit.Paper, CorpseShaders.Talisman, "Talisman", 3);
        _mist = Mist(52, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _flames = Boards(5, CorpseShaders.Wisp, "Flames", 2).Ghostly(1.3f);
    }

    public override float Life => Seconds;

    protected override void Draw(float t)
    {
        var ground = GroundNow(6, _radius);
        float full = Smooth(t / Seconds), y = ground(0, 0) + Height;
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 52; i++)
        {
            // Ba dải khí xoắn từ mép vùng lên lá bùa; gồng càng lâu xoắn càng chặt.
            float k = (i / 52f + t * 0.75f) % 1, arm = i % 3 * MathF.Tau / 3, a = arm + k * (2.4f + 2.6f * full) + t * 1.4f, r = Mathf.Lerp(_radius * (0.95f - 0.4f * full), 0.08f, k);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r, size = Mathf.Lerp(0.85f, 0.26f, k);
            _mist.Emit(new Vector3(x, Mathf.Lerp(ground(x, z) + 0.15f, y, k * k), z), size, size, new Color(rng.Next(), 1.3f * Smooth(t / 0.35f) * MathF.Sin(MathF.PI * Sat(0.08f + k * 0.92f)), 0.25f, 0));
        }
        CorpseKit.Talisman(_paper, new Vector3(0, y, 0), 0.5f + 0.35f * MathF.Sin(t * 2), 0.75f, Smooth(t / 0.3f), 0.72f * (1 - full), 0.3f + full);
        for (int i = 0; i < 5; i++)
        {
            var p = CorpseKit.Spread(i, 5) * 0.6f;
            float s = 0.2f * (1 - 0.5f * full) * Smooth(t / 0.3f);
            _flames.Emit(new Vector3(p.X, ground(p.X, p.Y) + 0.15f + 0.5f * full, p.Y), s, s * 2, new Color(i * 0.21f, 0.7f, 0, 0));
        }
    }
}

/// <summary>Phong ấn xong: khí còn lại nén vào lá bùa trong tích tắc, vết cháy liền hẳn, bùa bay về tay người thi triển.</summary>
public sealed class CorpseSealedPreset : GuPreset
{
    private const float Press = 0.32f, Fly = 0.5f;
    private readonly SolidBatch _paper;
    private readonly BillboardBatch _mist;
    private readonly SparkBatch _glints;
    private readonly OmniLight3D? _light;

    public CorpseSealedPreset()
    {
        _paper = Shaded(1, CorpseKit.Paper, CorpseShaders.Talisman, "Talisman", 3);
        _mist = Mist(40, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _glints = Dust(18);
        _light = AddLight(new Color("d8a85a"), 3.5f);
    }

    public override float Life => Press + Fly + 0.35f;

    protected override void Draw(float t)
    {
        float y = GroundNow(3, 1)(0, 0) + 1.9f, squeeze = Smooth(t / Press), fly = Smooth((t - Press) / Fly);
        var seal = new Vector3(0, y, 0);
        var to = LocalOrigin(new Vector3(-3, 1.2f, 0));
        var at = seal.Lerp(to, fly) + Vector3.Up * (0.6f * MathF.Sin(MathF.PI * fly));
        for (int i = 0; i < 28 && t < Press * 1.3f; i++)
        {
            float a = i * 2.4f + 9 * squeeze, h = i / 28f, r = (0.95f - 0.4f * h) * (1 - squeeze);
            _mist.Emit(new Vector3(MathF.Cos(a) * r, Mathf.Lerp(0.2f + h * 1.2f, y, squeeze), MathF.Sin(a) * r), 0.75f - 0.55f * squeeze, 0.75f - 0.55f * squeeze, new Color(i * 0.13f % 1, 0.85f * (1 - Smooth((t - Press) / 0.1f)), 0.2f, 0));
        }
        float flash = 1 - Smooth(MathF.Abs(t - Press) / 0.22f);
        CorpseKit.Talisman(_paper, at, 0.5f + 7 * fly, 0.75f - 0.4f * fly, 1 - Smooth((t - Press - Fly + 0.05f) / 0.15f), 0, 1 + 1.6f * flash);
        for (int i = 0; i < 12 && fly > 0; i++)
        {
            float u = fly - 0.035f * i;
            if (u <= 0) break;
            var p = seal.Lerp(to, u) + Vector3.Up * (0.6f * MathF.Sin(MathF.PI * u));
            _mist.Emit(p, 0.32f - 0.015f * i, 0.32f - 0.015f * i, new Color(i * 0.17f % 1, 0.45f * (1 - i / 12f) * (1 - Smooth((t - Press - Fly) / 0.3f)), 0.3f, 0));
        }
        for (int i = 0, n = Budget.Count(18); i < n; i++)
        {
            float k = Sat((t - Press) / 0.4f);
            var d = Radial(i * 2.4f, 0.4f * MathF.Sin(i * 1.7f), 1).Normalized();
            _glints.Emit(seal + d * (0.2f + 0.7f * k), d, 0.01f, 0.13f, new Color("ffcf8a"), k > 0 ? 1.4f * (1 - k) : 0);
        }
        if (_light != null) { _light.Position = at; _light.LightEnergy = 1.6f * flash; }
    }
}

/// <summary>Dẫn Hồn Tà Chú: đốm lửa ma bay từ tay tới chỗ được chỉ, rơi xuống cháy thêm một lúc rồi tắt.</summary>
public sealed class SoulLightPreset : GuPreset
{
    private const float Fly = 0.4f, Burn = 0.8f;
    private readonly BillboardBatch _flames, _smoke;
    private readonly OmniLight3D? _light;

    public SoulLightPreset()
    {
        _flames = Boards(30, CorpseShaders.Wisp, "Flames", 2).Ghostly(1.7f);
        _smoke = Mist(22, new("243a3a"), new("6ba79c"));
        _light = AddLight(CorpseLooks.GhostLight, 3.5f);
    }

    public override float Life => Fly + Burn + 0.3f;

    protected override void Draw(float t)
    {
        var to = new Vector3(0, GroundNow(3, 1)(0, 0) + 0.05f, 0);
        var from = LocalOrigin(new Vector3(-2, 1.3f, 0));
        float u = Smooth(t / Fly), left = 1 - Smooth((t - Fly - Burn) / 0.3f), land = Sat((t - Fly) / 0.2f);
        Vector3 At(float k) => from.Lerp(to, k) + Vector3.Up * (0.9f * MathF.Sin(MathF.PI * k));
        if (t < Fly + 0.15f)
            for (int i = 0; i < 16; i++)
            {
                float k = u - 0.022f * i;
                if (k <= 0 && i > 0) break;
                // Một đốm lửa ở đầu, sau lưng là đuôi khói lạnh thưa dần (không phải hàng ngọn lửa nối nhau).
                float left_ = 1 - i / 16f, s = 0.42f * (0.45f + 0.55f * left_);
                if (i < 3) _flames.Emit(At(k) - Vector3.Up * s * 0.4f, s * (1.1f - 0.25f * i), s * (1.6f - 0.4f * i), new Color(i * 0.17f, (1 - 0.3f * i) * (1 - land), 0.5f, 0));
                _smoke.Emit(At(k), s * 1.3f, s * 1.3f, new Color(i * 0.29f % 1, 0.85f * left_ * (1 - land), 0.15f, 0));
            }
        if (land > 0)
            for (int i = 0; i < 8; i++)
            {
                float s = (0.2f + 0.12f * MathF.Sin(i * 2.3f + 1.4f)) * land * left * (1 + 0.5f * MathF.Sin(MathF.PI * Sat((t - Fly) / 0.3f)));
                _flames.Emit(to + Radial(i * 0.8f, 0, 0.12f + 0.03f * i), s * 1.1f, s * 2.6f, new Color(i * 0.13f, 0.9f * left, 0.2f, 0));
            }
        if (_light != null) { _light.Position = At(u) + Vector3.Up * 0.3f; _light.LightEnergy = 0.9f * left; }
    }
}
