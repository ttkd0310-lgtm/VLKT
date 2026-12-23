using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Dấu hiệu xác bị điều khiển trên Cương Thi: hai đốm lửa ma ở mắt, bụi đất mộ theo bước chân, thi khí rỉ ra khi sắp nổ được.
/// Trên xác: một đốm lửa chập chờn ở ngực (chỉ chủ thấy) và đất vỡ quanh thân.
/// </summary>
public sealed class UndeadLookPreset : GuPreset
{
    private const int MaxPuffs = 14;
    private const float PuffLife = 0.55f, StepGap = 0.5f, WeakHealth = 0.2f;
    private readonly bool _spirit, _corpse;
    private readonly BillboardBatch _eyes, _dust, _seep;
    private readonly SolidBatch _clods;
    private readonly List<(Vector3 At, float Born, float Seed)> _puffs = new();
    private Vector3 _lastStep;
    private BoneAnchor? _head;
    private Node3D? _actor;
    private bool _searched;
    private float _weak, _call;

    public float BodyHeight { get; set; } = 2f;
    public float Health { get; set; } = 1;
    public float CorpseRemaining { get; set; } = 90;
    /// <summary>Xác của chính người đang chơi: gọi dậy được.</summary>
    public bool Callable { get; set; }
    /// <summary>Độ đậm của khói ở chân hồn triệu hồi (0..1): thân dưới tan vào khói.</summary>
    public float Hem { get; set; }

    public void RedEyes() => _eyes.Tint(new("ffd0b0"), new("e02a16"), new("4a0404"), 1.9f);

