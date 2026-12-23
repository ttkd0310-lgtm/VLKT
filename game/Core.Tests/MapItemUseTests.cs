using Xunit;

namespace VLKT.Core.Tests;

public class MapItemUseTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
    private static RepeatableQuestEnv Env() => new()
    {
        Prog = new(), Inv = new(), Hero = new() { ChuyenSinh = 3 }, Rng = new Random(29),
        ResolveItem = j => Db.Sandbox!.Links.Single(x => x.ItemId == j).RuntimeId
    };

    [Fact]
    public void EverySetAppliesOnceAtEachThreshold()
    {
        var sets = Db.Sets.Values.Where(s => s.SetId.StartsWith("zpa_")).ToArray();
        Assert.Equal(95, sets.Length);
        Assert.Equal(321, Db.Items.Values.Count(i => i.Id.StartsWith("map_equip_") && i.SetId?.StartsWith("zpa_") == true));
        foreach (var set in sets)
        {
            var pieces = Db.Items.Values.Where(i => i.SetId == set.SetId).DistinctBy(i => i.Slot).ToArray();
            Assert.Equal(3, pieces.Length);
            var inv = new Inventory();
            for (int count = 1; count <= 3; count++)
            {
                var piece = pieces[count-1];
                inv.Equipped[piece.Slot] = new ItemInstance { ItemId = piece.Id };
                var actual = inv.CollectEquipmentModifiers(Db.Items, Db.Sets).Where(m => m.Source == "set").ToList();
                Assert.Equal(set.PieceBonuses.Where(x => x.Key <= count).SelectMany(x => x.Value), actual);
            }
        }
        Assert.Equal(0.15, Assert.Single(Db.Sets["zpa_1"].PieceBonuses[2]).Value);
        Assert.Equal(20, Assert.Single(Db.Sets["zpa_1"].PieceBonuses[3]).Value);
        Assert.False(Db.Sets["zpa_20"].PieceBonuses.ContainsKey(2));
        Assert.Equal(.30, Assert.Single(Db.Sets["zpa_45"].PieceBonuses[2]).Value);
    }

    [Fact]
    public void SpecialItemsConsumeExactlyOneAndRespectLimits()
    {
        foreach (var id in Enumerable.Range(1, 501).Where(MapItemUse.Handles))
        {
            var env = Env();
            var item = Db.Items[env.ResolveItem(id)!];
            Assert.True(item.IsConsumable && item.Slot == EquipSlot.None, item.Id);
            Assert.False(MapItemUse.Use(env,id,item.Name).used);
            if (id == 494) env.Prog.HoaCanhMeridian = 10;
            if (CompanionTraining.Handles(id))
            {
                var training = env.Prog.CompanionTraining;
                training.Deploy([new CompanionEssence(id == 246 ? 1 : 2, 90)], 0);
                training.Level = 4;
            }
            if (id is 151 or 152) env.Prog.MatTichLevel = env.Prog.MatTichTier = 1;
            if (id is >= 250 and <= 267)
            {
                var (slot, level) = GearSpirit.Decode(id);
                env.Inv.Equipped[slot] = new ItemInstance { ItemId = Db.Items.Values.First(x => x.Slot == slot).Id };
                env.Inv.Spirits[slot] = new GearSpirit(level, 1);
            }
            env.GiveItem(id, 2);
            Assert.True(MapItemUse.Use(env,id,item.Name).used, item.Id);
            Assert.Equal(1, env.CountItem(id));
            if (id is 208 or 359 or 360 or 361)
            {
                Assert.False(MapItemUse.Use(env,id,item.Name).used);
                Assert.Equal(1, env.CountItem(id));
            }
            switch (id)
            {
                case 135: Assert.Equal(22000, env.Prog.ChanKhi); break;
                case 142 or 192: Assert.Equal(100, env.Prog.HiepNghia); break;
                case >= 143 and <= 145: Assert.Equal(5000 << (id - 143), env.Prog.GuildFund); break;
                case >= 146 and <= 150:
                    var dan = Assert.Single(env.Hero.Buffs.ActiveBuffs).Def;
                    Assert.Equal(600, dan.Duration);
                    Assert.Equal(100*(id-145), dan.Modifiers[0].Value);
                    Assert.False(MapItemUse.Use(env, id, item.Name).used);
                    break;
                case >= 250 and <= 267:
                    Assert.Contains(env.Inv.CollectEquipmentModifiers(Db.Items), m => m.Source == "spirit");
                    break;
                case >= 194 and <= 199:
                    var essence = Assert.Single(env.Prog.CompanionEssences);
                    Assert.InRange(essence.Type, Math.Max(1,(id-194)*4), (id-193)*4-1);
                    Assert.InRange(essence.Aptitude, (id-193)*10, new[]{30,40,50,60,80,120}[id-194]); break;
                case 208:
                    var mods = env.Prog.GetProgressionModifiers().Where(x => x.Source == "nhan_sam_van_nam").ToList();
                    Assert.Equal(4, mods.Count);
                    Assert.All(mods,m => Assert.Equal(100,m.Value)); break;
                case >= 209 and <= 214: Assert.Equal(20, env.Inv.Gold); break;
                case 323 or 324 or 394 or 395: Assert.Single(env.Prog.JianghuTomes); break;
                case >= 355 and <= 357: Assert.Equal((id-354)*3,env.Prog.CraftResources.Values.Sum()); break;
                case 358: Assert.Equal(40,env.Hero.Potentials.UnspentPoints); break;
                case >= 359 and <= 361:
                    var buff = Assert.Single(env.Hero.Buffs.ActiveBuffs).Def;
                    Assert.Equal(300,buff.Duration);
                    Assert.Equal(120,buff.Modifiers[0].Value);
                    if (id == 361) Assert.Equal(4000,buff.Modifiers[1].Value);
                    break;
                case 362:
                    Assert.Equal(10,env.Prog.CraftResources.Count);
                    Assert.All(env.Prog.CraftResources.Values,v=>Assert.Equal(12,v)); break;
                case >= 401 and <= 407:
                    Assert.Equal(id-400, Assert.Single(env.Prog.GemStock).Key % 8); break;
                case 494:
                    Assert.Equal((1,0,130),(env.Prog.HoaCanhLevel,env.Prog.HoaCanhMeridian,env.Hero.Potentials.UnspentPoints));
                    Assert.False(MapItemUse.Use(env,id,item.Name).used);
                    break;
                case 495: Assert.Equal(10000,env.Prog.HoaCanhExp); break;
            }
        }
    }

    [Fact]
    public void CompanionResourcesLimitsAndSave()
    {
        var env = Env();
        var bag = env.Prog.CompanionEssences;
        var t = env.Prog.CompanionTraining;
        bag.Add(new(1,90));
        t.Deploy(bag,0);
        Assert.Empty(bag);
        t.Spirit = 1000;
        env.Prog.ChanKhi = 15000;
        env.GiveItem(135);
        env.Inv.Silver = 43999;
        t.Advance(env);
        Assert.Equal(1,env.CountItem(135));
        Assert.Equal(15000,env.Prog.ChanKhi);
        Assert.Equal(1000,t.Spirit);
        env.Inv.Silver++;
        t.Advance(env);
        Assert.Equal(2,t.Level);
        Assert.Equal(0,env.Inv.Silver);
        Assert.Equal(0,env.Prog.ChanKhi);
        Assert.Equal(0,env.CountItem(135));
        Assert.Equal(138,Assert.Single(t.Modifiers(),m=>m.Stat==StatKey.ThanPhap).Value);
        for (int i=0;i<4;i++) bag.Add(new(2,30));
        t.Recall(bag);
        Assert.NotNull(t.Active);
        bag.Clear();
        t.Level = 9;
        Assert.True(t.Use(112).used);
        Assert.False(t.Use(112).used);
        for (int i=113;i<=117;i++) Assert.True(t.Use(i).used);
        Assert.False(t.Use(118).used);
        t.Recall(bag);
        Assert.Empty(bag);
        var json = System.Text.Json.JsonSerializer.Serialize(t);
        var restored = System.Text.Json.JsonSerializer.Deserialize<CompanionTraining>(json)!;
        Assert.Equal(5400,restored.Power);
        Assert.Equal(t.Active,restored.Active);
        Assert.Equal(t.Skills,restored.Skills);
    }

    [Fact]
    public void SummonRegionsAndOwnerRewards()
    {
        var env = Env();
        int[] ids = [419,420,421,422,423,424,425,202,203,204,496];
        (int x,int y)[] positions = [(-29088,-17360),(3264,-17680),(7264,11920),(28064,-7920),
            (-7360,-14096),(7744,20496),(20160,-2416),(0,0),(7968,16880),(7968,16880),(7968,16880)];
        for(int i=0;i<ids.Length;i++)
        {
            int kind = MapSummon.KindFor(ids[i]);
            Assert.Equal(i+1,kind);
            Assert.Null(MapSummon.Resolve(kind,kind==8 ? 5000 : 0,kind==8 ? 3000 : 0,env.Rng));
            var rule = MapSummon.Resolve(kind,positions[i].x,positions[i].y,env.Rng)!;
            Assert.NotNull(rule);
            Assert.False(rule.AwardOwner(env,1,2));
            Assert.Equal(i<7,rule.AwardOwner(env,1,1));
        }
        Assert.Equal(78,env.CountItem(316));
        Assert.Equal(7,env.CountItem(453));
        Assert.Equal(23*RepeatableQuestConst.FZ,env.Prog.ChanKhi);
    }

    [Fact]
    public void MeridianUseCountsMatchAllMapPills()
    {
        foreach (int id in Enumerable.Range(428,23))
        {
            var env = Env();
            var item = Db.Items[env.ResolveItem(id)!];
            int limit = id == 428 ? 5 : 1;
            Assert.Equal(limit,item.KinhMachMaxUses);
            Assert.Equal(3,item.GrantKinhMachPoints);
            int before = env.Prog.KinhMachPoints;
            for (int i=0;i<limit;i++) Assert.True(env.Prog.TryUseKinhMachPointItem(item.Id,limit,out _));
            Assert.False(env.Prog.TryUseKinhMachPointItem(item.Id,limit,out _));
            Assert.Equal(before+3*limit,env.Prog.KinhMachPoints);
        }
    }

    [Fact]
    public void SpiritVariantsAndTombTables()
    {
        foreach (var slot in new[]{EquipSlot.Helm, EquipSlot.Armor, EquipSlot.Pants})
        for(int level=1;level<=6;level++)
        {
            for(int variant=1;variant<=2+2*level;variant++)
                Assert.NotEmpty(new GearSpirit(level,variant).Modifiers(slot));
            Assert.Empty(new GearSpirit(level,3+2*level).Modifiers(slot));
            Assert.Equal(25*level,Assert.Single(new GearSpirit(level,1).Modifiers(EquipSlot.Helm)).Value);
            Assert.Equal(1500*level,Assert.Single(new GearSpirit(level,1).Modifiers(EquipSlot.Armor)).Value);
        }
        var rng = new Random(27);
        foreach (var (unit,min,max,token) in new[]{("n0BH",3,5,"dg_13e_"),("n0BI",3,6,"dg_13d_"),("n0BJ",2,4,"dg_13f_")})
        {
            var table = Db.DropTables[Db.Sandbox!.Units[unit].DropTableId];
            for(int players=1;players<=6;players++)
            {
                var roll = table.RollDetailed(0,rng,playerCount:players);
                int coins = Assert.Single(roll.Items,i=>i.ItemId=="dg_13c_tien_xu_co").Qty;
                Assert.InRange(coins,3*min+players,3*max+players);
                Assert.Equal(1,Assert.Single(roll.Items,i=>i.ItemId.StartsWith(token)).Qty);
            }
        }
    }

    [Fact]
    public void EventDescriptionsFollowTheRecipeAndUseIds()
    {
        var env = Env();
        string[] markers = ["Bút Mực","Lưu Bút","Sổ Tay Trống","50.000","10 Diều Giấy","3 điểm","5 điểm"];
        for (int i=0;i<markers.Length;i++)
            Assert.Contains(markers[i],Db.Items[env.ResolveItem(451+i)!].Description);
    }

    [Fact]
    public void TombScheduleUsesIndependentPeriodAndLifetime()
    {
        var rng = new Random(23);
        var schedule = new TombBossSchedule();
        var units = new HashSet<string>();
        for (int i=0;i<60;i++)
        {
            Assert.Null(schedule.Tick(956,rng));
            var spawn = schedule.Tick(1,rng);
            Assert.True(spawn.HasValue);
            var (unit,x,y) = spawn.Value;
            units.Add(unit);
            Assert.True(TombBossSchedule.InRegion(x/64d,-y/64d));
            Assert.False(schedule.Expiring(665.99));
            Assert.True(schedule.Expiring(666));
        }
        Assert.Equal(new[]{"n0BH","n0BI","n0BJ"},units.OrderBy(x=>x));
        Assert.True(TombBossSchedule.InRegion(-108,-34));
        Assert.True(TombBossSchedule.InRegion(26,-217));
        Assert.False(TombBossSchedule.InRegion(26.01,-217));
        Assert.False(TombBossSchedule.InRegion(0,-33.99));
    }

    [Fact]
    public void TombRewardsUsePersonalRollsAndRespectCap()
    {
        foreach (bool flag in new[]{false,true})
        {
            var env = Env();
            var rng = new Random(29);
            int books = 0, merit = 0;
            env.Inv.Silver = 0;
            for(int i=0;i<100;i++)
            {
                if (rng.NextDouble()*100 <= (flag ? 15 : 10)) merit += 100;
                if (rng.Next(101)<=15) books++;
                TombBossSchedule.Award(env,flag);
            }
            Assert.Equal(books,env.CountItem(451));
            Assert.Equal(merit,env.Prog.HiepNghia);
            Assert.Equal(20000,env.Prog.DanhVong);
            Assert.Equal(600,env.Inv.Gold);
            Assert.Equal(800,env.Prog.HoatBat);
            env.Prog.HiepNghia = 179999;
            for(int i=0;i<100;i++) TombBossSchedule.Award(env,flag);
            Assert.Equal(180000,env.Prog.HiepNghia);
        }
    }

    [Fact]
    public void CheckpointRangesAndLastKill()
    {
        var rng = new Random(43);
        var run = new DungeonInstance(Db.Dungeons["yen_tiec_long_mon"]);
        Assert.True(run.JumpToStage(6));
        var flame = Assert.Single(Db.Sandbox!.RollCheckpointRewards(run.Def.Id,7,rng));
        Assert.InRange(Db.Sandbox.Links.Single(x=>x.RuntimeId==flame).ItemId,497,501);
        run = new DungeonInstance(Db.Dungeons["quy_mon_hoi_lang"]);
        for(int stage=2;stage<=6;stage++)
        {
            Assert.True(run.JumpToStage(stage-1));
            int stones = Db.Sandbox.RollPersonalRewards(run,rng).Count(x=>x==EquipmentEnhanceLogic.StoneThienThachId);
            Assert.InRange(stones,2*stage,2*stage+6);
        }
        var pool = Db.DropTables["drop_lsb_boss_6"];
        var table = Db.DropTables["drop_tqc_boss_2"];
        int hits = 0;
        for(int i=0;i<200;i++)
        {
            Assert.Single(pool.RollDetailed(0,rng).Items,x=>x.ItemId.StartsWith("dg_d") && x.ItemId.Contains("manh_long_chau"));
            Assert.InRange(Db.DropTables["drop_ytlm_boss"].RollDetailed(0,rng).Silver,200,300);
            run = new DungeonInstance(Db.Dungeons["tu_quang_cac"]);
            Assert.True(run.JumpToStage(1));
            run.BeginCurrentStage(0,2);
            Assert.Empty(DungeonRewards.RollKill(run,Db.DropTables,table,true,false,rng,1).Items);
            run.RecordBossKilled();
            hits += DungeonRewards.RollKill(run,Db.DropTables,table,true,false,rng,1).Items.Count;
        }
        Assert.True(hits>0);
    }

    [Fact]
    public void CappedUsesPreserveInventory()
    {
        var env = Env();
        env.Hero.ChuyenSinh = 0;
        foreach (int id in new[] {135, 358, 199})
        {
            int max = id switch {135 => 0, 358 => 10, _ => 4};
            env.GiveItem(id, max+1);
            for (int i=0; i<max; i++) Assert.True(MapItemUse.Use(env,id,"").used);
            Assert.False(MapItemUse.Use(env,id,"").used);
            Assert.Equal(1,env.CountItem(id));
        }
        Assert.Equal(400,env.Hero.Potentials.UnspentPoints);
    }
}
