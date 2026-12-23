using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Thôi Thi Tà Khí: lửa ma từ tay chủ bay sang thú rồi đậu ở mắt và hai tay trước, bùng lên mỗi khi thú ra đòn. Hết giờ thì lụi từ tay lên mắt.</summary>
public sealed class GhostFirePreset : PetBuffPreset
{
    private readonly BillboardBatch _flames, _smoke;
    private readonly OmniLight3D? _light;

    public GhostFirePreset()
    {
        _flames = Boards(26, CorpseShaders.Wisp, "Flames", 3).Ghostly(1.7f);
        _smoke = Mist(18, new("20383a"), new("6ba79c"));
        _light = AddLight(CorpseLooks.GhostLight, 2.6f);
    }

    protected override float Outro => 0.7f;

    private Vector3 HandAt(int h) => At(h == 0 ? RightHand : LeftHand, Forward * (0.28f * BodyHeight) + Forward.Cross(Vector3.Up) * ((h == 0 ? 1 : -1) * 0.2f * BodyHeight) + Vector3.Up * (0.35f * BodyHeight));

    protected override void DrawFlight(Vector3 from, float k)
    {
        for (int h = 0; h < 2; h++)
            for (int i = 0; i < 7; i++)
            {
                float u = Smooth(k) * 1.1f - 0.035f * i;
                if (u is < 0 or > 1) continue;
                var side = Vector3.Up.Cross(HandAt(h) - from).Normalized() * ((h == 0 ? 1 : -1) * 0.7f * MathF.Sin(MathF.PI * u));
                float s = 0.36f - 0.03f * i;
                var p = from.Lerp(HandAt(h), u) + side + Vector3.Up * (0.4f * MathF.Sin(MathF.PI * u));
                if (i < 2) _flames.Emit(p - Vector3.Up * s * 0.4f, s, s * 1.5f, new Color((i * 0.17f + h * 0.4f) % 1, 1 - 0.4f * i, 0.4f, 0));
                _smoke.Emit(p, s * 1.2f, s * 1.2f, new Color(i * 0.29f % 1, 0.8f * (1 - i / 7f), 0.15f, 0));
            }
    }

    protected override void DrawWorn(float t, float landed, float shown)
    {
        float burst = 1 - Smooth((t - ProcAt) / 0.4f), leave = Leaving(t), hands = 1 - Smooth(leave * 1.8f), size = 0.115f * BodyHeight;
        for (int h = 0; h < 2; h++)
        {
            var at = HandAt(h);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + t * 1.6f, beat = 0.8f + 0.2f * MathF.Sin(t * 8 + i * 2.2f + h), s = size * (1 + 0.8f * burst) * beat;
                _flames.Emit(at + Radial(a, -0.35f * s, 0.045f * BodyHeight), s * 0.95f, s * 2, new Color((i * 0.23f + h * 0.4f) % 1, 0.85f * shown * hands, 0.4f * burst, 0));
            }
            for (int i = 0; i < 3; i++)
            {
                float k = (i / 3f + t * 0.8f) % 1, s = (0.1f + 0.13f * k) * BodyHeight;
                _smoke.Emit(at + Vector3.Up * (0.25f * k * BodyHeight), s, s, new Color(i * 0.31f, 0.3f * shown * hands * MathF.Sin(MathF.PI * k), k, 0));
            }
        }
        var head = At(Head, Vector3.Up * 0.9f * BodyHeight + Forward * 0.15f * BodyHeight) + Vector3.Up * (0.03f * BodyHeight) + Forward * (0.06f * BodyHeight);
        var across = Forward.Cross(Vector3.Up).Normalized();
        for (int i = 0; i < 2; i++)
        {
            float s = 0.085f * BodyHeight * (1 + 0.5f * burst);
            _flames.Emit(head + across * ((i * 2 - 1) * 0.022f * BodyHeight) - Vector3.Up * 0.2f * s, s * 0.65f, s * 1.6f, new Color(0.2f + i * 0.4f, 0.95f * (1 - Smooth((leave - 0.4f) / 0.6f)) * Sat(landed * 3), 0.2f, 0));
        }
        if (_light != null) { _light.Position = Forward * 0.3f * BodyHeight + Vector3.Up * 0.45f * BodyHeight; _light.LightEnergy = shown * (0.35f + 0.8f * burst); }
    }
}

