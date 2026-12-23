using System.Collections.Generic;
using VLKT.Core;
using VLKT.Core.AutoPlay;
using Xunit;

namespace VLKT.Core.Tests;

public class AutoRotationRulesTests
{
    private static SkillDefinition MakeToggle(string id = "sk_toggle", string buffId = "b_toggle") => new()
    {
        Id = id,
        Name = "Toggle",
        ToggleBuff = true,
        Cooldown = 5,
        ManaCost = 10,
        Cast = new SkillCastSpec { Targeting = SkillTargeting.Self },
        Effects = new List<SkillEffectDef>
        {
            new() { Kind = SkillEffectKind.ApplyBuff, TargetTeam = TargetTeam.Self, Buff = new BuffDefinition { Id = buffId, Duration = 86400 } }
        }
    };

    private static SkillDefinition MakeFreeBuff(string id = "sk_buff", string buffId = "b_free", double cd = 30, double dur = 60, double castTime = 0) => new()
    {
        Id = id,
        Name = "FreeBuff",
        Cooldown = cd,
        CastTime = castTime,
        ManaCost = 20,
        Cast = new SkillCastSpec { Targeting = SkillTargeting.Self },
        Effects = new List<SkillEffectDef>
        {
            new() { Kind = SkillEffectKind.ApplyBuff, TargetTeam = TargetTeam.Self, Buff = new BuffDefinition { Id = buffId, Duration = dur } }
        }
    };

    private static SkillDefinition MakeBurst(string id = "sk_burst", string buffId = "b_burst") => new()
    {
        Id = id,
        Name = "Burst",
        Cooldown = 120,
        ManaCost = 50,
        Range = 8,
        Cast = new SkillCastSpec { Targeting = SkillTargeting.Self },
        Effects = new List<SkillEffectDef>
        {
            new()
            {
                Kind = SkillEffectKind.ApplyBuff,
                TargetTeam = TargetTeam.Self,
                Buff = new BuffDefinition
                {
                    Id = buffId,
                    Duration = 15,
                    Modifiers = new List<StatModifier> { new(buffId, StatKey.TangStNgoaiPct, 0.3) }
                }
            }
        }
    };

    private static SkillDefinition MakeDefense(string id = "sk_def", string buffId = "b_def") => new()
    {
        Id = id,
        Name = "Defense",
        Cooldown = 180,
        ManaCost = 40,
        Cast = new SkillCastSpec { Targeting = SkillTargeting.Self },
        Effects = new List<SkillEffectDef>
        {
            new()
            {
                Kind = SkillEffectKind.ApplyBuff,
                TargetTeam = TargetTeam.Self,
                Buff = new BuffDefinition
                {
                    Id = buffId,
                    Duration = 20,
                    Modifiers = new List<StatModifier> { new(buffId, StatKey.MienDichPct, 0.5) }
                }
            }
        }
    };

    private static SkillDefinition MakeSingle(string id = "sk_hit", double range = 6, double cd = 3, double scale = 2.0) => new()
    {
        Id = id,
        Name = "Hit",
        Cooldown = cd,
        ManaCost = 15,
        Range = range,
        Cast = new SkillCastSpec { Targeting = SkillTargeting.Unit },
        Effects = new List<SkillEffectDef>
        {
            new() { Kind = SkillEffectKind.Damage, TargetTeam = TargetTeam.Enemy, StatScale = scale }
        }
    };

    private static AutoEntityInfo Mob(string id, double x, double z, double hp = 1000, double maxHp = 1000, bool boss = false, bool elite = false)
        => new(id, id, 30, 0, hp, maxHp, boss, elite, hp > 0, x, z);

