using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx;

/// <summary>
/// Nhận sự kiện chiến đấu từ mạng (cast/hit/buff/trap/summon) và dựng hiệu ứng theo archetype trong dữ liệu kỹ năng.
/// Ưu tiên model gốc của map; thiếu model mới dùng hình khối thay thế. Giới hạn số hiệu ứng và đèn đang chạy.
/// </summary>
public partial class SkillVfxDirector : Node3D
{
    public const int MaxActiveEffects = 80;
    public const int MaxActiveLights = 6;

    private IReadOnlyDictionary<string, SkillDefinition> _skills = new Dictionary<string, SkillDefinition>();
    private VfxModelLibrary _lib = null!;
    private Func<float, float, float> _height = (_, _) => 0f;
    private Func<string, Node3D?> _findActor = _ => null;
    private Func<string> _localEntityId = () => "";
    private Camera3D? _camera;
    private readonly Dictionary<string, Node3D> _traps = new();
    private int _active, _lights;

    /// <summary>Số nút hiệu ứng đã dựng (phục vụ smoke test).</summary>
    public int SpawnedTotal { get; private set; }
    public int CastEventsSeen { get; private set; }
    public HashSet<string> CastSkillIds { get; } = new();
    public VfxModelLibrary Library => _lib;
    private SkillVfxPlayer? _player;
    private MobAttackVfx? _mobAttacks;
    /// <summary>Hình đòn đánh thường của quái (đạn, vết trúng).</summary>
    public MobAttackVfx MobAttacks
    {
        get
        {
            if (_mobAttacks != null) return _mobAttacks;
            AddChild(_mobAttacks = new MobAttackVfx { Name = "MobAttacks" });
            _mobAttacks.Setup(FindActorForEntity, (x, z) => _height(x, z));
            return _mobAttacks;
        }
    }

    public override void _ExitTree()
    {
        _lib?.ClearTemplates();
        if (Native.NativeVfxJuice.GroundHeight == _height) Native.NativeVfxJuice.GroundHeight = null;
    }

    public void Setup(IReadOnlyDictionary<string, SkillDefinition> skills, string rawDir, Func<float, float, float> height,
        Func<string, Node3D?> findActor, Func<string> localEntityId, Camera3D? camera)
    {
        _lib?.ClearTemplates();
        _skills = skills; _lib = new VfxModelLibrary(rawDir); _height = height;
        Native.NativeVfxJuice.GroundHeight = height;
        // VFX đã duyệt trong phòng thử (data/vfx-custom) thay model gốc trong game thật.
        int ovr = _lib.LoadOverrides(skills.Values);
        if (ovr > 0) GD.Print($"[VFX] {ovr} VFX thay thế từ {_lib.OverridesDir}");
        _findActor = findActor; _localEntityId = localEntityId; _camera = camera;
        _ = MobAttacks; // dựng sớm để kịp nạp shader trước đòn đánh đầu tiên
    }