/// <summary>Tam Âm Nghịch Nguyên: ba đốm lửa ma lơ lửng sau vai thú, trôi chậm quanh gáy.</summary>
public sealed class TripleFlamePreset : PetBuffPreset
{
    private readonly BillboardBatch _flames;

    public TripleFlamePreset() => _flames = Boards(6, CorpseShaders.Wisp, "Flames", 3).Ghostly(1.8f);

    protected override void DrawWorn(float t, float landed, float shown)
    {
        float back = MathF.Atan2(-Forward.Z, -Forward.X), burst = 1 - Smooth((t - ProcAt) / 0.4f);
        for (int i = 0; i < 3; i++)
        {
            float a = back + (i - 1) * 0.85f + 0.12f * MathF.Sin(t * 0.9f + i * 2), s = 0.12f * BodyHeight * (0.9f + 0.1f * MathF.Sin(t * 7 + i * 2.4f)) * (1 + 0.5f * burst) * shown;
            var p = Radial(a, (0.9f + 0.09f * (i == 1 ? 1 : 0) + 0.02f * MathF.Sin(t * 1.7f + i)) * BodyHeight, 0.3f * BodyHeight);
            _flames.Emit(p, s, s * 2.1f, new Color(i * 0.31f, 0.95f * shown, 0.1f, 0));
        }
    }
}

/// <summary>Ngũ Thể Bất Tề: lớp hơi máu đặc trùm thêm lên vai và gáy của thú đang cuồng bạo.</summary>
public sealed class BloodVeilPreset : PetBuffPreset
{
    private readonly BillboardBatch _steam;

    public BloodVeilPreset() => _steam = Mist(18, new("3a0a0a"), new("a8301f"));

    protected override void DrawWorn(float t, float landed, float shown)
    {
        for (int i = 0; i < 18; i++)
        {
            float phase = i * 0.618f % 1, k = (phase + t * 0.55f) % 1, a = i * 2.4f + 0.7f * k, h = 0.62f + 0.2f * (i * 0.37f % 1), size = (0.26f + 0.28f * k) * BodyHeight;
            _steam.Emit(Radial(a, (h + 0.24f * k) * BodyHeight, Girth(h) + 0.05f * BodyHeight * k), size, size, new Color(phase, 0.7f * shown * MathF.Sin(MathF.PI * k), 0.6f * k, 0));
        }
    }
}

/// <summary>
/// Tà Độc Công: khói đặc quanh chân thú, tám tua khói lệch cỡ bò ra tới mép vùng độc. Vùng rộng và luôn bật nên cố ý rất thưa, không vẽ mép.
/// </summary>
public sealed class CreepingMiasmaPreset : PetBuffPreset
{
    private const int Tendrils = 8, Links = 7, Feet = 18;
    private readonly float _radius;
    private readonly BillboardBatch _smoke;
    private Func<float, float, float>? _ground;
    private Vector3 _groundAt;