    private static AutoPlaySnapshot MakeSnap(
        IReadOnlyList<SkillDefinition> skills,
        AutoEntityInfo? selected = null,
        IReadOnlyList<AutoEntityInfo>? enemies = null,
        IReadOnlyList<AutoBuffSnapshot>? buffs = null,
        Dictionary<string, double>? cooldowns = null,
        double hp = 1000, double maxHp = 1000,
        double mp = 1000, double maxMp = 1000,
        double now = 10.0,
        bool mounted = false,
        bool dancing = false,
        bool channeling = false,
        int nokhi = 0,
        IReadOnlyList<AutoBagItem>? bag = null)
    {
        var levels = new Dictionary<string, int>();
        foreach (var s in skills) levels[s.Id] = 10;

        return new AutoPlaySnapshot
        {
            NowSeconds = now,
            CombatTimeSeconds = now,
            LastManualInputSeconds = -10.0,
            Self = new AutoSelfState
            {
                Id = "player_1",
                CurrentHp = hp,
                MaxHp = maxHp,
                CurrentMp = mp,
                MaxMp = maxMp,
                NoKhi = nokhi,
                IsAlive = true,
                IsMounted = mounted,
                IsDancing = dancing,
                IsChanneling = channeling,
                CanCast = true,
                SkillLevels = levels,
                SkillCooldowns = cooldowns ?? new Dictionary<string, double>(),
                ActiveBuffs = buffs ?? new List<AutoBuffSnapshot>(),
            },
            BranchSkills = skills,
            SelectedTarget = selected,
            NearbyEnemies = enemies ?? (selected != null ? new[] { selected } : new AutoEntityInfo[0]),
            BagItems = bag ?? new List<AutoBagItem>(),
        };
    }

    [Fact]
    public void Tier2_NeverMoves_AndWaitsWhenOutOfRange()
    {
        var hit = MakeSingle("sk_hit", range: 5);
        var farMob = Mob("m1", 12, 0);
        var snap = MakeSnap(new[] { hit }, selected: farMob);
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat };
        var state = new AutoPlayState();

