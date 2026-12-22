using System;
using System.Collections.Generic;

namespace VLKT.Core.AutoPlay;

/// <summary>
/// Giai đoạn 4 (Mức 3 - Treo máy): Di chuyển tới tầm đánh, chống kẹt (2s nhích < 0,5m -> blacklist 10s),
/// lướt/Khinh Công khi máu > 60%, nhặt đồ trong bán kính neo, và dừng khi hết thuốc + máu nguy hiểm.
/// </summary>
public static class AutoMovementRules
{
    public const double StuckCheckSeconds = 2.0;
    public const double StuckMinProgressMeters = 0.5;
    public const double BlacklistDurationSeconds = 10.0;
    public const double MobilityMinHpPct = 60.0;
    public const double MobilityMinDistance = 8.0;
    public const double LootPickupRange = 2.5;
    public const string StopNoPotionWarningKey = "afk_stop_no_potion";

    /// <summary>
    /// Kiểm tra điều kiện dừng khẩn cấp ở mức 3: hết thuốc máu và máu dưới ngưỡng nguy hiểm -> chạy về neo rồi tắt.
    /// </summary>
    public static AutoIntent? CheckRetreatAndStop(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoPlayState state)
    {
        if (config.Tier != AutoPlayTier.Afk) return null;
        var self = snap.Self;
        if (self.HpPct >= config.EmergencyHpThresholdPct) return null;
        if (AutoSurvivalRules.HasUsablePotion(snap.BagItems, self, wantHp: true)) return null;

        double ax = state.HasAnchor ? state.AnchorX : self.X;
        double az = state.HasAnchor ? state.AnchorZ : self.Z;
        double distAnchor = double.Hypot(ax - self.X, az - self.Z);

        if (distAnchor > 2.5 && self.CanMove)
        {
            var retreat = BuildMoveStep(snap, state, "retreat", ax, az, 2.5,
                "Hết thuốc & máu nguy hiểm: rút về điểm neo");
            if (retreat != null) return retreat;
        }

        return AutoIntent.None(
            "Dừng treo máy: hết thuốc máu",
            StopNoPotionWarningKey,
            "Auto treo máy đã dừng: hết thuốc sinh lực và máu dưới ngưỡng nguy hiểm!");
    }

    /// <summary>
    /// Nhặt đồ trong bán kính neo (khi không có quái đang đánh mình).
    /// </summary>
    public static AutoIntent? TryPickupLoot(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoPlayState state)
    {
        if (config.Tier != AutoPlayTier.Afk || !config.AutoPickupLoot || snap.NearbyLoots.Count == 0)
            return null;

        var self = snap.Self;
        // Không bỏ đánh để nhặt đồ khi có quái đang tấn công mình
        for (int i = 0; i < snap.NearbyEnemies.Count; i++)
            if (snap.NearbyEnemies[i].IsAlive && snap.NearbyEnemies[i].TargetEntityId == self.Id)
                return null;

        double ax = state.HasAnchor ? state.AnchorX : self.X;
        double az = state.HasAnchor ? state.AnchorZ : self.Z;
        double maxR2 = config.AnchorRadiusMeters * config.AnchorRadiusMeters;

        AutoLootInfo? nearest = null;
        double bestDist = double.PositiveInfinity;

        for (int i = 0; i < snap.NearbyLoots.Count; i++)
        {
            var loot = snap.NearbyLoots[i];
            if (state.IsBlacklisted("loot:" + loot.LootId, snap.NowSeconds)) continue;
            double adx = loot.X - ax, adz = loot.Z - az;
            if (adx * adx + adz * adz > maxR2 + 1e-6) continue;
            double d = double.Hypot(loot.X - self.X, loot.Z - self.Z);
            if (d < bestDist)
            {
                bestDist = d;
                nearest = loot;
            }
        }

        if (nearest == null) return null;
        if (bestDist <= LootPickupRange)
            return AutoIntent.PickupLoot(nearest.LootId, nearest.X, nearest.Z, "Nhặt vật phẩm trong vùng neo");

        if (!self.CanMove) return null;
        return BuildMoveStep(snap, state, "loot:" + nearest.LootId, nearest.X, nearest.Z, LootPickupRange, "Di chuyển tới nhặt vật phẩm");
    }

