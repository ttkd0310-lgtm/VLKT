using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace VLKT.Presentation.Vfx.Mdx;

/// <summary>
/// Phát hạt và dải của một model đang tự chạy hoạt hoạ (thú cưỡi, ngoại trang, vũ khí, hình đồng hành).
/// Mốc thời gian lấy theo clip mà AnimationPlayer của model đang phát, nên hạt bật tắt đúng theo hoạt hoạ gốc.
/// </summary>
public partial class MdxEmitterHost : Node3D
{
    private static readonly Dictionary<string, MdxSidecar?> Sidecars = new();

    private MdxSidecar _sc = null!;
    private AnimationPlayer? _anim;
    private Skeleton3D? _skeleton;
    private readonly List<MdxParticleEmitter> _particles = new();
    private readonly List<MdxRibbonEmitter> _ribbons = new();
    private float _idleMs;

    /// <summary>Gắn bộ phát vào model đã nạp từ <paramref name="glbPath"/>; model không có hạt hay dải thì bỏ qua.</summary>
    public static void AttachTo(Node3D model, string glbPath)
    {
        if (!Sidecars.TryGetValue(glbPath, out var sc))
        {
            string file = Path.ChangeExtension(glbPath, ".vfx.json");
            Sidecars[glbPath] = sc = File.Exists(file) ? MdxSidecar.Load(file) : null;
        }
        if (sc == null || sc.ParticleEmitters2.Count + sc.RibbonEmitters.Count == 0) return;
        model.AddChild(new MdxEmitterHost
        {
            Name = "Emitters", _sc = sc,
            _anim = ActorAnimator.FindAnimationPlayer(model), _skeleton = MdxEffect.FindSkeleton(model),
        });
    }

    public override void _Ready()
    {
        foreach (var d in _sc.ParticleEmitters2)
            _particles.Add(new MdxParticleEmitter(d, _sc, this, MdxEffect.Binder(this, _skeleton, d.Name, d.Pivot), followScale: true));
        foreach (var d in _sc.RibbonEmitters)
            if (!CutByAlphaTest(d)) _ribbons.Add(new MdxRibbonEmitter(d, _sc, this, MdxEffect.Binder(this, _skeleton, d.Name, d.Pivot)));
    }

    /// <summary>Lớp cắt alpha của WC3 bỏ mọi điểm có alpha dưới 0,75, nên dải mờ hơn mức đó không bao giờ hiện.</summary>
    private static bool CutByAlphaTest(MdxRibbonDef d) => d.FilterMode == 1 && d.Tracks.Alpha == null && d.Alpha < .75f;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        float dt = (float)delta;
        var seq = _anim != null && _anim.CurrentAnimation != "" ? _sc.Sequence(_anim.CurrentAnimation) : null;
        float t;
        if (seq != null) t = seq.StartMs + (float)_anim!.CurrentAnimationPosition * 1000f;
        else
        {
            seq = _sc.Sequences.Find(s => s.Name.StartsWith("stand", StringComparison.OrdinalIgnoreCase)) ?? (_sc.Sequences.Count > 0 ? _sc.Sequences[0] : null);
            _idleMs += dt * 1000f;
            t = seq == null ? _idleMs : seq.StartMs + _idleMs % Math.Max(1f, seq.EndMs - seq.StartMs);
        }
        float start = seq?.StartMs ?? 0, end = seq?.EndMs ?? 0;
        foreach (var p in _particles) p.Update(dt, t, start, end, true);
        foreach (var r in _ribbons) r.Update(dt, t, start, end, true);
    }
}
