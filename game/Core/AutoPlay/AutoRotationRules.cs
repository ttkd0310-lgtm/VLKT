using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.AutoPlay;

/// <summary>
/// Giai đoạn 2: Giữ toggle/buff, luật để dành hồi chiêu lâu, và xoay vòng chiêu.
/// Ở mức 2 (Chiến đấu) tuyệt đối không tự chọn mục tiêu mới và không bao giờ trả về Move.
/// </summary>
public static class AutoRotationRules
{
    public const double BurstClusterRadius = 6.0;
    public const double BurstSyncWaitWindow = 5.0;
    public const double BurstMinTargetHpPct = 40.0;
    public const double BurstMinCombatSeconds = 2.0;

    /// <summary>
    /// Điều kiện chuẩn bị: gọi thú triệu hồi (vd. Cương Thi) nếu chưa có thú đang sống.
    /// </summary>
    public static AutoIntent? DecidePreparation(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        out string warningKey,
        out string warningMsg)
    {
        warningKey = "";
        warningMsg = "";
        var self = snap.Self;

        foreach (var sk in snap.BranchSkills)
        {
            int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            if (AutoSkillClassifier.Classify(sk, lv, preset) != AutoSkillRole.Summon) continue;

            // Xác định loại thú cần triệu hồi
            string petKind = "";
            for (int i = 0; i < sk.Effects.Count; i++)
            {
                var ef = sk.Effects[i];
                if (ef.SummonPet != null && ef.SummonPet.PetKind.Length > 0) { petKind = ef.SummonPet.PetKind; break; }
                if (ef.RaiseCorpse != null && ef.RaiseCorpse.PetKind.Length > 0) { petKind = ef.RaiseCorpse.PetKind; break; }
            }
            if (petKind.Length > 0 && self.ActivePetKinds.Contains(petKind)) continue;

            if (AutoCastGate.Check(sk, snap, config, null, checkRange: false, out var wk, out var wm) == CastGateResult.Ready)
                return AutoIntent.CastSkill(sk.Id, self.Id, self.X, self.Z, $"Chuẩn bị gọi thú ({sk.Name})");
            if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
        }
        return null;
    }