    /// <summary>
    /// Di chuyển về tầm đánh hợp lý của mục tiêu, có chống kẹt và dùng Pathfinder.
    /// </summary>
    public static AutoIntent? DecideMoveToTarget(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        AutoPlayState state,
        AutoEntityInfo target, double nextSkillRange = double.PositiveInfinity)
    {
        if (config.Tier != AutoPlayTier.Afk) return null;
        var self = snap.Self;
        if (!self.CanMove) return null;

        double dist = double.Hypot(target.X - self.X, target.Z - self.Z);
        double desiredRange = DesiredEngageRange(snap, preset);
        if (double.IsFinite(nextSkillRange))
            desiredRange = Math.Min(desiredRange, Math.Max(0, nextSkillRange - 0.15));

        if (dist <= desiredRange + 0.15)
        {
            state.WasMovingTowardTarget = false;
            state.LastMoveCheckTime = -1;
            return null;
        }

        bool straight = snap.Pathing?.HasClearance(self.X, self.Z, target.X, target.Z) ?? true;
        // Tính điểm đích cách mục tiêu một khoảng = desiredRange (phái đánh xa giữ khoảng 80% tầm, cận chiến áp sát)
        double gx = target.X, gz = target.Z;
        if (straight && !self.IsMeleeBranch && preset?.KeepMobsInZone != true && dist > desiredRange)
        {
            double ux = (self.X - target.X) / dist;
            double uz = (self.Z - target.Z) / dist;
            gx = target.X + ux * desiredRange;
            gz = target.Z + uz * desiredRange;
        }

        var move = BuildMoveStep(snap, state, target.Id, gx, gz, desiredRange + 0.15,
            $"Tiếp cận {target.Name} ({dist:F1}m)", target);
        if (move == null) return AutoIntent.None("Bỏ mục tiêu bị kẹt");

        // Không lướt thẳng vào vật cản khi đường đi cần vòng qua nó.
        if (straight && config.UseMobilityInAfk && self.HpPct > MobilityMinHpPct && dist >= MobilityMinDistance)
        {
            var mobSkill = TryPickMobilitySkill(snap, config, preset, target);
            if (mobSkill != null) return mobSkill;
        }
        return move;
    }

    public static AutoIntent? DecideReturnToAnchor(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoPlayState state)
    {
        if (config.Tier != AutoPlayTier.Afk || !state.HasAnchor || !snap.Self.CanMove)
            return null;

        double dist = double.Hypot(state.AnchorX - snap.Self.X, state.AnchorZ - snap.Self.Z);
        if (dist <= 2.0)
        {
            state.WasMovingTowardTarget = false;
            return null;
        }

        return BuildMoveStep(snap, state, "anchor", state.AnchorX, state.AnchorZ, 2.0, $"Hết quái: quay về điểm neo ({dist:F1}m)");
    }

    public static double DesiredEngageRange(AutoPlaySnapshot snap, AutoBranchPreset? preset)
    {
        var self = snap.Self;
        if (self.IsMeleeBranch)
            return Math.Max(1.5, self.WeaponRangeMeters * 0.9);

        // Phái đánh xa: đứng ở ~80% tầm chiêu chính
        double bestRange = self.WeaponRangeMeters;
        for (int i = 0; i < snap.BranchSkills.Count; i++)
        {
            var sk = snap.BranchSkills[i];
            int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            var role = AutoSkillClassifier.Classify(sk, lv, preset);
            if (role is AutoSkillRole.SingleTarget or AutoSkillRole.AoE or AutoSkillRole.AutoAttack)
            {
                double r = AutoSkillClassifier.EffectiveRange(sk, self);
                if (double.IsFinite(r) && r > bestRange) bestRange = r;
            }
        }
        return Math.Max(2.0, bestRange * 0.8);
    }

