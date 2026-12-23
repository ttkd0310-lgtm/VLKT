using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class NpcServiceRewardsTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private sealed class FixedNext : Random
    {
        private readonly int _v;
        public int Max;
        public FixedNext(int v) => _v = v;
        public override int Next(int minValue, int maxValue) { Max = maxValue; return _v; }
    }

    private static RepeatableQuestEnv Env(Random? rng = null, long gold = 0) => new()
    {
        Prog = new ProgressionState(),
        Inv = new Inventory { Silver = 0, Gold = gold },
        Hero = new CombatEntity { Id = "h", Name = "Hiệp Khách", IsPlayer = true, Level = 100, ChuyenSinh = 1 },
        Rng = rng ?? new FixedNext(1),
        ResolveItem = i => $"it{i}",
    };

    private static int Count(Inventory inv, string id) => inv.Bag.Where(i => i.ItemId == id).Sum(i => i.Quantity);
    private static long Bac(Inventory inv) => inv.Gold * 1000 + inv.Silver;

    // option, trang bị đầu vào, đầu ra, vàng, tử quang, tinh thạch, vân mẫu/đàn mộc, vật phẩm
    public static TheoryData<int, int, int, int, int, int, int, string> Recipes => new()
    {
        { 54, 5431, 6331, 600, 100_000, 25, 0, "169x1 179x1" },
        { 80, 6301, 7101, 800, 100_000, 35, 0, "169x1 307x1 308x1" },
        { 122, 6331, 7831, 1200, 150_000, 40, 0, "169x1 409x1 308x2" },
        { 83, 6218, 7518, 1000, 0, 35, 30, "169x1 311x1 312x2" },
        { 119, 4901, 8101, 500, 0, 10, 5, "169x1 410x1" },
        { 120, 8118, 8218, 1500, 0, 40, 30, "169x1 411x1 312x3" },
        { 125, 7203, 8403, 2000, 0, 50, 0, "169x1 414x1 316x1000" },
        { 126, 7204, 8404, 2000, 0, 50, 0, "169x1 415x1 316x1000" },
    };

    [Theory, MemberData(nameof(Recipes))]
    public void Upgrade_consumes_the_original_cost_and_keeps_enhance_and_gems(
        int option, int from, int to, int gold, int tuQuang, int stone, int oreWood, string mats)
    {
        var env = Env(gold: gold);
        env.Prog.TuQuangPoints = tuQuang;
        env.Inv.AddItem(EquipmentEnhanceLogic.StoneTinhThachId, stone, true);
        env.Prog.CraftResources["Eitn:10"] = oreWood;
        env.Prog.CraftResources["KW7k:10"] = oreWood;
        foreach (var m in mats.Split(' ').Select(x => x.Split('x'))) env.Inv.AddItem($"it{m[0]}", int.Parse(m[1]), true);
        env.Inv.Bag.Add(new ItemInstance { ItemId = $"map_equip_{from}", EnhanceLevel = 11, SocketedGems = { "a", "b" } });

        var r = EventNpcRules.UpgradeGear(env, EventNpcRules.GearUpgradeFor(option)!, Db.Items.ContainsKey, Db.GearCodeOf);

        Assert.True(r.Ok, r.Message);
        var left = Assert.Single(env.Inv.Bag);   // mọi nguyên liệu bị trừ đúng hết
        Assert.Equal($"map_equip_{to}", left.ItemId);
        Assert.Equal(11, left.EnhanceLevel);
        Assert.Equal(new[] { "a", "b" }, left.SocketedGems);
        Assert.Equal(0, Bac(env.Inv));
        Assert.Equal(0, env.Prog.TuQuangPoints);
        Assert.Equal(0, env.Prog.CraftResources["Eitn:10"]);
        Assert.Equal(0, env.Prog.CraftResources["KW7k:10"]);
    }

    [Fact]
    public void Upgrade_takes_nothing_when_one_material_is_short()
    {
        var env = Env(gold: 500);
        env.Inv.AddItem(EquipmentEnhanceLogic.StoneTinhThachId, 10, true);
        env.Prog.CraftResources["Eitn:10"] = 5;
        env.Prog.CraftResources["KW7k:10"] = 4;
        env.Inv.AddItem("it169", 1, true);
        env.Inv.AddItem("it410", 1, true);
        env.Inv.Bag.Add(new ItemInstance { ItemId = "map_equip_4901" });
        Assert.False(EventNpcRules.UpgradeGear(env, EventNpcRules.SatTinh, _ => true).Ok);
        Assert.Equal(500_000, Bac(env.Inv));
        Assert.Equal(5, env.Prog.CraftResources["Eitn:10"]);
        Assert.Equal(1, Count(env.Inv, "it410"));
        Assert.Equal(1, Count(env.Inv, "map_equip_4901"));
    }

    [Fact]
    public void Every_upgrade_input_and_output_exists_and_shop_copies_are_accepted()
    {
        foreach (int option in new[] { 54, 80, 122, 83, 119, 120, 125, 126 })
        {
            var r = EventNpcRules.GearUpgradeFor(option)!;
            for (int c = r.FromFirst; c <= r.FromLast; c++)
            {
                var input = Db.Items.GetValueOrDefault($"map_equip_{c}");
                var output = Db.Items.GetValueOrDefault($"map_equip_{r.ToBase + c - r.FromBase}");
                Assert.True(input != null && output != null, $"{option}:{c}");
                Assert.Equal(input!.Slot, output!.Slot);
                Assert.True(output.MaxSockets >= input.MaxSockets);
            }
        }
        // Mua ở cửa hàng thì món đồ mang mã của ô bán hàng, không phải map_equip_<mã>.
        Assert.Equal(5401, Db.GearCodeOf(Db.NpcCatalog.GetShopSlot(336)!.OutputItemId));
        Assert.Equal(6201, Db.GearCodeOf(Db.NpcCatalog.GetShopSlot(308)!.OutputItemId));
        Assert.Equal(6218, Db.GearCodeOf(Db.NpcCatalog.GetShopSlot(734)!.OutputItemId));
        for (int i = 0; i < 6; i++) Assert.Equal(7201 + i, Db.GearCodeOf(Db.NpcCatalog.GetShopSlot(460 + i)!.OutputItemId));
        Assert.Null(Db.GearCodeOf("mat_thien_thach"));
    }

    [Fact]
    public void Dang_vu_goes_to_duong_gia_from_level_20_once()
    {
        var env = Env();
        env.Hero.ChuyenSinh = 0;
        env.Hero.Level = 19;
        Assert.False(NpcServiceRewards.ClaimDangVu(env, 3, "m").Ok);
        env.Hero.Level = 20;
        Assert.False(NpcServiceRewards.ClaimDangVu(env, 5, "m").Ok);
        Assert.True(NpcServiceRewards.ClaimDangVu(env, 4, "m").Ok);
        Assert.False(NpcServiceRewards.ClaimDangVu(env, 4, "m").Ok);
        Assert.Equal(1, Count(env.Inv, "m"));
        Assert.Contains("Đằng Vụ", Db.Items[Db.NpcCatalog.GetShopSlot(NpcServiceRewards.DangVuShopSlot)!.OutputItemId].Name);
    }

    [Theory]
    [InlineData(2, 5000, 0)]
    [InlineData(3, 0, 1000)]
    public void Quan_cong_bai_pays_one_of_three_rewards(int roll, long bac, int congTrang)
    {
        var env = Env(new FixedNext(roll));
        Assert.False(NpcServiceRewards.ExchangeQuanCongBai(env).Ok);
        env.Inv.AddItem("it161", 2, true);
        Assert.True(NpcServiceRewards.ExchangeQuanCongBai(env).Ok);
        Assert.Equal(1, Count(env.Inv, "it161"));
        Assert.Equal(bac, Bac(env.Inv));
        Assert.Equal(congTrang, env.Prog.CongTrang);
        Assert.Equal(1, env.Prog.QuanCong);
    }

    [Fact]
    public void Quan_cong_bai_stops_rolling_cong_trang_at_the_cap()
    {
        var rng = new FixedNext(2);
        var env = Env(rng);
        env.Inv.AddItem("it161", 2, true);
        NpcServiceRewards.ExchangeQuanCongBai(env);
        Assert.Equal(4, rng.Max);
        env.Prog.CongTrang = 450_000;
        NpcServiceRewards.ExchangeQuanCongBai(env);
        Assert.Equal(3, rng.Max);
    }

    [Fact]
    public void Guild_welfare_pays_one_tier_per_click_up_to_the_guild_level()
    {
        var env = Env();
        env.Prog.GuildLevel = 10;
        Assert.False(NpcServiceRewards.ClaimGuildWelfare(env).Ok);   // chưa có bang
        env.Prog.GuildName = "Bang";
        env.Prog.GuildLevel = 2;
        Assert.True(NpcServiceRewards.ClaimGuildWelfare(env).Ok);
        Assert.False(NpcServiceRewards.ClaimGuildWelfare(env).Ok);
        Assert.Equal(20_000, Bac(env.Inv));
        Assert.Equal(20, Count(env.Inv, EquipmentEnhanceLogic.StoneManhId));
        Assert.Equal(10_000, env.Prog.GuildFund);
        env.Prog.GuildLevel = 10;
        for (int i = 0; i < 8; i++) Assert.True(NpcServiceRewards.ClaimGuildWelfare(env).Ok);
        Assert.False(NpcServiceRewards.ClaimGuildWelfare(env).Ok);
        Assert.Equal(540_000, Bac(env.Inv));                    // 20+30+…+100 vàng
        Assert.Equal(50, Count(env.Inv, EquipmentEnhanceLogic.StoneManhId));
        Assert.Equal(70, Count(env.Inv, EquipmentEnhanceLogic.StoneThienThachId));
        Assert.Equal(70, Count(env.Inv, EquipmentEnhanceLogic.StoneTinhThachId));
        Assert.Equal(300_000, env.Prog.GuildFund);
    }

    [Fact]
    public void Tinh_khac_sells_the_branch_weapon_for_900_gold()
    {
        string? Name(string id) => Db.Items.GetValueOrDefault(id)?.Name;
        int[] expected = { 7301, 7303, 7304, 7305, 7306, 7308, 7307, 7309, 7310, 7302, 7311, 7312, 7313, 7314, 7307, 7315, 7316, 7317, 7314 };
        for (int b2 = 1; b2 <= 19; b2++)
        {
            var env = Env(gold: 900);
            Assert.True(NpcServiceRewards.BuyTinhKhac(env, b2, Name).Ok);
            Assert.Equal($"map_equip_{expected[b2 - 1]}", Assert.Single(env.Inv.Bag).ItemId);
            Assert.Equal(0, Bac(env.Inv));
            Assert.False(NpcServiceRewards.BuyTinhKhac(env, b2, Name).Ok);
        }
        Assert.False(NpcServiceRewards.BuyTinhKhac(Env(gold: 900), 0, Name).Ok);
    }

    [Fact]
    public void Yeu_thap_pays_each_cleared_floor_in_order()
    {
        var env = Env();
        Assert.False(NpcServiceRewards.ClaimYeuThap(env, _ => false).Ok);
        NpcServiceRewards.RecordYeuThapFloor(env.Prog, 9);
        NpcServiceRewards.RecordYeuThapFloor(env.Prog, 1);
        Assert.True(NpcServiceRewards.ClaimYeuThap(env, _ => false).Ok);
        Assert.Equal((6_000L, 50, 12_000L), (Bac(env.Inv), env.Prog.DanhVong, env.Prog.ChanKhi));
        Assert.Equal(1, Count(env.Inv, "it396"));
        Assert.Equal(1, Count(env.Inv, "it442"));
        Assert.True(NpcServiceRewards.ClaimYeuThap(env, id => id == "it450").Ok);
        Assert.Equal((36_000L, 500, 56_000L), (Bac(env.Inv), env.Prog.DanhVong, env.Prog.ChanKhi));
        Assert.Equal(1, Count(env.Inv, "it398"));
        Assert.Equal(0, Count(env.Inv, "it450"));   // đã dùng Thánh Kinh tầng 9
        Assert.False(NpcServiceRewards.ClaimYeuThap(env, _ => false).Ok);
    }
}
