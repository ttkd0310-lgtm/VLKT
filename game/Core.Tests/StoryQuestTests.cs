using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Nhiệm vụ cốt truyện chạy lại cây lệnh JASS z_y / zfx / zfw (story-quests.json).</summary>
public class StoryQuestTests
{
    private static readonly Lazy<StoryQuestCatalog> Cat = new(() =>
        StoryQuestCatalog.Parse(File.ReadAllText(Path.Combine(TestPaths.ContentDir, "story-quests.json"))));

    private sealed class FixedRandom : Random
    {
        private readonly double _v;
        public FixedRandom(double v) => _v = v;
        public override double NextDouble() => _v;
    }

    private static RepeatableQuestEnv Env(Random? rng = null, int level = 50)
    {
        var hero = new CombatEntity { Id = "h", Name = "Hiệp Khách", IsPlayer = true, Level = level };
        return new RepeatableQuestEnv
        {
            Prog = new ProgressionState(),
            Inv = new Inventory { Silver = 0, Gold = 0 },
            Hero = hero,
            Rng = rng ?? new Random(3),
            ResolveItem = i => $"it{i}",
        };
    }

    private sealed class World
    {
        public readonly List<string> Spawned = new();
        public readonly List<(int, int)> Drops = new();
        public bool Alive;
        public StoryWorld Make(bool boss = false) => new()
        {
            Spawn = f => { Spawned.Add(f); Alive = true; return true; },
            SpawnAlive = _ => Alive,
            Drop = (i, n) => Drops.Add((i, n)),
            KilledIsBoss = boss,
        };
    }

    private static long Bac(Inventory inv) => inv.Gold * 1000 + inv.Silver;

    [Fact]
    public void Catalog_has_all_chains_with_jass_step_counts()
    {
        var c = Cat.Value;
        Assert.Equal(16, c.Chains.Count);
        foreach (var (id, n) in StoryQuestRules.Lz) Assert.Equal(n, c.Chains[id].Steps);
        Assert.Equal("Phượng Tường Chi Biến", c.Chains[18].Name);
        Assert.Equal(10, c.Spawns.Count);
        Assert.Equal("n02M", c.Spawns["vqx0o"].Unit);
        Assert.Equal(5888, c.Spawns["vqx0o"].X);
        Assert.Equal(-17728, c.Spawns["vqx0o"].Y);
        Assert.Equal(300, c.Spawns["vqx0o"].Seconds);
    }

    [Fact]
    public void TanThu_chain_runs_from_jass_tree()
    {
        var env = Env();
        var w = new World();
        var st = env.State;
        Assert.False(StoryQuestRules.Talk(Cat.Value, env, w.Make(), "n023").Ok);
        Assert.Equal(0, st.TanThuStage);
        foreach (var npc in new[] { "n022", "n023", "n024", "n0EN", "n022", "n025", "n026" })
            Assert.True(StoryQuestRules.Talk(Cat.Value, env, w.Make(), npc).Ok, npc);
        Assert.Equal(7, st.TanThuStage);
        Assert.Equal(50, env.CountItem(1));
        Assert.Equal(50, env.CountItem(6));
        Assert.Equal(1, env.CountItem(0x3EC));   // z_3(lk,$3EC) ở bước Dã Tẩu thứ hai

        Assert.False(StoryQuestRules.Talk(Cat.Value, env, w.Make(), "n022").Ok);
        for (int i = 0; i < 10; i++) StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n00I");
        Assert.Equal(10, st.TanThuRabbits);
        foreach (var npc in new[] { "n022", "n027", "n028", "n029" })
            Assert.True(StoryQuestRules.Talk(Cat.Value, env, w.Make(), npc).Ok, npc);
        Assert.Equal(11, st.TanThuStage);
        Assert.True(st.TanThuRewardGiven);
        // cấp 50: Phạm Trọng Yêm / Khấu Chuẩn còn mở luôn bước 1 của Thân Thế Chi Mê và Hành Hiệp Trượng Nghĩa (lY = 0)
        Assert.Equal(1, env.Prog.Story.Step[1]);
        Assert.Equal(1, env.Prog.Story.Step[3]);
        Assert.Equal(11 * 1300 + 20_000 + 2 * 1430, Bac(env.Inv));
        Assert.Equal(13 * 100, env.Prog.DanhVong);
    }

    [Fact]
    public void Creep_kill_counter_advances_vi_nuoc_vi_dan_at_30()
    {
        var env = Env();
        var w = new World();
        env.Prog.Story.Step[2] = 2;
        long exp0 = env.Hero.Exp; int lv0 = env.Hero.Level;
        for (int i = 0; i < 29; i++) StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n00J");
        Assert.Equal(2, env.Prog.Story.Step[2]);
        var r = StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n00J");
        Assert.Contains("tiêu diệt Lưu Manh: 30/30", r.Message);
        Assert.Equal(3, env.Prog.Story.Step[2]);
        // z_k chuỗi 2: lx = Fh + 100·3 = 1300 → 1690 bạc
        Assert.Equal(1690, Bac(env.Inv));
        Assert.True(env.Hero.Exp > exp0 || env.Hero.Level > lv0);
    }