    public UndeadLookPreset(bool spirit, bool corpse)
    {
        _spirit = spirit; _corpse = corpse;
        _eyes = Boards(4, CorpseShaders.Wisp, "Eyes", 3).Ghostly(1.5f);
        _dust = Mist(MaxPuffs + (spirit ? 18 : 2), spirit ? CorpseLooks.VoidTint : CorpseLooks.DustTint, spirit ? CorpseLooks.VoidUnder : CorpseLooks.DustUnder);
        _seep = Mist(12, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _clods = Solids(corpse ? 16 : 1, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
    }

    public override float Life => 1f;

    protected override void Draw(float t)
    {
        KeepUpright();
        if (!_searched && Root.IsInsideTree())
        {
            _searched = true;
            _actor = Root.GetParent()?.GetParent() as Node3D;
            if (_actor != null) _head = BoneAnchor.Head(_actor);
            _lastStep = Root.GlobalPosition;
        }
        if (_corpse) { DrawCorpse(t); return; }
        DrawEyes(t);
        DrawSteps(t);
        DrawSeep(t);
        DrawHem(t);
    }

    private void DrawHem(float t)
    {
        for (int i = 0; i < 16 && Hem > 0; i++)
        {
            float phase = i * 0.618f % 1, k = (phase + t * 0.45f) % 1, a = i * 2.4f + 0.8f * k, size = (0.2f + 0.2f * k) * BodyHeight * (0.6f + 0.4f * Hem);
            _dust.Emit(Radial(a, (0.05f + 0.13f * (i % 3) * (1 - k)) * BodyHeight, (0.08f + 0.18f * k) * BodyHeight), size, size, new Color(phase, 0.9f * Hem * MathF.Sin(MathF.PI * k), k * 0.6f, 0));
        }
    }

    private void DrawEyes(float t)
    {
        if (_actor == null || _head is not { Alive: true }) return;
        var forward = _actor.GlobalBasis.X.Normalized();
        var side = forward.Cross(Vector3.Up).Normalized();
        var head = Root.ToLocal(_head.World) + Vector3.Up * (0.035f * BodyHeight) + forward * (0.055f * BodyHeight);
        float size = 0.05f * BodyHeight * Smooth(t / 0.5f), beat = 0.7f + 0.2f * MathF.Sin(t * 3.1f + Seed % 7);
        for (int i = 0; i < 2; i++)
            _eyes.Emit(head + side * ((i * 2 - 1) * 0.02f * BodyHeight), size * 0.6f, size * 1.25f, new Color((i * 0.37f + Seed % 11 * 0.09f) % 1, beat * 0.75f, 0, 0));
    }

    private void DrawSteps(float t)
    {
        var here = Root.GlobalPosition;
        if (new Vector2(here.X - _lastStep.X, here.Z - _lastStep.Z).Length() > StepGap)
        {
            _lastStep = here;
            if (_puffs.Count >= MaxPuffs) _puffs.RemoveAt(0);
            _puffs.Add((here, t, (_puffs.Count * 0.37f + t * 0.71f) % 1));
        }
        _puffs.RemoveAll(p => t - p.Born > PuffLife);
        foreach (var (at, born, seed) in _puffs)
        {
            float k = (t - born) / PuffLife;
            var p = Root.ToLocal(at) + new Vector3((seed - 0.5f) * 0.4f, 0.12f + 0.25f * k, (seed * 3 % 1 - 0.5f) * 0.4f);
            _dust.Emit(p, 0.45f + 0.55f * k, 0.45f + 0.55f * k, new Color(seed, (_spirit ? 0.5f : 0.38f) * (1 - k), k, 0));
        }
    }

    private void DrawSeep(float t)
    {
        _weak = Mathf.MoveToward(_weak, Health <= WeakHealth && !_spirit ? 1 : 0, 0.03f);
        if (_weak <= 0.01f) return;
        var rng = new VfxStream(Seed, 3);
        for (int i = 0; i < 9; i++)
        {
            float phase = rng.Next(), a = rng.Next() * MathF.Tau, h = (0.25f + 0.5f * rng.Next()) * BodyHeight, k = (phase + t * 0.55f) % 1;
            float r = 0.13f * BodyHeight + 0.35f * k, size = 0.35f + 0.65f * k;
            _seep.Emit(Radial(a, h - 0.45f * k * k, r), size, size, new Color(phase, 0.55f * _weak * MathF.Sin(MathF.PI * Sat(k * 1.05f)), k * 0.7f, 0));
        }
    }

    private void DrawCorpse(float t)
    {
        float sunk = 1 - Sat(CorpseRemaining / 2.2f), fade = Sat(CorpseRemaining / 10f);
        var ground = GroundNow(5, BodyHeight);
        var rng = new VfxStream(Seed, 5);
        for (int i = 0; i < 16; i++)
        {
            float a = i * 2.4f + rng.Next(), r = BodyHeight * (0.34f + 0.3f * rng.Next()), size = 0.05f + 0.11f * rng.Next();
            float x = MathF.Cos(a) * r * 1.25f, z = MathF.Sin(a) * r * 0.8f, seed = rng.Next(), rise = Smooth(t / 0.5f) * (1 - sunk);
            _clods.Emit(Tumble(new Vector3(x, ground(x, z) - size * 0.3f - size * (1 - rise), z), size, seed, 0), new Color(seed, 0, 1, 0));
        }
        _call = Mathf.MoveToward(_call, Callable ? 1 : 0, 0.03f);
        if (_call <= 0.01f) return;
        var chest = new Vector3(0, ground(0, 0) + 0.26f * BodyHeight * (1 - sunk) + 0.1f, 0);
        float flicker = 0.75f + 0.25f * MathF.Sin(t * 5.3f + 2 * MathF.Sin(t * 2.1f));
        _eyes.Emit(chest, 0.2f, 0.42f * flicker, new Color(0.31f, 0.9f * _call * flicker * (0.25f + 0.75f * fade), 0, 0));
        _seep.Emit(chest, 0.7f, 0.7f, new Color(0.7f, 0.18f * _call * fade, 0.3f, 0));
    }
}

/// <summary>Xác boss phong ấn được: thi khí mỏng rỉ lên và một lá bùa mờ lơ lửng trên ngực.</summary>
public sealed class SealMarkPreset : GuPreset
{
    private readonly SolidBatch _paper;
    private readonly BillboardBatch _seep;
    public float BodyHeight { get; set; } = 2f;

    public SealMarkPreset()
    {
        _paper = Shaded(1, CorpseKit.Paper, CorpseShaders.Talisman, "Talisman", 2);
        _seep = Mist(7, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
    }

    public override float Life => 1f;

    protected override void Draw(float t)
    {
        KeepUpright();
        float on = Smooth(t / 1.2f), h = GroundNow(3, 1)(0, 0) + 0.45f * BodyHeight + 0.45f + 0.05f * MathF.Sin(t * 1.4f);
        var turn = new Basis(Vector3.Up, 0.5f * MathF.Sin(t * 0.7f) + 0.6f) * Basis.FromScale(new Vector3(0.22f, 0.52f, 0.3f));
        _paper.Emit(new Transform3D(turn, new Vector3(0, h, 0)), new Color(0.37f, 0.55f * on, 0, 0.35f + 0.25f * MathF.Sin(t * 2.3f)));
        for (int i = 0; i < 7; i++)
        {
            float k = (i / 7f + t * 0.22f) % 1, a = i * 2.4f, size = 0.4f + 0.7f * k;
            _seep.Emit(Radial(a, 0.2f * BodyHeight + 0.7f * k, 0.3f * BodyHeight * (1 - 0.4f * k)), size, size, new Color(i * 0.137f, 0.3f * on * MathF.Sin(k * MathF.PI), k, 0));
        }
    }
}
