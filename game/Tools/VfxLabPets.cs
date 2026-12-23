using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.UI;
using VLKT.Presentation;
using VLKT.Presentation.Vfx;

namespace VLKT.Tools;

public partial class VfxLab
{
    private sealed class LabBody { public CombatEntity? Entity; public Node3D Node = null!; public ActorAnimator? Animator; public string Unit = ""; }

    /// <summary>
    /// Phòng thử Cương Thi: chạy đúng luật trận (CombatWorld) và sự kiện của host rồi vẽ bằng SkillVfxDirector + BuffFeedback như trong game.
    /// pets=n00C (trống = không có thú) · corpse=n00C (xác trước mặt) · pet-hp=0.15 · foes=x:z,x:z · cast=F · cast-at=0.5 · attack=0.4 (thú ra đòn từ giây này) ·
    /// buffs=D,F (đã mang sẵn) · mark (kẻ địch đầu tiên bị chỉ định) · walk=2 (thú chạy m/s) · seconds=3.
    /// shot=ảnh.png + times=0.3,0.6: ghép các khoảnh khắc thành một ảnh rồi thoát. Chạy cùng --fixed-fps 60 để nhịp không phụ thuộc máy.
    /// </summary>
    private async void PreviewPets(string raw)
    {
        try
        {
            if (_dummy != null) _dummy.Visible = false;
            if (_caster != null) _caster.Visible = false;
            var bodies = new Dictionary<string, LabBody>(StringComparer.Ordinal);
            var hero = LabHero();
            bodies[hero.Id] = new LabBody { Entity = hero, Node = LabActor(_heroes.First(h => h.Id == "ngu_doc:ta_hiep"), null, false) };
            var foes = new List<CombatEntity>();
            foreach (var (at, i) in (Arg("foes") ?? "2.2:0").Split(',', StringSplitOptions.RemoveEmptyEntries).Select((f, i) => (f.Split(':'), i)))
            {
                var foe = new CombatEntity { Id = "foe" + i, Name = "Cọc gỗ", Team = 1, X = F(at[0]), Z = F(at[1]), CurrentHp = 1e9, BaseStats = new CombatStats { MaxHp = 1e9 } };
                foes.Add(foe);
                var holder = new Node3D { Name = foe.Id };
                _stage.AddChild(holder);
                MakePost(Vector3.Zero).Reparent(holder, false);
                bodies[foe.Id] = new LabBody { Entity = foe, Node = holder };
            }
            var everyone = foes.Prepend(hero).ToList();
            var world = new CombatWorld(_content.Skills, new Random(7)) { EntitySource = () => everyone };
            foreach (var e in everyone) world.Register(e);

            var director = new SkillVfxDirector();
            AddChild(director);
            director.Setup(_content.Skills, raw, (_, _) => 0, id => bodies.GetValueOrDefault(id)?.Node, () => hero.Id);
            var feedback = new BuffFeedback();
            AddChild(feedback);
            feedback.Setup(_content, _ => null, (_, _) => false, id => director.Library is { UseOverrides: true, Overrides: { } set } && set.Buffs.TryGetValue(id, out var art) ? art : null);
            feedback.SourceOf = actor => actor.HasMeta(UndeadLook.HeightMeta) ? SkillVfxPlayer.HandOf(bodies[hero.Id].Node) : null;
            WireLabEvents(world, director, feedback);

            CombatEntity? pet = null;
            if (Arg("pets") is { Length: > 0 } unit)
            {
                pet = CuongThiRules.Build(CuongThiData.ByUnit(unit)!, hero, 1, "pet_1");
                (pet.X, pet.Z, pet.FacingDeg) = (Number("pet-x", 0), Number("pet-z", 0), Number("pet-yaw", 0));
                pet.LifetimeRemaining = Arg("life") is { } life ? F(life) : double.PositiveInfinity;
                // Hồn triệu hồi không có máu trong bảng Cương Thi (máu do chiêu gọi quyết định).
                if (pet.BaseStats.MaxHp <= 0) pet.BaseStats.MaxHp = 1e5;
                world.Register(pet); world.Summons.Add(pet);
                pet.CurrentHp = pet.GetEffectiveStats().MaxHp * Number("pet-hp", 1);
                foreach (var key in (Arg("buffs") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) LabSkill(key).Effects.Where(e => e.Buff != null).ToList().ForEach(e => pet.Buffs.Apply(e.Buff!, hero.Id));
            }
            if (Arg("corpse") is { Length: > 0 } dead)
                world.Corpses.Add(new Corpse
                {
                    Id = "corpse_1", OwnerId = hero.Id, UnitId = dead, Name = CuongThiData.ByUnit(dead)!.Name, X = Number("corpse-x", 0.5f), Z = Number("corpse-z", 0),
                    FacingDeg = Number("corpse-yaw", 0), Remaining = Number("corpse-left", (float)CuongThiRules.CorpseSeconds), FromPet = true,
                });
            if (OS.GetCmdlineUserArgs().Contains("mark")) world.SetDanHonMark(hero, foes[0]);

            _target = new Vector3(Number("look-x", 0.4f), Number("look-y", 1.1f), 0); _dist = Number("dist", 10.5f); _yaw = Number("cam-yaw", 0.42f); _pitch = Number("cam-pitch", 0.5f); UpdateCam();
            SyncLabBodies(world, bodies, hero, 0);
            for (int i = 0; i < 80; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var times = (Arg("times") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(F).ToList();
            var shots = new List<Image>();
            double clock = 0, castAt = Number("cast-at", 0.5f), attackAt = Number("attack", -1), end = times.Count > 0 ? times[^1] + 0.05 : Number("seconds", 6);
            string castKey = Arg("cast") ?? "";
            // measure: đo tốc độ khung từ giây thứ hai tới hết (chạy không kèm --fixed-fps), quality=Low|High.
            bool measure = OS.GetCmdlineUserArgs().Contains("measure");
            int frames = 0; double worst = 0; ulong last = 0, begin = 0;
            if (measure)
            {
                UiSettings.VSync = false; UiSettings.MaxFps = 0;
                UiSettings.Quality = Enum.TryParse<GraphicsQuality>(Arg("quality"), true, out var q) ? q : GraphicsQuality.High;
                UiSettings.Apply(GetWindow());
            }
            while (clock < end)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (measure && clock > 2)
                {
                    ulong now = Time.GetTicksUsec();
                    if (last != 0) { frames++; worst = Math.Max(worst, (now - last) / 1000.0); } else begin = now;
                    last = now;
                }
                double dt = Math.Min(0.05, GetProcessDeltaTime());
                clock += dt;
                if (castKey != "" && clock >= castAt)
                {
                    var skill = LabSkill(castKey);
                    castKey = "";
                    var aim = Arg("aim-at")?.Split(':');
                    var target = skill.Cast?.Targeting == SkillTargeting.Unit ? OS.GetCmdlineUserArgs().Contains("on-pet") ? pet : foes[0] : null;
                    if (!world.TryCast(hero, skill, target, aim != null ? F(aim[0]) : target?.X ?? 0.5, aim != null ? F(aim[1]) : target?.Z ?? 0, out _, out string error)) GD.PushError("[LAB_PET] " + error);
                }
                pet = world.Summons.FirstOrDefault(p => p.IsAlive && p.PetKind != "");
                if (pet != null && attackAt >= 0 && clock >= attackAt && foes.Count > 0)
                {
                    attackAt = clock + Math.Max(0.3, CuongThiData.ByUnit(pet.UnitTypeId)!.AttackCooldown);
                    pet.FacingDeg = -Mathf.RadToDeg(Math.Atan2(foes[0].Z - pet.Z, foes[0].X - pet.X));
                    pet.AnimState = "Attack"; pet.ActionSeq++;
                    world.OnPetAttack(pet, foes[0]);
                }
                if (pet != null && Number("walk", 0) is > 0 and var speed) { pet.X += speed * dt; pet.AnimState = "Walk"; }
                world.Tick(dt);
                foreach (var e in everyone.Concat(world.Summons).ToList()) e.Tick(dt);
                SyncLabBodies(world, bodies, hero, dt);
                if (feedback.BeginPass(dt))
                {
                    foreach (var (id, b) in bodies)
                        if (b.Entity is { } e) feedback.Observe(id, b.Node, e.Buffs.ActiveBuffs.Select(x => new SeenBuff(x.Def, x.Remaining, "", x.Charges)), id == hero.Id, false, debuffsOnly: id != hero.Id);
                    feedback.EndPass();
                }
                while (shots.Count < times.Count && clock >= times[shots.Count]) shots.Add(GetViewport().GetTexture().GetImage());
            }
            if (measure && frames > 0) GD.Print($"[LAB_FPS] {Arg("pets")} {UiSettings.AppliedQuality} fps={frames * 1e6 / (last - begin):0} worst={worst:0.0}ms draws={Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}");
            if (Arg("shot") is { Length: > 0 } path && shots.Count > 0) { SaveSheet(shots, path); }
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError($"[LAB_PET] Exception {e}"); GetTree().Quit(1); }
    }

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    private SkillDefinition LabSkill(string key) => _content.Skills.Values.First(s => s.Hotkey == key && s.Id.StartsWith("ngu_doc_") && !s.Id.StartsWith("ngu_doc_cs_"));

    private CombatEntity LabHero()
    {
        var hero = new CombatEntity
        {
            Id = "hero", Name = "Tà Hiệp", IsPlayer = true, SectId = "ngu_doc", Branch = "ta_hiep", X = Number("hero-x", -3.6f), Z = Number("hero-z", 0),
            FreeCasting = true, CurrentHp = 1e5, CurrentMp = 1e6, BaseStats = new CombatStats { MaxHp = 1e6, MaxMp = 1e6, NgoaiCong = 100, NoiKich = 100, ChinhXac = 1e6 },
        };
        foreach (var s in _content.Skills.Values.Where(s => s.Id.StartsWith("ngu_doc_") && !s.Id.StartsWith("ngu_doc_cs_"))) hero.SkillLevels[s.Id] = 10;
        hero.Potentials.ThanPhap = 5000;
        hero.MatTichCaoCapLevel = 10; // phong ấn xác thú luôn thành công
        return hero;
    }

    private static void WireLabEvents(CombatWorld world, SkillVfxDirector director, BuffFeedback feedback)
    {
        void Send(string kind, object dto) => director.OnCombatEvent(kind, System.Text.Json.JsonSerializer.Serialize(dto, dto.GetType()));
        world.OnCast += r => Send(CombatNetEvents.Cast, CombatNetEvents.ToDto(r));
        world.OnChannel += r => Send(CombatNetEvents.Channel, CombatNetEvents.ToDto(r));
        world.OnMissileLaunch += r => Send(CombatNetEvents.Launch, r);
        world.OnZoneEnd += r => Send(CombatNetEvents.ZoneEnd, r);
        world.OnStrike += r => Send(CombatNetEvents.Hit, CombatNetEvents.ToDto(r, world.FindEntity));
        world.OnSummon += (r, phase) => Send(CombatNetEvents.Summon, CombatNetEvents.ToDto(r, phase));
        world.OnBuffProc += p => feedback.OnBuffProc(CombatNetEvents.ToDto(p));
        director.PetStruck += (id, victims) =>
        {
            feedback.Pulse(id);
            foreach (var v in victims) { feedback.Pulse(v, CombatWorld.DanHonMarkBuffId); feedback.HoldBursts(v); }
        };
    }

    /// <summary>Một diễn viên có gốc quay về +X như trong game; thú và xác được chỉnh cỡ và khoác dáng xác sống.</summary>
    private Node3D LabActor(ActorEntry entry, string? unit, bool corpse)
    {
        var root = new Node3D { Name = "Actor" };
        _stage.AddChild(root);
        if (unit == null)
        {
            if (LoadActor(entry, Vector3.Zero, out _) is not { } person) return root;
            person.Reparent(root, false);
            person.RotationDegrees = new Vector3(0, 90, 0);
            return root;
        }
        if (VfxSidecarLoader.LoadModelWithVfx(Path.Combine(_rawDir, "models", entry.Glb)) is not { } model) return root;
        root.AddChild(model);
        model.Name = "ModelRoot";
        model.RotationDegrees = new Vector3(0, Number("model-yaw", 0), 0);
        float height = ModelBounds.MeasureInStandPose(model, root, out float minY, out _);
        float scale = UndeadLook.Scale(unit, height) ?? 1;
        model.Scale = Vector3.One * scale;
        model.Position = new Vector3(0, -minY * scale, 0);
        GD.Print($"[LAB_PET] {unit} model={height:F2} height={height * scale:F2}");
        UndeadLook.Dress(root, model, unit, corpse, height * scale);
        return root;
    }

    private void SyncLabBodies(CombatWorld world, Dictionary<string, LabBody> bodies, CombatEntity hero, double dt)
    {
        foreach (var p in world.Summons.Where(p => p.IsAlive && p.PetKind != "" && !bodies.ContainsKey(p.Id)).ToList())
            bodies[p.Id] = new LabBody { Entity = p, Unit = p.UnitTypeId, Node = LabActor(new ActorEntry(p.UnitTypeId, CuongThiData.ByUnit(p.UnitTypeId)!.Glb, 1), p.UnitTypeId, false) };
        foreach (var c in world.Corpses.Where(c => !bodies.ContainsKey(c.Id)).ToList())
        {
            var body = bodies[c.Id] = new LabBody { Unit = c.UnitId, Node = LabActor(new ActorEntry(c.UnitId, CuongThiData.ByUnit(c.UnitId)!.Glb, 1), c.UnitId, true) };
            body.Animator = new ActorAnimator(body.Node);
            if (!c.FromPet) body.Animator.LieDown();
        }
        foreach (var (id, b) in bodies.ToList())
        {
            if (b.Entity is { } e)
            {
                if (b.Unit != "" && !world.Summons.Contains(e)) { b.Node.QueueFree(); bodies.Remove(id); continue; }
                b.Node.Position = new Vector3((float)e.X, 0, (float)e.Z);
                b.Node.Rotation = new Vector3(0, Mathf.DegToRad((float)e.FacingDeg), 0);
                if (id.StartsWith("foe")) continue;
                (b.Animator ??= new ActorAnimator(b.Node)).Update(dt, e.AnimState, e.ActionSeq, e.AnimState == "Walk");
                if (b.Unit != "") UndeadLook.SetHealth(b.Node, (float)(e.CurrentHp / e.GetEffectiveStats().MaxHp));
            }
            else if (world.Corpses.FirstOrDefault(c => c.Id == id) is { } corpse)
            {
                b.Node.Position = new Vector3((float)corpse.X, 0, (float)corpse.Z);
                b.Node.Rotation = new Vector3(0, Mathf.DegToRad((float)corpse.FacingDeg), 0);
                b.Animator?.Update(dt, "Death", 0, false);
                UndeadLook.SetCorpse(b.Node, (float)corpse.Remaining, corpse.OwnerId == hero.Id);
            }
            else { b.Node.QueueFree(); bodies.Remove(id); }
        }
    }

    /// <summary>Ghép các khung thành lưới hai cột, giữ tỉ lệ từng khung.</summary>
    private static void SaveSheet(List<Image> shots, string path)
    {
        int cols = shots.Count == 1 ? 1 : 2, rows = (shots.Count + cols - 1) / cols, w = shots[0].GetWidth() / cols, h = shots[0].GetHeight() / cols;
        var sheet = Image.CreateEmpty(w * cols, h * rows, false, Image.Format.Rgb8);
        for (int i = 0; i < shots.Count; i++)
        {
            shots[i].Convert(Image.Format.Rgb8);
            shots[i].Resize(w, h, Image.Interpolation.Lanczos);
            sheet.BlitRect(shots[i], new Rect2I(0, 0, w, h), new Vector2I(i % cols * w, i / cols * h));
        }
        sheet.SavePng(path);
    }
}
