using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Mdx;
using VLKT.Presentation.Vfx.Native;

namespace VLKT.Tools;

/// <summary>
/// Phòng thử không có host nên giả phần host báo: hình buff / debuff bám trên người, hình bám sau khi trúng đòn, đòn nổ trễ, và các đợt trúng
/// của vùng thường lên cọc gỗ đứng sát trong / sát ngoài mép vùng.
/// Tham số: debuffs=id,id (lên mục tiêu), buffs=id,id (lên người thi triển), remain=giây còn lại, charges=số lần, proc=giây phát huy tác dụng,
/// end=giây buff mất.
/// </summary>
public partial class VfxLab
{
    private static string? Arg(string name) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..];

    private static float Number(string name, float fallback) =>
        float.TryParse(Arg(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

    private void SetupVictimArgs()
    {
        // Chờ hoạt hoạ đứng chạy rồi mới đo dáng người.
        After(0.3f, () =>
        {
            WearBuffs(Arg("debuffs"), _targetActor, _caster);
            WearBuffs(Arg("buffs"), _caster, _targetActor);
        });
    }

    private void WearBuffs(string? ids, Node3D? actor, Node3D? other)
    {
        if (string.IsNullOrEmpty(ids) || actor == null) return;
        foreach (string id in ids.Split(','))
        {
            if (_ovr.Buffs.TryGetValue(id, out var art) && NativeVfxPresets.Effect(art, -1f) is { } fx) WearBuff(fx, actor, other);
            else GD.PushWarning($"[VFX] buff '{id}' không có hình riêng");
        }
    }

    private void WearBuff(MdxEffect fx, Node3D actor, Node3D? other)
    {
        float start = Number("remain", 12);
        if (fx.Preset is BodyPreset body)
        {
            body.Remaining = start;
            body.Charges = (int)Number("charges", 0);
            body.Fit(actor);
            float clock = 0;
            // Trừ dần thời gian còn lại như BuffFeedback làm trong game.
            var tick = fx.CreateTween().SetLoops();
            tick.TweenCallback(Callable.From(() => { clock += 0.1f; body.Remaining = Math.Max(0, start - clock); })).SetDelay(0.1);
        }
        actor.AddChild(fx);
        if (Number("proc", -1) is >= 0 and var proc)
            After(proc, () => fx.Preset?.Proc(other != null ? other.GlobalPosition + Vector3.Up * 1.2f : null));
        if (Number("end", -1) is >= 0 and var end) After(end, fx.Cancel);
    }

    /// <summary>Hình bám (linger) và đòn nổ trễ (wave) của bước thêm mới, tính từ lúc chiêu bung ra.</summary>
    private void ScheduleVictimSteps(int castId, SkillDefinition s, Vector3 aim)
    {
        float gate = s.Cast is { Gated: true } spec ? (float)spec.EffectiveGate : 0;
        foreach (var step in s.Vfx.Steps)
        {
            if (s.Effects.ElementAtOrDefault(step.EffectIndex) is not { } eff) continue;
            var added = step;
            if (step.Kind == "linger" && _targetActor != null)
                After(gate + (float)eff.Delay + 0.3f, () =>
                {
                    if (_targetActor == null) return;
                    _player?.Linger(added, _targetActor);
                    foreach (var kid in eff.OnHit)
                        for (int w = 0; w < kid.Waves; w++)
                            After((float)(kid.Delay + w * kid.WaveInterval), () => { if (_targetActor != null) _player?.LingerBeat(added, _targetActor); });
                });
            else if (step.Kind == "wave")
                After(gate + Number("burst", (float)eff.Delay), () => _player?.PlaceScatter(added, aim));
        }
        if (s.Cast is { HoldFromPulses: true, PulseEffectIndex: >= 0 }) return; // cầm khúc: VfxLabSongs báo theo nhịp
        for (int i = 0; i < s.Effects.Count; i++)
            if (string.IsNullOrEmpty(s.Effects[i].ZoneGroup) && s.Effects[i] is { Waves: > 1, Radius: > 3 }) SchedulePlainZone(castId, i, s.Effects[i], gate, aim);
    }

    private void SchedulePlainZone(int castId, int index, SkillEffectDef eff, float gate, Vector3 aim)
    {
        var dir = aim.LengthSquared() > 1e-4f ? aim.Normalized() : Vector3.Right;
        bool moving = eff.WaveAdvance > 0;
        Vector3 CentreOf(int wave)
        {
            if (!moving) return aim;
            var (x, z) = SkillHitShapeResolver.WaveCenter(eff, wave, 0, 0, dir.X, dir.Z);
            return new Vector3((float)x, 0, (float)z);
        }
        float r = (float)eff.Radius;
        var home = CentreOf(moving ? 2 : 0);
        var spots = new List<Vector3> { new(r - 0.15f, 0, 0), new(0, 0, r - 0.15f), new(-r * 0.5f, 0, -r * 0.4f), new(r * 0.3f, 0, 0.6f), new(-r - 0.4f, 0, 0), new(0, 0, -r - 0.4f) };
        var posts = spots.Select(p => MakePost(home + p)).ToList();
        for (int w = 0; w < eff.Waves; w++)
        {
            int wave = w;
            After(gate + (float)(eff.Delay + w * eff.WaveInterval), () =>
            {
                var centre = CentreOf(wave);
                _player?.StrikeZone(castId, index, spots.Select(p => home + p).Where(p => p.DistanceTo(centre) <= r).ToList());
            });
        }
        After(gate + (float)(eff.Delay + eff.Waves * eff.WaveInterval), () => posts.ForEach(p => p.QueueFree()));
    }
}
