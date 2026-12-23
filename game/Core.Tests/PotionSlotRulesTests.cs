using Xunit;
namespace VLKT.Core.Tests;

public class PotionSlotRulesTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Content")));
    private readonly CombatEntity _hero = new() { Level = 50 };
    private readonly Inventory _bag = new();

    private string? Pick(bool hp, string chosen = "") => PotionSlotRules.Pick(_hero, _bag, Db.Items, hp, chosen)?.Id;

    [Fact]
    public void UsesTheStrongestPotionTheHeroCanDrink()
    {
        Assert.Null(Pick(true));
        _bag.AddItem("pot_hp_1"); _bag.AddItem("pot_mp_1");
        Assert.Equal("pot_hp_1", Pick(true));
        _bag.AddItem("pot_hp_2"); _bag.AddItem("pot_hp_3");
        Assert.Equal("pot_hp_2", Pick(true));   // loại 3 cần chuyển sinh 1
        Assert.Equal("pot_mp_1", Pick(false));
        _hero.Level = 100; _hero.ChuyenSinh = 1;
        Assert.Equal("pot_hp_3", Pick(true));
        _hero.Level = 1; _hero.ChuyenSinh = 0;
        _bag.RemoveItem("pot_hp_1", 1);
        Assert.Null(Pick(true));
        Assert.Equal(new[] { "pot_hp_3", "pot_hp_2" }, PotionSlotRules.Owned(_bag, Db.Items, true).Select(p => p.Id));
    }

    [Fact]
    public void ChosenPotionWinsUntilItRunsOut()
    {
        _bag.AddItem("pot_hp_1"); _bag.AddItem("pot_hp_2");
        Assert.Equal("pot_hp_1", Pick(true, "pot_hp_1"));
        _bag.RemoveItem("pot_hp_1", 1);
        Assert.Equal("pot_hp_2", Pick(true, "pot_hp_1"));
    }

    [Fact]
    public void ChoiceIsSavedWithTheHotbar()
    {
        var layout = new HotbarLayout();
        layout.ChoosePotion(false, "pot_mp_2");
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "hotbar.json");
        layout.Save(path);
        var loaded = HotbarLayout.Load(path);
        Assert.Equal("", loaded.PotionId(true));
        Assert.Equal("pot_mp_2", loaded.PotionId(false));
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }
}
