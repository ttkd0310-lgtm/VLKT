using Xunit;
namespace VLKT.Core.Tests;

public class GearCraftingTests
{
    private static readonly ContentDatabase Db=ContentDatabase.LoadFromDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Content")));
    private static SandboxData Data=>Db.Sandbox!;

    [Fact]
    public void EveryVariantEquipsWithoutChangingItsUnenhancedStats()
    {
        Assert.Equal(844,Data.CraftedGear.Length);
        var owner=new CombatEntity { Level=100,ChuyenSinh=12 };
        foreach(var def in Data.CraftedGear)
        {
            var inv=new Inventory();
            Assert.True(inv.AddItem(def.Id,1,false));
            Assert.True(inv.TryEquip(inv.Bag[0].InstanceId,owner,Db.Items,out var error),error);
            var actual=inv.CollectEquipmentModifiers(Db.Items);
            Assert.Equal(def.BaseModifiers.Select(x=>(x.Stat,x.Value)),actual.Select(x=>(x.Stat,x.Value)));
            inv.Equipped.Remove(def.Slot);
            Assert.Empty(inv.CollectEquipmentModifiers(Db.Items));
        }
        Assert.Equal(2800,Db.Items["map_equip_3001"].BaseModifiers.Single(x=>x.Stat==StatKey.MaxHp).Value);
    }

    [Fact]
    public void CraftedGearUsesTheJassIconOfItsSlotAndWeaponType()
    {
        // zok: icon = oF[OG][Cl] + "_" + dq; zpa(30,1,ob,..,61,61), zpa(30,10,oa,..,$9B,$9B), zpa(30,13,ov,..,$A6,$A6).
        Assert.Equal("icons/lifeskill/TB_non_61.png", Db.Items["map_equip_3001"].IconPath);
        Assert.Equal("icons/lifeskill/TB_ao_62.png", Db.Items["map_equip_3004"].IconPath);
        Assert.Equal("icons/lifeskill/TB_quan_63.png", Db.Items["map_equip_3007"].IconPath);
        Assert.Equal("icons/lifeskill/VK_trienthu_155.png", Db.Items["map_equip_3010"].IconPath);
        Assert.Equal("icons/lifeskill/VK_truong_166.png", Db.Items["map_equip_3013"].IconPath);
        Assert.All(Data.CraftedGear, g => Assert.StartsWith("icons/lifeskill/", g.IconPath));
    }

    [Fact]
    public void CraftingUsesServerBranchAndDoesNotChargeOnFailure()
    {
        var rng=new Random(34);
        var seen=new HashSet<GearPool>();
        foreach(var sect in Db.Sects.Values)
        foreach(var branch in sect.Branches)
        for(int tier=1;tier<=10;tier++)
        for(int category=1;category<=4;category++)
        {
            var player=new CombatEntity { SectId=sect.Id,Branch=branch.Id };
            var state=new ProgressionState();
            var inv=new Inventory { MaxBagSlots=0 };
            var stock=state.CraftResources;
            string a=category==1?$"Eitn:{tier}":$"Hz6S:{tier}", b=category==1?$"KW7k:{tier}":$"D2NK:{tier}";
            stock[a]=stock[b]=3;
            bool Make()=>Data.TryCraftGear(state,inv,player,tier,category,rng,out _);
            InventoryCapacityTests.Fill(inv);
            stock[b]--;
            Assert.False(Make());
            Assert.Equal(5,stock.Values.Sum());
            stock[b]++;
            Assert.True(Make());
            Assert.Equal(0,stock.Values.Sum());
            Assert.True(inv.MaxBagSlots > 400);
            var output=inv.Bag.Last();
            int index=category==1?KinhMachCatalog.ResolveWc3SectIndex(sect.Id,branch.Id):0;
            var pool=Data.GearPools.Single(x=>x.Tier==tier && x.Category==category && x.Branch==index);
            Assert.InRange(int.Parse(output.ItemId[10..]),pool.First,pool.First+pool.Count-1);
            seen.Add(pool);
        }
        Assert.Equal(220,seen.Count);
    }
}
