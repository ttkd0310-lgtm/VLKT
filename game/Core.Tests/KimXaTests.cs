using Xunit;
namespace VLKT.Core.Tests;

public class KimXaTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Content")));
    private readonly Inventory bag = new();
    private readonly ProgressionState state = new();
    private bool Buy(int id) => NpcShopLogic.TryPurchaseOrCraft(Db.NpcCatalog.GetShopSlot(id)!,new CombatEntity(),bag,state,Db,1,out _);
    private void Pay(int id)
    {
        var cost=Db.NpcCatalog.GetShopSlot(id)!.KimXa!.Quote(state)!;
        bag.Gold=cost.Gold;
        foreach(var (item,qty) in cost.Materials) bag.AddItem(item,qty);
        Assert.True(Buy(id));
        Assert.Empty(bag.Bag);
        Assert.Equal(0,bag.Gold);
    }
    [Fact]
    public void UpgradeNeedsBothStonesAndMeteorBeforeSpending()
    {
        bag.Gold=50;
        bag.AddItem("mat_luyen_lo_1"); bag.AddItem("mat_tay_tam_1");
        Assert.False(Buy(401));
        Assert.Equal(50,bag.Gold);
        Assert.Equal(2,bag.Bag.Count);
        bag.AddItem("mat_manh_thien_thach",5);
        Assert.True(Buy(401));
        Assert.Empty(bag.Bag);
        Assert.Contains(state.GetProgressionModifiers(),x=>x.Source=="kimxa" && x.Stat==StatKey.SucManh && x.Value==40);
        Assert.Equal(0,state.KimXaTier);
    }
    [Fact]
    public void ThreePartsHaveIndependentCapsAndSetDependsOnSchool()
    {
        for(int i=0;i<3;i++)
        {
            Assert.False(Buy(410+i));
            Assert.False(Buy(741+i));
            for(int tier=1;tier<=9;tier++)
            {
                Pay(401+i);
                while(state.KimXa[i].Enhance<Math.Min(15,tier*2)) Pay(741+i);
                Assert.Null(Db.NpcCatalog.GetShopSlot(741+i)!.KimXa!.Quote(state));
            }
            Assert.Null(Db.NpcCatalog.GetShopSlot(401+i)!.KimXa!.Quote(state));
        }
        Assert.Equal(9,state.KimXaTier);
        Assert.Contains(state.GetProgressionModifiers(),x=>x.Stat==StatKey.DamageAmplificationPct && x.Value==.10);
        Pay(413);
        Assert.Equal(new KimXaPiece(9,2,15),state.KimXa[0]);
        Assert.Equal(0,state.KimXaTier);
        Assert.DoesNotContain(state.GetProgressionModifiers(),x=>x.Stat==StatKey.DamageAmplificationPct);
        Pay(414); Pay(415);
        Assert.Equal(9,state.KimXaTier);
        Assert.Contains(state.GetProgressionModifiers(),x=>x.Stat==StatKey.NgoaiPhong && x.Value==78);
        var saved=System.Text.Json.JsonSerializer.Serialize(state);
        Assert.Equal(state.KimXa,System.Text.Json.JsonSerializer.Deserialize<ProgressionState>(saved)!.KimXa);
    }

    [Fact]
    public void EveryPieceHasASlotAnItemAndItsOwnStats()
    {
        var parts=new KimXaPiece[] {new(3,1,2),new(3,1,0),new(3,1,0)};
        var all=KimXaRule.Modifiers(parts,0).ToList();
        var slots=new[] {EquipSlot.KimXaCloak,EquipSlot.KimXaBadge,EquipSlot.KimXaBoots};
        for (int part=0;part<3;part++)
        {
            Assert.Equal(part,KimXaRule.PartOf(slots[part]));
            Assert.Equal(all[part],Assert.Single(KimXaRule.PieceModifiers(parts,part)));
            for (int tier=1;tier<=9;tier++) Assert.Equal(slots[part],Db.Items[KimXaRule.ItemId(part,tier)].Slot);
        }
        Assert.Equal(-1,KimXaRule.PartOf(EquipSlot.Ring1));
    }
}
