using Xunit;
namespace VLKT.Core.Tests;

public class ShopResourceTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Content")));
    private readonly Inventory inv = new() { Gold=1000, Silver=5000 };
    private readonly CombatEntity player = new() { Level=100, ChuyenSinh=5, SectId="thieu_lam" };
    private readonly ProgressionState state = new();
    private bool Buy(int id) => NpcShopLogic.TryPurchaseOrCraft(Db.NpcCatalog.GetShopSlot(id)!,player,inv,state,Db,1,out _);

    [Theory]
    [InlineData(759,200,50,167)]
    [InlineData(760,300,80,168)]
    public void MilitaryExchangeUsesGoldAndMeritForActualMaterial(int slot,int gold,int merit,int mapId)
    {
        inv.Gold=gold;
        state.QuanCong=merit-1;
        Assert.False(Buy(slot));
        Assert.Equal(gold,inv.Gold);
        state.QuanCong++;
        InventoryCapacityTests.Fill(inv);
        Assert.True(Buy(slot));
        Assert.Equal(0,inv.Gold);
        Assert.Equal(0,state.QuanCong);
        Assert.True(inv.MaxBagSlots > 400);
        Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==mapId).RuntimeId,inv.Bag.Last().ItemId);
    }

    [Theory]
    [InlineData(770,10,164)]
    [InlineData(771,20,162)]
    [InlineData(772,20,163)]
    public void LyExchangePrefersRingStorageThenLegacyBag(int slot,int gold,int mapId)
    {
        inv.Gold=2*gold;
        inv.MaxBagSlots=1;
        Assert.True(inv.AddItem("map_item_158"));
        state.CraftResources["bat-quai:map_item_158"]=1;
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(slot));
        Assert.Equal(0,state.CraftResources["bat-quai:map_item_158"]);
        Assert.Contains(inv.Bag,x=>x.ItemId=="map_item_158");
        Assert.True(Buy(slot));
        Assert.Equal(0,inv.Gold);
        var result=Assert.Single(inv.Bag);
        Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==mapId).RuntimeId,result.ItemId);
        Assert.Equal(2,result.Quantity);
    }

    [Theory]
    [InlineData(17,1,1)]
    [InlineData(21,5,16)]
    [InlineData(22,6,1)]
    [InlineData(26,10,16)]
    [InlineData(704,141,3)]
    public void ShopChargesPerPackAndDeliversAllUnits(int id,int mapId,int price)
    {
        var slot=Db.NpcCatalog.GetShopSlot(id)!;
        InventoryCapacityTests.Fill(inv);
        inv.Gold=price*11;
        Assert.True(Buy(id));
        Assert.Equal(408, inv.MaxBagSlots);
        var stack=inv.Bag.Last();
        Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==mapId).RuntimeId,stack.ItemId);
        Assert.Equal(10,stack.Quantity);
        Assert.Equal(price*10,inv.Gold);
        Assert.True(NpcShopLogic.TryPurchaseOrCraft(slot,player,inv,state,Db,10,out var msg));
        Assert.Contains("x100",msg);
        Assert.Equal(110,stack.Quantity);
        Assert.Equal(0,inv.Gold);
        Assert.False(Buy(id));
        inv.Gold=price;
        stack.Quantity=int.MaxValue-9;
        Assert.False(Buy(id));
        Assert.Equal(price,inv.Gold);
        Assert.Equal(int.MaxValue-9,stack.Quantity);
        inv.Gold=int.MaxValue;
        Assert.False(NpcShopLogic.TryPurchaseOrCraft(slot,player,inv,state,Db,int.MaxValue,out _));
        Assert.Equal(int.MaxValue,inv.Gold);
    }

    [Theory]
    [InlineData(555,270)] [InlineData(556,275)] [InlineData(557,271)] [InlineData(558,276)]
    public void GuildPacksCheckFullCostThenUseBestVoucher(int id,int mapId)
    {
        var slot=Db.NpcCatalog.GetShopSlot(id)!;
        state.GuildFund=slot.PointCost;
        inv.AddItem("map_item_377");
        inv.AddItem("map_item_379");
        Assert.False(Buy(id));
        state.GuildLevel=10;
        state.GuildFund--;
        Assert.False(Buy(id));
        state.GuildFund++;
        InventoryCapacityTests.Fill(inv);
        Assert.True(Buy(id));
        Assert.True(inv.MaxBagSlots > 400);
        Assert.Equal(slot.PointCost/5,state.GuildFund);
        Assert.Contains(inv.Bag,x=>x.ItemId=="map_item_377");
        Assert.DoesNotContain(inv.Bag,x=>x.ItemId=="map_item_379");
        Assert.Equal(10,inv.Bag.Single(x=>x.ItemId==$"map_item_{mapId}").Quantity);
    }

    [Theory]
    [InlineData(559,"tang_kiem","tu_quang")] [InlineData(560,"tu_quang","tang_kiem")]
    public void GuildBoostAppliesOnlyToMatchingDungeonForThirtyMinutes(int id,string key,string other)
    {
        var now=DateTimeOffset.UnixEpoch;
        state.GuildFund=40000;
        state.GuildLevel=10;
        bool Activate(DateTimeOffset t)=>GuildShop.Buy(Db.NpcCatalog.GetShopSlot(id)!,inv,state,Db,1,t,out _);
        Assert.True(Activate(now));
        Assert.False(Activate(now.AddMinutes(29)));
        Assert.Equal(20000,state.GuildFund);
        Assert.Equal(100,GuildShop.DungeonPoints(state,other,100,now));
        Assert.Equal(200,GuildShop.DungeonPoints(state,key,100,now.AddSeconds(1799)));
        Assert.Equal(100,GuildShop.DungeonPoints(state,key,100,now.AddMinutes(30)));
        Assert.True(Activate(now.AddMinutes(30)));
        Assert.Equal(0,state.GuildFund);
        Assert.Empty(inv.Bag);
    }

    [Fact]
    public void HerbRecipesConsumeMilitaryExchangeStockAndKeepRebirthSeparate()
    {
        for(int id=508;id<=537;id++)
        {
            int tier=id<533?(id-508)/5:id-533;
            int first=2*tier+1;
            int cs=id>=533?0:new[]{0,1,2,3,5}[tier];
            int price=6*(tier+1);
            inv.Gold=price;
            inv.Bag.Clear();
            state.ChuyenSinh=Math.Max(0,cs-1);
            state.CraftResources[$"KjFc:{first}"]=id<533?3:6;
            if(id<533) state.CraftResources[$"KjFc:{first+1}"]=5;
            if(cs>0)
            {
                Assert.False(Buy(id));
                Assert.Equal(price,inv.Gold);
                Assert.Equal(8,state.CraftResources.Values.Sum());
            }
            state.ChuyenSinh=cs;
            inv.Gold--;
            Assert.False(Buy(id));
            Assert.Equal(id<533?8:6,state.CraftResources.Values.Sum());
            inv.Gold=price;
            state.CraftResources[$"KjFc:{first}"]--;
            Assert.False(Buy(id));
            Assert.Equal(price,inv.Gold);
            Assert.Empty(inv.Bag);
            state.CraftResources[$"KjFc:{first}"]++;
            Assert.True(Buy(id));
            Assert.Equal(0,inv.Gold);
            Assert.Equal(0,state.CraftResources.Values.Sum());
            int output=id<533?325+(id-508)%5*5+tier:350+tier;
            Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==output).RuntimeId,Assert.Single(inv.Bag).ItemId);
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void FruitUsesBothHerbsWithAutomaticBagGrowth(int tier)
    {
        int first=2*tier+1, fruit=592+tier;
        inv.Gold=0; // thiếu bạc sẽ lấy vàng bù, nên bỏ vàng để thử trường hợp không đủ tiền
        state.MilitarySupplies[3]=10;
        inv.Silver=500*first-1;
        Assert.False(Buy(683+first));
        Assert.Equal(10,state.MilitarySupplies[3]);
        inv.Silver=5*500*(2*first+1);
        for(int herb=first;herb<=first+1;herb++)
        {
            for(int i=0;i<5;i++) Assert.True(Buy(683+herb));
            Assert.Equal(5,state.CraftResources[$"KjFc:{herb}"]);
        }
        Assert.Equal(0,inv.Silver);
        Assert.Equal(0,state.MilitarySupplies[3]);
        inv.MaxBagSlots=0;
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(fruit));
        Assert.Equal(0,state.CraftResources.Values.Sum());
        Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==384+tier).RuntimeId,Assert.Single(inv.Bag).ItemId);
    }

    [Fact]
    public void GuildCompanionPillsKeepDistinctIds()
    {
        state.GuildFund=80000;
        for(int id=502;id<=505;id++) Assert.True(Buy(id));
        Assert.Equal(0,state.GuildFund);
        Assert.Equal(new[]{"map_item_246","map_item_247","map_item_248","map_item_249"},inv.Bag.Select(x=>x.ItemId));
    }

    [Fact]
    public void LegacyGearRoundTripPreservesIdentityAndNeverGuessesAmbiguousVariants()
    {
        var catalog=Db.Sandbox!;
        Assert.Equal(19,catalog.LegacyGear.Count(x=>x.Value.Length==1));
        Assert.Equal(5,catalog.LegacyGear.Count(x=>x.Value.Length==2));
        var old=new CharacterSaveData();
        var weapon=new ItemInstance {ItemId="orig_481_thien_nghia_tu_han_am_kiem", EnhanceLevel=8};
        weapon.SocketedGems.AddRange(new[]{"gem1","gem2"});
        old.Inventory.Equipped.Add(EquipSlot.Weapon,weapon);
        old.Inventory.AddItem("orig_466_dieu_duong_quan");
        old.Inventory.AddItem("orig_476_thien_nghia_loi_am_nang_thu");
        old.Inventory.AddItem("orig_477_thien_nghia_quy_lan_thu",2);
        var loaded=SaveSystem.DeserializeAndMigrate(SaveSystem.Serialize(old));
        Assert.Equal((2,2),catalog.RestoreLegacyGear(loaded.Inventory));
        var again=SaveSystem.DeserializeAndMigrate(SaveSystem.Serialize(loaded)).Inventory;
        Assert.Equal((0,2),catalog.RestoreLegacyGear(again));
        var equipped=again.Equipped[EquipSlot.Weapon];
        Assert.Equal(weapon.InstanceId,equipped.InstanceId);
        Assert.Equal(weapon.SocketedGems,equipped.SocketedGems);
        Assert.Equal(8,equipped.EnhanceLevel);
        Assert.Equal("map_equip_6716",equipped.ItemId);
        Assert.Equal("orig_466_dieu_duong_quan",again.Bag[0].ItemId);
        Assert.Equal("map_equip_6711",again.Bag[1].ItemId);
        Assert.Equal(2,again.Bag[2].Quantity);
        Assert.Same(again.Bag[1],NpcShopLogic.FindPrerequisite(again,Db.NpcCatalog.GetShopSlot(493)!,Db.Items));
        again.Gold=1000;
        Assert.False(NpcShopLogic.TryPurchaseOrCraft(Db.NpcCatalog.GetShopSlot(491)!,player,again,state,Db,1,out var reason));
        Assert.Contains("trang bị cũ",reason);
        Assert.Equal(1000,again.Gold);
    }

    [Theory]
    [InlineData(588,49,"tang_kiem",9000)]
    [InlineData(589,49,"tu_quang",15000)]
    [InlineData(590,99,"cong_trang",9000)]
    [InlineData(591,99,"su_mon",6000)]
    public void ExchangeCreditsPointsWithoutBagSpace(int slot,int cost,string key,int amount)
    {
        inv.MaxBagSlots=0;
        state.HiepNghiaChiChung=cost-1;
        Assert.False(Buy(slot));
        state.HiepNghiaChiChung++;
        Assert.True(Buy(slot));
        Assert.Equal(amount,state.GetPoint(key));
        Assert.Equal(0,state.HiepNghiaChiChung);
        Assert.Empty(inv.Bag);
    }

    [Fact]
    public void WoodenDummyPointsBuySuMonPointsWithoutAnItem()
    {
        inv.MaxBagSlots=0;
        state.MocNhanPoints=4;
        Assert.False(Buy(366));
        Assert.Equal((4,0),(state.MocNhanPoints,state.SuMonPoints));
        state.MocNhanPoints=57;
        Assert.True(Buy(366));
        Assert.Equal((52,100),(state.MocNhanPoints,state.SuMonPoints));
        Assert.True(NpcShopLogic.TryPurchaseOrCraft(Db.NpcCatalog.GetShopSlot(366)!,player,inv,state,Db,10,out _));
        Assert.Equal((2,1100),(state.MocNhanPoints,state.SuMonPoints));
        Assert.Empty(inv.Bag);
    }

    [Theory]
    [InlineData(365,15,193)]
    [InlineData(390,50,220)]
    public void WoodenDummyPointsBuyYeuQuyetItemsAtHalfPrice(int slot,int cost,int mapId)
    {
        state.MocNhanPoints=cost-1;
        Assert.False(Buy(slot));
        state.MocNhanPoints++;
        Assert.True(Buy(slot));
        Assert.Equal(0,state.MocNhanPoints);
        Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==mapId).RuntimeId,Assert.Single(inv.Bag).ItemId);
    }

    [Theory]
    [InlineData(583,34,192,5)]
    [InlineData(584,25,220,1)]
    [InlineData(585,169,316,100)]
    [InlineData(586,99,242,7)]
    [InlineData(683,389,395,1)]
    [InlineData(755,5,495,1)]
    public void ExchangeDeliversContentsInsteadOfBundle(int slot,int cost,int mapId,int count)
    {
        state.HiepNghiaChiChung=cost;
        inv.MaxBagSlots=0;
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(slot));
        Assert.Equal(0,state.HiepNghiaChiChung);
        var item=Assert.Single(inv.Bag);
        Assert.Equal(Db.Sandbox!.Links.Single(x=>x.ItemId==mapId).RuntimeId,item.ItemId);
        Assert.Equal(count,item.Quantity);
    }

    [Fact]
    public void ExchangedBookCanBeActivated()
    {
        player.SectId="thuy_yen";
        player.Branch="vu_tien";
        state.HiepNghiaChiChung=189;
        state.ChuyenSinh=4;
        state.SuMonPoints=90000;
        Assert.True(Buy(582));
        Assert.Equal("map_item_417",Assert.Single(inv.Bag).ItemId);
        Assert.Equal(0,state.HiepNghiaChiChung);
        Assert.True(AdvanceBook(true));
        Assert.Empty(inv.Bag);
    }

    [Fact]
    public void ActivityCycleSurvivesReconnectAndNewMatch()
    {
        var match=Guid.NewGuid();
        state.EnterActivityMatch(match);
        state.AddPoint("hoat_bat",100);
        state.ActivityKills=11;
        state.ClaimedRewards.Add("activity_total_1");
        Assert.True(Buy(115));
        state.ClaimHeroMedal();
        var saved=System.Text.Json.JsonSerializer.Serialize(state);
        var restored=System.Text.Json.JsonSerializer.Deserialize<ProgressionState>(saved)!;
        restored.EnterActivityMatch(match);
        Assert.Equal(11,restored.ActivityKills);
        Assert.Contains("hoatbat_100",restored.ClaimedRewards);
        restored.ClaimHeroMedal();
        Assert.Equal(1,restored.HeroMedals);
        restored.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal(11,restored.ActivityKills);
        Assert.Equal(100,restored.HoatBat);
        Assert.Equal(0,restored.HeroMedalsPending);
        Assert.Equal(1,restored.HeroMedals);
        Assert.Equal(100,restored.TotalHoatBat);
        Assert.Contains("hoatbat_100",restored.ClaimedRewards);
        Assert.Contains("activity_total_1",restored.ClaimedRewards);
    }

    [Fact]
    public void MedalsAccumulatePerHundredPointsWithoutLimit()
    {
        state.AddPoint("hoat_bat",99);
        state.ClaimHeroMedal();
        Assert.Equal(0,state.HeroMedals);
        state.AddPoint("hoat_bat",2201);
        state.ClaimHeroMedal();
        state.ClaimHeroMedal();
        Assert.Equal(23,state.HeroMedals);
        Assert.Equal(2300,state.HoatBat);
        state.EnterActivityMatch(Guid.NewGuid());
        Assert.Equal(2300,state.TotalHoatBat);
    }

    [Theory]
    [InlineData(392,1,243)]
    [InlineData(393,4,244)]
    [InlineData(394,8,245)]
    [InlineData(400,20,427)]
    public void TomeExchangeConsumesFragmentsAtCapacity(int slot,int cost,int book)
    {
        inv.MaxBagSlots=1;
        Assert.True(inv.AddItem("map_item_242",cost));
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(slot));
        var result=Assert.Single(inv.Bag);
        Assert.Equal($"map_item_{book}",result.ItemId);
        Assert.Equal(1,result.Quantity);
        Assert.False(Buy(slot));
        Assert.Same(result,Assert.Single(inv.Bag));
    }

    [Theory]
    [InlineData("thieu_lam","vo_tong",4901)]
    [InlineData("vo_dang","dao_gia",4907)]
    [InlineData("con_lon","kiem_ton",4907)]
    [InlineData("cai_bang","tinh_y",4910)]
    [InlineData("thuy_yen","linh_nu",4916)]
    [InlineData("thuy_yen","vu_tien",4915)]
    [InlineData("minh_giao","tran_binh",4917)]
    [InlineData("minh_giao","thanh_chien",4914)]
    public void AssassinWeaponUsesBranchAndOnlyEnhancesAttack(string sect,string branch,int code)
    {
        player.SectId=sect;
        player.Branch=branch;
        state.HiepNghiaChiChung=299;
        inv.MaxBagSlots=0;
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(587));
        Assert.Equal(0,state.HiepNghiaChiChung);
        var item=Assert.Single(inv.Bag);
        Assert.Equal($"map_equip_{code}",item.ItemId);
        Assert.Equal(2,Db.Items[item.ItemId].ReqChuyenSinh);
        Assert.True(inv.TryEquip(item.InstanceId,player,Db.Items,out _));
        inv.Equipped[EquipSlot.Weapon].EnhanceLevel=2;
        var mods=inv.CollectEquipmentModifiers(Db.Items);
        Assert.Equal(1500,mods.Single(m=>m.Stat==StatKey.NgoaiCong).Value);
        Assert.Equal(1500,mods.Single(m=>m.Stat==StatKey.NoiKich).Value);
        Assert.Equal(.12,mods.Single(m=>m.Stat==StatKey.TiLePhatDongPhuPct).Value);
    }

    private bool AdvanceBook(bool activate) =>
        NpcShopLogic.TryAdvanceTranPhaiBook(inv,state,player,Db,activate,out _);

    [Theory]
    [InlineData("thieu_lam","vo_tong",226)]
    [InlineData("con_lon","kiem_ton",240)]
    [InlineData("thuy_yen","linh_nu",418)]
    [InlineData("thuy_yen","vu_tien",417)]
    [InlineData("minh_giao","tran_binh",479)]
    [InlineData("minh_giao","thanh_chien",480)]
    public void BookUsesBranchItemAndChargesOncePerLevel(string sect,string branch,int id)
    {
        player.SectId=sect;
        player.Branch=branch;
        state.ChuyenSinh=4;
        state.SuMonPoints=90000;
        inv.Gold=5000;
        Assert.True(inv.AddItem($"map_item_{id}",11));
        Assert.False(AdvanceBook(false));
        Assert.True(AdvanceBook(true));
        Assert.Equal(4000,inv.Gold);
        Assert.False(AdvanceBook(true));
        for(int level=2;level<=10;level++) Assert.True(AdvanceBook(false));
        Assert.False(AdvanceBook(false));
        Assert.Equal(10,state.TranPhaiBookLevel);
        Assert.Equal(1300,inv.Gold);
        Assert.Equal(90000,state.SuMonPoints);
        Assert.Equal(1,Assert.Single(inv.Bag).Quantity);
    }

    [Fact]
    public void BookRejectsMissingPrerequisitesWithoutPayment()
    {
        player.Branch="vo_tong";
        state.ChuyenSinh=4;
        state.SuMonPoints=90000;
        Assert.True(inv.AddItem("map_item_227"));
        Assert.False(AdvanceBook(true));
        Assert.Equal(1000,inv.Gold);
        Assert.True(inv.AddItem("map_item_226",2));
        state.SuMonPoints--;
        Assert.False(AdvanceBook(true));
        state.SuMonPoints++;
        state.ChuyenSinh--;
        Assert.False(AdvanceBook(true));
        state.ChuyenSinh++;
        inv.Gold=999;
        Assert.False(AdvanceBook(true));
        Assert.Equal(999,inv.Gold);
        inv.Gold=1000;
        Assert.True(AdvanceBook(true));
        inv.Gold=299;
        Assert.False(AdvanceBook(false));
        Assert.Equal(299,inv.Gold);
        Assert.Equal(1,state.TranPhaiBookLevel);
        Assert.Equal(2,inv.Bag.Count);
        Assert.All(inv.Bag,x=>Assert.Equal(1,x.Quantity));
    }

    [Fact]
    public void ThaiHuRingsUseSeparateCountersAndMixWithLegacyBagStacks()
    {
        var rng=new Random(42);
        inv.MaxBagSlots=1;
        Assert.True(inv.AddItem("map_item_160"));
        foreach(var unit in new[]{"n068","n069","n06A","n06B","n06C","n06D"})
            Db.Sandbox!.AwardThaiHuRing(state,1,unit,rng);
        Assert.False(Buy(497));
        Assert.Equal(6,state.CraftResources.Values.Sum());
        Assert.Single(inv.Bag);
        Db.Sandbox!.AwardThaiHuRing(state,10,"n06E",rng);
        Assert.True(Buy(497));
        Assert.Empty(inv.Bag);
        Assert.Equal(0,state.CraftResources.Values.Sum());
        Db.Sandbox.AwardThaiHuRing(state,11,"",rng);
        Assert.Equal(1,state.CraftResources.Values.Sum());
        Db.Sandbox.AwardThaiHuRing(state,1,"unknown",rng);
        Assert.Equal(1,state.CraftResources.Values.Sum());
    }

    [Fact]
    public void ActivityChecksPointsOrderAndSpace()
    {
        state.HoatBat=99;
        Assert.False(Buy(115));
        state.HoatBat=400;
        Assert.False(Buy(116));
        InventoryCapacityTests.Fill(inv);
        Assert.True(Buy(115));
        Assert.Equal(1010,inv.Gold);
        Assert.Equal(2000,state.ChanKhi);
        Assert.False(Buy(115));
        foreach(int id in new[]{116,117,118}) Assert.True(Buy(id));
        Assert.False(Buy(119));
        state.HoatBat=1500;
        Assert.True(Buy(119));
        inv.MaxBagSlots=inv.Bag.Count;
        Assert.Empty(state.GemStock);
        Assert.True(Buy(120));
        Assert.True(Buy(121));
        Assert.True(Buy(538));
        Assert.Equal(8,state.ClaimedRewards.Count);
        Assert.True(Buy(539));
        Assert.Empty(state.ClaimedRewards);
        Assert.Equal(1,state.HoatBatCycles);
        Assert.Equal(2,state.GemStock.Where(x=>x.Key%8==2).Sum(x=>x.Value));
        Assert.Equal(2,state.GemStock.Where(x=>x.Key%8==3).Sum(x=>x.Value));
        var flames=Db.Sandbox!.Links.Where(x=>x.ItemId is >=497 and <=501).Select(x=>x.RuntimeId).ToHashSet();
        Assert.Equal(4,inv.Bag.Where(x=>flames.Contains(x.ItemId)).Sum(x=>x.Quantity));
    }

    [Fact]
    public void LifetimeActivitySurvivesSpendingAndFinalRewardGrowsBag()
    {
        state.AddPoint("hoat_bat",5999);
        Assert.False(Buy(122));
        state.AddPoint("hoat_bat",30001);
        state.AddPoint("hoat_bat",-36000);
        inv.MaxBagSlots=1;
        for(int i=1;i<=5;i++) Assert.True(Buy(122));
        Assert.Equal(25,Assert.Single(inv.Bag).Quantity);
        inv.MaxBagSlots=inv.Bag.Count;
        Assert.True(Buy(122));
        Assert.False(Buy(122));
        Assert.Equal(3100,inv.Gold);
        Assert.Equal(1260000,state.ChanKhi);
        Assert.Equal(21000,state.DanhVong);
        Assert.Equal(360000,state.GuildFund);
        Assert.Contains(inv.Bag,x=>x.ItemId=="map_item_494" && x.Quantity==1);
    }

    [Fact]
    public void RebirthMilestonesAreOrderedAndAtomic()
    {
        state.ChuyenSinh=12;
        InventoryCapacityTests.Fill(inv);
        Assert.False(Buy(52));
        foreach(int id in new[]{51,52,53,54,55,56,419,420,640,641,739,740})
        {
            Assert.True(Buy(id));
            Assert.False(Buy(id));
        }
        Assert.True(inv.MaxBagSlots > 400);
        Assert.Equal(4120,inv.Gold);
        Assert.Equal(0,state.ChanKhi);
        Assert.Equal(760000,state.GuildFund);
        int Count(string id)=>inv.Bag.Single(i=>i.ItemId==id).Quantity;
        Assert.Equal(12,Count("mat_linh_phach"));
        Assert.Equal(27,Count("map_item_152"));
        Assert.Equal(50,Count("mat_manh_thien_thach"));
        Assert.Equal(110,Count("mat_thien_thach"));
        Assert.Equal(540,Count("mat_thien_thach_tinh_thach"));
    }

    [Fact]
    public void PathSelectionIsFreeUntilFirstRebirthAndReplacesBonuses()
    {
        inv.Gold=0;
        Assert.True(Buy(395));
        Assert.True(Buy(396));
        Assert.True(Buy(397));
        state.ChuyenSinh=2;
        Assert.False(Buy(398));
        Assert.Equal(ChuyenSinhPath.Ho,state.CsPath);
        var tiger=state.GetProgressionModifiers();
        Assert.Contains(tiger,m=>m.Stat==StatKey.MaxHpPct && m.Value==0.20);
        Assert.Contains(tiger,m=>m.Stat==StatKey.MaxMpPct && m.Value==0.20);
        Assert.Contains(tiger,m=>m.Stat==StatKey.VoCuPct && m.Value==0.14);
        inv.Gold=100;
        Assert.True(Buy(398));
        Assert.Equal(0,inv.Gold);
        var eagle=state.GetProgressionModifiers();
        Assert.DoesNotContain(eagle,m=>m.Stat==StatKey.VoCuPct);
        Assert.Contains(eagle,m=>m.Stat==StatKey.ControlRateReducePct && m.Value==0.14);
        Assert.Contains(eagle,m=>m.Stat==StatKey.PhaDichPct && m.Value==0.14);
    }

    [Fact]
    public void ThuyYenRingRequiresTierEightOreAndKeepsContribution()
    {
        player.SectId="thuy_yen";
        player.Branch="vu_tien";
        inv.AddItem("map_item_165"); inv.AddItem("map_item_163");
        state.CraftResources["KW7k:8"]=3;
        state.CraftResources["Eitn:3"]=3;
        state.SuMonPoints=60000;
        Assert.False(Buy(614));
        state.CraftResources["Eitn:8"]=3;
        state.SuMonPoints=59999;
        Assert.False(Buy(614));
        state.SuMonPoints=60000;
        player.Branch="linh_nu";
        Assert.False(Buy(614));
        player.Branch="vu_tien";
        Assert.True(Buy(614));
        Assert.Equal(60000,state.SuMonPoints);
        Assert.Equal(0,state.CraftResources["Eitn:8"]);
        Assert.Equal(3,state.CraftResources["Eitn:3"]);
        Assert.Equal(880,inv.Gold);
    }

    [Fact]
    public void RebirthRequiresTheCorrectBookAndChargesOnlyOnSuccess()
    {
        foreach(var slot in Db.NpcCatalog.ShopSlots.Values.Where(x=>x.RebirthTier>0).OrderBy(x=>x.RebirthTier))
        {
            player.Level=100;
            state.CsPath=ChuyenSinhPath.Long;
            inv.Gold=slot.PriceGold;
            state.ChanKhi=slot.ChanKhiCost;
            state.DanhVong=slot.RequiredDanhVong;
            state.SuMonPoints=slot.RequiredSuMonPoints;
            Assert.False(Buy(slot.Id));
            var book=Assert.Single(slot.ReqMaterials);
            Assert.EndsWith($"(Tầng {slot.RebirthTier})",book.Name);
            Assert.True(inv.AddItem(book.ItemId));
            state.ChanKhi--;
            Assert.False(Buy(slot.Id));
            state.ChanKhi++;
            player.Level=99;
            Assert.False(Buy(slot.Id));
            Assert.Equal(slot.PriceGold,inv.Gold);
            Assert.Single(inv.Bag);
            player.Level=100;
            Assert.True(Buy(slot.Id));
            Assert.Equal(40,player.Level);
            Assert.Equal(slot.RebirthTier,state.ChuyenSinh);
            Assert.Equal(0,inv.Gold);
            Assert.Equal(0,state.ChanKhi);
            Assert.Empty(inv.Bag);
            Assert.Equal(slot.RequiredDanhVong,state.DanhVong);
            Assert.Equal(slot.RequiredSuMonPoints,state.SuMonPoints);
        }
        Assert.Equal(12,state.ChuyenSinh);
    }

    [Theory]
    [InlineData(83,StatKey.SucManh,80)] [InlineData(84,StatKey.NoiCong,80)]
    [InlineData(85,StatKey.TiLeDocSatPct,0.25)] [InlineData(86,StatKey.ThanPhap,80)]
    [InlineData(87,StatKey.GanCot,80)] [InlineData(88,StatKey.MayMan,33)]
    public void ThaiHuExchangeWorksAtCapacity(int slot,StatKey stat,double value)
    {
        inv.MaxBagSlots=8;
        for(int i=153;i<=160;i++) Assert.True(inv.AddItem($"map_item_{i}"));
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(slot));
        var gear=Db.Items[Assert.Single(inv.Bag).ItemId];
        Assert.Equal(slot<86 ? EquipSlot.Ring1 : EquipSlot.Ring2,gear.Slot);
        Assert.Contains(gear.BaseModifiers,m=>m.Stat==stat && m.Value==value);
        Assert.Empty(state.JianghuTomes);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public void ThaiHuJewelryUsesCommandMaterialAndPreservesVariant(int variant)
    {
        var item=new ItemInstance { ItemId=Db.NpcCatalog.GetShopSlot(82+variant)!.OutputItemId, EnhanceLevel=4 };
        inv.Bag.Add(item);
        foreach(var (slot,material,price,group) in new[]{(749,166,50,52),(750,491,200,88),(751,492,500,89)})
        {
            var before=item.ItemId;
            inv.Gold=price;
            Assert.False(Buy(slot));
            Assert.Equal(price,inv.Gold);
            Assert.Equal(before,item.ItemId);
            var link=Db.Sandbox!.Links.Single(x=>x.ItemId==material);
            Assert.Contains(link.Name,Db.NpcCatalog.GetShopSlot(slot)!.TooltipBbcode);
            Assert.True(inv.AddItem(link.RuntimeId!));
            Assert.True(Buy(slot));
            Assert.Same(item,Assert.Single(inv.Bag));
            Assert.Equal(0,inv.Gold);
            Assert.Equal($"map_equip_{group*100+variant}",item.ItemId);
            Assert.Equal(4,item.EnhanceLevel);
            Assert.Equal(variant<=3?EquipSlot.Ring1:EquipSlot.Ring2,Db.Items[item.ItemId].Slot);
        }
    }

    [Theory]
    [InlineData(491,67,68)] [InlineData(494,68,69)] [InlineData(744,69,85)]
    public void TierUpgradesKeepVariantAndSocketsAndChargeOnce(int first,int source,int target)
    {
        for(int index=1;index<=29;index++)
        {
            int id=first+(index<=6?0:index<=10?1:2);
            var slot=Db.NpcCatalog.GetShopSlot(id)!;
            inv.Bag.Clear();
            inv.Gold=slot.PriceGold;
            state.CraftResources.Clear();
            var item=new ItemInstance {ItemId=$"map_equip_{source*100+index}", EnhanceLevel=7};
            item.SocketedGems.AddRange(new[]{"gem1","gem2"});
            inv.Bag.Add(item);
            foreach(var mat in slot.ReqMaterials)
            {
                if(mat.ResourceKey.Length>0) state.CraftResources[mat.ResourceKey]=mat.Qty;
                else if(mat.ItemId!="mat_thien_thach_tinh_thach") Assert.True(inv.AddItem(mat.ItemId,mat.Qty));
            }
            Assert.False(Buy(id));
            Assert.Equal(slot.PriceGold,inv.Gold);
            Assert.Equal($"map_equip_{source*100+index}",item.ItemId);
            Assert.True(inv.AddItem("mat_thien_thach_tinh_thach",slot.ReqMaterials.Single(x=>x.ItemId=="mat_thien_thach_tinh_thach").Qty));
            Assert.True(NpcShopLogic.TryPurchaseOrCraft(slot,player,inv,state,Db,1,out var error),error);
            Assert.Same(item,Assert.Single(inv.Bag));
            Assert.Equal($"map_equip_{target*100+index}",item.ItemId);
            Assert.Equal(7,item.EnhanceLevel);
            Assert.Equal(new[]{"gem1","gem2"},item.SocketedGems);
            Assert.Equal(0,inv.Gold);
            Assert.Equal(0,state.CraftResources.Values.Sum());
        }
    }

    [Theory]
    [InlineData(491,20)] [InlineData(494,30)] [InlineData(744,45)]
    public void UpgradeCostsUseThirdTierMeteorAndNeverAwardMenuCommands(int first,int cost)
    {
        for(int id=first;id<first+3;++id)
        {
            var slot=Db.NpcCatalog.GetShopSlot(id)!;
            Assert.Equal(cost,slot.ReqMaterials.Single(m=>m.ItemId=="mat_thien_thach_tinh_thach").Qty);
            Assert.False(slot.PendingEquipmentOutput);
            Assert.NotEmpty(slot.UpgradeTargets);
            Assert.Empty(slot.OutputItemId);
            Assert.False(NpcShopLogic.TryPurchaseOrCraft(slot,player,inv,state,Db,1,out var message));
            Assert.NotEmpty(message);
            Assert.Equal(1000,inv.Gold);
        }
    }

    [Theory]
    [InlineData(497)] [InlineData(498)] [InlineData(499)] [InlineData(500)] [InlineData(501)]
    public void EightDistinctRingsUnlockOnceAndDuplicatesGiveFragments(int slot)
    {
        inv.MaxBagSlots=8;
        for(int id=153;id<160;id++) Assert.True(inv.AddItem($"map_item_{id}",3));
        Assert.False(Buy(slot));
        Assert.Empty(state.JianghuTomes);
        Assert.All(inv.Bag,i=>Assert.Equal(3,i.Quantity));
        Assert.True(inv.AddItem("map_item_160",3));
        Assert.True(Buy(slot));
        Assert.Equal(slot-496,Assert.Single(state.JianghuTomes));
        Assert.All(inv.Bag,i=>Assert.Equal(2,i.Quantity));
        Assert.True(Buy(slot));
        Assert.Equal(1,inv.Bag.Single(i=>i.ItemId=="map_item_242").Quantity);
        Assert.True(Buy(slot));
        Assert.Equal(2,Assert.Single(inv.Bag).Quantity);
    }

    [Theory]
    [InlineData(548,9,2)] [InlineData(554,15,3)]
    public void EventShopTomesUnlockOnceThenGiveTierFragments(int slot,int tome,int tier)
    {
        state.EventPoints=200;
        Assert.True(Buy(slot));
        Assert.Equal(1,JianghuTomeRules.Level(state,tome));
        Assert.Empty(inv.Bag);
        Assert.True(Buy(slot));
        Assert.Equal(tier,Assert.Single(inv.Bag,i=>i.ItemId=="map_item_242").Quantity);
        Assert.Equal(1,JianghuTomeRules.Level(state,tome));
    }

    [Fact]
    public void HerbsUseMilitaryStockAndNotBagSpace()
    {
        inv.MaxBagSlots=0;
        inv.Gold=0; // thiếu bạc sẽ lấy vàng bù
        Assert.False(Buy(693));
        Assert.Equal(5000,inv.Silver);
        state.MilitarySupplies[3]=2;
        Assert.True(Buy(693));
        Assert.Equal(1,state.CraftResources["KjFc:10"]);
        Assert.Equal(0,inv.Silver);
        Assert.False(Buy(684));
        Assert.Equal(1,state.MilitarySupplies[3]);
        Assert.Empty(inv.Bag);
    }

    [Fact]
    public void BranchAndGatheredMaterialsAreNotBagItems()
    {
        state.SuMonPoints=40000;
        inv.MaxBagSlots=2;
        inv.AddItem("map_item_165"); inv.AddItem("mat_da_su_tinh");
        state.CraftResources["Hz6S:8"]=3;
        state.CraftResources["D2NK:8"]=3;
        player.Branch="tuc_gia";
        Assert.False(Buy(243));
        player.Branch="vo_tong";
        state.CraftResources["D2NK:8"]=2;
        Assert.False(Buy(243));
        Assert.Equal(1000,inv.Gold);
        Assert.Equal(2,inv.Bag.Count);
        Assert.Equal(3,state.CraftResources["Hz6S:8"]);
        state.CraftResources["D2NK:8"]=3;
        Assert.True(Buy(243));
        Assert.Equal(920,inv.Gold);
        Assert.Equal(0,state.CraftResources["Hz6S:8"]);
        Assert.Equal(0,state.CraftResources["D2NK:8"]);
        Assert.Equal(Db.NpcCatalog.GetShopSlot(243)!.OutputItemId,Assert.Single(inv.Bag).ItemId);
    }

    [Fact]
    public void FiveColorPointsChargedOnceAtCapacity()
    {
        // z14 → VfZ(16): lần đầu mở khóa Mật Tịch Giang Hồ (không cần ô trống), trùng thì 4 Mảnh Mật Tịch.
        state.NguSacChiTinh=12;
        inv.MaxBagSlots=0;
        Assert.True(Buy(694));
        Assert.Equal(6,state.NguSacChiTinh);
        Assert.Equal(1,JianghuTomeRules.Level(state,16));
        Assert.True(inv.HasFreeSlot());
        Assert.True(Buy(694));
        Assert.Equal(0,state.NguSacChiTinh);
        Assert.Equal(4,Assert.Single(inv.Bag).Quantity);
    }
    [Fact]
    public void DragonPearlNeedsSixDistinctFragments()
    {
        var slot = Db.NpcCatalog.GetShopSlot(99)!;
        var parts = slot.ReqMaterials.Where(m => m.Name.StartsWith("Mảnh Long Châu")).ToArray();
        Assert.Equal(6,parts.Select(m => m.ItemId).Distinct().Count());
        inv.AddItem("orig_64_that_thai_linh_lung");
        inv.AddItem(parts[0].ItemId,6);
        Assert.False(Buy(99));
        Assert.Equal(1000,inv.Gold);
        foreach (var part in parts.Skip(1)) inv.AddItem(part.ItemId);
        Assert.True(Buy(99));
        Assert.Equal(5,inv.Bag.Single(x=>x.ItemId==parts[0].ItemId).Quantity);
    }

    [Fact]
    public void MountUnlockSlotsAreGatedByShardsAndLuuBut()
    {
        var s561=Db.NpcCatalog.GetShopSlot(561)!; var s562=Db.NpcCatalog.GetShopSlot(562)!;
        Assert.Equal(7,s561.MountFg); Assert.Equal(8,s562.MountFg);
        inv.Gold=1_000_000; inv.Silver=1_000_000; inv.MaxBagSlots=10;
        state.Repeatable.MountShards=99;
        Assert.False(NpcShopLogic.TryPurchaseOrCraft(s561,player,inv,state,Db,1,out var m1));
        Assert.Contains("99/100",m1);
        state.Repeatable.MountShards=100;
        NpcShopLogic.TryPurchaseOrCraft(s561,player,inv,state,Db,1,out var m2);
        Assert.DoesNotContain("Mảnh Thú",m2);
        Assert.Equal(100,state.Repeatable.MountShards);
        Assert.False(NpcShopLogic.TryPurchaseOrCraft(s562,player,inv,state,Db,1,out var m3));
        Assert.Contains("Lưu Bút",m3);
        state.Repeatable.LuuButClaimed=true;
        NpcShopLogic.TryPurchaseOrCraft(s562,player,inv,state,Db,1,out var m4);
        Assert.DoesNotContain("Lưu Bút",m4);
    }
}