    public void OnCombatEvent(string kind, string json)
    {
        try
        {
            switch (kind)
            {
                case CombatNetEvents.Launch:
                    if (CombatNetEvents.Deserialize<MissileLaunchDto>(json) is { TargetId: { } homingTarget } homing &&
                        _skills.TryGetValue(homing.SkillId, out var homingSkill) &&
                        homingSkill.Vfx.Steps.FirstOrDefault(s => s.Kind == "homing" && s.EffectIndex == homing.EffectIndex) is { } homingStep)
                    {
                        (_player ??= new SkillVfxPlayer(this, _lib)).Homing(homing, homingStep, Ground(homing.X, homing.Z),
                            () => FindActorForEntity(homingTarget), (x, z) => Ground(x, z));
                        break;
                    }
                    if (CombatNetEvents.Deserialize<MissileLaunchDto>(json) is { TargetId: null } launch &&
                        _skills.TryGetValue(launch.SkillId, out var skill) &&
                        (uint)launch.EffectIndex < (uint)skill.Effects.Count &&
                        skill.Vfx.Steps.FirstOrDefault(s => s.Kind == "launch" && s.EffectIndex == launch.EffectIndex) is { } step)
                        (_player ??= new SkillVfxPlayer(this, _lib)).LaunchFromHost(launch, step, Ground(launch.X, launch.Z), skill.Effects[launch.EffectIndex]);
                    break;
                case CombatNetEvents.Cast: OnCast(CombatNetEvents.Deserialize<CastEventDto>(json)!); break;
                case CombatNetEvents.MobShot: MobAttacks.Shoot(CombatNetEvents.Deserialize<MobShotDto>(json)!); break;
                case CombatNetEvents.MobHit: MobAttacks.Hit(CombatNetEvents.Deserialize<MobHitDto>(json)!); break;
                case CombatNetEvents.Hit: OnHit(CombatNetEvents.Deserialize<HitEventDto>(json)!); break;
                case CombatNetEvents.ZoneEnd:
                    if (CombatNetEvents.Deserialize<ZoneEndDto>(json) is { } zone) _player?.EndZone(zone.CastId, zone.EffectIndex);
                    break;
                case CombatNetEvents.Buff: OnBuff(CombatNetEvents.Deserialize<BuffEventDto>(json)!); break;
                case CombatNetEvents.Trap: OnTrap(CombatNetEvents.Deserialize<TrapEventDto>(json)!); break;
                case CombatNetEvents.Summon: OnSummon(CombatNetEvents.Deserialize<SummonEventDto>(json)!); break;
                case CombatNetEvents.Channel: OnChannel(CombatNetEvents.Deserialize<ChannelEventDto>(json)!); break;
            }
        }
        catch (Exception e) { GD.PushError($"[SkillVfxDirector] {kind}: {e.Message}"); }
    }

    /// <summary>Gồng của chính người chơi này: (nhãn, tổng giây, pha) để HUD vẽ thanh gồng.</summary>
    public event Action<string, double, string>? LocalChannel;

    /// <summary>Biến thân của một actor: (actor, cách thi triển, số giây; 0 = kết thúc).</summary>
    public event Action<Node3D, SkillCastSpec, double>? ActorForm;

    /// <summary>Nhảy Khinh Công của một actor: (actor, độ cao đỉnh gốc m, cự li lướt m, thời gian lướt host s).</summary>
    public event Action<Node3D, float, float, double>? ActorJump;

    private void OnChannel(ChannelEventDto c)
    {
        if (c.Phase == "pulse")
        {
            _player?.Pulse(c.CastId);
            return;
        }
        if (_skills.TryGetValue(c.SkillId, out var channel) && channel.Cast is { HoldFromPulses: true, FlyHeight: > 0 } song
            && FindActorForEntity(c.CasterId) is { } performer)
            ActorForm?.Invoke(performer, song, c.Phase == "start" ? c.Seconds : 0);
        if (c.Phase == "start") _player?.SetReach(c.CastId, (float)c.Radius);
        if (c.Phase == "release") _player?.Release(c.CastId, geometry: c.Geometry);
        else if (c.Phase == "interrupt") _player?.Interrupt(c.CastId);
        else if (c.Phase == "end" && _skills.TryGetValue(c.SkillId, out var ended) && ended.Cast?.HoldFromPulses == true)
            _player?.Complete(c.CastId);
        if (c.Phase is "form" or "formend")
        {
            var actor = FindActorForEntity(c.CasterId);
            if (actor != null && _skills.TryGetValue(c.SkillId, out var formSkill) && formSkill.Cast != null)
                ActorForm?.Invoke(actor, formSkill.Cast, c.Phase == "form" ? c.Seconds : 0);
            return;
        }
        if (c.CasterId != _localEntityId() || !_skills.TryGetValue(c.SkillId, out var skill)) return;
        var spec = skill.Cast;
        if (spec?.HoldFromPulses == true)
        {
            // Cầm khúc: VaE nhận độ dài khúc (SN6), Vac đóng thanh khi hết nhịp / bị ngắt.
            LocalChannel?.Invoke(spec.BarLabel != "" ? spec.BarLabel : skill.Name, c.BarSeconds > 0 ? c.BarSeconds : c.Seconds, c.Phase);
            return;
        }
        if (spec == null || spec.BarLabel == "") return; // map gốc chỉ hiện thanh cho chiêu gọi VaE
        double barSeconds = c.BarSeconds > 0 ? c.BarSeconds : spec.BarSeconds > 0 ? spec.BarSeconds : c.Seconds;
        switch (c.Phase)
        {
            case "start" or "dance":
                LocalChannel?.Invoke(spec.BarLabel, barSeconds, "start");
                break;
            case "interrupt" or "end" or "danceend":
                // Map gốc: Vac khi hết gồng / bị ngắt thì tắt thanh (NMD tắt ở 14,4/15 s). Thanh biến thân (Vô Cực Phong Lôi) chạy hết.
                if (spec.FormSeconds > 0) return;
                LocalChannel?.Invoke(spec.BarLabel, barSeconds, "interrupt");
                break;
        }
    }

