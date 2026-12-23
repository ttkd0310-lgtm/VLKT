using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Thời gian, thưởng và luật thua của từng ải; số lấy từ JASS (zX5, z1T, zXr, nWgfc, siljv, vsz5).</summary>
public class DungeonStageTimingTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
    private static DungeonStageDef Stage(string id, int n) => Db.Dungeons[id].Stages[n - 1];

    private sealed class FixedRandom(double value) : Random { public override double NextDouble() => value; }

    private static RepeatableQuestEnv Env(double roll) => new()
    {
        Prog = new ProgressionState(), Inv = new Inventory { Silver = 0, Gold = 0 },
        Hero = new CombatEntity { Id = "h", IsPlayer = true, Level = 90, ChuyenSinh = 2 },
        Rng = new FixedRandom(roll), ResolveItem = i => $"it{i}",
    };

    [Theory]
    [InlineData("tang_kiem", 1, 2, "danh_vong", 160)]        // (80+20)·(1+0,3·2)
    [InlineData("tang_kiem", 1, 2, "bac", 2400)]             // 1500·1,6
    [InlineData("thu_vien_thach_co", 1, 4, "bac", 0)]        // bạc chỉ có từ CS5
    [InlineData("thu_vien_thach_co", 1, 5, "bac", 5000)]
    [InlineData("tu_quang_cac", 7, 9, "tu_quang", 6500)]     // có thêm 4000 của ải 7
    [InlineData("yen_tiec_long_mon", 7, 8, "danh_vong", 900)]
    [InlineData("yen_tiec_long_mon", 7, 8, "bac", 30000)]
    [InlineData("sat_thu_duong", 5, 3, "danh_vong", 60)]
    [InlineData("sat_thu_duong", 6, 3, "danh_vong", 120)]    // ải 6, 12 gấp đôi
    [InlineData("sat_thu_duong", 18, 3, "danh_vong", 180)]   // ải 18 gấp ba
    public void Stage_reward_amounts(string dungeon, int stage, int cs, string key, long expected)
        => Assert.Equal(expected, Stage(dungeon, stage).Rewards![key].At(cs));

    [Fact]
    public void Hiep_nghia_rolls_are_independent_and_use_the_stage_chance()
    {
        var hit = Env(0.04);
        DungeonStageRewards.Grant(hit, Stage("sat_thu_duong", 6), 3, 0, DateTimeOffset.UnixEpoch);
        Assert.Equal(200, hit.Prog.HiepNghia);   // 5% và 10% đều trúng
        var half = Env(0.07);
        DungeonStageRewards.Grant(half, Stage("sat_thu_duong", 6), 3, 0, DateTimeOffset.UnixEpoch);
        Assert.Equal(100, half.Prog.HiepNghia);  // chỉ trúng lần 10%
        var bonus = Env(0.07);
        DungeonStageRewards.Grant(bonus, Stage("sat_thu_duong", 6), 3, 5, DateTimeOffset.UnixEpoch);
        Assert.Equal(200, bonus.Prog.HiepNghia); // Lệnh Kỳ +5%
    }

    [Fact]
    public void Lifetimes_and_delays_match_the_map()
    {
        Assert.Equal((840d, 0d), (Stage("tan_lang", 1).BossLifetimeSeconds, Stage("tan_lang", 1).MobLifetimeSeconds));
        Assert.Equal((720d, 600d), (Stage("tan_lang", 2).BossLifetimeSeconds, Stage("tan_lang", 2).MobLifetimeSeconds));
        Assert.Equal((900d, 600d), (Stage("tan_lang", 3).BossLifetimeSeconds, Stage("tan_lang", 3).MobLifetimeSeconds));
        for (int n = 2; n <= 5; n++)
        {
            Assert.Equal((10d, 120d), (Stage("luong_son_bac", n).WaveStartDelaySeconds, Stage("luong_son_bac", n).WaveTimeoutSeconds));
            Assert.Equal((6d, 6d), (Stage("quang_minh_dinh", n).WaveStartDelaySeconds, Stage("quang_minh_dinh", n).BossSpawnDelaySeconds));
        }
        Assert.Equal((180d, 180d), (Stage("sat_thu_duong", 18).ChestLifetimeSeconds, Stage("tu_quang_cac", 6).ChestLifetimeSeconds));
        Assert.True(Stage("tang_kiem", 1).MobRespawnUntilBossDead);
        Assert.All(Enumerable.Range(1, 6), n => Assert.True(Stage("tang_kiem", n).ChestAtStart));
        Assert.Equal(5, Stage("tang_kiem", 6).ChestCount);
    }

    [Fact]
    public void Luong_son_boss_clock_jumps_only_when_every_required_boss_is_dead()
    {
        var (tham, xung) = (Stage("luong_son_bac", 7).ExtraBosses![0], Stage("luong_son_bac", 7).ExtraBosses![1]);
        Assert.Equal((180d, 420d), (tham.SpawnDelaySeconds, xung.SpawnDelaySeconds));
        // Lý Quỳ ngã ở giây 50: tua 130 giây, Lỗ Trí Thâm ra ngay, Lâm Xung còn 240 giây.
        Assert.Equal(130, DungeonBossClock.SkipSeconds(new[] { (tham, 130d), (xung, 370d) }, new HashSet<string> { "n07Y" }));
        // Lỗ Trí Thâm ngã trước Lý Quỳ: Lâm Xung vẫn chờ.
        Assert.Equal(0, DungeonBossClock.SkipSeconds(new[] { (xung, 200d) }, new HashSet<string> { "n07Z" }));
        Assert.Equal(200, DungeonBossClock.SkipSeconds(new[] { (xung, 200d) }, new HashSet<string> { "n07Z", "n07Y" }));
    }

    [Fact]
    public void Trickle_skips_the_beat_while_the_field_is_full()
    {
        var def = Stage("nhat_pham_duong", 1).Trickle!;
        var t = new DungeonTrickle();
        Assert.False(t.Tick(def, 4.9, 0));
        Assert.True(t.Tick(def, 0.1, 15));
        Assert.False(t.Tick(def, 5, 16));
        Assert.True(t.Tick(def, 5, 15));
        Assert.Equal(5, def.Points.Count);
    }

    [Fact]
    public void Yen_tiec_gather_bonus_is_six_then_four_half_a_second_apart()
    {
        var bonus = Stage("yen_tiec_long_mon", 3).GatherBonus!;
        Assert.Equal((7, 300d), (bonus.Tier, bonus.LifetimeSeconds));
        Assert.Null(Stage("yen_tiec_long_mon", 7).GatherBonus);
        var s = new StageGatherSpawner();
        s.Start(bonus);
        Assert.Null(s.Tick(0.4));
        var xs = new List<double>();
        if (s.Tick(0.1) is { } first) xs.Add(first.Point.X);
        for (int i = 0; i < 40; i++) if (s.Tick(0.5) is { } d) xs.Add(d.Point.X);
        Assert.Equal(Enumerable.Repeat(-18.25, 6).Concat(Enumerable.Repeat(18.0, 4)), xs);
    }

    [Fact]
    public void Yen_tiec_waves_stop_at_the_strongest_member()
    {
        var def = Db.Dungeons["yen_tiec_long_mon"];
        for (int n = 1; n <= 7; n++) Assert.Equal(n + 1, def.Stages[n - 1].MemberMinChuyenSinh);
        Assert.Equal(4, new DungeonInstance(def, 2, 5).ActiveStages.Count);
        Assert.Equal(7, new DungeonInstance(def, 2, 8).ActiveStages.Count);
    }

    [Fact]
    public void Tower_floor_has_its_own_clock_and_a_wipe_leaves_thirty_seconds()
    {
        var def = Db.Dungeons["cuu_tang_yeu_thap"];
        Assert.True(def is { FailsOnWipe: true, ResumesProgress: true });
        Assert.Equal(1, Db.Dungeons.Values.Count(d => d.FailsOnWipe));
        var run = new DungeonInstance(def, 12);
        run.BeginCurrentStage(0, 1, true);
        Assert.Equal(600, run.RemainingSeconds);
        run.Tick(100);
        Assert.True(run.CutTimeTo(TowerProgress.WipeSeconds));
        Assert.Equal(30, run.RemainingSeconds);
        Assert.False(run.CutTimeTo(TowerProgress.WipeSeconds));
        run.Tick(29);
        Assert.False(run.IsFailed);
        run.Tick(1);
        Assert.True(run.IsFailed);
    }

    [Theory]
    [InlineData(0, 9, 0)]
    [InlineData(4, 9, 4)]
    [InlineData(9, 9, 0)]
    [InlineData(5, 3, 0)]
    public void Tower_resumes_after_the_last_cleared_floor(int cleared, int available, int start)
        => Assert.Equal(start, TowerProgress.StartStage(cleared, available));

    [Fact]
    public void Mat_that_runs_the_full_ten_minutes_and_then_ends_normally()
    {
        var run = new DungeonInstance(Db.Dungeons["mat_that_su_mon"], 0);
        Assert.Equal(25, run.CurrentStage!.MobSpawnPoints!.Count);
        run.BeginCurrentStage(run.CurrentStage.EffectiveMobKillTarget, 0, false);
        run.Tick(599);
        Assert.False(run.TimedOut);
        run.Tick(1);
        Assert.True(run.TimedOut);
        Assert.False(run.IsFailed);
    }

    [Fact]
    public void Huyet_sat_weapon_order_drops_once_when_the_second_envoy_falls()
    {
        const string order = "dg_1e5_huyet_sat_lenh_vu_khi";
        var run = new DungeonInstance(Db.Dungeons["quang_minh_dinh"], 11);
        Assert.True(run.JumpToStage(9));
        run.BeginCurrentStage(0, 2, true);
        int Kill()
        {
            int n = DungeonRewards.RollKill(run, Db.DropTables, Db.DropTables["drop_qmd_ta_huu_su"], true, false, new Random(1), 1).Items.Count(i => i.ItemId == order);
            run.RecordBossKilled();
            return n;
        }
        Assert.Equal((0, 1), (Kill(), Kill()));
    }
}