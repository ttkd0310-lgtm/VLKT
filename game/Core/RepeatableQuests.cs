using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

// Port từ war3map.readable.j: Dã Tẩu (z1x/z1w/z1N, Sil/S8U/SiI/wD/SD1), Sư Môn (z1W/z1f/z1u/z1a/zX0/zXp,
// SS9/SHu/SSG/SF8/SDo/SSl) và chuỗi Tân Thủ (z_y/z_k/z_I, lY[15]).
// Verified by tools/script-analysis/verify-quest-init.mjs: Fh=1000, SDa=10 (khớp KinhMachSystem.ChanKhiUnit=FZ),
// FZ=Fh*SDa=10000, dF=2*VOb*SDa=100000 (khớp "50 vạn kinh nghiệm"=5*dF của mốc Sư Môn).

public static class RepeatableQuestConst
{
    public const int Fh = 1000;
    private const int SDa = 10, VOb = 5000;
    public const int FZ = Fh * SDa;
    public const int DF = 2 * VOb * SDa;
}

public sealed class RepeatableQuestState
{
    // ---- Lưu vĩnh viễn (tích lũy, mốc, sách Sư Môn) ----
    public int DaTauPoints { get; set; }                 // wD tích lũy Dã Tẩu
    public int DaTauMilestone { get; set; }              // SD1: số mốc đã nhận
    public List<int> PendingGear { get; set; } = new();   // mốc có trang bị chưa có dữ liệu → bù khi có
    public int SuMonPoints { get; set; }                 // SDo tích lũy Sư Môn
    public int SuMonMilestone { get; set; }              // SSl: số mốc đã nhận
    public bool HasMatTich { get; set; }                 // qV (z_2)
    public List<int> YeuQuyet { get; set; } = new();      // qn (zoT)
    public int TanThuStage { get; set; }                 // lY[15]
    public int TanThuRabbits { get; set; }               // E9[15]
    public bool TanThuRewardGiven { get; set; }          // SSn
    // Vật phẩm sự kiện (z1U/z13/z1Y) và đổi đá quý (fQio4)
    public int DieuGiayTotal { get; set; }               // GJ
    public int KyYeuTotal { get; set; }                  // GM[2k+1]
    public int LuuButTotal { get; set; }                 // GM[2k+2]
    public bool DieuGiayClaimed { get; set; }            // SS3
    public bool KyYeuClaimed { get; set; }               // SDX[2k+1]
    public bool LuuButClaimed { get; set; }              // SDX[2k+2]
    public int MountShards { get; set; }                 // Gt Mảnh Thú Cưỡi
    public int GemAccum { get; set; }                    // nm tích lũy đá quý

    // ---- Dã Tẩu: lượt 30 nhiệm vụ, giữ qua các lần chơi, tự sang lượt mới ----
    public int DaTauDone { get; set; }                   // S8U
    public int DaTauFreeCancels { get; set; }            // lượt hủy miễn phí theo Lịch Duyệt đã dùng trong lượt
    public int DaTauSelector { get; set; }               // Sil (0 = chưa nhận)
    public bool Truy1 { get; set; }                      // Sia/Sir/Siv/SiP: mỗi lượt chỉ rơi một lần
    public bool Truy2 { get; set; }
    public bool Truy3 { get; set; }
    public bool Truy4 { get; set; }
    public bool DaTauNpcItemGiven { get; set; }          // Sic

    // ---- Theo trận (reset khi EnterMatch) ----
    public Guid MatchId { get; set; }
    public int SuMonAccepted { get; set; }               // S8y
    public int SuMonCancels { get; set; }                // SFH
    public int SuMonMob { get; set; }                    // SS9 (chỉ số S8T)
    public string SuMonBoss { get; set; } = "";          // SHu
    public int SuMonRemaining { get; set; }              // SSG
    public int SuMonTier { get; set; }                   // SF8
    public bool SuMonInMatThat { get; set; }             // SHJ
    // Không có trong JASS: xem SuMonOffers.cs
    public List<SuMonOffer> SuMonOffers { get; set; } = new();
    public int SuMonTotal { get; set; }                  // số quái lúc nhận
    public bool SuMonEliteHunt { get; set; }             // chỉ tính Tinh Anh
    public bool SuMonEliteDone { get; set; }             // đã hạ Tinh Anh giữa chừng
    public string SuMonLastTarget { get; set; } = "";    // mục tiêu gần nhất, không chào lại ngay
    public int DieuGiayUsed { get; set; }                // G4 (< 10)
    public int KyYeuLuuButUsed { get; set; }             // GP (< 30)
    public bool TuyetTheCharm { get; set; }              // S2Y
    // Nhiệm vụ Bang Hội (DUX, chỉ trong trận)
    public int GuildItemSel { get; set; }
    public bool GuildItemDone { get; set; }
    public int GuildMobSel { get; set; }
    public int GuildMobLeft { get; set; }                // Si2 - FD
    public bool GuildMobDone { get; set; }
    public int GuildDungeon { get; set; }
    public bool GuildDungeonFlag { get; set; }           // DUK
    public bool GuildDungeonDone { get; set; }

    public bool SuMonActive => SuMonMob != 0 || SuMonBoss != "";

    public void EnterMatch(Guid matchId)
    {
        if (matchId == Guid.Empty || MatchId == matchId) return;
        MatchId = matchId;
        SuMonAccepted = SuMonCancels = 0;   // nhiệm vụ đang làm và danh sách đang chào giữ qua trận mới
        SuMonInMatThat = false;
        TuyetTheCharm = false;
        DieuGiayUsed = KyYeuLuuButUsed = 0;
        GuildItemSel = GuildMobSel = GuildMobLeft = GuildDungeon = 0;
        GuildItemDone = GuildMobDone = GuildDungeonFlag = GuildDungeonDone = false;
    }
}

/// <summary>Bối cảnh áp thưởng — tách khỏi ContentDatabase để test thuần Core.</summary>
public sealed class RepeatableQuestEnv
{
    public required ProgressionState Prog { get; init; }
    public required Inventory Inv { get; init; }
    public required CombatEntity Hero { get; init; }
    public Random Rng { get; init; } = Random.Shared;
    /// <summary>Chỉ số vật phẩm JASS (itemId trong Links) → id runtime; null nếu chưa có dữ liệu.</summary>
    public Func<int, string?> ResolveItem { get; init; } = _ => null;
    public Func<string, bool> IsStackable { get; init; } = _ => true;
    public Func<string, string> UnitName { get; init; } = id => id;

