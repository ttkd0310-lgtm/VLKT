using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.AutoPlay;

public sealed record AutoBagItem(string InstanceId, string ItemId, int Quantity, PotionRule? Potion);

public sealed record AutoBuffSnapshot(string Id, double Remaining, bool IsDebuff, ControlStatus Control = ControlStatus.None);

public sealed record AutoPotionChannelState(
    double HpCooldownRemaining,
    double HpPendingHealTotal,
    double MpCooldownRemaining,
    double MpPendingManaTotal);

public sealed record AutoEntityInfo(
    string Id,
    string Name,
    int Level,
    int ChuyenSinh,
    double Hp,
    double MaxHp,
    bool IsBoss,
    bool IsElite,
    bool IsAlive,
    double X,
    double Z,
    string TargetEntityId = "",
    IReadOnlyList<AutoBuffSnapshot>? Buffs = null,
    ElementType Element = ElementType.VoHe)
{
    public double HpPct => MaxHp > 0 ? Hp / MaxHp * 100.0 : 0.0;

    public bool HasBuff(string buffId)
    {
        if (Buffs == null || string.IsNullOrEmpty(buffId)) return false;
        for (int i = 0; i < Buffs.Count; i++)
            if (Buffs[i].Id == buffId && Buffs[i].Remaining > 0) return true;
        return false;
    }

    public bool HasControlDebuff()
    {
        if (Buffs == null) return false;
        for (int i = 0; i < Buffs.Count; i++)
            if (Buffs[i].IsDebuff && Buffs[i].Control != ControlStatus.None && Buffs[i].Remaining > 0) return true;
        return false;
    }
}

public sealed record AutoLootInfo(string LootId, string ItemId, double X, double Z);

public sealed class AutoSelfState
{
    public string Id { get; init; } = "";
    public string SectId { get; init; } = "";
    public string Branch { get; init; } = "";
    public int Level { get; init; } = 1;
    public int ChuyenSinh { get; init; }
    public double X { get; init; }
    public double Z { get; init; }
    public double CurrentHp { get; init; }
    public double MaxHp { get; init; } = 1;
    public double CurrentMp { get; init; }
    public double MaxMp { get; init; } = 1;
    public int NoKhi { get; init; }
    public int MaxNoKhi { get; init; } = 10;
    public int Stamina { get; init; } = CombatEntity.StaminaMax;
    public bool IsAlive { get; init; } = true;
    public bool IsMounted { get; init; }
    public bool IsChanneling { get; init; }
    public bool IsDancing { get; init; }
    public string DanceSkillId { get; init; } = "";
    public bool CanCast { get; init; } = true;
    public bool CanMove { get; init; } = true;
    public bool IsSafeZone { get; init; }
    public double CastSpeedPct { get; init; }
    public double HieuLucThuocPct { get; init; }
    public double WeaponRangeMeters { get; init; } = 2.34;
    public bool IsMeleeBranch { get; init; }
    public string AutoCastSkillId { get; init; } = "";
    public int JianghuEquipped { get; init; }
    public int JianghuEquippedLevel { get; init; }
    public double ActionLockRemaining { get; init; }

