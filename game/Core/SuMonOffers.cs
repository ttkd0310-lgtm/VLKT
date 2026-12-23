using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public enum SuMonKind { Sweep, Boss, Elite }

/// <summary>Một nhiệm vụ Sư Môn đang chào: quét quái (Mob), săn boss (Boss) hoặc hạ Tinh Anh của loại quái Mob.</summary>
public sealed record SuMonOffer(SuMonKind Kind, int Mob, string Boss, int Count, int Tier)
{
    public string UnitId => Kind == SuMonKind.Boss ? Boss : RepeatableQuestData.SuMonMobs[Mob];
}

// Khác bản gốc (người dùng duyệt): chọn 1 trong 3 nhiệm vụ, Tinh Anh giữa chừng, tối đa 40 quái, không giới hạn số nhiệm vụ mỗi trận.
// Bậc, dải quái / boss và công thức thưởng vẫn theo JASS.
public static partial class SuMonRules
{
    public const int MaxSweepCount = 40;
    /// <summary>
    /// Khác bản gốc (người dùng duyệt): mọi nguồn cho điểm sư môn và lượt tích lũy đều nhân hệ số này, còn mốc và giá đổi giữ nguyên.
    /// Quà mốc tích lũy (500 điểm) không nhân thêm vì mốc đã tới nhanh gấp đôi.
    /// </summary>
    public const int EarnRate = 2;
    /// <summary>Số nhiệm vụ còn phải làm để tích lũy đạt <paramref name="target"/>.</summary>
    public static int QuestsUntil(RepeatableQuestState st, int target) => (Math.Max(0, target - st.SuMonPoints) + EarnRate - 1) / EarnRate;
    /// <summary>Số Tinh Anh cần hạ của nhiệm vụ Tinh Anh.</summary>
    public const int EliteHuntCount = 3;
    /// <summary>Trong nhiệm vụ quét quái, một Tinh Anh được tính bằng chừng này quái thường.</summary>
    public const int EliteKillWorth = 10;

    /// <summary>
    /// Ba nhiệm vụ theo bậc hiện tại, không lặp mục tiêu vừa làm. Bậc 1 không có boss (JASS), và boss (thưởng ×2)
    /// không chào hai lần liên tiếp: khi đó thay bằng một nhiệm vụ quét quái thứ hai.
    /// <paramref name="bossPresent"/>: nhiều boss chỉ ra theo lịch, nên chỉ chào boss đang có mặt.
    /// <paramref name="partyTargets"/>: mục tiêu đồng đội đang làm, được ưu tiên nếu nằm trong dải của mình để cùng đánh.
    /// </summary>
    public static List<SuMonOffer> RollOffers(RepeatableQuestState st, Random rng, IReadOnlyCollection<string>? partyTargets = null,
        Func<string, bool>? bossPresent = null)
    {
        var b = Bands.First(x => st.SuMonPoints < x.Below);
        var mobs = Enumerable.Range(b.MobLo, b.MobHi - b.MobLo + 1).Select(m => NormalizeMob(b.Tier, m)).Distinct()
            .Where(m => RepeatableQuestData.SuMonMobs[m] != st.SuMonLastTarget).ToList();
        var used = new HashSet<int>();
        int PickMob(bool preferParty)
        {
            var pool = mobs.Where(m => !used.Contains(m)).ToList();
            if (pool.Count == 0) pool = mobs;
            var shared = preferParty && partyTargets != null
                ? pool.Where(m => partyTargets.Contains(RepeatableQuestData.SuMonMobs[m])).ToList() : new List<int>();
            if (shared.Count > 0) pool = shared;
            int pick = pool[rng.Next(pool.Count)];
            used.Add(pick);
            return pick;
        }
        SuMonOffer Sweep(bool preferParty) => new(SuMonKind.Sweep, PickMob(preferParty), "", Math.Min(b.Count, MaxSweepCount), b.Tier);

        var offers = new List<SuMonOffer> { Sweep(true) };
        bool bossLast = st.SuMonLastTarget != "" && RepeatableQuestData.SuMonBosses.Contains(st.SuMonLastTarget);
        var bosses = b.BossLo == 0 || bossLast ? new List<string>()
            : Enumerable.Range(b.BossLo, b.BossHi - b.BossLo + 1).Select(i => RepeatableQuestData.SuMonBosses[i])
                .Where(id => bossPresent == null || bossPresent(id)).ToList();
        if (bosses.Count > 0)
        {
            var shared = partyTargets == null ? new List<string>() : bosses.Where(partyTargets.Contains).ToList();
            if (shared.Count > 0) bosses = shared;
            offers.Add(new(SuMonKind.Boss, 0, bosses[rng.Next(bosses.Count)], 1, b.Tier));
        }
        else offers.Add(Sweep(false));
        offers.Add(new(SuMonKind.Elite, PickMob(false), "", EliteHuntCount, b.Tier));
        return offers;
    }

