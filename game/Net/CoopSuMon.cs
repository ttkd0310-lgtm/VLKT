using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Sư Môn phía host: chọn nhiệm vụ, đi nhanh tới bãi quái / về Chưởng Môn, Tinh Anh nhiệm vụ và chung tiến độ khi đi nhóm.</summary>
public partial class CoopNetworkManager
{
    private const string SuMonElitePrefix = "smelite_";
    private const double SuMonEliteSpawnRange = 45, SuMonEliteLeash = 120, SuMonEliteCheckSeconds = 2;

    /// <summary>Tinh Anh nhiệm vụ đang sống → người chơi nó được gọi ra cho.</summary>
    private readonly Dictionary<string, long> _suMonElites = new();
    private double _suMonEliteTimer;
    private int _suMonEliteSeq;

    // ---- Nhận nhiệm vụ ----

    private string ActionSuMonPick(PlayerSession s, int index)
    {
        var res = SuMonRules.Choose(BuildRepeatableEnv(s), index);
        if (res.Ok) OnAudioEvent?.Invoke("quest_new");
        return res.Message;
    }

    private List<string> PartySuMonTargets(PlayerSession self) => Sessions.Values
        .Where(p => p != self && p.Progression.Repeatable is { SuMonActive: true, SuMonRemaining: > 0 })
        .Select(p => SuMonRules.TargetUnit(p.Progression.Repeatable)).ToList();

    /// <summary>Boss theo lịch chỉ tính khi đang sống; boss đặt sẵn vừa bị hạ vẫn tính vì sẽ hồi sinh.</summary>
    private bool SuMonBossPresent(string unitId) => Mobs.Values.Any(m => m.zoneId == "world" && m.entity.UnitTypeId == unitId
        && (m.entity.IsAlive || m.entity.RespawnSeconds < 600));

    // ---- Ghi nhận hạ quái ----

    /// <summary>Người hạ và đồng đội còn sống trong tầm chia kinh nghiệm đang có cùng mục tiêu đều được tính.</summary>
    private void RecordSuMonKill(PlayerSession killer, CombatEntity mob)
    {
        foreach (var s in KillExperienceReceivers(killer, mob))
            if (SuMonRules.OnKill(BuildRepeatableEnv(s), mob.UnitTypeId, mob.IsElite) is { } msg)
                SendSystemMsgToPeer(s.PeerId, msg);
    }

    // ---- Đi nhanh ----

    private bool TrySuMonTravel(PlayerSession s, bool toMaster, out string message)
    {
        var st = s.Progression.Repeatable;
        if (s.ReturnScroll != null) { message = "Đang di chuyển."; return false; }
        if (!CanBeginReturn(s) || BusyWithWork(s)) { message = "Không thể di chuyển lúc này."; return false; }
        if (!toMaster && (!st.SuMonActive || st.SuMonRemaining <= 0)) { message = "Bạn không có mục tiêu Sư Môn nào cần tìm."; return false; }

        string? unit = toMaster ? SuMonTravel.MasterOf(s.Entity.SectId) : SuMonRules.TargetUnit(st);
        if (unit == null) { message = "Bạn chưa gia nhập môn phái nào."; return false; }
        var targets = toMaster ? _suMonMasterPos.GetValueOrDefault(unit) ?? new() : SuMonTargetPositions(unit);
        string name = toMaster ? Content.NpcCatalog.FindNpc(unit, null)?.Name ?? "Chưởng Môn" : JassUnitName(unit);
        if (targets.Count == 0) { message = $"{name} hiện không có trên bản đồ."; return false; }

        if (Pathing == null) { message = "Bản đồ chưa sẵn sàng."; return false; }
        bool inDungeon = ActiveDungeon != null && s.ZoneId == ActiveDungeonZoneId;
        if (SuMonTravel.Find(Pathing, (s.Entity.X, s.Entity.Z), targets, SuMonTravel.StopsWith(_mapPortals), !inDungeon,
                toMaster ? 2 : SuMonTravel.StopShort) is var (route, runTo))
        {
            if (route.Stop is not { } stop)
            {
                Combat?.InterruptChannel(s.Entity);
                s.AutoAttackTargetMobId = "";
                s.AttackMoveDest = null;
                s.PendingMove = null;
                SuMonRunTo(s, runTo);
                message = $"Đang chạy tới {name}.";
                return true;
            }
            BeginReturn(s, new TownScroll(toMaster ? "Sư môn" : name, stop.X, stop.Z), SuMonTravel.CastSeconds);
            s.ReturnRunTo = runTo;
            message = $"Xa Phu đưa bạn tới {name} sau {SuMonTravel.CastSeconds:0} giây.";
            return true;
        }
        message = $"Không tìm được đường tới {name}.";
        return false;
    }

