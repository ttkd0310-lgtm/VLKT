using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Quỷ Môn Hồi Lang ngoài bản đồ chung: luật và đồng hồ ở <see cref="QuyMonZone"/>, ở đây chỉ sinh, xóa và trả thưởng.</summary>
public partial class CoopNetworkManager
{
    private const string QuyMonId = "quy_mon_hoi_lang";
    private readonly QuyMonZone _quyMon = new();
    /// <summary>Quái sự kiện đang có mặt và số giây còn lại (vô hạn nếu ở tới khi bị hạ).</summary>
    private readonly Dictionary<string, double> _quyMonLife = new();
    private double _quyMonWander;

    /// <summary>Khu mở: đưa riêng người bấm tới cổng khu, không tạo lượt phụ bản và không kéo cả đội.</summary>
    private string EnterOpenZone(PlayerSession s, DungeonDefinition def)
    {
        if (!new DungeonInstance(def).CanEnter(s.Entity, out string reason, bypassRequirements: s.IsDebugTestMode))
            return $"Chưa đủ điều kiện vào {def.Name}: {reason}";
        MoveSessionTo(s, "toan_map", def.EntryX, def.EntryZ, def.Name);
        ClearEmptyDungeon();
        return $"Đã tới {def.Name}.";
    }

    private void TickQuyMon(double dt)
    {
        if (!IsHost || Content?.Dungeons.ContainsKey(QuyMonId) != true) return;
        foreach (var id in _quyMonLife.Keys.ToList())
        {
            if (!Mobs.TryGetValue(id, out var m)) { _quyMonLife.Remove(id); continue; }
            if (!m.entity.IsAlive)
            {
                if (m.entity.DeathCorpseTimer <= 0) { Mobs.Remove(id); _quyMonLife.Remove(id); }
                continue;
            }
            if ((_quyMonLife[id] -= dt) > 0) continue;
            Mobs.Remove(id);
            _quyMonLife.Remove(id);
            _quyMon.OnExpired(m.entity.UnitTypeId);
            BroadcastChatAll("[Quỷ Môn Hồi Lang]", $"{m.entity.Name} biến mất!");
        }
        WanderThiQuy(dt);
        RunQuyMonEvents(_quyMon.Tick(dt));
    }

    private void RunQuyMonEvents(IEnumerable<QuyMonEvent> events)
    {
        foreach (var e in events)
        {
            if (e.Kind == QuyMonEventKind.Announce) BroadcastChatAll("[Quỷ Môn Hồi Lang]", e.Text);
            else SpawnQuyMonUnit(e.UnitId, e.LifetimeSeconds);
        }
    }

    private void SpawnQuyMonUnit(string unit, double lifetime)
    {
        bool boss = QuyMonZone.BossPosition(unit) is not null;
        var (x, z) = QuyMonZone.BossPosition(unit) ?? RandomQuyMonPoint();
        var sp = new VLKT.World.SpawnEntry { UnitId = unit, X = (float)(x * 64), Y = (float)(-z * 64), FacingDeg = 270 };
        var ent = BuildMobEntity($"wb_{unit}_{_wbSeq++}", sp, isPreplacedBoss: boss);
        ent.RespawnSeconds = double.MaxValue;
        var def = Content.Dungeons[QuyMonId];
        if (boss) ent.DropTableId = def.Stages[QuyMonZone.StageOf(unit) - 1].DropTableId;
        else
        {
            // z8h(u, 5, 0): quái sự kiện dùng bậc nền 5 như quái phụ bản, không phải chỉ số quái ngoài trời.
            MobCatalog.TryGetValue(unit, out var cat);
            ent.BaseStats = DungeonMobStats.BuildMob(cat, def, def.Stages[1], 0, false, ent.BaseStats.Element);
            ent.CurrentHp = ent.BaseStats.MaxHp;
        }
        Mobs[ent.Id] = (ent, BuildMobAi(unit), "world", 0.0);
        _quyMonLife[ent.Id] = lifetime > 0 ? lifetime : double.PositiveInfinity;
        if (boss) BroadcastChatAll("[Quỷ Môn Hồi Lang]", $"{ent.Name} xuất hiện!");
        GD.Print($"[QuyMon] spawn={ent.Id} x={ent.X:F1} z={ent.Z:F1} life={lifetime:F0}");
    }