    private Vector3 Ground(double x, double z) => new((float)x, _height((float)x, (float)z) + 0.1f, (float)z);

    private void OnCast(CastEventDto c)
    {
        CastEventsSeen++; CastSkillIds.Add(c.SkillId);
        if (c.Dashed && c.DashJumpHeight > 0 && c.DashSeconds > 0)
        {
            var jumper = FindActorForEntity(c.CasterId);
            float distance = (float)Math.Sqrt((c.DashEx - c.Ox) * (c.DashEx - c.Ox) + (c.DashEz - c.Oz) * (c.DashEz - c.Oz));
            if (jumper != null) ActorJump?.Invoke(jumper, (float)c.DashJumpHeight, distance, c.DashSeconds);        }
        if (!_skills.TryGetValue(c.SkillId, out var skill)) return;
        var v = skill.Vfx;
        if (v.Archetype == "NoVisual") return;
        var tint = VfxModelLibrary.TintFor(v.Element);
        bool scripted = SkillVfxPlayer.Handles(skill);
        if (scripted)
        {
            _player ??= new SkillVfxPlayer(this, _lib);
            var actor = FindActorForEntity(c.CasterId);
            _player.Begin(c.CastId, skill, new VfxCastContext(actor, Ground(c.Ox, c.Oz), actor?.Scale.X ?? 1f, Ground(c.Tx, c.Tz), null,
                new Vector3((float)c.Dx, 0, (float)c.Dz), c.Geometry, Ground, c.Level));
            SpawnedTotal++;
            if (!c.Dashed || skill.Effects.FirstOrDefault()?.DashStep is not > 0 || string.IsNullOrEmpty(v.CastModel)) return;
        }
        var eff = skill.Effects.Count > 0 ? skill.Effects[0] : null;
        float radius = (float)(eff?.Radius ?? 3);
        var origin = Ground(c.Ox, c.Oz); var target = Ground(c.Tx, c.Tz);
        var dir = new Vector3((float)c.Dx, 0, (float)c.Dz);

        // nI8b: render at the start of each step, then use OnHit for the landing.
        if (c.Dashed && eff is { DashStep: > 0, DashSpeed: > 0 } && !string.IsNullOrEmpty(v.CastModel))
        {
            double interval = eff.DashStep / eff.DashSpeed;
            int count = (int)Math.Round(c.DashSeconds / interval);
            for (int i = 0; i < count; i++)
            {
                var pos = Ground(c.Ox + i * eff.DashStep * c.Dx, c.Oz + i * eff.DashStep * c.Dz);
                GetTree().CreateTimer((i + 1) * interval).Timeout += () =>
                {
                    if (IsInstanceValid(this) && IsInsideTree())
                        Place(_lib.Spawn(v.CastModel, tint), pos, (float)v.Scale, 1.6f, dir);
                };
            }
            return;
        }
        if (!string.IsNullOrEmpty(v.CastModel))
            Place(_lib.Spawn(v.CastModel, tint), origin, 1.8f * (float)v.Scale, 2.5f, fallback: () => VfxProcedural.Ring(tint, 2f, 0.8f));

        switch (v.Archetype)
        {
            case "ConeSlash": Place(VfxProcedural.Slash(tint, radius, 0.35f), origin, 1f, 0.5f, dir); break;
            case "Whirl360": Place(VfxProcedural.Ring(tint, radius, 0.7f), origin, 1f, 1f); break;
            case "GroundSlam": Place(VfxProcedural.Ring(tint, radius, 0.8f), target, 1f, 1.2f); break;
            case "MultiWaveAoE": Place(VfxProcedural.Ring(tint, radius, Math.Max(1.5f, (float)((eff?.Waves ?? 1) * (eff?.WaveInterval ?? 0)))), target, 1f, 4f); break;
            case "LinearProjectile": Launch(skill, origin, target, tint); break;
            case "LineWave": Place(VfxProcedural.Slash(tint, (float)(eff?.Length ?? 8) * 0.5f, 0.5f), origin, 1f, 0.7f, dir); break;
            case "PoisonCloud": Place(VfxProcedural.Ring(tint, radius, 2f), target, 1f, 2.5f); break;
            case "TranPhaiUltimate": Ultimate(c, origin, tint, radius); break;
        }
    }

