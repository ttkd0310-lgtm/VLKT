using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Mdx;

namespace VLKT.Presentation.Vfx;

/// <summary>Bối cảnh một lần thi triển để dựng hiệu ứng: người thi triển, điểm đích và (tuỳ chọn) danh sách vị trí kẻ bị trúng.</summary>
/// <summary>Dir: hướng thi triển host đã tính (Core); thiếu thì lấy từ người thi triển tới điểm đích.</summary>
public sealed record VfxCastContext(Node3D? Caster, Vector3 CasterPos, float CasterScale, Vector3 TargetPos,
    Func<IReadOnlyList<Vector3>>? HitPoints, Vector3? Dir = null, CastGeometry? Geometry = null, Func<double, double, Vector3>? Ground = null,
    int Level = 1, Node3D? HitActor = null);

/// <summary>
/// Chạy chuỗi hiệu ứng của một kỹ năng đúng trình tự map gốc: gồng đứng (model gắn người thi triển + hoạt hoạ Spell),
/// rồi các bước point/ring/scatter/sweep/hit theo thời gian. Mọi hiệu ứng dùng model MDX gốc, không tô màu.
/// </summary>
public sealed class SkillVfxPlayer
{
    private readonly Node3D _host;
    private readonly VfxModelLibrary _lib;
    private readonly Random _rng = new();

    public SkillVfxPlayer(Node3D host, VfxModelLibrary lib) { _host = host; _lib = lib; }

    /// <summary>Có chuỗi hiệu ứng riêng để chạy hay không (không thì dùng cách dựng theo kiểu chiêu).</summary>
    public static bool Handles(SkillDefinition s) => s.Vfx.Steps.Count > 0 || s.Vfx.Channel != null;

    /// <summary>Một lần thi triển đang chờ: model gồng gắn trên người, các bước chờ bùng phát.</summary>
    private sealed class Cast
    {
        public int Id;
        public SkillDefinition Skill = null!;
        public VfxCastContext Ctx = null!;
        public float? PreviousFacing;
        public MdxEffect? ChannelFx;
        /// <summary>Model của các bước DuringChannel: huỷ cùng model gồng.</summary>
        public readonly List<MdxEffect> ChannelExtras = new();
        public bool Cancelled, Released;
    }

    // Register before launch: a host contact can arrive before the local timer fires.
    private readonly Dictionary<(int Cast, int Effect, int Wave), Action?> _contactFlights = new();

    public void LaunchFromHost(MissileLaunchDto launch, VfxStep step, Vector3 origin, SkillEffectDef effect)
    {
        var key = (launch.CastId, launch.EffectIndex, launch.Wave);
        // Các tia xuyên mục tiêu trong một quạt dùng chung số nhịp, không dùng chung vòng đời.
        bool contact = effect.StopOnFirstHit || effect.BurstRadius > 0;
        if (step.Speed <= 0 || (contact && _contactFlights.ContainsKey(key))) return;
        if (_casts.TryGetValue(launch.CastId, out var song)) ChannelPreset(song)?.Shot(WorldDir((float)launch.AngleDeg));
        var context = new VfxCastContext(null, origin, 1f, origin, null);
        double distance = step.Distance;
        if (effect.SampleMissileDisc && effect.BurstRadius <= 0 && effect.TurnPerStepDeg <= 0)
            distance -= effect.MissileStartOffset;
        Launch(step, origin, (float)launch.AngleDeg, context, step.Scale, step.BranchAngles, distance,
            onLaunch: contact ? stop => _contactFlights[key] = stop : null);
        if (contact) After((float)(distance / step.Speed + .1), () => _contactFlights.Remove(key));
    }

