using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Tà Linh Đại Pháp lúc gồng: các bóng hồn trồi từ đất quanh chỗ gọi, lượn vòng rồi bị hút về một điểm. Gắn vào người thi triển.</summary>
public sealed class SoulGatherPreset : GuPreset
{
    private const int Souls = 11;
    private readonly float _forward;
    private readonly SolidBatch _souls;
    private readonly BillboardBatch _mist;

    public SoulGatherPreset(float forward)
    {
        _forward = forward;
        _souls = Shaded(Souls, CorpseKit.WraithQuad, CorpseShaders.Wraith, "Souls", 2);
        _mist = Mist(20, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
    }

    public override float Life => 1.5f;

    protected override void Draw(float t)
    {
        var at = AheadOf(Root, _forward);
        KeepUpright();
        var ground = GroundNow(6, _forward + 2);
        at.Y = ground(at.X, at.Z);
        var rng = new VfxStream(Seed, 1);
        float full = Smooth(t / 1.5f);
        for (int i = 0; i < Souls; i++)
        {
            float phase = rng.Next(), k = (phase * 0.8f + t * (0.62f + 0.2f * rng.Next())) % 1, start = i * 2.4f, seed = rng.Next();
            Vector3 P(float u) => at + Radial(start + 3.4f * u, 0.1f + 1.5f * Smooth(u * 1.4f) - 0.3f * u, 2.1f * (1 - MathF.Pow(u, 1.6f)) + 0.05f);
            _souls.Material.SetShaderParameter("clock", t);
            CorpseKit.Wraith(_souls, P(k), P(k + 0.03f) - P(k), 1.35f * (0.6f + 0.4f * MathF.Sin(MathF.PI * k)), 0.62f, seed, 0.8f * Smooth(t / 0.3f) * Smooth(k / 0.15f), Smooth((k - 0.82f) / 0.18f), 0.4f + 0.6f * seed);
        }
        for (int i = 0; i < 20; i++)
        {
            float k = (i / 20f + t * 0.8f) % 1, a = i * 2.4f + 3 * k, r = 0.55f * (1 - 0.5f * k), size = 0.35f + 0.5f * full;
            _mist.Emit(at + Radial(a, 0.3f + 1.2f * k, r), size, size, new Color(i * 0.31f % 1, 0.7f * full * MathF.Sin(MathF.PI * k), 0.3f, 0));
        }
    }

    /// <summary>Điểm cách người thi triển forward mét về phía trước mặt (toạ độ hiệu ứng sau khi giữ thẳng đứng).</summary>
    internal static Vector3 AheadOf(Node3D root, float forward)
    {
        for (Node? n = root.GetParent(); n != null; n = n.GetParent())
            if (n is Node3D body and not Vfx.Mdx.MdxEffect && n.GetParent() is Node3D and not Vfx.Mdx.MdxEffect)
            {
                var d = body.GlobalBasis.X;
                d.Y = 0;
                if (d.LengthSquared() > 1e-4f) return d.Normalized() * forward;
            }
        return Vector3.Right * forward;
    }
}

/// <summary>Oán Hồn hiện hình: lá bùa cháy, bầy hồn chập vào nhau thành thân, khói đen tản ra sát đất.</summary>
public sealed class SoulArrivePreset : GuPreset
{
    private readonly SolidBatch _souls, _paper;
    private readonly BillboardBatch _mist, _flames;
    private readonly OmniLight3D? _light;

