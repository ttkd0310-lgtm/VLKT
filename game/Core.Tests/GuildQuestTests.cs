using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class GuildQuestTests
{
    private static RepeatableQuestEnv Env(int guildLevel = 4) => new()
    {
        Prog = new ProgressionState { GuildName = "Bang", GuildLevel = guildLevel },
        Inv = new Inventory { Silver = 0, Gold = 0 },
        Hero = new CombatEntity { Id = "h", IsPlayer = true, Level = 90, ChuyenSinh = 2 },
        Rng = new Random(5),
        ResolveItem = i => $"it{i}",
    };

    [Fact]
    public void Needs_guild_level_four()
    {
        var env = Env(3);
        var r = GuildQuestRules.Talk(env);
        Assert.False(r.Ok);
        Assert.Contains("cấp 4", r.Message);
    }

    [Fact]
    public void Three_tasks_then_final_reward_gives_sinh_than_cang()
    {
        var env = Env();
        var st = env.State;
        GuildQuestRules.Talk(env);
        Assert.InRange(st.GuildItemSel, 12, 73);
        Assert.InRange(st.GuildMobSel, 26, 38);           // CF ≤ 2
        Assert.InRange(st.GuildDungeon, 1, 2);
        Assert.Equal(100, st.GuildMobLeft);

        env.Inv.AddItem($"it{DaTauRules.ItemIndex(st.GuildItemSel)}", 4);
        string mob = RepeatableQuestData.SuMonMobs[st.GuildMobSel];
        for (int i = 0; i < 100; i++) GuildQuestRules.OnKill(st, mob);
        Assert.Null(GuildQuestRules.OnKill(st, mob));
        var (dg, last) = st.GuildDungeon == 1 ? ("tang_kiem", 7) : ("tu_quang_cac", 6);
        Assert.NotNull(GuildQuestRules.OnDungeon(st, GuildQuestRules.DungeonIndex(dg, last)));

        long bac0 = env.Inv.Gold * 1000 + env.Inv.Silver;
        GuildQuestRules.Talk(env);
        Assert.True(st.GuildItemDone && st.GuildMobDone && st.GuildDungeonDone);
        Assert.Equal(1, env.CountItem(GuildQuestRules.SinhThanCang));
        Assert.Equal(1, env.CountItem(GuildQuestRules.KinhMachKimNhan));
        Assert.Equal(3 + 5, env.Prog.GuildTokens);
        Assert.Equal(3 * 300 + 1000, env.Prog.HiepNghia);
        // 3 × (7 + 3·CF)·Fh + 5·FZ
        Assert.Equal(3 * 13_000 + 50_000, env.Inv.Gold * 1000 + env.Inv.Silver - bac0);
        Assert.Equal(1, env.CountItem(0x1C3));
    }

    [Fact]
    public void State_resets_each_match()
    {
        var st = new RepeatableQuestState { GuildItemSel = 20, GuildMobDone = true };
        st.EnterMatch(Guid.NewGuid());
        Assert.Equal(0, st.GuildItemSel);
        Assert.False(st.GuildMobDone);
    }
}
