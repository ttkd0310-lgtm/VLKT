using System;
using System.Collections.Generic;

namespace VLKT.Core.AutoPlay;

/// <summary>
/// Bộ não điều phối Auto theo thứ tự ưu tiên:
/// Sinh tồn → Dừng khẩn cấp (mức 3) → Chuỗi chiêu đang mở → Buff/Toggle → Mật tịch V → Hỗ trợ đồng đội →
/// Để dành (phòng thủ/bộc phát) → Chuỗi chiêu/Nộ khí → Xoay vòng → Lấp chỗ → Nhặt đồ / Di chuyển (mức 3).
/// </summary>
public static class AutoPlayBrain
{
    public const double ManualGraceSeconds = 0.3;
    /// <summary>Chờ niệm chiêu tối đa bao lâu trước khi Auto ra lệnh khác (kênh dài nhất đã port ~15 s).</summary>
    public const double MaxChannelWaitSeconds = 20.0;

    public static AutoIntent Decide(
        AutoPlaySnapshot snap,
        AutoPlayConfig config,
        AutoBranchPreset? preset,
        AutoPlayState state)
    {
        if (config.Tier == AutoPlayTier.Off || !snap.Self.IsAlive)
            return AutoIntent.None();

        // Xác định mục tiêu hiện tại:
        // Mức 2 (Chiến đấu): CHỈ lấy mục tiêu người chơi đang chọn. Không tự chọn, không di chuyển.
        // Mức 3 (Treo máy): tự chọn quái trong bán kính điểm neo.
        AutoEntityInfo? target = config.Tier == AutoPlayTier.Survival ? null : config.Tier == AutoPlayTier.Afk
            ? AutoTargetPicker.Pick(snap, config, preset, state)
            : (snap.SelectedTarget is { IsAlive: true } st ? st : null);
        state.UpdateCombatTimer(snap.NowSeconds, target);

        bool boss = config.UsesBoss(target?.IsBoss == true);
        if (boss) config = config.ForBoss();
        var sequence = state.Sequence;
        bool custom = sequence.Prepare(snap, target, boss, config, preset, state.Log);
        state.RecordHpSample(snap.NowSeconds, snap.Self.HpPct);

        // 1. Sinh tồn (mọi mức >= 1): thuốc và cứu nguy
        var survival = AutoSurvivalRules.Decide(snap, config);
        if (survival != null)
        {
            bool inManualGrace = (snap.NowSeconds - snap.LastManualInputSeconds) < ManualGraceSeconds;
            if (survival.Kind == AutoIntentKind.UsePotion || !inManualGrace)
                return survival;
        }

        if (config.Tier == AutoPlayTier.Survival)
            return AutoIntent.None();

        // Đang niệm chiêu (Cổ thuật 1,5 s, múa, vận công...): mọi lệnh đánh/đi/chiêu khác đều cắt ngang nó,
        // chiêu mất trắng mà vẫn tốn nội lực. Chờ niệm xong; thuốc ở bước sinh tồn trên vẫn được dùng.
        // Giới hạn chờ để một kênh không có hạn (nếu có) không làm Auto đứng im mãi.
        if (!snap.Self.IsChanneling) state.ChannelSinceSeconds = -1;
        else
        {
            if (state.ChannelSinceSeconds < 0) state.ChannelSinceSeconds = snap.NowSeconds;
            if (snap.NowSeconds - state.ChannelSinceSeconds < MaxChannelWaitSeconds)
                return AutoIntent.None("Đang niệm chiêu");
        }

        // Trong 0,3s sau khi người chơi bấm tay: không gửi lệnh chiêu/di chuyển
        if ((snap.NowSeconds - snap.LastManualInputSeconds) < ManualGraceSeconds)
            return AutoIntent.None("Nhường thao tác tay");

        // 1a. Mức 3: kiểm tra rút về neo và dừng nếu hết thuốc + máu nguy hiểm
        if (config.Tier == AutoPlayTier.Afk)
        {
            var retreat = AutoMovementRules.CheckRetreatAndStop(snap, config, state);
            if (retreat != null) return retreat;
        }

        string warnKey = "", warnMsg = "";
        void CollectWarn(string wk, string wm)
        {
            if (warnKey.Length == 0 && wk.Length > 0) { warnKey = wk; warnMsg = wm; }
        }

        AutoResourceRules.CheckLowItemWarnings(snap, config, preset, out var iwk, out var iwm);
        CollectWarn(iwk, iwm);

        // 1b. Nếu đang có cửa sổ chuỗi chiêu mở: bước kế tiếp thắng mọi chiêu khác, chỉ sau cứu nguy!
        if (custom && sequence.InChain && target != null)
        {
            var approach = AutoMovementRules.DecideMoveToTarget(snap, config, preset, state, target, sequence.NextRange(snap.Self));
            return approach ?? sequence.Decide(snap, config, target);
        }
        if (!custom && target != null && snap.Self.ComboWindows.Count > 0)
        {
            var activeCombo = AutoComboPlanner.Decide(snap, config, preset, state, target);
            if (activeCombo != null) return activeCombo;
        }

        // 1c. Điều kiện chuẩn bị (gọi thú triệu hồi như Cương Thi khi chưa có)
        var prepIntent = AutoRotationRules.DecidePreparation(snap, config, preset, out var prwk, out var prwm);
        CollectWarn(prwk, prwm);
        if (prepIntent != null) return prepIntent;

        // 2. Buff / Toggle (chạy cả khi không có quái đối với Toggle và Buff tự do)
        var buffIntent = AutoRotationRules.DecideSupportAndBuffs(snap, config, preset, target, out var bwk, out var bwm);
        CollectWarn(bwk, bwm);
        if (buffIntent != null) return buffIntent;

        // 3. Mật tịch giang hồ phím V (buff duy trì chạy cả ngoài trận; Lăng Ba khi chạy xa ở mức 3)
        double plannedTravel = 0;
        if (config.Tier == AutoPlayTier.Afk)
        {
            if (target != null)
                plannedTravel = double.Hypot(target.X - snap.Self.X, target.Z - snap.Self.Z);
            else if (state.HasAnchor)
                plannedTravel = double.Hypot(state.AnchorX - snap.Self.X, state.AnchorZ - snap.Self.Z);
        }
        var tomeIntent = AutoJianghuTomeRules.Decide(snap, config, state, target, plannedTravel, out var jwk, out var jwm);
        CollectWarn(jwk, jwm);
        if (tomeIntent != null) return tomeIntent;

        // 4. Hỗ trợ đồng đội (giai đoạn 6 — nối trực tiếp vào đây khi triển khai)
        if (config.EnablePartySupport && snap.NearbyAllies.Count > 0)
        {
            var partyIntent = AutoPartySupportRules.Decide(snap, config, preset, out var pwk, out var pwm);
            CollectWarn(pwk, pwm);
            if (partyIntent != null) return partyIntent;
        }

        // 5. Không có mục tiêu:
        if (target == null)
        {
            if (config.Tier == AutoPlayTier.Afk)
            {
                var lootIntent = AutoMovementRules.TryPickupLoot(snap, config, state);
                if (lootIntent != null) return lootIntent;

                var returnIntent = AutoMovementRules.DecideReturnToAnchor(snap, config, state);
                if (returnIntent != null) return returnIntent;
            }
            return AutoIntent.None("Chưa có mục tiêu", warnKey, warnMsg);
        }

        // 6. Mức 3: di chuyển vào tầm đánh nếu mục tiêu còn xa
        if (config.Tier == AutoPlayTier.Afk)
        {
            var moveIntent = AutoMovementRules.DecideMoveToTarget(snap, config, preset, state, target,
                custom ? sequence.NextRange(snap.Self) : double.PositiveInfinity);
            if (moveIntent != null) return moveIntent;
        }

        // 7. Chiêu để dành (phòng thủ / bộc phát)
        var reserveIntent = AutoRotationRules.DecideReserveSkills(snap, config, preset, state, target, out var rwk, out var rwm, custom);
        CollectWarn(rwk, rwm);
        if (reserveIntent != null) return reserveIntent;

        // 8. Chuỗi chiêu (mở chuỗi mới khi đủ nộ)
        if (custom) return sequence.Decide(snap, config, target);
        var comboIntent = AutoComboPlanner.Decide(snap, config, preset, state, target);
        if (comboIntent != null) return comboIntent;

        // 9. Tài nguyên phái (tích/xả/giữ nộ khí)
        var resourceIntent = AutoResourceRules.DecideNoKhi(snap, config, preset, target, out var blockedSpenders, out var nwk, out var nwm);
        CollectWarn(nwk, nwm);
        if (resourceIntent != null) return resourceIntent;

        if (AutoComboPlanner.NeedsNoKhiToOpenCombo(snap, config, preset, target, out int needNk, out var comboIds))
        {
            foreach (var cid in comboIds) blockedSpenders.Add(cid);
            var builders = new List<SkillDefinition>();
            foreach (var sk in snap.BranchSkills)
                if (snap.Self.SkillLevels.GetValueOrDefault(sk.Id, 0) > 0 && AutoResourceRules.IsNoKhiBuilder(sk))
                    builders.Add(sk);
            var buildForCombo = AutoResourceRules.TryCastBestBuilder(builders, snap, config, target, $"Tích nộ mở chuỗi ({snap.Self.NoKhi}/{needNk})");
            if (buildForCombo != null) return buildForCombo;
        }

        // 10. Xoay vòng chiêu tấn công (đánh lan, đánh đơn, rải độc, lấp chỗ)
        var offIntent = AutoRotationRules.DecideOffensiveRotation(snap, config, preset, target, blockedSpenders, out var owk, out var owm);
        CollectWarn(owk, owm);
        if (offIntent != null) return offIntent;

        // 11. Mức 3: nếu mọi chiêu đang hồi -> gửi lệnh đánh thường vào mục tiêu
        if (config.Tier == AutoPlayTier.Afk && config.BasicWhileWaiting)
            return AutoIntent.AttackTarget(target.Id, target.X, target.Z, $"Đánh thường {target.Name}");

        return AutoIntent.None("", warnKey, warnMsg);
    }
}