    public RepeatableQuestState State => Prog.Repeatable;
    public int GuildRank => string.IsNullOrWhiteSpace(Prog.GuildName) ? 0 : Math.Clamp(Prog.GuildLevel, 0, 11);

    public double DaTauMultiplier()
    {
        if (GuildRank == 0 || Prog.GuildDaTauFactor is not (>= 0 and <= 18)) return 1;
        int be = Prog.GuildDaTauFactor.Value / 2;
        return 1 + .01 * ((GuildRank + be) * (be - 1));
    }

    public int SuMonBonusPercent()
    {
        if (GuildRank == 0 || Prog.GuildMemberDivisor is < 1 or > 18 ||
            Prog.GuildMemberWeight is < 1 or > 45 || Prog.GuildMemberBonus is < 0 or > 18) return 0;
        return GuildRank * Prog.GuildMemberWeight / Prog.GuildMemberDivisor + Prog.GuildMemberBonus;
    }

    /// <summary>Mã quái / boss Sư Môn đồng đội đang làm, để chào nhiệm vụ trùng mục tiêu.</summary>
    public IReadOnlyCollection<string>? PartySuMonTargets { get; init; }
    /// <summary>Boss Sư Môn đang có mặt trên bản đồ (null = coi như luôn có).</summary>
    public Func<string, bool>? SuMonBossPresent { get; init; }

    public List<string> Lines { get; } = new();

    public void Say(string s) => Lines.Add(s);

    public RepeatableResult Done(bool ok = true) => new(ok, Lines.ToList());

    // ----- Nguồn thưởng (Vs8/VsS/VsV/Vs2/Vsl/Vpm) -----
    public void GiveExp(long amount)
    {
        if (amount > 0) Prog.AddExp(Hero, amount, out _);
    }

    /// <summary>VsS: tổng tiền theo bạc, 1 vàng = Fh bạc (E5/Fh = vàng, phần dư = bạc).</summary>
    public void GiveBac(long amount)
    {
        if (amount <= 0) return;
        // Bản gốc kẹp ở 9.999 vàng vì giới hạn lưu trữ của WC3; ở đây chỉ chặn tràn số.
        // Cộng riêng phần bạc và phần vàng để không phải quy đổi cả ví ra bạc (dễ tràn long).
        const long fh = RepeatableQuestConst.Fh;
        long silver = Inv.Silver + amount % fh;
        long addGold = amount / fh + silver / fh;
        if (Inv.Gold > long.MaxValue - addGold) { Inv.Gold = long.MaxValue; Inv.Silver = fh - 1; return; }
        Inv.Gold += addGold;
        Inv.Silver = silver % fh;
    }

    public bool SpendBac(long amount)
    {
        long total = Inv.Gold * RepeatableQuestConst.Fh + Inv.Silver;
        if (total < amount) return false;
        total -= amount;
        Inv.Gold = total / RepeatableQuestConst.Fh;
        Inv.Silver = total % RepeatableQuestConst.Fh;
        return true;
    }

    public void GiveDanhVong(int amount)
    {
        if (amount <= 0) return;
        Prog.DanhVong = (int)Math.Min(int.MaxValue, (long)Prog.DanhVong + amount); // không còn trần VsV, chỉ chặn tràn số
    }

    public void GiveHoatBat(int amount)
    {
        foreach (var line in HoatBatRules.Gain(Prog, amount)) Say(line);
    }

    public int CountItem(int jassItem)
    {
        string? id = ResolveItem(jassItem);
        return id == null ? 0 : Inv.Bag.Where(i => i.ItemId == id).Sum(i => i.Quantity);
    }

    public bool TakeItem(int jassItem, int qty = 1)
    {
        string? id = ResolveItem(jassItem);
        return id != null && Inv.RemoveItem(id, qty);
    }

    /// <summary>Vpm: phát vật phẩm; chưa giao được → xếp hàng chờ giao (không mất thưởng). false nếu chưa có dữ liệu vật phẩm.</summary>
    public bool GiveItem(int jassItem, int qty = 1)
    {
        string? id = ResolveItem(jassItem);
        if (id == null) return false;
        if (!Inv.AddItem(id, qty, IsStackable(id)))
            Inv.PendingStageRewards[id] = Inv.PendingStageRewards.GetValueOrDefault(id) + qty;
        return true;
    }

    public bool HasFreeSlot => Inv.HasFreeSlot();
}

public sealed record RepeatableResult(bool Ok, List<string> Lines)
{
    public string Message => string.Join("\n", Lines);
}

// =====================================================================================
// DÃ TẨU
// =====================================================================================
public static class DaTauRules
{
    /// <summary>S8U = 30. Bản gốc dừng ở đây tới hết trận; bản Godot cố ý mở lượt mới, không giới hạn số lượt và số lần hủy.</summary>
    public const int RoundLength = 30;
    public static readonly int[] MilestoneThresholds = { 50, 100, 150, 200, 250, 300, 350, 400, 500, 600, 700, 800, 900, 1000 };
    // zok(...) ở các mốc 200..900 (0x13ED..0x13F1, 0x1F41..0x1F45); 0 = mốc không có trang bị
    public static readonly int[] MilestoneGear = { 0, 0, 0, 5101, 5102, 5103, 5104, 5105, 8001, 8002, 8003, 8004, 8005, 0 };
    private static readonly int[] HighItems = { 282, 283, 285, 289, 292, 295, 297, 299, 300 }; // ubertip PaMJ[53..61]

    /// <summary>Cận trên của GetRandomInt(12, x) theo tích lũy (75% trường hợp).</summary>
    public static int PoolMax(int points) => points switch
    {
        < 50 => 24, < 100 => 36, < 150 => 41, < 200 => 46, < 250 => 51, < 300 => 56,
        < 350 => 61, < 400 => 64, < 500 => 67, < 600 => 70, _ => 73
    };

