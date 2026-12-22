using System;
using System.Collections.Generic;
using System.IO;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class CoreTests
{
    [Fact]
    public void ElementMultipliers_MatchWikiExactly()
    {
        Assert.Equal(1.25, DamageCalculator.GetElementMultiplier(ElementType.Kim, ElementType.Moc));
        Assert.Equal(0.75, DamageCalculator.GetElementMultiplier(ElementType.Moc, ElementType.Kim));
        Assert.Equal(1.25, DamageCalculator.GetElementMultiplier(ElementType.Hoa, ElementType.Kim));
        Assert.Equal(1.15, DamageCalculator.GetElementMultiplier(ElementType.Thuy, ElementType.VoHe));
        Assert.Equal(0.10, DamageCalculator.GetElementMultiplier(ElementType.VoHe, ElementType.AmHe));
        Assert.Equal(0.50, DamageCalculator.GetElementMultiplier(ElementType.Kim, ElementType.AmHe));
        Assert.Equal(1.00, DamageCalculator.GetElementMultiplier(ElementType.QuangHe, ElementType.AmHe));
    }

    [Fact]
    public void VoCu_And_GiamSt_Formulas_DistinguishPoison()
    {
        var atk = new CombatStats { NgoaiCong = 100, DocSat = 100, PhaDichPct = 0.0, BaoKich = 0.0 };
        var def = new CombatStats { NgoaiPhong = 100, VoCuPct = 1.0, GiamStPhaiChiuPct = 1.0, NeTranh = 0.0 };

        // Physical: raw=100 * armor(100/200=0.5) * giamST(1/2=0.5) * voCu(1/2=0.5) = 12.5
        var phys = DamageCalculator.Calculate(atk, def, DamageKind.Physical, 0, 1.0, false, dodgeRoll: 0.99, critRoll: 0.99);
        Assert.False(phys.IsDodged);
        Assert.Equal(12.5, phys.FinalDamage);

        // Poison: ignores NgoaiPhong and GiamStPhaiChiuPct, ONLY applies VoCu (1/2) => 50
        var pois = DamageCalculator.Calculate(atk, def, DamageKind.Poison, 0, 1.0, false, dodgeRoll: 0.0, critRoll: 0.0);
        Assert.Equal(50.0, pois.FinalDamage);
    }

    [Fact]
    public void MienDich_CutsAllDamage_CappedAt999Permille()
    {
        var atk = new CombatStats { NgoaiCong = 1000, DocSat = 1000 };
        var def = new CombatStats { MienDichPct = 1.0, NeTranh = 0.0 };
        var phys = DamageCalculator.Calculate(atk, def, DamageKind.Physical, 0, 1.0, false, dodgeRoll: 0.99, critRoll: 0.99);
        Assert.Equal(1.0, phys.FinalDamage, 6);
        var pois = DamageCalculator.Calculate(atk, def, DamageKind.Poison, 0, 1.0, false, dodgeRoll: 0.99, critRoll: 0.99);
        Assert.Equal(1.0, pois.FinalDamage, 6);
    }

    [Fact]
    public void SpeedCaps_And_CastTimeFormula_MatchWiki()
    {
        var stats = new CombatStats { TocDanh = 999, TocChay = 999, IsMounted = false, TocDoXuatChieuPct = 1.0 };
        Assert.Equal(2.0, stats.EffectiveAttacksPerSecond); // cap 400 = 2.0/s
        Assert.Equal(522.0, stats.EffectiveMoveSpeed);      // unmounted cap
        Assert.Equal(0.5, stats.ComputeCastTime(1.0));      // 1 / (1 + 1.0)

        stats.IsMounted = true;
        Assert.Equal(840.0, stats.EffectiveMoveSpeed);      // mounted cap
        stats.IsDuongMonMountedWithoutKyThuat = true;
        Assert.Equal(640.0, stats.EffectiveMoveSpeed);      // Duong Mon cap pre-Ky Thuat
    }

    [Fact]
    public void PotentialCommands_AllocatePoints()
    {
        var pot = new PotentialStats { UnspentPoints = 8 };
        Assert.True(pot.TryAllocate("-sm", 4, out _));
        Assert.True(pot.TryAllocate("-gc", 4, out _));
        Assert.Equal(4, pot.SucManh);
        Assert.Equal(4, pot.GanCot);
        Assert.Equal(0, pot.UnspentPoints);
        Assert.False(pot.TryAllocate("-nc", 1, out _));
    }

    [Fact]
    public void PotentialCommands_CapEachStatAtHalfOfEarned()
    {
        // Map gốc zz1: cấp 10 = 40 điểm (qJ), trần mỗi thuộc tính 20 (qt).
        var pot = new PotentialStats { UnspentPoints = 40 };
        Assert.Equal(20, pot.PerStatCap);
        Assert.True(pot.TryAllocate("-sm", 30, out _));   // cắt còn 20
        Assert.Equal(20, pot.SucManh);
        Assert.Equal(20, pot.UnspentPoints);
        Assert.False(pot.TryAllocate("sm", 1, out _));    // đã chạm trần
        Assert.True(pot.TryAllocate("-gc", 20, out _));
        Assert.Equal(0, pot.UnspentPoints);
        pot.UnspentPoints += 4;                            // lên cấp: +4 điểm, trần +2
        Assert.Equal(22, pot.PerStatCap);
        Assert.True(pot.TryAllocate("-sm", 4, out _));
        Assert.Equal(22, pot.SucManh);
        Assert.Equal(2, pot.UnspentPoints);
        Assert.False(pot.TryAllocate("-xx", 1, out _));
    }

    [Fact]
    public void SkillLearning_EnforcesPrereqs_And_TranPhaiCS4()
    {
        var hero = new CombatEntity { Id = "p1", IsPlayer = true, SkillPoints = 10, ChuyenSinh = 0 };
        var sk1 = new SkillDefinition { Id = "tl_q", Name = "Đạt Ma Đao Pháp", Hotkey = "Q" };
        var sk2 = new SkillDefinition { Id = "tl_w", Name = "Kim Chung Tráo", Hotkey = "W", PrereqSkillId = "tl_q", PrereqLevel = 3 };
        var tp = new SkillDefinition { Id = "tl_tp", Name = "Dịch Cân Kinh", Hotkey = "T", IsTranPhai = true };

        Assert.False(hero.TryLearnSkill(sk2, out _));
        Assert.False(hero.TryLearnSkill(tp, out _));

        Assert.True(hero.TryLearnSkill(sk1, out _));
        Assert.True(hero.TryLearnSkill(sk1, out _));
        Assert.True(hero.TryLearnSkill(sk1, out _));
        Assert.True(hero.TryLearnSkill(sk2, out _));

        hero.ChuyenSinh = 4;
        Assert.True(hero.TryLearnSkill(tp, out _));
    }

    [Fact]
    public void Inventory_Equip_Socket_Enhance_And_Drops()
    {
        var catalog = new Dictionary<string, ItemDefinition>
        {
            ["wpn_dao_1"] = new()
            {
                Id = "wpn_dao_1", Name = "Thiếu Lâm Giới Đao", Slot = EquipSlot.Weapon, MaxSockets = 2,
                BaseModifiers = { new StatModifier("item", StatKey.NgoaiCong, 100) }
            },
            ["gem_atk_1"] = new()
            {
                Id = "gem_atk_1", Name = "Hồng Bảo Thạch Cấp 1", IsGem = true,
                BaseModifiers = { new StatModifier("gem", StatKey.NgoaiCong, 25) }
            }
        };

        var hero = new CombatEntity { Id = "p1", Level = 10 };
        var inv = new Inventory { Silver = 1000 };
        inv.AddItem("wpn_dao_1", 1, stackable: false);
        inv.AddItem("gem_atk_1", 1);

        string instId = inv.Bag[0].InstanceId;
        Assert.True(inv.TryEquip(instId, hero, catalog, out _));
        Assert.True(inv.TryEnhance(instId, 200, out _));
        Assert.True(inv.TrySocketGem(instId, "gem_atk_1", catalog, out _));

        var mods = inv.CollectEquipmentModifiers(catalog);
        // 100 * 1.08 (enhance +1) + 25 (gem) = 133
        double totalAtk = 0;
        foreach (var m in mods) if (m.Stat == StatKey.NgoaiCong) totalAtk += m.Value;
        Assert.Equal(133.0, totalAtk, precision: 2);

        var dt = new DropTable { Id = "t1", MinSilver = 10, MaxSilver = 20, Entries = { new DropEntry { ItemId = "gem_atk_1", BaseChance = 1.0 } } };
        var (silver, items) = dt.Roll(0, new Random(42));
        Assert.InRange(silver, 10, 20);
        Assert.Single(items);
    }

    [Fact]
    public void Progression_HoaCanh_ChuyenSinh_KinhMach_Flow()
    {
        var hero = new CombatEntity { Id = "p1", Level = 99 };
        var prog = new ProgressionState();
        var inv = new Inventory();

        // Level up to 100
        prog.AddExp(hero, ProgressionState.ExpRequiredForLevel(99), out int gained);
        Assert.Equal(100, hero.Level);
        Assert.Equal(1, gained);

        // Lv100 XP converts to HoaCanhExp at 100:1; a converted amount of 1 is dropped (Vs7).
        prog.AddExp(hero, 199, out _);
        Assert.Equal(0, prog.HoaCanhExp);
        prog.AddExp(hero, 1_000_099, out _);
        Assert.Equal(10000, prog.HoaCanhExp);
        Assert.True(prog.TryAdvanceHoaCanh(hero, inv, out _));
        Assert.Equal(1, prog.HoaCanhMeridian);

        // Chuyen Sinh 1 -> reset to Lv40, +8 Kinh Mach points
        Assert.True(prog.TryChuyenSinh(hero, ChuyenSinhPath.Long, out _));
        Assert.Equal(1, prog.ChuyenSinh);
        Assert.Equal(40, hero.Level);
        Assert.Equal(8, prog.KinhMachPoints);

        // Upgrade Kinh Mach acupoint chain: Đốc Mạch -> Chí Dương -> Bách Hội
        Assert.True(prog.TryUpgradeAcupoint("doc_1", out _));
        Assert.True(prog.TryUpgradeAcupoint("doc_2", out _));
        Assert.True(prog.TryUpgradeAcupoint("doc_3", out _));
        Assert.Equal(5, prog.KinhMachPoints);
    }

    [Fact]
    public void SaveSystem_RoundTrip_And_RotatingBackups()
    {
        string tmpDir = Path.Combine(Path.GetTempPath(), "vlkt_test_saves_" + Guid.NewGuid().ToString("N")[..6]);
        try
        {
            var save = new CharacterSaveData
            {
                PlayerId = "player_test",
                CharacterName = "TieuPhong",
                SectId = "thieu_lam",
                Level = 55,
                Potentials = new PotentialStats { SucManh = 80, GanCot = 40 }
            };
            SaveSystem.SaveWithBackup(tmpDir, save);
            save.Level = 56;
            SaveSystem.SaveWithBackup(tmpDir, save);

            var loaded = SaveSystem.LoadPlayerSave(tmpDir, "player_test");
            Assert.NotNull(loaded);
            Assert.Equal(56, loaded!.Level);
            Assert.Equal(80, loaded.Potentials.SucManh);
            Assert.True(File.Exists(Path.Combine(tmpDir, "player_test", "character.bak1.json")));
        }
        finally
        {
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
        }
    }

    [Fact]
    public void MapSpawns_And_Models_MatchOriginalMapAndExistOnDisk()
    {
        string rawDir = TestPaths.RawDir;
        string wsPath = Path.Combine(rawDir, "world-spawns.json");
        string catPath = Path.Combine(rawDir, "mob-catalog.json");
        string umPath = Path.Combine(rawDir, "unit-models.json");
        if (!File.Exists(wsPath)) return;

        using var wsDoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(wsPath));
        var npcs = wsDoc.RootElement.GetProperty("npcs");
        var creeps = wsDoc.RootElement.GetProperty("worldCreeps");
        var bosses = wsDoc.RootElement.GetProperty("worldBosses");

        Assert.Equal(208, npcs.GetArrayLength());
        Assert.Equal(1138, creeps.GetArrayLength());
        // worldBosses = 54 pre-placed (iroz) + 41 timed/event bosses placed via VbN/CreateUnit(Rect|VBE) (extract-map-spawns.mjs)
        Assert.Equal(95, bosses.GetArrayLength());
        var counts = wsDoc.RootElement.GetProperty("counts");
        Assert.Equal(54, counts.GetProperty("irozBosses").GetInt32());
        Assert.Equal(41, counts.GetProperty("timedWorldBosses").GetInt32());
        Assert.Equal(bosses.GetArrayLength(),
            counts.GetProperty("irozBosses").GetInt32() + counts.GetProperty("timedWorldBosses").GetInt32());
        int timed = 0;
        foreach (var b in bosses.EnumerateArray())
            if (b.TryGetProperty("source", out _)) timed++; // timed bosses carry a source tag (VbN / CreateUnit_Rect / ...)
        Assert.Equal(41, timed);

        // Every NPC must be neutral_passive (never hostile)
        foreach (var npc in npcs.EnumerateArray())
            Assert.Equal("neutral_passive", npc.GetProperty("owner").GetString());

        // Verify exact zLS boss formula (n03B Diêu Lập Thành: pU=3 -> atk=195, py=1 -> hp=60000)
        using var catDoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(catPath));
        var dieuLapThanh = catDoc.RootElement.GetProperty("n03B");
        Assert.Equal(60000, dieuLapThanh.GetProperty("maxHp").GetDouble());
        Assert.Equal(195, dieuLapThanh.GetProperty("attack").GetDouble());
        Assert.True(dieuLapThanh.GetProperty("isBoss").GetBoolean());

        // Verify exact z85 creep CS/Level decoding (n018 Sơn Tặc rawLevel=124 -> CS1 Lv72)
        var sonTac = catDoc.RootElement.GetProperty("n018");
        Assert.Equal(1, sonTac.GetProperty("chuyenSinh").GetInt32());
        Assert.Equal(72, sonTac.GetProperty("level").GetInt32());

        // Verify 100% of worldCreeps and worldBosses resolve to an existing .glb on disk
        using var umDoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(umPath));
        string modelsDir = Path.Combine(rawDir, "models");
        foreach (var sp in creeps.EnumerateArray().Concat(bosses.EnumerateArray()))
        {
            string uid = sp.GetProperty("unitId").GetString()!;
            Assert.True(umDoc.RootElement.TryGetProperty(uid, out var meta), $"Missing unit-models.json entry for {uid}");
            string glb = meta.GetProperty("glb").GetString()!;
            Assert.True(File.Exists(Path.Combine(modelsDir, glb)), $"Missing GLB file for {uid}: {glb}");
        }
    }

    [Fact]
    public void MobAi_StaticDummy_DoesNotChaseOrAttack()
    {
        var dummy = new CombatEntity
        {
            Id = "coc_go", UnitTypeId = "n0FN", IsStaticDummy = true, Team = 1,
            X = 0, Z = 0, HomeX = 0, HomeZ = 0,
            BaseStats = new CombatStats { MaxHp = 960000000, NgoaiCong = 65 },
            CurrentHp = 960000000
        };
        var player = new CombatEntity
        {
            Id = "p1", IsPlayer = true, Team = 0, X = 1.5, Z = 0,
            BaseStats = new CombatStats { MaxHp = 1000 }, CurrentHp = 1000
        };
        var ai = new MobAiController();
        ai.Update(dummy, new[] { player }, 1.0, new Random(1));
        Assert.Equal(1000, player.CurrentHp);
        Assert.Equal(0, dummy.X);
        Assert.Equal(MobAiState.Idle, ai.State);
    }

    [Fact]
    public void DebugLoadout_Level100_AllSectsAndBranches_MaxSkillsAndFullItems()
    {
        string contentDir = TestPaths.ContentDir;
        var content = ContentDatabase.LoadFromDirectory(contentDir);
        Assert.Equal(10, content.Sects.Count);

        var entity = new CombatEntity { Id = "debug_p1", IsPlayer = true };
        var inv = new Inventory();
        var prog = new ProgressionState();

        foreach (var sect in content.Sects.Values)
        {
            foreach (var branch in sect.Branches)
            {
                bool ok = DebugLoadout.ApplyDebugLevel100(entity, inv, prog, content, sect.Id, branch.Id, out string summary);
                Assert.True(ok, summary);
                Assert.Equal(100, entity.Level);
                Assert.Equal(4, entity.ChuyenSinh);
                Assert.Equal(sect.Id, entity.SectId);
                Assert.Equal(branch.Id, entity.Branch);
                Assert.Equal(sect.Element, entity.BaseStats.Element);

                // Every skill of this branch (including Trấn Phái and Khinh Công) must be maxed to MaxLevel
                var expectedIds = new HashSet<string>(branch.SkillIds);
                if (content.Skills.ContainsKey($"{sect.Id}_c")) expectedIds.Add($"{sect.Id}_c");
                var branchSkills = expectedIds.Select(id => content.Skills[id]).ToList();
                Assert.True(branchSkills.Count >= 10, $"nhánh {sect.Id}:{branch.Id} cần ít nhất 10 kỹ năng");
                foreach (var sk in branchSkills)
                {
                    Assert.True(entity.SkillLevels.TryGetValue(sk.Id, out int lv), $"Missing skill {sk.Id}");
                    Assert.Equal(sk.MaxLevel, lv);
                }
                // No stale skills from previously tested sects or sibling branches
                Assert.Equal(branchSkills.Count, entity.SkillLevels.Count);

                // All essential equipment slots must be equipped
                Assert.True(inv.Equipped.ContainsKey(EquipSlot.Weapon));
                Assert.True(inv.Equipped.ContainsKey(EquipSlot.Armor));
                // Thú cưỡi để trong túi: nhân vật debug đi bộ đúng tốc gốc (280 + bị động, trần 522), cưỡi khi cần.
                Assert.False(inv.Equipped.ContainsKey(EquipSlot.Mount));
                Assert.Contains(inv.Bag, b => b.ItemId == "mount_tuyet_anh");
                double runSpeed = entity.GetEffectiveStats().EffectiveMoveSpeed;
                Assert.InRange(runSpeed, JassCombatCurves.HeroBaseMoveSpeed, 522.0);
                Assert.True(inv.Equipped.ContainsKey(EquipSlot.KimXaCloak));
                Assert.True(inv.Equipped.ContainsKey(EquipSlot.KimXaBoots));
                Assert.True(inv.Equipped.ContainsKey(EquipSlot.KimXaBadge));
                Assert.Equal(DebugLoadout.DebugEnhanceLevel, inv.Equipped[EquipSlot.Weapon].EnhanceLevel);
                Assert.Equal(3, inv.Equipped[EquipSlot.Weapon].SocketedGems.Count);
                Assert.False(entity.BaseStats.IsMounted);

                // Essential consumables, gems, and progression materials in bag
                Assert.Contains(inv.Bag, i => i.ItemId == "pot_hp_1" && i.Quantity == 99);
                Assert.Contains(inv.Bag, i => i.ItemId == "pot_mp_1" && i.Quantity == 99);
                Assert.Contains(inv.Bag, i => i.ItemId == "gem_hong_1" && i.Quantity >= 10);
                Assert.Contains(inv.Bag, i => i.ItemId == "gem_lam_1" && i.Quantity >= 10);
                Assert.Contains(inv.Bag, i => i.ItemId == "mat_linh_phach" && i.Quantity >= 20);
                Assert.Contains(inv.Bag, i => i.ItemId == "mat_tay_tam_1" && i.Quantity >= 20);
                Assert.Contains(inv.Bag, i => i.ItemId == "mat_luyen_lo_1" && i.Quantity >= 20);

                var eff = entity.GetEffectiveStats();
                Assert.Equal(eff.MaxHp, entity.CurrentHp, precision: 2);
                Assert.Equal(eff.MaxMp, entity.CurrentMp, precision: 2);
            }
        }
    }
}

