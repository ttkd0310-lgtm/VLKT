using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.AutoPlay;

public enum AutoPlayTier
{
    Off = 0,
    Survival = 1,
    Combat = 2,
    Afk = 3
}

public enum PotionPickMode
{
    Strongest = 0,
    Economical = 1
}

public enum ReserveSkillMode
{
    Auto = 0,
    BossOnly = 1,
    Manual = 2
}

/// <summary>
/// Cấu hình Auto riêng cho từng nhân vật (lưu trong CharacterSaveData).
/// Không dùng giá trị null để tương thích kiểm tra PersonalSave.
/// </summary>
public class AutoSkillSet
{
    public List<string> DisabledSkillIds { get; set; } = new();
    public Dictionary<string, ReserveSkillMode> ReserveModes { get; set; } = new();
    public List<string> SkillPriorityOrder { get; set; } = new();
    public int BurstAoeThreshold { get; set; } = 4;
    public int AoeSkillThreshold { get; set; } = 3;

    // Giai đoạn 3: Tài nguyên, chuỗi chiêu, mật tịch giang hồ
    public bool HoldNoKhiForBoss { get; set; } = true;
    public int ComboMinNoKhi { get; set; } = 0;
    public List<string> Combo { get; set; } = new();
    public bool BasicWhileWaiting { get; set; } = true;

    public bool IsSkillDisabled(string skillId) => DisabledSkillIds.Contains(skillId);

    public void SetSkillDisabled(string skillId, bool disabled)
    {
        if (disabled)
        {
            if (!DisabledSkillIds.Contains(skillId)) DisabledSkillIds.Add(skillId);
        }
        else
        {
            DisabledSkillIds.RemoveAll(id => id == skillId);
        }
    }

    public ReserveSkillMode GetReserveMode(string skillId) =>
        ReserveModes.TryGetValue(skillId, out var mode) ? mode : ReserveSkillMode.Auto;

    internal void NormalizeSkills()
    {
        DisabledSkillIds ??= new();
        ReserveModes ??= new();
        SkillPriorityOrder ??= new();
        Combo ??= new();
        ComboMinNoKhi = Math.Clamp(ComboMinNoKhi, 0, 10);
        BurstAoeThreshold = Math.Clamp(BurstAoeThreshold, 1, 20);
        AoeSkillThreshold = Math.Clamp(AoeSkillThreshold, 1, 20);
    }

    internal void CopySkills(AutoSkillSet from, bool deep)
    {
        Combo = deep ? new(from.Combo) : from.Combo;
        DisabledSkillIds = deep ? new(from.DisabledSkillIds) : from.DisabledSkillIds;
        ReserveModes = deep ? new(from.ReserveModes) : from.ReserveModes;
        SkillPriorityOrder = deep ? new(from.SkillPriorityOrder) : from.SkillPriorityOrder;
        HoldNoKhiForBoss = from.HoldNoKhiForBoss;
        ComboMinNoKhi = from.ComboMinNoKhi;
        BurstAoeThreshold = from.BurstAoeThreshold;
        AoeSkillThreshold = from.AoeSkillThreshold;
        BasicWhileWaiting = from.BasicWhileWaiting;
    }
}

// Giữ các trường luyện cấp ở cấp gốc để đọc bản lưu cũ.
public sealed class AutoPlayConfig : AutoSkillSet
{
    public bool AutoSwitchBoss { get; set; } = true;
    public bool UseBossManually { get; set; }
    private AutoSkillSet? _boss;
    public AutoSkillSet Boss
    {
        get
        {
            if (_boss == null)
            {
                _boss = new();
                _boss.CopySkills(this, true);
            }
            return _boss;
        }
        set => _boss = value;
    }

    public bool UsesBoss(bool isBoss) => AutoSwitchBoss ? isBoss : UseBossManually;

    public AutoPlayConfig ForBoss()
    {
        var view = (AutoPlayConfig)MemberwiseClone();
        view.CopySkills(Boss, false);
        return view;
    }

    public AutoPlayTier Tier { get; set; } = AutoPlayTier.Off;

    // Giai đoạn 1: Sinh tồn
    public double HpPotionThresholdPct { get; set; } = 65.0;
    public double MpPotionThresholdPct { get; set; } = 40.0;
    public double EmergencyHpThresholdPct { get; set; } = 30.0;
    public PotionPickMode PotionMode { get; set; } = PotionPickMode.Strongest;

    public bool EnableLangBaAuto { get; set; } = false;
    public Dictionary<string, int> ItemWarnThresholds { get; set; } = new();

    // Giai đoạn 4: Treo máy
    public double AnchorRadiusMeters { get; set; } = 20.0;
    public bool AvoidElites { get; set; } = false;
    public int MaxLevelDiffAbove { get; set; } = 10;
    public bool AutoPickupLoot { get; set; } = true;
    public bool UseMobilityInAfk { get; set; } = true;

    // Giai đoạn 6: Hỗ trợ đồng đội
    public bool EnablePartySupport { get; set; } = true;
    public double AllyHealThresholdPct { get; set; } = 60.0;

    public void Normalize()
    {
        NormalizeSkills();
        Boss.NormalizeSkills();
        ItemWarnThresholds ??= new();
        HpPotionThresholdPct = Math.Clamp(HpPotionThresholdPct, 5.0, 99.0);
        MpPotionThresholdPct = Math.Clamp(MpPotionThresholdPct, 5.0, 99.0);
        EmergencyHpThresholdPct = Math.Clamp(EmergencyHpThresholdPct, 5.0, 90.0);
        AnchorRadiusMeters = Math.Clamp(AnchorRadiusMeters, 5.0, 80.0);
        MaxLevelDiffAbove = Math.Clamp(MaxLevelDiffAbove, 1, 100);
        AllyHealThresholdPct = Math.Clamp(AllyHealThresholdPct, 10.0, 95.0);
    }

    public AutoPlayConfig Clone()
    {
        var copy = (AutoPlayConfig)MemberwiseClone();
        copy.CopySkills(this, true);
        copy.Boss = new();
        copy.Boss.CopySkills(Boss, true);
        copy.ItemWarnThresholds = new(ItemWarnThresholds);
        return copy;
    }

    public void ApplyPresetDefaults(AutoBranchPreset? preset)
    {
        CopySkills(new AutoSkillSet(), true);
        _boss = null;
        AutoSwitchBoss = true;
        UseBossManually = false;
        ItemWarnThresholds.Clear();
        HoldNoKhiForBoss = true;
        ComboMinNoKhi = 0;
        EnableLangBaAuto = false;
        if (preset == null) return;
        if (preset.Priority.Count > 0)
            SkillPriorityOrder.AddRange(preset.Priority);
        foreach (var (itemId, threshold) in preset.ItemWarn)
            ItemWarnThresholds[itemId] = threshold;
    }
}
