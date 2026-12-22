using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using VLKT.Core;
using VLKT.Presentation;
using VLKT.Presentation.Vfx;

namespace VLKT.Tools;

public partial class VfxLab
{
    /// <summary>
    /// mob-attack=n00U,n0EB: từng loại quái đánh thường mục tiêu đứng cách range= mét bằng đúng AI, đạn và sự kiện của host.
    /// Có shot=đường_dẫn thì chụp ba khoảnh khắc mỗi loại (vung/bay, vừa trúng, tan) rồi thoát.
    /// </summary>
    private async void PreviewMobAttacks(string units, string raw)
    {
        string shot = Arg("shot") ?? "";
        var models = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(Path.Combine(raw, "unit-models.json")))!;
        CombatEntity? mob = null, hero = null;
        var mobRoot = new Node3D { Name = "Mob" };
        var heroRoot = new Node3D { Name = "Hero" };
        _stage.AddChild(mobRoot); _stage.AddChild(heroRoot);
        if (_dummy != null) _dummy.Visible = false;
        if (LoadActor(_heroes[0], Vector3.Zero, out _) is { } heroModel) { heroModel.Reparent(heroRoot, false); heroModel.RotationDegrees = new Vector3(0, 90, 0); }
        var heroAnim = new ActorAnimator(heroRoot);
        var director = new SkillVfxDirector();
        AddChild(director);
        director.Setup(_content.Skills, raw, (_, _) => 0, id => id == mob?.Id ? mobRoot : id == hero?.Id ? heroRoot : null, () => "hero", _cam);

        for (int i = 0; i < 80; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // nạp shader như lúc vào trận
        foreach (var id in units.Split(','))
        {
            foreach (var c in mobRoot.GetChildren()) { mobRoot.RemoveChild(c); c.QueueFree(); }
            if (!models.TryGetValue(id, out var md)) { GD.PushError($"mob-attack: không có {id}"); continue; }
            var entry = new ActorEntry(id, md.GetProperty("glb").GetString()!, md.GetProperty("modelScale").GetSingle());
            if (LoadActor(entry, Vector3.Zero, out _) is { } model) { model.Reparent(mobRoot, false); model.RotationDegrees = new Vector3(0, 90, 0); }
            var animator = new ActorAnimator(mobRoot);
            var unit = _content.Sandbox!.Units[id];
            float gap = Number("range", Math.Min(5.5f, (float)unit.AttackRange + 0.9f));
            mob = new CombatEntity { Id = "mob", UnitTypeId = id, Name = id, Team = 1, CurrentHp = 1e6, IsInternalAttack = unit.IsInternalAttack, X = -gap / 2, HomeX = -gap / 2,
                BaseStats = new CombatStats { MaxHp = 1e6, NgoaiCong = 10, NoiKich = 100, TocChay = 240, BaseAttackCooldown = 60, ChinhXac = 1e5 } };
            hero = new CombatEntity { Id = "hero", IsPlayer = true, X = gap / 2, FacingDeg = 180, CurrentHp = 1e6, BaseStats = new CombatStats { MaxHp = 1e6 } };
            mobRoot.Position = new Vector3(-gap / 2, 0, 0);
            heroRoot.Position = new Vector3(gap / 2, 0, 0); heroRoot.Rotation = new Vector3(0, Mathf.Pi, 0);
            var world = new CombatWorld(_content.Skills, new Random(5)) { EntitySource = () => new[] { mob, hero } };
            world.Register(mob); world.Register(hero);
            world.OnBuff += b => director.OnCombatEvent(CombatNetEvents.Buff, CombatNetEvents.Serialize(CombatNetEvents.ToDto(b)));
            var ai = new MobAiController { AggroRange = 30, AttackRange = 20, BasicAttack = MobAttackCatalog.For(id) };
            double launched = -1, landed = -1, clock = 0;
            _target = new Vector3(0, 1.1f, 0); _dist = Number("dist", 8.5f); _yaw = 0.35f; _pitch = 0.42f; UpdateCam();
            async Task Step(Func<bool> until, double limit)
            {
                double end = clock + limit;
                while (clock < end && !until())
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    double dt = Math.Min(0.05, GetProcessDeltaTime());
                    clock += dt;
                    world.Tick(dt); mob.Tick(dt); hero.Tick(dt);
                    ai.Update(mob, new[] { hero }, dt, world.Rng,
                        onHit: (v, r) => { landed = clock; director.OnCombatEvent(CombatNetEvents.MobHit, CombatNetEvents.Serialize(new MobHitDto(mob.Id, id, v.Id, v.X, v.Z, r.IsCrit))); },
                        onMissile: v => { launched = clock; director.OnCombatEvent(CombatNetEvents.MobShot, CombatNetEvents.Serialize(new MobShotDto(mob.Id, id, v.Id))); },
                        onEffects: (v, def) => world.ApplyMobAttackEffects(mob, v, def));
                    animator.Update(dt, mob.AnimState, mob.ActionSeq, false);
                    heroAnim.Update(dt, "Stand", 0, false);
                }
            }
            void Snap(string part) { if (shot != "") GetViewport().GetTexture().GetImage().SavePng($"{shot}_{id}_{part}.png"); }
            double fly = ai.BasicAttack is { IsRanged: true } d ? gap / d.MissileSpeed : 0;
            await Step(() => fly > 0 ? launched >= 0 && clock >= launched + fly * 0.62 : clock >= 0.24, 3); Snap("1");
            await Step(() => landed >= 0 && clock >= landed + 0.1, 3); Snap("2");
            await Step(() => clock >= landed + 0.27, 1); Snap("3");
            GD.Print($"[LAB_MOB] {id} {unit.Name} launch={launched:F2} land={landed:F2} material={MobAttackVfx.MaterialOf(ai.BasicAttack)} shots={director.MobAttacks.Shots} hits={director.MobAttacks.Impacts} buffs={string.Join('/', hero.Buffs.ActiveBuffs.Select(b => b.Def.Id))}");
            await Step(() => false, shot == "" ? 1.6 : 0.5);
        }
        if (shot != "") GetTree().Quit();
    }
}
