using System.Collections.Generic;
using VLKT.Core;
using VLKT.Core.AutoPlay;
using Xunit;

namespace VLKT.Core.Tests;

public class AutoComboPlannerTests
{
    private static (SkillDefinition[] skills, AutoBranchPreset preset) MakeVoTongKit()
    {
        var thatBao = new SkillDefinition
        {
            Id = "that_bao", Name = "Thất Bảo Thần Chiếu", Cooldown = 2, ManaCost = 10,
            NoKhiGain = 1, Cast = new SkillCastSpec { Targeting = SkillTargeting.Self, NoKhiTickSeconds = 0.5 },
            Effects = new List<SkillEffectDef> { new() { Kind = SkillEffectKind.ApplyBuff, TargetTeam = TargetTeam.Self } }
        };
        var laHan = new SkillDefinition
        {
            Id = "la_han", Name = "La Hán Quyền", Cooldown = 3, ManaCost = 15, Range = 5,
            NoKhiCost = 1, ComboOpenSeconds = 4.0,
            Cast = new SkillCastSpec { Targeting = SkillTargeting.Unit },
            Effects = new List<SkillEffectDef> { new() { Kind = SkillEffectKind.Damage } }
        };
        var viDa = new SkillDefinition
        {
            Id = "vi_da", Name = "Vi Đà Quyền", Cooldown = 3, ManaCost = 15, Range = 5,
            NoKhiCost = 2, ComboOpenSeconds = 4.0, RequiresComboFrom = new List<string> { "la_han" },
            Cast = new SkillCastSpec { Targeting = SkillTargeting.Unit },
            Effects = new List<SkillEffectDef> { new() { Kind = SkillEffectKind.Damage } }
        };
        var daiTuDi = new SkillDefinition
        {
            Id = "dai_tu_di", Name = "Đại Tu Di Chưởng", Cooldown = 5, ManaCost = 20, Range = 5,
            NoKhiCost = 2, RequiresComboFrom = new List<string> { "vi_da" },
            Cast = new SkillCastSpec { Targeting = SkillTargeting.Unit },
            Effects = new List<SkillEffectDef> { new() { Kind = SkillEffectKind.Damage } }
        };
        var vanThu = new SkillDefinition
        {
            Id = "van_thu", Name = "Văn Thù Xuất Vân Thối", Cooldown = 3, ManaCost = 15, Range = 5,
            NoKhiCost = 2, ComboOpenSeconds = 4.0, RequiresComboFrom = new List<string> { "la_han" },
            Cast = new SkillCastSpec { Targeting = SkillTargeting.Unit },
            Effects = new List<SkillEffectDef> { new() { Kind = SkillEffectKind.AoE, Radius = 4 } }
        };
        var voAnh = new SkillDefinition
        {
            Id = "vo_anh", Name = "Vô Ảnh Cước", Cooldown = 5, ManaCost = 20, Range = 5,
            NoKhiCost = 3, RequiresComboFrom = new List<string> { "van_thu" },
            Cast = new SkillCastSpec { Targeting = SkillTargeting.Unit },
            Effects = new List<SkillEffectDef> { new() { Kind = SkillEffectKind.AoE, Radius = 4 } }
        };
        var buff = new SkillDefinition
        {
            Id = "buff_free", Name = "Buff", Cooldown = 30, ManaCost = 10,
            Cast = new SkillCastSpec { Targeting = SkillTargeting.Self },
            Effects = new List<SkillEffectDef>
            {
                new() { Kind = SkillEffectKind.ApplyBuff, TargetTeam = TargetTeam.Self, Buff = new BuffDefinition { Id = "b_free", Duration = 60 } }
            }
        };

        var preset = new AutoBranchPreset
        {
            Combos = new List<AutoComboPathDef>
            {
                new() { Path = new List<string> { "la_han", "van_thu", "vo_anh" }, When = "aoe>=3" },
                new() { Path = new List<string> { "la_han", "vi_da", "dai_tu_di" }, When = "single" },
            }
        };
        return (new[] { thatBao, laHan, viDa, daiTuDi, vanThu, voAnh, buff }, preset);
    }

