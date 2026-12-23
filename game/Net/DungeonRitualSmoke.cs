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
    /// ritual-smoke: chạy thật ba ải có vật dùng (kiếm đài, Trận Pháp Thạch Cổ, Huyết Hồn Thạch) và các nút NPC đổi bậc / nhận thưởng
    /// qua đúng đường máy khách gửi (event_npc).
    /// </summary>
    internal async Task<bool> RunDungeonRitualSmoke(PlayerSession hero)
    {
        bool ok = true;
        void Check(string name, bool pass) { ok &= pass; GD.Print($"[RitualSmoke] {(pass ? "PASS" : "FAIL")} {name}"); }
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        string Use(string opt, string unit = "") => ActionEventNpc(hero, opt, unit);
        void Go(double x, double z) { hero.Entity.X = x; hero.Entity.Z = z; }
        void Kill(CombatEntity e) => Combat!.Sink.Apply(hero.Entity, e, 1e15, "");
        int Alive(string unit) => Mobs.Values.Count(m => m.entity.IsAlive && m.entity.UnitTypeId == unit && m.zoneId == ActiveDungeonZoneId);

        EnsureCombatWorld();
        hero.IsDebugTestMode = true;
        hero.Entity.BaseStats.MaxHp = hero.Entity.CurrentHp = 1e12;
        hero.Entity.Invulnerable = true;

        // Tàng Kiếm ải 5
        GD.Print("[RitualSmoke] " + ActionStartDungeon(hero.PeerId, "tang_kiem", 4));
        var boss = AliveDungeonBoss();
        Check("Đại Trưởng Lão có mặt và bị phong ấn", boss is { UnitTypeId: "n05W", Invulnerable: true });
        double attack = boss!.BaseStats.NgoaiCong + boss.BaseStats.NoiKich;
        double hp = boss.CurrentHp, bx = boss.X, bz = boss.Z;
        Kill(boss);
        Check("đánh lúc phong ấn không mất máu", boss.IsAlive && boss.CurrentHp >= hp);
        foreach (var sword in Mobs.Values.Where(m => m.entity.UnitTypeId == "n060" && m.entity.IsAlive).Select(m => m.entity).ToList()) Kill(sword);
        Check($"rút 5 kiếm ra 25 thủ vệ ({Alive("n05Q")})", _swordAltar.Order.Count == 5 && Alive("n05Q") == 25);
        Check("thủ vệ mang đủ 5 hệ", Mobs.Values.Where(m => m.entity.UnitTypeId == "n05Q").Select(m => m.entity.BaseStats.Element).Distinct().Count() == 5);
        Go(boss.X, boss.Z);
        await Wait(1.5);
        Check("boss đứng yên khi người chơi ở gần", double.Hypot(boss.X - bx, boss.Z - bz) < 0.5);
        Go(0, 0);
        Check("cắm từ xa bị từ chối", Use("68", "n061").Contains("đến gần") && _swordAltar.Inserted == 0);
        for (int i = 0; i < 5; i++)
        {
            var want = i == 2 ? _swordAltar.Order[(i + 1) % 5] : _swordAltar.Order[i];   // lần thứ 3 cố ý sai
            var altar = SwordAltarRitual.Altars.First(a => a.Element == want);
            Go(altar.X / 64, -altar.Y / 64);
            Use("68", altar.UnitId);
        }
        Check("sai một lần: công ×1,3, miễn thương +10%", _swordAltar.Wrong == 1
            && Math.Abs((boss.BaseStats.NgoaiCong + boss.BaseStats.NoiKich) / attack - 1.3) < 1e-6 && Math.Abs(boss.BaseStats.MienDichPct - 0.1) < 1e-9);
        Check("cắm đủ thì giải ấn", !boss.Invulnerable && !boss.Paused);
        GD.Print($"[RitualSmoke] đài kiếm cách boss {double.Hypot(hero.Entity.X - bx, hero.Entity.Z - bz):0.0} m, tầm phát hiện {Mobs[boss.Id].ai.AggroRange:0.0} m");
        Go(bx + 5, bz);
        await Wait(1.5);
        Check("giải ấn xong thì boss đuổi người chơi", double.Hypot(boss.X - bx, boss.Z - bz) > 0.5);
        Kill(boss);
        Check("hạ boss thì qua ải", ActiveDungeon!.WaitingForNextStage || ActiveDungeon.CurrentStageIndex > 4);

        // Thư Viện Thạch Cổ ải 4
        ActionLeaveDungeon(hero.PeerId);
        GD.Print("[RitualSmoke] " + ActionStartDungeon(hero.PeerId, "thu_vien_thach_co", 3));
        await Wait(7);
        Check("chưa khởi động thì chưa có đá", Alive("n07K") == 0 && AliveDungeonBoss() == null);
        Go(TranPhapThachCo.x, TranPhapThachCo.z);
        GD.Print("[RitualSmoke] " + Use("69", "n07T"));
        await Wait(6.5);
        Check($"6 giây đầu có 1 đá ({Alive("n07K")})", Alive("n07K") == 1);
        for (int w = 2; w <= 14; w++) TickStoneFormationStep();
        Check("đợt 14 chưa có boss", AliveDungeonBoss() == null && !ActiveDungeon!.IsFailed);
        TickStoneFormationStep();
        Check("đợt 15 ra Tư Mã Nhạn Nam", AliveDungeonBoss()?.UnitTypeId == "n07Q" && ActiveDungeon!.BossSpawned);
        Kill(AliveDungeonBoss()!);
        Check("hạ boss thì qua ải", ActiveDungeon!.WaitingForNextStage || ActiveDungeon.CurrentStageIndex > 3);
        void TickStoneFormationStep()
        {
            foreach (var st in Mobs.Values.Where(m => m.entity.UnitTypeId == "n07K" && m.entity.IsAlive).Select(m => m.entity).ToList()) Kill(st);
            TickStoneFormation(StoneFormation.IntervalSeconds, ActiveDungeon!.CurrentStage!);
        }

        // Quỷ Môn Hồi Lang: khu mở ngoài bản đồ chung
        ActionLeaveDungeon(hero.PeerId);
        GD.Print("[RitualSmoke] " + ActionStartDungeon(hero.PeerId, "quy_mon_hoi_lang", 0));
        CombatEntity? Zone(string unit) => Mobs.Values.Where(m => m.entity.IsAlive && m.entity.UnitTypeId == unit && m.zoneId == "world").Select(m => m.entity).FirstOrDefault();
        int ZoneCount(string unit) => Mobs.Values.Count(m => m.entity.IsAlive && m.entity.UnitTypeId == unit && m.zoneId == "world");
        Check("vào khu mở, không tạo lượt phụ bản", ActiveDungeon == null && ZoneSpace.IsOverworld(hero.ZoneId));
        Check($"14 Oán Linh, 16 Đao Binh ({ZoneCount("n0BM")}/{ZoneCount("n0BN")})", ZoneCount("n0BM") == 14 && ZoneCount("n0BN") == 16);
        hero.Progression.SatLucChiKhi = 0;
        Kill(Zone("n0BM")!);
        Check("hạ một quái được 1 đạo (2 nửa)", hero.Progression.SatLucChiKhi == 2);
        Go(HuyetHonThach.x, HuyetHonThach.z);
        Check("chưa đủ thì không gọi được", Use("67", "n0BU").Contains("Cần 300") && Zone("n0BQ") == null);
        hero.Progression.SatLucChiKhi = 600;
        Use("67", "n0BU");
        Check("đủ 300 đạo gọi được, khí về 0", Zone("n0BQ") != null && hero.Progression.SatLucChiKhi == 0);
        TickQuyMon(SatLucRules.BossLifetimeSeconds);
        Check("quá 10 phút thì biến mất, đèn 3 chưa sáng", Zone("n0BQ") == null && !_quyMon.Lamps[2]);
        await Wait(10.5);
        Check($"quái hồi sinh sau 10 giây ({ZoneCount("n0BM")})", ZoneCount("n0BM") == 14);
        hero.Progression.SatLucChiKhi = 600;
        Go(HuyetHonThach.x, HuyetHonThach.z);
        Use("67", "n0BU");
        int before = hero.Progression.HiepNghia;
        Kill(Zone("n0BQ")!);
        Check("gọi lại và hạ thì đèn 3 sáng", _quyMon.Lamps[2]);
        GD.Print($"[RitualSmoke] hiệp nghĩa {before} -> {hero.Progression.HiepNghia}");

        // Nút NPC
        hero.Inventory.Bag.Clear();
        hero.Inventory.Gold = 5000;
        hero.Inventory.AddItem(Content.NpcCatalog.GetShopSlot(308)!.OutputItemId, 1, false);   // Phá Quân mua ở cửa hàng
        hero.Inventory.AddItem(EquipmentEnhanceLogic.StoneTinhThachId, 35, true);
        foreach (var (item, qty) in EventNpcRules.ChienCuong.Materials) hero.Inventory.AddItem(ResolveJassItem(item)!, qty, true);
        hero.Progression.CraftResources[EventNpcRules.OreTier10] = hero.Progression.CraftResources[EventNpcRules.WoodTier10] = 30;
        GD.Print("[RitualSmoke] " + Use("83"));
        Check("Phá Quân mua ở cửa hàng lên Chiến Cuồng", hero.Inventory.Bag.Any(i => i.ItemId == "map_equip_7501") && hero.Inventory.Gold == 4000);
        GD.Print("[RitualSmoke] " + Use("112"));
        Check("mua Tinh Khắc đúng môn phái", hero.Inventory.Bag.Any(i => i.ItemId == $"map_equip_{NpcServiceRewards.TinhKhacWeaponOf(BranchIndex(hero))}"));

        // Bảng TAB
        foreach (int slot in Enumerable.Range(1, 10))
            Check($"ô hoạt động {slot}: {ActivityRemaining(slot)}", ActivityRemaining(slot) is { Seconds: > 0 });
        return ok;
    }
}
#endif
