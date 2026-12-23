using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation;
using VLKT.Presentation.Vfx;
using VLKT.Presentation.Vfx.Mdx;

namespace VLKT.Tools;

public partial class VfxLab
{
    private CombatWorld? _previewWorld;
    private Action<double>? _previewTargetTick;

    // Replay one real boss cast through the same serialized events as a peer.
    private void PreviewMobCast(string key, string raw)
    {
        var parts = key.Split('.');
        var kit = parts.Length == 2 ? MobSkillCatalog.For(parts[0]) : null;
        var skill = kit == null ? null : parts[1] switch
        {
            "instant" => kit.Instant, "line" => kit.Line, "point" => kit.Point, _ => null
        };
        if (skill == null)
        {
            GD.PushError($"Unknown mob-cast={key}; expected unitId.instant, .line or .point");
            return;
        }
        var actor = _bosses.FirstOrDefault(b => b.Label.StartsWith(parts[0] + " ", StringComparison.Ordinal));
        if (actor != null) SetCaster(actor);
        if (_caster == null) GD.PushWarning($"No caster model for {key}");
        var aim = _aimOverride ?? TargetPos;
        if (_targetActor != null) _targetActor.Position = aim;
        var boss = new CombatEntity { Id = parts[0], Team = 1, CurrentHp = 10000 };
        var target = new CombatEntity { Id = "target", Team = 0, X = aim.X, Z = aim.Z,
            IsStaticDummy = true, CurrentHp = 100000, BaseStats = new CombatStats { MaxHp = 100000 } };
        var args = OS.GetCmdlineUserArgs();
        if (int.TryParse(args.FirstOrDefault(a => a.StartsWith("tier="))?[5..], out int tier) && tier > 0)
            boss.MatTichCaoCapLevel = tier;
        int seed = int.TryParse(args.FirstOrDefault(a => a.StartsWith("seed="))?[5..], out int value) ? value : 1;
        if (_targetActor is { } model)
        {
            var animator = new ActorAnimator(model);
            string last = "";
            _previewTargetTick = dt =>
            {
                if (!IsInstanceValid(model)) return;
                model.Position = new Vector3((float)target.X, 0, (float)target.Z);
                animator.Update(dt, target.AnimState, target.ActionSeq, false);
                if (last == target.AnimState) return;
                last = target.AnimState;
                var player = FindPlayer(model);
                GD.Print($"[LAB_TARGET] state={last} clip={player?.CurrentAnimation} speed={player?.SpeedScale} x={target.X:F5} z={target.Z:F5}");
            };
        }
        var world = new CombatWorld(_content.Skills, new Random(seed)) { EntitySource = () => new[] { boss, target } };
        world.Register(target);
        var director = new SkillVfxDirector();
        AddChild(director);
        director.Setup(_content.Skills, raw, (_, _) => 0, id => id == boss.Id ? _caster : _targetActor,
            () => target.Id);
        var labels = new FloatingTextPool();
        AddChild(labels);
        director.DirectHpLoss += (pos, pct) =>
        {
            labels.Spawn(pos + Vector3.Up, FloatKind.HpPercent, pct);
            GD.Print($"[LAB_HP] t={world.Time:F3} loss={pct}%");
        };
        director.ChildEnteredTree += node =>
        {
            if (node is not MdxEffect fx) return;
            double time = world.Time;
            Callable.From(() =>
            {
                if (IsInstanceValid(fx) && fx.IsInsideTree())
                    GD.Print($"[LAB_FX] t={time:F3} x={fx.GlobalPosition.X:F5} z={fx.GlobalPosition.Z:F5} scale={fx.Scale.X:F2}");
            }).CallDeferred();
        };
        world.OnBuff += b =>
        {
            GD.Print($"[LAB_BUFF] t={world.Time:F3} entity={b.EntityId} id={b.BuffId} duration={b.Duration:F3} applied={b.Applied} actor={_targetActor != null}");
            director.OnCombatEvent(CombatNetEvents.Buff, CombatNetEvents.Serialize(CombatNetEvents.ToDto(b)));
        };
        world.OnCast += cast => director.OnCombatEvent(CombatNetEvents.Cast, CombatNetEvents.Serialize(CombatNetEvents.ToDto(cast)));
        world.OnMissileLaunch += launch => director.OnCombatEvent(CombatNetEvents.Launch, CombatNetEvents.Serialize(launch));
        world.OnGroundWarning += warning => director.OnCombatEvent(CombatNetEvents.Hit, CombatNetEvents.Serialize(warning));
        int strikes = 0;
        world.OnStrike += r =>
        {
            strikes++;
            GD.Print($"[LAB_STRIKE] t={world.Time:F3} wave={r.Wave} x={r.X:F5} z={r.Z:F5} hits={r.Hits.Count}");
            director.OnCombatEvent(CombatNetEvents.Hit, CombatNetEvents.Serialize(CombatNetEvents.ToDto(r, world.FindEntity)));
        };
        _desc.Text = $"{key} · {skill.Name}";
        _pitch = 1.15f;
        _dist = 30;
        _target = Vector3.Zero;
        UpdateCam();
        GetTree().CreateTimer(.6).Timeout += () =>
        {
            if (!world.TryMobCast(boss, skill, target))
            {
                GD.PushError($"Cannot start mob-cast={key}");
                return;
            }
            GD.Print($"[LAB_CAST] {key} model={_caster != null}");
            _previewWorld = world;
            GetTree().CreateTimer(skill.Effects.Max(e => e.Delay + e.Waves * e.WaveInterval) + 2).Timeout += () =>
                GD.Print($"[LAB_CHECK] strikes={strikes} pending={world.PendingCount} targetControl={target.Buffs.GetActiveControl()} loaded={director.Library.LoadedCount} missing={string.Join(',', director.Library.MissingNames)}");
        };
    }
}
