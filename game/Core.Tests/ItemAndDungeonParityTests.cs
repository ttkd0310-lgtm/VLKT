using Xunit;

namespace VLKT.Core.Tests;

public class ItemAndDungeonParityTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Fact]
    public void CatalogAppliesEquipmentAndResolvesConsumables()
    {
        var links = Db.Sandbox!.Links.ToDictionary(l => l.RuntimeId!, l => l.ItemId);
        var rows = new List<string> { "id,jass,category,slot,rank,set,modifiers" };
        foreach (var item in Db.Items.Values)
        {
            var hero = new CombatEntity { Level = 100, ChuyenSinh = 12 };
            int index = links.GetValueOrDefault(item.Id);
            string kind = "other";
            if (item.Slot != EquipSlot.None)
            {
                var inv = new Inventory();
                inv.AddItem(item.Id);
                Assert.True(inv.TryEquip(inv.Bag.Single().InstanceId, hero, Db.Items, out string error), item.Id + error);
                var mods = inv.CollectEquipmentModifiers(Db.Items, Db.Sets, hero);
                Assert.All(mods, m => Assert.True(double.IsFinite(m.Value), item.Id));
                hero.ExternalModifiers.AddRange(mods);
                var stats = hero.GetEffectiveStats();
                Assert.True(double.IsFinite(stats.MaxHp) && double.IsFinite(stats.MaxMp), item.Id);
                Assert.True(mods.Count > 0, item.Id);
                kind = "equipment";
            }
            else if (ElixirRules.Kind(index) is { } rule)
            {
                Assert.True(item.IsConsumable);
                Assert.True(ElixirRules.Use(hero.Buffs, index, item.Name).used);
                Assert.False(ElixirRules.Use(hero.Buffs, index, item.Name).used);
                var buff = Assert.Single(hero.Buffs.ActiveBuffs).Def;
                Assert.Equal(rule.fg is 5 or 10 ? 180 : 300, buff.Duration);
                Assert.NotEmpty(buff.Modifiers);
                kind = "elixir";
            }
            else if (index == 416) kind = "shield";
            else if (MapSummon.KindFor(index) > 0) kind = "summon";
            else if (MapItemUse.Handles(index)) kind = "map_use";
            else if (index is >= 182 and <= 189) kind = "tool";
            else if (index == 193) kind = "manual_level";
            else if (item.Potion != null) kind = "potion";
            else if (item.IsGem) kind = "gem";
            else if (TownScroll.FromIndex(index) != null) kind = "scroll";
            else if (item.IsConsumable)
            {
                Assert.True(item.ExpandKhiHaiAmount > 0 || item.GrantKinhMachPoints > 0 ||
                    item.GrantChanKhi > 0 || item.RestoreHp > 0 || item.RestoreMp > 0, item.Id);
                kind = "consumable";
            }
            rows.Add($"{item.Id},{index},{kind},{item.Slot},{item.Rank?.Grade},{item.SetId},{item.BaseModifiers.Count}");
        }
        Assert.Equal(501, links.Count);
        if (Environment.GetEnvironmentVariable("VLKT_ITEM_AUDIT") == "1")
            File.WriteAllLines(Path.Combine(TestPaths.RepoRoot, "plans/reports/item-261221-1313-catalog.csv"), rows);
    }

    [Fact]
    public void TuChanRequiresManualAndStopsAtOneHundred()
    {
        var inv = new Inventory();
        var p = new ProgressionState();
        string id = Db.Sandbox!.Links.Single(l => l.ItemId == 193).RuntimeId!;
        Assert.Equal(EquipSlot.None, Db.Items[id].Slot);
        inv.AddItem(id, 2);
        Assert.False(YeuQuyetRules.UseTuChan(p, inv, id, out _));
        Assert.Equal(2, inv.CountOf(id));
        p.MatTichTier = 1;
        p.MatTichLevel = 99;
        Assert.True(YeuQuyetRules.UseTuChan(p, inv, id, out _));
        Assert.Equal(100, p.MatTichLevel);
        Assert.Equal(30, CombatPowerCalculator.Calculate(new CombatStats(), p) - CombatPowerCalculator.Calculate(new CombatStats(), 0));
        Assert.False(YeuQuyetRules.UseTuChan(p, inv, id, out _));
        Assert.Equal(1, inv.CountOf(id));
    }

    [Fact]
    public void ShopUpgradesOwnedYeuQuyetWithoutCreatingEquipment()
    {
        string piece = Db.Sandbox!.Links.Single(l => l.ItemId == 220).RuntimeId!;
        Assert.Equal(EquipSlot.None, Db.Items[piece].Slot);
        for (int i = 1; i <= 12; i++)
        {
            var p = new ProgressionState { MatTichTier = 2, MatTichLevel = 100 };
            var inv = new Inventory { Gold = 5 * (i + 1), Silver = 0 };
            int pieces = (i + 2) / 2;   // (i + 1) / 2 làm tròn lên
            inv.AddItem(piece, pieces);
            var slot = Db.NpcCatalog.GetShopSlot(377 + i)!;
            Assert.False(NpcShopLogic.TryPurchaseOrCraft(slot, new(), inv, p, Db, 1, out _));
            Assert.Equal(pieces, inv.CountOf(piece));
            Assert.Equal(("craft_upgrade", piece), (slot.ActionKind, slot.ReqMaterials[0].ItemId));   // không phải lệnh chuyển sinh
            Assert.Equal((5 * (i + 1), pieces), (slot.PriceGold, slot.ReqMaterials[0].Qty));   // giá hiển thị khớp giá trừ
            p.Repeatable.YeuQuyet.Add(i);
            Assert.True(NpcShopLogic.TryPurchaseOrCraft(slot, new(), inv, p, Db, 1, out var error), error);
            Assert.True(YeuQuyetRules.IsCaoCap(p, i));
            Assert.Empty(inv.Bag);
            Assert.Equal(0, inv.Gold);
        }
    }

    [Fact]
    public void ThietTuyenLapAppliesTheDisplayedStats()
    {
        Assert.Equal("Nội lực tối đa +8%", StatLabels.Line(new("equip", StatKey.MaxMpPct, 0.08, true)));
        var inv = new Inventory();
        var hero = new CombatEntity { Level = 80, BaseStats = new CombatStats { MaxHp = 10000, MaxMp = 10000 } };
        var before = hero.GetEffectiveStats();
        inv.AddItem("eq_10cd_thiet_tuyen_lap");
        Assert.True(inv.TryEquip(inv.Bag.Single().InstanceId, hero, Db.Items, out var err), err);
        hero.ExternalModifiers.AddRange(inv.CollectEquipmentModifiers(Db.Items));
        var after = hero.GetEffectiveStats();
        Assert.Equal(before.NgoaiPhong + 17, after.NgoaiPhong);
        Assert.Equal(before.NoiPhong + 17, after.NoiPhong);
        Assert.Equal(before.MaxHp + 5200, after.MaxHp);
        Assert.Equal(before.MaxMp * 1.17, after.MaxMp, 6);
        Assert.Equal(before.TiLePhatDongPhuPct + .08, after.TiLePhatDongPhuPct, 6);
    }

    [Fact]
    public void EveryZpaItemEquipsAndEnhancesOnlyBaseStats()
    {
        var owner = new CombatEntity { Level = 100, ChuyenSinh = 12 };
        var gear = Db.Items.Values.Where(i => i.Rank != null).ToList();
        Assert.True(gear.Count >= 2201 + 43);
        foreach (var item in gear)
        {
            var inv = new Inventory();
            inv.AddItem(item.Id, 1, false);
            var inst = inv.Bag.Single();
            Assert.True(inv.TryEquip(inst.InstanceId, owner, Db.Items, out var error), item.Id + error);
            Assert.NotEmpty(item.BaseModifiers);
            foreach (int plus in new[] { 0, 7, 15 })
            {
                inst.EnhanceLevel = plus;
                var mods = inv.CollectEquipmentModifiers(Db.Items);
                Assert.Equal(item.BaseModifiers.Count, mods.Count);
                for (int i = 0; i < mods.Count; i++)
                {
                    var m = item.BaseModifiers[i];
                    double expected = m.Source switch
                    {
                        "weapon-base" => m.Value + m.Value * plus / 10,
                        "armor-base" => m.Value + 2 * plus,
                        _ => m.Value
                    };
                    Assert.Equal(m.Stat, mods[i].Stat);
                    Assert.Equal(expected, mods[i].Value, 6);
                    Assert.DoesNotContain("(%)", StatLabels.Line(mods[i]));
                }
            }
        }
    }

    [Fact]
    public void MountUsesFlatSpeedAndCavalryLevel()
    {
        var inv = new Inventory();
        var hero = new CombatEntity { Level = 20 };
        inv.AddItem(Db.NpcCatalog.GetShopSlot(39)!.OutputItemId);
        string id = inv.Bag.Single().InstanceId;
        Assert.False(inv.TryEquip(id, hero, Db.Items, out _));
        hero.SectId = "duong_gia";
        hero.Branch = "thuong_ky";
        Assert.True(inv.TryEquip(id, hero, Db.Items, out _));
        var speed = Assert.Single(inv.CollectEquipmentModifiers(Db.Items, owner: hero));
        Assert.Equal(100, speed.Value);
        Assert.False(speed.IsPercent);
        Assert.Equal(200, inv.CollectEquipmentModifiers(Db.Items).Single().Value);
    }

    [Fact]
    public void AllPotionsConsumeOneAndApplyTenTicks()
    {
        foreach (var rule in Db.Sandbox!.Potions)
        {
            var inv = new Inventory();
            inv.AddItem(rule.Id, 2);
            var hero = new CombatEntity { Level = 100, ChuyenSinh = 12, CurrentHp = 1, CurrentMp = 1,
                BaseStats = new CombatStats { MaxHp = 1e9, MaxMp = 1e9 } };
            hero.Potions.Use(hero, inv, inv.Bag.Single(), rule);
            hero.Potions.Use(hero, inv, inv.Bag.Single(), rule);
            Assert.Equal(1, inv.CountOf(rule.Id));
            hero.Tick(10);
            Assert.Equal(1 + 10d * rule.Amount, rule.Hp ? hero.CurrentHp : hero.CurrentMp);
        }
        Assert.False(Db.Items["mat_tien_lo"].IsConsumable);
        Assert.Equal(8, TownScroll.Duration);
        Assert.Equal(-339.25, TownScroll.FromIndex(476)!.X);
        Assert.Equal(323.25, TownScroll.FromIndex(477)!.X);
        Assert.Equal(-69.75, TownScroll.FromIndex(478)!.Z);
    }

    [Fact]
    public void FinalTangKiemBossAlwaysDropsWeaponAndPigAndAtMostOneHighTierPiece()
    {
        var boss = Db.DropTables["drop_tk_boss_6"];
        var rng = new Random(19);
        foreach (int cs in new[] { 0, 1, 2, 4, 8, 10 })
        for (int i = 0; i < 500; i++)
        {
            var ids = boss.RollDetailed(200, rng, 1.5, effectiveCs: cs).Items.Select(x => x.ItemId).ToList();
            Assert.Contains("dg_ba_lon_cap_nach", ids);
            Assert.Equal(cs >= 1, ids.Contains("dg_81_tay_tam_thach_cap_3"));
            Assert.Equal(cs >= 4, ids.Contains("dg_84_tay_tam_thach_cap_6"));
            Assert.Single(ids, id => id.StartsWith("eq_10") || id == "map_equip_4321");
            int high = ids.Count(id => id.StartsWith("orig_"));
            Assert.InRange(high, cs >= 8 ? 1 : 0, cs < 2 ? 0 : 1);
        }
        foreach (int index in new[] { 5, 6, 7 })
        {
            var pool = Db.DropTables[$"drop_tk_boss_{index}"].Entries.Single(e => e.PoolItemIds?.Count == 16).PoolItemIds!;
            Assert.Equal(16, pool.Distinct().Count());
            Assert.Contains("map_equip_4321", pool);
        }
    }

    [Fact]
    public void DungeonPoolWeightsAndQuantitiesFollowMap()
    {
        foreach (var e in Db.DropTables.Values.SelectMany(t => t.Entries))
        {
            if (e.OtherwiseItemId != null) Assert.True(Db.Items.ContainsKey(e.OtherwiseItemId));
            if (e.PoolWeights == null) continue;
            Assert.Equal(e.PoolItemIds!.Count, e.PoolWeights.Length);
            Assert.All(e.PoolWeights, w => Assert.True(w > 0));
        }
        var rng = new Random(3);
        foreach (int i in new[] { 6, 7 })
        {
            var high = Db.DropTables[$"drop_tk_boss_{i}"].Entries.Single(e => e.PoolWeights != null);
            Assert.Equal(new[] { 3, 3, 3, 1, 1, 1 }, high.PoolWeights);
        }
        for (int n = 0; n < 200; n++)
        {
            var chest = Db.DropTables["drop_tk_chest"].RollDetailed(0, rng, effectiveCs: 4);
            Assert.InRange(chest.Silver, 3900, 5900);
            var tmt = Db.DropTables["drop_tmt_boss_5"].RollDetailed(0, rng, effectiveCs: 5, playerCount: 3);
            Assert.Equal(2, tmt.Items.Count(x => x.ItemId.StartsWith("dg_a7_") || x.ItemId.StartsWith("dg_a8_")));
            Assert.InRange(tmt.Items.Single(x => x.ItemId == "dg_132_loi_ho_tinh_phach").Qty, 17, 26);
            var tl = Db.DropTables["drop_tl_boss_1"].RollDetailed(0, rng, playerCount: 4);
            Assert.InRange(tl.Items.Single().Qty, 16, 25);
            var tv = Db.DropTables["drop_tvtc_boss_6"].RollDetailed(0, rng, effectiveCs: 10);
            Assert.InRange(tv.Items.Count(x => x.ItemId.Contains("tan_quyen")), 0, 1);
        }
    }
}
