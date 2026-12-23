using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class CuongThiTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static (CombatWorld w, CombatEntity hero, List<CombatEntity> all, List<string> notes) World(int thanPhap, int l1 = 1, int l2 = 1, int l6 = 0)
    {
        var hero = CombatTestKit.Caster();
        hero.SectId = "ngu_doc"; hero.Branch = "thi_hon";
        hero.SkillLevels["ngu_doc_01"] = l1;
        hero.SkillLevels["ngu_doc_02"] = l2;
        if (l6 > 0) hero.SkillLevels["ngu_doc_06"] = l6;
        hero.Potentials.ThanPhap = thanPhap;
        hero.CurrentMp = 1e6;
        var all = new List<CombatEntity> { hero };
        var w = new CombatWorld(Db.Skills, new Random(3)) { EntitySource = () => all };
        w.Register(hero);
        var notes = new List<string>();
        w.OnNotice += (_, m) => notes.Add(m);
        return (w, hero, all, notes);
    }

    private static void Raise(CombatWorld w, CombatEntity hero, List<CombatEntity> all, double x, double z)
    {
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_02"], null, x, z, out _, out var err), err);
        CombatTestKit.Run(w, hero, all.Skip(1), 2.0);
    }

    [Fact]
    public void Build_ScalesByNguThiThuatLevel()
    {
        var t = CuongThiData.ByTier(1)!;
        Assert.Equal("n002", t.UnitId);
        var owner = new CombatEntity { Id = "o" };
        var p1 = CuongThiRules.Build(t, owner, 1, "p1");
        Assert.Equal(50000, p1.BaseStats.MaxHp);
        Assert.Equal(300, p1.BaseStats.NgoaiCong);
        Assert.Equal(30, p1.BaseStats.NgoaiPhong, 6);
        var p10 = CuongThiRules.Build(t, owner, 10, "p10");
        Assert.Equal(95000, p10.BaseStats.MaxHp);
        Assert.Equal(570, p10.BaseStats.NgoaiCong);
        Assert.Equal(19, CuongThiData.Types.Length);
        Assert.Equal(225, CuongThiData.ByTier(19)!.ThiPhuItem);
        Assert.Equal(78, CuongThiData.ByTier(14)!.ThiPhuItem);
    }

    [Fact]
    public void NguThiThuat_RaisesOwnCorpse_WhenTaLinhEnough_OnlyOne()
    {
        var (w, hero, all, notes) = World(thanPhap: 500, l6: 1);
        double taLinh = CuongThiRules.TaLinh(hero);
        Assert.Equal(Math.Floor(6 * hero.GetEffectiveStats().ThanPhapTotal), taLinh);
        w.AddCorpse(hero, CuongThiData.ByTier(1)!, 2, 0);
        Raise(w, hero, all, 2.5, 0);
        var pet = w.PetOf(hero, "cuong_thi");
        Assert.NotNull(pet);
        Assert.Empty(w.Corpses);
        Assert.Equal(50000, pet!.GetEffectiveStats().MaxHp);
        Assert.Equal(0.10, pet.GetEffectiveStats().MienDichPct, 6);   // Tạp Thi Tà Khí cấp 1
        Assert.Equal(hero.Id, pet.OwnerId);

        w.AddCorpse(hero, CuongThiData.ByTier(1)!, 2, 0);
        hero.SkillCooldowns.Clear();
        Raise(w, hero, all, 2, 0);
        Assert.Contains("Cương thi đang được triệu hồi!", notes);
        Assert.Single(w.Corpses);
    }

    [Fact]
    public void NguThiThuat_NeedsTaLinh_AndOwnCorpseInRange()
    {
        var (w, hero, all, _) = World(thanPhap: 0);
        w.AddCorpse(hero, CuongThiData.ByTier(19)!, 2, 0);       // cần 30000 Tà Linh
        Raise(w, hero, all, 2, 0);
        Assert.Null(w.PetOf(hero, "cuong_thi"));
        Assert.Single(w.Corpses);

        var other = new CombatEntity { Id = "other" };
        var (w2, h2, all2, _) = World(thanPhap: 500);
        w2.AddCorpse(other, CuongThiData.ByTier(1)!, 2, 0);
        w2.AddCorpse(h2, CuongThiData.ByTier(1)!, 9, 0);          // ngoài 200 wc3
        Raise(w2, h2, all2, 2, 0);
        Assert.Null(w2.PetOf(h2, "cuong_thi"));
    }

    [Fact]
    public void Corpse_DecaysAfter90s()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        w.AddCorpse(hero, CuongThiData.ByTier(1)!, 2, 0);
        CombatTestKit.Run(w, hero, all.Skip(1), 89.5, 0.5);
        Assert.Single(w.Corpses);
        CombatTestKit.Run(w, hero, all.Skip(1), 1.0, 0.5);
        Assert.Empty(w.Corpses);
    }

    [Fact]
    public void OwnPetRequirement_OnlyOwnCuongThi()
    {
        var req = new TargetRequirementDef { OwnPetKind = "cuong_thi" };
        var owner = new CombatEntity { Id = "a" };
        var pet = new CombatEntity { Id = "p", OwnerId = "a", PetKind = "cuong_thi" };
        Assert.True(req.IsMet(pet, owner));
        Assert.False(req.IsMet(pet, new CombatEntity { Id = "b" }));
        Assert.False(req.IsMet(new CombatEntity { Id = "m" }, owner));
    }

    [Fact]
    public void ForcedTarget_ChasedBeyondAggro_NoHealOnReturn()
    {
        var pet = new CombatEntity { Id = "p", Team = 0, X = 0, Z = 0, HomeX = 0, HomeZ = 0, BaseStats = new CombatStats { MaxHp = 100, TocChay = 320, NgoaiCong = 10 } };
        pet.CurrentHp = 50;
        var mob = new CombatEntity { Id = "m", Team = 1, X = 15, Z = 0, BaseStats = new CombatStats { MaxHp = 100 } };
        mob.CurrentHp = 100;
        var ai = new MobAiController { AggroRange = 7.8, LeashRange = 7.8, HealOnReturnHome = false };
        ai.Update(pet, new[] { mob }, 0.1, new Random(1));
        Assert.Equal(0, pet.X, 6);                      // ngoài tầm phát hiện: không đuổi
        ai.ForcedTarget = mob;
        for (int i = 0; i < 10; i++) ai.Update(pet, new[] { mob }, 0.1, new Random(1));
        Assert.True(pet.X > 1);
        ai.ForcedTarget = null; mob.X = 100;
        for (int i = 0; i < 100; i++) ai.Update(pet, new[] { mob }, 0.1, new Random(1));
        Assert.Equal(50, pet.CurrentHp);
    }

    private static CombatEntity RaisedPet(CombatWorld w, CombatEntity hero, List<CombatEntity> all)
    {
        w.AddCorpse(hero, CuongThiData.ByTier(1)!, 2, 0);
        Raise(w, hero, all, 2, 0);
        return w.PetOf(hero, "cuong_thi")!;
    }

    private static void Cast(CombatWorld w, CombatEntity hero, string id, CombatEntity? target = null)
    {
        hero.SkillCooldowns.Clear();
        Assert.True(w.TryCast(hero, Db.Skills[id], target, target?.X ?? hero.X, target?.Z ?? hero.Z, out _, out var err), err);
    }

    [Fact]
    public void PetSkills_NeedOwnPet()
    {
        var (w, hero, _, _) = World(thanPhap: 500);
        foreach (var id in new[] { "ngu_doc_08", "ngu_doc_09", "ngu_doc_11", "ngu_doc_12" })
        {
            hero.SkillLevels[id] = 1;
            Assert.False(w.TryCast(hero, Db.Skills[id], null, 0, 0, out _, out _));
        }
    }

    [Fact]
    public void ThoiThiTaKhi_RaisesPetBaseAttack_ByLevelAndOwnerThanPhap()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_09"] = 3;
        var pet = RaisedPet(w, hero, all);
        Assert.Equal(300, pet.GetEffectiveStats().NgoaiCong);
        Cast(w, hero, "ngu_doc_09");
        CombatTestKit.Run(w, hero, new[] { pet }, 1.0);
        Assert.Equal(300, pet.GetEffectiveStats().NgoaiCong);         // gồng 2s chưa xong
        CombatTestKit.Run(w, hero, new[] { pet }, 1.2);
        double tp = hero.GetEffectiveStats().ThanPhapTotal;
        double coef = 0.13 + 0.02 * 3 + Math.Floor(tp / 65) * 0.01;
        Assert.Equal(300 + Math.Floor(coef * 300), pet.GetEffectiveStats().NgoaiCong, 6);
        Assert.DoesNotContain(hero.Buffs.ActiveBuffs, b => b.Def.Id == "thoi_thi_ta_khi");
        // Thi triển lại: gỡ rồi gắn lại, không cộng dồn.
        Cast(w, hero, "ngu_doc_09");
        CombatTestKit.Run(w, hero, new[] { pet }, 2.2);
        Assert.Equal(300 + Math.Floor(coef * 300), pet.GetEffectiveStats().NgoaiCong, 6);
    }

    [Fact]
    public void AmTaHapHonKhi_DrainsPetIntoOwner_EverySecond()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_08"] = 1;                          // w = .03
        var pet = RaisedPet(w, hero, all);
        hero.CurrentHp = 50000;
        Cast(w, hero, "ngu_doc_08");
        CombatTestKit.Run(w, hero, new[] { pet }, 1.02, 0.01);
        Assert.Equal(50000 - 1500, pet.CurrentHp, 6);
        Assert.Equal(50000 + 1500, hero.CurrentHp, 6);
        CombatTestKit.Run(w, hero, new[] { pet }, 10, 0.01);
        Assert.Equal(50000 - 15000, pet.CurrentHp, 6);               // đúng 10 nhịp
        Assert.Equal(50000 + 15000, hero.CurrentHp, 6);
    }

    [Fact]
    public void TaDocCong_PetAura_PoisonsUpToTenEnemies()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_11"] = 1;
        hero.Potentials.NoiCong = 90;
        var pet = RaisedPet(w, hero, all);
        var mobs = Enumerable.Range(0, 12).Select(i => CombatTestKit.Dummy("m" + i, pet.X + 1 + i * 0.4, pet.Z)).ToList();
        var far = CombatTestKit.Dummy("far", pet.X + 9, pet.Z);
        all.AddRange(mobs); all.Add(far);
        foreach (var m in mobs) w.Register(m);
        w.Register(far);
        Cast(w, hero, "ngu_doc_11");
        CombatTestKit.Run(w, hero, new[] { pet }, 3.1);              // gồng 2s + 1 nhịp
        double per = (8 + 2) * (90 + JassCombatCurves.StartingPotential) + hero.GetEffectiveStats().DocSat;   // + Ot
        var hit = mobs.Where(m => m.CurrentHp < 1_000_000).ToList();
        Assert.Equal(10, hit.Count);
        Assert.All(hit, m => Assert.Equal(1_000_000 - per, m.CurrentHp, 6));
        Assert.Equal(1_000_000, far.CurrentHp);
    }

    [Fact]
    public void ThiBocThuat_DetonatesLowPet_AndDoublesCloud()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_05"] = 1;
        hero.Potentials.NoiCong = 90;
        var pet = RaisedPet(w, hero, all);
        var near = CombatTestKit.Dummy("near", pet.X + 3.5, pet.Z);     // trong 250wc3 nổ, ngoài khói 150wc3
        var inCloud = CombatTestKit.Dummy("in", pet.X + 1, pet.Z);
        all.Add(near); all.Add(inCloud); w.Register(near); w.Register(inCloud);
        var strikes = new List<StrikeRecord>();
        w.OnStrike += strikes.Add;

        pet.CurrentHp = pet.GetEffectiveStats().MaxHp * 0.21;            // >20%: không nổ
        Cast(w, hero, "ngu_doc_05", pet);
        Assert.NotNull(w.PetOf(hero, "cuong_thi"));
        Assert.Equal(1_000_000, near.CurrentHp);
        CombatTestKit.Run(w, hero, new[] { pet }, 10.5);
        double tick = (5 + 3) * (90 + JassCombatCurves.StartingPotential) + hero.GetEffectiveStats().DocSat;
        Assert.Equal(1_000_000 - 10 * tick, inCloud.CurrentHp, 6);

        inCloud.CurrentHp = 1_000_000; strikes.Clear();
        pet.CurrentHp = pet.GetEffectiveStats().MaxHp * 0.2;
        Cast(w, hero, "ngu_doc_05", pet);
        Assert.Null(w.PetOf(hero, "cuong_thi"));
        Assert.Empty(w.Corpses);
        Assert.True(near.CurrentHp < 1_000_000);                          // trúng vụ nổ
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 10.5);
        double blast = strikes.SelectMany(s => s.Hits).First(h => h.VictimId == "in").Damage;
        Assert.Equal(1_000_000 - blast - 10 * 2 * tick, inCloud.CurrentHp, 6);
    }

    private static CombatEntity Spawn(CombatWorld w, CombatEntity hero, string unit, int lv = 1)
    {
        var pet = CuongThiRules.Build(CuongThiData.ByUnit(unit)!, hero, lv, "pet_" + unit);
        pet.X = 0; pet.Z = 5;
        w.Register(pet);
        w.Summons.Add(pet);
        return pet;
    }

    [Fact]
    public void PetAttack_CaSauChua_HitsAround_Target_CreditedToOwner()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        var pet = Spawn(w, hero, "n004");
        var a = CombatTestKit.Dummy("a", 0, 7); var b = CombatTestKit.Dummy("b", 1.0, 7); var c = CombatTestKit.Dummy("c", 2.0, 7);
        all.AddRange(new[] { a, b, c }); foreach (var d in new[] { a, b, c }) w.Register(d);
        var killers = new List<string>();
        w.Sink.OnDamaged += (src, _, _, _) => killers.Add(src?.Id ?? "");
        w.OnPetAttack(pet, a);
        Assert.True(a.CurrentHp < 1_000_000);
        Assert.True(b.CurrentHp < 1_000_000);          // trong 100wc3
        Assert.Equal(1_000_000, c.CurrentHp);           // ngoài 100wc3
        Assert.All(killers, k => Assert.Equal(hero.Id, k));
    }

    [Fact]
    public void PetAttack_KiemVuong_ThreeHits_EveryPoint3s()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        var pet = Spawn(w, hero, "n00B");
        var a = CombatTestKit.Dummy("a", 0, 7); all.Add(a); w.Register(a);
        int hits = 0;
        w.OnStrike += r => hits += r.Hits.Count(h => h.VictimId == "a");
        w.OnPetAttack(pet, a);
        Assert.Equal(0, hits);
        CombatTestKit.Run(w, hero, new[] { a }, 0.31, 0.01);
        Assert.Equal(1, hits);
        CombatTestKit.Run(w, hero, new[] { a }, 0.65, 0.01);
        Assert.Equal(3, hits);
    }

    [Fact]
    public void PetAttack_ThucNhanThao_Poison_WithThiLietMultiplier()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_12"] = 4;
        var pet = Spawn(w, hero, "n006");
        var a = CombatTestKit.Dummy("a", 0, 7); all.Add(a); w.Register(a);
        double baseDmg = pet.GetEffectiveStats().NgoaiCong, ot = hero.GetEffectiveStats().DocSat;
        w.OnPetAttack(pet, a);
        var dot = a.Buffs.ActiveBuffs.Single(x => x.Def.Id == "dot_cuong_thi_n006");
        Assert.Equal(baseDmg * 3 + ot, dot.Def.TickDamage, 6);
        Assert.Equal(3, dot.Def.Duration);
        Assert.Equal(1_000_000, a.CurrentHp);           // zF5 không có sát thương trực tiếp

        pet.Buffs.Apply(new BuffDefinition { Id = CuongThiAttacks.ThiLietBuffId, Duration = 30 }, hero.Id);
        var b = CombatTestKit.Dummy("b", 0, 7); all.Add(b); w.Register(b);
        w.OnPetAttack(pet, b);
        var dot2 = b.Buffs.ActiveBuffs.Single(x => x.Def.Id == "dot_cuong_thi_n006");
        Assert.Equal((baseDmg * 3 + ot) * (1.12 + 0.03 * 4), dot2.Def.TickDamage, 6);
    }

    [Fact]
    public void PetAttack_OanHon_ScalesWithOwnerSkillAndThoiThi()
    {
        var (w, hero, _, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_10"] = 1;
        var pet = new CombatEntity { Id = "oh", UnitTypeId = "n003", PetKind = "cuong_thi", OwnerId = hero.Id };
        Assert.Equal(3.0 * 1.5, CuongThiAttacks.OanHonScale(pet, hero), 9);
        pet.Buffs.Apply(new BuffDefinition { Id = CuongThiAttacks.ThoiThiBuffId, Duration = 300, PetAttackBonusPct = 0.2 }, hero.Id);
        Assert.Equal(3.0 * 1.5 * 1.2, CuongThiAttacks.OanHonScale(pet, hero), 9);
        Assert.Equal(21, CuongThiAttacks.ByUnit.Count);
    }

    [Fact]
    public void TaLinhDaiPhap_SummonsOanHon_InPetSlot()
    {
        var (w, hero, all, notes) = World(thanPhap: 500, l6: 2);
        hero.SkillLevels["ngu_doc_10"] = 3;
        hero.FacingDeg = 0;
        Cast(w, hero, "ngu_doc_10");
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        var oh = w.PetOf(hero, "cuong_thi");
        Assert.NotNull(oh);
        Assert.Equal("n003", oh!.UnitTypeId);
        Assert.Equal(500000 + 40000 * 3, oh.GetEffectiveStats().MaxHp);
        Assert.Equal(oh.GetEffectiveStats().MaxHp, oh.CurrentHp);
        Assert.Equal(70, oh.GetEffectiveStats().NgoaiPhong, 6);
        Assert.Equal(0.12, oh.GetEffectiveStats().MienDichPct, 6);
        Assert.Equal(hero.X + 200 / 64.0, oh.X, 6);
        Cast(w, hero, "ngu_doc_10");
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.Contains("Cương thi đang được triệu hồi!", notes);
        Assert.Single(w.Summons, s => s.UnitTypeId == "n003");
    }

    [Fact]
    public void VoThienMaCong_SummonsInvulnerableThiVuong_For15s_WithPotentialPoison()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_13"] = 2;
        hero.Potentials.SucManh = 10; hero.Potentials.NoiCong = 20; hero.Potentials.GanCot = 30;
        Cast(w, hero, "ngu_doc_13");
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 3.1);
        var qv = w.PetOf(hero, "quy_vuong");
        Assert.NotNull(qv);
        Assert.True(qv!.Invulnerable);
        var mob = CombatTestKit.Dummy("m", qv.X + 1, qv.Z); mob.IsStaticDummy = false; all.Add(mob); w.Register(mob);
        w.OnPetAttack(qv, mob);
        double per = (40 + 10 * 2) * (10 + 500 + 20 + 30 + 4 * JassCombatCurves.StartingPotential) + hero.GetEffectiveStats().DocSat;
        Assert.Equal(1_000_000 - per * 1.5, mob.CurrentHp, 6);      // zz3: ×1.5 với quái thường
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 15);
        Assert.Null(w.PetOf(hero, "quy_vuong"));
        Assert.Empty(w.Corpses);
    }

    [Fact]
    public void DeadSealableBoss_LeavesCorpseFor90s_OtherMobsFor1_6s()
    {
        Assert.Equal(18, CuongThiData.SealTiers.Length);
        Assert.All(CuongThiData.SealTiers, t => Assert.Equal(90, CuongThiRules.CorpseSecondsAfterDeath(t.Unit)));
        Assert.Equal(1.6, CuongThiRules.CorpseSecondsAfterDeath("n00Z"));
        Assert.Equal(1.6, CuongThiRules.CorpseSecondsAfterDeath("n002")); // Cương Thi có xác riêng (Corpses), không qua đường này
    }

    [Theory]
    [InlineData(87, true)]    // gồng 1,5s xong ở giây 88,5: xác còn
    [InlineData(89.5, false)] // gồng xong ở giây 91: xác đã tan
    public void PhongMaTaChu_SealsBossOnlyWhileCorpseLasts_OncePerCorpse(double castAt, bool sealedOk)
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_14"] = 10;
        var granted = new List<int>();
        w.GrantThiPhu = (_, t) => granted.Add(t);
        var boss = CombatTestKit.Dummy("b", 2, 0); boss.UnitTypeId = "n03X"; boss.CurrentHp = 0;
        boss.DeathCorpseTimer = CuongThiRules.CorpseSecondsAfterDeath("n03X");
        all.Add(boss); w.Register(boss);
        boss.Tick(castAt);
        for (int i = 0; i < 2; i++)
        {
            hero.SkillCooldowns.Clear();
            Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, 2, 0, out _, out var err), err);
            for (int k = 0; k < 16; k++) { boss.Tick(0.1); CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 0.1); }
        }
        Assert.Equal(sealedOk ? new[] { 3 } : Array.Empty<int>(), granted);
        Assert.Equal(0, boss.DeathCorpseTimer);                  // phong ấn xong hoặc hết giờ: xác biến mất
    }

    [Theory]
    [InlineData(0, 2, 0, 3)]      // chưa có Mật Tịch Cao Cấp: xác Cương Thi vô ích dù nằm đúng điểm nhắm, vẫn lấy boss
    [InlineData(10, 2, 0, 1)]     // cả hai lấy được: xác Cương Thi gần điểm nhắm hơn
    [InlineData(10, 3, 0, 3)]     // cả hai lấy được: xác boss gần điểm nhắm hơn
    public void PhongMaTaChu_PetCorpseNextToBoss_DoesNotBlockTheBoss(int rl, double aimX, double aimZ, int expectedTier)
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_14"] = 2;
        hero.MatTichCaoCapLevel = rl;
        var granted = new List<int>();
        w.GrantThiPhu = (_, t) => granted.Add(t);
        w.Corpses.Add(new Corpse { Id = "c", OwnerId = hero.Id, UnitId = "n002", X = 2, Z = 0, Remaining = 90, FromPet = true });
        var boss = CombatTestKit.Dummy("b", 3, 0); boss.UnitTypeId = "n03X"; boss.CurrentHp = 0; boss.DeathCorpseTimer = 90;
        all.Add(boss); w.Register(boss);
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, aimX, aimZ, out _, out var err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.Equal(new[] { expectedTier }, granted);
    }

    [Fact]
    public void PhongMaTaChu_LevelTooLow_KeepsBossCorpse()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_14"] = 1;                      // Hoàng Hổ Vương cần cấp 2
        w.GrantThiPhu = (_, _) => Assert.Fail("không được trao Thi Phù");
        var boss = CombatTestKit.Dummy("b", 2, 0); boss.UnitTypeId = "n03X"; boss.CurrentHp = 0; boss.DeathCorpseTimer = 90;
        all.Add(boss); w.Register(boss);
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, 2, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.False(boss.CorpseSealed);
        Assert.True(boss.DeathCorpseTimer > 80);
    }

    [Fact]
    public void PhongMaTaChu_SealsBossCorpse_AndDeadPet_IntoThiPhu()
    {
        var (w, hero, all, notes) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_14"] = 1;
        var granted = new List<int>();
        w.GrantThiPhu = (_, t) => granted.Add(t);
        var boss = CombatTestKit.Dummy("b", 2, 0); boss.UnitTypeId = "n03X"; boss.CurrentHp = 0; boss.DeathCorpseTimer = CuongThiRules.CorpseSeconds; all.Add(boss); w.Register(boss);
        // Hoàng Hổ Vương cần cấp 2.
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, 2, 0, out _, out var err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.Empty(granted);
        hero.SkillLevels["ngu_doc_14"] = 2; hero.SkillCooldowns.Clear();
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, 2, 0, out _, out err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.Equal(new[] { 3 }, granted);
        Assert.True(boss.CorpseSealed);
        Assert.Equal(0, boss.DeathCorpseTimer);
        Assert.Contains("Nhận được 1 Thi Phù!", notes);

        // Cương Thi chết để lại xác; rl 10 → 100% ra Thi Phù cùng bậc.
        var pet = RaisedPet(w, hero, all);
        pet.CurrentHp = 0;
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 0.1);
        var corpse = Assert.Single(w.Corpses);
        Assert.True(corpse.FromPet);
        hero.MatTichCaoCapLevel = 10; hero.SkillCooldowns.Clear();
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, corpse.X, corpse.Z, out _, out err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.Equal(new[] { 3, 1 }, granted);
        Assert.Empty(w.Corpses);

        w.HasBagSpace = _ => false;
        boss.CorpseSealed = false; boss.DeathCorpseTimer = CuongThiRules.CorpseSeconds; hero.SkillCooldowns.Clear();
        Assert.True(w.TryCast(hero, Db.Skills["ngu_doc_14"], null, 2, 0, out _, out err), err);
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 1.6);
        Assert.Contains("Hành trang không đủ chỗ trống.", notes);
        Assert.Equal(2, granted.Count);
    }

    [Fact]
    public void ThiLietMaCong_AuraSpeedsAlliesNearPet_NotFarOnes()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_12"] = 1;
        var pet = RaisedPet(w, hero, all);
        var near = CombatTestKit.Caster(pet.X + 5, pet.Z); near.Id = "ally_near"; all.Add(near); w.Register(near);
        var far = CombatTestKit.Caster(pet.X + 30, pet.Z); far.Id = "ally_far"; all.Add(far); w.Register(far);
        Cast(w, hero, "ngu_doc_12");
        CombatTestKit.Run(w, hero, new[] { pet, near, far }, 2.6);
        Assert.Contains(pet.Buffs.ActiveBuffs, b => b.Def.Id == "thi_liet_ma_cong");
        var aura = near.Buffs.ActiveBuffs.Single(b => b.Def.Id == "aura_thi_liet_ma_cong").Def.Modifiers;
        Assert.Equal(2, aura.Count);
        Assert.Contains(aura, m => m.Stat == StatKey.TocChayPct && Math.Abs(m.Value - 0.5) < 1e-9);
        Assert.Contains(aura, m => m.Stat == StatKey.TocDanhPct && Math.Abs(m.Value - 0.4) < 1e-9);
        Assert.DoesNotContain(far.Buffs.ActiveBuffs, b => b.Def.Id.StartsWith("aura_"));
        // Ra khỏi 900wc3 thì mất sau một nhịp làm mới.
        near.X = pet.X + 20;
        CombatTestKit.Run(w, hero, new[] { pet, near, far }, 0.6);
        Assert.DoesNotContain(near.Buffs.ActiveBuffs, b => b.Def.Id.StartsWith("aura_"));
    }

    [Fact]
    public void VoThienMaCong_ThiVuongVanishesWhenOwnerDies()
    {
        var (w, hero, all, _) = World(thanPhap: 500);
        hero.SkillLevels["ngu_doc_13"] = 1;
        Cast(w, hero, "ngu_doc_13");
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 3.1);
        Assert.NotNull(w.PetOf(hero, "quy_vuong"));
        hero.CurrentHp = 0;
        CombatTestKit.Run(w, hero, Array.Empty<CombatEntity>(), 0.1);
        Assert.Null(w.PetOf(hero, "quy_vuong"));
    }
}