    /// <summary>OV — hệ số thưởng theo tích lũy.</summary>
    public static double RewardMultiplier(int points) => points switch
    {
        < 50 => 1.0, < 100 => 1.2, < 150 => 1.4, < 200 => 1.5, < 250 => 1.6, < 300 => 1.7,
        < 350 => 1.8, < 400 => 1.9, < 500 => 2.0, < 600 => 2.1, < 700 => 2.2, < 800 => 2.3,
        < 900 => 2.4, _ => 2.5
    };

    /// <summary>Sil (12..89) → chỉ số vật phẩm JASS cần giao.</summary>
    public static int ItemIndex(int selector) =>
        selector <= 64 ? selector
        : selector <= 73 ? HighItems[selector - 65]
        : 460 + (selector - 74);

    public static string Hint(int selector) => RepeatableQuestData.DaTauHints[selector - 12];

    /// <summary>Vật phẩm JASS có thể là vật phẩm Dã Tẩu yêu cầu (mọi giá trị ItemIndex của Sil 12..89).</summary>
    public static bool IsQuestItem(int jassIndex) =>
        jassIndex is (>= 12 and <= 64) or (>= 460 and <= 475) || Array.IndexOf(HighItems, jassIndex) >= 0;

    public static int RollSelector(RepeatableQuestState st, Random rng)
    {
        if (rng.Next(1, 5) == 1) return rng.Next(74, 90);
        return rng.Next(12, PoolMax(st.DaTauPoints) + 1);
    }

    /// <summary>z1x: nói chuyện với Dã Tẩu — nhận nhiệm vụ mới hoặc giao vật phẩm.</summary>
    public static RepeatableResult Talk(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (st.DaTauSelector == 0)
        {
            if (st.DaTauDone >= RoundLength) StartNextRound(st);
            st.DaTauSelector = RollSelector(st, env.Rng);
            st.DaTauNpcItemGiven = false;
            env.Say($"Tiếp nhận nhiệm vụ Dã Tẩu {st.DaTauDone + 1}/{RoundLength}. Tìm vật phẩm {Hint(st.DaTauSelector)} giao cho Dã Tẩu!");
            return env.Done();
        }

        double q9 = st.DaTauDone >= 20 ? 1.5 : 1.0;
        if (!env.TakeItem(ItemIndex(st.DaTauSelector)))
        {
            env.Say("Chưa tìm thấy vật phẩm được yêu cầu!");
            return env.Done(false);
        }

        double ov = RewardMultiplier(st.DaTauPoints);
        st.DaTauPoints++;
        st.DaTauSelector = 0;
        st.DaTauNpcItemGiven = false;
        st.DaTauDone++;
        env.Say($"Hoàn thành nhiệm vụ Dã Tẩu nhận được phần thưởng! Tích lũy: {st.DaTauPoints}");
        env.GiveHoatBat(HoatBatRules.DaTau);

        double guild = env.DaTauMultiplier();
        long silver; int danhVong;
        if (st.DaTauDone is 20 or 30)
        {
            env.GiveExp((long)(2 * RepeatableQuestConst.DF * ov));
            silver = (long)((st.DaTauDone - 14) * RepeatableQuestConst.Fh * ov * guild);
            danhVong = (int)(200 * q9 * ov * guild);
            env.GiveHoatBat(HoatBatRules.DaTauBig);
            int roll = env.Rng.Next(1, 101);
            // Vbq → FU → lPjpu cộng ngân quỹ, không tạo vật phẩm hay cộng bạc.
            int units = roll <= 10 ? 4 : roll <= 30 ? 2 : 1;
            int amount = units * 5 * RepeatableQuestConst.Fh;
            env.Prog.AddPoint("ngan_quy", amount);
            env.Say($"Nhận được Ngân Phiếu {amount} Lượng! Ngân quỹ bang hội +{amount}.");
        }
        else
        {
            env.GiveExp((long)(2 * RepeatableQuestConst.FZ * q9 * ov * guild));
            silver = (long)(2.65 * RepeatableQuestConst.Fh * q9 * ov * (1.0 + 0.04 * st.DaTauDone) * guild);
            danhVong = (int)((40 + 2 * st.DaTauDone) * q9 * ov * guild);
        }
        if (st.DaTauDone == 10) silver += RepeatableQuestConst.FZ;
        env.GiveBac(silver);
        env.GiveDanhVong(danhVong);
        env.Say($"Bạn nhận được {silver} bạc, {danhVong} danh vọng");

        if (env.Rng.NextDouble() * 100 <= 10 && env.GiveItem(136)) env.Say("Nhận được 1 Hạt Giống Tứ Linh!");
        if (env.Rng.NextDouble() * 100 <= 10 && env.GiveItem(182)) env.Say("Bạn nhận được 1 Bộ Nấu Bếp!");
        int cs = env.Hero.ChuyenSinh;
        if (env.Rng.NextDouble() * 100 <= 6 && !st.Truy1 && cs >= 1) { st.Truy1 = true; env.GiveItem(419); }
        if (env.Rng.NextDouble() * 100 <= 5 && !st.Truy2 && cs >= 3) { st.Truy2 = true; env.GiveItem(420); }
        if (env.Rng.NextDouble() * 100 <= 4 && !st.Truy3 && cs >= 5) { st.Truy3 = true; env.GiveItem(421); }
        if (env.Rng.NextDouble() * 100 <= 3 && !st.Truy4 && cs >= 7) { st.Truy4 = true; env.GiveItem(422); }
        return env.Done();
    }

    private static void StartNextRound(RepeatableQuestState st)
    {
        st.DaTauDone = st.DaTauFreeCancels = 0;
        st.Truy1 = st.Truy2 = st.Truy3 = st.Truy4 = false;
    }

