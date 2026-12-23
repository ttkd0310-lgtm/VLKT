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

    /// <summary>mob-attack-smoke pets=…: một quái đứng trước người chơi và một thú của người chơi ở giữa, thú tự đánh bằng AI thật.</summary>
    internal (CombatEntity Mob, CombatEntity Pet) PlacePetForSmoke(PlayerSession s, string petUnit)
    {
        var mob = PlaceMobForSmoke(s, "n00I", 5);
        var pet = CuongThiRules.Build(CuongThiData.ByUnit(petUnit)!, s.Entity, 1, "petsmoke_" + petUnit);
        if (pet.BaseStats.MaxHp <= 0) pet.BaseStats.MaxHp = 1e5;
        pet.CurrentHp = pet.GetEffectiveStats().MaxHp;
        pet.X = s.Entity.X + 2.5;
        Combat!.Register(pet);
        Combat.Summons.Add(pet);
        return (mob, pet);
    }

    /// <summary>mob-attack-smoke heroes=nhánh+chiêu: học và tung chiêu cấp 10 bằng đường thi triển thật.</summary>
    internal void CastForSmoke(PlayerSession s, string skillId, CombatEntity mob)
    {
        s.Entity.SkillLevels[skillId] = 10;
        s.Entity.CurrentMp = s.Entity.GetEffectiveStats().MaxMp;
        if (!Combat!.TryCast(s.Entity, Content.Skills[skillId], mob, mob.X, mob.Z, out _, out var error)) Godot.GD.PushWarning($"[HeroAttackSmoke] {skillId}: {error}");
    }

    internal void RemovePetForSmoke(CombatEntity pet) => Combat!.Summons.Remove(pet);
}
#endif
