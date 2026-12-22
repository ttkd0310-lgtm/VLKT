using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Hương Cổ: đàn bướm đêm lượn chậm quanh người, rắc phấn thơm. Khi khống chế được kẻ đánh mình thì hai con lao thẳng tới kẻ đó.
/// </summary>
public sealed class MothOrbitPreset : BodyPreset
{
    private const int Count = 8, Powder = 36;
    private readonly SolidBatch _moths;
    private readonly SparkBatch _dust;

    public MothOrbitPreset()
    {
        _moths = Insects(Count + 2, GuMeshes.Moth, GuLook.Moth, "Moths");
        _dust = Dust(Powder);
    }

    private Vector3 Path(float a, float h, float w, float t) =>
        Radial(a + t * w, (h + 0.07f * MathF.Sin(t * 1.9f + a * 3)) * BodyHeight, Girth(0.5f) + 0.42f + 0.16f * MathF.Sin(t * 1.3f + a * 5));

    protected override void DrawBody(float t, float shown)
    {
        var rng = new VfxStream(Seed, 1);
        int n = Amount(Count);
        float open = Smooth(t / 0.9f), leave = Leaving(t);
        for (int i = 0; i < n; i++)
        {
            float a = MathF.Tau * i / n + rng.Next() * 0.6f, h = 0.35f + 0.55f * rng.Next(), w = 0.75f + 0.5f * rng.Next();
            var at = Path(a, h, w, t);
            // Bay ra từ tay áo, hết hiệu lực thì bay tản lên.
            at = Radial(a, 0.55f * BodyHeight, 0.2f).Lerp(at, open) + (Radial(a, 0.9f, 0.9f)) * leave;
            _moths.Emit(Pose(at, Path(a, h, w, t + 0.05f) - Path(a, h, w, t), Vector3.Up, 0.27f * shown), new Color(rng.Next(), 0.05f, 0, 1));
        }
        for (int i = 0, d = Budget.Count(Amount(Powder)); i < d; i++)
        {
            float k = (rng.Next() + t * 0.35f) % 1, a = rng.Next() * MathF.Tau + t * 0.8f;
            _dust.Emit(Radial(a, (0.95f - 0.8f * k) * BodyHeight, Girth(0.5f) + 0.2f + 0.35f * rng.Next()), Vector3.Down, 0.01f, 0.012f, new Color("d6d98a"), 0.35f * shown * MathF.Sin(k * MathF.PI));
        }
        float since = t - ProcAt;
        if (since is < 0 or > 0.55f || ProcTarget is not { } world || !Root.IsInsideTree()) return;
        var to = Root.ToLocal(world);
        for (int i = 0; i < 2; i++)
        {
            float u = Smooth(since / 0.45f);
            var from = Radial(i * 2.4f, 0.7f * BodyHeight, 0.7f);
            var p = from.Lerp(to, u) + Vector3.Up * (0.5f * MathF.Sin(u * MathF.PI)) + Radial(since * 14 + i * 3, 0, 0.18f * MathF.Sin(u * MathF.PI));
            _moths.Emit(Pose(p, to - from, Vector3.Up, 0.34f * (1 - Smooth((since - 0.45f) / 0.1f))), new Color(0.2f + i * 0.4f, 0.3f, 0, 1));
        }
    }
}

/// <summary>
/// Yêu Cổ: con rết đen quấn quanh thân. Mỗi ba lần miễn khống chế còn lại là một đoạn thân, dùng dần thì rết ngắn lại;
/// mỗi lần hoá giải thì đầu rết chồm ra cắn.
/// </summary>
public sealed class CentipedeGuardPreset : BodyPreset
{
    private const int JointsPerPart = 6, MaxParts = 6;
    private readonly SolidBatch _joints, _head;
    private float _length = 5;

