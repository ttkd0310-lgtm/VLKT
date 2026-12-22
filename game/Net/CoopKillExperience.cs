using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Chia kinh nghiệm hạ quái. Luật tính nằm ở KillExperience; ở đây chỉ chọn người nhận và thông báo.</summary>
public partial class CoopNetworkManager
{
    /// <summary>
    /// Quái thường: chỉ người hạ. Boss và Tinh Anh: thêm mọi đồng đội còn sống quanh đó, mỗi người nhận đủ
    /// phần tính theo cấp, CS và thưởng kinh nghiệm của chính mình.
    /// </summary>
    private void GrantKillExperience(PlayerSession killer, CombatEntity mob, MobCatalogEntry? unit)
    {
        if (unit != null)
            foreach (var line in unit.RecordKill(killer.Progression)) SendSystemMsgToPeer(killer.PeerId, line);
        if (mob.IsStaticDummy || unit is { GrantsExperience: false }) return;

        bool shared = mob.IsBoss || mob.IsElite;
        bool hell = mob.Id.StartsWith("dg_") && ActiveDungeon?.Difficulty == DungeonDifficulty.Hell;
        var target = new KillTarget(mob.Level, mob.ChuyenSinh, mob.IsBoss, mob.IsElite, hell, unit?.ThaiHuExperience ?? false);

        foreach (var s in shared ? KillExperienceReceivers(killer, mob) : new List<PlayerSession> { killer })
        {
            long gain = KillExperience.For(target, s.Entity.Level, s.Progression.ChuyenSinh, s.Entity.GetEffectiveStats().ExpBonusPct);
            gain = KyTranCacRules.KillExp(s.Progression, gain);
            s.Progression.AddExp(s.Entity, gain, out int levels);
            if (shared) SendSystemMsgToPeer(s.PeerId, $"Hạ {mob.Name}: +{gain:N0} kinh nghiệm.");
            if (levels > 0) AnnounceLevelUp(s, levels);
        }
    }

    private List<PlayerSession> KillExperienceReceivers(PlayerSession killer, CombatEntity mob)
    {
        string zone = Mobs.TryGetValue(mob.Id, out var m) ? m.zoneId : killer.ZoneId;
        return Sessions.Values.Where(p => p == killer
            || (!p.Death.IsDead && ZoneSpace.Same(p.ZoneId, zone)
                && double.Hypot(p.Entity.X - mob.X, p.Entity.Z - mob.Z) <= KillExperience.ShareRadius)).ToList();
    }

    private void AnnounceLevelUp(PlayerSession s, int levels)
    {
        RefreshEntityModifiers(s);
        if (s.PeerId == 1) OnAudioEvent?.Invoke("levelup");
        SendSystemMsgToPeer(s.PeerId, $"Chúc mừng {s.Entity.Name} tăng lên cấp {s.Entity.Level}! (+{levels * 4} tiềm năng, +{levels} kỹ năng)");
    }
}