    public IReadOnlyDictionary<string, int> SkillLevels { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, double> SkillCooldowns { get; init; } = new Dictionary<string, double>();
    public IReadOnlyList<AutoBuffSnapshot> ActiveBuffs { get; init; } = Array.Empty<AutoBuffSnapshot>();
    public IReadOnlyList<AutoBuffSnapshot> ActivePetBuffs { get; init; } = Array.Empty<AutoBuffSnapshot>();
    public IReadOnlyDictionary<string, int> ActiveTrapCounts { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, (double From, double Until)> ComboWindows { get; init; } = new Dictionary<string, (double, double)>();
    public IReadOnlySet<string> ActivePetKinds { get; init; } = new HashSet<string>();
    public IReadOnlyDictionary<CoKind, int> CoMauCounts { get; init; } = new Dictionary<CoKind, int>();

    public double HpPct => MaxHp > 0 ? CurrentHp / MaxHp * 100.0 : 0.0;
    public double MpPct => MaxMp > 0 ? CurrentMp / MaxMp * 100.0 : 0.0;
    public double MissingHp => Math.Max(0, MaxHp - CurrentHp);
    public double MissingMp => Math.Max(0, MaxMp - CurrentMp);

    public double BuffRemaining(string buffId)
    {
        if (string.IsNullOrEmpty(buffId)) return 0;
        for (int i = 0; i < ActiveBuffs.Count; i++)
            if (ActiveBuffs[i].Id == buffId && ActiveBuffs[i].Remaining > 0) return ActiveBuffs[i].Remaining;
        return 0;
    }

    public bool HasBuff(string buffId) => BuffRemaining(buffId) > 0;

    public double PetBuffRemaining(string buffId)
    {
        if (string.IsNullOrEmpty(buffId)) return 0;
        for (int i = 0; i < ActivePetBuffs.Count; i++)
            if (ActivePetBuffs[i].Id == buffId && ActivePetBuffs[i].Remaining > 0) return ActivePetBuffs[i].Remaining;
        return 0;
    }

    public bool PetHasBuff(string buffId) => PetBuffRemaining(buffId) > 0;
}

public sealed class AutoPlaySnapshot
{
    public double NowSeconds { get; init; }
    public double CombatTimeSeconds { get; init; }
    public double LastManualInputSeconds { get; init; } = -100.0;
    public string ZoneId { get; init; } = "";
    public AutoSelfState Self { get; init; } = new();
    public AutoPotionChannelState Potions { get; init; } = new(0, 0, 0, 0);
    public IReadOnlyList<AutoBagItem> BagItems { get; init; } = Array.Empty<AutoBagItem>();
    public IReadOnlyList<SkillDefinition> BranchSkills { get; init; } = Array.Empty<SkillDefinition>();
    public AutoEntityInfo? SelectedTarget { get; init; }
    public IReadOnlyList<AutoEntityInfo> NearbyEnemies { get; init; } = Array.Empty<AutoEntityInfo>();
    public IReadOnlyList<AutoEntityInfo> NearbyAllies { get; init; } = Array.Empty<AutoEntityInfo>();
    public IReadOnlyList<AutoLootInfo> NearbyLoots { get; init; } = Array.Empty<AutoLootInfo>();
    public PathingMap? Pathing { get; init; }

    public int CountBagItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        int total = 0;
        for (int i = 0; i < BagItems.Count; i++)
            if (BagItems[i].ItemId == itemId) total += BagItems[i].Quantity;
        return total;
    }

    public static AutoPlaySnapshot From(
        CombatEntity entity,
        Inventory inventory,
        ProgressionState progression,
        ContentDatabase content,
        double nowSeconds,
        double combatTimeSeconds,
        string zoneId,
        bool isSafeZone,
        AutoPotionChannelState potions,
        AutoEntityInfo? selectedTarget,
        IReadOnlyList<AutoEntityInfo> nearbyEnemies,
        IReadOnlyList<AutoEntityInfo> nearbyAllies,
        IReadOnlyList<AutoLootInfo> nearbyLoots,
        double lastManualInputSeconds,
        string autoCastSkillId = "",
        IReadOnlySet<string>? activePetKinds = null,
        PathingMap? pathing = null,
        IReadOnlyList<AutoBuffSnapshot>? activePetBuffs = null,
        IReadOnlyDictionary<string, int>? activeTrapCounts = null,
        int? staminaOverride = null,
        bool? isChannelingOverride = null,
        IReadOnlyDictionary<string, (double From, double Until)>? comboWindowsOverride = null)
    {
        var stats = entity.GetEffectiveStats();
        var sect = content.Sects.GetValueOrDefault(entity.SectId);
        var branch = sect?.Branches.FirstOrDefault(b => b.Id == entity.Branch) ?? sect?.Branches.FirstOrDefault();
        var branchSkills = branch == null
            ? new List<SkillDefinition>()
            : branch.SkillIds
                .Select(id => content.Skills.GetValueOrDefault(id))
                .Where(s => s != null)
                .Select(s => s!)
                .ToList();

        var bagItems = new List<AutoBagItem>(inventory.Bag.Count);
        foreach (var inst in inventory.Bag)
        {
            if (inst.Quantity <= 0) continue;
            var def = content.Items.GetValueOrDefault(inst.ItemId);
            bagItems.Add(new AutoBagItem(inst.InstanceId, inst.ItemId, inst.Quantity, def?.Potion));
        }

        var buffs = entity.Buffs.ActiveBuffs
            .Select(b => new AutoBuffSnapshot(b.Def.Id, b.Remaining, b.Def.IsDebuff, b.Def.Control))
            .ToList();

        var coCounts = new Dictionary<CoKind, int>();
        if (entity.CoMau != null)
        {
            foreach (CoKind k in Enum.GetValues<CoKind>())
                coCounts[k] = entity.CoMau.Count(k);
        }

        int jhEq = progression.JianghuEquipped;
        int jhLv = jhEq > 0 ? JianghuTomeRules.Level(progression, jhEq) : 0;
        double weaponRange = HeroBasicAttackRules.WeaponRangeMeters(entity.SectId, entity.Branch);

        var self = new AutoSelfState
        {
            Id = entity.Id,
            SectId = entity.SectId,
            Branch = entity.Branch,
            Level = entity.Level,
            ChuyenSinh = entity.ChuyenSinh,
            X = entity.X,
            Z = entity.Z,
            CurrentHp = entity.CurrentHp,
            MaxHp = Math.Max(1.0, stats.MaxHp),
            CurrentMp = entity.CurrentMp,
            MaxMp = Math.Max(1.0, stats.MaxMp),
            NoKhi = entity.NoKhi,
            MaxNoKhi = entity.MaxNoKhi,
            Stamina = staminaOverride ?? entity.Stamina,
            IsAlive = entity.IsAlive,
            IsMounted = stats.IsMounted || NgoaiHinhRules.IsRiding(progression, entity, inventory.Equipped.ContainsKey(EquipSlot.Mount)),
            IsChanneling = isChannelingOverride ?? entity.IsChanneling,
            IsDancing = entity.IsDancing,
            DanceSkillId = entity.DanceSkillId,
            CanCast = entity.Buffs.CanCast,
            CanMove = entity.Buffs.CanMove && !entity.IsDisplaced,
            IsSafeZone = isSafeZone,
            CastSpeedPct = stats.TocDoXuatChieuPct,
            HieuLucThuocPct = stats.HieuLucThuocPct,
            WeaponRangeMeters = weaponRange,
            IsMeleeBranch = weaponRange <= 3.5,
            AutoCastSkillId = autoCastSkillId,
            JianghuEquipped = jhEq,
            JianghuEquippedLevel = jhLv,
            ActionLockRemaining = entity.ActionLockTimer,
            SkillLevels = new Dictionary<string, int>(entity.SkillLevels),
            SkillCooldowns = new Dictionary<string, double>(entity.SkillCooldowns),
            ActiveBuffs = buffs,
            ActivePetBuffs = activePetBuffs ?? Array.Empty<AutoBuffSnapshot>(),
            ActiveTrapCounts = activeTrapCounts ?? new Dictionary<string, int>(),
            ComboWindows = comboWindowsOverride ?? new Dictionary<string, (double, double)>(entity.ComboWindows),
            ActivePetKinds = activePetKinds ?? new HashSet<string>(),
            CoMauCounts = coCounts,
        };

        return new AutoPlaySnapshot
        {
            NowSeconds = nowSeconds,
            CombatTimeSeconds = combatTimeSeconds,
            LastManualInputSeconds = lastManualInputSeconds,
            ZoneId = zoneId,
            Self = self,
            Potions = potions,
            BagItems = bagItems,
            BranchSkills = branchSkills,
            SelectedTarget = selectedTarget,
            NearbyEnemies = nearbyEnemies,
            NearbyAllies = nearbyAllies,
            NearbyLoots = nearbyLoots,
            Pathing = pathing,
        };
    }
}