    public CentipedeGuardPreset()
    {
        _joints = Insects(JointsPerPart * MaxParts, GuMeshes.Joint, GuLook.Centipede, "Centipede", shadows: true);
        _head = Insects(1, GuMeshes.Beetle, GuLook.Centipede, "Head", shadows: true);
    }

    protected override float Outro => 0.7f;

    protected override void DrawBody(float t, float shown)
    {
        float parts = Charges > 0 ? Math.Clamp(MathF.Ceiling(Charges / 3f), 1, MaxParts) : 5;
        _length = Mathf.Lerp(_length, parts, 0.06f);
        float since = t - ProcAt, lunge = since is >= 0 and < 0.5f ? MathF.Sin(since / 0.5f * MathF.PI) : 0;
        int n = Math.Max(4, (int)(_length * JointsPerPart));
        float gap = 0.105f * BodyHeight / 2.1f, crawl = t * 0.42f, climb = Smooth(t / 1.1f), leave = Leaving(t);
        for (int i = 0; i <= n; i++)
        {
            // Đầu ở vai, thân quấn xoắn xuống hông; lúc mới gọi thì bò từ đất lên, hết hiệu lực thì tuột xuống.
            Vector3 At(float k)
            {
                float s = k * gap / (Girth(0.6f) + 0.07f);
                float h = Mathf.Lerp(0.02f, 0.8f - k * 0.0135f, climb) * (1 - leave * 0.95f);
                return Radial(crawl - s, h * BodyHeight + 0.018f * MathF.Sin(k * 0.9f - t * 5), Girth(h) + 0.05f + 0.12f * leave);
            }
            var p = At(i);
            var f = At(i - 0.5f) - At(i + 0.5f);
            var outward = new Vector3(p.X, 0, p.Z).Normalized();
            float size = (0.135f - 0.0016f * i) * shown * BodyHeight / 2.1f;
            // Đầu chồm ra kéo theo mấy đốt đầu, thân không đứt.
            float pull = MathF.Pow(Sat(1 - i / 8f), 1.6f) * lunge;
            p += (outward * 0.4f + Vector3.Up * 0.12f) * pull;
            if (i > 0) { _joints.Emit(Pose(p, f, outward, size), new Color(i * 0.137f % 1, 0.02f + 0.12f * lunge, 1, 0)); continue; }
            _head.Emit(Pose(p, f.Normalized() + outward * (0.4f + 2 * lunge), Vector3.Up + outward * 0.8f, size * 1.7f), new Color(0.1f, 0.08f + 0.3f * lunge, 1, 0));
        }
    }
}

/// <summary>Huyễn Cổ: kén tơ mờ bọc kín người, thấy người bên trong; bị đánh thì chỗ trúng gợn sáng, hết giờ rách từ đỉnh xuống.</summary>
public sealed class CocoonShellPreset : BodyPreset
{
    private const int Loose = 14;
    private readonly SolidBatch _shell, _silk;

    public CocoonShellPreset()
    {
        _shell = Cocoons(1, new("dfe8cf"), new("8fb084"), 0.07f);
        _silk = Silk(Loose + 12);
    }

    protected override float Outro => 0.8f;

