using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Sự kiện chỉ để vẽ của Cương Thi: máy khách phải biết con nào đánh, đánh hướng nào, xác nào vừa được gọi dậy hay phong ấn.</summary>
public class PetVisualEventTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static (CombatWorld w, CombatEntity hero, List<CombatEntity> all) World(int thanPhap = 5000)
    {
        var hero = CombatTestKit.Caster();
        hero.SectId = "ngu_doc"; hero.Branch = "ta_hiep";
        foreach (var id in new[] { "ngu_doc_01", "ngu_doc_02", "ngu_doc_05", "ngu_doc_08", "ngu_doc_11", "ngu_doc_14" }) hero.SkillLevels[id] = 1;
        hero.Potentials.ThanPhap = thanPhap;
        hero.CurrentMp = 1e6;
        var all = new List<CombatEntity> { hero };
        var w = new CombatWorld(Db.Skills, new Random(3)) { EntitySource = () => all };
        w.Register(hero);
        return (w, hero, all);
    }

    private static CombatEntity Pet(CombatWorld w, CombatEntity hero, string unit)
    {
        var pet = CuongThiRules.Build(CuongThiData.ByUnit(unit)!, hero, 1, "pet_1");
        w.Register(pet); w.Summons.Add(pet);
        return pet;
    }

    private static CombatEntity Enemy(CombatWorld w, List<CombatEntity> all, string id, double x, double z)
    {
        var e = new CombatEntity { Id = id, Team = 1, X = x, Z = z, CurrentHp = 1e9, BaseStats = new CombatStats { MaxHp = 1e9 } };
        all.Add(e); w.Register(e);
        return e;
    }

    [Fact]
    public void PetMissiles_CarryPetIdentityAndThreeDirections()
    {
        var (w, hero, all) = World();
        var pet = Pet(w, hero, "n00A");
        var foe = Enemy(w, all, "m", 4, 0);
        var seen = new List<StrikeRecord>();
        w.OnStrike += seen.Add;
        w.OnPetAttack(pet, foe);
        CombatTestKit.Run(w, hero, all.Skip(1), 0.5);
        var hits = seen.Where(s => s.SkillId == "pet_attack").ToList();
        Assert.Equal(3, hits.Count);
        Assert.All(hits, h => { Assert.Equal("pet_1", h.PetId); Assert.Equal("n00A", h.PetUnit); Assert.False(h.Blast); });
        Assert.Equal(new[] { -15.0, 0, 15 }, hits.Select(h => Math.Round(Math.Atan2(h.DirZ, h.DirX) * 180 / Math.PI, 3)).OrderBy(a => a));
        var dto = CombatNetEvents.Deserialize<HitEventDto>(CombatNetEvents.Serialize(CombatNetEvents.ToDto(hits[0], w.FindEntity)))!;
        Assert.Equal(("pet_1", "n00A", hits[0].DirX), (dto.PetId, dto.PetUnit, dto.DirX));
    }

    [Fact]
    public void HeroStrike_HasNoPet()
    {
        var (w, hero, all) = World();
        var foe = Enemy(w, all, "m", 2, 0);
        var seen = new List<StrikeRecord>();
        w.OnStrike += seen.Add;
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_05"], foe, 2, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 0.5);
        Assert.NotEmpty(seen);
        Assert.All(seen, s => { Assert.Equal("", s.PetId); Assert.Equal((0d, 0d), (s.DirX, s.DirZ)); Assert.False(s.Blast); });
    }

    [Fact]
    public void DetonatedPet_MarksOnlyTheBlast_AndNamesNoCorpse()
    {
        var (w, hero, all) = World();
        var pet = Pet(w, hero, "n002");
        pet.CurrentHp = pet.GetEffectiveStats().MaxHp * 0.1;
        Enemy(w, all, "m", 1, 0);
        var seen = new List<StrikeRecord>();
        w.OnStrike += seen.Add;
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_05"], pet, pet.X, pet.Z, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 0.5);
        Assert.Single(seen, s => s.Blast);
        Assert.Contains(seen, s => !s.Blast && s.SkillId == "ngu_doc_05");
        Assert.Empty(w.Corpses);
    }

    [Fact]
    public void DrainPet_ReportsOnePulsePerSecond_NoneWhenPetIsTooWeak()
    {
        var (w, hero, all) = World();
        var pet = Pet(w, hero, "n002");
        var procs = new List<BuffProcRecord>();
        w.OnBuffProc += p => { if (p.Kind == BuffProcKind.PetDrain) procs.Add(p); };
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_08"], null, 0, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 3.05);
        Assert.Equal(3, procs.Count);
        Assert.All(procs, p => Assert.Equal((hero.Id, "am_ta_hap_hon_khi", "pet_1"), (p.EntityId, p.BuffId, p.OtherEntityId)));
        pet.CurrentHp = 1;
        CombatTestKit.Run(w, hero, all.Skip(1), 3);
        Assert.Equal(3, procs.Count);
    }

    [Fact]
    public void DanHonMark_AnnouncesApplyAndRemove()
    {
        var (w, hero, all) = World();
        var foe = Enemy(w, all, "m", 2, 0);
        var seen = new List<BuffRecord>();
        w.OnBuff += seen.Add;
        w.SetDanHonMark(hero, foe);
        w.SetDanHonMark(hero, null);
        Assert.Equal(new[] { ("m", true), ("m", false) }, seen.Where(b => b.BuffId == CombatWorld.DanHonMarkBuffId).Select(b => (b.EntityId, b.Applied)));
    }

    [Fact]
    public void RaisingCorpse_KeepsItsFacing_AndNamesTheSkill_FizzlesWithoutCorpse()
    {
        var (w, hero, all) = World();
        var seen = new List<(SummonRecord r, string phase)>();
        w.OnSummon += (r, p) => seen.Add((r, p));
        hero.FacingDeg = 135;
        w.AddCorpse(hero, CuongThiData.ByTier(1)!, 2, 0);
        hero.FacingDeg = 0;
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_02"], null, 2, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 2);
        var (rec, phase) = Assert.Single(seen);
        Assert.Equal(("created", "ngu_doc_02", "n002"), (phase, rec.SkillId, rec.UnitId));
        Assert.Equal(135, w.PetOf(hero, "cuong_thi")!.FacingDeg);

        hero.SkillCooldowns.Clear();
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_02"], null, -2, 0, out _, out err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 2);
        Assert.Equal(("fizzle", "ngu_doc_02", -2.0), (seen[^1].phase, seen[^1].r.SkillId, seen[^1].r.X));
    }

    [Fact]
    public void SealingBossCorpse_AnnouncesWhereAndWhat()
    {
        var (w, hero, all) = World();
        hero.SkillLevels["ngu_doc_14"] = 10;
        var boss = new CombatEntity { Id = "b", Team = 1, UnitTypeId = "n03X", X = 2, CurrentHp = 0, DeathCorpseTimer = 60, BaseStats = new CombatStats { MaxHp = 10 } };
        all.Add(boss); w.Register(boss);
        var seen = new List<(SummonRecord r, string phase)>();
        w.OnSummon += (r, p) => seen.Add((r, p));
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, 2, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 2);
        var (rec, phase) = Assert.Single(seen);
        Assert.Equal(("sealed", "b", "n03X", "ngu_doc_14", 2.0), (phase, rec.EntityId, rec.UnitId, rec.SkillId, rec.X));
    }
}
