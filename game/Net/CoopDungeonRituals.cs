using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Ba nút dùng vật trong phụ bản: Triệu Hồi Sát Lục Quỷ Đế (67, lajys), Cắm Du Long Kiếm (68, zK8), Trận Pháp Thạch Cổ (69, xnhq).
/// Luật và số liệu ở Core/DungeonRituals.cs.
/// </summary>
public partial class CoopNetworkManager
{
    private const string SwordAltarMechanic = "tang_kiem_ngu_hanh", StoneFormationMechanic = "tvtc_ai4_ngu_hon_thach";
    private const double RitualRange = 8;
    private static readonly (double x, double z) HuyetHonThach = (-9344 / 64.0, -8704 / 64.0), TranPhapThachCo = (4159.2 / 64, -24723.5 / 64);

    private SwordAltarRitual _swordAltar = new();
    private StoneFormation _stoneFormation = new();

    private void ResetDungeonRituals()
    {
        _swordAltar = new();
        _stoneFormation = new();
    }

    /// <summary>SzA là số chung của cả trận; ở đây nằm trong hồ sơ của chủ phòng nên còn nguyên qua các lần chơi.</summary>
    private ProgressionState? SatLucOwner => Sessions.TryGetValue(1, out var host) ? host.Progression : null;

    private void OnKillGainSatLuc(CombatEntity mob)
    {
        if (mob.IsStaticDummy || SatLucOwner is not { } p) return;
        SatLucRules.OnKill(p, mob.IsBoss, mob.Id.StartsWith("elite_") || mob.Name.StartsWith(MobRespawnRules.EliteNamePrefix));
    }

    private bool InStage(PlayerSession s, string mechanic) =>
        ActiveDungeon is { IsCompleted: false, IsFailed: false, WaitingForNextStage: false } d
        && d.CurrentStage?.MechanicType == mechanic && s.ZoneId == ActiveDungeonZoneId;

    private static bool Near(PlayerSession s, double x, double z) => double.Hypot(s.Entity.X - x, s.Entity.Z - z) <= RitualRange;

    private RepeatableResult UseDungeonRitual(PlayerSession s, RepeatableQuestEnv env, string opt, string npcUnit)
    {
        bool ok = opt switch
        {
            "67" => SummonSatLuc(s, env),
            "68" => InsertSword(s, env, npcUnit),
            _ => StartStoneFormation(s, env),
        };
        return env.Done(ok);
    }

    private bool InsertSword(PlayerSession s, RepeatableQuestEnv env, string npcUnit)
    {
        var altar = SwordAltarRitual.Altars.FirstOrDefault(a => a.UnitId == npcUnit);
        if (altar.UnitId == null || !InStage(s, SwordAltarMechanic)) { env.Say("Chỉ cắm được Du Long Kiếm ở ải 5 Tàng Kiếm Sơn Trang!"); return false; }
        if (!Near(s, altar.X / 64, -altar.Y / 64)) { env.Say("Hãy đến gần kiếm đài."); return false; }
        if (_swordAltar.Insert(altar.Element) is not { } correct) { env.Say("Đã cắm đủ 5 Du Long Kiếm!"); return false; }

        int left = SwordAltarRitual.Swords - _swordAltar.Inserted;
        var boss = AliveDungeonBoss();
        if (correct)
            BroadcastChatAll("[Tàng Kiếm]", $"Du Long Kiếm đã được cắm đúng vị trí, còn lại {left} kiếm!");
        else
        {
            if (boss != null)
            {
                boss.BaseStats.NgoaiCong *= SwordAltarRitual.WrongAttackMult;
                boss.BaseStats.NoiKich *= SwordAltarRitual.WrongAttackMult;
                boss.BaseStats.MienDichPct += SwordAltarRitual.WrongDamageImmunity;
            }
            BroadcastChatAll("[Tàng Kiếm]", $"Du Long Kiếm đã cắm sai vị trí, sức mạnh của Đại Trưởng Lão sẽ tăng thêm, còn lại {left} kiếm!");
        }
        if (_swordAltar.Released)
        {
            if (boss != null)
            {
                boss.Invulnerable = false;
                boss.Paused = false;
            }
            BroadcastChatAll("[Tàng Kiếm]", "Đại Trưởng Lão bắt đầu tấn công!");
        }
        Godot.GD.Print($"[RITUAL] altar={npcUnit} correct={correct} inserted={_swordAltar.Inserted} wrong={_swordAltar.Wrong}");
        env.Say(correct ? "Cắm kiếm đúng vị trí." : "Cắm kiếm sai vị trí!");
        return true;
    }