    private static AutoEntityInfo Mob(string id, double x = 2, double z = 0)
        => new(id, id, 50, 0, 1000, 1000, false, false, true, x, z);

    [Fact]
    public void VoTong_NoKhi4_DoesNotOpen5CostCombo_UsesThatBao()
    {
        var (skills, preset) = MakeVoTongKit();
        var levels = new Dictionary<string, int>();
        foreach (var s in skills) levels[s.Id] = 10;
        var mob = Mob("m1");

        var snap = new AutoPlaySnapshot
        {
            NowSeconds = 10,
            CombatTimeSeconds = 10,
            Self = new AutoSelfState
            {
                Id = "p1", CurrentHp = 1000, MaxHp = 1000, CurrentMp = 1000, MaxMp = 1000,
                NoKhi = 4, MaxNoKhi = 10, IsAlive = true, CanCast = true,
                SkillLevels = levels,
                ActiveBuffs = new[] { new AutoBuffSnapshot("b_free", 50, false) }
            },
            BranchSkills = skills,
            SelectedTarget = mob,
            NearbyEnemies = new[] { mob },
        };

        // Không mở chuỗi 5 ô (1+2+2 = 5) khi mới có 4 ô -> tích nộ bằng Thất Bảo
        var comboOnly = AutoComboPlanner.Decide(snap, new AutoPlayConfig { Tier = AutoPlayTier.Combat }, preset, new AutoPlayState(), mob);
        Assert.Null(comboOnly);

        var intent = AutoPlayBrain.Decide(snap, new AutoPlayConfig { Tier = AutoPlayTier.Combat }, preset, new AutoPlayState());
        Assert.Equal("that_bao", intent.SkillId);
    }

    [Fact]
    public void VoTong_NoKhi5Single_GoesLaHanViDaDaiTuDi_AndNoKhi6Aoe3_GoesLaHanVanThuVoAnh()
    {
        var (skills, preset) = MakeVoTongKit();
        var levels = new Dictionary<string, int>();
        foreach (var s in skills) levels[s.Id] = 10;
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat };
        var mob1 = Mob("m1", 2, 0);

        // Nộ = 5, 1 mục tiêu -> mở La Hán
        var s1 = new AutoPlaySnapshot
        {
            NowSeconds = 10, CombatTimeSeconds = 10,
            Self = new AutoSelfState
            {
                Id = "p1", CurrentHp = 1000, MaxHp = 1000, CurrentMp = 1000, MaxMp = 1000,
                NoKhi = 5, MaxNoKhi = 10, IsAlive = true, CanCast = true, SkillLevels = levels,
                ActiveBuffs = new[] { new AutoBuffSnapshot("b_free", 50, false) }
            },
            BranchSkills = skills, SelectedTarget = mob1, NearbyEnemies = new[] { mob1 }
        };
        Assert.Equal("la_han", AutoComboPlanner.Decide(s1, cfg, preset, new AutoPlayState(), mob1)?.SkillId);

        // Cửa sổ La Hán đang mở, 1 mục tiêu -> chọn Vi Đà
        var s2 = new AutoPlaySnapshot
        {
            NowSeconds = 11, CombatTimeSeconds = 11,
            Self = new AutoSelfState
            {
                Id = "p1", CurrentHp = 1000, MaxHp = 1000, CurrentMp = 1000, MaxMp = 1000,
                NoKhi = 4, MaxNoKhi = 10, IsAlive = true, CanCast = true, SkillLevels = levels,
                ComboWindows = new Dictionary<string, (double, double)> { ["la_han"] = (10.2, 14.2) }
            },
            BranchSkills = skills, SelectedTarget = mob1, NearbyEnemies = new[] { mob1 }
        };
        Assert.Equal("vi_da", AutoComboPlanner.Decide(s2, cfg, preset, new AutoPlayState(), mob1)?.SkillId);