    /// <summary>z1N: hủy nhiệm vụ đang làm. Dùng lượt miễn phí theo Lịch Duyệt trước, sau đó mỗi lần trừ 1 tích lũy.</summary>
    public static RepeatableResult Cancel(RepeatableQuestEnv env)
    {
        var st = env.State;
        int free = LichDuyetRules.FreeDaTauCancels(LichDuyetRules.Level(env.Prog)) - st.DaTauFreeCancels;
        if (st.DaTauSelector == 0)
        {
            env.Say("Bạn chưa nhận nhiệm vụ!");
            return env.Done(false);
        }
        st.DaTauSelector = 0;
        st.DaTauNpcItemGiven = false;
        if (free > 0)
        {
            st.DaTauFreeCancels++;
            env.Say($"Đã hủy nhiệm vụ Dã Tẩu, không mất tích lũy. Lượt hủy miễn phí còn lại: {free - 1}.");
            return env.Done();
        }
        if (st.DaTauPoints > 0) st.DaTauPoints--;
        env.Say($"Bạn đã hủy bỏ nhiệm vụ Dã Tẩu hiện tại. Tích lũy còn {st.DaTauPoints}.");
        return env.Done();
    }

    /// <summary>z1w: nhận thưởng mốc tích lũy (mỗi lần một mốc theo thứ tự).</summary>
    public static RepeatableResult ClaimMilestone(RepeatableQuestEnv env)
    {
        var st = env.State;
        DeliverPendingGear(env);
        int i = st.DaTauMilestone;
        if (i >= MilestoneThresholds.Length || st.DaTauPoints < MilestoneThresholds[i])
        {
            env.Say(i >= MilestoneThresholds.Length ? "Bạn đã nhận hết thưởng mốc Dã Tẩu." : $"Chưa đạt mốc tích lũy {MilestoneThresholds[i]}.");
            return env.Done(false);
        }
        int gear = MilestoneGear[i];
        st.DaTauMilestone++;
        int bac = 3 * (i + 1) * RepeatableQuestConst.FZ;
        int danhVong = (3 + i) * RepeatableQuestConst.Fh;
        env.GiveBac(bac);
        env.GiveDanhVong(danhVong);
        if (gear != 0 && !env.GiveItem(gear)) st.PendingGear.Add(gear);
        env.Say($"Nhận thưởng mốc Dã Tẩu {MilestoneThresholds[i]}: {bac} bạc, {danhVong} danh vọng" +
            (gear != 0 ? (st.PendingGear.Contains(gear) ? $" (trang bị #{gear} chưa có dữ liệu, sẽ bù khi có)" : $", trang bị #{gear}") : ""));
        return env.Done();
    }

    public static void DeliverPendingGear(RepeatableQuestEnv env)
    {
        var st = env.State;
        foreach (int g in st.PendingGear.ToArray())
            if (env.HasFreeSlot && env.GiveItem(g)) { st.PendingGear.Remove(g); env.Say($"Nhận trang bị mốc Dã Tẩu #{g}."); }
    }

    public static string StatusLine(RepeatableQuestState st) => st.DaTauSelector == 0
        ? $"Nhiệm vụ trong lượt: {st.DaTauDone}/{RoundLength}. Tích lũy nhiệm vụ: {st.DaTauPoints}  Tới gặp Dã Tẩu tiếp nhận nhiệm vụ"
        : $"Nhiệm vụ trong lượt: {st.DaTauDone}/{RoundLength}. Tích lũy nhiệm vụ: {st.DaTauPoints}\nTìm vật phẩm {Hint(st.DaTauSelector)} giao cho Dã Tẩu!";
}

// =====================================================================================
// SƯ MÔN
// =====================================================================================
public static partial class SuMonRules
{
    private readonly record struct Band(int Below, int Tier, int MobLo, int MobHi, int Count, int BossLo, int BossHi);

    private static readonly Band[] Bands =
    {
        new(10, 1, 3, 5, 20, 0, 0),
        new(20, 2, 6, 8, 25, 1, 2),
        new(30, 3, 9, 11, 30, 2, 3),
        new(40, 4, 12, 14, 35, 3, 4),
        new(50, 5, 16, 18, 40, 4, 5),
        new(60, 6, 18, 20, 45, 5, 6),
        new(70, 7, 21, 23, 50, 5, 6),
        new(80, 8, 24, 26, 55, 6, 7),
        new(100, 9, 27, 30, 60, 6, 8),
        new(120, 10, 30, 33, 65, 6, 9),
        new(140, 11, 36, 38, 70, 6, 10),
        new(160, 12, 39, 42, 75, 7, 11),
        new(180, 13, 43, 46, 80, 8, 12),
        new(200, 14, 47, 50, 85, 8, 13),
        new(220, 15, 50, 53, 90, 8, 13),
        new(240, 16, 54, 57, 90, 8, 13),
        new(int.MaxValue, 17, 57, 60, 90, 8, 13),
    };

    public static int TierFor(int points) => Bands.First(b => points < b.Below).Tier;

    public static string TargetUnit(RepeatableQuestState st) => st.SuMonBoss != "" ? st.SuMonBoss : RepeatableQuestData.SuMonMobs[st.SuMonMob];