    private CombatEntity? AliveDungeonBoss() =>
        Mobs.Where(kv => kv.Key.StartsWith("dg_boss_") && kv.Value.entity.IsAlive).Select(kv => kv.Value.entity).FirstOrDefault();

    /// <summary>PauseUnit + SetUnitInvulnerable: Đại Trưởng Lão đứng yên, bất tử tới khi cắm đủ kiếm.</summary>
    private void SealSwordAltarBoss()
    {
        if (AliveDungeonBoss() is not { } boss) return;
        boss.Invulnerable = true;
        boss.Paused = true;
    }

    private void DrawSword(CombatEntity sword, DungeonStageDef stg)
    {
        var element = _swordAltar.Draw(_rng);
        for (int i = 0; i < 5; i++)
        {
            string id = SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n05Q", sword.X, sword.Z, 4.0, "drop_tk_mob", "dg_add_");
            if (Mobs.TryGetValue(id, out var guard)) guard.entity.BaseStats.Element = element;
        }
        string order = string.Join(" → ", _swordAltar.Order.Select(UiTextFormatter.Element));
        BroadcastChatAll("[Tàng Kiếm]", $"Thứ tự rút kiếm: {order}");
        if (_swordAltar.Order.Count == SwordAltarRitual.Swords)
            BroadcastChatAll("[Tàng Kiếm]", "Đã rút đủ 5 Ngũ Hành Kiếm, có thể vào cắm kiếm ở kiếm đài bên trong!");
    }

    private bool StartStoneFormation(PlayerSession s, RepeatableQuestEnv env)
    {
        if (!InStage(s, StoneFormationMechanic)) { env.Say("Trận Pháp Thạch Cổ chỉ dùng được ở ải 4 Thư Viện Thạch Cổ!"); return false; }
        if (!Near(s, TranPhapThachCo.x, TranPhapThachCo.z)) { env.Say("Hãy đến gần Trận Pháp Thạch Cổ."); return false; }
        if (!_stoneFormation.Start()) { env.Say("Trận Pháp Thạch Cổ đã phát động!"); return false; }
        BroadcastChatAll("[Thư Viện Thạch Cổ]", "Trận Pháp Thạch Cổ phát động, mỗi 6 giây sẽ tạo ra một Ngự Hồn Thạch. Không để quá 3 viên cùng lúc!");
        env.Say("Trận Pháp Thạch Cổ đã phát động.");
        return true;
    }

    private void TickStoneFormation(double dt, DungeonStageDef stg)
    {
        var step = _stoneFormation.Tick(dt);
        if (step == StoneFormation.Step.None || ActiveDungeon == null) return;
        SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n07K", stg.MobCenterX ?? ActiveDungeon.Def.EntryX, stg.MobCenterZ ?? ActiveDungeon.Def.EntryZ,
            stg.MobSpreadRadius, "drop_tvtc_mob", "dg_add_");
        if (StoneFormation.Failed(CountAliveDungeonMobs("dg_add_")))
        {
            ActiveDungeon.FailByWipe();
            FailDungeon("Số lượng Ngự Hồn Thạch lớn hơn 3, vượt ải thất bại!");
            return;
        }
        if (step != StoneFormation.Step.SpawnAndBoss) return;
        BroadcastChatAll("[Thư Viện Thạch Cổ]", "Tổ đội vượt qua Trận Pháp Thạch Cổ, tiếp tục đánh bại Tư Mã Nhạn Nam!");
        ActiveDungeon.SetSummonedBoss(true);
        SpawnCurrentDungeonStageBoss(ActiveDungeonZoneId);
    }
}