    protected override void DrawBody(float t, float shown)
    {
        float spin = Smooth(t / 0.6f), leave = Leaving(t), since = t - ProcAt;
        float hit = since is >= 0 and < 0.45f ? 1 - since / 0.45f : 0;
        float breath = 1 + 0.012f * MathF.Sin(t * 2.4f) + 0.03f * hit;
        var size = new Vector3(0.36f, 0.57f, 0.36f) * BodyHeight * breath;
        size.X *= Mathf.Lerp(1.35f, 1, spin); size.Z = size.X;
        var mid = new Vector3(0, 0.51f * BodyHeight, 0);
        float glint = 0.5f * hit + 0.12f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 1.1f), 8);
        _shell.Emit(new Transform3D(new Basis(Vector3.Up, t * 0.12f).Scaled(size), mid), new Color(0.6f, spin * (1 - 0.4f * leave), leave, glint));
        var rng = new VfxStream(Seed, 2);
        for (int i = 0; i < Loose; i++)
        {
            // Sợi còn bay lúc quấn, và mép kén bung ra lúc rách.
            float a = rng.Next() * MathF.Tau, k = rng.Next() * 1.6f - 0.8f, seed = rng.Next();
            float r = MathF.Sqrt(1 - k * k) * size.X, whip = 0.8f * (1 - spin) + 0.9f * leave;
            if (whip < 0.02f) continue;
            float w = a + (1 - spin) * 7;
            var from = mid + new Vector3(MathF.Cos(w) * r, k * size.Y, MathF.Sin(w) * r);
            var to = mid + new Vector3(MathF.Cos(w + 0.7f) * (r + whip), k * size.Y - 0.6f * leave + 0.1f, MathF.Sin(w + 0.7f) * (r + whip));
            Thread(_silk, from, to, 0.012f, 0.8f * (1 - leave), seed, 0, 0.12f);
        }
        // Chân kén neo xuống đất.
        for (int i = 0; i < 12; i++)
        {
            float a = MathF.Tau * i / 12 + rng.Next() * 0.3f, r = size.X * (1.25f + 0.5f * rng.Next());
            Thread(_silk, mid + new Vector3(MathF.Cos(a) * size.X * 0.6f, -size.Y * 0.8f, MathF.Sin(a) * size.X * 0.6f), Radial(a + 0.15f, 0.01f, r), 0.012f, 0.75f * spin * (1 - leave), rng.Next(), 0, 0.03f);
        }
    }
}

/// <summary>Linh Cổ: một con cổ ngọc đậu trên vai người được trao; khi chặn bớt đòn thì xoè cánh sáng lên.</summary>
public sealed class JadeGuPreset : BodyPreset
{
    private const int Motes = 14;
    private readonly SolidBatch _gu;
    private readonly SparkBatch _motes;
    private readonly OmniLight3D? _light;

    public JadeGuPreset()
    {
        _gu = Insects(1, GuMeshes.Moth, GuLook.Jade, "Jade", shadows: true);
        _motes = Dust(Motes);
        _light = AddLight(new("8ff0c0"), 2.2f);
    }

    protected override void DrawBody(float t, float shown)
    {
        float since = t - ProcAt, guard = since is >= 0 and < 0.7f ? MathF.Sin(MathF.Min(1, since / 0.7f) * MathF.PI) : 0;
        float land = Smooth(t / 0.6f), leave = Leaving(t);
        var seat = new Vector3(0.02f, 0.86f * BodyHeight, 0.155f * BodyHeight);
        var at = seat + new Vector3(0, 0.25f, 0.2f) * (1 - land) + new Vector3(0.2f, 0.7f, 0.3f) * leave + Vector3.Up * (0.1f * guard);
        float fan = 0.18f + 0.1f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 1.4f), 6);
        float size = 0.34f * shown * (1 + 0.45f * guard);
        _gu.Emit(Pose(at, new Vector3(1, 0.25f, 0.25f), Vector3.Up, size), new Color(0.35f, 0.04f + 0.14f * guard, 0, Math.Max(Math.Max(fan, 1 - land), Math.Max(guard, leave))));
        if (_light != null) { _light.Position = at + Vector3.Up * 0.15f; _light.LightEnergy = shown * (0.3f + 0.5f * guard); }
        var rng = new VfxStream(Seed, 3);
        for (int i = 0, n = Budget.Count(Amount(Motes)); i < n; i++)
        {
            float k = (rng.Next() + t * 0.4f) % 1, a = rng.Next() * MathF.Tau + t;
            float r = 0.12f + 0.2f * k + 0.5f * guard;
            _motes.Emit(at + Radial(a, 0.25f * k - 0.05f, r), Vector3.Up, 0.009f, 0.02f, new Color("9ff5c8"), shown * (0.5f + guard) * MathF.Sin(k * MathF.PI));
        }
    }
}