public class UiTextTests
{
    private static ContentDatabase Load() => ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Fact]
    public void Number_UsesDotThousandsSeparator()
    {
        Assert.Equal("1.234.567", UiTextFormatter.Number(1234567));
        Assert.Equal("0", UiTextFormatter.Number(0));
        Assert.Equal("100.000", UiTextFormatter.Number(100000));
    }

    [Fact]
    public void EverySectBranchAndDungeon_HasDisplayName_NotRawId()
    {
        var c = Load();
        Assert.NotEmpty(c.Sects);
        foreach (var s in c.Sects.Values)
        {
            Assert.Equal(s.Name, UiTextFormatter.Sect(c, s.Id));
            Assert.DoesNotContain("_", UiTextFormatter.Sect(c, s.Id));
            foreach (var b in s.Branches)
            {
                var name = UiTextFormatter.Branch(c, s.Id, b.Id);
                Assert.False(string.IsNullOrWhiteSpace(name));
                Assert.DoesNotContain("_", name);
            }
        }
        foreach (var d in c.Dungeons.Values)
            Assert.DoesNotContain("_", UiTextFormatter.Dungeon(c, d.Id));
    }

    [Fact]
    public void EverySectHomeZone_HasDisplayName()
    {
        var c = Load();
        foreach (var s in c.Sects.Values)
            Assert.NotEqual("Vùng chưa rõ", UiTextFormatter.Zone(s.HomeZoneId));
    }

    [Fact]
    public void UnknownIds_DoNotLeakRawId()
    {
        var c = Load();
        Assert.DoesNotContain("zzz_unknown", UiTextFormatter.Zone("zzz_unknown"));
        Assert.DoesNotContain("zzz_unknown", UiTextFormatter.Sect(c, "zzz_unknown"));
        Assert.DoesNotContain("zzz_unknown", UiTextFormatter.Dungeon(c, "zzz_unknown"));
    }

    [Fact]
    public void CombatPower_MatchesLegacyFormula()
    {
        var st = new CombatStats { MaxHp = 1000, NgoaiCong = 100, NoiKich = 50, NgoaiPhong = 20, NoiPhong = 10 };
        // 1000*0.12 + 150*3.5 + 30*12 + 2*2500 = 120 + 525 + 360 + 5000
        Assert.Equal(6005, CombatPowerCalculator.Calculate(st, 2));
    }
}