    public static string TaskText(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!st.SuMonActive) return "Chưa tiếp nhận nhiệm vụ";
        string name = env.UnitName(TargetUnit(st));
        if (st.SuMonRemaining <= 0) return $"[Hoàn thành] Tiêu diệt {name} hoàn thành nhiệm vụ.";
        return st.SuMonBoss != ""
            ? $"Tiêu diệt {name} hoàn thành nhiệm vụ."
            : st.SuMonEliteHunt ? $"Hạ {st.SuMonRemaining} Tinh Anh {name} hoàn thành nhiệm vụ."
            : $"Tiêu diệt {st.SuMonRemaining} {name} hoàn thành nhiệm vụ.";
    }

    /// <summary>z1W: nói chuyện với Chưởng Môn — xem ba nhiệm vụ đang chào, hoặc trả nhiệm vụ rồi được chào tiếp ngay.</summary>
    public static RepeatableResult Talk(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!st.SuMonActive)
        {
            if (st.SuMonOffers.Count == 0) st.SuMonOffers = RollOffers(env);
            env.Say("Hãy chọn một trong các nhiệm vụ Sư Môn.");
            return env.Done();
        }
        if (st.SuMonRemaining > 0)
        {
            env.Say("Số lượng kẻ địch bị tiêu diệt chưa đủ!");
            return env.Done(false);
        }

        int sfv = st.SuMonBoss != "" ? 2 : 1;
        if (env.Rng.NextDouble() * 100 <= 10 && env.GiveItem(182)) env.Say("Bạn nhận được 1 Bộ Nấu Bếp!");
        st.SuMonPoints++;
        if (env.Rng.NextDouble() * 100 <= 15 * sfv || st.SuMonPoints % 5 == 0)
        {
            if (env.GiveItem(201)) env.Say("Bạn nhận được Lệnh Bài Sư Môn!");
        }
        int ov = 1;
        if (env.Rng.NextDouble() * 100 <= 20 && env.TakeItem(200))
        {
            ov = 2;
            env.Say("Tiêu hao Sư Môn Lệnh Thư nhận được x2 phần thưởng cống hiến sư môn");
        }
        int tier = st.SuMonTier;
        ApplySuMonReward(env, tier, ov, sfv, chamber: false);
        env.GiveHoatBat(HoatBatRules.SuMon);
        MaybeGinseng(env, (15 + tier) * sfv);
        ClearTask(st);
        st.SuMonOffers = RollOffers(env);
        return env.Done();
    }

    private static (long Exp, int Diem, int DanhVong) BaseReward(RepeatableQuestEnv env, int tier, int ov, int sfv)
    {
        // z1f và Mật Thất: R2I trước khi nhân Lệnh Thư và boss.
        double scale = 1 + .01 * env.SuMonBonusPercent();
        return ((long)((6 + 2 * tier) * RepeatableQuestConst.FZ * scale) * sfv,
            (int)((90 + 10 * tier) * scale) * ov * sfv, (int)((45 + 5 * tier) * scale) * sfv);
    }

    private static void ApplySuMonReward(RepeatableQuestEnv env, int tier, int ov, int sfv, bool chamber)
    {
        int unit = RepeatableQuestConst.FZ;
        var (exp, diem, danhVong) = chamber && env.GuildRank == 0
            ? (6 * unit + 2 * unit * tier * sfv, 90 + 10 * tier * ov * sfv, 45 + 5 * tier * sfv)
            : BaseReward(env, tier, ov, sfv);
        env.Say($"Hoàn thành nhiệm vụ Sư Môn nhận được phần thưởng {exp} kinh nghiệm, {diem} cống hiến sư môn, {danhVong} danh vọng");
        env.Prog.AddPoint("su_mon", diem);
        env.GiveDanhVong(danhVong);
        env.GiveExp(exp);
    }

    private static void MaybeGinseng(RepeatableQuestEnv env, int chancePct)
    {
        if (env.Rng.NextDouble() * 100 > chancePct) return;
        // JASS so sánh GetRandomReal(1,8)==1 (số thực) nên thực tế luôn ra Tiểu Nhân Sâm Quả; giữ nguyên điều kiện gốc.
        bool dai = env.Rng.NextDouble() * 7 + 1 == 1.0;
        if (env.GiveItem(dai ? 152 : 151))
            env.Say($"{env.Hero.Name} hoàn thành nhiệm vụ sư môn may mắn nhận được {(dai ? "Đại" : "Tiểu")} Nhân Sâm Quả!");
    }

    private static void ClearTask(RepeatableQuestState st)
    {
        st.SuMonMob = 0; st.SuMonBoss = ""; st.SuMonRemaining = 0; st.SuMonInMatThat = false;
        st.SuMonTotal = 0; st.SuMonEliteHunt = st.SuMonEliteDone = false;
    }

    /// <summary>z1f: ghi nhận một quái bị hạ. Nhiệm vụ Tinh Anh chỉ tính Tinh Anh; khi quét quái, Tinh Anh tính bằng <see cref="EliteKillWorth"/> con.</summary>
    public static string? OnKill(RepeatableQuestEnv env, string unitId, bool isElite = false)
    {
        var st = env.State;
        if (!st.SuMonActive || st.SuMonRemaining <= 0 || TargetUnit(st) != unitId) return null;
        if (st.SuMonEliteHunt && !isElite) return null;
        bool sweepElite = isElite && !st.SuMonEliteHunt && st.SuMonBoss == "";
        if (sweepElite && NeedsElite(st)) st.SuMonEliteDone = true;
        st.SuMonRemaining = Math.Max(0, st.SuMonRemaining - (sweepElite ? EliteKillWorth : 1));
        return st.SuMonRemaining == 0
            ? "Hoàn thành nhiệm vụ Sư Môn, tới gặp Chưởng Môn để nhận phần thưởng!"
            : $"[ Nhiệm vụ Sư Môn ] số lượng kẻ địch còn lại: {st.SuMonRemaining}";
    }

    /// <summary>z1u: hủy nhiệm vụ Sư Môn. Bản gốc cho 8 lần mỗi trận; ở đây không giới hạn.</summary>
    public static RepeatableResult Cancel(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!st.SuMonActive) { env.Say("Bạn chưa nhận nhiệm vụ Sư Môn!"); return env.Done(false); }
        st.SuMonAccepted = Math.Max(0, st.SuMonAccepted - 1);
        st.SuMonCancels++;
        ClearTask(st);
        env.Say("Đã hủy nhiệm vụ sư môn hiện tại.");
        return env.Done();
    }

    /// <summary>zXp: vào Mật Thất Sư Môn — cần nhiệm vụ đang làm và tiêu hao 1 Lệnh Bài Sư Môn.</summary>
    public static RepeatableResult EnterMatThat(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!st.SuMonActive) { env.Say("Cần nhận nhiệm vụ sư môn trước khi vào phụ bản!"); return env.Done(false); }
        if (!env.TakeItem(201)) { env.Say("Cần mang theo Lệnh Bài Sư Môn!"); return env.Done(false); }
        st.SuMonInMatThat = true;
        env.Say("Đã vào Mật Thất Sư Môn, bạn có 10 phút để đánh bại Cơ Quan Mộc Nhân!");
        return env.Done();
    }

    /// <summary>zX0 (qua zXb): đòn kết liễu Mộc Nhân đầu tiên hoàn thành ngay nhiệm vụ Sư Môn.
    /// Giữ nguyên thứ tự toán tử của JASS (nhánh không bang hội): 90+10*tier*ov*sfv ...</summary>
    public static RepeatableResult CompleteInMatThat(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!st.SuMonInMatThat || !st.SuMonActive) return env.Done(false);
        st.SuMonInMatThat = false;
        int sfv = st.SuMonBoss != "" ? 2 : 1;
        int tier = st.SuMonTier;
        st.SuMonPoints++;
        int ov = 1;
        if (env.Rng.NextDouble() * 100 <= 20 && env.TakeItem(200))
        {
            ov = 2;
            env.Say("Tiêu hao Sư Môn Lệnh Thư nhận được x2 phần thưởng cống hiến sư môn");
        }
        ApplySuMonReward(env, tier, ov, sfv, chamber: true);
        env.GiveHoatBat(HoatBatRules.SuMonMatThat);
        ClearTask(st);
        bool dai = env.Rng.NextDouble() * 7 + 1 == 1.0;
        if (env.GiveItem(dai ? 152 : 151))
            env.Say($"{env.Hero.Name} hoàn thành nhiệm vụ sư môn may mắn nhận được {(dai ? "Đại" : "Tiểu")} Nhân Sâm Quả!");
        return env.Done();
    }

    /// <summary>z1a: nhận thưởng mốc mỗi 10 tích lũy (mỗi lần một mốc).</summary>
    public static RepeatableResult ClaimMilestone(RepeatableQuestEnv env)
    {
        var st = env.State;
        int ft = st.SuMonPoints / 10;
        if (st.SuMonMilestone >= ft)
        {
            env.Say("Chưa đạt mốc nhiệm vụ sư môn tiếp theo.");
            return env.Done(false);
        }
        int ssl = st.SuMonMilestone;
        int tuChan = 1;
        string extra = "1 Tu Chân Yếu Quyết";
        if (ft >= 5 && ssl == 4)
        {
            if (!st.HasMatTich) st.HasMatTich = true; else env.Say("Bạn đã sở hữu mật tịch!");
            tuChan = 2;
            extra = "1 Mật Tịch Môn Phái, 2 Tu Chân Yếu Quyết";
        }
        else if (ft >= 6 && ssl >= 5)
        {
            int idx = ssl < 16 ? ssl - 4 : ssl == 19 ? 12 : env.Rng.Next(1, 12);
            if (!st.YeuQuyet.Contains(idx)) st.YeuQuyet.Add(idx);
            else
            {
                env.Say("Bạn đã có yếu quyết này, quy đổi thành 1 Mảnh Yếu Quyết Cao Cấp!");
                env.GiveItem(220);
            }
            tuChan = 2;
            extra = "1 Yếu Quyết Môn Phái, 2 Tu Chân Yếu Quyết";
        }
        st.SuMonMilestone++;
        env.Prog.AddPoint("su_mon", 500);
        env.GiveExp(5L * RepeatableQuestConst.DF);
        env.GiveDanhVong(500);
        env.GiveItem(193, tuChan);
        env.Say($"Nhận thưởng mốc nhiệm vụ sư môn {st.SuMonMilestone * 10}: 50 vạn kinh nghiệm, 500 điểm cống hiến sư môn, 500 danh vọng, {extra}");
        return env.Done();
    }

    public static string StatusLine(RepeatableQuestEnv env) =>
        $"Số nhiệm vụ đã tiếp nhận: {env.State.SuMonAccepted}. Tích lũy nhiệm vụ: {env.State.SuMonPoints}\n{TaskText(env)}";
}