        var intent = AutoPlayBrain.Decide(snap, cfg, null, state);
        Assert.Equal(AutoIntentKind.None, intent.Kind);
    }

    [Fact]
    public void Toggle_TurnsOnWhenMissing_NeverTurnsOffWhenActive()
    {
        var toggle = MakeToggle();
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat };
        var state = new AutoPlayState();

        // Missing -> turns on even without target
        var i1 = AutoPlayBrain.Decide(MakeSnap(new[] { toggle }), cfg, null, state);
        Assert.Equal(AutoIntentKind.CastSkill, i1.Kind);
        Assert.Equal("sk_toggle", i1.SkillId);

        // Active -> does NOT cast again
        var activeBuff = new[] { new AutoBuffSnapshot("b_toggle", 80000, false) };
        var i2 = AutoPlayBrain.Decide(MakeSnap(new[] { toggle }, buffs: activeBuff), cfg, null, state);
        Assert.Equal(AutoIntentKind.None, i2.Kind);
    }

    [Fact]
    public void FreeBuff_RecastsAt0Point5s_SkipsAt5s_SkipsOutOfCombatWhenLowMana()
    {
        var buff = MakeFreeBuff(castTime: 0);
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat, MpPotionThresholdPct = 40.0 };
        var state = new AutoPlayState();

        // Remaining 0.5s (< 1.0s) -> recasts
        var i1 = AutoPlayBrain.Decide(MakeSnap(new[] { buff }, buffs: new[] { new AutoBuffSnapshot("b_free", 0.5, false) }), cfg, null, state);
        Assert.Equal("sk_burst" == "sk_buff" ? "" : "sk_buff", i1.SkillId);
        Assert.Equal(AutoIntentKind.CastSkill, i1.Kind);

        // Remaining 5.0s -> does NOT recast
        var i2 = AutoPlayBrain.Decide(MakeSnap(new[] { buff }, buffs: new[] { new AutoBuffSnapshot("b_free", 5.0, false) }), cfg, null, state);
        Assert.Equal(AutoIntentKind.None, i2.Kind);

        // No target & mana at 35% (<= 40%) -> does NOT buff out of combat
        var i3 = AutoPlayBrain.Decide(MakeSnap(new[] { buff }, mp: 350, maxMp: 1000), cfg, null, state);
        Assert.Equal(AutoIntentKind.None, i3.Kind);
    }

    [Fact]
    public void NoTarget_CastsSupportBuffs_NeverCastsOffensiveOrBurst()
    {
        var burst = MakeBurst();
        var hit = MakeSingle();
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat };
        var state = new AutoPlayState();

        var intent = AutoPlayBrain.Decide(MakeSnap(new[] { burst, hit }, selected: null), cfg, null, state);
        Assert.Equal(AutoIntentKind.None, intent.Kind);
    }

    [Fact]
    public void ReserveBurst_RespectsClusterCount_TargetHp40Pct_Combat2s_AndStacking()
    {
        var burst1 = MakeBurst("burst_1", "b_burst_1");
        var burst2 = MakeBurst("burst_2", "b_burst_2");
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat, BurstAoeThreshold = 4 };
        var state = new AutoPlayState();
        state.UpdateCombatTimer(now: 0, Mob("m1", 2, 0)); // combat started at t=0

        // 3 normal mobs at 100% HP -> NO burst
        var mobs3 = new[] { Mob("m1", 2, 0), Mob("m2", 3, 0), Mob("m3", 2, 1) };
        var i3 = AutoRotationRules.DecideReserveSkills(MakeSnap(new[] { burst1 }, selected: mobs3[0], enemies: mobs3, now: 5.0), cfg, null, state, mobs3[0], out _, out _);
        Assert.Null(i3);

        // 4 normal mobs at 100% HP, combat >= 2s -> YES burst
        var mobs4 = new[] { Mob("m1", 2, 0), Mob("m2", 3, 0), Mob("m3", 2, 1), Mob("m4", 1, 1) };
        var i4 = AutoRotationRules.DecideReserveSkills(MakeSnap(new[] { burst1 }, selected: mobs4[0], enemies: mobs4, now: 5.0), cfg, null, state, mobs4[0], out _, out _);
        Assert.NotNull(i4);
        Assert.Equal("burst_1", i4!.SkillId);

        // Elite at 39% HP -> NO burst
        var lowElite = Mob("e1", 2, 0, hp: 390, maxHp: 1000, elite: true);
        var iLow = AutoRotationRules.DecideReserveSkills(MakeSnap(new[] { burst1 }, selected: lowElite, now: 5.0), cfg, null, state, lowElite, out _, out _);
        Assert.Null(iLow);

        // Burst 1 active -> Burst 2 fires immediately to stack!
        var highElite = Mob("e1", 2, 0, hp: 800, maxHp: 1000, elite: true);
        var iStack = AutoRotationRules.DecideReserveSkills(
            MakeSnap(new[] { burst1, burst2 }, selected: highElite, buffs: new[] { new AutoBuffSnapshot("b_burst_1", 10, false) }, now: 5.0),
            cfg, null, state, highElite, out _, out _);
        Assert.NotNull(iStack);
        Assert.Equal("burst_2", iStack!.SkillId);
    }

    [Fact]
    public void ReserveDefense_TriggersOn25PctLossIn3s_DoesNotTriggerAt50PctStableNormalMob()
    {
        var def = MakeDefense();
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat, EmergencyHpThresholdPct = 30.0 };
        var mob = Mob("m1", 2, 0);

        // Stable 50% HP on normal mob -> NO defense
        var stateStable = new AutoPlayState();
        stateStable.RecordHpSample(1.0, 50.0);
        stateStable.RecordHpSample(3.0, 50.0);
        var iNo = AutoRotationRules.DecideReserveSkills(MakeSnap(new[] { def }, selected: mob, hp: 500, maxHp: 1000, now: 3.0), cfg, null, stateStable, mob, out _, out _);
        Assert.Null(iNo);

        // Lost 25% HP in 3s (80% -> 55%) -> YES defense
        var stateDrop = new AutoPlayState();
        stateDrop.RecordHpSample(1.0, 80.0);
        stateDrop.RecordHpSample(3.0, 55.0);
        var iYes = AutoRotationRules.DecideReserveSkills(MakeSnap(new[] { def }, selected: mob, hp: 550, maxHp: 1000, now: 3.0), cfg, null, stateDrop, mob, out _, out _);
        Assert.NotNull(iYes);
        Assert.Equal("sk_def", iYes!.SkillId);
    }

    [Fact]
    public void AutoCastGate_ChecksEveryCondition()
    {
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat };
        var mob = Mob("m1", 2, 0);

        // RequiresMount
        var mountSkill = new SkillDefinition { Id = "s_mount", Name = "MountSkill", Cast = new SkillCastSpec { RequiresMount = true } };
        Assert.Equal(CastGateResult.NotMounted, AutoCastGate.Check(mountSkill, MakeSnap(new[] { mountSkill }, selected: mob, mounted: false), cfg, mob, true, out var wk, out _));
        Assert.Equal("missing_mount", wk);
        Assert.Equal(CastGateResult.Ready, AutoCastGate.Check(mountSkill, MakeSnap(new[] { mountSkill }, selected: mob, mounted: true), cfg, mob, true, out _, out _));

        // CastBlockedWhileDancing
        var danceSkill = new SkillDefinition { Id = "s_dance", Name = "DanceSkill", CastBlockedWhileDancing = true };
        Assert.Equal(CastGateResult.BlockedWhileDancing, AutoCastGate.Check(danceSkill, MakeSnap(new[] { danceSkill }, selected: mob, dancing: true), cfg, mob, true, out _, out _));
        Assert.Equal(CastGateResult.Ready, AutoCastGate.Check(danceSkill, MakeSnap(new[] { danceSkill }, selected: mob, dancing: false), cfg, mob, true, out _, out _));

        // NoKhiCost
        var nkSkill = new SkillDefinition { Id = "s_nk", Name = "NkSkill", NoKhiCost = 3 };
        Assert.Equal(CastGateResult.NotEnoughNoKhi, AutoCastGate.Check(nkSkill, MakeSnap(new[] { nkSkill }, selected: mob, nokhi: 2), cfg, mob, true, out _, out _));
        Assert.Equal(CastGateResult.Ready, AutoCastGate.Check(nkSkill, MakeSnap(new[] { nkSkill }, selected: mob, nokhi: 3), cfg, mob, true, out _, out _));

        // Channeling
        var hit = MakeSingle();
        Assert.Equal(CastGateResult.BusyChannelingOrLocked, AutoCastGate.Check(hit, MakeSnap(new[] { hit }, selected: mob, channeling: true), cfg, mob, true, out _, out _));

        // Disabled
        cfg.SetSkillDisabled("sk_hit", true);
        Assert.Equal(CastGateResult.Disabled, AutoCastGate.Check(hit, MakeSnap(new[] { hit }, selected: mob), cfg, mob, true, out _, out _));
    }

    [Fact]
    public void Afk_WaitsForOwnChannel_InsteadOfBasicAttackingThroughIt()
    {
        var hit = MakeSingle("sk_hit", range: 6);
        var mob = Mob("m1", 2, 0);
        var cd = new Dictionary<string, double> { ["sk_hit"] = 2 };
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Afk };
        var state = new AutoPlayState();

        // Đang niệm: không ra lệnh đánh thường (lệnh đánh sẽ cắt ngang chiêu đang niệm).
        var waiting = AutoPlayBrain.Decide(MakeSnap(new[] { hit }, selected: mob, enemies: new[] { mob }, cooldowns: cd, channeling: true), cfg, null, state);
        Assert.Equal(AutoIntentKind.None, waiting.Kind);

        // Niệm xong: đánh thường lại như cũ.
        var after = AutoPlayBrain.Decide(MakeSnap(new[] { hit }, selected: mob, enemies: new[] { mob }, cooldowns: cd, now: 11.5), cfg, null, state);
        Assert.Equal(AutoIntentKind.AttackTarget, after.Kind);

        // Kênh kéo quá lâu (không có hạn): thôi chờ.
        var s2 = new AutoPlayState();
        AutoPlayBrain.Decide(MakeSnap(new[] { hit }, selected: mob, enemies: new[] { mob }, cooldowns: cd, channeling: true, now: 10), cfg, null, s2);
        var stuck = AutoPlayBrain.Decide(MakeSnap(new[] { hit }, selected: mob, enemies: new[] { mob }, cooldowns: cd, channeling: true, now: 10 + AutoPlayBrain.MaxChannelWaitSeconds + 1), cfg, null, s2);
        Assert.Equal(AutoIntentKind.AttackTarget, stuck.Kind);
    }

    [Fact]
    public void ExclusiveBuffs_DoNotKnockEachOtherOff()
    {
        // Hương Cổ / Yêu Cổ: mỗi chiêu gỡ buff của chiêu kia.
        var a = MakeFreeBuff("sk_a", "b_a", cd: 3, dur: 180);
        var b = MakeFreeBuff("sk_b", "b_b", cd: 3, dur: 180);
        a.Effects[0].RemoveTargetBuffIds.Add("b_b");
        b.Effects[0].RemoveTargetBuffIds.Add("b_a");
        var cfg = new AutoPlayConfig { Tier = AutoPlayTier.Combat };
        var mob = Mob("m1", 2, 0);

        var withA = new[] { new AutoBuffSnapshot("b_a", 170, false) };
        var intent = AutoPlayBrain.Decide(MakeSnap(new[] { a, b }, selected: mob, buffs: withA), cfg, null, new AutoPlayState());
        Assert.NotEqual("sk_b", intent.SkillId);
    }
}
