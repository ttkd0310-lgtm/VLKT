using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Số kỳ vọng tính tay từ z8h, z8T, zKK, zXa của war3map.readable.j.</summary>
public class DungeonMobStatsTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
    private static MobCatalogEntry Unit(string id) => Db.Sandbox!.Units[id];

    private static CombatStats Mob(string dungeon, int stage, int cs, string unit, bool stationary = false)
        => DungeonMobStats.BuildMob(Unit(unit), Db.Dungeons[dungeon], Db.Dungeons[dungeon].Stages[stage - 1], cs, stationary, ElementType.VoHe);

    [Fact]
    public void Boss_KeepsBaseCombatStats_AndAddsTierDelta()
    {
        var liYen = Unit("n06G");
        var plain = DungeonMobStats.BuildBoss(liYen, liYen.ChuyenSinh, ElementType.VoHe);
        Assert.Equal(liYen.MaxHp, plain.MaxHp);
        Assert.Equal(640, plain.ChinhXac);
        Assert.Equal(910, plain.NeTranh);
        Assert.Equal(235, plain.BaoKich);
        Assert.Equal(1.25, plain.StBaoKichPct, 6);
        Assert.Equal(215, plain.PhongThuBaoKich);
        Assert.Equal(0.37, plain.GiamStBaoKichPct, 6);

        // CS1 → CS5: máu +(100−7)·10^6, giáp +(280−70), công +(60−6)·1000.
        Assert.Equal(1, liYen.ChuyenSinh);
        var cs5 = DungeonMobStats.BuildBoss(liYen, 5, ElementType.VoHe);
        Assert.Equal(liYen.MaxHp + 93_000_000, cs5.MaxHp);
        Assert.Equal(liYen.NgoaiPhong + 210, cs5.NgoaiPhong);
        Assert.Equal(liYen.Attack + 54_000, cs5.NgoaiCong + cs5.NoiKich - (liYen.IsInternalAttack ? 10 : 0));
        Assert.Equal(640 + 800, cs5.ChinhXac);
        Assert.Equal(910 + 800, cs5.NeTranh);
        Assert.Equal(0.25, cs5.PhaDichPct, 6);
        Assert.Equal(0.30, cs5.VoCuPct, 6);
    }

    [Fact]
    public void Mob_RaisedFromDungeonBaseTier()
    {
        // Lương Sơn z8h(5, 8): Δ = 3; máu ×1,3 + 0,1·(270−100)·10^6; giáp ×1,3 + 0,15·(450−280); công ×1,3 + 0,2·(136−60)·1000.
        var u = Unit("n07V");
        var s = Mob("luong_son_bac", 1, 8, "n07V");
        Assert.Equal(Math.Floor(u.MaxHp * 1.3 + 17_000_000), s.MaxHp);
        Assert.Equal(u.NgoaiPhong * 1.3 + 25.5, s.NgoaiPhong, 6);
        Assert.Equal(s.NgoaiPhong, s.NoiPhong, 6);
        Assert.Equal(Math.Floor(u.Attack * 1.3 + 15_200), Math.Max(s.NgoaiCong, s.NoiKich));
        Assert.Equal(u.RawLevel * 6 + 1440, s.NeTranh);

        // Bằng bậc gốc: giữ nguyên chỉ số unit.
        Assert.Equal(u.MaxHp, Mob("luong_son_bac", 1, 5, "n07V").MaxHp);
    }

    [Theory]
    [InlineData("quy_mon_hoi_lang", "n0BM", 5)]
    [InlineData("tan_lang", "n0BK", 6)]
    public void Mob_InFixedTierDungeons_IgnoresPartyCs(string dungeon, string unit, int tier)
    {
        var s = Mob(dungeon, dungeon == "tan_lang" ? 2 : 1, 12, unit);
        Assert.Equal(Unit(unit).MaxHp, s.MaxHp);
        Assert.Equal(Unit(unit).RawLevel * 6 + 180 * tier, s.ChinhXac);
    }

    [Fact]
    public void SatThuDuong_UsesAbsoluteStageStats()
    {
        var first = Mob("sat_thu_duong", 1, 2, "n06X");
        Assert.Equal(1_000_000, first.MaxHp);
        Assert.Equal(80, first.NgoaiPhong);   // 20 + 60
        Assert.Equal(5_000, first.NgoaiCong);

        var last = Mob("sat_thu_duong", 18, 2, "n06Z");
        Assert.Equal(4_400_000, last.MaxHp);
        Assert.Equal(335, last.NgoaiPhong);   // 20 + 60 + 15·17
        Assert.Equal(14_000, last.NgoaiCong);
    }

    [Fact]
    public void ThaiHu_StageGrowth_ArmorSplit_AndInternalAttackQuirk()
    {
        // Ải 3, CS0: máu và giáp ×2, công ×1,7. n069 đứng thứ 2 nên nội phòng ×0,8.
        var sword = Mob("thai_hu", 3, 0, "n069");
        Assert.Equal(2_600_000, sword.MaxHp);
        Assert.Equal(80, sword.NgoaiPhong, 6);
        Assert.Equal(64, sword.NoiPhong, 6);

        // Quái nội công từ CS1: EF bị ghi lại bằng 10·1,1 + 0,2·6000 = 1211, không theo công gốc.
        Assert.Equal(Unit("n068").Attack, Mob("thai_hu", 1, 0, "n068").NoiKich);
        Assert.Equal(1_211, Mob("thai_hu", 1, 1, "n068").NoiKich);

        var corpse = Mob("thai_hu", 15, 8, "n0EE");
        Assert.Equal(6_000 + 90 * 6 + 1_440, corpse.NeTranh);
        Assert.Equal(2_000 + 90 + 200, corpse.PhongThuBaoKich);
        Assert.Equal(corpse.NgoaiPhong, corpse.NoiPhong, 6);
        Assert.Equal(0.3, Mob("thai_hu", 14, 8, "n0ED").KhangDocPct, 6);
    }

    [Fact]
    public void Objects_UseRealArmor_AndCauldronIsOneTierLower()
    {
        Assert.Equal(200, Unit("n07A").NgoaiPhong);
        Assert.Equal(100, Unit("n05Z").NgoaiPhong);
        // Cổ Đỉnh z8h(0, CS − 1) ở CS7 → bậc 6: máu ×1,6 + 14·10^6.
        var pot = Mob("nhat_pham_duong", 1, 7, "n0DL", stationary: true);
        Assert.Equal(30_000_000, pot.MaxHp);
        Assert.Equal(0, pot.NgoaiCong);
        Assert.Equal(6, DungeonMobStats.MobTier(Db.Dungeons["nhat_pham_duong"], Db.Dungeons["nhat_pham_duong"].Stages[0], 7, "n0DL"));
    }

    [Fact]
    public void FixedBossTiers_FollowTheOriginalCalls()
    {
        var tower = Db.Dungeons["cuu_tang_yeu_thap"];
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10 }, tower.Stages.Select(s => s.BossChuyenSinh!.Value));
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7, 8 }, Db.Dungeons["yen_tiec_long_mon"].Stages.Select(s => s.MobChuyenSinh!.Value));
        var stage = Db.Dungeons["quy_mon_hoi_lang"].Stages[0];
        Assert.Equal(Unit(stage.BossUnitId).ChuyenSinh, DungeonMobStats.BossTier(Unit(stage.BossUnitId), stage, 12));
    }

    [Theory]
    [InlineData(8, 5, 2, 6)]
    [InlineData(6, 5, 2, 6)]   // hụt sàn, 2 < 5: giữ nguyên
    [InlineData(3, 2, 2, 2)]   // hụt sàn nhưng 2 còn đạt sàn 2
    [InlineData(5, 5, 1, 5)]
    [InlineData(3, 0, 2, 1)]
    [InlineData(1, 0, 2, 1)]
    [InlineData(1, 0, 1, 0)]
    public void ReducedCs_FollowsTheOriginalFloorRule(int party, int required, int reduction, int expected)
        => Assert.Equal(expected, DungeonRewards.ReducedCs(party, required, reduction));
}