    public event Action<Vector3, float>? DirectHpLoss;

    private void OnHit(HitEventDto h)
    {
        if (h.EffectIndex < 0 || !_skills.TryGetValue(h.SkillId, out var skill)) return;
        if (skill.Vfx.Archetype == "NoVisual") return;
        // Piercing missiles emit hit events without ending their flight.
        if (!h.GroundWarning && (uint)h.EffectIndex < (uint)skill.Effects.Count &&
            skill.Effects[h.EffectIndex] is { BurstRadius: > 0 } or { StopOnFirstHit: true })
            _player?.EndContactFlight(h);
        foreach (var victim in h.Hits)
            if (victim.DirectHpLoss is > 0 and < 1)
                DirectHpLoss?.Invoke(Ground(victim.Vx, victim.Vz), (float)(100 * victim.DirectHpLoss));
        if (!h.GroundWarning && !h.FollowUp)
            _player?.StrikeZone(h.CastId, h.EffectIndex, h.Hits.Select(v => Ground(v.Vx, v.Vz)).ToList());
        var pos = Ground(h.X, h.Z);
        if (SkillVfxPlayer.Handles(skill) && (skill.Effects.FirstOrDefault()?.DashStep is not > 0 || string.IsNullOrEmpty(skill.Vfx.CastModel)))
        {
            foreach (var step in skill.Vfx.Steps)
                if (step.MatchesWave(h.EffectIndex, h.Wave)
                    && (uint)h.EffectIndex < (uint)skill.Effects.Count
                    && h.GroundWarning == (skill.Effects[h.EffectIndex].ScatterImpactDelay > 0))
                {
                    if (step.FallSeconds > 0)
                    {
                        (_player ??= new SkillVfxPlayer(this, _lib)).PlaceScatter(step, pos);
                        continue;
                    }
                    if (_lib.SpawnEffect(step.Model, (float)step.Hold) is not { } pulse) continue;
                    AddChild(pulse);
                    pulse.GlobalPosition = pos + Vector3.Up * (float)step.HeightOffset;
                    pulse.Scale = Vector3.One * (float)step.Scale;
                }
            LingerOn(h, skill);
            var hitStep = skill.Vfx.Steps.FirstOrDefault(x => x.Kind == "hit");
            if (hitStep == null) return;
            var art = _lib.Overrides?.Resolve(hitStep.Model, _lib.UseOverrides, out _);
            if (art is { DirectOnly: true } && h.FollowUp || art?.EffectIndex is { } only && only != h.EffectIndex) return;
            var caster = FindActorForEntity(h.CasterId);
            Vector3? hand = caster != null && IsInstanceValid(caster) ? SkillVfxPlayer.HandOf(caster) : null;
            foreach (var hit in h.Hits)
            {
                if ((hitStep.Anchor is "chest" or "origin") && FindActorForEntity(hit.VictimId) is { } actor
                    && (_player ??= new SkillVfxPlayer(this, _lib)).AttachHit(hitStep, actor, hand)) continue;
                if (_lib.SpawnEffect(hitStep.Model, 0) is not { } hfx) continue;
                AddChild(hfx);
                hfx.GlobalPosition = Ground(hit.Vx, hit.Vz);
            }
            return;
        }
        var tint = VfxModelLibrary.TintFor(skill.Vfx.Element);
        float scale = skill.IsTranPhai ? 1.4f : 1f;
        if (!string.IsNullOrEmpty(skill.Vfx.ImpactModel))
            Place(_lib.Spawn(skill.Vfx.ImpactModel, tint), pos, 1.6f * scale * (float)skill.Vfx.Scale, 1.6f,
                fallback: () => VfxProcedural.Pillar(tint, 0.35f * scale, 3f, 0.4f));
        else Place(VfxProcedural.Pillar(tint, 0.3f * scale, 2.5f, 0.35f), pos, 1f, 0.5f);
    }

