namespace VLKT.Core;

public sealed partial class CombatWorld
{
    public const string MobPoisonBuffId = "dot_mob_attack";

    /// <summary>
    /// Hiệu ứng kèm đòn đánh thường của quái (map gốc hhhs): độc z0B và khống chế zz5 / zzT / zzh.
    /// Map gốc chạy lúc bắt đầu vung; ở đây chạy khi đòn / đạn chạm để khớp hình, và vẫn dính khi phần vật lý bị né.
    /// </summary>
    public void ApplyMobAttackEffects(CombatEntity mob, CombatEntity target, MobAttackDef def)
    {
        if (!mob.IsAlive || !target.IsAlive || target.Invulnerable) return;
        if (def.PoisonScale > 0)
            GiveBuff(mob, target, new BuffDefinition
            {
                Id = MobPoisonBuffId, Name = "Trúng độc", IsDebuff = true, Duration = def.PoisonTicks, TickInterval = 1,
                TickDamageKind = DamageKind.Poison, IndependentInstances = true, TickNeedsLivingSource = true,
                TickDamage = def.PoisonScale * mob.GetEffectiveStats().NoiKich,
            }, null);
        foreach (var c in def.Controls)
            if (mob.ChuyenSinh >= c.MinChuyenSinh)
                GiveBuff(mob, target, CuongThiAttacks.ControlBuff(c.Control, c.RatePct, c.Seconds), null);
    }
}
