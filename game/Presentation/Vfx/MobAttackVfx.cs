using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Mdx;
using VLKT.Presentation.Vfx.Native;

namespace VLKT.Presentation.Vfx;

/// <summary>
/// Hình đòn đánh thường của quái và boss: đạn bay đuổi mục tiêu theo tốc độ gốc rồi vỡ đúng lúc host báo trúng;
/// cận chiến để lại vết vuốt (thú) hoặc vết chém (người). Đòn không có đạn trong map gốc thì chỉ vẽ vết trúng.
/// </summary>
public partial class MobAttackVfx : Node3D
{
    private const int MaxBolts = 40, MaxHits = 24;
    /// <summary>Quái đánh ngoài tầm này so với camera thì bỏ hình (host vẫn tính sát thương).</summary>
    private const float ViewDistance = 60;
    /// <summary>Khung hình bị khựng không được làm viên đạn nhảy thẳng tới đích.</summary>
    private const double MaxStep = 0.05;
    private const int WarmFramesPerKind = 3;
    private const float ChestShare = 0.6f;
    /// <summary>Đòn thường phải đọc được từ camera chơi (cao ~20 m) nên vẽ lớn hơn cỡ thật một chút.</summary>
    private const float BoltScale = 1.3f, HitScale = 1.2f, CritScale = 1.55f;

    private sealed class Flight
    {
        public required MdxEffect Fx;
        public required MobBoltPreset Preset;
        public required Func<Node3D?> Target;
        public Vector3 From, At;
        public float Speed, Arc, Travelled, Muzzle, AimHeight;
    }

