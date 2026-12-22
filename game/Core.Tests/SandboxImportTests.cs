using VLKT.Core;
using Xunit;
namespace VLKT.Core.Tests;

public class SandboxImportTests
{
    internal static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Content")));

    [Fact]
    public void DynamicGrantsRequireContextAndResolveExactItemsAndCounts()
    {
        var data=Db.Sandbox!;
        var rng=new Random(23);
        var context=new GrantContext("n00I", 3, new Dictionary<string,int> {
            ["XA"]=325,["lv"]=7,["lu"]=4,["cS"]=2,["Fg"]=164,["XC"]=3,
            ["lx"]=1,["Op"]=384,["Ao"]=9,["c8"]=6 });
        (int Line,int Item,int Count)[] expected = {
            (85756,7,1),(86502,325,1),(86715,7,20),(89998,325,10),(90007,325,4),
            (90227,12,1),(90315,228,1),(90417,2,1),(90422,2,1),(90427,2,1),
            (95993,325,1),(98394,164,1),(115902,237,1),(115908,364,1),(122031,384,1),
            (127325,7,9),(139340,384,6),(139396,244,1),(144771,431,1),(144775,431,1)
        };
        Assert.Equal(expected.Select(x=>x.Line),data.Grants.Where(x=>x.ItemResolution.Status=="dynamic_item_expression").Select(x=>x.Line).Order());
        foreach(var (line,item,count) in expected)
        {
            Assert.Null(data.ResolveGrant(line,new(),rng));
            var result=data.ResolveGrant(line,context,rng);
            Assert.Equal(data.Links.Single(x=>x.ItemId==item).RuntimeId,result?.ItemId);
            Assert.Equal(count,result?.Quantity);
        }
    }

    [Theory]
    [InlineData("luong_son_bac",9)] [InlineData("sat_thu_duong",18)]
    [InlineData("tang_kiem",7)] [InlineData("nhat_pham_duong",5)] [InlineData("tu_quang_cac",6)]
    [InlineData("thai_hu",10)] [InlineData("thien_mon_tran",5)] [InlineData("thu_vien_thach_co",5)]
    public void GuaranteedStageLootSurvivesFullBag(string dungeon,int checkpoint)
    {
        var data=Db.Sandbox!;
        var inv=new Inventory{MaxBagSlots=0};
        var rng=new Random(1);
        Assert.Empty(data.DeliverCheckpoint(dungeon,checkpoint-1,inv,rng));
        var items=data.DeliverCheckpoint(dungeon,checkpoint,inv,rng);
        Assert.Contains(items,id=>data.Links.Any(x=>x.RuntimeId==id && x.ItemId is >=497 and <=501));
        Assert.Empty(inv.PendingStageRewards);
        Assert.Equal(8, inv.MaxBagSlots);
        inv.DeliverStageRewards();
        inv.DeliverStageRewards();
        Assert.Empty(inv.PendingStageRewards);
        Assert.Equal(items.Count,inv.Bag.Sum(x=>x.Quantity));
        if(dungeon=="thai_hu")
        {
            Assert.Single(data.DeliverCheckpoint(dungeon,15,inv,rng));
            Assert.Equal(2,inv.Bag.Single(x=>x.ItemId=="dg_bb_bo_kobe").Quantity);
        }
    }

