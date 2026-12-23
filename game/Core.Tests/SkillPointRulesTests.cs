using Xunit;
namespace VLKT.Core.Tests;

public class SkillPointRulesTests
{
    private const string First = "ngu_doc_cs_01";
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Content")));

    private static CombatEntity Hero(int level, int cs = 0) => new()
    {
        Level = level, ChuyenSinh = cs, SkillPoints = SkillPointRules.Budget(level, cs),
        SkillLevels = new() { [First] = 1 },
    };

    private static void Learn(CombatEntity hero, string id, int times)
    {
        for (int i = 0; i < times; i++) Assert.True(hero.TryLearnSkill(Db.Skills[id], out var why), why);
    }

    [Fact]
    public void ResetReturnsEveryPointSpent()
    {
        var hero = Hero(100, 1);
        int budget = hero.SkillPoints;
        Learn(hero, First, 9);
        foreach (var id in new[] { "ngu_doc_cs_02", "ngu_doc_cs_03", "ngu_doc_cs_04" }) Learn(hero, id, 10);
        Learn(hero, "ngu_doc_c", 1);
        hero.SkillLevels["ngu_doc_cs_14"] = 7;
        int spent = budget - hero.SkillPoints;
        Assert.Equal(9 + 3 * 20 + 1, spent);
        Assert.Equal(spent, SkillPointRules.Spent(hero, Db.Skills, First));

        Assert.Equal(spent - 1, SkillPointRules.Reset(hero, Db.Skills, First));
        Assert.Equal(budget - 1, hero.SkillPoints);   // Khinh Công giữ nguyên
        Assert.Equal(new Dictionary<string, int> { [First] = 1, ["ngu_doc_c"] = 1, ["ngu_doc_cs_14"] = 7 }, hero.SkillLevels);
        Assert.Equal(0, SkillPointRules.Reset(hero, Db.Skills, First));
    }

    [Fact]
    public void PointsLostToTheOldResetComeBackOnce()
    {
        var hero = Hero(80);
        Learn(hero, First, 2);
        Learn(hero, "ngu_doc_cs_02", 10);
        // Bản cũ: 10 cấp × 2 điểm chỉ trả 9 điểm.
        hero.SkillLevels["ngu_doc_cs_02"] = 1;
        hero.SkillPoints += 9;
        Assert.Equal(9, SkillPointRules.RestoreMissing(hero, Db.Skills, First));
        Assert.Equal(0, SkillPointRules.RestoreMissing(hero, Db.Skills, First));
        hero.SkillPoints += 50;
        Assert.Equal(0, SkillPointRules.RestoreMissing(hero, Db.Skills, First));   // dư thì không trừ
    }

    [Fact]
    public void BudgetMatchesPointsGainedByLevelling()
    {
        var hero = new CombatEntity { SkillPoints = SkillPointRules.StartingPoints };
        var state = new ProgressionState();
        while (hero.Level < 100) state.AddExp(hero, 1_000_000_000, out _);
        Assert.Equal(SkillPointRules.Budget(100, 0), hero.SkillPoints);
        Assert.True(state.TryChuyenSinh(hero, ChuyenSinhPath.Long, out _));
        while (hero.Level < 100) state.AddExp(hero, 1_000_000_000, out _);
        Assert.Equal(SkillPointRules.Budget(100, 1), hero.SkillPoints);
    }
}