    /// <summary>
    /// Đạn đuổi do host báo (ziD/zHg/zH1 boss, zmv Phong Cổ có Xg): mỗi khung bay Speed về vị trí hiện tại của mục tiêu.
    /// StopRadius: chạm thì tan; ArrivalRadius/TailSeconds: tới gần hoặc mục tiêu mất thì bay tiếp rồi tan. Huỷ đạn thẳng cùng lần thi triển.
    /// </summary>
    public void Homing(MissileLaunchDto l, VfxStep st, Vector3 origin, Func<Node3D?> target, Func<double, double, Vector3> ground)
    {
        if (_sweepStops.Remove((l.CastId, l.EffectIndex), out var stops)) foreach (var s in stops) s();
        var fx = Spawn(st.Model, origin + Vector3.Up * (float)st.HeightOffset, -1);
        if (fx == null || l.Speed <= 0 || l.Seconds <= 0) { fx?.Destroy(); return; }
        fx.Scale = Vector3.One * (float)st.Scale;
        double x = l.X, z = l.Z, heading = Mathf.DegToRad((float)l.AngleDeg);
        float last = 0, end = (float)l.Seconds;
        bool arrived = false, done = false;
        void Finish()
        {
            if (done) return;
            done = true;
            if (GodotObject.IsInstanceValid(fx)) fx.Destroy();
        }
        void Sample(float t)
        {
            if (done) return;
            float dt = t - last; last = t;
            var tg = target();
            if (tg != null && GodotObject.IsInstanceValid(tg) && tg.Visible)
            {
                double dx = tg.GlobalPosition.X - x, dz = tg.GlobalPosition.Z - z, d = Math.Sqrt(dx * dx + dz * dz);
                if (l.StopRadius > 0 && d <= l.StopRadius) { Finish(); return; }
                if (d > 1e-6) heading = Math.Atan2(-dz, dx);
                if (!arrived && l.ArrivalRadius > 0 && d < l.ArrivalRadius) { arrived = true; end = Math.Min(end, t + (float)l.TailSeconds); }
            }
            else if (!arrived && l.TailSeconds > 0) { arrived = true; end = Math.Min(end, t + (float)l.TailSeconds); }
            else if (l.TailSeconds <= 0) dt = 0;   // ziD/bP2i: mục tiêu chết thì đạn đứng yên tới hết hạn
            x += Math.Cos(heading) * l.Speed * dt;
            z -= Math.Sin(heading) * l.Speed * dt;
            if (!GodotObject.IsInstanceValid(fx)) { done = true; return; }
            fx.GlobalPosition = ground(x, z) + Vector3.Up * (float)st.HeightOffset;
            fx.Rotation = new Vector3(0, (float)heading, 0);
            if (t >= end) Finish();
        }
        var tw = fx.CreateTween();
        tw.TweenMethod(Callable.From<float>(Sample), 0f, (float)l.Seconds, (float)l.Seconds);
        tw.TweenCallback(Callable.From(Finish));
    }

    // Đạn thẳng có thể bị host đổi thành đạn đuổi (Phong Cổ có Xg): giữ lệnh huỷ theo (lần thi triển, hiệu ứng).
    private readonly Dictionary<(int Cast, int Effect), List<Action>> _sweepStops = new();

    public void EndContactFlight(HitEventDto hit)
    {
        if (_contactFlights.Remove((hit.CastId, hit.EffectIndex, hit.Wave), out var stop)) stop?.Invoke();
    }

    private readonly Dictionary<int, Cast> _casts = new();

    /// <summary>Hình của các vùng nhiều đợt (trận pháp) đang sống, theo (lần thi triển, hiệu ứng).</summary>
    private readonly Dictionary<(int Cast, int Effect), List<MdxEffect>> _zones = new();

    private void TrackZone(int castId, int effectIndex, MdxEffect fx)
    {
        var key = (castId, effectIndex);
        if (!_zones.TryGetValue(key, out var list)) _zones[key] = list = new List<MdxEffect>();
        list.Add(fx);
        fx.TreeExited += () =>
        {
            list.Remove(fx);
            if (list.Count == 0) _zones.Remove(key);
        };
    }

    /// <summary>Theo dõi hình của vùng nhiều đợt để báo từng đợt trúng và lúc vùng bị huỷ (trận pháp, hoặc hình dựng sẵn của vùng thường).</summary>
    private void TrackWaves(SkillDefinition skill, int castId, int effectIndex, MdxEffect? fx)
    {
        if (fx == null || skill.Effects.ElementAtOrDefault(effectIndex) is not { } eff) return;
        if (!string.IsNullOrEmpty(eff.ZoneGroup) || fx.Preset != null && eff.Waves > 1) TrackZone(castId, effectIndex, fx);
    }

    /// <summary>Vị trí tay của người thi triển (toạ độ thế giới), nơi các đòn bay xuất phát.</summary>
    private static Vector3 HandOf(VfxCastContext c)
    {
        if (c.Caster == null || !Live(c.Caster)) return c.CasterPos + Vector3.Up * 1.2f;
        return AttachPoint(c.Caster, "hand right")?.GlobalPosition ?? c.Caster.GlobalPosition + Vector3.Up * 1.2f * c.CasterScale;
    }

    public static Vector3 HandOf(Node3D caster) => HandOf(new VfxCastContext(caster, caster.GlobalPosition, caster.Scale.X, caster.GlobalPosition, null));

    // Hình bám trên người trúng đòn (độc cắn dần): mỗi người một bản cho mỗi bước, trúng lại thì kéo dài.
    private const int MaxLingers = 40;
    private readonly Dictionary<(ulong Actor, string Model), MdxEffect> _lingers = new();

    /// <summary>Gắn hình bám lên người vừa trúng trong Hold giây.</summary>
    public void Linger(VfxStep step, Node3D actor)
    {
        if (!Live(actor)) return;
        var key = (actor.GetInstanceId(), step.Model);
        if (_lingers.TryGetValue(key, out var old) && Live(old)) { old.Extend((float)step.Hold); return; }
        if (_lingers.Count >= MaxLingers || _lib.SpawnEffect(step.Model, (float)step.Hold) is not { } fx) return;
        if (fx.Preset is Native.BodyPreset body) body.Fit(actor);
        actor.AddChild(fx);
        _lingers[key] = fx;
        fx.TreeExited += () => { if (_lingers.TryGetValue(key, out var now) && now == fx) _lingers.Remove(key); };
    }

