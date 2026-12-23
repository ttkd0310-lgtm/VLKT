using System.Collections.Generic;

namespace VLKT.Core;

public readonly record struct HitEntry(string VictimId, double Damage, bool IsCrit, bool IsDodged, bool Killed)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double DirectHpLoss { get; init; }
}

/// <summary>Một đòn (một đợt/lần nổ): tất cả nạn nhân gom chung để phát một sự kiện mạng.</summary>
public sealed class StrikeRecord
{
    public int CastId { get; init; }
    public int StrikeIndex { get; init; }
    public string CasterId { get; init; } = "";
    public string SkillId { get; init; } = "";
    public int EffectIndex { get; init; }
    public int Wave { get; init; }
    /// <summary>Đòn con sinh từ đòn chính (nhịp độc, nổ phụ): dùng chung EffectIndex với đòn cha.</summary>
    public bool FollowUp { get; init; }
    public double X { get; init; }
    public double Z { get; init; }
    /// <summary>Thú đã ra đòn này (đòn tính cho chủ) và loại của nó; rỗng nếu người tự đánh. Chỉ để vẽ.</summary>
    public string PetId { get; init; } = "";
    public string PetUnit { get; init; } = "";
    /// <summary>Hướng của đòn thú (đạn tia); 0,0 nếu không phải đòn thú.</summary>
    public double DirX { get; init; }
    public double DirZ { get; init; }
    /// <summary>Vụ nổ thú của mình (PetDetonate), phân biệt với đòn thường cùng EffectIndex.</summary>
    public bool Blast { get; init; }
    public List<HitEntry> Hits { get; } = new();
}

public sealed record BuffRecord(string EntityId, string BuffId, double Duration, bool Applied)
{
    /// <summary>Số tầng hiện có sau khi gắn (BuffInstance.Stacks).</summary>
    public int Stacks { get; init; } = 1;
    /// <summary>Số lần triệt tiêu khống chế của buff (BuffInstance.Charges); 0 nếu buff không có.</summary>
    public int Charges { get; init; }
    /// <summary>Ngũ hành buff đang ép cho người mang (BuffDefinition.OverrideElement, ví dụ đổi theo vòng); rỗng nếu không có.</summary>
    public string Element { get; init; } = "";
}
public sealed record TrapRecord(string TrapId, string OwnerId, string SkillId, double X, double Z, double Radius, double Lifetime);
public sealed record SummonRecord(string EntityId, string OwnerId, string SkillId, string UnitId, double X, double Z, double Lifetime);
public sealed record HealRecord(string EntityId, double Amount);

/// <summary>Kết quả một lần cast: đủ dữ liệu cho mạng và VFX.</summary>
public sealed class SkillCastResult
{
    internal Dictionary<string, double>? SharedRolls;
    public CastGeometry? Geometry { get; set; }
    public int CastId { get; init; }
    public string CasterId { get; init; } = "";
    public string SkillId { get; init; } = "";
    public int Level { get; init; }
    public double OriginX { get; init; }
    public double OriginZ { get; init; }
    public double DirX { get; init; }
    public double DirZ { get; init; }
    public double TargetX { get; init; }
    public double TargetZ { get; init; }
    public string TargetId { get; init; } = "";
    public double DashEndX { get; set; }
    public double DashEndZ { get; set; }
    public bool Dashed { get; set; }
    public double DashSeconds { get; set; }
    public double DashJumpHeight { get; set; }
    /// <summary>Các đòn đã xảy ra ngay lúc cast (đòn trễ đến sau qua CombatWorld.OnStrike).</summary>
    public List<StrikeRecord> ImmediateStrikes { get; } = new();
    public List<BuffRecord> Buffs { get; } = new();
    public List<TrapRecord> Traps { get; } = new();
    public List<SummonRecord> Summons { get; } = new();
    public List<HealRecord> Heals { get; } = new();
    public int ScheduledStrikes { get; set; }
}
