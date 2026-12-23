using System;
using System.Collections.Generic;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class PlayerDeathTests
{
    private static CombatEntity Hero(double hp = 100) => new()
    {
        Id = "hero", Name = "Nhân Vật", IsPlayer = true, Team = 0, CurrentHp = hp,
        BaseStats = new CombatStats { MaxHp = 100, MaxMp = 50, NgoaiPhong = 0 }
    };

    private static CombatEntity Mob(double atk = 60, double z = 1.5) => new()
    {
        Id = "m", Name = "Sơn Tặc", Team = 1, Z = z, HomeZ = z, CurrentHp = 300,
        BaseStats = new CombatStats { MaxHp = 300, NgoaiCong = atk, TocChay = 240 }
    };

    [Fact]
    public void Mob_Attack_Reduces_Hp_Until_Player_Dies_And_Records_Killer()
    {
        var hero = Hero(); var mob = Mob();
        var ai = new MobAiController { AggroRange = 10, AttackRange = 2.5 };
        var rng = new Random(1);
        for (int i = 0; i < 40 && hero.IsAlive; i++)
        {
            ai.Update(mob, new List<CombatEntity> { hero }, 0.5, rng);
            mob.Tick(0.5);
        }
        Assert.False(hero.IsAlive);
        Assert.Equal("Sơn Tặc", hero.LastAttackerName);
        var d = new DeathState();
        Assert.True(DeathRules.ShouldDie(hero, d));
        DeathRules.MarkDead(hero, d);
        Assert.True(d.IsDead);
        Assert.Equal("Sơn Tặc", d.KillerName);
        Assert.Equal("Death", hero.AnimState);
    }

    [Fact]
    public void Mob_Ignores_Dead_Player_And_Invulnerable_Takes_No_Damage()
    {
        var hero = Hero(0);
        var mob = Mob();
        var ai = new MobAiController { AggroRange = 10, AttackRange = 2.5 };
        ai.Update(mob, new List<CombatEntity> { hero }, 0.5, new Random(1));
        Assert.NotEqual(MobAiState.Attack, ai.State);

        var god = Hero(); god.Invulnerable = true;
        var mob2 = Mob();
        var ai2 = new MobAiController { AggroRange = 10, AttackRange = 2.5 };
        for (int i = 0; i < 20; i++) { ai2.Update(mob2, new List<CombatEntity> { god }, 0.5, new Random(2)); mob2.Tick(0.5); }
        Assert.Equal(100, god.CurrentHp);
        Assert.False(DeathRules.ShouldDie(god, new DeathState()));
    }

    [Fact]
    public void Mob_Hit_From_Far_Is_Provoked_And_Chases()
    {
        var hero = Hero(); hero.Z = 0;
        var mob = Mob(z: 20);                       // ngoài tầm phát hiện 10 m
        var ai = new MobAiController { AggroRange = 10, AttackRange = 2.5 };
        ai.Update(mob, new List<CombatEntity> { hero }, 0.1, new Random(1));
        Assert.NotEqual(MobAiState.Chase, ai.State);
        mob.CurrentHp -= 50;                        // bị bắn từ xa
        ai.Update(mob, new List<CombatEntity> { hero }, 0.1, new Random(1));
        Assert.Equal(MobAiState.Chase, ai.State);
    }

    [Fact]
    public void Countdown_Expires_And_Revive_Restores_Full_Hp_Mp()
    {
        var hero = Hero(0); var d = new DeathState();
        DeathRules.MarkDead(hero, d);
        Assert.False(DeathRules.Tick(d, DeathRules.RespawnCountdownSeconds - 1));
        Assert.True(DeathRules.Tick(d, 2));
        DeathRules.Revive(hero, d, 100, 50);
        Assert.False(d.IsDead);
        Assert.Equal(100, hero.CurrentHp);
        Assert.Equal(50, hero.CurrentMp);
        Assert.Equal("Stand", hero.AnimState);
    }

    [Fact]
    public void Revive_In_Place_Needs_Item()
    {
        var hero = Hero(0); var d = new DeathState(); var inv = new Inventory();
        DeathRules.MarkDead(hero, d);
        Assert.False(DeathRules.TryConsumeReviveItem(inv, d, out var err));
        Assert.Contains("Hồi Sinh Đan", err);
        inv.AddItem(DeathRules.ReviveItemId, 2);
        Assert.True(DeathRules.TryConsumeReviveItem(inv, d, out _));
        Assert.Equal(1, inv.Bag[0].Quantity);
        Assert.False(DeathRules.TryConsumeReviveItem(inv, new DeathState(), out _));   // đang sống thì không dùng được
    }

    [Fact]
    public void Party_Wipe_Fails_Dungeon()
    {
        var def = new DungeonDefinition { Id = "x", Name = "X", TimeLimitSeconds = 600, Stages = { new DungeonStageDef { Name = "Ải 1" } } };
        var dg = new DungeonInstance(def);
        var a = new DeathState { IsDead = true }; var b = new DeathState();
        Assert.False(DeathRules.AllDead(new[] { a, b }));
        b.IsDead = true;
        Assert.True(DeathRules.AllDead(new[] { a, b }));
        Assert.False(DeathRules.AllDead(Array.Empty<DeathState>()));
        dg.FailByWipe();
        Assert.True(dg.IsFailed);
    }

    [Fact]
    public void OneHitKill_Kills_HighHp_Mob_In_One_Hit_But_Not_Dummy_Or_Player()
    {
        var god = Hero();
        god.OneHitKill = true;
        god.FreeCasting = true;
        god.BaseStats.NgoaiCong = 10;

        var boss = new CombatEntity
        {
            Id = "boss", Name = "Boss", Team = 1, X = 2, Z = 0, CurrentHp = 50_000_000,
            BaseStats = new CombatStats { MaxHp = 50_000_000, NgoaiPhong = 9999, NeTranh = 9999 }
        };
        var dummy = new CombatEntity
        {
            Id = "dummy", Name = "Hình nộm", Team = 1, IsStaticDummy = true, X = 2, Z = 0, CurrentHp = 1e12,
            BaseStats = new CombatStats { MaxHp = 1e12 }
        };
        var otherPlayer = new CombatEntity
        {
            Id = "p2", Name = "Người chơi 2", IsPlayer = true, Team = 1, X = 2, Z = 0, CurrentHp = 10_000,
            BaseStats = new CombatStats { MaxHp = 10_000 }
        };

        var sink = new CombatDamageSink();
        Assert.True(sink.Apply(god, boss, 1, "test_skill"));
        Assert.False(boss.IsAlive);

        Assert.False(sink.Apply(god, dummy, 100, "test_skill"));
        Assert.True(dummy.IsAlive);
        Assert.Equal(1e12 - 100, dummy.CurrentHp);

        Assert.False(sink.Apply(god, otherPlayer, 100, "test_skill"));
        Assert.True(otherPlayer.IsAlive);
        Assert.Equal(9_900, otherPlayer.CurrentHp);
    }

    [Fact]
    public void Dungeon_CanEnter_BypassRequirements_Allows_Any_Hero_In_Debug()
    {
        var def = new DungeonDefinition
        {
            Id = "high_dg", Name = "Phụ Bản Cấp Cao", ReqLevel = 99, ReqChuyenSinh = 5,
            Stages = { new DungeonStageDef { Name = "Ải 1" } }
        };
        var lowHero = Hero();
        lowHero.Level = 1;
        lowHero.ChuyenSinh = 0;

        var run = new DungeonInstance(def);
        Assert.False(run.CanEnter(lowHero, out _));
        Assert.True(run.CanEnter(lowHero, out var okReason, bypassRequirements: true));
        Assert.Equal("OK", okReason);
    }

    [Fact]
    public void Dungeon_JumpToStage_Selects_Target_Stage_And_Rejects_OutOfRange()
    {
        var def = new DungeonDefinition
        {
            Id = "multi_dg", Name = "Phụ Bản 3 Ải",
            Stages =
            {
                new DungeonStageDef { Name = "Ải 1" },
                new DungeonStageDef { Name = "Ải 2" },
                new DungeonStageDef { Name = "Ải 3" }
            }
        };
        var inst = new DungeonInstance(def);
        Assert.Equal(0, inst.CurrentStageIndex);
        Assert.True(inst.JumpToStage(2));
        Assert.Equal(2, inst.CurrentStageIndex);
        Assert.Equal("Ải 3", inst.CurrentStage?.Name);
        Assert.False(inst.JumpToStage(-1));
        Assert.False(inst.JumpToStage(3));
        Assert.Equal(2, inst.CurrentStageIndex);
    }
}