    private static bool UpdateAndCheckStuck(AutoPlaySnapshot snap, AutoPlayState state, string targetId)
    {
        if (!state.WasMovingTowardTarget || state.LastMoveTargetId != targetId || state.LastMoveCheckTime < 0)
        {
            state.WasMovingTowardTarget = true;
            state.LastMoveTargetId = targetId;
            state.LastMoveCheckTime = snap.NowSeconds;
            state.LastMoveCheckX = snap.Self.X;
            state.LastMoveCheckZ = snap.Self.Z;
            return false;
        }

        double elapsed = snap.NowSeconds - state.LastMoveCheckTime;
        if (elapsed < StuckCheckSeconds - 1e-9) return false;

        double moved = double.Hypot(snap.Self.X - state.LastMoveCheckX, snap.Self.Z - state.LastMoveCheckZ);
        if (moved < StuckMinProgressMeters) return true;

        // Có tiến triển -> đặt lại mốc kiểm tra
        state.LastMoveCheckTime = snap.NowSeconds;
        state.LastMoveCheckX = snap.Self.X;
        state.LastMoveCheckZ = snap.Self.Z;
        return false;
    }

    private static AutoIntent? TryPickMobilitySkill(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        AutoEntityInfo target)
    {
        for (int i = 0; i < snap.BranchSkills.Count; i++)
        {
            var sk = snap.BranchSkills[i];
            int lv = snap.Self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            if (AutoSkillClassifier.Classify(sk, lv, preset) != AutoSkillRole.Mobility) continue;
            // Không tự dùng chiêu ẩn thân khi tiếp cận, chỉ dùng Dash / Khinh Công
            bool hasDashOrLeap = sk.StaminaCost > 0 || sk.Effects.Exists(e => e.Kind == SkillEffectKind.Dash);
            if (!hasDashOrLeap) continue;

            if (AutoCastGate.Check(sk, snap, config, target, checkRange: false, out _, out _) == CastGateResult.Ready)
                return AutoIntent.CastSkill(sk.Id, target.Id, target.X, target.Z, $"Áp sát nhanh ({sk.Name})");
        }
        return null;
    }

    private static AutoIntent? BuildMoveStep(AutoPlaySnapshot snap, AutoPlayState state,
        string key, double gx, double gz, double range, string reason, AutoEntityInfo? target = null)
    {
        if (state.IsBlacklisted(key, snap.NowSeconds)) return null;
        var self = snap.Self;
        if (UpdateAndCheckStuck(snap, state, key))
            return Skip("Kẹt 2 giây");

        if (snap.Pathing != null)
        {
            var path = Pathfinder.FindPath(snap.Pathing, self.X, self.Z, gx, gz);
            // A* có thể chỉ tới ô gần đích nhất. Kiểm tra tầm thực tế trước khi đi.
            if (path.Count == 0 || double.Hypot(path[^1].x - (target?.X ?? gx),
                    path[^1].z - (target?.Z ?? gz)) > range + 1e-6)
                return Skip("Không có đường vào tầm");
            (gx, gz) = path[0];
        }
        return AutoIntent.Move(gx, gz, reason);

        AutoIntent? Skip(string cause)
        {
            state.Blacklist(key, snap.NowSeconds, BlacklistDurationSeconds);
            state.WasMovingTowardTarget = false;
            state.LastMoveCheckTime = -1;
            state.Log.Add(snap.NowSeconds, target?.Name ?? key,
                $"{cause} tại ({self.X:F1}, {self.Z:F1}) → ({gx:F1}, {gz:F1})", "Bỏ qua 10 giây");
            return null;
        }
    }
}
