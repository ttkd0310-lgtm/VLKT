#if DEBUG
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    /// <summary>mob-attack-smoke: đặt một quái thật (chỉ số, AI, đường phát sự kiện của host) cạnh người chơi, bỏ mọi quái khác.</summary>
    internal CombatEntity PlaceMobForSmoke(PlayerSession s, string unitId, double distance)
    {
        Mobs.Clear();
        s.Entity.CurrentHp = s.Entity.GetEffectiveStats().MaxHp;
        var mob = BuildMobEntity($"atksmoke_{unitId}", new VLKT.World.SpawnEntry { UnitId = unitId }, false);
        mob.X = mob.HomeX = s.Entity.X + distance;
        mob.Z = mob.HomeZ = s.Entity.Z;
        Mobs[mob.Id] = (mob, BuildMobAi(unitId), s.ZoneId, 0.0);
        return mob;
    }
}
#endif
