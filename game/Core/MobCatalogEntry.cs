namespace VLKT.Core;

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

    public bool IsStaticDummy { get; set; }
    public double MaxHp { get; set; } = 300;
    public double Attack { get; set; } = 25;
    public bool IsInternalAttack { get; set; }
    public double NgoaiPhong { get; set; } = 10;
    public double NoiPhong { get; set; } = 10;
    public double VoCuPct { get; set; }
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
