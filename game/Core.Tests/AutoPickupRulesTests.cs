using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class AutoPickupRulesTests
{
    [Theory]
    [InlineData(12)] [InlineData(18)] [InlineData(64)] [InlineData(282)] [InlineData(300)] [InlineData(460)] [InlineData(475)]
    public void DaTauItemsArePickedAutomatically(int jass) =>
        Assert.True(AutoPickupRules.Applies(new ItemDefinition { Id = $"map_item_{jass}" }, jass));

    [Theory]
    [InlineData(11)] [InlineData(65)] [InlineData(284)] [InlineData(459)] [InlineData(476)]
    public void OtherMapItemsStayOnGround(int jass) =>
        Assert.False(AutoPickupRules.Applies(new ItemDefinition { Id = $"map_item_{jass}" }, jass));

    [Fact]
    public void HpAndMpPotionsArePickedAutomatically()
    {
        Assert.True(AutoPickupRules.Applies(new ItemDefinition { Id = "pot_hp_1", RestoreHp = 250, IsConsumable = true }, 1));
        Assert.True(AutoPickupRules.Applies(new ItemDefinition { Id = "pot_mp_1", RestoreMp = 150, IsConsumable = true }, null));
    }

    [Fact]
    public void GearIsNeverAutoPicked() =>
        Assert.False(AutoPickupRules.Applies(new ItemDefinition { Id = "map_equip_12", Slot = EquipSlot.Weapon }, 12));

    [Fact]
    public void EverySelectorMapsToAQuestItem()
    {
        for (int sel = 12; sel <= 89; sel++) Assert.True(DaTauRules.IsQuestItem(DaTauRules.ItemIndex(sel)));
    }
}
