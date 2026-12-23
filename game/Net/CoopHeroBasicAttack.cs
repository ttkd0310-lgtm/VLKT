using System;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Đánh thường của anh hùng (host tính). Như map gốc: tầm vũ khí theo unit anh hùng của nhánh (H000..H00I rangeN1),
/// vung đòn với damage point 0,3 s / backswing 0,3 s, và nếu người chơi đã chuột phải bật tự động một kỹ năng chính
/// (ability kiểu Cold Arrows) thì mỗi đòn trúng phóng thêm kỹ năng đó vào mục tiêu (bIfx8 → zqB).
/// </summary>
public partial class CoopNetworkManager
{
    private void TickHeroBasicAttack(PlayerSession s, CombatEntity mob, MobAiController ai, CombatStats curStats, double delta)
    {
        var hero = s.Entity;
        double reach = HeroBasicAttackRules.WeaponRangeMeters(hero.SectId, hero.Branch)
                       + hero.CollisionRadius + mob.CollisionRadius;
        var swing = s.AttackSwing;

        // 1. Đòn đang vung: tới damage point thì trúng (huỷ nếu mục tiêu chạy khỏi tầm + đệm hoặc bị choáng).
        if (swing.Target != null)
        {
            var hit = swing.Advance(hero, delta, reach);
            if (hit != null) LandHeroBasicAttack(s, hit);
        }
        else if (swing.IsBusy)
        {
            swing.Advance(hero, delta, 0);
        }
        if (!mob.IsAlive || s.AutoAttackTargetMobId == "") return;

        if (swing.IsWindingUp)
        {
            StopHeroMoving(s);
            return;
        }

        double dist = BasicAttackSwing.Distance(hero, mob);
        if (dist > reach)
        {
            // Rời tầm: bỏ thu đòn, đuổi theo (lệnh đánh WC3 tự đi tới tầm).
            swing.SkipBackswing();
            AssignMovePath(s, mob.X, mob.Z, forceRecompute: false);
            return;
        }

        StopHeroMoving(s);
        hero.FaceTowards(mob.X, mob.Z);
        // Backswing bị cắt bởi đòn kế tiếp khi hồi đòn đã xong (tốc đánh cao đánh liên tục như WC3).
        if (hero.AttackCooldownTimer > 0 || !hero.Buffs.CanAttack) return;

        swing.Begin(hero, mob, curStats);
        // Sự kiện "bị công kích" bắn lúc bắt đầu vung (boss hẹn chiêu, quái rảnh quay sang đánh trả).
        ai.OnAttackedBy(hero);
        Combat?.OnHeroBasicAttackSwing(hero, mob);
        ApplyJianghuBasicAttack(s, mob);
        if (!mob.IsAlive) return;
        var instant = swing.Advance(hero, delta, reach);
        if (instant != null) LandHeroBasicAttack(s, instant);
    }

    private static void StopHeroMoving(PlayerSession s)
    {
        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
    }

    /// <summary>Damage point: sát thương đánh thường, rồi phóng kỹ năng tự động (nếu bật và đủ nội lực).</summary>
    private void LandHeroBasicAttack(PlayerSession s, CombatEntity mob)
    {
        var hero = s.Entity;
        var heroStats = hero.GetEffectiveStats();
        bool oneHit = hero.OneHitKill && !mob.IsPlayer && !mob.IsStaticDummy;
        var tst = mob.GetEffectiveStats();
        var res = DamageCalculator.Calculate(
            heroStats, tst, DamageKind.Physical,
            0, 1.0, mob.Buffs.IsWounded, oneHit ? 1.0 : _rng.NextDouble(), _rng.NextDouble(),
            ignoreDodgeRoll: !oneHit && tst.BoQuaNeTranhPct > 0 ? _rng.NextDouble() : 1.0,
            blockRoll: !oneHit && tst.BlockChancePct > 0 ? _rng.NextDouble() : 1.0,
            procDamageRoll: heroStats.ProcDamageBonusPct > 0 ? _rng.NextDouble() : 1.0);
        double dealt = res.IsDodged || mob.Invulnerable ? 0 : (oneHit ? Math.Max(res.FinalDamage, mob.CurrentHp) : res.FinalDamage);
        if (!res.IsDodged)
        {
            mob.CurrentHp = Math.Max(0, mob.CurrentHp - dealt);
            ApplyBossDamageReflectIfActive(hero, mob, dealt);
        }
        if (dealt > 0) OnMobDamaged(mob, hero);
        EmitCombatVfx("attack", (float)mob.X, (float)mob.Z, (float)dealt, res.IsCrit || oneHit);
        if (dealt > 0 && HeroStrikes.For(Content, hero.SectId, hero.Branch) is { } strike) BroadcastHeroHit(hero, mob, strike, res.IsCrit || oneHit);

        // Map gốc gọi hàm phóng kỹ năng trong cùng sự kiện sát thương (zqB), nên kỹ năng ra cả khi đòn này kết liễu.
        FireAutoCastSkill(s, mob);
        if (!res.IsDodged) Combat?.OnHeroBasicAttackHit(hero, mob);

        if (!mob.IsAlive)
        {
            HandleMobKilled(s, mob);
            s.AutoAttackTargetMobId = "";
            s.AttackSwing.Cancel();
        }
    }

    private void BroadcastHeroHit(CombatEntity attacker, CombatEntity victim, HeroStrike strike, bool crit) =>
        BroadcastCombatEvent(CombatNetEvents.HeroHit, CombatNetEvents.Serialize(new HeroHitDto(attacker.Id, victim.Id, strike, victim.X, victim.Z, crit)));

    private void FireAutoCastSkill(PlayerSession s, CombatEntity mob)
    {
        if (string.IsNullOrEmpty(s.AutoCastSkillId) || Combat == null) return;
        if (!Content.Skills.TryGetValue(s.AutoCastSkillId, out var skill)) return;
        if (!HeroBasicAttackRules.CanFireAutoSkill(s.Entity, skill)) return;
        // Thiếu nội lực thì đòn đó chỉ là đánh thường trơn (như Cold Arrows hết mana), không báo lỗi.
        if (Combat.TryHeroAttackProc(s.Entity, skill, mob))
        {
            HeroBasicAttackRules.PayAutoCast(s.Entity);
            HeroBasicAttackRules.PayAutoCastItem(s.Entity, skill);
            OnAudioEvent?.Invoke("skill");
        }
    }
}
