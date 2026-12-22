#if DEBUG
using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    /// <summary>exp-smoke: hạ quái thật trong phòng offline, so kinh nghiệm từng người với KillExperience.</summary>
    internal bool RunKillExperienceSmoke(PlayerSession killer)
    {
        bool ok = true;
        void Check(string name, long got, long want)
        {
            ok &= got == want;
            GD.Print($"[ExpSmoke] {(got == want ? "PASS" : "FAIL")} {name}: {got} (cần {want})");
        }

        var near = RegisterPlayerInternal(902, "exp_near", "Gan", "thieu_lam", "tuc_gia", false);
        var far = RegisterPlayerInternal(903, "exp_far", "Xa", "thieu_lam", "tuc_gia", false);
        var dead = RegisterPlayerInternal(904, "exp_dead", "Chet", "thieu_lam", "tuc_gia", false);
        var all = new[] { killer, near, far, dead };
        dead.Death.IsDead = true;

        void Kill(string name, string unitId, int cs, int level, bool elite, long[] want)
        {
            foreach (var s in all)
            {
                s.Entity.Level = level; s.Entity.Exp = 0;
                s.Progression.ChuyenSinh = s.Entity.ChuyenSinh = cs;
                s.ZoneId = "bien_kinh";
            }
            var mob = BuildMobEntity($"expsmoke_{unitId}_{elite}_{cs}", new VLKT.World.SpawnEntry { UnitId = unitId }, false);
            mob.IsElite = elite;
            mob.CurrentHp = 0;
            Mobs[mob.Id] = (mob, BuildMobAi(unitId), "world", 0.0);
            foreach (var s in all) { s.Entity.X = mob.X + 10; s.Entity.Z = mob.Z; }
            far.Entity.X = mob.X + KillExperience.ShareRadius + 1;
            HandleMobKilled(killer, mob);
            for (int i = 0; i < all.Length; i++) Check($"{name} {all[i].PlayerId}", all[i].Entity.Exp, want[i]);
            Mobs.Remove(mob.Id);
        }

        Kill("quái cấp 100 CS0", "n01A", 0, 90, false, new long[] { 8000, 0, 0, 0 });
        Kill("Tinh Anh", "n00R", 0, 48, true, new long[] { 27584, 27584, 0, 0 });
        Kill("boss CS3 cấp 100", "n054", 3, 80, false, new long[] { 247400, 247400, 0, 0 });
        Kill("boss CS0, người CS3", "n03X", 3, 80, false, new long[] { 36800, 36800, 0, 0 });
        Kill("Cao Thủ Tây Hạ", "n0DJ", 0, 99, false, new long[] { 7868, 0, 0, 0 });
        Kill("rương", "n066", 0, 80, false, new long[] { 0, 0, 0, 0 });

        killer.Entity.Level = 100; killer.Progression.ChuyenSinh = killer.Entity.ChuyenSinh = 0; killer.IsDebugTestMode = true;
        GD.Print("[ExpSmoke] " + ActionStartDungeon(1, "tang_kiem", DungeonDifficulty.Hell));
        var dungeonMob = Mobs.Values.Select(m => m.entity).FirstOrDefault(m => m.Id.StartsWith("dg_mob_"));
        if (dungeonMob == null || ActiveDungeon == null) { GD.Print("[ExpSmoke] FAIL không vào được phụ bản"); return false; }
        killer.Entity.Level = 99; killer.Entity.Exp = 0;
        // Người chơi CS thấp trong phụ bản Địa Ngục: quái lên theo CS phụ bản nhưng trần 50% cấp vẫn giữ.
        long wantHell = KillExperience.For(new(dungeonMob.Level, dungeonMob.ChuyenSinh, IsHell: true), 99, 0, killer.Entity.GetEffectiveStats().ExpBonusPct);
        dungeonMob.CurrentHp = 0;
        HandleMobKilled(killer, dungeonMob);
        Check($"quái Địa Ngục cấp {dungeonMob.Level} CS{dungeonMob.ChuyenSinh}", killer.Entity.Exp, wantHell);

        foreach (var s in new[] { near, far, dead }) Sessions.Remove(s.PeerId);
        return ok;
    }
}
#endif