    /// <summary>Bước linger: hình bám trên từng người trúng đòn chính, cắn theo từng nhịp độc của đòn đó.</summary>
    private void LingerOn(HitEventDto h, SkillDefinition skill)
    {
        if (h.GroundWarning) return;
        foreach (var step in skill.Vfx.Steps)
        {
            if (step.Kind != "linger" || step.EffectIndex != h.EffectIndex) continue;
            bool onDodge = skill.Effects.ElementAtOrDefault(h.EffectIndex)?.OnHitOnDodge == true;
            foreach (var hit in h.Hits)
            {
                if (FindActorForEntity(hit.VictimId) is not { } actor) continue;
                _player ??= new SkillVfxPlayer(this, _lib);
                if (h.FollowUp) _player.LingerBeat(step, actor);
                else if (!hit.Killed && (!hit.IsDodged || onDodge)) _player.Linger(step, actor);
            }
        }
    }

    private void OnBuff(BuffEventDto b)
    {
        if (!b.Applied)
        {
            // Hào quang âm: ra khỏi vùng thì gỡ hình buff ngay.
            if (_buffArt.Remove(b.EntityId + "|" + b.BuffId, out var gone) && IsInstanceValid(gone)) gone.QueueFree();
            return;
        }
        var actor = FindActorForEntity(b.EntityId);
        if (actor == null) return;
        // Choáng (sao ThunderclapTarget trên đầu) và hình chung của buff/debuff: BuffFeedback dựng theo danh sách buff.
        if (b.BuffId.StartsWith("stun", StringComparison.Ordinal)) return;
        // Boss Cuồng Bạo: map gốc AddSpecialEffectTarget(RoarCaster, boss, "origin") một lần khi bật.
        if (b.BuffId == BossRageRules.AuraBuffId)
        {
            var roar = _lib.Spawn("RoarCaster", Colors.White);
            if (roar != null) AttachTimed(actor, roar, 2f, 1f);
            return;
        }
        // Buff dựng theo kỹ năng có Buff.Id trùng. Có BuffModel (TargetArt của aura trong spellbook buff ở object data gốc)
        // thì gắn suốt thời gian buff tại điểm gắn Targetattach; dùng lại buff thì thay model cũ. Không có thì vòng sáng ngắn cho AuraBuff.
        foreach (var s in _skills.Values)
            foreach (var e in s.Effects)
            {
                if (s.Vfx.EnemyAuraModels.Count > 0 && e.Buff?.EnemyAuraBuff is { } ea2 && (ea2.Id == b.BuffId || e.Buff.Id == b.BuffId))
                {
                    if (ea2.Id != b.BuffId) return;   // người thi triển: hào quang chỉ nhắm địch, không mang hình
                    string ekey = b.EntityId + "|" + b.BuffId;
                    if (_buffArt.Remove(ekey, out var eold) && IsInstanceValid(eold)) eold.QueueFree();
                    var holder = new Node3D();
                    foreach (var m in s.Vfx.EnemyAuraModels)
                        if (_lib.Spawn(m.Model, Colors.White) is { } part)
                        {
                            holder.AddChild(part);
                            part.Position = new Vector3(0, AttachHeight(m.Attach), 0);
                        }
                    _buffArt[ekey] = holder;
                    AttachTimed(actor, holder, (float)Math.Max(0.5, b.Duration), (float)s.Vfx.Scale);
                    return;
                }
                if ((e.Buff?.EnemyAuraBuff is { } ea ? ea.Id == b.BuffId : e.Buff?.Id == b.BuffId) && (s.Vfx.Archetype == "AuraBuff" || !string.IsNullOrEmpty(s.Vfx.BuffModel)))
                {
                    var tint = VfxModelLibrary.TintFor(s.Vfx.Element);
                    var node = string.IsNullOrEmpty(s.Vfx.BuffModel) ? null : _lib.Spawn(s.Vfx.BuffModel, tint);
                    // Map gốc không gắn model buff cho các chiêu này (sources.vfx: "không có model riêng") → không vẽ gì thay thế.
                    if (node == null) return;
                    string key = b.EntityId + "|" + b.BuffId;
                    if (_buffArt.Remove(key, out var old) && IsInstanceValid(old)) old.QueueFree(); // bộ đếm giờ cũ vẫn tự trừ _active
                    _buffArt[key] = node;
                    AttachTimed(actor, node, (float)Math.Max(0.5, b.Duration), (float)s.Vfx.Scale);
                    node.Position = new Vector3(0, AttachHeight(s.Vfx.Attach), 0);
                    return;
                }
            }
    }