    public CreepingMiasmaPreset(float radius)
    {
        _radius = radius;
        _smoke = Mist(Tendrils * Links + Feet + 14, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
    }

    protected override float Outro => 1f;

    protected override void DrawFlight(Vector3 from, float k)
    {
        for (int i = 0; i < 14; i++)
        {
            // Trườn sát đất từ chân người tung sang thú.
            float u = Smooth(k) * 1.2f - 0.05f * i;
            if (u is < 0 or > 1) continue;
            float size = 0.75f - 0.025f * i;
            _smoke.Emit(new Vector3(from.X * (1 - u), 0.25f, from.Z * (1 - u)) + Vector3.Up.Cross(from).Normalized() * (0.3f * MathF.Sin(i * 1.9f)), size, size, new Color(i * 0.21f % 1, 1.3f * (1 - i / 16f), 0.4f, 0));
        }
    }

    protected override void DrawWorn(float t, float landed, float shown)
    {
        if (!Root.IsInsideTree()) return;
        // Thú di chuyển liên tục: chỉ đo lại mặt đất khi đã đi một quãng.
        if (_ground == null || _groundAt.DistanceTo(Root.GlobalPosition) > 0.6f) { _ground = GroundNow(12, _radius); _groundAt = Root.GlobalPosition; }
        float settle = Leaving(t);
        for (int i = 0; i < Feet; i++)
        {
            float phase = i * 0.618f % 1, k = (phase + t * 0.38f) % 1, a = i * 2.4f + 0.9f * k, r = (0.12f + 0.32f * k) * BodyHeight, size = (0.28f + 0.22f * k) * BodyHeight;
            _smoke.Emit(Radial(a, (0.1f + 0.1f * MathF.Sin(MathF.PI * k)) * BodyHeight * (1 - 0.7f * settle), r), size, size, new Color(phase, 1.5f * shown * MathF.Sin(MathF.PI * k), k * 0.6f, 0));
        }
        var rng = new VfxStream(Seed, 7);
        for (int i = 0; i < Tendrils; i++)
        {
            float a = i * MathF.Tau / Tendrils + 0.6f * (rng.Next() - 0.5f), reach = _radius * (0.62f + 0.38f * rng.Next()), every = 3.2f + 1.6f * rng.Next(), k = (rng.Next() + t / every) % 1, curl = (rng.Next() - 0.5f) * 1.1f;
            for (int j = 0; j < Links; j++)
            {
                float u = k * 1.25f - 0.045f * j;
                if (u is <= 0.02f or >= 1) continue;
                float b = a + curl * u + 0.12f * MathF.Sin(u * 9 + i), r = 0.5f + (reach - 0.5f) * u, x = MathF.Cos(b) * r, z = MathF.Sin(b) * r, size = 0.75f - 0.06f * j;
                _smoke.Emit(new Vector3(x, _ground(x, z) + 0.18f, z), size, size * 0.8f, new Color((i * 0.29f + j * 0.13f) % 1, 1.05f * shown * MathF.Sin(MathF.PI * u) * (1 - j / (Links + 2f)), 0.3f + 0.4f * u, 0));
            }
        }
    }
}

/// <summary>Nhịp độc của hào quang quanh thú: khói liếm từ chân lên ngực từng người trúng rồi tụt xuống.</summary>
public sealed class MiasmaLickPreset : PetStrikePreset
{
    private const int Puffs = 8;
    private readonly BillboardBatch _smoke;

    public MiasmaLickPreset(float radius) : base(radius) => _smoke = Mist(MaxVictims * Puffs, new("5a6448"), CorpseLooks.MiasmaUnder);

    public override float Life => 0.85f;

    protected override void DrawBlow(float t)
    {
        float k = t / Life, climb = MathF.Sin(MathF.PI * MathF.Pow(k, 0.6f));
        int n = 0;
        foreach (var v in Victims)
        {
            var rng = new VfxStream(Seed, 3 + n++);
            for (int i = 0; i < Puffs; i++)
            {
                float h = (i + 0.5f) / Puffs, a = rng.Next() * MathF.Tau + 2.2f * k, size = 0.38f + 0.3f * rng.Next();
                _smoke.Emit(v.Feet + Radial(a, 0.12f + 1.25f * v.Chest * h * climb, 0.42f - 0.14f * h), size, size, new Color(rng.Next(), 1.2f * climb, 0.6f * k, 0));
            }
        }
    }
}

/// <summary>
/// Âm Tà Hấp Hồn Khí: mỗi lần rút được máu của thú, một bóng hồn nhỏ thoát khỏi đầu thú, lượn cong về ngực người vận công rồi tan thành nhịp khí nhạt.
/// Không có thú thì chỉ còn khí mỏng quanh người.
/// </summary>
public sealed class SoulDrainPreset : BodyPreset
{
    private const float Fly = 0.85f;
    private readonly SolidBatch _souls;
    private readonly BillboardBatch _mist;
    private readonly List<(Vector3 From, float Born, float Seed)> _flights = new();
    private float _seenProc = -100;