    public static AutoIntent? DecideSupportAndBuffs(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        AutoEntityInfo? target,
        out string warningKey,
        out string warningMsg)
    {
        warningKey = "";
        warningMsg = "";
        var self = snap.Self;
        bool hasLiveTarget = target is { IsAlive: true };

        // 1. Toggle: chưa bật thì bật, KHÔNG bao giờ bấm tắt. Chạy cả khi không có quái.
        foreach (var sk in snap.BranchSkills)
        {
            int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            var role = AutoSkillClassifier.Classify(sk, lv, preset);
            if (role != AutoSkillRole.Toggle) continue;

            string buffId = AutoSkillClassifier.PrimaryBuffId(sk);
            if (!string.IsNullOrEmpty(buffId) && self.HasBuff(buffId)) continue; // Đang bật -> không bấm tắt

            if (AutoCastGate.Check(sk, snap, config, null, checkRange: false, out var wk, out var wm) == CastGateResult.Ready)
                return AutoIntent.CastSkill(sk.Id, self.Id, self.X, self.Z, $"Bật toggle {sk.Name}");
            if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
        }

        // 2. Buff tự do: chạy cả khi không có quái (nếu hợp điều kiện ngoài trận)
        foreach (var sk in snap.BranchSkills)
        {
            int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            var role = AutoSkillClassifier.Classify(sk, lv, preset);
            if (role != AutoSkillRole.FreeBuff) continue;

            if (!hasLiveTarget)
            {
                // Ngoài trận: không dùng trong vùng an toàn nếu tốn vật phẩm, và mana phải > ngưỡng thuốc
                if (self.IsSafeZone && sk.ItemCost != null) continue;
                if (self.MpPct <= config.MpPotionThresholdPct) continue;
                if (sk.Dance != null || sk.Cast?.Gated == true || sk.Cast?.BuffEndsWithChannel == true) continue;
            }

            var buffEff = AutoSkillClassifier.FindPrimarySelfOrAllyBuffEffect(sk);
            string buffId = buffEff?.Buff?.Id ?? "";
            bool forPet = !string.IsNullOrEmpty(buffEff?.ApplyToPet);
            double remaining = forPet ? self.PetBuffRemaining(buffId) : self.BuffRemaining(buffId);
            double refreshThreshold = Math.Max(0, sk.CastTime) + 1.0;
            if (remaining >= refreshThreshold) continue;
            if (!forPet && RemovesActiveSelfBuff(buffEff, self, buffId)) continue;

            if (AutoCastGate.Check(sk, snap, config, null, checkRange: false, out var wk, out var wm) == CastGateResult.Ready)
            {
                string why = remaining <= 0 ? $"Bật buff {sk.Name}" : $"Làm mới {sk.Name} (còn {remaining:F1}s)";
                return AutoIntent.CastSkill(sk.Id, self.Id, self.X, self.Z, why);
            }
            if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
        }

        // 3. Buff trong trận (CD < 60s, có khoảng trống): chỉ dùng khi có mục tiêu
        if (hasLiveTarget)
        {
            foreach (var sk in snap.BranchSkills)
            {
                int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
                if (lv <= 0) continue;
                var role = AutoSkillClassifier.Classify(sk, lv, preset);
                if (role != AutoSkillRole.CombatBuff) continue;

                var buffEff = AutoSkillClassifier.FindPrimarySelfOrAllyBuffEffect(sk);
                string buffId = buffEff?.Buff?.Id ?? "";
                bool forPet = !string.IsNullOrEmpty(buffEff?.ApplyToPet);
                bool hasBuff = !string.IsNullOrEmpty(buffId) && (forPet ? self.PetHasBuff(buffId) : self.HasBuff(buffId));
                if (hasBuff) continue;
                if (!forPet && RemovesActiveSelfBuff(buffEff, self, buffId)) continue;

                if (AutoCastGate.Check(sk, snap, config, target, checkRange: false, out var wk, out var wm) == CastGateResult.Ready)
                    return AutoIntent.CastSkill(sk.Id, self.Id, self.X, self.Z, $"Buff trong trận {sk.Name}");
                if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
            }
        }

        return null;
    }

    /// <summary>
    /// Buff loại trừ nhau (vd. Hương Cổ gỡ Yêu Cổ và ngược lại): đang có buff kia thì không tung,
    /// nếu không Auto bật qua bật lại hai buff mãi, mỗi lần tốn nội lực và cổ.
    /// </summary>
    private static bool RemovesActiveSelfBuff(SkillEffectDef? eff, AutoSelfState self, string ownBuffId)
    {
        if (eff?.RemoveTargetBuffIds is not { Count: > 0 } removes) return false;
        foreach (var id in removes)
            if (id != ownBuffId && self.HasBuff(id)) return true;
        return false;
    }

