using VLKT.Core;
using Xunit;
using static VLKT.Core.QuyMonZone;

namespace VLKT.Core.Tests;

/// <summary>Quỷ Môn Hồi Lang theo zXW, hH5z7, gYv4 và các hẹn giờ của khu.</summary>
public class QuyMonZoneTests
{
    private static List<QuyMonEvent> Spawns(IEnumerable<QuyMonEvent> events) => events.Where(e => e.Kind == QuyMonEventKind.Spawn).ToList();
    private static void KillMany(QuyMonZone z, string unit, int n) { for (int i = 0; i < n; i++) z.OnKill(unit); }

    [Fact]
    public void Huyet_lien_needs_one_hundred_of_each_and_expiry_resets_the_count()
    {
        var z = new QuyMonZone();
        KillMany(z, OanLinh, 150);
        KillMany(z, DaoBinh, 99);
        var boss = Assert.Single(Spawns(z.OnKill(DaoBinh)));
        Assert.Equal((HuyetLien, 600d), (boss.UnitId, boss.LifetimeSeconds));
        Assert.Empty(Spawns(z.OnKill(DaoBinh)));      // đang có mặt thì không gọi thêm
        z.OnExpired(HuyetLien);
        Assert.Equal((0, 0), (z.OanLinhKills, z.DaoBinhKills));
        Assert.False(z.Lamps[0]);
        KillMany(z, OanLinh, 100);
        KillMany(z, DaoBinh, 99);
        Assert.Single(Spawns(z.OnKill(DaoBinh)));
        z.OnKill(HuyetLien);
        Assert.True(z.Lamps[0]);
    }

    [Fact]
    public void Eight_thi_quy_call_the_queen_and_a_timeout_breaks_the_chain()
    {
        var z = new QuyMonZone();
        Assert.Empty(z.Tick(1083.9));
        var first = Assert.Single(Spawns(z.Tick(0.1)));
        Assert.Equal((ThiQuy, 300d), (first.UnitId, first.LifetimeSeconds));
        for (int i = 1; i <= 7; i++) Assert.Equal(ThiQuy, Assert.Single(Spawns(z.OnKill(ThiQuy))).UnitId);
        var queen = Assert.Single(Spawns(z.OnKill(ThiQuy)));
        Assert.Equal((NuVuong, 0d), (queen.UnitId, queen.LifetimeSeconds));

        z.Tick(1084);
        z.OnExpired(ThiQuy);
        Assert.Empty(Spawns(z.OnKill(ThiQuy)));
        Assert.Equal(0, z.ThiQuyIndex);
    }

    [Fact]
    public void Van_cot_comes_ten_minutes_after_thi_hoang()
    {
        var z = new QuyMonZone();
        z.OnKill(ThiHoang);
        Assert.Empty(Spawns(z.Tick(599)));
        var e = Assert.Single(Spawns(z.Tick(1)));
        Assert.Equal((VanCot, 600d), (e.UnitId, e.LifetimeSeconds));
    }

    [Fact]
    public void Sat_luc_needs_three_hundred_and_only_one_at_a_time()
    {
        var z = new QuyMonZone();
        var p = new ProgressionState { SatLucChiKhi = 599 };
        Assert.Null(z.SummonSatLuc(p));
        p.SatLucChiKhi = 600;
        Assert.Equal((SatLuc, 600d), (z.SummonSatLuc(p)!.Value.UnitId, SatLucRules.BossLifetimeSeconds));
        Assert.Equal(0, p.SatLucChiKhi);
        p.SatLucChiKhi = 600;
        Assert.Null(z.SummonSatLuc(p));
        Assert.Equal(600, p.SatLucChiKhi);            // đang có mặt thì không trừ
        z.OnExpired(SatLuc);
        Assert.NotNull(z.SummonSatLuc(p));
    }

    [Fact]
    public void Lamps_light_in_any_order_then_la_thien_then_xi_vuu()
    {
        var z = new QuyMonZone();
        foreach (var unit in new[] { VanCot, SatLuc, HuyetLien }) z.OnKill(unit);
        Assert.Empty(Spawns(z.Tick(300)));
        z.OnKill(NuVuong);
        Assert.Empty(Spawns(z.Tick(299)));
        var laThien = Assert.Single(Spawns(z.Tick(1)));
        Assert.Equal((LaThien, 900d), (laThien.UnitId, laThien.LifetimeSeconds));
        z.OnKill(NuVuong);                            // chỉ gọi một lần
        z.OnKill(LaThien);
        Assert.Empty(Spawns(z.Tick(299)));
        var xiVuu = Assert.Single(Spawns(z.Tick(1)));
        Assert.Equal((XiVuu, 0d), (xiVuu.UnitId, xiVuu.LifetimeSeconds));
        z.OnKill(XiVuu);
        Assert.All(z.Lamps, Assert.False);            // hết lượt thì chơi lại được
    }

    [Fact]
    public void Every_boss_stands_inside_the_zone_and_maps_to_its_reward_stage()
    {
        string[] order = { HuyetLien, NuVuong, SatLuc, VanCot, LaThien, XiVuu };
        var def = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir).Dungeons["quy_mon_hoi_lang"];
        Assert.True(def.OpenZone);
        for (int i = 0; i < order.Length; i++)
        {
            Assert.Equal(i + 1, StageOf(order[i]));
            Assert.Equal(order[i], def.Stages[i].BossUnitId);
            var (x, z) = BossPosition(order[i])!.Value;
            Assert.True(Contains(x, z));
        }
        Assert.True(Contains(def.EntryX, def.EntryZ));
        Assert.Equal(0, StageOf(ThiQuy));
    }
}