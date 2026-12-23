using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Buff của người luyện thi đặt lên Cương Thi: khi vừa nhận thì khí bay từ tay chủ tới thú trong <see cref="Travel"/> giây, tới nơi mới hiện trên thân.
/// </summary>
public abstract class PetBuffPreset : BodyPreset
{
    protected const float Travel = 0.42f;
    private Node3D? _actor;
    private bool _searched;
    protected Node3D? Actor => _actor;
    protected BoneAnchor? Head, RightHand, LeftHand;

    protected sealed override void DrawBody(float t, float shown)
    {
        KeepUpright();
        if (!_searched && Root.IsInsideTree())
        {
            _searched = true;
            for (var n = Root.GetParent(); n != null && _actor == null; n = n.GetParent()) if (n is Node3D a && a.HasMeta(UndeadLook.HeightMeta)) _actor = a;
            if (_actor != null)
            {
                BodyHeight = (float)_actor.GetMeta(UndeadLook.HeightMeta);
                (Head, RightHand, LeftHand) = (BoneAnchor.Head(_actor), BoneAnchor.Hand(_actor, true), BoneAnchor.Hand(_actor, false));
            }
        }
        float landed = Origin == null ? 10 : t - Travel;
        if (landed < 0) DrawFlight(LocalOrigin(Vector3.Up), Sat(t / Travel));
        DrawWorn(t, landed, Origin == null ? shown : Smooth(landed / 0.35f) * (1 - Smooth(Leaving(t))));
    }

    protected Vector3 Forward => _actor?.GlobalBasis.X.Normalized() ?? Vector3.Right;
    protected Vector3 At(BoneAnchor? bone, Vector3 fallback) => bone is { Alive: true } ? Root.ToLocal(bone.World) : fallback;

    protected virtual void DrawFlight(Vector3 from, float k) { }
    /// <param name="landed">Giây kể từ khi khí tới nơi.</param>
    protected abstract void DrawWorn(float t, float landed, float shown);
}

/// <summary>
/// Thi Liệt Ma Công: huyết sát lao từ tay chủ vào ngực thú rồi bốc thành hơi đỏ đen từ lưng và vai, kéo vệt khi thú chạy.
/// Hết giờ thì nguội thành khói xám.
/// </summary>
public sealed class BloodFrenzyPreset : PetBuffPreset
{
    private const int Steam = 26, Tongues = 14;
    private readonly BillboardBatch _steam, _tongues, _ash;
    private readonly SparkBatch _embers;
    private readonly List<(Vector3 At, float Born)> _trail = new();
    private readonly OmniLight3D? _light;

    public BloodFrenzyPreset()
    {
        _steam = Mist(Steam + 14, CorpseLooks.BloodTint, CorpseLooks.BloodUnder);
        _ash = Mist(10, new("4a4a48"), new("6a6864"));
        _tongues = Boards(Tongues + 8, ElementShaders.Flame, "Tongues", 2).Tint(new("ff7a4a"), new("a8120a"), new("3a0204"), 1.35f);
        _embers = Dust(16);
        _light = AddLight(CorpseLooks.BloodLight, 3.2f);
    }

    protected override float Outro => 0.6f;

    protected override void DrawFlight(Vector3 from, float k)
    {
        var to = Vector3.Up * 0.6f * BodyHeight;
        for (int i = 0; i < 12; i++)
        {
            float u = Smooth(k) * 1.15f - i * 0.035f;
            if (u is < 0 or > 1) continue;
            var p = from.Lerp(to, u) + Vector3.Up * (0.35f * MathF.Sin(MathF.PI * u));
            float size = (0.62f - 0.035f * i) * (0.6f + 0.4f * k);
            _steam.Emit(p, size, size, new Color(i * 0.21f % 1, 0.8f, i / 14f, 0));
            if (i < 6) _tongues.Emit(p - Vector3.Up * size * 0.35f, size * 0.7f, size * 0.95f, new Color(i * 0.37f % 1, 0.9f, 0.4f, 0));
        }
    }