    private void OnTrap(TrapEventDto t)
    {
        if (t.Phase == "created")
        {
            _skills.TryGetValue(t.SkillId, out var s);
            var tint = VfxModelLibrary.TintFor(s?.Vfx.Element ?? "");
            var n = (string.IsNullOrEmpty(s?.Vfx.TrapModel) ? null : _lib.Spawn(s!.Vfx.TrapModel, tint))
                ?? VfxProcedural.Ring(tint, (float)t.Radius, 4f);
            VfxModelLibrary.PlayFirstAnimation(n);
            AddChild(n); n.GlobalPosition = Ground(t.X, t.Z); _traps[t.TrapId] = n; SpawnedTotal++;
        }
        else if (_traps.Remove(t.TrapId, out var node) && IsInstanceValid(node)) node.QueueFree();
    }

    private void OnSummon(SummonEventDto s)
    {
        if (s.Phase != "created") return;
        _skills.TryGetValue(s.SkillId, out var sk);
        var tint = VfxModelLibrary.TintFor(sk?.Vfx.Element ?? "");
        Place(VfxProcedural.Pillar(tint, 0.8f, 6f, 1.2f), Ground(s.X, s.Z), 1f, 1.5f);
    }

    private void Ultimate(CastEventDto c, Vector3 origin, Color tint, float radius)
    {
        Place(VfxProcedural.Ring(tint, radius, 1.2f), origin, 1f, 1.5f);
        Place(VfxProcedural.Pillar(tint, 1.2f, 14f, 1.4f), origin, 1f, 1.6f);
        AddLight(origin + Vector3.Up * 3f, tint, 6f, radius * 1.2f, 1.2f);
        if (c.CasterId == _localEntityId()) Shake(0.25f, 0.5f);
    }

    private void Launch(SkillDefinition skill, Vector3 from, Vector3 to, Color tint)
    {
        var node = _lib.Spawn(skill.Vfx.MissileModel, tint) ?? VfxProcedural.Orb(tint, 0.3f);
        if (node == null || !Admit()) return;
        AddChild(node); node.GlobalPosition = from + Vector3.Up; node.Scale = Vector3.One * (1.5f * (float)skill.Vfx.Scale);
        VfxModelLibrary.PlayFirstAnimation(node);
        float speed = (float)(skill.Effects.Count > 0 ? skill.Effects[0].ProjectileSpeed : 16.0);
        float dur = Math.Max(0.15f, from.DistanceTo(to) / Math.Max(1f, speed));
        var tw = node.CreateTween();
        tw.TweenProperty(node, "global_position", to + Vector3.Up, dur);
        tw.TweenCallback(Callable.From(() => Release(node)));
        SpawnedTotal++;
    }

