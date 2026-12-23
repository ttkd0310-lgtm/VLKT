namespace VLKT.Core;

/// <summary>Tham số zLS của map gốc: E6, ED, ES, E7, E8, EV của một unit-type boss.</summary>
public sealed class MobJassCombatStats
{
    public double Accuracy { get; set; }
    public double Dodge { get; set; }
    public double Crit { get; set; }
    public double CritDamage { get; set; }
    public double CritDefense { get; set; }
    public double CritDamageReduction { get; set; }
}

public sealed class MobCatalogEntry
{
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Model { get; set; }
    public string? GlbRel { get; set; }
    public float ModelScale { get; set; } = 1.0f;
    public int[]? Rgb { get; set; }
    public int RawLevel { get; set; } = 1;
    public int Level { get; set; } = 1;
    public int ChuyenSinh { get; set; } = 0;
    public bool IsBoss { get; set; }
    public bool NoKillReward { get; set; }
    public bool ThaiHuExperience { get; set; }

    /// <summary>Rương, trận môn, tế đàn, cơ quan: phá được nhưng không phải quái.</summary>
    public bool IsObject { get; set; }
    public bool GrantsExperience => !IsStaticDummy && !IsObject;

    // oHd6 lọc quái được tính cho hoạt bát. Kinh nghiệm do KillExperience quyết định.
    public IEnumerable<string> RecordKill(ProgressionState state) =>
        IsStaticDummy || NoKillReward ? Array.Empty<string>() : HoatBatRules.RecordKill(state);

    /// <summary>Hệ ngũ hành sẵn có của unit (ability GH[1..6] trong map gốc, đọc bằng z8E / zqE).</summary>
    public ElementType Element { get; set; } = ElementType.VoHe;
    /// <summary>Unit không có hệ sẵn, map gốc gắn ngẫu nhiên Kim..Thổ mỗi lần sinh (GH[GetRandomInt(1,5)]).</summary>
    public bool RandomElement { get; set; }

    private static readonly ElementType[] FiveElements =
        { ElementType.Kim, ElementType.Moc, ElementType.Thuy, ElementType.Hoa, ElementType.Tho };

    /// <summary>Hệ của một con vừa sinh ra.</summary>
    public ElementType RollElement(Random rng) => RandomElement ? FiveElements[rng.Next(FiveElements.Length)] : Element;

    public bool IsStaticDummy { get; set; }
    public double MaxHp { get; set; } = 300;
    public double Attack { get; set; } = 25;
    public bool IsInternalAttack { get; set; }
    public double NgoaiPhong { get; set; } = 10;
    public double NoiPhong { get; set; } = 10;
    /// <summary>Chỉ số gốc khai bằng zLS (boss, Mộc Nhân, Tháp Canh...); quái thường không có.</summary>
    public MobJassCombatStats? JassCombatStats { get; set; }
    public double MoveSpeed { get; set; } = 240;
    public double AttackRange { get; set; } = 2.4;
    public double AttackCooldown { get; set; } = 1.35;
    public double AcquireRange { get; set; } = 10.0;
    public double CollisionRadius { get; set; } = 0.5;
    /// <summary>Damage point đánh thường (UnitWeapons.slk dmgpt1), giây.</summary>
    public double DamagePoint { get; set; } = BasicAttackSwing.DefaultDamagePoint;
    /// <summary>Backswing đánh thường (backSw1), giây.</summary>
    public double Backswing { get; set; } = BasicAttackSwing.DefaultBackswing;
    /// <summary>Đệm tầm đánh (RngBuff1 / 64), mét: mục tiêu ra ngoài tầm + đệm trước damage point thì huỷ đòn.</summary>
    public double RangeBuffer { get; set; } = BasicAttackSwing.DefaultRangeBuffer;
    public string DropTableId { get; set; } = "drop_train_lv1";
    public double RespawnSeconds { get; set; } = 12.0;
}
