using Xunit;

namespace VLKT.Core.Tests;

public class DungeonRewardsTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Fact]
    public void PartyUsesLowestEligibleRebirth()
    {
        Assert.Equal(0, DungeonRewards.PartyCs([10, 0, 8], 0));
        Assert.Equal(5, DungeonRewards.PartyCs([10, 0, 5, 8], 5));
    }

    [Fact]
    public void ManualsCheckKillerAndDungeonSeparately()
    {
        string[] units = ["n05X","n096","n090","n075","n07R","n081","n0BG","n0BS","n0DI","n0DT","n0FF","n0F3"];
        int[] books = [99,100,101,102,103,104,268,269,399,400,481,482];
        for (int i = 0; i < units.Length; i++)
        {
            Assert.Equal(books[i], DungeonRewards.Manual(units[i], i, 12));
            Assert.Null(DungeonRewards.Manual(units[i], i + 1, 12));
            Assert.True(Db.Items.ContainsKey(Db.Sandbox!.Links.Single(x => x.ItemId == books[i]).RuntimeId!));
        }
        Assert.Null(DungeonRewards.Manual("n0DI", 7, 7));
        Assert.Equal(399, DungeonRewards.Manual("n0DI", 7, 8));
    }

    [Fact]
    public void NhatPhamChestChoosesOneOfThreeAndPreservesFullBagRewards()
    {
        var rng = new Random(71);
        var seen = new HashSet<int>();
        for (int i = 0; i < 200; i++)
        {
            var inv = new Inventory { MaxBagSlots = 0 };
            var player = new ProgressionState();
            long gold = inv.Gold, energy = player.ChanKhi;
            DungeonRewards.OpenNhatPhamChest(inv, player, rng);
            Assert.Empty(inv.PendingStageRewards);
            inv.DeliverStageRewards();
            int stones = inv.CountOf(EquipmentEnhanceLogic.StoneThienThachId);
            var result = (inv.Gold - gold, player.ChanKhi - energy, stones);
            Assert.True(result is (40,0,0) or (0,40000,0) or (0,0,>=10 and <=15));
            seen.Add(stones > 0 ? 1 : inv.Gold > gold ? 2 : 3);
        }
        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void ThaiHuHonorsStageAndRunLimitsAndExclusiveTalismans()
    {
        var rng = new Random(31);
        for (int round = 0; round < 2; round++)
        {
            var run = new DungeonInstance(Db.Dungeons["thai_hu"], 8);
            var unique = new HashSet<string>();
            for (int stage = 1; stage <= 15; stage++)
            {
                for (int i = 0; i < 40; i++)
                foreach (var (id, _) in Db.DropTables["drop_thai_hu_mob"].RollDetailed(0,rng,effectiveCs:8,dungeon:run).Items)
                {
                    if (id.StartsWith("dg_ca_")) continue;
                    if (id.StartsWith("dg_1eb_")) Assert.True(stage >= 4);
                    if (id.StartsWith("dg_1ec_")) Assert.True(stage >= 8);
                    Assert.True(unique.Add(id));
                }
                for (int i = 0; i < 200; i++)
                {
                    var items = Db.DropTables["drop_thai_hu_stage"].RollDetailed(200,rng,1.5,effectiveCs:8,dungeon:run).Items;
                    Assert.InRange(items.Count(x => x.ItemId.Contains("trieu_yeu_phu")), 0, 1);
                }
                run.CompleteCurrentStage();
            }
            Assert.Equal(3, unique.Count);
        }
    }

    [Fact]
    public void OncePerRunDropsAreLimitedForEachOwnerSeparately()
    {
        var rng = new Random(9);
        var run = new DungeonInstance(Db.Dungeons["thai_hu"], 8);
        while (run.CurrentStageIndex < 7) run.CompleteCurrentStage();
        var table = Db.DropTables["drop_thai_hu_mob"];
        var once = table.Entries.Where(e => e.OncePerRun).Select(e => e.ItemId).Order().ToList();
        Assert.Equal(3, once.Count);
        // Người đầu nhận đủ rồi thì người sau vẫn còn nguyên lượt của mình.
        foreach (string owner in new[] { "a", "b" })
        {
            var got = new List<string>();
            for (int i = 0; i < 2000; i++)
                got.AddRange(DungeonRewards.RollKill(run, Db.DropTables, table, false, false, rng, 1, owner).Items
                    .Select(x => x.ItemId).Where(once.Contains));
            Assert.Equal(once, got.Order());
        }
    }

    [Theory]
    [InlineData("n0BH", "co_quan", 3, 5)]
    [InlineData("n0BI", "quy_mau", 3, 6)]
    [InlineData("n0BJ", "tram_mo", 2, 4)]
    public void TanLangSubBossRollsThreeTimesPlusParty(string unit, string suffix, int lo, int hi)
    {
        string id = Db.Sandbox!.Units[unit].DropTableId;
        Assert.Equal("drop_tl_sub_" + suffix, id);
        var table = Db.DropTables[id];
        var coins = Assert.Single(table.Entries, e => e.ItemId == "dg_13c_tien_xu_co");
        Assert.Equal((lo, hi, 3, true), (coins.MinQty, coins.MaxQty, coins.QuantityRolls, coins.AddPlayerCount));
        var rng = new Random(11);
        for (int i = 0; i < 100; i++)
            Assert.InRange(table.RollDetailed(0, rng, playerCount: 6).Items.Single(x => x.ItemId == coins.ItemId).Qty, 3*lo+6, 3*hi+6);
    }

    [Fact]
    public void EveryStageResolvesPersonalAndGroundRewards()
    {
        var rng = new Random(42);
        var ids = new HashSet<string>();
        foreach (var d in Db.Dungeons.Values)
        {
            var run = new DungeonInstance(d, 12);
            foreach (var stage in run.ActiveStages)
            {
                var items = Db.Sandbox!.RollPersonalRewards(run, rng).ToList();
                Assert.All(items, id => Assert.True(Db.Items.ContainsKey(id), id));
                foreach (string id in new[] { stage.DropTableId, stage.MobDropTableId, stage.ChestDropTableId }
                    .Concat((stage.ExtraBosses ?? []).Select(b => b.DropTableId)).Where(x => !string.IsNullOrEmpty(x)))
                {
                    ids.Add(id);
                    var table = Db.DropTables[id];
                    Assert.Equal(0, table.MaxDrops);
                    Assert.All(table.Entries, e => Assert.True(e.Guaranteed || e.ExactChance, id));
                    foreach (int cs in Enumerable.Range(0, 13))
                    {
                        var roll = table.RollDetailed(200, rng, 1.5, effectiveCs:cs, dungeon:run);
                        Assert.All(roll.Items, x => Assert.True(Db.Items.ContainsKey(x.ItemId) && x.Qty > 0, id));
                    }
                }
                run.CompleteCurrentStage();
            }
        }
        Assert.Equal(83, ids.Count);
        foreach (var unit in new[] { "n0BH", "n0BI", "n0BJ", "n0DY", "n0E0" })
        {
            var id = Db.Sandbox!.Units[unit].DropTableId;
            Assert.True(Db.DropTables.ContainsKey(id));
            ids.Add(id);
        }
        Assert.Equal(88, ids.Count);
    }
}