    protected override void DrawWorn(float t, float landed, float shown)
    {
        float burst = 1 - Smooth((t - ProcAt) / 0.45f), slam = 1 - Smooth(landed / 0.5f), heat = 1 + 0.6f * burst + 0.9f * slam, leave = Leaving(t);
        var rng = new VfxStream(Seed, 1);
        var back = -Forward;
        float baseAngle = MathF.Atan2(back.Z, back.X);
        int n = Amount(Steam);
        for (int i = 0; i < n; i++)
        {
            float phase = rng.Next(), k = (phase + t * (0.75f + 0.3f * rng.Next())) % 1, seed = rng.Next(), a = baseAngle + (rng.Next() - 0.5f) * 3.3f;
            float h = 0.5f + 0.32f * rng.Next(), size = (0.2f + 0.5f * k) * 0.62f * BodyHeight;
            var p = Radial(a, h * BodyHeight + 0.42f * k * BodyHeight * heat * 0.7f, Girth(h) * 0.8f + 0.1f * k) + back * (0.28f * k);
            _steam.Emit(p, size, size, new Color(seed, 0.95f * shown * MathF.Sin(MathF.PI * MathF.Sqrt(k)), k * 0.8f, 0));
        }
        n = Amount(Tongues);
        for (int i = 0; i < n; i++)
        {
            float a = baseAngle + (i / (float)n - 0.5f) * 3.6f, h = 0.56f + 0.22f * rng.Next(), seed = rng.Next(), beat = 0.75f + 0.25f * MathF.Sin(t * 6 + seed * 30);
            float size = (0.17f + 0.1f * rng.Next()) * BodyHeight * heat * beat;
            _tongues.Emit(Skin(a, h, -0.03f), size * 0.8f, size * 1.5f, new Color(seed, 0.7f * shown * (1 - leave), 0.2f * heat, 0));
        }
        for (int i = 0, m = Budget.Count(16); i < m; i++)
        {
            float k = (rng.Next() + t * 0.9f) % 1, a = rng.Next() * MathF.Tau;
            _embers.Emit(Radial(a, (0.45f + 0.8f * k) * BodyHeight, Girth(0.6f) + 0.2f * k), Vector3.Up, 0.009f, 0.07f, new Color("ff5a30"), 0.9f * shown * MathF.Sin(k * MathF.PI) * heat);
        }
        DrawTrail(t, shown);
        if (leave > 0)
            for (int i = 0; i < 10; i++)
                _ash.Emit(Radial(i * 2.4f, (0.35f + 0.06f * i + 0.25f * leave) * BodyHeight, 0.3f), 0.5f + 0.5f * leave, 0.5f + 0.5f * leave, new Color(i * 0.13f, 0.5f * MathF.Sin(MathF.PI * leave), leave, 0));
        if (_light != null) { _light.Position = Vector3.Up * 0.7f * BodyHeight + back * 0.3f; _light.LightEnergy = 0.7f * shown * heat; }
    }

    /// <summary>Vệt khí nằm lại chỗ thân vừa đi qua.</summary>
    private void DrawTrail(float t, float shown)
    {
        var here = Root.GlobalPosition;
        if (_trail.Count == 0 || _trail[^1].At.DistanceTo(here) > 0.32f) _trail.Add((here, t));
        _trail.RemoveAll(p => t - p.Born > 0.5f);
        if (_trail.Count > 12) _trail.RemoveRange(0, _trail.Count - 12);
        foreach (var (at, born) in _trail)
        {
            var p = Root.ToLocal(at);
            if (p.Length() < 0.35f) continue;
            float k = (t - born) / 0.5f, size = 0.5f + 0.4f * k;
            _steam.Emit(p + Vector3.Up * (0.6f + 0.2f * k) * BodyHeight, size, size, new Color(born * 1.7f % 1, 0.4f * shown * (1 - k), k, 0));
        }
    }
}