    [Fact]
    public void Than_The_Chi_Me_summons_Tran_Phi_Duong_after_20_and_20_kills_then_boss_kill_advances()
    {
        var env = Env();
        var w = new World();
        env.Prog.Story.Step[1] = 26;
        for (int i = 0; i < 20; i++) StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n019");
        Assert.Empty(w.Spawned);
        for (int i = 0; i < 20; i++) StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n01A");
        Assert.Equal(new[] { "vqx0o" }, w.Spawned);
        Assert.Equal(0, env.Prog.Story.Count[1]);
        Assert.Equal(0, env.Prog.Story.Count2[1]);
        // m7 còn sống: zfx bỏ qua đếm
        StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n019");
        Assert.Equal(0, env.Prog.Story.Count[1]);
        StoryQuestRules.OnKill(Cat.Value, env, w.Make(boss: true), "n02M");
        Assert.Equal(27, env.Prog.Story.Step[1]);
    }

    [Fact]
    public void Quest_item_drop_uses_jass_chance()
    {
        var w = new World();
        var env = Env(new FixedRandom(.099));   // 9.9 ≤ 10 → rơi
        env.Prog.Story.Step[1] = 8;
        StoryQuestRules.OnKill(Cat.Value, env, w.Make(), "n00N");
        Assert.Equal(new[] { (80, 1) }, w.Drops);
        var env2 = Env(new FixedRandom(.11));
        env2.Prog.Story.Step[1] = 8;
        StoryQuestRules.OnKill(Cat.Value, env2, w.Make(), "n00N");
        Assert.Single(w.Drops);
    }

    [Fact]
    public void Hoang_kim_titles_count_finished_chains()
    {
        var p = new ProgressionState();
        foreach (int c in new[] { 1, 2, 3, 4, 5, 6, 7 }) p.Story.Step[c] = StoryQuestRules.Lz[c];
        p.Story.Step[18] = 75;
        Assert.Equal(7, StoryQuestRules.HoangKimDone(p));
        Assert.True(TitleRules.Eligible(p, 15));
        Assert.False(TitleRules.Eligible(p, 16));
        p.Story.Step[18] = 76;
        Assert.True(TitleRules.Eligible(p, 16));
    }

    /// <summary>Boss triệu hồi theo bước nhiệm vụ phải được nhận ra để không đặt sẵn; boss thường trực và NPC cùng tên thì không.</summary>
    [Fact]
    public void Quest_summoned_bosses_are_exactly_the_ten_story_spawns()
    {
        var c = Cat.Value;
        string[] expected = { "n02M", "n030", "n033", "n04H", "n04M", "n04X", "n0AY", "n0B3", "n0B7", "n0B8" };
        Assert.Equal(expected, c.Spawns.Values.Select(s => s.Unit).Distinct().OrderBy(u => u, StringComparer.Ordinal));
        Assert.All(expected, u => Assert.True(c.IsQuestSummoned(u)));
        Assert.False(c.IsQuestSummoned("n02Y")); // NPC Cửu Đầu Kim Phụng
        Assert.False(c.IsQuestSummoned("n085")); // Độc Giác Băng Thú (boss theo lịch)
    }

    [Fact]
    public void Every_tree_node_is_understood_by_the_runtime()
    {
        // chạy mọi NPC / quái xuất hiện trong cây ở mọi bước: không được gặp biến / hàm lạ
        var c = Cat.Value;
        var json = File.ReadAllText(Path.Combine(TestPaths.ContentDir, "story-quests.json"));
        var units = System.Text.RegularExpressions.Regex.Matches(json, "\"k\":\"raw\",\"v\":\"(\\w{4})\"")
            .Select(m => m.Groups[1].Value).Distinct().ToList();
        foreach (var (chain, def) in c.Chains)
            for (int step = 0; step <= def.Steps; step++)
                foreach (var u in units)
                {
                    var env = Env(new FixedRandom(0));
                    if (chain == 15) env.State.TanThuStage = step; else env.Prog.Story.Step[chain] = step;
                    env.Prog.Story.Count[chain] = 99; env.Prog.Story.Count2[chain] = 99;
                    for (int k = 1; k <= 3; k++) env.Inv.AddItem($"it{k}", 1);
                    StoryQuestRules.Talk(c, env, new World().Make(), u);
                    StoryQuestRules.OnKill(c, env, new World().Make(), u);
                    StoryQuestRules.OnKill(c, env, new World().Make(boss: true), u);
                }
    }
}
