using System;

namespace VLKT.Core;

/// <summary>
/// Cân bằng khi chơi nhiều người (luật riêng của bản remake, map gốc không có).
/// Đồ rơi: mỗi người tham gia nhận một bản của cùng kết quả tung, nên cả đội có món cần tìm cùng lúc.
/// Bù lại, quái phụ bản, boss và Tinh Anh mạnh lên theo số người tham gia. Một người chơi thì mọi chỉ số giữ nguyên gốc.
/// </summary>
public static class CoopBalance
{
    /// <summary>Khoảng cách (m) quanh quái ngoài bản đồ để được tính là tham gia (chia thưởng và tăng độ khó).</summary>
    public const double ParticipationRange = 35.0;

    /// <summary>Mỗi người thêm: boss / Tinh Anh +60% máu, quái phụ bản thường +35% máu.</summary>
    public const double BossHpPerExtraPlayer = 0.60;
    public const double MobHpPerExtraPlayer = 0.35;
    /// <summary>Mỗi người thêm: +10% công (ngoại công và nội kích).</summary>
    public const double AttackPerExtraPlayer = 0.10;

    public static double HpMult(int players, bool strong) =>
        1.0 + (strong ? BossHpPerExtraPlayer : MobHpPerExtraPlayer) * Extra(players);

    public static double AttackMult(int players) => 1.0 + AttackPerExtraPlayer * Extra(players);

    /// <summary>Hệ số máu đang áp lên một con quái.</summary>
    public static double HpMult(CombatEntity mob) => HpMult(mob.PartySize, mob.IsBoss || mob.IsElite);

    /// <summary>
    /// Số người dùng để tính độ khó. Trong phụ bản là số người đang ở trong đó.
    /// Ngoài bản đồ, đang đánh dở thì chỉ tăng chứ không giảm (chạy ra xa không làm boss yếu đi); quái đầy máu thì tính lại.
    /// </summary>
    public static int ScalingPlayers(int current, int present, bool inDungeon, bool damaged) =>
        Math.Max(1, !inDungeon && damaged ? Math.Max(current, present) : present);

    /// <summary>Đổi số người đang tính cho quái, giữ nguyên tỉ lệ máu còn lại.</summary>
    public static void SetPartySize(CombatEntity mob, int players)
    {
        players = Math.Max(1, players);
        if (mob.PartySize == players) return;
        double before = HpMult(mob);
        mob.PartySize = players;
        mob.CurrentHp *= HpMult(mob) / before;
    }

    internal static void Apply(CombatEntity mob, CombatStats stats)
    {
        stats.MaxHp *= HpMult(mob);
        double attack = AttackMult(mob.PartySize);
        stats.NgoaiCong *= attack;
        stats.NoiKich *= attack;
    }

    private static int Extra(int players) => Math.Max(0, players - 1);
}