    public SoulArrivePreset()
    {
        _souls = Shaded(10, CorpseKit.WraithQuad, CorpseShaders.Wraith, "Souls", 2);
        _paper = Shaded(1, CorpseKit.Paper, CorpseShaders.Talisman, "Talisman", 3);
        _mist = Mist(40, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
        _flames = Boards(8, CorpseShaders.Wisp, "Flames", 2).Ghostly(1.4f);
        _light = AddLight(CorpseLooks.GhostLight, 4.5f);
    }

    public override float Life => 1.5f;

    protected override void Draw(float t)
    {
        var ground = GroundNow(6, 2.6f);
        float close = Smooth(t / 0.42f), out_ = Smooth((t - 0.3f) / 1.1f);
        for (int i = 0; i < 10; i++)
        {
            float a = i * MathF.Tau / 10 + 1.8f * close, r = 1.7f * (1 - close) + 0.05f;
            var p = Radial(a, 0.4f + 0.22f * i % 1.4f + 0.3f, r);
            CorpseKit.Wraith(_souls, p, -p with { Y = 0.15f }, 1.5f, 0.75f, i * 0.137f, 0.9f * Smooth(t / 0.06f), Smooth((t - 0.3f) / 0.25f), 0.9f);
        }
        CorpseKit.Talisman(_paper, new Vector3(0, 2.35f, 0), 0.5f + t * 2, 0.6f, Smooth(t / 0.05f), Sat(t / 0.5f), 1);
        for (int i = 0; i < 40; i++)
        {
            float a = i * 2.4f, seed = i * 0.37f % 1, low = i % 2, size = 0.65f + 0.9f * out_;
            float r = low > 0 ? 0.3f + 1.9f * out_ * (0.5f + 0.5f * seed) : 0.35f + 0.3f * out_, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            float h = low > 0 ? 0.2f + 0.2f * seed : 0.3f + 1.6f * seed + 0.4f * out_;
            _mist.Emit(new Vector3(x, ground(x, z) + h, z), size, size, new Color(seed, 0.85f * Smooth((t - 0.1f) / 0.15f) * (1 - out_), out_, 0));
        }
        for (int i = 0; i < 8; i++)
        {
            float k = Sat((t - 0.25f - 0.04f * i) / 0.6f), s = 0.35f * MathF.Sin(MathF.PI * k);
            _flames.Emit(Radial(i * 0.8f, 0.25f + 1.3f * k, 0.45f), s, s * 2, new Color(i * 0.17f % 1, 0.8f, 0.3f, 0));
        }
        if (_light != null) { _light.Position = Vector3.Up * 1.3f; _light.LightEnergy = 1.5f * Smooth((t - 0.2f) / 0.15f) * (1 - Smooth((t - 0.4f) / 0.6f)); }
    }
}

/// <summary>
/// Đòn của Oán Hồn: một hồn lớn cùng bầy hồn nhỏ hơn lao từ thân nó xuyên hết vùng, vuốt ma cào trên từng người trúng, khói âm kéo sát đất;
/// đợt sau cả bầy quay ngược về thân.
/// </summary>
public sealed class SoulSwarmPreset : PetStrikePreset
{
    private const int Escorts = 4, Rakes = 3, Trail = 26;
    private const float Flight = 0.40f, Contact = 0.13f;
    private readonly SolidBatch _souls, _rakes;
    private readonly BillboardBatch _mist;

