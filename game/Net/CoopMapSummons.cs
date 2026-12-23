using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    private sealed record ActiveSummon(MapSummon Rule, long Owner)
    {
        public double SecondsLeft = MapSummon.Lifetime;
    }

    private readonly HashSet<string> _summonedWorldBosses = new();
    private readonly Dictionary<string, ActiveSummon> _itemSummons = new();
    private readonly Dictionary<int, int> _itemSummonCounts = new();

    private string UseSummonItem(PlayerSession s, ItemDefinition item, int kind)
    {
        if (kind is 10 or 11 && _itemSummonCounts.GetValueOrDefault(kind) >= 5)
            return "Đã đủ 5 lần triệu hồi boss này.";
        if (kind is not (8 or 9) && _itemSummons.Values.Any(x => x.Rule.Kind == kind))
            return "Boss này đã được triệu hồi.";
        var (ox, oz) = WorldLayout.Unmap(s.Entity.X, s.Entity.Z);   // khu vực triệu hồi lấy từ JASS, theo toạ độ map gốc
        var rule = MapSummon.Resolve(kind, ox * 64, -oz * 64, _rng);
        if (rule == null)
            return kind == 8 ? "Không thể sử dụng trong thành thị." : "Bạn chưa đứng đúng khu vực triệu hồi.";
        if (!MobCatalog.TryGetValue(rule.Unit, out var cat)) return "Thiếu dữ liệu boss.";
        var sp = new VLKT.World.SpawnEntry { UnitId = rule.Unit, Name = cat.Name,
            X = (float)rule.X, Y = (float)rule.Y, FacingDeg = 270 };
        var boss = BuildMobEntity($"wb_{rule.Unit}_{_wbSeq++}", sp, isPreplacedBoss: true);
        boss.RespawnSeconds = double.MaxValue;
        if (rule.OwnerOnly)
            boss.BaseStats.Element = new[]{ElementType.Kim,ElementType.Moc,ElementType.Thuy,ElementType.Hoa,ElementType.Tho}[_rng.Next(5)];
        if (rule.OwnerOnly || rule.WorldBoss) boss.DropTableId = "";
        if (!s.Inventory.TryConsume(item.Id, 1)) return "Không còn vật phẩm triệu hồi.";
        Mobs[boss.Id] = (boss, BuildMobAi(rule.Unit), s.ZoneId, 0);
        if (rule.WorldBoss) { _wbMobs.Add(boss.Id); _summonedWorldBosses.Add(boss.Id); }
        else _itemSummons.Add(boss.Id, new(rule, s.PeerId));
        if (kind is 10 or 11) _itemSummonCounts[kind] = _itemSummonCounts.GetValueOrDefault(kind) + 1;
        Godot.GD.Print($"[Summon] peer={s.PeerId} kind={kind} boss={boss.Id} zone={s.ZoneId}");
        BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name} triệu hồi {boss.Name}!");
        return "";
    }

    private void TickItemSummons(double delta)
    {
        if (_itemSummons.Count == 0) return;
        foreach (var (id, entry) in _itemSummons.ToArray())
        {
            entry.SecondsLeft -= delta;
            if (Mobs.TryGetValue(id, out var mob) && entry.SecondsLeft > 0 && mob.entity.IsAlive) continue;
            Mobs.Remove(id);
            _itemSummons.Remove(id);
        }
    }

    private void RewardItemSummon(PlayerSession killer, CombatEntity mob)
    {
        if (!_itemSummons.Remove(mob.Id, out var entry)) return;
        _wbMobs.Add(mob.Id); // let the existing corpse cleanup remove this one-shot spawn
        if (entry.Rule.OwnerOnly)
        {
            bool ok = entry.Rule.AwardOwner(BuildRepeatableEnv(killer), entry.Owner, killer.PeerId);
            SendSystemMsgToPeer(killer.PeerId, ok ? "Đã nhận thưởng hạ mục tiêu triệu hồi." : "Bạn không phải người triệu hồi.");
            if (ok) PushAllPlayerStates();
        }
        else killer.Progression.ChanKhi += (entry.Rule.Kind == 10 ? 3 : 5) * RepeatableQuestConst.FZ;
    }
}
