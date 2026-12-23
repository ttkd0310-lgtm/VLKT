using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class SuMonOfferTests
{
    private static RepeatableQuestEnv Env(Func<string, bool>? bossPresent = null) => new()
    {
        SuMonBossPresent = bossPresent, Prog = new ProgressionState(), Inv = new Inventory(),
        Hero = new CombatEntity { Id = "h", Name = "Hiệp Khách", IsPlayer = true, Level = 50 },
        Rng = new Random(3), ResolveItem = i => $"it{i}", UnitName = id => id,
    };

    [Theory]
    [InlineData(0, 1, 20, 3, 5)] [InlineData(35, 4, 35, 12, 14)] [InlineData(45, 5, 40, 16, 18)] [InlineData(500, 17, 40, 57, 60)]
    public void Offers_use_the_jass_band_and_cap_the_sweep(int points, int tier, int count, int lo, int hi)
    {
        var st = new RepeatableQuestState { SuMonPoints = points };
        for (int seed = 0; seed < 100; seed++)
        {
            var offers = SuMonRules.RollOffers(st, new Random(seed));
            Assert.Equal(new[] { SuMonKind.Sweep, tier == 1 ? SuMonKind.Sweep : SuMonKind.Boss, SuMonKind.Elite }, offers.Select(o => o.Kind));
            Assert.All(offers, o => Assert.Equal(tier, o.Tier));
            Assert.All(offers.Where(o => o.Kind != SuMonKind.Boss), o => Assert.InRange(o.Mob, lo, hi));
            Assert.Equal((count, 3), (offers[0].Count, offers[2].Count));
            Assert.Equal(3, offers.Select(o => o.UnitId).Distinct().Count());
        }
    }

    [Fact]
    public void Tier_15_keeps_the_jass_mob_substitution()
    {
        var st = new RepeatableQuestState { SuMonPoints = 210 };
        var mobs = Enumerable.Range(0, 200).SelectMany(i => SuMonRules.RollOffers(st, new Random(i))).Where(o => o.Mob > 0).Select(o => o.Mob);
        Assert.Equal(new[] { 48, 49, 50, 53 }, mobs.Distinct().Order());
    }

    [Fact]
    public void Last_target_is_not_offered_again_and_bosses_do_not_repeat()
    {
        var mob = new RepeatableQuestState { SuMonPoints = 0, SuMonLastTarget = RepeatableQuestData.SuMonMobs[4] };
        var boss = new RepeatableQuestState { SuMonPoints = 35, SuMonLastTarget = RepeatableQuestData.SuMonBosses[3] };
        for (int seed = 0; seed < 100; seed++)
        {
            Assert.DoesNotContain(SuMonRules.RollOffers(mob, new Random(seed)), o => o.Mob == 4);
            Assert.DoesNotContain(SuMonRules.RollOffers(boss, new Random(seed)), o => o.Kind == SuMonKind.Boss);
        }
    }

    [Fact]
    public void Absent_boss_is_not_offered_and_a_boss_that_left_is_replaced()
    {
        bool here = true;
        var env = Env(id => here && id == "n083");
        var st = env.State;
        st.SuMonPoints = 35;
        SuMonRules.Talk(env);
        Assert.Equal("n083", st.SuMonOffers[1].Boss);
        here = false;
        Assert.False(SuMonRules.Choose(env, 1).Ok);
        Assert.False(st.SuMonActive);
        Assert.Equal(new[] { SuMonKind.Sweep, SuMonKind.Sweep, SuMonKind.Elite }, st.SuMonOffers.Select(o => o.Kind));
    }

    [Fact]
    public void Party_target_in_band_is_offered_first()
    {
        var st = new RepeatableQuestState { SuMonPoints = 35 };
        string mob = RepeatableQuestData.SuMonMobs[13], boss = RepeatableQuestData.SuMonBosses[4];
        for (int seed = 0; seed < 50; seed++)
        {
            var offers = SuMonRules.RollOffers(st, new Random(seed), new[] { mob, boss, "n00K" });
            Assert.Equal((mob, boss), (offers[0].UnitId, offers[1].UnitId));
        }
    }

    [Fact]
    public void Offers_stay_the_same_until_one_is_chosen()
    {
        var env = Env();
        SuMonRules.Talk(env);
        var first = env.State.SuMonOffers.ToList();
        SuMonRules.Talk(env);
        Assert.Equal(first, env.State.SuMonOffers);
        Assert.False(SuMonRules.Choose(env, 3).Ok);
        Assert.True(SuMonRules.Choose(env, 1).Ok);
        Assert.Equal(first[1].UnitId, SuMonRules.TargetUnit(env.State));
        Assert.Empty(env.State.SuMonOffers);
        Assert.False(SuMonRules.Choose(env, 0).Ok);
    }

    [Fact]
    public void Sweep_calls_an_elite_at_half_and_it_counts_as_ten()
    {
        var env = Env();
        var st = env.State;
        st.SuMonOffers.Add(new(SuMonKind.Sweep, 16, "", 40, 5));
        SuMonRules.Choose(env, 0);
        string id = SuMonRules.TargetUnit(st);
        for (int i = 0; i < 19; i++) SuMonRules.OnKill(env, id);
        Assert.Equal((21, false), (st.SuMonRemaining, SuMonRules.NeedsElite(st)));
        SuMonRules.OnKill(env, id);
        Assert.Equal((20, true), (st.SuMonRemaining, SuMonRules.NeedsElite(st)));
        SuMonRules.OnKill(env, id, isElite: true);
        Assert.Equal((10, false), (st.SuMonRemaining, SuMonRules.NeedsElite(st)));
        SuMonRules.OnKill(env, id, isElite: true);
        Assert.Equal(0, st.SuMonRemaining);
        Assert.Equal('?', SuMonRules.Marker(st));
    }

    [Fact]
    public void Elite_hunt_counts_only_elites()
    {
        var env = Env();
        var st = env.State;
        st.SuMonOffers.Add(new(SuMonKind.Elite, 16, "", 3, 5));
        SuMonRules.Choose(env, 0);
        string id = SuMonRules.TargetUnit(st);
        Assert.True(SuMonRules.NeedsElite(st));
        Assert.Null(SuMonRules.OnKill(env, id));
        for (int left = 2; left >= 0; left--)
        {
            SuMonRules.OnKill(env, id, isElite: true);
            Assert.Equal(left, st.SuMonRemaining);
        }
        Assert.False(SuMonRules.NeedsElite(st));
    }

    [Theory]
    [InlineData(0, 10, 5)] [InlineData(9, 10, 1)] [InlineData(10, 10, 0)] [InlineData(0, 200, 100)]
    public void Milestones_need_half_as_many_quests(int points, int target, int quests)
        => Assert.Equal(quests, SuMonRules.QuestsUntil(new RepeatableQuestState { SuMonPoints = points }, target));

    [Fact]
    public void Dungeon_stage_doubles_only_su_mon_points()
    {
        var env = Env();
        var stage = new DungeonStageDef { Rewards = new() { ["su_mon"] = new() { Base = 10, PerCs = 20 }, ["cong_trang"] = new() { Base = 10, PerCs = 20 } } };
        string text = DungeonStageRewards.Grant(env, stage, 2, 0, DateTimeOffset.UnixEpoch);
        Assert.Equal((100, 50), (env.Prog.SuMonPoints, env.Prog.CongTrang));
        Assert.Contains("100 điểm sư môn", text);
    }

    [Fact]
    public void Turning_in_pays_the_jass_reward_and_offers_the_next_quests()
    {
        var env = Env();
        var st = env.State;
        st.SuMonOffers.Add(new(SuMonKind.Elite, 16, "", 3, 5));
        SuMonRules.Choose(env, 0);
        st.SuMonRemaining = 0;
        Assert.Equal((160_000L, 280, 70), SuMonRules.RewardPreview(env, 5, boss: false));
        Assert.Equal((320_000L, 560, 140), SuMonRules.RewardPreview(env, 5, boss: true));
        Assert.True(SuMonRules.Talk(env).Ok);
        Assert.Equal((280, 70), (env.Prog.SuMonPoints, env.Prog.DanhVong));
        Assert.Equal((false, 3), (st.SuMonActive, st.SuMonOffers.Count));
    }

    [Fact]
    public void Task_and_offers_survive_a_new_match_and_a_save()
    {
        var st = new RepeatableQuestState { SuMonMob = 16, SuMonRemaining = 12, SuMonTotal = 40, SuMonTier = 5, SuMonAccepted = 4, SuMonInMatThat = true };
        st.SuMonOffers.Add(new(SuMonKind.Boss, 0, "n082", 1, 2));
        st = JsonSerializer.Deserialize<RepeatableQuestState>(JsonSerializer.Serialize(st))!;
        st.EnterMatch(Guid.NewGuid());
        Assert.Equal((16, 12, 40, 5, 0, false), (st.SuMonMob, st.SuMonRemaining, st.SuMonTotal, st.SuMonTier, st.SuMonAccepted, st.SuMonInMatThat));
        Assert.Equal(new SuMonOffer(SuMonKind.Boss, 0, "n082", 1, 2), Assert.Single(st.SuMonOffers));
    }

    [Fact]
    public void Route_walks_when_near_and_rides_when_far()
    {
        var stop = SuMonTravel.CoachStops.First();
        var goal = (stop.X + 20, stop.Z);
        Assert.Null(SuMonTravel.Routes((goal.Item1 + 40, goal.Z), new[] { goal }, SuMonTravel.CoachStops)[0].Stop);
        var far = SuMonTravel.Routes((goal.Item1 + 50, goal.Z + 300), new[] { goal }, SuMonTravel.CoachStops)[0];
        Assert.Equal((stop, 20.0), (far.Stop!.Value, far.Walk));
        Assert.Empty(SuMonTravel.Routes(stop, Array.Empty<(double, double)>(), SuMonTravel.CoachStops));
        Assert.Equal((8.0, 0.0), SuMonTravel.PointBeforeEnd((0, 0), new[] { (10.0, 0.0), (10.0, 4.0) }, 6));
    }

    private static readonly string RawDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/raw"));

    /// <summary>Mọi mục tiêu Sư Môn và mọi Chưởng Môn đều đi bộ tới được từ điểm Xa Phu hoặc cổng dịch chuyển trên bản đồ thật.</summary>
    [Fact]
    public void RealMap_every_target_and_master_can_be_walked_to_from_a_stop()
    {
        string file = Path.Combine(RawDir, "world-spawns.json");
        if (!File.Exists(file) || !File.Exists(Path.Combine(RawDir, "pathing-baked.bin"))) return;
        var map = PathingMap.LoadFromRaw(RawDir)!;
        var stops = SuMonTravel.StopsWith(MapPortals.LoadFromRaw(RawDir));
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var pos = new[] { "npcs", "worldCreeps", "worldBosses" }.SelectMany(k => doc.RootElement.GetProperty(k).EnumerateArray())
            .ToLookup(e => e.GetProperty("unitId").GetString()!, e => (e.GetProperty("x").GetDouble() / 64, -e.GetProperty("y").GetDouble() / 64));
        var sects = new[] { "thieu_lam", "duong_gia", "nga_my", "vo_dang", "duong_mon", "cai_bang", "ngu_doc", "con_lon", "thuy_yen", "minh_giao" };
        var ids = RepeatableQuestData.SuMonMobs[3..61].Concat(RepeatableQuestData.SuMonBosses[1..]).Concat(sects.Select(s => SuMonTravel.MasterOf(s)!));
        var bad = new List<string>();
        foreach (string id in ids)
        {
            if (SuMonTravel.Find(map, (0, 0), pos[id].ToList(), stops, mayWalk: false, 2) is not { } found) { bad.Add(id + " không có đường"); continue; }
            if (Walk(map, found.Route.Stop!.Value, found.RunTo) is { } stuck) bad.Add($"{id} {stuck}");
        }
        Assert.True(bad.Count == 0, string.Join(", ", bad));
    }

    /// <summary>Đi hết đường A* bằng đúng bước di chuyển của host (60 Hz, 4,4 m/s); trả về chỗ kẹt nếu không tới nơi.</summary>
    private static string? Walk(PathingMap map, (double X, double Z) from, (double x, double z) goal)
    {
        if (!SuMonTravel.TryPath(map, from, goal, out var path, SuMonTravel.DeepPathNodes)) return "mất đường";
        var (x, z) = map.SnapToWalkable(from.X, from.Z, 28);
        double stuck = 0;
        foreach (var (wx, wz) in path)
            for (double d; (d = double.Hypot(wx - x, wz - z)) >= LocalMovePredictor.WaypointReach;)
            {
                double step = Math.Min(d, 4.4 / 60);
                bool ok = map.TryResolveStep(x, z, x + (wx - x) / d * step, z + (wz - z) / d * step, PathingMap.DefaultActorRadius, out double rx, out double rz);
                double moved = ok ? double.Hypot(rx - x, rz - z) : 0;
                if (ok) (x, z) = (rx, rz);
                stuck = moved < step * 0.3 ? stuck + 1 / 60.0 : 0;
                if (stuck > 0.7) return $"kẹt ở {x:F1},{z:F1}";
            }
        return null;
    }
}
