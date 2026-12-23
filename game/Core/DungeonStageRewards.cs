namespace VLKT.Core;

/// <summary>Một khoản thưởng qua ải: Base + PerCs × bậc phụ bản, bỏ phần lẻ (R2I).</summary>
public sealed class DungeonRewardTerm
{
    public double Base { get; set; }
    public double PerCs { get; set; }
    /// <summary>Bậc phụ bản tối thiểu mới có khoản này (Thư Viện: bạc từ CS5).</summary>
    public int MinCs { get; set; }

    public long At(int cs) => cs < MinCs ? 0 : (long)(Base + PerCs * cs + 1e-6);
}

public sealed partial class DungeonStageDef
{
    /// <summary>
    /// Thưởng cho từng người có mặt khi qua ải. Khóa: danh_vong, exp, bac, chan_khi, hoặc loại điểm của
    /// <see cref="ProgressionState.AddPoint"/>.
    /// </summary>
    public Dictionary<string, DungeonRewardTerm>? Rewards { get; set; }
    /// <summary>Mỗi số là một lần tung độc lập (%) để nhận 100 hiệp nghĩa.</summary>
    public List<double>? HiepNghiaRolls { get; set; }
}

/// <summary>Trả thưởng qua ải (zX5, zXm, zXf, zKC, zCc, zXr, z1T, zK2, zKJ, zC8, zKm, zKu).</summary>
public static class DungeonStageRewards
{
    private const int HiepNghiaPerRoll = 100;

    public static string Grant(RepeatableQuestEnv env, DungeonStageDef stage, int cs, double hiepNghiaBonusPct, DateTimeOffset now)
    {
        var parts = new List<string>();
        foreach (var (key, term) in stage.Rewards ?? new())
        {
            long amount = term.At(cs);
            if (amount <= 0) continue;
            switch (key)
            {
                case "danh_vong": env.GiveDanhVong((int)amount); break;
                case "exp": env.GiveExp(amount); break;
                case "bac": env.GiveBac(amount); break;
                case "chan_khi": env.Prog.ChanKhi += amount; break;
                default:
                    amount = GuildShop.DungeonPoints(env.Prog, key, (int)amount, now);
                    if (key == "su_mon") amount *= SuMonRules.EarnRate;
                    env.Prog.AddPoint(key, (int)amount);
                    break;
            }
            parts.Add($"{amount:N0} {Label(key)}");
        }
        int hiepNghia = (stage.HiepNghiaRolls ?? new()).Count(pct => env.Rng.NextDouble() * 100 <= pct + hiepNghiaBonusPct) * HiepNghiaPerRoll;
        if (hiepNghia > 0)
        {
            env.Prog.AddPoint("hiep_nghia", hiepNghia);
            parts.Add($"{hiepNghia} hiệp nghĩa");
        }
        return string.Join(", ", parts);
    }

    internal static string Label(string key) => key switch
    {
        "danh_vong" => "danh vọng", "exp" => "kinh nghiệm", "bac" => "bạc", "chan_khi" => "chân khí",
        "cong_trang" => "công trạng", "su_mon" => "điểm sư môn", "hiep_nghia" => "hiệp nghĩa",
        "tang_kiem" => "điểm Tàng Kiếm", "tu_quang" => "điểm Tử Quang", _ => key
    };
}