    public static AutoIntent? DecideReserveSkills(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        AutoPlayState state,
        AutoEntityInfo? target,
        out string warningKey,
        out string warningMsg, bool custom = false)
    {
        warningKey = "";
        warningMsg = "";
        if (target == null || !target.IsAlive) return null;

        var self = snap.Self;
        bool isEliteOrBoss = target.IsBoss || target.IsElite;

        // Phân nhóm các chiêu để dành đã học
        var defenseSkills = new List<SkillDefinition>();
        var burstSkills = new List<SkillDefinition>();
        bool anyDefenseActive = false;
        bool anyBurstActive = false;

        foreach (var sk in snap.BranchSkills)
        {
            int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            var role = AutoSkillClassifier.Classify(sk, lv, preset);
            if (role == AutoSkillRole.ReserveDefense)
            {
                defenseSkills.Add(sk);
                string bid = AutoSkillClassifier.PrimaryBuffId(sk);
                if (!string.IsNullOrEmpty(bid) && self.HasBuff(bid)) anyDefenseActive = true;
            }
            else if (role == AutoSkillRole.ReserveBurst)
            {
                if (!custom || !config.Combo.Contains(sk.Id)) burstSkills.Add(sk);
                string bid = AutoSkillClassifier.PrimaryBuffId(sk);
                if (!string.IsNullOrEmpty(bid) && self.HasBuff(bid)) anyBurstActive = true;
            }
        }

        // 1. Phòng thủ để dành (không chồng 2 buff phòng thủ để dành cùng lúc)
        if (!anyDefenseActive)
        {
            bool needDefense = self.HpPct < config.EmergencyHpThresholdPct
                || state.RecentHpLossPct3s(self.HpPct) >= 25.0 - 1e-9
                || (isEliteOrBoss && self.HpPct < 60.0);

            if (needDefense)
            {
                foreach (var sk in defenseSkills)
                {
                    var mode = config.GetReserveMode(sk.Id);
                    if (mode == ReserveSkillMode.Manual) continue;
                    if (mode == ReserveSkillMode.BossOnly && !isEliteOrBoss) continue;

                    if (AutoCastGate.Check(sk, snap, config, target, checkRange: false, out var wk, out var wm) == CastGateResult.Ready)
                        return AutoIntent.CastSkill(sk.Id, self.Id, self.X, self.Z, $"Phòng thủ để dành ({sk.Name})");
                    if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
                }
            }
        }

        // 2. Bộc phát để dành
        if (burstSkills.Count > 0)
        {
            // Hai điều kiện bắt buộc: mục tiêu >= 40% máu và đã đánh >= 2s
            if (target.HpPct < BurstMinTargetHpPct || state.CombatElapsedSeconds(snap.NowSeconds) < BurstMinCombatSeconds - 1e-9)
                return null;

            int enemiesIn6m = CountEnemiesNear(snap.NearbyEnemies, target.X, target.Z, BurstClusterRadius);
            bool triggerMet = isEliteOrBoss || enemiesIn6m >= config.BurstAoeThreshold || anyBurstActive;
            if (!triggerMet) return null;

            // Gộp bộc phát: nếu chưa có bộc phát nào đang hiệu lực, kiểm tra xem có bộc phát khác sắp hồi (< 5s) để chờ không
            if (!anyBurstActive)
            {
                bool waitingForPartner = false;
                foreach (var sk in burstSkills)
                {
                    if (config.IsSkillDisabled(sk.Id) || config.GetReserveMode(sk.Id) == ReserveSkillMode.Manual) continue;
                    if (config.GetReserveMode(sk.Id) == ReserveSkillMode.BossOnly && !isEliteOrBoss) continue;
                    double cd = self.SkillCooldowns.GetValueOrDefault(sk.Id, 0);
                    if (cd > 1e-9 && cd < BurstSyncWaitWindow)
                    {
                        waitingForPartner = true;
                        break;
                    }
                }
                if (waitingForPartner) return null;
            }

            foreach (var sk in burstSkills)
            {
                var mode = config.GetReserveMode(sk.Id);
                if (mode == ReserveSkillMode.Manual) continue;
                if (mode == ReserveSkillMode.BossOnly && !isEliteOrBoss) continue;
                string bid = AutoSkillClassifier.PrimaryBuffId(sk);
                if (!string.IsNullOrEmpty(bid) && self.HasBuff(bid)) continue;

                bool needRange = sk.Cast?.Targeting != SkillTargeting.Self;
                if (AutoCastGate.Check(sk, snap, config, target, checkRange: needRange, out var wk, out var wm) == CastGateResult.Ready)
                {
                    string why = anyBurstActive
                        ? $"Gộp bộc phát ({sk.Name})"
                        : isEliteOrBoss
                            ? $"Bộc phát lên tinh anh/boss ({sk.Name})"
                            : $"Bộc phát cụm {enemiesIn6m} quái ({sk.Name})";
                    return AutoIntent.CastSkill(sk.Id, target.Id, target.X, target.Z, why);
                }
                if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
            }
        }

        return null;
    }