    /// <summary>Dựng một model gốc tại vị trí cho trước để đối chiếu hình ảnh (chế độ kiểm thử).</summary>
    public Mdx.MdxEffect? DebugSpawn(string model, double x, double z, float hold)
    {
        var fx = _lib.SpawnEffect(model, hold);
        if (fx == null) return null;
        AddChild(fx); fx.GlobalPosition = Ground(x, z);
        return fx;
    }

    private Node3D? FindActorForEntity(string entityId) => _findActor(entityId);

    private bool Admit() => _active < MaxActiveEffects;

    private void Place(Node3D? node, Vector3 pos, float scale, float life, Vector3? dir = null, Func<Node3D>? fallback = null)
    {
        node ??= fallback?.Invoke();
        if (node == null || !Admit()) { node?.QueueFree(); return; }
        AddChild(node); node.GlobalPosition = pos; SpawnedTotal++;
        if (node.Scale == Vector3.One) node.Scale = Vector3.One * scale;
        if (dir is { } d && d.LengthSquared() > 0.0001f) node.Rotation = new Vector3(0, Mathf.Atan2(d.X, d.Z), 0);
        VfxModelLibrary.PlayFirstAnimation(node);
        _active++;
        GetTree().CreateTimer(life).Timeout += () => Release(node);
    }

    private readonly Dictionary<string, Node3D> _buffArt = new();

    /// <summary>Đang gắn model buff gốc của chiêu (BuffModel / hào quang địch) cho người này.</summary>
    public bool HasBuffArt(string entityId, string buffId)
        => _buffArt.TryGetValue(entityId + "|" + buffId, out var n) && IsInstanceValid(n) && !n.IsQueuedForDeletion();

    /// <summary>Điểm gắn WC3 (Targetattach) → độ cao trên người (m).</summary>
    private static float AttachHeight(string attach) => attach switch
    {
        "overhead" => 2.4f, "chest" => 1.3f, "hand" or "weapon" => 1.1f, _ => 0f,
    };

    private void AttachTimed(Node3D parent, Node3D node, float life, float scale)
    {
        if (!Admit()) { node.QueueFree(); return; }
        parent.AddChild(node); node.Position = Vector3.Zero; node.Scale = Vector3.One * scale; SpawnedTotal++;
        VfxModelLibrary.PlayFirstAnimation(node);
        _active++;
        GetTree().CreateTimer(life).Timeout += () => Release(node);
    }

    private void Release(Node3D node)
    {
        _active = Math.Max(0, _active - 1);
        if (IsInstanceValid(node)) node.QueueFree();
    }

    private void AddLight(Vector3 pos, Color tint, float energy, float range, float life)
    {
        if (_lights >= MaxActiveLights) return;
        var l = VfxProcedural.Light(tint, energy, range, life);
        AddChild(l); l.GlobalPosition = pos; _lights++;
        GetTree().CreateTimer(life).Timeout += () => { _lights = Math.Max(0, _lights - 1); if (IsInstanceValid(l)) l.QueueFree(); };
    }

    /// <summary>Rung camera nhẹ (chỉ cho Trấn Phái của chính mình).</summary>
    private void Shake(float amplitude, float duration)
    {
        if (_camera == null) return;
        var tw = CreateTween();
        for (int i = 0; i < 6; i++)
        {
            float k = 1f - i / 6f;
            tw.TweenProperty(_camera, "h_offset", (float)GD.RandRange(-amplitude, amplitude) * k, duration / 12f);
            tw.TweenProperty(_camera, "v_offset", (float)GD.RandRange(-amplitude, amplitude) * k, duration / 12f);
        }
        tw.TweenProperty(_camera, "h_offset", 0f, 0.05f);
        tw.TweenProperty(_camera, "v_offset", 0f, 0.05f);
    }
}
