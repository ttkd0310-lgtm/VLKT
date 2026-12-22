using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx;

namespace VLKT.Tools;

/// <summary>
/// Thi triển trong phòng thử giống game: lấy điểm chuột theo kiểu mục tiêu của chiêu (kéo về bán kính gốc),
/// xoay nhân vật về điểm đó, gồng đứng với thanh gồng; click trái xuống đất (lệnh đi) hoặc Esc thì huỷ gồng.
/// </summary>
public partial class VfxLab
{
    private VLKT.UI.CastBar _castBar = null!;
    private int _castSeq;
    private int _channelCast;
    private SkillDefinition? _channelSkill;
    private Vector3? _aimOverride;
    private int _formCast;
    private string _formAnim = "";

    private void SetupCastingUi(CanvasLayer layer)
    {
        _castBar = new VLKT.UI.CastBar { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1, AnchorBottom = 1,
            OffsetLeft = -180, OffsetRight = 180, OffsetTop = -175, OffsetBottom = -85 };
        layer.AddChild(_castBar);
        var arg = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("aim="));
        var p = arg?[4..].Split(',');
        if (p is { Length: 2 } && float.TryParse(p[0], System.Globalization.CultureInfo.InvariantCulture, out var x)
            && float.TryParse(p[1], System.Globalization.CultureInfo.InvariantCulture, out var z))
            _aimOverride = new Vector3(x, 0, z);
    }

    /// <summary>Điểm mặt đất dưới chuột (mặt phẳng y = 0); khi chạy tự động có thể đặt bằng tham số aim=x,z.</summary>
    private Vector3 MouseGround()
    {
        if (_aimOverride.HasValue) return _aimOverride.Value;
        var m = GetViewport().GetMousePosition();
        Vector3 o = _cam.ProjectRayOrigin(m), d = _cam.ProjectRayNormal(m);
        if (Mathf.Abs(d.Y) < 1e-4f) return TargetPos;
        float t = -o.Y / d.Y;
        return t > 0 ? o + d * t : TargetPos;
    }

    /// <summary>Điểm đích theo kiểu mục tiêu của chiêu; null nếu chiêu cần đơn vị mà không có.</summary>
    private Vector3? AimFor(SkillDefinition s)
    {
        var spec = s.Cast;
        if (spec == null) return TargetPos;
        var mouse = MouseGround();
        switch (spec.Targeting)
        {
            case SkillTargeting.Self:
            case SkillTargeting.Ally: return Vector3.Zero;
            case SkillTargeting.Unit: return _targetActor != null ? TargetPos : null;
            case SkillTargeting.Point:
                var flat = new Vector3(mouse.X, 0, mouse.Z);
                float r = (float)spec.PointRange;
                return r > 0 && flat.Length() > r ? flat.Normalized() * r : flat;
            default: return new Vector3(mouse.X, 0, mouse.Z);
        }
    }

    /// <summary>Chạy chiêu theo cách thi triển gốc: gồng (có cổng thì chờ đủ giờ mới bùng phát), thanh gồng, huỷ được.</summary>
    private void CastWithSpec(SkillDefinition s)
    {
        CancelChannel();
        var aim = AimFor(s);
        if (aim == null) { _status.Text = $"{s.Name}: cần chọn mục tiêu (boss)."; return; }
        if (_caster != null && aim.Value.LengthSquared() > 1e-4f)
            _caster.RotationDegrees = new Vector3(0, 90 + Mathf.RadToDeg(Mathf.Atan2(-aim.Value.Z, aim.Value.X)), 0);
        int id = ++_castSeq;
        var ctx = new VfxCastContext(_caster, Vector3.Zero, _casterScale, aim.Value, () => new[] { TargetPos }, HitActor: _targetActor);
        _player!.Begin(id, s, ctx, driveAnimation: true);
        BeginCompare(id, s, aim.Value);
        ScheduleZoneStrikes(id, s, aim.Value);
        ScheduleVictimSteps(id, s, aim.Value);
        var spec = s.Cast;
        if (spec is { FormSeconds: > 0 }) BeginForm(id, spec);
        if (spec == null || spec.HoldSeconds <= 0) return;
        _channelCast = id; _channelSkill = s;
        if (spec.HoldFromPulses)
        {
            _castBar.Begin(s.Name, spec.HoldSeconds);
            if (spec.PulseEffectIndex >= 0)
            {
                if (spec.FlyHeight > 0 && _caster != null) FloatFor(id, (float)spec.FlyHeight);
                ScheduleSong(id, s, spec, aim.Value);
                return;
            }
        }
        else if (spec.BarLabel != "") _castBar.Begin(spec.BarLabel, spec.BarSeconds > 0 ? spec.BarSeconds : spec.HoldSeconds);
        _status.Text = $"{s.Name}: gồng {spec.HoldSeconds:0.##} s — click đất hoặc Esc để huỷ.";
        if (spec.Gated)
            After((float)spec.EffectiveGate, () => { if (_channelCast == id) { _player.Release(id, driveAnimation: true); _playerOrig?.Release(id, driveAnimation: true); } });
        After((float)spec.HoldSeconds, () =>
        {
            if (_channelCast != id) return;
            if (spec.HoldFromPulses) _player.Interrupt(id);
            _channelCast = 0; _channelSkill = null;
            if (spec.EndAnim == "") PlayStand();
        });
    }

    /// <summary>Chỗ đứng của các nạn nhân giả quanh tâm trận.</summary>
    private static readonly Vector3[] ZoneVictims = { new(-3.2f, 0, 1.6f), new(1.2f, 0, 3.4f), new(3.8f, 0, -0.6f), new(-0.6f, 0, -3.2f), new(-5.3f, 0, -5.3f), new(0.3f, 0, 0.2f) };

    /// <summary>Hai cọc đứng ngay ngoài bán kính 7,81 m (8,2 m): không trúng, để so mép hình với mép sát thương.</summary>
    private static readonly Vector3[] ZoneOutsiders = { new(-8.2f, 0, 0), new(-1f, 0, -8.14f) };

    /// <summary>Phòng thử không có host: giả các đợt trúng của trận pháp lên cọc gỗ dựng trong vùng. Tham số zone-end=giây thử huỷ trận trước hạn.</summary>
    private void ScheduleZoneStrikes(int id, SkillDefinition s, Vector3 centre)
    {
        for (int i = 0; i < s.Effects.Count; i++)
        {
            var e = s.Effects[i];
            if (string.IsNullOrEmpty(e.ZoneGroup)) continue;
            int effect = i;
            var victims = ZoneVictims.Select(v => centre + v).ToList();
            var posts = victims.Concat(ZoneOutsiders.Select(v => centre + v)).Select(MakePost).ToList();
            for (int w = 0; w < e.Waves; w++)
                After((float)(e.Delay + w * e.WaveInterval), () => _player?.StrikeZone(id, effect, victims));
            After((float)(e.Delay + e.Waves * e.WaveInterval), () => posts.ForEach(p => p.QueueFree()));
            var end = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("zone-end="));
            if (end != null && float.TryParse(end[9..], System.Globalization.CultureInfo.InvariantCulture, out float at))
                After(at, () => _player?.EndZone(id, effect));
        }
    }

    private MeshInstance3D MakePost(Vector3 at)
    {
        var post = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.8f }, Position = at + Vector3.Up * 0.9f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("8a6a48"), Roughness = 0.9f },
        };
        _stage.AddChild(post);
        return post;
    }

    /// <summary>Huỷ gồng như khi người chơi ra lệnh khác: mất chiêu có cổng, về tư thế đứng.</summary>
    private bool CancelChannel()
    {
        if (_channelCast == 0 || _player == null) return false;
        var s = _channelSkill;
        _player.Interrupt(_channelCast);
        _playerOrig?.Interrupt(_channelCast);
        _channelCast = 0; _channelSkill = null;
        if (s?.Cast is { Gated: true } or { HoldFromPulses: true }) _castBar.Cancel();
        PlayStand();
        _status.Text = $"Đã huỷ gồng {s?.Name}.";
        return true;
    }

    /// <summary>Biến thân như map gốc: bay lên ngay, đứng bằng clip Alternate tới hết thời gian rồi hạ xuống.</summary>
    private void BeginForm(int id, SkillCastSpec spec)
    {
        if (_caster == null) return;
        _formCast = id; _formAnim = spec.FormAnim;
        _caster.Position = new Vector3(_caster.Position.X, (float)spec.FlyHeight, _caster.Position.Z);
        After((float)spec.FormSeconds, () =>
        {
            if (_formCast != id || _caster == null) return;
            _formCast = 0; _formAnim = "";
            _caster.Position = new Vector3(_caster.Position.X, 0, _caster.Position.Z);
            if (_channelCast == 0) PlayStand();
        });
    }

    private void PlayStand()
    {
        var ap = _caster == null ? null : VLKT.Presentation.ActorAnimator.FindAnimationPlayer(_caster);
        string want = _formAnim != "" ? _formAnim : "Stand";
        string? stand = ap?.GetAnimationList().FirstOrDefault(a => a.Trim().Equals(want, StringComparison.OrdinalIgnoreCase));
        if (ap == null || stand == null) return;
        ap.GetAnimation(stand).LoopMode = Animation.LoopModeEnum.Linear;
        ap.SpeedScale = 1f;
        ap.Play(stand);
    }
}