    /// <summary>Nhịp độc vừa gây sát thương: hình đang bám của chiêu đó cắn một nhịp.</summary>
    public void LingerBeat(VfxStep step, Node3D actor)
    {
        if (Live(actor) && _lingers.TryGetValue((actor.GetInstanceId(), step.Model), out var fx)) fx.Preset?.Proc(null);
    }

    /// <summary>Một đợt của vùng vừa trúng: hình của vùng vẽ đòn vào từng nạn nhân.</summary>
    public void StrikeZone(int castId, int effectIndex, IReadOnlyList<Vector3> victims)
    {
        if (victims.Count == 0 || !_zones.TryGetValue((castId, effectIndex), out var list)) return;
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[ZONE] strike cast={castId} victims={victims.Count} fx={list.Count}");
        foreach (var fx in list) fx.Strike(victims);
    }

    /// <summary>Host huỷ vùng trước hạn: tắt hình ngay để không còn trận không gây sát thương.</summary>
    public void EndZone(int castId, int effectIndex)
    {
        if (!_zones.TryGetValue((castId, effectIndex), out var list)) return;
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[ZONE] end cast={castId} fx={list.Count}");
        foreach (var fx in list) fx.Cancel();
    }

    /// <summary>
    /// Bắt đầu hiệu ứng một lần thi triển. Chiêu có cổng gồng (<see cref="SkillCastSpec.Gated"/>) chỉ hiện model gồng,
    /// các bước còn lại chờ <see cref="Release"/>; chiêu khác chạy các bước ngay. <paramref name="driveAnimation"/>:
    /// tự phát clip nhân vật (phòng thử, không có host báo AnimState).
    /// </summary>
    public void Begin(int castId, SkillDefinition s, VfxCastContext c, bool driveAnimation = false)
    {
        Interrupt(castId);
        var cast = new Cast { Id = castId, Skill = s, Ctx = c };
        _casts[castId] = cast;
        var spec = s.Cast; var ch = s.Vfx.Channel;
        if (driveAnimation && spec != null && spec.Anim != "") PlayClip(c.Caster, spec.Anim, (float)spec.AnimSpeed);
        bool gated = spec?.Gated ?? false;
        if (ch != null && !string.IsNullOrEmpty(ch.Model))
            cast.ChannelFx = Attach(ch.Model, ch.Attach, gated ? -1f : (float)ch.Seconds, c);
        // Chiêu gồng: model của map gốc chỉ tồn tại trong lúc gồng (huỷ khi Release/Interrupt; chiêu không cổng thì theo thời gian giữ).
        float extraLife = gated || spec?.HoldFromPulses == true ? -1f : (float)Math.Max(spec?.HoldSeconds ?? 0, ch?.Seconds ?? 0);
        foreach (var st in s.Vfx.Steps.Where(x => x.DuringChannel)) StartChannelStep(cast, st, extraLife);
        if (gated) return;
        RunSteps(cast);
        // Nhịp đàn có thể kéo dài theo cấp tâm pháp. Host báo end/interrupt.
        if (spec?.HoldFromPulses != true)
            Forget(castId, cast, (float)Math.Max(spec?.HoldSeconds ?? 0, ch?.Seconds ?? 0));
    }

    /// <summary>Gồng đủ: tắt model gồng (map gốc huỷ ở cuối kênh) và chạy các bước bùng phát.</summary>
    public void Release(int castId, bool driveAnimation = false, CastGeometry? geometry = null)
    {
        if (!_casts.TryGetValue(castId, out var cast) || cast.Released) return;
        if (geometry != null) cast.Ctx = cast.Ctx with { Geometry = geometry };
        cast.Released = true;
        StopChannelFx(cast);
        var spec = cast.Skill.Cast;
        if (driveAnimation && spec != null && spec.EndAnim != "") PlayClip(cast.Ctx.Caster, spec.EndAnim, 1f);
        RunSteps(cast);
        Forget(castId, cast, 0);
    }

    /// <summary>Gồng bị huỷ: bỏ model gồng và mọi bước chưa chạy.</summary>
    public void Interrupt(int castId)
    {
        if (!_casts.TryGetValue(castId, out var cast)) return;
        _casts.Remove(castId);
        if (cast.Released) return;
        cast.Cancelled = true;
        StopChannelFx(cast);
    }

    /// <summary>Khúc đàn đủ nhịp: hình chạy đoạn kết rồi mới tắt.</summary>
    public void Complete(int castId)
    {
        if (_casts.TryGetValue(castId, out var cast)) ChannelPreset(cast)?.Complete();
        Interrupt(castId);
    }

    /// <summary>Host báo bán kính thật của đòn mỗi nhịp.</summary>
    public void SetReach(int castId, float radius)
    {
        if (radius > 0 && _casts.TryGetValue(castId, out var cast)) ChannelPreset(cast)?.SetReach(radius);
    }

