using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một nguồn điểm Lịch Duyệt của nhân vật. Window = id cửa sổ giúp người chơi làm việc này.</summary>
public sealed record LichDuyetSource(string Name, string HowTo, int Points, int MaxPoints, string Window);

/// <summary>
/// Lịch Duyệt cấp 0..11: thay cấp VIP nạp tiền (JASS Kz) của map gốc bằng thành tích chơi.
/// Cấp luôn được tính lại từ ProgressionState nên không lưu riêng; mọi nguồn điểm chỉ tăng nên cấp không tụt.
/// Điểm và mốc cấp là thiết kế của bản Godot, công thức quyền lợi lấy từ JASS.
/// </summary>
public static class LichDuyetRules
{
    public const int MaxLevel = 11;
    public const int RecallLevel = 4, ChestLevel = 4, GatherLevel = 5, FlameLevel = 8;
    public const int FlameMilestone = 600;

    private static readonly int[] Thresholds = { 50, 125, 225, 350, 500, 700, 950, 1250, 1600, 2000, 2500 };
    // zlq: DYG[SDc] theo cấp 5..11.
    private static readonly double[] GatherCuts = { .5, 1, 1.2, 1.4, 1.6, 1.8, 2 };
    // Mốc hoạt bát cho thêm Huân Chương Anh Hùng, lần lượt cần cấp 5..10.
    private static readonly int[] MedalMilestones = { 400, 600, 800, 1000, 1200, 1500 };

    public static IReadOnlyList<LichDuyetSource> Sources(ProgressionState p)
    {
        static int Pts(long amount, int each, int max) => (int)Math.Clamp(amount * each, 0, max);
        long hoatBat = Math.Max(p.TotalHoatBat, p.HoatBat);
        return new LichDuyetSource[]
        {
            new("Chuyển sinh", $"Mỗi lần chuyển sinh +100 điểm (đang có {p.ChuyenSinh})", Pts(p.ChuyenSinh, 100, 1200), 1200, "progression"),
            new("Nhiệm vụ hoàng kim", $"Mỗi chuỗi hoàn thành +50 điểm (đã xong {StoryQuestRules.HoangKimDone(p)})", Pts(StoryQuestRules.HoangKimDone(p), 50, 400), 400, "quests"),
            new("Phụ bản", $"Mỗi lượt vượt phụ bản +2 điểm (đã vượt {p.DungeonClears})", Pts(p.DungeonClears, 2, 400), 400, "map"),
            new("Hoạt bát tích lũy", $"Mỗi 100 hoạt bát +1 điểm (tích lũy {UiTextFormatter.Number(hoatBat)})", Pts(hoatBat / 100, 1, 400), 400, "hoatbat"),
            new("Nhiệm vụ sư môn", $"Mỗi nhiệm vụ +{SuMonRules.EarnRate} điểm (tích lũy {p.Repeatable.SuMonPoints})", Pts(p.Repeatable.SuMonPoints, 1, 300), 300, "quests"),
            new("Mốc Dã Tẩu", $"Mỗi mốc đã nhận thưởng +25 điểm (đã nhận {p.Repeatable.DaTauMilestone})", Pts(p.Repeatable.DaTauMilestone, 25, 300), 300, "quests"),
        };
    }

    public static int Score(ProgressionState p) => Sources(p).Sum(s => s.Points);

    public static int LevelForScore(int score) => Thresholds.Count(t => score >= t);

    public static int Level(ProgressionState p) => LevelForScore(Score(p));

    /// <summary>Điểm cần để đạt cấp 1..11.</summary>
    public static int Threshold(int level) => Thresholds[level - 1];

    /// <summary>54053: 5 × cấp hoạt bát. Bản gốc cộng khi vào trận, bản Godot cộng khi sang vòng hoạt bát mới.</summary>
    public static int CycleHoatBat(int level) => 5 * level;

    /// <summary>54052: 2 + 2 × cấp lượt hủy Dã Tẩu không mất tích lũy mỗi lượt 30 nhiệm vụ (từ cấp 1).</summary>
    public static int FreeDaTauCancels(int level) => level >= 1 ? 2 + 2 * level : 0;

    /// <summary>DYG[DY9] = 80 − 5 × cấp (phần mười giây).</summary>
    public static double RecallSeconds(int level) => 8 - .5 * level;

    /// <summary>DYG[SVN] = 16 × (cấp − 3) nhịp 1/32 giây.</summary>
    public static double ChestCut(int level) => level >= ChestLevel ? .5 * (level - 3) : 0;

    public static double GatherCut(int level) => level >= GatherLevel ? GatherCuts[Math.Min(level, MaxLevel) - GatherLevel] : 0;

    /// <summary>Số huân chương thêm khi nhận mốc hoạt bát này.</summary>
    public static int MedalBonus(int level, int milestone)
    {
        int i = Array.IndexOf(MedalMilestones, milestone);
        return i >= 0 && level >= GatherLevel + i ? 1 : 0;
    }

    public static bool FlameBonus(int level, int milestone) => milestone == FlameMilestone && level >= FlameLevel;

    /// <summary>Quyền lợi mới có hoặc tăng thêm khi đạt cấp này, để hiện trong cửa sổ và thông báo lên cấp.</summary>
    public static IReadOnlyList<string> PerksAt(int level)
    {
        if (level is < 1 or > MaxLevel) return Array.Empty<string>();
        var l = new List<string>
        {
            $"+{CycleHoatBat(level)} hoạt bát mỗi khi sang vòng hoạt bát mới",
            $"{FreeDaTauCancels(level)} lượt hủy Dã Tẩu không mất tích lũy mỗi lượt 30 nhiệm vụ",
        };
        if (level >= RecallLevel) l.Add($"Hồi thành không tốn phù, niệm {RecallSeconds(level):0.#} giây");
        if (level >= ChestLevel) l.Add($"Mở Rương Tài Nguyên nhanh hơn tới {ChestCut(level):0.#} giây");
        if (level >= GatherLevel) l.Add($"Thu thập nhanh hơn {GatherCut(level):0.#} giây");
        int medal = level - GatherLevel;
        if (medal >= 0 && medal < MedalMilestones.Length) l.Add($"+1 Huân Chương Anh Hùng ở mốc hoạt bát {MedalMilestones[medal]}");
        if (level == FlameLevel) l.Add($"+1 Ngọn Lửa Ngũ Sắc ở mốc hoạt bát {FlameMilestone}");
        foreach (var t in TitleRules.All.Where(t => t.Cond == TitleCond.LichDuyet && t.Need == level)) l.Add($"Mở danh hiệu {t.Name}");
        l.AddRange(NgoaiHinhRules.UnlocksAt(level));
        if (level == KyTranCacRules.RequiredLevel) l.Add("Mua hàng ở Kỳ Trân Các bằng Huân Chương Anh Hùng");
        l.Add($"Quà Phúc Lợi bậc {level}");
        return l;
    }
}
