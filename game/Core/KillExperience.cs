namespace VLKT.Core;

/// <summary>Quái vừa bị hạ, lấy theo thực thể lúc chạy (cấp, CS đã tính cả phụ bản).</summary>
public readonly record struct KillTarget(int Level, int ChuyenSinh, bool IsBoss = false, bool IsElite = false,
    bool IsHell = false, bool IsThaiHu = false);

/// <summary>
/// Kinh nghiệm hạ quái và boss. Cố ý khác map gốc (oHd6): thêm số hạng bậc hai, hệ số boss và bỏ luật
/// "CS3+ hạ quái cấp ≤ 100 được 0", vì luật đó làm gần như mọi boss không cho kinh nghiệm.
/// Xem docs/specs/kinh-nghiem-ha-quai-boss.md.
/// </summary>
public static class KillExperience
{
    /// <summary>Đồng đội trong tầm này (mét) cùng nhận kinh nghiệm boss và Tinh Anh.</summary>
    public const double ShareRadius = 40.0;

    private const double BaseFlat = 800, BasePerRank = 12;   // map gốc: El*12+$320
    private const double BasePerRankSquared = 0.6;
    private const double BossMultiplier = 25, EliteMultiplier = 10, HellMultiplier = 1.5;
    private const double ThaiHuBonus = 1000;                 // map gốc: Fh
    private const double MaxLevelShare = 0.5;
    private const int MaxLevel = 100, RanksPerChuyenSinh = 30, LevelsPerRank = 3;

    /// <summary>Bậc sức mạnh chung cho quái và boss: phép ngược của z85 (cấp gốc → CS + cấp hiển thị).</summary>
    public static double Rank(int level, int chuyenSinh) => chuyenSinh <= 0
        ? Math.Clamp(level, 1, MaxLevel)
        : MaxLevel + (chuyenSinh - 1) * RanksPerChuyenSinh
            + Math.Clamp(level, 0, RanksPerChuyenSinh * LevelsPerRank) / (double)LevelsPerRank;

    /// <summary>Kinh nghiệm gốc của một quái thường ở bậc này.</summary>
    public static double Base(double rank) => BaseFlat + BasePerRank * rank + BasePerRankSquared * rank * rank;

    /// <summary>Hệ số theo CS người chơi (Vnb của map gốc): 1 / 0,6 / 0,5 / 0,4 / 0,3 / 0,2 / 0,1.</summary>
    public static double RebirthFactor(int chuyenSinh) => chuyenSinh <= 0 ? 1.0 : Math.Max(1, 7 - chuyenSinh) / 10.0;

    /// <summary>Kinh nghiệm một người chơi nhận. <paramref name="bonus"/> là StatKey.ExpBonusPct (0,25 = +25%).</summary>
    public static long For(KillTarget target, int playerLevel, int playerChuyenSinh, double bonus)
    {
        double factor = RebirthFactor(playerChuyenSinh);
        double kind = target.IsBoss ? BossMultiplier : target.IsElite ? EliteMultiplier : 1.0;
        double xp = Base(Rank(target.Level, target.ChuyenSinh)) * kind * (target.IsHell ? HellMultiplier : 1.0) * factor;

        // Trần chặn việc kéo nhân vật yếu đi ké boss; tính trước thưởng để thưởng kinh nghiệm luôn có tác dụng.
        if (playerLevel < MaxLevel)
            xp = Math.Min(xp, Math.Max(Base(Rank(playerLevel, playerChuyenSinh)) * factor,
                ProgressionState.ExpRequiredForLevel(playerLevel) * MaxLevelShare));

        xp *= 1.0 + Math.Max(0, bonus);
        if (target.IsThaiHu) xp += ThaiHuBonus * factor;
        return Math.Max(1, (long)(xp + 1e-6)); // bù sai số dấu phẩy động trước khi cắt phần lẻ
    }
}