    private static Native.NativePreset? ChannelPreset(Cast cast) =>
        GodotObject.IsInstanceValid(cast.ChannelFx) ? cast.ChannelFx!.Preset : null;

    /// <summary>Hình dựng sẵn giữ suốt khúc đàn: báo mọi đợt trúng của khúc để vẽ vào từng nạn nhân.</summary>
    private void TrackSong(Cast cast)
    {
        if (cast.Skill.Cast?.HoldFromPulses != true || cast.ChannelFx is not { Preset: not null } fx) return;
        for (int i = 0; i < cast.Skill.Effects.Count; i++) TrackZone(cast.Id, i, fx);
    }

    private static void StopChannelFx(Cast cast)
    {
        var fx = cast.ChannelFx;
        cast.ChannelFx = null;
        DestroyFx(fx);
        foreach (var extra in cast.ChannelExtras) DestroyFx(extra);
        cast.ChannelExtras.Clear();
    }

    private static void DestroyFx(MdxEffect? fx)
    {
        if (GodotObject.IsInstanceValid(fx) && !fx!.IsQueuedForDeletion()) fx.Destroy();
    }

    /// <summary>Bước DuringChannel: gắn (attach) hoặc đặt (point) model lúc bắt đầu gồng; life &lt; 0 = tới khi gồng xong.</summary>
    private void StartChannelStep(Cast cast, VfxStep st, float life)
    {
        var c = cast.Ctx;
        MdxEffect? fx;
        if (st.Kind == "attach") fx = Attach(st.Model, st.Anchor, -1f, c);
        else
        {
            fx = Spawn(st.Model, Anchor(st, c) + Vector3.Up * (float)st.HeightOffset, -1f);
            if (fx != null)
            {
                if (Math.Abs(st.Scale - 1) > 1e-3) fx.Scale = Vector3.One * (float)st.Scale;
                if (st.Face) fx.Rotation = new Vector3(0, Mathf.DegToRad(BaseDeg(c) + (float)st.YawOffsetDeg), 0);
            }
        }
        if (fx == null) return;
        cast.ChannelExtras.Add(fx);
        float hold = st.Hold > 0 ? (float)st.Hold : life;
        if (hold > 0) After(hold, () => DestroyFx(fx));
    }

    private void Forget(int castId, Cast cast, float after) =>
        After(after + 0.05f, () => { if (_casts.TryGetValue(castId, out var c) && c == cast) _casts.Remove(castId); });

    public void Pulse(int castId)
    {
        if (!_casts.TryGetValue(castId, out var cast)) return;
        ChannelPreset(cast)?.Beat();
        foreach (var step in cast.Skill.Vfx.Steps)
            if (step.OnChannelPulse) Run(step, 0, cast);
    }

    private void RunSteps(Cast cast)
    {
        // Tâm pulse chỉ xác định lúc host phát HitEventDto.
        foreach (var st in cast.Skill.Vfx.Steps.Where(s => !s.OnChannelPulse && !s.DuringChannel && s.Kind is not ("pulse" or "wave" or "launch" or "homing" or "linger")))
            for (int k = 0; k < (st.RepeatFromCast ? cast.Ctx.Geometry?.ProjectileWaves ?? 1 : Math.Max(1, st.Repeat)); k++)
            {
                var step = st; int idx = k;
                if (st.Kind == "sweep" && cast.Skill.Effects.ElementAtOrDefault(st.EffectIndex)?.BurstOnVictimOnly == true)
                {
                    var key = (cast.Id, st.EffectIndex, idx);
                    _contactFlights[key] = null;
                    After((float)(st.At + idx * st.Every + st.Distance / st.Speed + 0.1), () => _contactFlights.Remove(key));
                }
                After((float)(st.At + k * st.Every), () => { if (!cast.Cancelled) Run(step, idx, cast); });
            }
    }