    [Fact]
    public void CheckpointRollDoesNotMutateInventoryBeforeGroundPickup()
    {
        var data = Db.Sandbox!;
        var inv = new Inventory { MaxBagSlots = 48 };
        var before = System.Text.Json.JsonSerializer.Serialize(inv);
        var rolled = data.RollCheckpointRewards("thai_hu", 10, new Random(1));
        Assert.Equal(2, rolled.Count);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(inv));
    }

    [Theory]
    [InlineData("tang_kiem",10,8,7,16,20,8)]
    [InlineData("thai_hu",8,15,10,8,18,15)]
    [InlineData("thien_mon_tran",3,5,5,9,12,5)]
    [InlineData("thu_vien_thach_co",7,6,5,13,16,6)]
    [InlineData("nhat_pham_duong",8,5,5,14,17,5)]
    [InlineData("luong_son_bac",8,13,9,14,17,13)]
    public void ActivityUsesMapCheckpointsAndSkipsWaveOnlyStages(string id,int cs,int stages,
        int checkpoint,int regular,int bonus,int lastPaid)
    {
        var run=new DungeonInstance(Db.Dungeons[id],DungeonDifficulty.Hell,cs);
        Assert.Equal(stages,run.ActiveStages.Count);
        for(int stage=1;stage<=stages;stage++)
        {
            bool skip=stage>lastPaid || (id=="tang_kiem" && stage==6) || (id=="nhat_pham_duong" && stage==1) || (id=="luong_son_bac" && stage is >=2 and <=5);
            Assert.Equal(skip ? 0 : regular+(stage==checkpoint ? bonus : 0),run.TakeStageActivity());
            Assert.Equal(0,run.TakeStageActivity());
            Assert.True(run.CompleteCurrentStage());
        }
    }

    [Theory]
    [InlineData(2,3,11)]
    [InlineData(5,4,14)]
    [InlineData(12,8,21)]
    public void AssassinStagesPayActivityOnceWithUncappedFinalBonus(int cs,int regular,int bonus)
    {
        var run = new DungeonInstance(Db.Dungeons["sat_thu_duong"], DungeonDifficulty.Normal, cs);
        var state = new ProgressionState();
        Assert.Equal(18, run.ActiveStages.Count);
        for(int i=1;i<=18;i++)
        {
            int earned=run.TakeStageActivity();
            Assert.Equal(regular+(i==18 ? bonus : 0),earned);
            state.AddPoint("hoat_bat",earned);
            Assert.Equal(0,run.TakeStageActivity());
            Assert.True(run.CompleteCurrentStage());
        }
        Assert.Equal(0,run.TakeStageActivity());
        Assert.Equal(18*regular+bonus,state.HoatBat);
        Assert.Equal(state.HoatBat,state.TotalHoatBat);
    }

    [Fact]
    public void KillCountSkipsNoRewardUnitsAndDummies()
    {
        var state = new ProgressionState();
        var units = Db.Sandbox!.Units;
        units["n0DJ"].RecordKill(state);
        units["n0FN"].RecordKill(state);
        Assert.Equal(0,state.ActivityKills);
        units["n068"].RecordKill(state);
        state.ChuyenSinh=3;
        units["n068"].RecordKill(state);
        Assert.Equal(2,state.ActivityKills);
    }

    [Fact]
    public void CatalogUsesSourceStatsWithoutChangingSaveIds()
    {
        var data = Assert.IsType<SandboxData>(Db.Sandbox);
        Assert.Equal(324, data.Quests.Sum(x => x.Steps.Length));
        Assert.Equal(20, data.Grants.Count(x => x.ItemResolution.Status == "dynamic_item_expression"));
        Assert.Equal(10, data.WorldItems.Length);
        var boss = Db.Mobs["boss_thieu_lam_lv60"];
        Assert.Equal("Xi Hỏa Ác Tăng", boss.Name);
        Assert.Equal(31200000, boss.MaxHp);
        Assert.Equal(130, boss.Level);
        Assert.Throws<InvalidDataException>(() => (data with { Version = 0 }).Apply(Db));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(32)]
    public void MilitaryExchangeConsumesOnlyItsOwnStock(int id)
    {
        var slot = Db.NpcCatalog.GetShopSlot(id)!;
        var inv = new Inventory();
        var p = new ProgressionState { MilitaryExchanges = 9 };
        bool Exchange() => NpcShopLogic.TryPurchaseOrCraft(slot, new CombatEntity(), inv, p, Db, 1, out _);
        Assert.False(Exchange());
        p.MilitarySupplies[id-29] = 20;
        Assert.True(Exchange());
        Assert.False(Exchange());
        Assert.Equal(10,p.MilitarySupplies[id-29]);
        Assert.Equal(800,p.CongTrang);
        Assert.Equal(2,p.QuanCong);
        Assert.Empty(inv.Bag);
    }
    [Fact]
    public void MapIdentityAndConditionalGrantResolution()
    {
        var data = Db.Sandbox!;
        Assert.Equal(501, data.Links.Select(x => x.RuntimeId).Distinct().Count());
        Assert.All(data.Links, x => Assert.True(Db.Items.ContainsKey(x.RuntimeId!)));
        var rng = new Random(41);
        Assert.Null(data.ResolveGrant(90227, new(), rng));
        Assert.Equal("map_item_12", data.ResolveGrant(90227, new(UnitId: "n00I"), rng)?.ItemId);
        Assert.Equal("map_item_226", data.ResolveGrant(90315, new(Branch: 1), rng)?.ItemId);
        Assert.Null(data.ResolveGrant(90315, new(Branch: 16), rng));
        var context = new GrantContext("n00I",1,new Dictionary<string,int> {
            ["cS"]=1,["lu"]=1,["B4"]=1,["Ao"]=1,["c8"]=1,["lv"]=1,["XA"]=1,
            ["Fg"]=1,["Op"]=1,["XC"]=1,["lx"]=1 });
        foreach (var site in data.Grants)
        {
            var result = data.ResolveGrant(site.Line,context,rng);
            Assert.True(result.HasValue, $"{site.Line}: {site.ItemIdExpression}");
            Assert.True(result.Value.Quantity > 0);
            if (site.ItemResolution.CandidateIds.Length > 0)
                Assert.Contains(data.Links.Single(x => x.RuntimeId == result.Value.ItemId).ItemId,site.ItemResolution.CandidateIds);
        }
    }

    [Fact]
    public void Quest_equipment_has_real_modifiers_and_delivers_old_debt_once()
    {
        foreach (int code in Enumerable.Range(1001,19).Concat(Enumerable.Range(5101,5)).Concat(Enumerable.Range(8001,5)))
        {
            var item=Db.Items[$"map_equip_{code}"];
            Assert.NotEmpty(item.BaseModifiers);
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.Equal(code is >=1006 and <=1019,item.Slot==EquipSlot.Weapon);
        }
        var env=new RepeatableQuestEnv { Prog=new(), Inv=new(), Hero=new(),
            ResolveItem=code=>Db.Items.ContainsKey($"map_equip_{code}") ? $"map_equip_{code}" : null,
            IsStackable=_=>false };
        env.State.PendingGear.Add(5101);
        env.State.DaTauMilestone=4;
        env.State.DaTauPoints=1000;
        for (int i=0;i<9;i++) Assert.True(DaTauRules.ClaimMilestone(env).Ok);
        DaTauRules.DeliverPendingGear(env);
        Assert.Empty(env.State.PendingGear);
        foreach (int code in DaTauRules.MilestoneGear.Where(x=>x>0)) Assert.Equal(1,env.CountItem(code));
    }
}