    // Đạn của map gốc theo chất liệu nhìn thấy được. Tên không có ở đây thì là gió.
    private static readonly Dictionary<string, MobBolt> Materials = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ChimaeraAcidMissile"] = MobBolt.Venom, ["CorrosiveBreathMissile"] = MobBolt.Venom, ["SludgeMissile"] = MobBolt.Venom, ["HydraliskImpact"] = MobBolt.Venom,
        ["DeathCoilMissile"] = MobBolt.Shadow, ["BansheeMissile"] = MobBolt.Shadow, ["DarkRitualTarget"] = MobBolt.Shadow, ["AvengerMissile"] = MobBolt.Shadow,
        ["VoidWalkerMissile"] = MobBolt.Shadow, ["SpiritOfVengeanceMissile"] = MobBolt.Shadow, ["GargoyleMissile"] = MobBolt.Shadow,
        ["RedDragonMissile"] = MobBolt.Fire, ["LordofFlameMissile"] = MobBolt.Fire, ["LavaSpawnMissile"] = MobBolt.Fire, ["SerpentWardMissile"] = MobBolt.Fire, ["BloodElfMissile"] = MobBolt.Fire,
        ["FrostWyrmMissile"] = MobBolt.Frost, ["ZigguratFrostMissile"] = MobBolt.Frost,
        ["ArrowMissile"] = MobBolt.Arrow, ["MoonPriestessMissile"] = MobBolt.Arrow, ["GuardTowerMissile"] = MobBolt.Arrow,
        ["SentinelMissile"] = MobBolt.Glaive, ["catapultmissile"] = MobBolt.Boulder,
    };

    private readonly List<Flight> _flights = new();
    private readonly List<(MdxEffect Fx, Node3D Victim, Vector3 Offset)> _hits = new();
    private readonly Dictionary<string, float> _heights = new();
    private Func<string, Node3D?> _findActor = _ => null;
    private Func<float, float, float> _ground = (_, _) => 0;

    /// <summary>Số hình đã dựng (phục vụ kiểm tra).</summary>
    public int Shots { get; private set; }
    public int Impacts { get; private set; }

    public void Setup(Func<string, Node3D?> findActor, Func<float, float, float> ground) { _findActor = findActor; _ground = ground; }

    /// <summary>Quái đánh độc thì đạn là nọc dù model gốc màu khác; đạn không hình trong map gốc trả về null.</summary>
    public static MobBolt? MaterialOf(MobAttackDef? def)
    {
        if (def is not { IsRanged: true } || def.Missile.Length == 0) return null;
        return def.PoisonScale > 0 ? MobBolt.Venom : Materials.GetValueOrDefault(def.Missile, MobBolt.Wind);
    }

    public void Shoot(MobShotDto shot)
    {
        var def = MobAttackCatalog.For(shot.UnitId);
        if (MaterialOf(def) is not { } material || _flights.Count >= MaxBolts) return;
        if (_findActor(shot.MobId) is not { } mob || _findActor(shot.TargetId) is not { } victim || !Near(mob.GlobalPosition)) return;
        float height = HeightOf(mob, shot.UnitId);
        var preset = new MobBoltPreset(material) { Hold = -1, Speed = (float)def!.MissileSpeed / BoltScale };
        var fx = MdxEffect.Custom(preset.Root, -1, preset.Life, preset.Tick, preset);
        AddChild(fx);
        var from = mob.GlobalPosition + Vector3.Up * (height * ChestShare);
        var flight = new Flight
        {
            Fx = fx, Preset = preset, Target = () => _findActor(shot.TargetId), From = from, At = from, Speed = (float)def.MissileSpeed,
            Arc = (float)def.MissileArc, Muzzle = Math.Clamp(height * 0.4f, 0.3f, 1.6f),
            AimHeight = ChestOf(victim, shot.TargetId),
        };
        _flights.Add(flight);
        fx.GlobalPosition = from;
        fx.Visible = false;
        Shots++;
    }

    public void Hit(MobHitDto hit)
    {
        var ground = new Vector3((float)hit.X, _ground((float)hit.X, (float)hit.Z), (float)hit.Z);
        if (_hits.Count >= MaxHits || !Near(ground)) return;
        var def = MobAttackCatalog.For(hit.UnitId);
        var kind = MaterialOf(def) is { } m ? Enum.Parse<MobHit>(m.ToString()) : def?.Claws == true ? MobHit.Claw : MobHit.Blade;
        if (PlaySignature(hit, def?.UnitId ?? hit.UnitId, ground)) return;
        var preset = new MobHitPreset(kind);
        var fx = MdxEffect.Custom(preset.Root, 0, preset.Life, preset.Tick, preset);
        var victim = _findActor(hit.VictimId);
        float chest = victim == null ? 1.15f : ChestOf(victim, hit.VictimId);
        AddChild(fx);
        fx.GlobalPosition = (victim?.GlobalPosition ?? ground) + Vector3.Up * chest;
        fx.Scale = Vector3.One * (hit.Crit ? CritScale : HitScale);
        if (_findActor(hit.MobId) is { } mob) preset.SetSource(mob.GlobalPosition + Vector3.Up * chest);
        if (victim != null) _hits.Add((fx, victim, Vector3.Up * chest));
        Impacts++;
    }

    /// <summary>Đòn tay của nhân vật hoặc đồng hành: vết trúng theo vũ khí, nằm đúng trên người trúng.</summary>
    public void HeroHit(HeroHitDto hit)
    {
        var ground = new Vector3((float)hit.X, _ground((float)hit.X, (float)hit.Z), (float)hit.Z);
        if (_hits.Count >= MaxHits || !Near(ground)) return;
        var preset = HeroHitPreset.For(hit.Strike);
        var fx = MdxEffect.Custom(preset.Root, 0, preset.Life, preset.Tick, preset);
        var victim = _findActor(hit.VictimId);
        float chest = victim == null ? 1.15f : ChestOf(victim, hit.VictimId);
        AddChild(fx);
        var hero = _findActor(hit.AttackerId);
        var offset = Vector3.Up * chest + (victim != null && hero != null ? TowardSurface(victim, hero.GlobalPosition) : Vector3.Zero);
        fx.GlobalPosition = (victim?.GlobalPosition ?? ground) + offset;
        fx.Scale = Vector3.One * (hit.Crit ? CritScale : HitScale);
        if (hero != null) preset.SetSource(hero.GlobalPosition + Vector3.Up * chest);
        if (victim != null) _hits.Add((fx, victim, offset));
        HeroImpacts++;
    }

    /// <summary>
    /// Từ trục thân ra gần mặt ngoài phía người đánh (thú bốn chân dài hơn người nhiều), để vết trúng không chìm trong model;
    /// không ra quá chỗ người đánh đang đứng.
    /// </summary>
    private static Vector3 TowardSurface(Node3D victim, Vector3 attacker)
    {
        const float BodyShare = 0.75f, UprightDepth = 0.45f, ArmLength = 0.9f;
        var flat = (attacker - victim.GlobalPosition) with { Y = 0 };
        float away = flat.Length();
        if (away < 0.01f) return Vector3.Zero;
        var dir = flat / away;
        float half = 0;
        foreach (var node in victim.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D { Mesh: not null, Visible: true, Skin: not null } mesh) continue;
            var size = (mesh.GlobalTransform * mesh.GetAabb()).Size;
            half = Math.Max(half, 0.5f * (MathF.Abs(dir.X) * size.X + MathF.Abs(dir.Z) * size.Z));
        }
        return dir * Math.Clamp(half * BodyShare - UprightDepth, 0, Math.Max(0, away - ArmLength));
    }

    /// <summary>Số vết đòn tay của nhân vật đã vẽ (phục vụ smoke test).</summary>
    public int HeroImpacts { get; private set; }

    /// <summary>Tầm hình quanh người trúng của đòn boss, đòn chí mạng to hơn (mét).</summary>
    private const float SignatureReach = 1.7f, SignatureCritReach = 2.2f;
    private readonly Dictionary<string, int> _turns = new(StringComparer.Ordinal);

    /// <summary>Hình đòn riêng theo loại quái, khoá "&lt;mã đơn vị&gt;:attack" trong mục events của overrides.json.</summary>
    public Func<string, VfxOverrideEntry?> SignatureOf { get; set; } = _ => null;

    /// <summary>Đòn riêng của boss: cùng hình với Cương Thi luyện từ nó, nhưng gom quanh đúng một người trúng.</summary>
    private bool PlaySignature(MobHitDto hit, string unit, Vector3 ground)
    {
        if (SignatureOf(unit + ":attack") is not { } art || NativeVfxPresets.Effect(art, 0) is not { } fx) return false;
        if (fx.Preset is not PetStrikePreset strike) { fx.QueueFree(); return false; }
        var victim = _findActor(hit.VictimId);
        var mob = _findActor(hit.MobId);
        var feet = victim?.GlobalPosition ?? ground;
        var from = mob?.GlobalPosition ?? feet + Vector3.Left;
        var facing = (feet - from) with { Y = 0 };
        if (_turns.Count > 128) _turns.Clear();
        int turn = _turns[hit.MobId] = _turns.GetValueOrDefault(hit.MobId) + 1;
        strike.FocusOn(hit.Crit ? SignatureCritReach : SignatureReach);
        strike.Blow = new PetBlow(from, mob == null ? 3f : HeightOf(mob, hit.UnitId), facing.LengthSquared() > 1e-4f ? facing.Normalized() : Vector3.Right, turn, 0,
            new[] { new PetVictim(feet, victim == null ? 1.15f : ChestOf(victim, hit.VictimId)) });
        AddChild(fx);
        fx.GlobalPosition = feet;
        if (victim != null) _hits.Add((fx, victim, Vector3.Zero));
        Impacts++;
        return true;
    }

    /// <summary>
    /// Dựng mỗi kiểu hình một lần, cực nhỏ ngay trước camera, rải qua nhiều khung: shader biên dịch xong từ lúc vào trận
    /// thay vì khựng ở đòn đánh đầu tiên.
    /// </summary>
    private void WarmUp()
    {
        int bolts = Enum.GetValues<MobBolt>().Length, hits = Enum.GetValues<MobHit>().Length, kinds = bolts + hits + Enum.GetValues<HeroStrike>().Length;
        if (_warmFrame >= kinds * WarmFramesPerKind || GetViewport()?.GetCamera3D() is not { } cam) return;
        int kind = _warmFrame / WarmFramesPerKind;
        if (_warmFrame++ % WarmFramesPerKind != 0) return;
        NativePreset preset = kind < bolts ? new MobBoltPreset((MobBolt)kind) { Travelled = 1 }
            : kind < bolts + hits ? new MobHitPreset((MobHit)(kind - bolts)) : HeroHitPreset.For((HeroStrike)(kind - bolts - hits));
        var fx = MdxEffect.Custom(preset.Root, 0, 0.1f, preset.Tick, preset);
        AddChild(fx);
        fx.GlobalPosition = cam.GlobalPosition - cam.GlobalBasis.Z * 3;
        fx.Scale = Vector3.One * 0.001f;
    }

    private int _warmFrame;

    public override void _Process(double delta)
    {
        WarmUp();
        delta = Math.Min(delta, MaxStep);
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            var (fx, victim, offset) = _hits[i];
            if (!IsInstanceValid(fx) || fx.IsQueuedForDeletion()) { _hits.RemoveAt(i); continue; }
            if (IsInstanceValid(victim) && victim.IsInsideTree()) fx.GlobalPosition = victim.GlobalPosition + offset;
        }
        for (int i = _flights.Count - 1; i >= 0; i--)
            if (!Advance(_flights[i], (float)delta)) { if (IsInstanceValid(_flights[i].Fx)) _flights[i].Fx.QueueFree(); _flights.RemoveAt(i); }
    }

    private static bool Advance(Flight f, float dt)
    {
        if (!IsInstanceValid(f.Fx) || f.Target() is not { } target || !IsInstanceValid(target) || !target.IsInsideTree()) return false;
        var aim = target.GlobalPosition + Vector3.Up * f.AimHeight;
        var flat = new Vector3(aim.X - f.At.X, 0, aim.Z - f.At.Z);
        float left = flat.Length(), step = f.Speed * dt;
        if (left <= step) return false;
        f.At += flat / left * step;
        f.Travelled += step;
        left -= step;
        // Độ cao đi thẳng từ miệng quái tới ngực mục tiêu, cộng vòng cung theo Missilearc của map gốc.
        float whole = f.Travelled + left, u = f.Travelled / whole, lift = f.Arc * whole;
        float y = Mathf.Lerp(f.From.Y, aim.Y, u) + lift * 4 * u * (1 - u);
        float climb = (aim.Y - f.From.Y + lift * 4 * (1 - 2 * u)) / whole;
        f.At.Y = y;
        var dir = new Vector3(flat.X, 0, flat.Z).Normalized();
        var x = (dir + Vector3.Up * climb).Normalized();
        var z = x.Cross(Vector3.Up).Normalized();
        f.Fx.GlobalTransform = new Transform3D(new Basis(x, z.Cross(x), z).Scaled(Vector3.One * BoltScale), f.At);
        f.Fx.Visible = f.Travelled >= f.Muzzle;
        f.Preset.Travelled = Math.Max(0, f.Travelled - f.Muzzle) / BoltScale;
        return true;
    }

    private bool Near(Vector3 at)
    {
        var cam = GetViewport()?.GetCamera3D();
        return cam == null || cam.GlobalPosition.DistanceSquaredTo(at) < ViewDistance * ViewDistance;
    }

    private float ChestOf(Node3D victim, string id) => Math.Clamp(HeightOf(victim, id) * ChestShare, 0.6f, 1.8f);

    /// <summary>Chiều cao thật của loại quái hay người này (đo một lần), để đạn bay ra từ miệng / ngực chứ không từ chân.</summary>
    private float HeightOf(Node3D actor, string unitId)
    {
        if (_heights.TryGetValue(unitId, out float h)) return h;
        ModelBounds.Measure(actor, out _, out float top);
        h = float.IsFinite(top) && top > 0.1f ? Math.Clamp(top * actor.GlobalBasis.Scale.Y, 0.6f, 8f) : 1.8f;
        return _heights[unitId] = h;
    }
}