// =====================================================================================
// TÂN THỦ (journal 15)
// =====================================================================================
public static class TanThuRules
{
    public const int FinalStage = 11;

    /// <summary>Mô tả bước (sandbox.json quest 15 / ability Bk0A), chỉ số = giai đoạn đã đạt - 1.</summary>
    public static readonly string[] StepText =
    {
        "Trang phục bao gồm 3 loại Nón, Áo, Quần. Trang sức gồm Nhẫn và Bội. Vũ khí theo hệ phái. Phân làm 5 màu sắc: lam, lục, tím, cam, vàng.",
        "Các loại trang bị không sử dụng có thể bán tại Chủ Tiệm Tạp Hóa để thu lại một lượng bạc nhất định",
        "Tại dược điếm có bán các loại dược phẩm hồi phục sơ và trung cấp, ngoài ra Kỹ Năng Sống (O) có thể chế tạo các loại thuốc cấp cao hơn.",
        "Nhiệm vụ Dã Tẩu có thể hoàn thành tuần hoàn và mang lại một lượng lớn bạc.",
        "Bấm nút C để khinh công, hồi phục thể lực mỗi khoảng thời gian, tối đa nhảy liên tiếp 3 lần.",
        "Các cổng thành Biện Kinh đều thông với các bản đồ khác nhau",
        "Thí luyện tân thủ.",
        "Dã Tẩu nhờ bạn chuyển thư cho 3 người khác",
        "Dã Tẩu nhờ bạn chuyển thư cho 3 người khác",
        "Dã Tẩu nhờ bạn chuyển thư cho 3 người khác",
        "Nhiệm vụ đã hoàn thành",
    };

    /// <summary>Giai đoạn → (NPC, tên NPC theo bản đồ gốc, kinh nghiệm theo Fh).</summary>
    private static readonly (string Npc, string Name, int ExpMul)[] Stages =
    {
        ("n022", "Dã Tẩu", 0),                     // 0 nhận nhiệm vụ
        ("n023", "Chủ Tiệm Trang Phục", 36),        // 1
        ("n024", "Chủ Tiệm Tạp Hóa", 92),           // 2
        ("n0EN", "Chủ Dược Điếm Biện Kinh", 0x84),  // 3
        ("n022", "Dã Tẩu", 0xAC),                  // 4
        ("n025", "Võ Sư", 0x65),                   // 5
        ("n026", "Vệ Binh Thành Môn", 0x6F),       // 6
        ("n022", "Dã Tẩu", 71),                    // 7 đủ 10 Thỏ Xám
        ("n027", "Khấu Chuẩn", 81),                // 8
        ("n028", "Vương Nghiệp Vĩ", 91),           // 9
        ("n029", "Phạm Trọng Yêm", 0x65),          // 10
    };

    public const string RabbitUnit = "n00I";
    public const int RabbitsRequired = 10;

