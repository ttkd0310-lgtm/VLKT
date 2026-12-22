using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Nhiệm vụ cốt truyện (JASS z_y / zfx / zfw): chạy cây lệnh trong Core/StoryQuests.cs cho người chơi,
/// quản lý boss nhiệm vụ triệu hồi (biến toàn cục kiểu Sz0, m7: sống 300 giây hoặc tới khi bị hạ).
/// </summary>
public partial class CoopNetworkManager
{
    private readonly Dictionary<string, (string MobId, double Left)> _storySpawns = new();

    private bool StorySpawnAlive(string global) =>
        _storySpawns.TryGetValue(global, out var sp) && Mobs.TryGetValue(sp.MobId, out var m) && m.entity.IsAlive;

    private bool SpawnStoryBoss(string fn)
    {
        if (Content.Story?.Spawns.TryGetValue(fn, out var def) != true) return false;
        if (_storySpawns.TryGetValue(def!.Global, out var old) && Mobs.TryGetValue(old.MobId, out var om) && om.entity.IsAlive)
            Mobs.Remove(old.MobId);
        var sp = new VLKT.World.SpawnEntry
        {
            UnitId = def.Unit, Name = JassUnitName(def.Unit), X = (float)def.X, Y = (float)def.Y, FacingDeg = (float)def.Facing,
            Level = Content.Mobs.Values.FirstOrDefault(m => m.RawUnitId == def.Unit)?.Level ?? 1
        };
        var boss = BuildMobEntity($"story_{def.Unit}_{_wbSeq++}", sp, isPreplacedBoss: true);
        boss.RespawnSeconds = double.MaxValue;
        Mobs[boss.Id] = (boss, BuildMobAi(def.Unit), "world", 0.0);
        _storySpawns[def.Global] = (boss.Id, def.Seconds);
        Godot.GD.Print($"[STORY] triệu hồi {boss.Name} ({fn}) tại {def.X:F0},{def.Y:F0}");
        return true;
    }

    /// <summary>pts9 / yDtv...: mỗi giây trừ 1, hết giờ hoặc chết thì xóa và trả biến toàn cục về null.</summary>
    private void TickStorySpawns(double delta)
    {
        foreach (var (g, (id, left)) in _storySpawns.ToList())
        {
            if (!Mobs.TryGetValue(id, out var m)) { _storySpawns.Remove(g); continue; }
            if (!m.entity.IsAlive)
            {
                if (m.entity.DeathCorpseTimer <= 0) { Mobs.Remove(id); _storySpawns.Remove(g); }
                continue;
            }
            double now = left - delta;
            if (now <= 0) { Mobs.Remove(id); _storySpawns.Remove(g); continue; }
            _storySpawns[g] = (id, now);
        }
    }

    private StoryWorld BuildStoryWorld(PlayerSession s, CombatEntity? killed) => new()
    {
        Spawn = SpawnStoryBoss,
        SpawnAlive = StorySpawnAlive,
        KilledIsBoss = killed?.IsBoss == true,   // JASS: zfw chỉ cho UNIT_TYPE_TAUREN (boss)
        Drop = (idx, n) =>
        {
            string? id = ResolveJassItem(idx);
            if (id == null || !Content.Items.TryGetValue(id, out var def)) { Godot.GD.Print($"[STORY] thiếu vật phẩm JASS {idx}"); return; }
            double x = killed?.X ?? s.Entity.X, z = killed?.Z ?? s.Entity.Z;
            var loot = new GroundLoot
            {
                OwnerPeerId = s.PeerId, ZoneId = s.ZoneId, ItemId = id, Quantity = n, DisplayName = def.Name,
                Rarity = def.Rarity, X = x + 0.8, Z = z
            };
            GroundLoots[loot.LootId] = loot;
        },
    };

    private RepeatableResult? StoryTalk(PlayerSession s, string unitId)
    {
        if (Content.Story == null) return null;
        var env = BuildRepeatableEnv(s);
        return StoryQuestRules.Talk(Content.Story, env, BuildStoryWorld(s, null), unitId);
    }

    private void StoryKill(PlayerSession killer, CombatEntity mob)
    {
        if (Content.Story == null) return;
        var env = BuildRepeatableEnv(killer);
        var res = StoryQuestRules.OnKill(Content.Story, env, BuildStoryWorld(killer, mob), mob.UnitTypeId);
        if (res.Lines.Count > 0) SendSystemMsgToPeer(killer.PeerId, res.Message);
        if (res.Ok) RefreshEntityModifiers(killer);
    }

    /// <summary>Trigger vùng của chuỗi cốt truyện (uXu6 / iecnq / wMmr / souma): xét trước khi cổng dịch chuyển đưa nhân vật đi.</summary>
    private void StoryRegionTick(PlayerSession s) => StoryEnterRegionAt(s, s.Entity.X, s.Entity.Z);

    private void StoryEnterRegionAt(PlayerSession s, double x, double z)
    {
        if (Content.Story is not { Regions.Count: > 0 } cat || !s.Entity.IsAlive) return;
        bool near = false;
        foreach (var r in cat.Regions)
            if (StoryQuestRules.GetStep(s.Progression, r.Chain) == r.Step && r.ContainsWorld(x, z)) { near = true; break; }
        if (!near) return;
        var res = StoryQuestRules.OnEnterRegion(cat, BuildRepeatableEnv(s), BuildStoryWorld(s, null), x, z);
        if (res.Lines.Count > 0) SendSystemMsgToPeer(s.PeerId, res.Message);
        if (res.Ok) { RefreshEntityModifiers(s); OnAudioEvent?.Invoke("quest_complete"); }
    }

    /// <summary>
    /// zKY: đại phá Thiên Môn Trận (ải 5). JASS chỉ trao cho người ra đòn cuối; game trao cho mọi thành viên trong phụ bản
    /// để người cùng tổ đội không bị kẹt ở bước 24 của chuỗi Thiên Môn Trận.
    /// </summary>
    private void StoryDungeonCleared(PlayerSession member, string dungeonId, int stage)
    {
        if (Content.Story == null || dungeonId != "thien_mon_tran" || stage != 5) return;
        var res = StoryQuestRules.ThienMonTranCleared(Content.Story, BuildRepeatableEnv(member));
        if (res.Lines.Count > 0) SendSystemMsgToPeer(member.PeerId, res.Message);
        if (res.Ok) RefreshEntityModifiers(member);
    }
}
