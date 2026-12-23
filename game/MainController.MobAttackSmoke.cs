#if DEBUG
using System;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT;

public partial class MainController
{
    /// <summary>
    /// mob-attack-smoke pets=n003,n002: thử đòn của thú triệu hồi (xem RunPetAttackSmoke).
    /// mob-attack-smoke heroes=all: thử vết trúng đòn đánh thường của từng nhánh (xem RunHeroAttackSmoke).
    /// mob-attack-smoke [units=n00I,n00U]: vào trận offline với thư mục lưu tạm, cho từng quái đánh thường người chơi qua đường host thật,
    /// chụp lúc trúng vào saves/mob-attack-smoke và in PASS/FAIL (có trúng đòn, có đạn, có độc, model có chuyển động).
    /// </summary>
    private async void RunMobAttackSmoke(string[] args)
    {
        string units = args.FirstOrDefault(a => a.StartsWith("units="))?[6..] ?? "n00I,n00U,n0EB,n00Q";
        Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-atk-" + Guid.NewGuid().ToString("N"));
        var s = PrepareHost("atk_probe", "Solo", "thieu_lam", "tuc_gia", true, solo: true);
        if (s == null) { GetTree().Quit(2); return; }
        LoadWorldFor(s);
        EnterWorld(s);
        string dir = ProjectSettings.GlobalizePath("res://") + "../saves/mob-attack-smoke";
        Directory.CreateDirectory(dir);
        await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout);
        if (args.FirstOrDefault(a => a.StartsWith("pets="))?[5..] is { Length: > 0 } pets) { await RunPetAttackSmoke(s, pets, dir); return; }
        if (args.FirstOrDefault(a => a.StartsWith("heroes="))?[7..] is { Length: > 0 } heroes) { await RunHeroAttackSmoke(s, heroes, dir); return; }
        int hits = 0, shots = 0;
        string wanted = "";
        Net.OnCombatNetEvent += (kind, json) =>
        {
            if (kind == CombatNetEvents.MobHit && CombatNetEvents.Deserialize<MobHitDto>(json)!.UnitId == wanted) hits++;
            if (kind == CombatNetEvents.MobShot && CombatNetEvents.Deserialize<MobShotDto>(json)!.UnitId == wanted) shots++;
        };
        bool all = true;
        foreach (string unit in units.Split(','))
        {
            (hits, shots, wanted) = (0, 0, unit);
            var def = MobAttackCatalog.For(unit);
            var mob = Net.PlaceMobForSmoke(s, unit, def is { IsRanged: true } ? 5 : 2);
            bool poisoned = false, shotFlying = false, shotLanded = false;
            float moved = 0;
            Vector3? rest = null;
            for (double t = 0; t < 7; t += GetProcessDeltaTime())
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                s.Entity.CurrentHp = s.Entity.GetEffectiveStats().MaxHp;
                poisoned |= s.Entity.Buffs.ActiveBuffs.Any(b => b.Def.Id == CombatWorld.MobPoisonBuffId);
                if (ActorNodeForEntity(mob.Id) is { } node && node.FindChildren("*", "AnimationPlayer", true, false).FirstOrDefault()?.GetParent() is Node3D body && body != node)
                {
                    rest ??= body.Position;
                    moved = Math.Max(moved, (body.Position - rest.Value).Length());
                }
                if (shots > 0 && !shotFlying) { shotFlying = true; await Capture($"{dir}/{unit}_fly.png", 0.12); }
                if (hits > 0 && !shotLanded) { shotLanded = true; await Capture($"{dir}/{unit}_hit.png", 0.1); }
            }
            bool ok = hits > 0 && (def is not { IsRanged: true } || shots > 0) && (def is not { PoisonScale: > 0 } || poisoned);
            all &= ok;
            GD.Print($"[MobAttackSmoke] {(ok ? "PASS" : "FAIL")} {unit} {mob.Name}: hits={hits} shots={shots} poison={poisoned} bodyMoved={moved:F2}");
        }
        GetTree().Quit(all ? 0 : 1);
    }

    private async System.Threading.Tasks.Task Capture(string path, double after)
    {
        await ToSignal(GetTree().CreateTimer(after), SceneTreeTimer.SignalName.Timeout);
        GetViewport().GetTexture().GetImage().SavePng(path);
    }
}
#endif
