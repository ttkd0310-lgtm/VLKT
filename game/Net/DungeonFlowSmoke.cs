#if DEBUG
using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    /// <summary>dungeon-smoke: mở từng phụ bản có luật thời gian, rương, quái ra lẻ hoặc luật thua riêng và tua đồng hồ để kiểm tra.</summary>
    internal bool RunDungeonFlowSmoke(PlayerSession hero)
    {
        bool ok = true;
        void Check(string name, bool pass) { ok &= pass; GD.Print($"[FlowSmoke] {(pass ? "PASS" : "FAIL")} {name}"); }
        void Open(string id, int stage) { ActionLeaveDungeon(hero.PeerId); GD.Print("[FlowSmoke] " + ActionStartDungeon(hero.PeerId, id, stage - 1)); }
        void Skip(double s) { for (double t = 0; t < s && ActiveDungeon is { IsFailed: false }; t += 0.5) TickDungeonMechanics(0.5); }
        int Alive(string unit) => Mobs.Values.Count(m => m.entity.IsAlive && m.entity.UnitTypeId == unit && m.zoneId == ActiveDungeonZoneId);
        void KillAll(string prefix)
        {
            foreach (var e in Mobs.Values.Where(m => m.entity.IsAlive && m.entity.Id.StartsWith(prefix)).Select(m => m.entity).ToList())
                Combat!.Sink.Apply(hero.Entity, e, 1e15, "");
        }

        EnsureCombatWorld();
        hero.IsDebugTestMode = true;
        hero.Entity.BaseStats.MaxHp = hero.Entity.CurrentHp = 1e12;

        Open("tang_kiem", 1);
        Check($"Tàng Kiếm ải 1: 15 quái, rương có sẵn ({CountAliveDungeonMobs("dg_mob_")}, {Alive("n066")})", CountAliveDungeonMobs("dg_mob_") == 15 && Alive("n066") == 1);
        for (int i = 0; i < 2; i++) { KillAll("dg_mob_"); Skip(6); }
        Check($"đủ 20 thì ra boss, quái vẫn hồi sinh ({CountAliveDungeonMobs("dg_mob_")})", AliveDungeonBoss()?.UnitTypeId == "n05S" && CountAliveDungeonMobs("dg_mob_") == 15);
        KillAll("dg_boss_");
        Check("hạ boss thì qua ải, rương không bị dọn", ActiveDungeon!.WaitingForNextStage && Alive("n066") == 1);
        Open("tang_kiem", 6);
        Check($"mê cung chỉ có 5 rương ({Alive("n066")})", Alive("n066") == 5 && CountAliveDungeonMobs("dg_mob_") + CountAliveDungeonMobs("dg_add_") == 0);

        Open("quang_minh_dinh", 2);
        Check("Quang Minh ải 2: 6 giây đầu trống", CountAliveDungeonMobs("dg_add_") == 0 && AliveDungeonBoss() == null);
        Skip(6.5);
        Check($"sau 6 giây ra 10 quái và boss ({CountAliveDungeonMobs("dg_add_")})", CountAliveDungeonMobs("dg_add_") == 10 && AliveDungeonBoss()?.UnitTypeId == "n0ET");

        Open("luong_son_bac", 2);
        Check("Lương Sơn đợt cọp: chờ 10 giây", CountAliveDungeonMobs("dg_mob_") == 0);
        Skip(10.5);
        Check("ra 10 cọp", CountAliveDungeonMobs("dg_mob_") == 10);
        KillAll("dg_mob_");
        Check("hạ đủ thì qua đợt", ActiveDungeon!.WaitingForNextStage || ActiveDungeon.CurrentStageIndex > 1);

        Open("luong_son_bac", 7);
        void KillUnit(string unit) => Combat!.Sink.Apply(hero.Entity, Mobs.Values.First(m => m.entity.IsAlive && m.entity.UnitTypeId == unit).entity, 1e15, "");
        Skip(50);
        KillUnit("n07Y");
        Skip(1);
        Check("Lý Quỳ ngã sớm thì Lỗ Trí Thâm ra ngay", Alive("n07Z") == 1 && Alive("n080") == 0);
        Skip(230);
        Check("Lâm Xung chưa ra sau 231 giây", Alive("n080") == 0);
        KillUnit("n07Z");
        Skip(1);
        Check("cả hai ngã thì Lâm Xung ra ngay", Alive("n080") == 1);

        Open("tan_lang", 1);
        Check("Tần Lăng ải 1 có boss", AliveDungeonBoss() != null);
        KillAll("dg_mob_");
        Skip(839);
        Check("839 giây boss còn", AliveDungeonBoss() != null && ActiveDungeon is { IsFailed: false });
        Skip(2);
        Check("840 giây boss biến mất và thua", ActiveDungeon == null || ActiveDungeon.IsFailed);

        Open("nhat_pham_duong", 1);
        Check($"Nhất Phẩm: 5 Cổ Đỉnh, chưa có quái ({Alive("n0DL")}, {Alive("n0DJ")})", Alive("n0DL") == 5 && Alive("n0DJ") == 0);
        Skip(10);
        Check($"mỗi 5 giây một quái ({Alive("n0DJ")})", Alive("n0DJ") == 2);
        Skip(100);
        Check($"tối đa 16 ({Alive("n0DJ")})", Alive("n0DJ") == 16);
        var urn = Mobs.Values.First(m => m.entity.UnitTypeId == "n0DL").entity;
        (hero.Entity.X, hero.Entity.Z) = (urn.X, urn.Z);
        TickFixtureAura(1);
        Check("đứng gần Cổ Đỉnh bị làm chậm", hero.Entity.Buffs.ActiveBuffs.Any(b => b.Def.Id == "bi_to_thanh_phong"));
        for (int i = 0; i < 3 && !ActiveDungeon!.WaitingForNextStage && ActiveDungeon.CurrentStageIndex == 0; i++) { KillAll("dg_mob_"); Skip(80); }
        Check("hạ 30 thì qua ải, Cổ Đỉnh còn", (ActiveDungeon!.WaitingForNextStage || ActiveDungeon.CurrentStageIndex > 0) && Alive("n0DL") == 5);

        Open("yen_tiec_long_mon", 1);
        KillAll("dg_mob_");
        for (int i = 0; i < 20; i++) TickStageGather(0.5);
        Check($"Yến Tiệc: vượt đợt 1 ra 10 nguyên liệu cấp 5 ({GroundLoots.Keys.Count(k => k.StartsWith(StageGatherPrefix))})",
            GroundLoots.Values.Count(l => l.LootId.StartsWith(StageGatherPrefix) && l.DisplayName.EndsWith("cấp 5")) == 10);

        Open("mat_that_su_mon", 1);
        int golems = CountAliveDungeonMobs("dg_add_");
        KillAll("dg_add_");
        Check($"Mật Thất: 25 mộc nhân, hạ hết vẫn chưa kết thúc ({golems})", golems == 25 && ActiveDungeon is { IsCompleted: false, WaitingForNextStage: false });
        ActiveDungeon!.Tick(600);
        Check("đủ 600 giây thì kết thúc, không thua", ActiveDungeon.TimedOut && !ActiveDungeon.IsFailed);

        ActionLeaveDungeon(hero.PeerId);
        hero.Progression.YeuThapCleared = 2;
        hero.IsDebugTestMode = false;
        hero.Entity.Level = 150;
        hero.Entity.ChuyenSinh = 1;
        string refused = ActionStartDungeon(hero.PeerId, "cuu_tang_yeu_thap", 0);
        Check($"Yêu Tháp: CS1 bị từ chối ({refused})", ActiveDungeon == null);
        hero.Entity.ChuyenSinh = 12;
        GD.Print("[FlowSmoke] " + ActionStartDungeon(hero.PeerId, "cuu_tang_yeu_thap", 0));
        Check($"nối tiếp tầng 3 ({ActiveDungeon?.CurrentStageIndex + 1})", ActiveDungeon is { CurrentStageIndex: 2 } && Math.Abs(ActiveDungeon.RemainingSeconds - 600) < 1);
        KillAll("dg_boss_");
        Check("vượt tầng thì lưu tiến độ", hero.Progression.YeuThapCleared == 3);
        ActionLeaveDungeon(hero.PeerId);
        Check("rời phụ bản thì sạch quái", !Mobs.Keys.Any(k => k.StartsWith("dg_")));
        return ok;
    }
}
#endif