    private void Run(VfxStep st, int index, Cast cast)
    {
        var c = cast.Ctx;
        switch (st.Kind)
        {
            case "channelPoint":
                cast.ChannelFx = Spawn(st.Model, c.CasterPos, -1);
                if (cast.ChannelFx != null) cast.ChannelFx.Scale = Vector3.One * (float)st.Scale;
                // Chiêu bắn theo hướng: hình dựng sẵn quay +X về hướng thi triển.
                if (cast.ChannelFx?.Preset != null) cast.ChannelFx.Rotation = new Vector3(0, Mathf.DegToRad(BaseDeg(c)), 0);
                TrackSong(cast);
                break;
            case "attach":
                if (cast.Skill.Cast?.HoldFromPulses == true)
                {
                    cast.ChannelFx = Attach(st.Model, st.Anchor, -1f, c);
                    TrackSong(cast);
                }
                else
                    Attach(st.Model, st.Anchor, (float)st.Hold, c);
                break;
            case "point":
                if (cast.Skill.Effects.ElementAtOrDefault(st.EffectIndex)?.UsePreviousFacing == true && st.Face)
                {
                    float heading = cast.PreviousFacing ?? BaseDeg(c);
                    var origin = c.CasterPos;
                    if (c.Caster is { } actor && Live(actor))
                    {
                        origin = actor.GlobalPosition;
                        cast.PreviousFacing = Mathf.RadToDeg(actor.GlobalRotation.Y);
                    }
                    Place(st.Model, origin + WorldDir(heading) * (float)st.ForwardOffset + Vector3.Up * (float)st.HeightOffset,
                        st.Scale, heading + (float)st.YawOffsetDeg, (float)st.Hold);
                    break;
                }
                var placeDir = WorldDir(BaseDeg(c) + (float)st.DirOffsetDeg);
                placeDir.Z *= (float)st.WorldYScale;
                var placed = Place(st.Model, Anchor(st, c) + placeDir * (float)(st.ForwardOffset + index * st.StepForward) + Vector3.Up * (float)st.HeightOffset,
                    st.Scale, st.Face ? BaseDeg(c) + (float)st.YawOffsetDeg : st.Model == "BossCastPoint.mdl" ? 270f : null, (float)st.Hold);
                placed?.Preset?.SetSource(HandOf(c));
                TrackWaves(cast.Skill, cast.Id, st.EffectIndex, placed);
                break;
            case "advance":
                if ((uint)st.EffectIndex >= (uint)cast.Skill.Effects.Count) break;
                var dir = WorldDir(BaseDeg(c));
                var center = SkillHitShapeResolver.WaveCenter(cast.Skill.Effects[st.EffectIndex], index,
                    c.CasterPos.X, c.CasterPos.Z, dir.X, dir.Z);
                Place(st.Model, c.Ground?.Invoke(center.X, center.Z) ?? new Vector3((float)center.X, c.CasterPos.Y, (float)center.Z), st.Scale);
                break;
            case "scatter":
                var points = c.Geometry?.Scatter;
                if (points != null && index < points.Count)
                {
                    var pt = points[index];
                    PlaceScatter(st, c.Ground?.Invoke(pt.X, pt.Z) ?? new Vector3((float)pt.X, c.TargetPos.Y, (float)pt.Z));
                }
                else
                {
                    var offset = st.Square ? new Vector3((float)(_rng.NextDouble() * 2 - 1), 0,
                        (float)(_rng.NextDouble() * 2 - 1)) * (float)st.Radius : Disc((float)st.Radius);
                    PlaceScatter(st, Anchor(st, c) + offset);
                }
                break;
            case "ring": Ring(st, c, index); break;
            case "sweep": Sweep(st, c, cast.Skill, index, cast.Id); break;
            case "converge": Converge(st, index, c); break;
            case "hit":
                if (c.HitPoints == null) break;
                if (c.HitActor is { } victim && st.Anchor is ("chest" or "origin" or "target")) { AttachHit(st, victim, HandOf(c)); break; }
                foreach (var p in c.HitPoints().Take(Math.Max(1, st.Count))) Place(st.Model, p, st.Scale);
                break;
        }
    }

    private void Ring(VfxStep st, VfxCastContext c, int repetition = 0)
    {
        var centre = Anchor(st, c);
        for (int k = 0; k < st.Count; k++)
        {
            Place(st.Model, centre + WorldDir((float)(st.StartDeg + st.RotationStepDeg * repetition + st.StepDeg * k)) * (float)st.Radius, st.Scale,
                hold: (float)(st.Hold + st.HoldPerLevel * c.Level));
        }
        if (!string.IsNullOrEmpty(st.CentreModel)) Place(st.CentreModel, centre, st.Scale);
    }

    private void Wander(VfxStep st, VfxCastContext c, WanderingMissile path)
    {
        float y = (c.Ground?.Invoke(path.X, path.Z).Y ?? c.CasterPos.Y) + (float)st.HeightOffset;
        Vector3 Position() => new((float)path.X, y, (float)path.Z);
        var fx = Spawn(st.Model, Position(), -1);
        if (fx == null) return;
        fx.Scale = Vector3.One * (float)st.Scale;
        void Sample(float elapsed)
        {
            while (path.Steps < path.Total && (path.Steps + 1) * CombatWorld.MissileStep <= elapsed)
                path.Advance();
            fx.Position = Position();
            fx.Rotation = new Vector3(0, (float)path.Angle, 0);
        }
        Sample(0);
        float duration = (float)(path.Total * CombatWorld.MissileStep);
        var tween = fx.CreateTween();
        tween.TweenMethod(Callable.From<float>(Sample), 0f, duration, duration);
        tween.TweenCallback(Callable.From(() => fx.Destroy()));
    }

