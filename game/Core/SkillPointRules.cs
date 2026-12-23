namespace VLKT.Core;

/// <summary>
/// Quỹ điểm kỹ năng (JASS Vsc): chuyển sinh × 60 + cấp, cộng 4 điểm tặng lúc tạo nhân vật.
/// Chiêu đầu của nhánh có sẵn cấp 1, không tốn điểm. Mật Tịch không dùng điểm kỹ năng.
/// </summary>
public static class SkillPointRules
{
    public const int StartingPoints = 5;

    public static int Budget(int level, int chuyenSinh) => StartingPoints + level - 1 + 60 * chuyenSinh;

    /// <summary>Tổng điểm để đưa chiêu lên cấp <paramref name="level"/>.</summary>
    public static int CostTo(SkillDefinition skill, int level)
    {
        int sum = 0;
        for (int from = 0; from < level; from++) sum += CostFrom(skill, from);
        return sum;
    }

    /// <summary>Điểm để nâng chiêu từ cấp <paramref name="current"/> lên một cấp.</summary>
    public static int CostFrom(SkillDefinition skill, int current) =>
        skill.SkillPointCost > 0 ? skill.SkillPointCost : current < 3 ? 1 : current < 6 ? 2 : current < 9 ? 3 : 5;

    /// <summary>Điểm đã tiêu vào các chiêu đang có.</summary>
    public static int Spent(CombatEntity hero, IReadOnlyDictionary<string, SkillDefinition> skills, string startingSkillId) =>
        hero.SkillLevels.Sum(kv => skills.GetValueOrDefault(kv.Key) is not { IsMatTich: false } sk ? 0
            : CostTo(sk, kv.Value) - (kv.Key == startingSkillId ? CostTo(sk, Math.Min(1, kv.Value)) : 0));

    /// <summary>
    /// Bù điểm còn thiếu so với quỹ. Bản cũ tẩy điểm chỉ trả 1 điểm mỗi cấp chiêu dù chiêu tốn 2, 3, 5 hoặc 8 điểm.
    /// Trả về số điểm đã bù; không bao giờ trừ điểm.
    /// </summary>
    public static int RestoreMissing(CombatEntity hero, IReadOnlyDictionary<string, SkillDefinition> skills, string startingSkillId)
    {
        int missing = Budget(hero.Level, hero.ChuyenSinh) - hero.SkillPoints - Spent(hero, skills, startingSkillId);
        if (missing <= 0) return 0;
        hero.SkillPoints += missing;
        return missing;
    }

    /// <summary>
    /// Tẩy điểm: trả lại đúng số điểm đã tiêu. Giữ chiêu đầu ở cấp 1, Khinh Công (chiêu một cấp) và Mật Tịch.
    /// </summary>
    public static int Reset(CombatEntity hero, IReadOnlyDictionary<string, SkillDefinition> skills, string startingSkillId)
    {
        int refund = 0;
        foreach (var (id, level) in hero.SkillLevels.ToList())
        {
            if (skills.GetValueOrDefault(id) is not { IsMatTich: false } sk || sk.MaxLevel <= 1) continue;
            int keep = id == startingSkillId ? 1 : 0;
            if (level <= keep) continue;
            refund += CostTo(sk, level) - CostTo(sk, keep);
            if (keep > 0) hero.SkillLevels[id] = keep; else hero.SkillLevels.Remove(id);
        }
        hero.SkillPoints += refund;
        return refund;
    }
}