    /// <summary>Chạy theo đường A* có ngân sách lớn hơn lệnh đi bằng chuột.</summary>
    private void SuMonRunTo(PlayerSession s, (double X, double Z) goal)
    {
        if (Pathing == null || !SuMonTravel.TryPath(Pathing, (s.Entity.X, s.Entity.Z), goal, out var path, SuMonTravel.DeepPathNodes)) return;
        _portalPendingGoal.Remove(s.PeerId);
        s.TargetMovePos = new Godot.Vector3((float)goal.X, 0, (float)goal.Z);
        s.StuckTimer = 0;
        s.MoveWaypoints.Clear();
        foreach (var pt in path) s.MoveWaypoints.Enqueue(pt);
        s.HasMoveOrder = true;
    }

    /// <summary>Vị trí mục tiêu: con đang sống trước, không có thì chỗ hồi sinh.</summary>
    private List<(double X, double Z)> SuMonTargetPositions(string unitId)
    {
        var all = Mobs.Values.Where(m => m.zoneId == "world" && m.entity.UnitTypeId == unitId && !m.entity.Id.StartsWith(SuMonElitePrefix)).ToList();
        var alive = all.Where(m => m.entity.IsAlive).ToList();
        return (alive.Count > 0 ? alive : all.Where(m => m.entity.RespawnSeconds < 600)).Select(m => (m.entity.HomeX, m.entity.HomeZ)).ToList();
    }

    private readonly Dictionary<string, List<(double X, double Z)>> _suMonMasterPos = new();

    private void IndexSuMonMasters(IEnumerable<VLKT.World.SpawnEntry> npcs)
    {
        _suMonMasterPos.Clear();
        foreach (var g in npcs.GroupBy(n => n.UnitId))
            _suMonMasterPos[g.Key] = g.Select(n => ((double X, double Z))WorldLayout.Map(n.X / 64.0, -n.Y / 64.0)).ToList();
    }

    // ---- Tinh Anh nhiệm vụ ----

    private void TickSuMonElites(double delta)
    {
        _suMonEliteTimer -= delta;
        if (_suMonEliteTimer > 0) return;
        _suMonEliteTimer = SuMonEliteCheckSeconds;

        foreach (var (id, peer) in _suMonElites.ToList())
        {
            if (!Mobs.TryGetValue(id, out var m)) { _suMonElites.Remove(id); continue; }
            var e = m.entity;
            bool wanted = Sessions.TryGetValue(peer, out var owner) && SuMonRules.NeedsElite(owner.Progression.Repeatable)
                && SuMonRules.TargetUnit(owner.Progression.Repeatable) == e.UnitTypeId
                && double.Hypot(owner.Entity.X - e.X, owner.Entity.Z - e.Z) <= SuMonEliteLeash;
            bool untouched = e.CurrentHp >= e.GetEffectiveStats().MaxHp * 0.999;
            if (e.IsAlive ? !wanted && untouched : e.DeathCorpseTimer <= 0) { Mobs.Remove(id); _suMonElites.Remove(id); }
        }
        foreach (var s in Sessions.Values)
            if (!s.Death.IsDead && SuMonRules.NeedsElite(s.Progression.Repeatable) && !_suMonElites.ContainsValue(s.PeerId))
                SpawnSuMonElite(s);
    }

    private void SpawnSuMonElite(PlayerSession s)
    {
        string unit = SuMonRules.TargetUnit(s.Progression.Repeatable);
        var src = Mobs.Values.Where(m => m.zoneId == "world" && m.entity.UnitTypeId == unit && m.entity.Id.StartsWith("creep_") && m.entity.IsAlive)
            .Select(m => m.entity)
            .Where(e => double.Hypot(e.HomeX - s.Entity.X, e.HomeZ - s.Entity.Z) <= SuMonEliteSpawnRange)
            .MinBy(e => double.Hypot(e.HomeX - s.Entity.X, e.HomeZ - s.Entity.Z));
        if (src == null) return;   // chưa tới bãi quái

        var elite = BuildMobEntity($"{SuMonElitePrefix}{unit}_{_suMonEliteSeq++}", new VLKT.World.SpawnEntry
        {
            UnitId = unit, Name = src.Name, Level = src.Level, FacingDeg = (float)src.FacingDeg,
            X = (float)((src.HomeX + 1.5) * 64.0), Y = (float)(-(src.HomeZ + 1.5) * 64.0)
        }, isPreplacedBoss: false);
        // Cùng hệ số với Tinh Anh hồi sinh của map gốc (zzl).
        elite.Name = MobRespawnRules.EliteNamePrefix + elite.Name;
        elite.IsElite = true;
        elite.BaseStats.MaxHp *= MobRespawnRules.EliteHpMult;
        elite.BaseStats.NgoaiCong *= MobRespawnRules.EliteAttackMult;
        elite.BaseStats.NoiKich *= MobRespawnRules.EliteAttackMult;
        elite.BaseStats.NgoaiPhong *= MobRespawnRules.EliteDefenseMult;
        elite.BaseStats.NoiPhong *= MobRespawnRules.EliteDefenseMult;
        elite.CurrentHp = elite.GetEffectiveStats().MaxHp;
        elite.RespawnSeconds = double.MaxValue;
        Mobs[elite.Id] = (elite, BuildMobAi(unit), "world", 0.0);
        _suMonElites[elite.Id] = s.PeerId;
    }
}