    private void Sweep(VfxStep st, VfxCastContext c, SkillDefinition skill, int index, int castId)
    {
        float baseDeg = BaseDeg(c);
        var from = st.From == "caster" ? c.CasterPos : c.TargetPos;
        if (skill.Effects.ElementAtOrDefault(st.EffectIndex) is { BurstOnContactOnly: true } fan)
        {
            for (int i = 0; i < fan.BranchAnglesDeg.Count; i++)
            {
                var lane = (castId, st.EffectIndex, i);
                Launch(st, from, baseDeg + (float)fan.BranchAnglesDeg[i], c, st.Scale, st.BranchAngles,
                    onLaunch: stop => _contactFlights[lane] = stop);
                After((float)(st.Distance / st.Speed + .1), () => _contactFlights.Remove(lane));
            }
            return;
        }
        if (skill.Effects.ElementAtOrDefault(st.EffectIndex)?.BurstOnVictimOnly == true)
        {
            var key = (castId, st.EffectIndex, index);
            if (_contactFlights.ContainsKey(key))
                Launch(st, from, baseDeg, c, st.Scale, st.BranchAngles, onLaunch: stop => _contactFlights[key] = stop);
            return;
        }
        var missile = st.From == "caster" && skill.Effects.Count == 1 ? skill.Effects[0] : null;
        if (missile != null && (missile.VolleyRotationMaxDeg > 0 || missile.VolleyRotationsDeg.Count > 0))
        {
            if (c.Geometry?.Angles is not { } rotations || index >= rotations.Count) return;
            if (c.Caster is { } actor && Live(actor)) from = actor.GlobalPosition;
            foreach (double angle in missile.BranchAnglesDeg)
            {
                float heading = (float)(rotations[index] + angle);
                Launch(st, from + WorldDir(heading) * (float)missile.MissileStartOffset, heading, c, st.Scale, st.BranchAngles);
            }
            return;
        }
        if (missile?.RepeatOriginRadius > 0 && c.Geometry?.MissileOrigins is { } origins && index < origins.Count)
        {
            var pt = origins[index];
            from = c.Ground?.Invoke(pt.X, pt.Z) ?? new Vector3((float)pt.X, from.Y, (float)pt.Z);
        }
        if (missile?.TurnPerStepDeg > 0)
        {
            if (c.Geometry?.MissileSeeds is not { } seeds || seeds.Count != missile.BranchAnglesDeg.Count)
            {
                GD.PushWarning($"Missing host missile seeds for {skill.Id}");
                return;
            }
            for (int i = 0; i < seeds.Count; i++)
                Wander(st, c, new WanderingMissile(missile, seeds[i], from.X, from.Z,
                    (baseDeg + missile.BranchAnglesDeg[i]) * Math.PI / 180));
            return;
        }
        double offset = missile?.MissileStartOffset ?? st.ForwardOffset;
        double distance = offset > 0 && missile != null ? Math.Max(0, missile.Length - offset) : st.Distance;
        var angles = st.From == "target" && !st.AnglesRelative && c.Geometry?.Angles is { Count: > 0 } lanes
            ? lanes : st.Angles;
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[PLAYER] sweep {skill.Id} lanes={angles.Count}");
        foreach (var a in angles.Count > 0 ? angles : new List<double> { 0 })
        {
            float deg = (float)a + (st.AnglesRelative ? baseDeg : 0);
            var side = WorldDir(deg + 90f);
            foreach (var off in st.Offsets.Count > 0 ? st.Offsets : new List<double> { 0 })
            {
                var sweepKey = (castId, st.EffectIndex);
                bool steerable = skill.Vfx.Steps.Any(h => h.Kind == "homing" && h.EffectIndex == st.EffectIndex);
                Launch(st, from + WorldDir(deg) * (float)offset + side * (float)off, deg, c, st.Scale, st.BranchAngles, distance,
                    onLaunch: steerable ? stop => (_sweepStops.TryGetValue(sweepKey, out var l) ? l : _sweepStops[sweepKey] = new()).Add(stop) : null,
                    onSpawn: fx => TrackWaves(skill, castId, st.EffectIndex, fx));
                if (steerable) After((float)(distance / Math.Max(.1, st.Speed) + .2), () => _sweepStops.Remove(sweepKey));
            }
        }
    }

    /// <summary>Đạn hội tụ (map gốc z22): đợt thứ index xuất phát trên vòng Radius quanh điểm đích ở góc StartDeg + StepDeg × index, bay qua tâm.</summary>
    private void Converge(VfxStep st, int index, VfxCastContext c)
    {
        var from = c.TargetPos + WorldDir((float)(st.StartDeg + st.StepDeg * index)) * (float)st.Radius;
        Launch(st, from, DegToward(from, c.TargetPos), c, st.Scale, new List<double>());
    }

