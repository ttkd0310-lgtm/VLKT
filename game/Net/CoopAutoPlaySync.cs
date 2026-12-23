using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Host gom phần trạng thái mà Auto của máy khách cần nhưng chỉ host có (thú triệu hồi, buff trên thú, bẫy,
/// quái gần đó đang đánh ai và buff/ngũ hành của chúng). Đi kèm RpcLiveSelf 10 lần/giây.
/// </summary>
public partial class CoopNetworkManager
{
    /// <summary>Bán kính quái gửi cho Auto client: đủ phủ bán kính neo treo máy lớn nhất (80 m) quanh người chơi.</summary>
    private const double AutoMobSyncRadius = 80.0;
    private const int AutoMobSyncMax = 48;

    private LiveAutoDto BuildLiveAuto(PlayerSession s)
    {
        var e = s.Entity;
        var dto = new LiveAutoDto();
        if (Combat != null)
        {
            foreach (var ent in Combat.AllEntities())
            {
                if (!ent.IsAlive || !ent.IsSummon || ent.OwnerId != e.Id) continue;
                if (!string.IsNullOrEmpty(ent.PetKind) && !dto.PetKinds.Contains(ent.PetKind)) dto.PetKinds.Add(ent.PetKind);
                dto.PetBuffs.AddRange(ToAutoBuffs(ent));
            }
            foreach (var tr in Combat.Traps)
                if (tr.Owner == e)
                    dto.TrapCounts[tr.Skill.Id] = dto.TrapCounts.GetValueOrDefault(tr.Skill.Id) + 1;
        }

        double r2 = AutoMobSyncRadius * AutoMobSyncRadius;
        var near = Mobs
            .Where(kv => kv.Value.entity.IsAlive)
            .Select(kv => (kv.Key, kv.Value.entity, kv.Value.ai, d2: (kv.Value.entity.X - e.X) * (kv.Value.entity.X - e.X) + (kv.Value.entity.Z - e.Z) * (kv.Value.entity.Z - e.Z)))
            .Where(m => m.d2 <= r2)
            .OrderBy(m => m.d2)
            .Take(AutoMobSyncMax);
        foreach (var m in near)
            dto.Mobs[m.Key] = new LiveAutoMobDto
            {
                Target = m.ai.CurrentTargetId ?? "",
                Element = m.entity.GetEffectiveStats().Element,
                Buffs = ToAutoBuffs(m.entity),
            };
        foreach (var other in Sessions.Values)
            if (other.Entity != e && (other.Entity.X - e.X) * (other.Entity.X - e.X) + (other.Entity.Z - e.Z) * (other.Entity.Z - e.Z) <= r2)
                dto.AllyBuffs[other.Entity.Id] = ToAutoBuffs(other.Entity);
        return dto;
    }

    private static List<LiveAutoBuffDto> ToAutoBuffs(CombatEntity ent) => ent.Buffs.ActiveBuffs
        .Select(b => new LiveAutoBuffDto { Id = b.Def.Id, Remaining = b.Remaining, IsDebuff = b.Def.IsDebuff, Control = b.Def.Control })
        .ToList();
}