    public SoulSwarmPreset() : base(WaveRadius("n003"))
    {
        _souls = Shaded(1 + Escorts, CorpseKit.WraithQuad, CorpseShaders.Wraith, "Souls", 2);
        _souls.Material.SetShaderParameter("core", new Color("8fa39c"));
        _souls.Material.SetShaderParameter("body", new Color("1d2a2e"));
        _souls.Material.SetShaderParameter("deep", new Color("05080a"));
        _rakes = Slashes(MaxVictims * Rakes, SlashLook.Ghost, "Rakes");
        _mist = Mist(Trail + MaxVictims * 3, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
    }

    public override float Life => 0.66f;

    protected override void DrawBlow(float t)
    {
        bool leaving = Blow.Turn % 2 != 0;
        var ahead = Radial(Heading, 0, 1);
        var across = Radial(Heading + MathF.PI / 2, 0, 1);
        var home = PetAt with { Y = 0 };
        float back = Math.Clamp(-home.Dot(ahead), 0.5f, Radius);
        var rng = new VfxStream(Seed, 1);
        _souls.Material.SetShaderParameter("clock", t);

        // Đi: toả từ thân Oán Hồn ra hết vùng. Về: từ mép vùng gom lại vào thân.
        void Fly(float side, float late, float length, float wide, float height, float seed)
        {
            float k = (t - late) / Flight;
            if (k is <= 0 or >= 1) return;
            Vector3 P(float u)
            {
                float s = leaving ? u : 1 - u;
                var p = ahead * Mathf.Lerp(-back, Radius * 0.95f, s) + across * (side * Radius * 0.72f * MathF.Sin(MathF.PI * 0.5f * s));
                return p with { Y = Ground(p.X, p.Z) + height + 0.35f * (2 * u - 1) * (2 * u - 1) };
            }
            float go = k * (1.35f - 0.35f * k);
            CorpseKit.Wraith(_souls, P(go), P(go + 0.03f) - P(go), length * Smooth(0.35f + k * 2.2f), wide, seed, Smooth(k / 0.10f), Smooth((k - 0.62f) / 0.38f), 1);
        }
        Fly(0, 0, 5.8f, 1.95f, 1.45f, rng.Next());
        for (int i = 0; i < Escorts; i++)
        {
            float side = (i - 1.5f) / 1.5f;
            Fly(side, 0.04f + 0.05f * (i % 2), 4.6f, 0.95f, 0.7f + 0.5f * (i % 2), rng.Next());
        }

        // Vuốt ma cào chéo trên đúng người trúng, lượt về cào ngược lại.
        var toward = (across * Side + Vector3.Down * 0.8f).Normalized();
        int slot = 0;
        foreach (var v in Victims)
        {
            // Nạn nhân nhỏ như thỏ thì vuốt vẫn đủ lớn để thấy.
            var chest = v.Feet + Vector3.Up * Math.Max(0.8f, v.Chest);
            float size = Math.Max(0.85f, v.Chest / 1.15f), start = Contact + 0.015f * slot;
            for (int i = 0; i < Rakes; i++)
            {
                float late = start + 0.018f * i, k = Sat((t - late) / 0.11f), reach = 2.1f * size;
                SlashTrail.Emit(_rakes, chest + ahead * ((i - 1) * 0.62f * size - reach * 0.8f), ahead, toward, 2.0f, reach, 0.62f * size, 1 - (1 - k) * (1 - k), Smooth((t - late - 0.18f) / 0.28f), 1, (i * 0.31f + slot * 0.17f) % 1);
            }
            float hit = (t - start) / 0.42f;
            for (int i = 0; i < 3 && hit is > 0 and < 1; i++)
                _mist.Emit(chest + ahead * (leaving ? 0.6f : -0.6f) * hit + Radial(i * 2.1f, 0.15f * i, 0.25f + 0.4f * hit), 0.8f + 0.7f * hit, 0.8f + 0.7f * hit, new Color(i * 0.3f, 0.6f * (1 - hit), hit, 0));
            slot++;
        }

        // Khói âm kéo sát đất sau lưng bầy hồn, phủ hết vùng trúng.
        for (int i = 0; i < Trail; i++)
        {
            float along = rng.Next(), side = rng.Next() * 2 - 1, seed = rng.Next(), age = t - 0.06f - 0.22f * (leaving ? along : 1 - along);
            float k = age / 0.4f;
            if (k is <= 0 or >= 1) continue;
            var p = ahead * Mathf.Lerp(-Radius, Radius, along) * MathF.Sqrt(1 - side * side * 0.8f) + across * (side * Radius * 0.85f) + ahead * ((leaving ? 0.9f : -0.9f) * k);
            float s = 0.7f + 0.9f * k;
            _mist.Emit(p with { Y = Ground(p.X, p.Z) + 0.25f + 0.25f * k }, s, s, new Color(seed, 0.42f * Smooth(k * 6) * (1 - k), k, 0));
        }
    }
}