    /// <summary>Một đạn lao thẳng; dừng khi hết quãng đường hoặc chạm điểm đích (StopRadius), rồi đặt EndModel và rẽ nhánh.</summary>
    private void Launch(VfxStep st, Vector3 from, float deg, VfxCastContext c, double scale, List<double> branch, double? distance = null, Action<Action>? onLaunch = null, Action<MdxEffect>? onSpawn = null)
    {
        from.Y += (float)st.HeightOffset;
        var fx = Spawn(st.Model, from, -1);
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[PLAYER] launch {st.Model} from={from} deg={deg} spawned={fx != null}");
        if (fx == null) return;
        onSpawn?.Invoke(fx);
        fx.Scale = Vector3.One * (float)scale;
        fx.TimeScale = (float)st.TimeScale;
        var dir = WorldDir(deg);
        fx.Rotation = new Vector3(0, Mathf.DegToRad(deg), 0);
        float dist = (float)(distance ?? st.Distance), dur = dist / Math.Max(0.1f, (float)st.Speed);
        if (st.StopRadius > 0)
        {
            var to = c.TargetPos - from; float along = to.Dot(dir);
            if (along > 0 && (to - dir * along).Length() <= st.StopRadius) { dist = Math.Min(dist, along); dur = dist / Math.Max(0.1f, (float)st.Speed); }
        }
        var end = from + dir * dist;
        var tw = fx.CreateTween();
        onLaunch?.Invoke(() =>
        {
            if (tw.IsValid()) tw.Kill();
            if (GodotObject.IsInstanceValid(fx)) fx.Destroy();
        });
        tw.TweenProperty(fx, "position", end, dur);
        tw.TweenCallback(Callable.From(() =>
        {
            fx.Destroy();
            if (!string.IsNullOrEmpty(st.EndModel)) Place(st.EndModel, end, 1);
            foreach (var extra in st.EndModels) Place(extra, end, 1);
            var branchOrigin = end;
            if (st.BranchHeightOffset is double height)
                branchOrigin = (c.Ground?.Invoke(end.X, end.Z) ?? end - Vector3.Up * (float)st.HeightOffset)
                    + Vector3.Up * (float)(height - st.HeightOffset);
            foreach (var b in branch) Launch(st, branchOrigin, deg + (float)b, c, st.BranchScale, new List<double>());
        }));
    }

    private Vector3 Anchor(VfxStep st, VfxCastContext c) => st.Anchor == "caster" || st.Anchor == "origin" ? c.CasterPos : c.TargetPos;

    private Vector3 Disc(float r)
    {
        if (r <= 0) return Vector3.Zero;
        float a = (float)(_rng.NextDouble() * Math.PI * 2), d = r * MathF.Sqrt((float)_rng.NextDouble());
        return new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
    }

    /// <summary>
    /// Góc dữ liệu là góc WC3 (độ, ngược chiều kim đồng hồ khi nhìn từ trên, trục y WC3 = −z thế giới), cùng quy ước với Core
    /// (CombatWorld: DirX = cos, DirZ = −sin). Hướng thế giới của góc WC3 a.
    /// </summary>
    private static Vector3 WorldDir(float wc3Deg)
    {
        float r = Mathf.DegToRad(wc3Deg);
        return new Vector3(Mathf.Cos(r), 0, -Mathf.Sin(r));
    }

    /// <summary>Góc WC3 từ a tới b.</summary>
    private static float DegToward(Vector3 a, Vector3 b) => Mathf.RadToDeg(MathF.Atan2(-(b.Z - a.Z), b.X - a.X));

    /// <summary>Góc WC3 của hướng thi triển: ưu tiên hướng host đã tính (chiêu tự thân có điểm đích trùng người thi triển).</summary>
    private static float BaseDeg(VfxCastContext c) =>
        c.Dir is { } d && d.LengthSquared() > 1e-6f ? Mathf.RadToDeg(MathF.Atan2(-d.Z, d.X)) : DegToward(c.CasterPos, c.TargetPos);

    private MdxEffect? Spawn(string model, Vector3 at, float hold)
    {
        if (string.IsNullOrEmpty(model)) return null;
        var fx = _lib.SpawnEffect(model, hold);
        if (fx == null) return null;
        _host.AddChild(fx);
        fx.GlobalPosition = at;
        return fx;
    }

    internal void PlaceScatter(VfxStep step, Vector3 landing)
    {
        if (step.DestroyAfter is double lifetime)
        {
            var timed = Spawn(step.Model, landing, -1);
            if (timed == null) return;
            timed.Scale = Vector3.One * (float)step.Scale;
            timed.DestroyAfter(lifetime);
            return;
        }
        if (step.FallSeconds <= 0) { Place(step.Model, landing, step.Scale); return; }
        var fx = Spawn(step.Model, landing + Vector3.Up * (float)step.HeightOffset, -1);
        if (fx == null) return;
        fx.Scale = Vector3.One * (float)step.Scale;
        if (step.Kind == "scatter") fx.RotationDegrees = new Vector3(90, 270, 0);
        var tween = fx.CreateTween();
        tween.TweenProperty(fx, "global_position", landing, step.FallSeconds);
        tween.TweenCallback(Callable.From(fx.Destroy));
    }

    private MdxEffect? Place(string model, Vector3 at, double scale, float? yawWc3Deg = null, float hold = 0)
    {
        var fx = Spawn(model, at, hold);
        if (fx == null) return null;
        if (Math.Abs(scale - 1) > 1e-3) fx.Scale = Vector3.One * (float)scale;
        if (yawWc3Deg is { } y) fx.Rotation = new Vector3(0, Mathf.DegToRad(y), 0);
        return fx;
    }