    public static AutoIntent? DecideOffensiveRotation(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        AutoEntityInfo target,
        HashSet<string>? blockedByHoldResource,
        out string warningKey,
        out string warningMsg)
    {
        warningKey = "";
        warningMsg = "";
        if (!target.IsAlive) return null;
        var self = snap.Self;

        // Thứ tự ưu tiên: config của nhân vật -> preset -> mặc định (sát thương/hồi chiêu)
        var priorityList = config.SkillPriorityOrder.Count > 0
            ? config.SkillPriorityOrder
            : preset?.Priority;

        int PriorityRank(SkillDefinition sk)
        {
            if (priorityList != null)
            {
                int idx = priorityList.IndexOf(sk.Id);
                if (idx >= 0) return idx;
            }
            return int.MaxValue;
        }

        // 1. Đánh lan / đặt bẫy khi cụm quái >= ngưỡng (mặc định 3)
        var aoeCandidates = new List<SkillDefinition>();
        var singleCandidates = new List<SkillDefinition>();
        SkillDefinition? autoAttackSkill = null;

        foreach (var sk in snap.BranchSkills)
        {
            int lv = self.SkillLevels.GetValueOrDefault(sk.Id, 0);
            if (lv <= 0) continue;
            if (blockedByHoldResource != null && blockedByHoldResource.Contains(sk.Id)) continue;

            var role = AutoSkillClassifier.Classify(sk, lv, preset);
            switch (role)
            {
                case AutoSkillRole.AoE:
                    aoeCandidates.Add(sk);
                    break;
                case AutoSkillRole.SingleTarget:
                    singleCandidates.Add(sk);
                    break;
                case AutoSkillRole.AutoAttack:
                    autoAttackSkill ??= sk;
                    singleCandidates.Add(sk);
                    break;
            }
        }

        // Sắp xếp theo ưu tiên preset/config, rồi theo hệ số sát thương / hồi chiêu
        int CompareSkills(SkillDefinition a, SkillDefinition b)
        {
            int pa = PriorityRank(a), pb = PriorityRank(b);
            if (pa != pb) return pa.CompareTo(pb);
            // Ưu tiên chiêu không tốn vật phẩm khi ngang hàng
            bool aCost = a.ItemCost != null, bCost = b.ItemCost != null;
            if (aCost != bCost) return aCost ? 1 : -1;
            int la = self.SkillLevels.GetValueOrDefault(a.Id, 1);
            int lb = self.SkillLevels.GetValueOrDefault(b.Id, 1);
            return AutoSkillClassifier.EstimateDpsScore(b, lb).CompareTo(AutoSkillClassifier.EstimateDpsScore(a, la));
        }

        aoeCandidates.Sort(CompareSkills);
        singleCandidates.Sort(CompareSkills);

        // Thử đánh lan trước nếu cụm quái >= ngưỡng (bỏ qua chiêu "rải" để rải đúng quái chưa dính debuff)
        foreach (var sk in aoeCandidates)
        {
            if (preset != null && preset.Spread.Contains(sk.Id)) continue;
            double rad = AutoSkillClassifier.AoERadius(sk);
            var (count, cx, cz) = ClusterCentroid(snap.NearbyEnemies, target, rad);
            if (count < config.AoeSkillThreshold) continue;

            if (AutoCastGate.Check(sk, snap, config, target, checkRange: true, out var wk, out var wm) == CastGateResult.Ready)
            {
                // Đảm bảo tâm cụm vẫn nằm trong tầm chiêu
                double range = AutoSkillClassifier.EffectiveRange(sk, self);
                if (double.IsFinite(range) && double.Hypot(cx - self.X, cz - self.Z) > range)
                {
                    cx = target.X;
                    cz = target.Z;
                }
                return AutoIntent.CastSkill(sk.Id, target.Id, cx, cz, $"Đánh lan {sk.Name} ({count} quái)");
            }
            if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
        }

        // Thử các chiêu đánh đơn (và chiêu AoE có trong danh sách ưu tiên khi đánh đơn mục tiêu)
        var orderedAll = singleCandidates.Concat(aoeCandidates).Distinct().ToList();
        orderedAll.Sort(CompareSkills);

        foreach (var sk in orderedAll)
        {
            if (AutoSkillClassifier.Classify(sk, self.SkillLevels.GetValueOrDefault(sk.Id, 1), preset) == AutoSkillRole.AutoAttack
                && !config.IsSkillDisabled(sk.Id)
                && self.AutoCastSkillId != sk.Id)
            {
                // Bật tự động đánh thường cho chiêu Cold Arrows
                return AutoIntent.ToggleAutoAttack(sk.Id, $"Bật đánh thường {sk.Name}");
            }

            // Hỗ trợ rải debuff không cộng dồn (giai đoạn 3)
            var castTarget = PickSpreadTargetIfNeeded(sk, snap, preset, target);

            if (AutoCastGate.Check(sk, snap, config, castTarget, checkRange: true, out var wk, out var wm) == CastGateResult.Ready)
            {
                string why = castTarget.Id != target.Id
                    ? $"Rải {sk.Name} lên {castTarget.Name}"
                    : $"Xoay vòng {sk.Name}";
                return AutoIntent.CastSkill(sk.Id, castTarget.Id, castTarget.X, castTarget.Z, why);
            }
            if (wk.Length > 0 && warningKey.Length == 0) { warningKey = wk; warningMsg = wm; }
        }

        // Nếu có chiêu đánh thường chưa bật
        if (autoAttackSkill != null && !config.IsSkillDisabled(autoAttackSkill.Id) && self.AutoCastSkillId != autoAttackSkill.Id)
            return AutoIntent.ToggleAutoAttack(autoAttackSkill.Id, $"Bật đánh thường {autoAttackSkill.Name}");

        return null;
    }

