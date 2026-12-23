#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    /// <summary>
    /// boss-corpse-smoke: hạ boss thế giới thật, chờ quá 1,6 giây rồi mới Phong Ma Tà Chú; xác phải còn, cho đúng một Thi Phù,
    /// biến mất ngay sau đó; xác không ai phong ấn thì tan khi hết giờ và không cản con boss cùng loại đang sống.
    /// </summary>
    internal async Task<bool> RunBossCorpseSmoke(PlayerSession hero)
    {
        bool ok = true;
        void Check(string name, bool pass) { ok &= pass; GD.Print($"[CorpseSmoke] {(pass ? "PASS" : "FAIL")} {name}"); }
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);

        EnsureCombatWorld();
        hero.Progression.MatTichTier = 2;
        SyncMatTichSkill(hero);
        string snapshot = "";
        OnStateSnapshotReceived += s => snapshot = s;

        CombatEntity Boss(string unit, string id, double away)
        {
            var sp = new VLKT.World.SpawnEntry { UnitId = unit, X = (float)((hero.Entity.X + away) * 64), Y = (float)(-hero.Entity.Z * 64) };
            var b = BuildMobEntity(id, sp, isPreplacedBoss: true);
            b.RespawnSeconds = double.MaxValue;
            Mobs[id] = (b, BuildMobAi(unit), "world", 0.0);
            _wbMobs.Add(id);
            return b;
        }
        int Charms() => hero.Inventory.Bag.Where(i => Content.Items.TryGetValue(i.ItemId, out var d)
            && JassIndexOfItem(d.Id) is { } j && CuongThiData.ByThiPhuItem(j) != null).Sum(i => i.Quantity);

        var boss = Boss("n03X", "wb_n03X_corpse", 2);
        Combat!.Sink.Apply(hero.Entity, boss, 1e15, "");
        Check("boss chết", !boss.IsAlive && boss.AnimState == "Death");
        await Wait(4);
        Check($"xác còn sau 4 giây (còn {boss.DeathCorpseTimer:F0}s)", Mobs.ContainsKey(boss.Id) && boss.DeathCorpseTimer is > 80 and < 88);
        Check("máy khách vẫn nhận xác", snapshot.Contains($"M|{boss.Id}|"));

        var alive = Boss("n03X", "wb_n03X_next", 60);
        int before = Charms();
        hero.Entity.BaseStats.MaxMp = hero.Entity.CurrentMp = 100_000;
        Check("tung Phong Ma Tà Chú", Combat.TryCast(hero.Entity, Content.Skills["ngu_doc_14"], null, boss.X, boss.Z, out _, out var err));
        if (!string.IsNullOrEmpty(err)) GD.Print("[CorpseSmoke] " + err);
        await Wait(2.5);
        Check($"nhận 1 Thi Phù ({Charms() - before})", Charms() - before == 1);
        Check("xác biến mất", !Mobs.ContainsKey(boss.Id) && !snapshot.Contains($"M|{boss.Id}|"));
        Check("boss lượt sau vẫn sống", alive.IsAlive && Mobs.ContainsKey(alive.Id));

        Combat.Sink.Apply(hero.Entity, alive, 1e15, "");
        alive.DeathCorpseTimer = 1; // tua tới giây cuối
        await Wait(2);
        Check("xác hết giờ thì tan", !Mobs.ContainsKey(alive.Id));

        var mob = BuildMobEntity("corpse_creep", new VLKT.World.SpawnEntry { UnitId = "n01A", X = (float)(hero.Entity.X * 64), Y = (float)(-hero.Entity.Z * 64) }, false);
        Mobs[mob.Id] = (mob, BuildMobAi("n01A"), "world", 0.0);
        Combat.Sink.Apply(hero.Entity, mob, 1e15, "");
        Check("quái thường vẫn 1,6 giây", Math.Abs(mob.DeathCorpseTimer - CuongThiRules.MobCorpseSeconds) < 1e-9);

        // Thi Phù mua ở Vưu Dung: dùng ra thi thể, Ngự Thi Thuật gọi dậy thành Cương Thi.
        string shopCharm = Content.NpcCatalog.GetShopSlot(109)!.OutputItemId;
        hero.Inventory.AddItem(shopCharm, 1);
        int bought = hero.Inventory.CountOf(shopCharm);
        string used = ActionUseOrEquipItem(hero.PeerId, hero.Inventory.Bag.First(i => i.ItemId == shopCharm).InstanceId);
        var laid = Combat.Corpses.FirstOrDefault(c => c.OwnerId == hero.Entity.Id && c.UnitId == "n002");
        Check($"dùng Thi Phù mua ở cửa hàng ({used})", laid != null && hero.Inventory.CountOf(shopCharm) == bought - 1);
        if (laid == null) return false;
        hero.Entity.SkillLevels["ngu_doc_01"] = hero.Entity.SkillLevels["ngu_doc_02"] = 1;
        hero.Entity.Potentials.ThanPhap = 100;
        Check("tung Ngự Thi Thuật", Combat.TryCast(hero.Entity, Content.Skills["ngu_doc_02"], null, laid.X, laid.Z, out _, out err));
        if (!string.IsNullOrEmpty(err)) GD.Print("[CorpseSmoke] " + err);
        await Wait(2.5);
        Check("có Cương Thi theo chủ", Combat.PetOf(hero.Entity, "cuong_thi")?.UnitTypeId == "n002");
        Combat.RemovePet(Combat.PetOf(hero.Entity, "cuong_thi")!);
        ok &= await RunSealEveryBoss(hero, Boss, Charms);
        return ok;
    }

    /// <summary>Cả 18 boss: hạ, phong ấn ở đúng cấp tối thiểu, dùng phù vừa nhận, gọi dậy đúng Cương Thi cùng tên.</summary>
    private async Task<bool> RunSealEveryBoss(PlayerSession hero, Func<string, string, double, CombatEntity> spawn, Func<int> charms)
    {
        bool ok = true;
        Engine.TimeScale = 4;
        async Task<bool> Until(Func<bool> done)
        {
            for (int i = 0; i < 40 && !done(); i++) await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
            return done();
        }
        bool Cast(string skill, double x, double z)
        {
            hero.Entity.SkillCooldowns.Clear();
            hero.Entity.CurrentMp = hero.Entity.BaseStats.MaxMp;
            bool cast = Combat!.TryCast(hero.Entity, Content.Skills[skill], null, x, z, out _, out var err);
            if (!cast) GD.Print($"[CorpseSmoke] {skill}: {err}");
            return cast;
        }

        hero.Entity.Potentials.ThanPhap = 10_000;
        hero.Entity.Invulnerable = true; // quái đi ngang không được cắt ngang bài thử
        foreach (var (unit, tier, minLevel, minRl) in CuongThiData.SealTiers)
        {
            var type = CuongThiData.ByTier(tier)!;
            string step = "hạ boss";
            var boss = spawn(unit, "wb_seal_" + unit, 2);
            Combat!.Sink.Apply(hero.Entity, boss, 1e15, "");
            bool pass = !boss.IsAlive;
            if (pass)
            {
                step = "phong ấn";
                int before = charms();
                hero.Entity.SkillLevels["ngu_doc_14"] = Math.Max(1, minLevel);
                hero.Entity.MatTichCaoCapLevel = minRl;
                pass = Cast("ngu_doc_14", boss.X, boss.Z) && await Until(() => charms() == before + 1);
            }
            if (pass)
            {
                step = "dùng phù";
                var charm = hero.Inventory.Bag.FirstOrDefault(i => JassIndexOfItem(i.ItemId) == type.ThiPhuItem);
                if (charm != null) ActionUseOrEquipItem(hero.PeerId, charm.InstanceId);
                pass = Combat.Corpses.Any(c => c.OwnerId == hero.Entity.Id && c.UnitId == type.UnitId);
            }
            if (pass)
            {
                step = "gọi dậy";
                var corpse = Combat.Corpses.First(c => c.OwnerId == hero.Entity.Id && c.UnitId == type.UnitId);
                pass = Cast("ngu_doc_02", corpse.X, corpse.Z) && await Until(() => Combat.PetOf(hero.Entity, "cuong_thi")?.UnitTypeId == type.UnitId);
            }
            ok &= pass;
            GD.Print($"[CorpseSmoke] {(pass ? "PASS" : "FAIL ở bước " + step)} {boss.Name} ({unit}) -> {type.Name}");
            if (Combat.PetOf(hero.Entity, "cuong_thi") is { } pet) Combat.RemovePet(pet); // không để lại xác cũ cạnh xác boss sau
            Combat.Corpses.Clear();
            boss.DeathCorpseTimer = 0; // lượt trượt không để xác lại cho lượt sau
        }
        Engine.TimeScale = 1;
        return ok;
    }
}
#endif
