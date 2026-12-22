using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Đòn đánh thường của quái theo map gốc (hhhs, UnitWeapons): đạn bay, đòn nội công kèm, độc, khống chế.</summary>
public class MobBasicAttackTests
{
    private const double Dt = 0.05;

    private static readonly Lazy<ContentDatabase> Content = new(() => ContentDatabase.LoadFromDirectory(TestPaths.ContentDir));

    private static MobAttackDef Def(string unitId)
    {
        _ = Content.Value;
        return MobAttackCatalog.For(unitId)!;
    }

    private static CombatEntity Hero(double z = 0) => new()
    {
        Id = "hero", Name = "Hero", IsPlayer = true, Team = 0, Z = z, CurrentHp = 100_000, BaseStats = new CombatStats { MaxHp = 100_000 }
    };

    private static CombatEntity Creep(double z, double noiKich = 1000) => new()
    {
        Id = "m", Name = "Cóc Độc", Team = 1, Z = z, HomeZ = z, CurrentHp = 5000, IsInternalAttack = true,
        BaseStats = new CombatStats { MaxHp = 5000, NgoaiCong = 10, NoiKich = noiKich, TocChay = 240, BaseAttackCooldown = 1000, ChinhXac = 100_000 }
    };

    private static CombatWorld World(params CombatEntity[] all)
    {
        var world = new CombatWorld(new Dictionary<string, SkillDefinition>(), new Random(3)) { EntitySource = () => all };
        foreach (var e in all) world.Register(e);
        return world;
    }

    [Fact]
    public void CatalogMatchesOriginalUnitData()
    {
        var toad = Def("n00U");
        Assert.Equal(("ChimaeraAcidMissile", 900.0 / 64, 0.36, 3, 0.0), (toad.Missile, toad.MissileSpeed, toad.PoisonScale, toad.PoisonTicks, toad.InternalScale));
        Assert.All(new[] { "n00L", "n01L", "n01M", "n0EC" }, id => Assert.Equal(0.36, Def(id).PoisonScale));
        Assert.Equal(0.8, Def("n00T").InternalScale);
        Assert.Equal((0.1, 0.1), (Def("n04D").DamagePoint, Def("n04D").Backswing));
        Assert.False(Def("n00I").IsRanged);
        var root = Assert.Single(Def("n0EE").Controls);
        Assert.Equal((ControlStatus.Root, 8.0, 1.0, 0), (root.Control, root.RatePct, root.Seconds, root.MinChuyenSinh));
        var slow = Assert.Single(Def("n0EB").Controls);
        Assert.Equal((ControlStatus.Slow, 8.0, 2.0, 0), (slow.Control, slow.RatePct, slow.Seconds, slow.MinChuyenSinh));
        Assert.Equal(1, Def("n06A").Controls.Single().MinChuyenSinh);
    }

    [Fact]
    public void RangedHitLandsWhenMissileArrives()
    {
        var hero = Hero(); var mob = Creep(6.0);
        var ai = new MobAiController { AggroRange = 20, AttackRange = 8, BasicAttack = new MobAttackDef { MissileSpeed = 10 } };
        double t = 0, launched = -1, landed = -1;
        while (landed < 0 && t < 3)
        {
            t += Dt; mob.Tick(Dt);
            ai.Update(mob, new[] { hero }, Dt, new Random(1), onHit: (_, _) => landed = t, onMissile: _ => launched = t);
        }
        Assert.InRange(launched, 0.28, 0.36);
        Assert.InRange(landed - launched, 0.55, 0.66); // 6 m ở 10 m/s
    }

    [Fact]
    public void MissileOfDeadAttackerDealsNoDamage()
    {
        var hero = Hero(); var mob = Creep(6.0);
        var ai = new MobAiController { AggroRange = 20, AttackRange = 8, BasicAttack = new MobAttackDef { MissileSpeed = 10 } };
        bool launched = false;
        for (int i = 0; i < 20 && !launched; i++) { mob.Tick(Dt); ai.Update(mob, new[] { hero }, Dt, new Random(1), onMissile: _ => launched = true); }
        Assert.True(launched && ai.Missiles.Any);
        mob.CurrentHp = 0;
        ai.Update(mob, new[] { hero }, Dt, new Random(1));
        Assert.False(ai.Missiles.Any);
        Assert.Equal(100_000, hero.CurrentHp);
    }

