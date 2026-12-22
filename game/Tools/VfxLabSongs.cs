using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Tools;

/// <summary>
/// Phòng thử giả nhịp cầm khúc như host: mỗi nhịp báo Beat rồi mới báo trúng đòn, chiêu có đạn thì bắn đạn và cho trúng khi đạn bay tới cọc gỗ.
/// Tham số: song-interval=giây giữa hai nhịp, song-cut=giây khúc bị ngắt, song-proc=nhịp thứ mấy ra quạt đạn phụ, reach=bán kính (thử mật tịch).
/// </summary>
public partial class VfxLab
{
    private void ScheduleSong(int castId, SkillDefinition s, SkillCastSpec spec, Vector3 aim)
    {
        if (s.Effects.ElementAtOrDefault(spec.PulseEffectIndex) is not { } eff) return;
        float interval = Number("song-interval", (float)eff.WaveInterval), scale = interval / (float)eff.WaveInterval;
        float reach = Number("reach", (float)eff.Radius), first = (float)eff.Delay * scale;
        _player?.SetReach(castId, reach);
        bool shoots = eff.Shape == SkillShape.Line;
        var dir = aim.LengthSquared() > 1e-4f ? aim.Normalized() : Vector3.Right;
        var spots = shoots ? LaneSpots(dir) : ZoneSpots(reach);
        var actors = spots.Select(MakeActor).ToList();
        for (int w = 0; w < eff.Waves; w++)
        {
            int wave = w;
            After(first + w * interval, () =>
            {
                if (_channelCast != castId || _player == null) return;
                _player.Pulse(castId);
                if (shoots) ShootBeat(castId, s, eff, wave, dir, actors);
                else _player.StrikeZone(castId, spec.PulseEffectIndex, spots.Where(p => p.Length() <= reach).ToList());
            });
        }
        float end = first + (eff.Waves - 1) * interval + 0.03f, cut = Number("song-cut", -1);
        After(end, () => { if (_channelCast == castId) { _player?.Complete(castId); EndSong(); } });
        if (cut >= 0) After(cut, () => { if (_channelCast == castId) CancelChannel(); });
        After(end + 1.5f, () => actors.ForEach(a => a.QueueFree()));
    }

    /// <summary>Người đàn lơ lửng tới khi khúc dừng.</summary>
    private async void FloatFor(int castId, float height)
    {
        _caster!.Position = _caster.Position with { Y = height };
        while (IsInsideTree() && _channelCast == castId) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(_caster) && _caster != null) _caster.Position = _caster.Position with { Y = 0 };
    }

    private void EndSong() { _channelCast = 0; _channelSkill = null; PlayStand(); }

    private void ShootBeat(int castId, SkillDefinition s, SkillEffectDef eff, int wave, Vector3 dir, List<Node3D> actors)
    {
        if (s.Vfx.Steps.FirstOrDefault(x => x.Kind == "launch") is not { } step) return;
        var hit = s.Vfx.Steps.FirstOrDefault(x => x.Kind == "hit");
        float heading = Mathf.RadToDeg(MathF.Atan2(-dir.Z, dir.X));
        var angles = new List<double> { 0 };
        if (wave == (int)Number("song-proc", -1)) angles.AddRange(eff.Procs.FirstOrDefault(p => p.FanAnglesDeg.Count > 0)?.FanAnglesDeg ?? new());
        foreach (double a in angles)
        {
            float deg = heading + (float)a, rad = Mathf.DegToRad(deg);
            var lane = new Vector3(MathF.Cos(rad), 0, -MathF.Sin(rad));
            _player!.LaunchFromHost(new MissileLaunchDto(castId, "lab", s.Id, step.EffectIndex, wave, 0, 0, deg), step, Vector3.Zero, eff);
            if (hit == null) continue;
            foreach (var actor in actors)
            {
                float along = actor.Position.Dot(lane), off = (actor.Position - lane * along).Length();
                if (along < 0 || along > step.Distance || off > eff.LineWidth / 2) continue;
                After(along / (float)step.Speed, () => { if (IsInstanceValid(actor)) _player?.AttachHit(hit, actor, Vector3.Up * 1.2f); });
            }
        }
    }

    /// <summary>Trong làn đạn, sát mép làn (trong / ngoài) và lệch hẳn sang bên để thử quạt đạn phụ.</summary>
    private static List<Vector3> LaneSpots(Vector3 dir)
    {
        var side = new Vector3(-dir.Z, 0, dir.X);
        return new() { dir * 5, dir * 8 + side * 1.6f, dir * 8 - side * 2.2f, dir * 6 + side * 4, dir * 5 - side * 5 };
    }

    /// <summary>Bốn cọc trong vùng (hai cọc sát mép) và hai cọc ngay ngoài mép.</summary>
    private static List<Vector3> ZoneSpots(float r) =>
        new() { new(r - 0.15f, 0, 0), new(0, 0, r - 0.15f), new(-r * 0.5f, 0, -r * 0.4f), new(r * 0.35f, 0, 2f), new(-r * 0.45f, 0, r * 0.45f), new(-r - 0.4f, 0, 0), new(0, 0, -r - 0.4f) };

    /// <summary>Cọc gỗ có gốc ở chân như nhân vật thật (điểm gắn hình tính từ chân).</summary>
    private Node3D MakeActor(Vector3 at)
    {
        var actor = new Node3D { Position = at };
        _stage.AddChild(actor);
        MakePost(Vector3.Zero).Reparent(actor, keepGlobalTransform: false);
        return actor;
    }

    /// <summary>shots=0.7,1.3,...: chụp nhiều thời điểm trong một lần chạy, lưu cạnh tên file shot= với hậu tố _1, _2...</summary>
    private void ShootSeries(string basePath, string times)
    {
        var list = times.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            string path = $"{basePath}_{i + 1}.png"; bool last = i == list.Count - 1;
            After(list[i], () => { GetViewport().GetTexture().GetImage().SavePng(path); if (last) GetTree().Quit(); });
        }
    }
}