    /// <summary>Gắn model vào người thi triển tại chest/origin/overhead (xương gần nhất), giữ pha Stand trong hold giây.</summary>
    private MdxEffect? Attach(string model, string anchor, float hold, VfxCastContext c)
    {
        // Actor có thể bị thay khi chuyển phái trong lúc bước VFX đang chờ.
        if (c.Caster != null && !Live(c.Caster)) return null;
        var fx = _lib.SpawnEffect(model, hold);
        if (fx == null) return null;
        // Gắn vào ModelRoot (nếu có) để hiệu ứng ở chân/ngực đi theo cả khi model được nâng lên lúc bay.
        Node3D? body = c.Caster?.GetNodeOrNull<Node3D>("ModelRoot") ?? c.Caster;
        Node parent = c.Caster != null ? (AttachPoint(c.Caster, anchor) ?? body!) : _host;
        parent.AddChild(fx);
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[PLAYER] attach {model} anchor={anchor} parent={parent.Name} caster={c.Caster?.Name}");
        if (parent == body || parent == _host)
        {
            float lift = anchor == "overhead" ? 2.2f : anchor == "chest" ? 1.2f : 0f;
            float inv = c.Caster != null && c.Caster.Scale.X > 0.01f ? 1f / c.Caster.Scale.X : 1f;
            fx.Position = new Vector3(0, lift * c.CasterScale * inv, 0);
            fx.Scale = Vector3.One * inv;
        }
        else if (parent.GetParent() is Node3D) fx.Scale = Vector3.One * (1f / Math.Max(0.01f, c.Caster!.Scale.X));
        return fx;
    }

    public bool AttachHit(VfxStep step, Node3D actor, Vector3? source = null)
    {
        if (!Live(actor)) return false;
        var ctx = new VfxCastContext(actor, actor.GlobalPosition, actor.Scale.X, actor.GlobalPosition, null);
        if (Attach(step.Model, step.Anchor, (float)step.Hold, ctx) is not { } fx) return false;
        if (source is { } from) fx.Preset?.SetSource(from);
        return true;
    }

    private static bool Live(Node node) => GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion() && node.IsInsideTree();

    private static Node3D? AttachPoint(Node3D caster, string anchor)
    {
        if (anchor == "origin") return null;
        var sk = FindSkeleton(caster);
        if (sk == null) return null;
        string[] want = anchor == "hand left" ? new[] { "lhand", "lefthand", "handleft", "hand_l", "hand.l" }
            : anchor == "hand right" ? new[] { "rhand", "righthand", "handright", "hand_r", "hand.r" }
            : anchor == "overhead" ? new[] { "head" } : new[] { "spine1", "chest", "spine" };
        foreach (var w in want)
            for (int i = 0; i < sk.GetBoneCount(); i++)
                if (BoneKey(sk.GetBoneName(i), anchor).EndsWith(w))
                {
                    var bone = sk.GetBoneName(i);
                    var existing = sk.GetChildren().OfType<BoneAttachment3D>().FirstOrDefault(a => a.BoneName == bone && a.HasMeta("vlkt_fx"));
                    if (existing != null) return existing;
                    var ba = new BoneAttachment3D { BoneName = bone };
                    ba.SetMeta("vlkt_fx", true);
                    sk.AddChild(ba);
                    return ba;
                }
        return null;
    }

    /// <summary>Tên xương để so khớp; điểm gắn tay của model gốc tên "Hand Right Ref" nên bỏ đuôi Ref.</summary>
    private static string BoneKey(string bone, string anchor)
    {
        string key = bone.Replace(" ", "").ToLowerInvariant();
        return anchor.StartsWith("hand") && key.EndsWith("ref") ? key[..^3] : key;
    }

    private static Skeleton3D? FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren()) { var r = FindSkeleton(c); if (r != null) return r; }
        return null;
    }

    /// <summary>Phát đúng clip tên <paramref name="name"/> (không phân biệt hoa thường) với tốc độ gốc.</summary>
    public static void PlayClip(Node3D? actor, string name, float speed)
    {
        if (actor == null || !Live(actor)) return;
        var ap = FindPlayer(actor);
        string? clip = ap?.GetAnimationList().FirstOrDefault(a => string.Equals(a.Trim(), name, StringComparison.OrdinalIgnoreCase))
                       ?? ap?.GetAnimationList().FirstOrDefault(a => a.Contains(name, StringComparison.OrdinalIgnoreCase));
        if (ap == null || clip == null) return;
        if (!clip.StartsWith("stand", StringComparison.OrdinalIgnoreCase))
            ap.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.None;
        ap.SpeedScale = speed;
        ap.Stop();
        ap.Play(clip);
    }

    private static AnimationPlayer? FindPlayer(Node n)
    {
        if (n is AnimationPlayer ap) return ap;
        foreach (var c in n.GetChildren()) { var r = FindPlayer(c); if (r != null) return r; }
        return null;
    }

    private void After(float seconds, Action act)
    {
        if (seconds <= 0.001f) { act(); return; }
        _host.GetTree().CreateTimer(seconds).Timeout += () => { if (Live(_host)) act(); };
    }
}