    [Fact]
    public void InternalCreepAddsEightyPercentInternalHitToPhysicalTen()
    {
        DamageResult? Hit(MobAttackDef def)
        {
            var hero = Hero(); var mob = Creep(1.0);
            var ai = new MobAiController { AttackRange = 3, BasicAttack = def };
            DamageResult? res = null;
            for (int i = 0; i < 12 && res == null; i++) { mob.Tick(Dt); ai.Update(mob, new[] { hero }, Dt, new FixedRandom(0.999), onHit: (_, r) => res = r); }
            return res;
        }
        var hero0 = Hero(); var mob0 = Creep(1.0);
        double Part(DamageKind kind, double scale) => DamageCalculator.Calculate(mob0.GetEffectiveStats(), hero0.GetEffectiveStats(), kind, 0, scale, false, 0.999, 0.999).FinalDamage;
        Assert.Equal(Part(DamageKind.Physical, 1) + Part(DamageKind.Internal, 0.8), Hit(new MobAttackDef { InternalScale = 0.8 })!.FinalDamage, 6);
        Assert.Equal(Part(DamageKind.Physical, 1), Hit(new MobAttackDef { PoisonScale = 0.36, PoisonTicks = 3 })!.FinalDamage, 6);
    }

    [Fact]
    public void PoisonTicksThreeTimesAtThirtySixPercentAndStacksPerHit()
    {
        var hero = Hero(); var mob = Creep(1.0);
        var world = World(hero, mob);
        world.ApplyMobAttackEffects(mob, hero, Def("n00U"));
        world.ApplyMobAttackEffects(mob, hero, Def("n00U"));
        hero.Tick(0.5);
        Assert.Equal(100_000, hero.CurrentHp, 6);
        for (int i = 0; i < 80; i++) hero.Tick(Dt);
        Assert.Equal(100_000 - 2 * 3 * 360.0, hero.CurrentHp, 6);
    }

    [Fact]
    public void PoisonStopsHurtingWhenAttackerDies()
    {
        var hero = Hero(); var mob = Creep(1.0);
        var world = World(hero, mob);
        world.ApplyMobAttackEffects(mob, hero, Def("n00U"));
        for (int i = 0; i < 24; i++) hero.Tick(Dt);
        Assert.Equal(100_000 - 360.0, hero.CurrentHp, 6);
        mob.CurrentHp = 0;
        for (int i = 0; i < 60; i++) hero.Tick(Dt);
        Assert.Equal(100_000 - 360.0, hero.CurrentHp, 6);
    }

    [Theory]
    [InlineData("n0EE", 0, true)]
    [InlineData("n06A", 0, false)]
    [InlineData("n06A", 1, true)]
    public void ControlRollsEightPercentOnlyFromItsRebirthTier(string unitId, int chuyenSinh, bool applies)
    {
        var hero = Hero(); var mob = Creep(1.0);
        mob.ChuyenSinh = chuyenSinh;
        var world = World(hero, mob);
        int rooted = 0;
        for (int i = 0; i < 2000; i++)
        {
            world.ApplyMobAttackEffects(mob, hero, Def(unitId));
            if (!hero.Buffs.CanMove) { rooted++; Assert.Equal(1.0, hero.Buffs.ActiveBuffs.Single().Remaining, 6); }
            foreach (var b in hero.Buffs.ActiveBuffs.ToList()) hero.Buffs.Remove(b.Def.Id);
        }
        if (applies) Assert.InRange(rooted, 110, 210); else Assert.Equal(0, rooted);
    }

    private sealed class FixedRandom : Random
    {
        private readonly double _v;
        public FixedRandom(double v) => _v = v;
        public override double NextDouble() => _v;
    }

    [Fact]
    public void Client_names_mob_poison_and_treats_it_as_stacking()
    {
        var def = new BuffCatalog(System.Array.Empty<SkillDefinition>()).ResolveId(CombatWorld.MobPoisonBuffId);
        Assert.Equal("Trúng độc", def.Name);
        Assert.True(def.IndependentInstances);
    }
}