    /// <summary>Tên NPC cần gặp ở bước <paramref name="stage"/> (0..10).</summary>
    public static string StageNpcName(int stage) => Stages[Math.Clamp(stage, 0, Stages.Length - 1)].Name;

    /// <summary>NPC nên gắn dấu '!' lúc này: như <see cref="ExpectedNpc"/>, trừ khi còn đang săn Thỏ Xám.</summary>
    public static string? MarkerNpc(RepeatableQuestState st) =>
        st.TanThuStage == 7 && st.TanThuRabbits < RabbitsRequired ? null : ExpectedNpc(st);

    public static string? ExpectedNpc(RepeatableQuestState st) => st.TanThuStage < Stages.Length ? Stages[st.TanThuStage].Npc : null;

    public static bool IsDone(RepeatableQuestState st) => st.TanThuStage >= FinalStage;

    public static string? OnKill(RepeatableQuestEnv env, string unitId)
    {
        var st = env.State;
        if (st.TanThuStage != 7 || unitId != RabbitUnit) return null;
        st.TanThuRabbits++;
        return $"Cập nhật Nhiệm Vụ Tân Thủ, tiêu diệt Thỏ Xám: {st.TanThuRabbits}/10";
    }

    /// <summary>z_y: nói chuyện với NPC thuộc chuỗi Tân Thủ. Không khớp bước hiện tại → Ok=false, không có thông điệp.</summary>
    public static RepeatableResult Talk(RepeatableQuestEnv env, string npcUnitId)
    {
        var st = env.State;
        int stage = st.TanThuStage;
        if (stage >= Stages.Length || Stages[stage].Npc != npcUnitId) return env.Done(false);
        if (stage == 7 && st.TanThuRabbits < 10)
        {
            env.Say($"Thí luyện tân thủ: tiêu diệt Thỏ Xám {st.TanThuRabbits}/10");
            return env.Done(false);
        }

        int expMul = Stages[stage].ExpMul;
        if (stage is >= 1 and <= 6)
        {
            int code = stage == 6 ? StarterWeapon(KinhMachCatalog.ResolveWc3SectIndex(env.Hero.SectId, env.Hero.Branch)) : 1000 + stage;
            if (!env.GiveItem(code))
            {
                System.Diagnostics.Trace.TraceError($"[TanThu] Missing gear {code}, stage={stage}");
                env.Say($"Thiếu dữ liệu trang bị #{code}.");
                return env.Done(false);
            }
        }
        if (expMul > 0) env.GiveExp((long)expMul * RepeatableQuestConst.Fh);
        Advance(env);   // z_k

        switch (stage)
        {
            case 1: env.Say("Trang phục gồm 3 loại: nón, áo, quần. Trang sức gồm 2 loại: nhẫn và bội!"); break;
            case 2: env.Say("Trang bị không sử dụng có thể giao dịch ở Tạp Hóa để thu lại một ngân lượng!"); break;
            case 3:
                env.GiveItem(1, 50); env.GiveItem(6, 50);
                env.Say("Mua dược phẩm ở Dược Điếm và cài đặt vào phím tắt để sử dụng!"); break;
            case 4: env.Say("Phân phối điểm tiềm năng vào 4 thuộc tính: sức mạnh (-sm), thân pháp (-tp), nội công (-nc), gân cốt (-gc)!"); break;
            case 5:
                env.Say("Nhận được kỹ năng Khinh Công (phím tắt C)!");
                env.Say("Bấm phím tắt K để vào giao diện kỹ năng, khi tăng kỹ năng tiêu hao một lượng bạc và điểm kỹ năng. Có thể tẩy điểm kỹ năng ở Võ Sư!"); break;
            case 6:
                st.TanThuRabbits = 0;
                env.Say("Bước vào cổng dịch chuyển ở các cổng thành sẽ di chuyển ra khu vực ngoại thành, khu vực thích hợp tân thủ là đông và nam Biện Kinh!"); break;
            case 7: env.Say("Điểm danh vọng nhận được thông qua hầu hết các hoạt động và nhiệm vụ!"); break;
            case 10: GrantFinalReward(env); break;
        }
        return env.Done();
    }

    /// <summary>z_k (cS=15): mô tả bước mới + thưởng Fh*1.3 bạc, 100 danh vọng.</summary>
    private static void Advance(RepeatableQuestEnv env)
    {
        var st = env.State;
        st.TanThuStage++;
        string title = st.TanThuStage >= FinalStage ? "Nhiệm Vụ Tân Thủ (hoàn thành)" : "Cập nhật nhiệm vụ Tân Thủ";
        env.Say(title);
        env.Say(StepText[Math.Min(st.TanThuStage, StepText.Length) - 1]);
        env.GiveBac((long)(RepeatableQuestConst.Fh * 1.3));
        env.GiveDanhVong(100);
        env.Say($"Bạn nhận được {RepeatableQuestConst.Fh} bạc");
    }

    // z_U: B2 là chỉ số nhánh, không phải chỉ số môn phái.
    public static int StarterWeapon(int b2) => b2 switch
    {
        >= 1 and <= 6 => 1005 + b2, 7 or 15 => 1010, 9 => 1013, 8 or 18 => 1012,
        10 => 1006, 14 or 19 => 1017, 16 => 1018, 17 => 1019,
        11 or 12 or 13 => 1003 + b2, _ => throw new ArgumentOutOfRangeException(nameof(b2))
    };

    /// <summary>z_I: phần thưởng Tân Thủ một lần.</summary>
    public static void GrantFinalReward(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (st.TanThuRewardGiven) return;
        st.TanThuRewardGiven = true;
        env.GiveBac(2L * RepeatableQuestConst.FZ);
        if (!env.Inv.AddItem(EquipmentEnhanceLogic.StoneManhId, 10, true))
            env.Inv.PendingStageRewards[EquipmentEnhanceLogic.StoneManhId] = env.Inv.PendingStageRewards.GetValueOrDefault(EquipmentEnhanceLogic.StoneManhId) + 10;
        env.GiveItem(352, 5);
        env.GiveItem(325, 5);
        env.GiveItem(335, 5);
        env.Say("Nhận phần thưởng Tân Thủ gồm: 20 vàng, 10 mảnh thiên thạch, 5 Thần Hành Tán, 5 Bách Chuyển Đan cấp 1, 5 Hội Thần Đan cấp 1");
    }