    public SoulDrainPreset()
    {
        _souls = Shaded(4, CorpseKit.WraithQuad, CorpseShaders.Wraith, "Souls", 2);
        _mist = Mist(40, new("2b3f3c"), new("86a89c"));
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        if (ProcAt > _seenProc)
        {
            _seenProc = ProcAt;
            if (ProcTarget is { } pet) _flights.Add((pet + Vector3.Up * 0.5f, t, _flights.Count * 0.37f % 1));
        }
        _flights.RemoveAll(f => t - f.Born > Fly + 0.5f);
        var chest = Vector3.Up * (0.62f * BodyHeight);
        int slot = 0;
        foreach (var (world, born, seed) in _flights)
        {
            if (++slot > 4) break;
            float age = t - born, k = age / Fly;
            var from = Root.ToLocal(world);
            var bend = Vector3.Up.Cross(chest - from).Normalized() * ((seed > 0.5f ? 1 : -1) * 0.22f * (chest - from).Length()) + Vector3.Up * 0.9f;
            Vector3 P(float u) => from.Lerp(chest, u) + bend * (4 * u * (1 - u) * 0.75f);
            if (k < 1)
            {
                float u = k * k * (3 - 2 * k);
                CorpseKit.Wraith(_souls, P(u), P(Math.Min(1, u + 0.03f)) - P(u - 0.01f), 1.25f * (0.45f + 0.55f * Smooth(k * 4)), 0.5f, seed, 0.95f * Smooth(k / 0.12f), Math.Max(Leaving(t), Smooth((k - 0.86f) / 0.14f)), 0.8f);
                for (int i = 0; i < 5; i++)
                {
                    float b = u - 0.07f * (i + 1);
                    if (b > 0) _mist.Emit(P(b), 0.32f + 0.05f * i, 0.32f + 0.05f * i, new Color(i * 0.23f, 0.4f * shown * (1 - i / 5f), 0.4f, 0));
                }
            }
            else
            {
                float w = (age - Fly) / 0.5f;
                for (int i = 0; i < 6; i++) _mist.Emit(chest + Radial(i * 1.05f, 0.35f * (w - 0.3f), 0.2f + 0.35f * w), 0.45f + 0.4f * w, 0.45f + 0.4f * w, new Color(i * 0.17f, 0.6f * shown * (1 - w), w, 0));
            }
        }
        // Khí mỏng cuộn quanh người trong lúc vận công.
        int n = Amount(12);
        for (int i = 0; i < n; i++)
        {
            float phase = i * 0.618f % 1, k = (phase + t * 0.32f) % 1, a = i * 2.4f + 2.6f * k, size = (0.2f + 0.16f * k) * BodyHeight;
            _mist.Emit(Radial(a, (0.05f + 0.75f * k) * BodyHeight, 0.5f - 0.22f * k), size, size, new Color(phase, 0.36f * shown * MathF.Sin(MathF.PI * k), 0.5f * k, 0));
        }
    }
}

/// <summary>Dẫn Hồn Chú trên mục tiêu của thú: ngọn lửa ma nhỏ lơ lửng trên đầu, bùng một nhịp mỗi khi thú đánh trúng.</summary>
public sealed class SoulMarkPreset : BodyPreset
{
    private readonly BillboardBatch _flames, _smoke;

    public SoulMarkPreset()
    {
        _flames = Boards(5, CorpseShaders.Wisp, "Flames", 3).Ghostly(1.8f);
        _smoke = Mist(4, new("20383a"), new("6ba79c"));
    }

    protected override void DrawBody(float t, float shown)
    {
        KeepUpright();
        float burst = 1 - Smooth((t - ProcAt) / 0.35f), late = Smooth((t - 0.3f) / 0.3f), size = (0.2f + 0.13f * burst) * late * shown;
        var at = Vector3.Up * (BodyHeight + 0.35f + 0.05f * MathF.Sin(t * 1.8f));
        for (int i = 0; i < 5; i++)
            _flames.Emit(at + Radial(i * 1.26f + t, 0, i == 0 ? 0 : 0.055f), size * (i == 0 ? 1.1f : 0.75f), size * (i == 0 ? 2.3f : 1.5f) * (0.9f + 0.1f * MathF.Sin(t * 6 + i)), new Color(i * 0.21f, 0.95f * shown, 0.4f * burst, 0));
        for (int i = 0; i < 4; i++)
        {
            float k = (i / 4f + t * 0.6f) % 1, s = 0.18f + 0.22f * k;
            _smoke.Emit(at + Vector3.Up * (0.3f + 0.4f * k), s, s, new Color(i * 0.27f, 0.35f * late * shown * MathF.Sin(MathF.PI * k), k, 0));
        }
    }
}
