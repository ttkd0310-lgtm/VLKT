using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class DungeonRitualTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static DungeonInstance At(string id, int stage)
    {
        var run = new DungeonInstance(Db.Dungeons[id], 12);
        Assert.True(run.JumpToStage(stage - 1));
        var stg = run.CurrentStage!;
        run.BeginCurrentStage(stg.EffectiveMobKillTarget, stg.EffectiveBossCount, stg.BossSpawnsWithWave && !stg.BossSummonedByPlayer);
        return run;
    }

    [Fact]
    public void Swords_come_out_in_five_distinct_elements_and_release_the_boss_after_five_insertions()
    {
        var r = new SwordAltarRitual();
        var rng = new Random(7);
        for (int i = 0; i < 5; i++) r.Draw(rng);
        Assert.Equal(new[] { ElementType.Kim, ElementType.Moc, ElementType.Thuy, ElementType.Hoa, ElementType.Tho }, r.Order.OrderBy(e => e));
        Assert.Equal(ElementType.VoHe, r.Draw(rng));
        foreach (var e in r.Order.ToArray())
        {
            Assert.False(r.Released);
            Assert.True(r.Insert(e));
        }
        Assert.True(r.Released);
        Assert.Equal(0, r.Wrong);
        Assert.Null(r.Insert(ElementType.Kim));
    }

    [Fact]
    public void Wrong_and_early_insertions_count_as_wrong_but_still_use_up_a_turn()
    {
        var r = new SwordAltarRitual();
        Assert.False(r.Insert(ElementType.Kim));   // chưa rút kiếm nào
        for (int i = 0; i < 5; i++) r.Draw(new Random(3));
        Assert.True(r.Insert(r.Order[1]));
        Assert.False(r.Insert(r.Order[0]));
        Assert.Equal((3, 2), (r.Inserted, r.Wrong));
        Assert.Equal((1.3, 0.1), (SwordAltarRitual.WrongAttackMult, SwordAltarRitual.WrongDamageImmunity));
    }

    [Fact]
    public void Stone_formation_waits_for_the_player_then_spawns_fifteen_stones_in_ninety_seconds()
    {
        var f = new StoneFormation();
        for (int t = 0; t < 100; t++) Assert.Equal(StoneFormation.Step.None, f.Tick(1));
        Assert.True(f.Start());
        Assert.False(f.Start());
        int spawned = 0, bossAt = 0;
        for (int t = 1; t <= 200; t++)
        {
            var step = f.Tick(1);
            if (step == StoneFormation.Step.None) continue;
            spawned++;
            Assert.Equal(spawned * 6, t);
            if (step == StoneFormation.Step.SpawnAndBoss) bossAt = t;
        }
        Assert.Equal((15, 90), (spawned, bossAt));
        Assert.False(StoneFormation.Failed(3));
        Assert.True(StoneFormation.Failed(4));
    }

    [Fact]
    public void Sat_luc_energy_needs_300_normal_kills_and_resets_when_spent()
    {
        var p = new ProgressionState();
        for (int i = 0; i < 299; i++) SatLucRules.OnKill(p, false, false);
        Assert.False(SatLucRules.TrySummon(p));
        Assert.Equal(598, p.SatLucChiKhi);
        SatLucRules.OnKill(p, false, false);
        Assert.True(SatLucRules.TrySummon(p));
        Assert.Equal(0, p.SatLucChiKhi);
        SatLucRules.OnKill(p, false, true);
        Assert.Equal(4, p.SatLucChiKhi);
        SatLucRules.OnKill(p, true, false);
        Assert.Equal(10, p.SatLucChiKhi);
    }

    [Theory]
    [InlineData("thu_vien_thach_co", 4)]
    public void Summoned_boss_stage_starts_without_its_boss_and_clears_when_the_boss_dies(string id, int stage)
    {
        var run = At(id, stage);
        Assert.False(run.BossSpawned);
        Assert.Equal((0, 1), (run.RemainingWaveMobs, run.RemainingBosses));
        run.SetSummonedBoss(true);
        Assert.True(run.BossSpawned);
        run.SetSummonedBoss(false);
        Assert.False(run.BossSpawned);
        run.SetSummonedBoss(true);
        Assert.True(run.RecordBossKilled());
    }

    [Fact]
    public void Sword_altar_stage_has_its_sealed_boss_from_the_start()
    {
        var run = At("tang_kiem", 5);
        Assert.True(run.BossSpawned);
        run.SetSummonedBoss(false);   // không phải ải triệu hồi: không đổi
        Assert.True(run.BossSpawned);
        Assert.True(run.RecordBossKilled());
        foreach (var (unit, _, x, y) in SwordAltarRitual.Altars)
            Assert.InRange(double.Hypot(x / 64 - run.CurrentStage!.BossSpawnX!.Value, -y / 64 - run.CurrentStage.BossSpawnZ!.Value), 5, 40);
    }
}

public class InvulnerableDamageTests
{
    [Fact]
    public void Invulnerable_target_takes_no_damage_until_it_is_released()
    {
        var boss = new CombatEntity { Id = "b", Team = 1, IsBoss = true, BaseStats = new CombatStats { MaxHp = 1000 }, CurrentHp = 1000, Invulnerable = true };
        var sink = new CombatDamageSink();
        Assert.False(sink.Apply(null, boss, 5000, ""));
        Assert.Equal(1000, boss.CurrentHp);
        Assert.Equal(0, DamageNegateRules.Apply(boss, 250, new Random(1)));
        boss.Invulnerable = false;
        Assert.Equal(250, DamageNegateRules.Apply(boss, 250, new Random(1)));
        Assert.False(sink.Apply(null, boss, 250, ""));
        Assert.Equal(750, boss.CurrentHp);
    }
}

public class PausedMobTests
{
    [Fact]
    public void Paused_mob_stands_still_until_it_is_released()
    {
        var hero = new CombatEntity { Id = "p", IsPlayer = true, Team = 0, X = 5, BaseStats = new CombatStats { MaxHp = 1000 }, CurrentHp = 1000 };
        var boss = new CombatEntity { Id = "b", Team = 1, IsBoss = true, BaseStats = new CombatStats { MaxHp = 1000, TocChay = 300 }, CurrentHp = 1000, Paused = true };
        var ai = new MobAiController { AttackRange = 1 };
        for (int i = 0; i < 20; i++) ai.Update(boss, new[] { hero }, 0.05, new Random(1));
        Assert.Equal(0, boss.X);
        Assert.False(UnitSeparation.IsMovable(boss));
        boss.Paused = false;
        for (int i = 0; i < 20; i++) ai.Update(boss, new[] { hero }, 0.05, new Random(1));
        Assert.True(boss.X > 0.5);
    }
}