    public static string StatusLine(RepeatableQuestState st) => st.TanThuStage >= FinalStage
        ? StepText[^1]
        : $"Bước {st.TanThuStage + 1}/{FinalStage}: {ObjectiveText(st)}";

    /// <summary>Việc cần làm ngay ở bước hiện tại (đi gặp NPC nào / tiêu diệt bao nhiêu Thỏ Xám).</summary>
    public static string ObjectiveText(RepeatableQuestState st)
    {
        int stage = st.TanThuStage;
        if (stage >= FinalStage) return StepText[^1];
        if (stage == 0) return "Tới gặp Dã Tẩu tiếp nhận nhiệm vụ tân thủ";
        if (stage == 7)
            return st.TanThuRabbits < RabbitsRequired
                ? $"Tiêu diệt Thỏ Xám ở ngoại thành Đông hoặc Nam Biện Kinh ({st.TanThuRabbits}/{RabbitsRequired})"
                : $"Đã đủ {RabbitsRequired} Thỏ Xám, quay về gặp Dã Tẩu";
        return $"Tới gặp {Stages[stage].Name}";
    }

    /// <summary>Gợi ý vừa nhận ở bước trước (lời dặn của NPC), rỗng ở bước đầu.</summary>
    public static string LastTip(RepeatableQuestState st) =>
        st.TanThuStage <= 0 ? "" : StepText[Math.Min(st.TanThuStage, StepText.Length) - 1];

    /// <summary>Tổng kinh nghiệm còn nhận được từ bước hiện tại tới hết chuỗi.</summary>
    public static long RemainingExp(RepeatableQuestState st)
    {
        long sum = 0;
        for (int i = Math.Max(0, st.TanThuStage); i < Stages.Length; i++) sum += (long)Stages[i].ExpMul * RepeatableQuestConst.Fh;
        return sum;
    }

    /// <summary>
    /// Bỏ qua chuỗi Tân Thủ cho người chơi lại: lần lượt hoàn tất mọi bước còn lại qua đúng <see cref="Talk"/>
    /// (cùng kinh nghiệm, bạc, danh vọng, trang bị, dược phẩm và phần thưởng z_I), rồi gộp thông báo thành bản tóm tắt.
    /// Kinh nghiệm hạ Thỏ Xám không được tính vì không có trận đánh nào diễn ra.
    /// </summary>
    public static RepeatableResult SkipAll(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (IsDone(st))
        {
            env.Say("Bạn đã hoàn thành Nhiệm Vụ Tân Thủ rồi.");
            return env.Done(false);
        }
        int levelBefore = env.Hero.Level;
        long bacBefore = env.Inv.Gold * RepeatableQuestConst.Fh + env.Inv.Silver;
        int danhVongBefore = env.Prog.DanhVong;
        long exp = RemainingExp(st);
        int firstLine = env.Lines.Count;

        while (!IsDone(st))
        {
            int stage = st.TanThuStage;
            if (stage == 7) st.TanThuRabbits = Math.Max(st.TanThuRabbits, RabbitsRequired);
            int linesBefore = env.Lines.Count;
            if (!Talk(env, Stages[stage].Npc).Ok)
            {
                // Giữ lại lỗi của bước bị chặn (vd. thiếu dữ liệu trang bị), bỏ các thông báo bước đã qua.
                var error = env.Lines.Skip(linesBefore).ToList();
                env.Lines.RemoveRange(firstLine, env.Lines.Count - firstLine);
                env.Say($"Không thể bỏ qua tiếp ở bước {stage + 1}/{FinalStage} ({Stages[stage].Name}).");
                foreach (var l in error) env.Say(l);
                return env.Done(false);
            }
        }
        env.Lines.RemoveRange(firstLine, env.Lines.Count - firstLine);
        long bac = env.Inv.Gold * RepeatableQuestConst.Fh + env.Inv.Silver - bacBefore;
        env.Say("Đã bỏ qua Nhiệm Vụ Tân Thủ và nhận toàn bộ phần thưởng!");
        env.Say($"+{UiTextFormatter.Number(exp)} kinh nghiệm (cấp {levelBefore} → {env.Hero.Level}), +{bac / RepeatableQuestConst.Fh} vàng {bac % RepeatableQuestConst.Fh} bạc, +{env.Prog.DanhVong - danhVongBefore} danh vọng.");
        env.Say("Nhận trang bị tân thủ, vũ khí theo môn phái, dược phẩm và phần thưởng Tân Thủ (10 mảnh thiên thạch, 5 Thần Hành Tán, 5 Bách Chuyển Đan cấp 1, 5 Hội Thần Đan cấp 1).");
        return env.Done();
    }
}

/// <summary>Dòng hiển thị cho sổ/tracker nhiệm vụ (Tân Thủ → Dã Tẩu → Sư Môn).</summary>
public static class RepeatableQuestTracker
{
    public const string SuMonTitle = "Nhiệm Vụ Sư Môn";

    public static List<(string Title, string Detail)> Lines(RepeatableQuestState st, Func<string, string> unitName)
    {
        var l = new List<(string, string)>();
        if (!TanThuRules.IsDone(st)) l.Add(("Nhiệm Vụ Tân Thủ", TanThuRules.StatusLine(st)));
        if (st.DaTauSelector != 0)
            l.Add(("Nhiệm Vụ Dã Tẩu", $"Tìm vật phẩm {DaTauRules.Hint(st.DaTauSelector)} giao cho Dã Tẩu!"));
        if (st.SuMonActive)
        {
            string name = unitName(SuMonRules.TargetUnit(st));
            l.Add((SuMonTitle, st.SuMonRemaining <= 0
                ? "[Hoàn thành] Tới gặp Chưởng Môn để nhận thưởng"
                : st.SuMonBoss != "" ? $"Tiêu diệt {name}"
                : st.SuMonEliteHunt ? $"Hạ Tinh Anh {name}: còn {st.SuMonRemaining}" : $"Tiêu diệt {name}: còn {st.SuMonRemaining}"));
        }
        l.AddRange(GuildQuestRules.Tracker(st, unitName));
        return l;
    }
}