    private static List<SuMonOffer> RollOffers(RepeatableQuestEnv env)
        => RollOffers(env.State, env.Rng, env.PartySuMonTargets, env.SuMonBossPresent);

    /// <summary>Nhận nhiệm vụ thứ <paramref name="index"/> (từ 0) trong danh sách đang chào.</summary>
    public static RepeatableResult Choose(RepeatableQuestEnv env, int index)
    {
        var st = env.State;
        if (st.SuMonActive) { env.Say("Bạn đang có nhiệm vụ Sư Môn!"); return env.Done(false); }
        if (index < 0 || index >= st.SuMonOffers.Count) { env.Say("Nhiệm vụ này không còn, hãy gặp Chưởng Môn."); return env.Done(false); }
        var o = st.SuMonOffers[index];
        if (o.Kind == SuMonKind.Boss && env.SuMonBossPresent?.Invoke(o.Boss) == false)
        {
            st.SuMonOffers = RollOffers(env);
            env.Say($"{env.UnitName(o.Boss)} đã rời đi, Chưởng Môn giao nhiệm vụ khác.");
            return env.Done(false);
        }
        st.SuMonMob = o.Mob;
        st.SuMonBoss = o.Boss;
        st.SuMonRemaining = st.SuMonTotal = o.Count;
        st.SuMonTier = o.Tier;
        st.SuMonEliteHunt = o.Kind == SuMonKind.Elite;
        st.SuMonEliteDone = false;
        st.SuMonLastTarget = o.UnitId;
        st.SuMonOffers = new();
        st.SuMonAccepted++;
        env.Say($"Tiếp nhận nhiệm vụ Sư Môn. {TaskText(env)}");
        return env.Done();
    }

    public static string OfferTitle(SuMonOffer o, Func<string, string> unitName) => o.Kind switch
    {
        SuMonKind.Boss => $"Săn thủ lĩnh {unitName(o.UnitId)}",
        SuMonKind.Elite => $"Hạ {o.Count} Tinh Anh {unitName(o.UnitId)}",
        _ => $"Tiêu diệt {o.Count} {unitName(o.UnitId)}",
    };

    /// <summary>Thưởng cơ bản hiển thị trước khi nhận (cùng công thức lúc trả, chưa tính Lệnh Thư ×2).</summary>
    public static (long Exp, int Diem, int DanhVong) RewardPreview(RepeatableQuestEnv env, int tier, bool boss)
        => BaseReward(env, tier, 1, boss ? 2 : 1);

    /// <summary>Cần có một Tinh Anh nhiệm vụ gần người chơi: nhiệm vụ Tinh Anh, hoặc quét quái đã diệt được nửa số.</summary>
    public static bool NeedsElite(RepeatableQuestState st)
    {
        if (!st.SuMonActive || st.SuMonRemaining <= 0 || st.SuMonBoss != "") return false;
        if (st.SuMonEliteHunt) return true;
        return st.SuMonTotal > 0 && !st.SuMonEliteDone && st.SuMonRemaining * 2 <= st.SuMonTotal;
    }

    /// <summary>Dấu trên đầu Chưởng Môn: '?' chờ trả, '!' có thể nhận, '\0' đang làm dở.</summary>
    public static char Marker(RepeatableQuestState st) => !st.SuMonActive ? '!' : st.SuMonRemaining <= 0 ? '?' : '\0';

    private static int NormalizeMob(int tier, int mob) => tier != 15 ? mob : mob switch { 51 => 48, 52 => 49, _ => mob }; // JASS
}