        // Cửa sổ Vi Đà đang mở -> Đại Tu Di thắng cả buff tự do đang thiếu!
        var s3 = new AutoPlaySnapshot
        {
            NowSeconds = 12, CombatTimeSeconds = 12,
            Self = new AutoSelfState
            {
                Id = "p1", CurrentHp = 1000, MaxHp = 1000, CurrentMp = 1000, MaxMp = 1000,
                NoKhi = 2, MaxNoKhi = 10, IsAlive = true, CanCast = true, SkillLevels = levels,
                ComboWindows = new Dictionary<string, (double, double)> { ["vi_da"] = (11.2, 15.2) }
                // ActiveBuffs trống -> buff_free đang thiếu nhưng Đại Tu Di vẫn phải thắng!
            },
            BranchSkills = skills, SelectedTarget = mob1, NearbyEnemies = new[] { mob1 }
        };
        Assert.Equal("dai_tu_di", AutoPlayBrain.Decide(s3, cfg, preset, new AutoPlayState()).SkillId);

        // Nộ = 6, 3 quái -> cửa sổ La Hán mở -> chọn Văn Thù (nhánh AoE) -> rồi Vô Ảnh!
        var mobs3 = new[] { Mob("m1", 2, 0), Mob("m2", 3, 0), Mob("m3", 2, 1) };
        var sAoe2 = new AutoPlaySnapshot
        {
            NowSeconds = 11, CombatTimeSeconds = 11,
            Self = new AutoSelfState
            {
                Id = "p1", CurrentHp = 1000, MaxHp = 1000, CurrentMp = 1000, MaxMp = 1000,
                NoKhi = 5, MaxNoKhi = 10, IsAlive = true, CanCast = true, SkillLevels = levels,
                ComboWindows = new Dictionary<string, (double, double)> { ["la_han"] = (10.2, 14.2) }
            },
            BranchSkills = skills, SelectedTarget = mobs3[0], NearbyEnemies = mobs3
        };
        Assert.Equal("van_thu", AutoComboPlanner.Decide(sAoe2, cfg, preset, new AutoPlayState(), mobs3[0])?.SkillId);
    }

    private static AutoPlaySnapshot Fight(bool boss, string previous = "", bool cooldown = false, int rage = 6, double distance = 1)
    {
        var (skills, _) = MakeVoTongKit();
        var levels = new Dictionary<string, int>();
        foreach (var sk in skills) levels[sk.Id] = 1;
        var target = Mob(boss ? "boss" : "elite", distance) with { IsBoss = boss, IsElite = true };
        return new AutoPlaySnapshot
        {
            NowSeconds = 10, CombatTimeSeconds = 10,
            Self = new AutoSelfState
            {
                Id = "p", CurrentHp = 100, MaxHp = 100, CurrentMp = 500, MaxMp = 500,
                IsAlive = true, CanMove = true, WeaponRangeMeters = 12, NoKhi = rage, SkillLevels = levels,
                SkillCooldowns = new Dictionary<string, double> { ["la_han"] = cooldown ? 4 : 0 },
                ComboWindows = new Dictionary<string, (double, double)> { [previous] = (9, 11) },
                ActiveBuffs = new[] { new AutoBuffSnapshot("b_free", 50, false) }
            },
            BranchSkills = skills, SelectedTarget = target, NearbyEnemies = new[] { target }
        };
    }

    [Fact]
    public void CustomBossSequence_RequiresConfirmation_OverridesSingleTarget_ResetsOnSwitch()
    {
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat, Combo = new() { "la_han", "vi_da" } };
        cfg.Boss.Combo = new() { "la_han", "van_thu", "vo_anh" };
        var state = new AutoPlayState();
        string Next(bool boss, string previous = "") =>
            AutoPlayBrain.Decide(Fight(boss, previous), cfg, null, state).SkillId;
        Assert.Equal("la_han", Next(true));
        state.Sequence.Confirm("wrong");
        Assert.Equal("la_han", Next(true, "la_han"));
        state.Sequence.Confirm("la_han");
        Assert.Equal("van_thu", Next(true, "la_han"));
        state.Sequence.Confirm("van_thu");
        Assert.Equal("vo_anh", Next(true, "van_thu"));
        Assert.Equal("la_han", Next(false, "van_thu"));
        Assert.False(state.Sequence.BossActive);
        state.Sequence.Confirm("la_han");
        Assert.Equal("vi_da", Next(false, "la_han"));
        cfg.AutoSwitchBoss = false;
        cfg.UseBossManually = true;
        Assert.Equal("la_han", Next(false));
        state.Sequence.Confirm("la_han");
        Assert.Equal("van_thu", Next(false, "la_han"));
    }

    [Fact]
    public void InvalidCombo_RejectsBrokenOrderDuplicatesDisabledAndUnavailableSkills()
    {
        var snap = Fight(true);
        var cfg = new AutoPlayConfig();
        string Check(params string[] ids) => AutoSequence.Validate(ids, snap.BranchSkills, snap.Self.SkillLevels,
            cfg, null, 10, out _);
        Assert.NotEmpty(Check("vi_da"));
        Assert.NotEmpty(Check("la_han", "vo_anh"));
        Assert.NotEmpty(Check("la_han", "la_han"));
        Assert.NotEmpty(Check("unknown"));
        Assert.NotEmpty(Check("buff_free"));
        Assert.Empty(Check("la_han", "vi_da", "dai_tu_di"));
        cfg.SetSkillDisabled("vi_da", true);
        Assert.NotEmpty(Check("la_han", "vi_da"));
    }

    [Fact]
    public void CustomCombo_WaitsForRageAndRespectsBasicAttackOption()
    {
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Afk, Combo = new() { "la_han", "vi_da", "dai_tu_di" } };
        var state = new AutoPlayState();
        Assert.Equal("that_bao", AutoPlayBrain.Decide(Fight(false, rage: 4), cfg, null, state).SkillId);
        Assert.Equal(AutoIntentKind.AttackTarget, AutoPlayBrain.Decide(Fight(false, cooldown: true), cfg, null, state).Kind);
        cfg.BasicWhileWaiting = false;
        Assert.Equal(AutoIntentKind.None, AutoPlayBrain.Decide(Fight(false, cooldown: true), cfg, null, state).Kind);
    }

    [Fact]
    public void OldSave_SeedsIndependentBossSkillsAndRoundTripsBothProfiles()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<AutoPlayConfig>("{\"DisabledSkillIds\":[\"la_han\"]}")!;
        old.Normalize();
        Assert.True(old.Boss.IsSkillDisabled("la_han"));
        old.Boss.SetSkillDisabled("la_han", false);
        old.Boss.Combo.Add("la_han");
        var copy = old.Clone();
        old.Boss.Combo.Clear();
        var saved = System.Text.Json.JsonSerializer.Serialize(copy);
        var loaded = System.Text.Json.JsonSerializer.Deserialize<AutoPlayConfig>(saved)!;
        Assert.True(loaded.IsSkillDisabled("la_han"));
        Assert.False(loaded.Boss.IsSkillDisabled("la_han"));
        Assert.Equal("la_han", Assert.Single(loaded.Boss.Combo));
        Assert.Empty(loaded.Combo);
        loaded.ApplyPresetDefaults(null);
        Assert.Empty(loaded.Boss.Combo);
    }

    [Fact]
    public void ShortComboStep_ApproachesOnlyWhileFarming()
    {
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Afk, Combo = new() { "la_han" } };
        var snap = Fight(false, distance: 8);
        var state = new AutoPlayState();
        var move = AutoPlayBrain.Decide(snap, cfg, null, state);
        Assert.Equal(AutoIntentKind.Move, move.Kind);
        Assert.InRange(8 - move.TargetX, 0, 5);
        cfg.Tier = AutoPlayTier.Combat;
        Assert.Equal(AutoIntentKind.None, AutoPlayBrain.Decide(snap, cfg, null, state).Kind);
    }
}