    private static AutoEntityInfo PickSpreadTargetIfNeeded(
        SkillDefinition sk,
        AutoPlaySnapshot snap,
        AutoBranchPreset? preset,
        AutoEntityInfo primaryTarget)
    {
        if (preset == null || !preset.Spread.Contains(sk.Id)) return primaryTarget;
        string debuffId = AutoSkillClassifier.PrimaryDebuffId(sk);
        if (string.IsNullOrEmpty(debuffId)) return primaryTarget;
        if (!primaryTarget.HasBuff(debuffId)) return primaryTarget;

        double range = AutoSkillClassifier.EffectiveRange(sk, snap.Self);
        foreach (var enemy in snap.NearbyEnemies)
        {
            if (!enemy.IsAlive || enemy.Id == primaryTarget.Id) continue;
            if (enemy.HasBuff(debuffId)) continue;
            if (double.IsFinite(range) && double.Hypot(enemy.X - snap.Self.X, enemy.Z - snap.Self.Z) > range + 0.05)
                continue;
            return enemy;
        }
        return primaryTarget;
    }

    public static int CountEnemiesNear(IReadOnlyList<AutoEntityInfo> enemies, double x, double z, double radius)
    {
        int count = 0;
        double r2 = radius * radius;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (!e.IsAlive) continue;
            double dx = e.X - x, dz = e.Z - z;
            if (dx * dx + dz * dz <= r2 + 1e-6) count++;
        }
        return count;
    }

    public static (int Count, double Cx, double Cz) ClusterCentroid(
        IReadOnlyList<AutoEntityInfo> enemies,
        AutoEntityInfo anchor,
        double radius)
    {
        int count = 0;
        double sx = 0, sz = 0;
        double r2 = radius * radius;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (!e.IsAlive) continue;
            double dx = e.X - anchor.X, dz = e.Z - anchor.Z;
            if (dx * dx + dz * dz <= r2 + 1e-6)
            {
                count++;
                sx += e.X;
                sz += e.Z;
            }
        }
        if (count == 0) return (1, anchor.X, anchor.Z);
        return (count, sx / count, sz / count);
    }
}