    private (double x, double z) RandomQuyMonPoint() =>
        (QuyMonZone.WanderX + (_rng.NextDouble() - .5) * QuyMonZone.WanderWidth, QuyMonZone.WanderZ + (_rng.NextDouble() - .5) * QuyMonZone.WanderDepth);

    /// <summary>hH5z7: cứ 5 giây Thi Quỷ nhận lệnh đi tới một điểm ngẫu nhiên khác.</summary>
    private void WanderThiQuy(double dt)
    {
        if ((_quyMonWander += dt) < QuyMonZone.WanderSeconds) return;
        _quyMonWander = 0;
        foreach (var id in _quyMonLife.Keys)
            if (Mobs.TryGetValue(id, out var m) && m.entity is { IsAlive: true, UnitTypeId: QuyMonZone.ThiQuy })
            {
                var (x, z) = RandomQuyMonPoint();
                (m.entity.HomeX, m.entity.HomeZ) = ResolveWalkablePos(x, z);
                m.ai.HealOnReturnHome = false;
            }
    }

    /// <summary>zXW: tiến trình đèn, và phần thưởng của thủ lĩnh cho mọi người đang ở trong khu. Trả về true nếu là quái sự kiện của khu.</summary>
    private bool OnQuyMonKilled(PlayerSession killer, CombatEntity mob)
    {
        RunQuyMonEvents(_quyMon.OnKill(mob.UnitTypeId));
        if (!_quyMonLife.ContainsKey(mob.Id)) return false;
        int stage = QuyMonZone.StageOf(mob.UnitTypeId);
        if (stage == 0) return true;

        var def = Content.Dungeons[QuyMonId];
        var members = Sessions.Values.Where(p => ZoneSpace.IsOverworld(p.ZoneId) && QuyMonZone.Contains(p.Entity.X, p.Entity.Z)).ToList();
        var run = new DungeonInstance(def, 0);
        run.JumpToStage(stage - 1);
        GrantStageClear(run, members, killer, mob.UnitTypeId);
        foreach (var p in members)
        {
            if (DungeonRewards.Manual(mob.UnitTypeId, p.Entity.ChuyenSinh, def.ReqChuyenSinh) is int book && ResolveJassItem(book) is { } id)
            {
                DungeonRewards.Give(p.Inventory, id);
                SendSystemMsgToPeer(p.PeerId, $"Nhận được {Content.Items[id].Name}.");
            }
            if (mob.UnitTypeId != QuyMonZone.LaThien) continue;
            p.Progression.DungeonClears++;
            foreach (var q in p.Quests)
                if (Content.Quests.TryGetValue(q.QuestId, out var qDef)) q.RecordEvent("dungeon", QuyMonId, qDef);
        }
        PushAllPlayerStates();
        return true;
    }

    private bool SummonSatLuc(PlayerSession s, RepeatableQuestEnv env)
    {
        if (!ZoneSpace.IsOverworld(s.ZoneId) || !Near(s, HuyetHonThach.x, HuyetHonThach.z)) { env.Say("Hãy đến gần Huyết Hồn Thạch ở Quỷ Môn Hồi Lang."); return false; }
        if (_quyMon.SatLucPresent) { env.Say("Sát Lục Quỷ Đế đang có mặt!"); return false; }
        if (SatLucOwner is not { } p || _quyMon.SummonSatLuc(p) is not { } spawn)
        {
            env.Say($"Cần 300 đạo sát lục chi khí! (đang có {(SatLucOwner?.SatLucChiKhi ?? 0) / 2})");
            return false;
        }
        RunQuyMonEvents(new[] { spawn });
        env.Say("Đã triệu hồi Sát Lục Quỷ Đế.");
        return true;
    }
}