public class FrontEndLogicTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("A", false)]
    [InlineData("Hi", true)]
    [InlineData("Hiệp Khách", true)]
    [InlineData("Tên quá dài vượt mười sáu ký tự", false)]
    [InlineData("a  b", false)]
    [InlineData("a<b>", false)]
    public void NameValidator_Rules(string name, bool ok)
        => Assert.Equal(ok, CharacterNameValidator.Validate(name) == null);

    [Theory]
    [InlineData("26.12.34.56", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("", false)]
    [InlineData("abc", false)]
    [InlineData("26.12.34", false)]
    [InlineData("999.1.1.1", false)]
    public void HostAddressValidator_Rules(string ip, bool ok)
        => Assert.Equal(ok, HostAddressValidator.Validate(ip) == null);

    [Fact]
    public void SaveSlotCatalog_ListsAndArchives()
    {
        string root = Path.Combine(Path.GetTempPath(), "vlkt_slots_" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveSystem.SaveWithBackup(root, new CharacterSaveData { PlayerId = "abc", CharacterName = "Abc", SectId = "thieu_lam", Level = 7 });
            Directory.CreateDirectory(Path.Combine(root, "_deleted_old"));
            var list = SaveSlotCatalog.List(root);
            Assert.Single(list);
            Assert.Equal(7, list[0].Level);
            Assert.True(SaveSlotCatalog.Archive(root, "abc"));
            Assert.Empty(SaveSlotCatalog.List(root));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}

public class HotbarLayoutTests
{
    private static List<SkillDefinition> Skills() => new()
    {
        new SkillDefinition { Id = "a", Hotkey = "Q" },
        new SkillDefinition { Id = "b", Hotkey = "W" },
        new SkillDefinition { Id = "c", Hotkey = "E" },
    };
    private static readonly string[] Slots = { "Q", "W", "E", "R" };

    [Fact]
    public void Default_UsesSkillHotkey()
    {
        var h = new HotbarLayout();
        Assert.Equal("a", h.Resolve("Q", Skills()));
        Assert.Null(h.Resolve("R", Skills()));
    }

    [Fact]
    public void Assign_SwapsWithPreviousOccupant()
    {
        var h = new HotbarLayout();
        h.Assign("W", "a", Skills(), Slots);
        Assert.Equal("a", h.Resolve("W", Skills()));
        Assert.Equal("b", h.Resolve("Q", Skills()));
    }

    [Fact]
    public void Assign_ToEmptySlot_LeavesSourceEmpty()
    {
        var h = new HotbarLayout();
        h.Assign("R", "c", Skills(), Slots);
        Assert.Equal("c", h.Resolve("R", Skills()));
        Assert.Null(h.Resolve("E", Skills()));
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        string path = Path.Combine(Path.GetTempPath(), "vlkt_hotbar_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var h = new HotbarLayout();
            h.Assign("R", "c", Skills(), Slots);
            h.Save(path);
            Assert.Equal("c", HotbarLayout.Load(path).Resolve("R", Skills()));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}

public class DungeonMechanicsTests
{
    private static ContentDatabase Load() => ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Fact]
    public void EveryDungeon_HasValidZoneCoordinatesAndStages()
    {
        var c = Load();
        Assert.Equal(15, c.Dungeons.Count);
        foreach (var d in c.Dungeons.Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(d.ZoneId));
            Assert.NotEqual("Vùng chưa rõ", UiTextFormatter.Zone(d.ZoneId));
            Assert.True(Math.Abs(d.EntryX) > 1.0 || Math.Abs(d.EntryZ) > 1.0, $"Dungeon {d.Id} missing real entry coordinates");

            var normal = new DungeonInstance(d, DungeonDifficulty.Normal);
            var hell = new DungeonInstance(d, DungeonDifficulty.Hell);
            Assert.NotEmpty(normal.ActiveStages);
            Assert.NotEmpty(hell.ActiveStages);
            Assert.True(hell.ActiveStages.Count >= normal.ActiveStages.Count);
        }
    }

    [Fact]
    public void TangKiem_FiltersHellStage_AndRunsWaveToBossFlow()
    {
        var c = Load();
        var def = c.Dungeons["tang_kiem"];
        Assert.Equal("tang_kiem_son_trang", def.ZoneId);

        var normal = new DungeonInstance(def, DungeonDifficulty.Normal);
        var hell = new DungeonInstance(def, DungeonDifficulty.Hell);
        Assert.Equal(7, normal.ActiveStages.Count); // 7 ải Thường (Sơn Môn..Kiếm Chủng)
        Assert.Equal(8, hell.ActiveStages.Count);   // + Ải 8 Địa Ngục CS10 (Hạo Hãn Kiếm Tôn)
        Assert.NotEqual(normal.InstanceId, hell.InstanceId);

        normal.BeginCurrentStage(3);
        Assert.Equal(3, normal.RemainingWaveMobs);
        Assert.False(normal.BossSpawned);
        Assert.False(normal.RecordWaveMobKilled());
        Assert.False(normal.RecordWaveMobKilled());
        Assert.True(normal.RecordWaveMobKilled());
        Assert.True(normal.BossSpawned);
        Assert.Equal(0, normal.RemainingWaveMobs);

        for (int i = 0; i < 7; i++)
        {
            Assert.False(normal.IsCompleted);
            Assert.True(normal.CompleteCurrentStage());
        }
        Assert.True(normal.IsCompleted);
        Assert.Null(normal.CurrentStage);
    }

    [Fact]
    public void All15Dungeons_MatchExactJassStageAndMobCounts()
    {
        var c = Load();
        // Tàng Kiếm: 7 Thường (Ải 1: 15 sống/20 giết, Ải 2: 30, Ải 3: 15, Ải 4: 4 Lư Hương, Ải 5: 5 Kiếm, Ải 6: 5 Rương, Ải 7: Kiếm Ma) + Ải 8 CS10
        var tk = c.Dungeons["tang_kiem"];
        Assert.Equal(15, tk.Stages[0].MobCount);
        Assert.Equal(20, tk.Stages[0].EffectiveMobKillTarget);
        Assert.Equal(30, tk.Stages[1].MobCount);
        Assert.Equal(15, tk.Stages[2].MobCount);
        Assert.Equal(4, tk.Stages[3].MobCount);
        Assert.Equal(5, tk.Stages[4].MobCount);

        // Tử Quang Các: 6 Thường + Ải 7 Địa Ngục CS9; Ải 2 Bá Kiều x3; Ải 3 & Ải 6 song Boss
        var tqc = c.Dungeons["tu_quang_cac"];
        Assert.Equal(6, new DungeonInstance(tqc, DungeonDifficulty.Normal, 1).ActiveStages.Count);
        Assert.Equal(7, new DungeonInstance(tqc, DungeonDifficulty.Hell, 9).ActiveStages.Count);
        Assert.Equal(3, tqc.Stages[1].EffectiveBossCount);
        Assert.Equal(2, tqc.Stages[2].EffectiveBossCount);
        Assert.Equal(2, tqc.Stages[5].EffectiveBossCount);

        // Thái Hư: 10 Thường / 12 CS7 / 15 CS8+, mỗi ải 40 quái, không có Boss
        var th = c.Dungeons["thai_hu"];
        Assert.Equal(10, new DungeonInstance(th, DungeonDifficulty.Normal, 0).ActiveStages.Count);
        Assert.Equal(12, new DungeonInstance(th, DungeonDifficulty.Hell, 7).ActiveStages.Count);
        Assert.Equal(15, new DungeonInstance(th, DungeonDifficulty.Hell, 8).ActiveStages.Count);
        Assert.All(th.Stages, s => { Assert.Equal(40, s.MobCount); Assert.False(s.HasAnyBoss); });

        // Sát Thủ Đường: 18 ải (ải thường 24 quái, ải 6/12/18 Boss + 10 adds)
        var std = c.Dungeons["sat_thu_duong"];
        Assert.Equal(18, std.Stages.Count);
        Assert.Equal(24, std.Stages[0].MobCount);
        Assert.Equal(10, std.Stages[5].MobCount);
        Assert.True(std.Stages[5].HasAnyBoss);

        // Yến Tiệc Long Môn: 7 đợt x 30 quái (đợt 7 kèm Lý Nguyên Khánh)
        var yt = c.Dungeons["yen_tiec_long_mon"];
        Assert.Equal(7, yt.Stages.Count);
        Assert.All(yt.Stages, s => Assert.Equal(30, s.MobCount));
        Assert.True(yt.Stages[6].HasAnyBoss);

        // Lương Sơn Bạc: 9 bước (CS5) / 10 (CS6) / 11 (CS7) / 13 (CS8+)
        var lsb = c.Dungeons["luong_son_bac"];
        Assert.Equal(9, new DungeonInstance(lsb, DungeonDifficulty.Normal, 5).ActiveStages.Count);
        Assert.Equal(10, new DungeonInstance(lsb, DungeonDifficulty.Normal, 6).ActiveStages.Count);
        Assert.Equal(11, new DungeonInstance(lsb, DungeonDifficulty.Normal, 7).ActiveStages.Count);
        Assert.Equal(13, new DungeonInstance(lsb, DungeonDifficulty.Hell, 8).ActiveStages.Count);

        // Quang Minh Đỉnh: 5 (CS7) / 9 (CS8-9) / 10 (CS10) / 11 (CS11+)
        var qmd = c.Dungeons["quang_minh_dinh"];
        Assert.Equal(5, new DungeonInstance(qmd, DungeonDifficulty.Normal, 7).ActiveStages.Count);
        Assert.Equal(9, new DungeonInstance(qmd, DungeonDifficulty.Normal, 8).ActiveStages.Count);
        Assert.Equal(10, new DungeonInstance(qmd, DungeonDifficulty.Normal, 10).ActiveStages.Count);
        Assert.Equal(11, new DungeonInstance(qmd, DungeonDifficulty.Hell, 11).ActiveStages.Count);

        // Cửu Tầng Yêu Tháp: 9 tầng thuần Boss Rush (0 quái)
        var ct = c.Dungeons["cuu_tang_yeu_thap"];
        Assert.Equal(9, ct.Stages.Count);
        Assert.All(ct.Stages, s => { Assert.Equal(0, s.MobCount); Assert.True(s.HasAnyBoss); });

        // Tây Hạ Nhất Phẩm Đường: 5 ải, ải 1 16/30 Cao Thủ Tây Hạ, ải 2 3 Boss đồng thời
        var npd = c.Dungeons["nhat_pham_duong"];
        Assert.Equal(5, npd.Stages.Count);
        Assert.Equal(16, npd.Stages[0].MobCount);
        Assert.Equal(30, npd.Stages[0].EffectiveMobKillTarget);
        Assert.Equal(3, npd.Stages[1].EffectiveBossCount);

        // Thiên Môn Trận (5 ải) & Thư Viện Thạch Cổ (5 Thường / 6 CS7+)
        Assert.Equal(5, c.Dungeons["thien_mon_tran"].Stages.Count);
        Assert.Equal(5, new DungeonInstance(c.Dungeons["thu_vien_thach_co"], DungeonDifficulty.Normal, 4).ActiveStages.Count);
        Assert.Equal(6, new DungeonInstance(c.Dungeons["thu_vien_thach_co"], DungeonDifficulty.Hell, 7).ActiveStages.Count);
    }
}

public class StatLabelsTests
{
    [Fact]
    public void Name_IsVietnamese_ForEveryStatKey()
    {
        foreach (StatKey k in Enum.GetValues<StatKey>())
            Assert.NotEqual(k.ToString(), StatLabels.Name(k));
    }

    [Fact]
    public void Delta_FormatsFlatAndPercent()
    {
        Assert.Equal("+1.200", StatLabels.Delta(StatKey.MaxHp, 1200, false));
        Assert.Equal("−5", StatLabels.Delta(StatKey.NgoaiCong, -5, false));
        // Bạo kích là số thô như map gốc ("Bạo kích tăng 95").
        Assert.Equal("+95", StatLabels.Delta(StatKey.BaoKich, 95, false));
        Assert.Equal("+5%", StatLabels.Delta(StatKey.BaoKichPct, 0.05, false));
    }

    [Fact]
    public void Inventory_Move_Split_And_Sort_Bag()
    {
        var inv = new Inventory { MaxBagSlots = 4 };
        var a = new ItemInstance { ItemId = "a", Quantity = 10 };
        var b = new ItemInstance { ItemId = "b", Quantity = 1 };
        var c = new ItemInstance { ItemId = "c", Quantity = 1 };
        inv.Bag.AddRange(new[] { a, b, c });

        Assert.True(inv.TryMoveBagItem(a.InstanceId, 99, out _));
        Assert.Equal(a.InstanceId, inv.Bag[2].InstanceId);
        Assert.False(inv.TryMoveBagItem("missing", 0, out _));

        Assert.True(inv.TrySplitStack(a.InstanceId, 4, out _));
        Assert.Equal(6, a.Quantity);
        Assert.Equal(4, inv.Bag.Count);
        Assert.Equal(4, inv.Bag[3].Quantity);
        Assert.True(inv.TrySplitStack(a.InstanceId, 1, out _));
        Assert.Equal(8, inv.MaxBagSlots);
        Assert.Equal(5, a.Quantity);
        Assert.False(inv.TrySplitStack(b.InstanceId, 1, out _));          // không thể tách chồng 1

        var catalog = new Dictionary<string, ItemDefinition>
        {
            ["a"] = new() { Id = "a", Name = "A", Rarity = ItemRarity.Common },
            ["b"] = new() { Id = "b", Name = "B", Rarity = ItemRarity.Purple },
            ["c"] = new() { Id = "c", Name = "C", Slot = EquipSlot.Weapon, Rarity = ItemRarity.Green },
        };
        inv.SortBag(catalog);
        Assert.Equal("c", inv.Bag[0].ItemId);   // trang bị đứng trước
        Assert.Equal("b", inv.Bag[1].ItemId);   // rồi độ hiếm cao
    }
}
