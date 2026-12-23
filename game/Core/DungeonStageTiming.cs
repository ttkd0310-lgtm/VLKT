namespace VLKT.Core;

/// <summary>Mốc thời gian, rương và luồng quái của ải theo bản gốc (Vfw, Vsq, zXQ, siljv).</summary>
public sealed partial class DungeonStageDef
{
    /// <summary>Giây chờ trước khi đợt quái xuất hiện; đợt bị khởi động lại cũng chờ lại từ đầu.</summary>
    public double WaveStartDelaySeconds { get; set; }
    /// <summary>Boss tồn tại tối đa bao lâu rồi biến mất (0 = không giới hạn).</summary>
    public double BossLifetimeSeconds { get; set; }
    /// <summary>Quái đợt đầu ải tồn tại tối đa bao lâu (0 = không giới hạn).</summary>
    public double MobLifetimeSeconds { get; set; }
    /// <summary>Quái chết vẫn hồi sinh sau khi đã đủ chỉ tiêu, tới khi boss ải ngã (Tàng Kiếm ải 1).</summary>
    public bool MobRespawnUntilBossDead { get; set; }
    /// <summary>Đồng hồ riêng của ải, đặt lại khi vào ải và dừng giữa hai ải (Yêu Tháp: 600 giây mỗi tầng).</summary>
    public double StageTimeLimitSeconds { get; set; }
    /// <summary>Từng thành viên phải đạt mức chuyển sinh này, thiếu thì bị đưa ra ngoài khi ải bắt đầu (Yến Tiệc).</summary>
    public int MemberMinChuyenSinh { get; set; }

    /// <summary>Rương có mặt ngay đầu ải thay vì sau khi vượt ải.</summary>
    public bool ChestAtStart { get; set; }
    /// <summary>Vị trí rương; trống = quanh chỗ boss.</summary>
    public List<DungeonSpawnPoint>? ChestSpawnPoints { get; set; }
    /// <summary>Rương tồn tại bao lâu (0 = tới khi rời phụ bản).</summary>
    public double ChestLifetimeSeconds { get; set; }

    /// <summary>Quái ra lẻ từng con suốt ải (Nhất Phẩm Đường).</summary>
    public DungeonTrickleDef? Trickle { get; set; }
    /// <summary>Nguyên liệu Thần Bí hiện ra sau khi vượt đợt (Yến Tiệc Long Môn).</summary>
    public DungeonGatherBonusDef? GatherBonus { get; set; }
}

public sealed partial class DungeonDefinition
{
    /// <summary>Cả đội trọng thương thì đồng hồ rút còn 30 giây (chỉ Cửu Tầng Yêu Tháp có luật này).</summary>
    public bool FailsOnWipe { get; set; }
    /// <summary>Hết giờ là kết thúc bình thường, không phải thất bại (Mật Thất Sư Môn).</summary>
    public bool TimeoutCompletes { get; set; }
    /// <summary>Lần vào sau tiếp tục từ tầng chưa vượt; mọi thành viên phải đủ chuyển sinh của tầng.</summary>
    public bool ResumesProgress { get; set; }
    /// <summary>Vật thể đặt một lần cho cả phụ bản, không bị dọn khi qua ải (Cổ Đỉnh).</summary>
    public List<DungeonSpawnPoint>? Fixtures { get; set; }
    public DungeonAuraDef? FixtureAura { get; set; }
    /// <summary>Khu mở: không có lượt chơi và đồng hồ, chỉ đưa người chơi tới nơi (Quỷ Môn Hồi Lang).</summary>
    public bool OpenZone { get; set; }
}

/// <summary>Hào quang làm chậm của vật thể phụ bản lên người chơi đứng gần (không cộng dồn giữa các vật thể).</summary>
public sealed class DungeonAuraDef
{
    public string BuffId { get; set; } = "";
    public string Name { get; set; } = "";
    public double Radius { get; set; }
    public double MoveSpeedPct { get; set; }
    public double AttackSpeedPct { get; set; }

    public BuffDefinition Buff(double duration) => new()
    {
        Id = BuffId, Name = Name, IsDebuff = true, Duration = duration,
        Modifiers = new()
        {
            new StatModifier(BuffId, StatKey.TocChayPct, MoveSpeedPct),
            new StatModifier(BuffId, StatKey.TocDanhPct, AttackSpeedPct)
        }
    };
}

public sealed class DungeonTrickleDef
{
    public string UnitId { get; set; } = "";
    public double IntervalSeconds { get; set; }
    public int MaxAlive { get; set; }
    public List<DungeonSpawnPoint> Points { get; set; } = new();
    /// <summary>Nơi quái tấn công di chuyển tới.</summary>
    public double TargetX { get; set; }
    public double TargetZ { get; set; }
}

public sealed class DungeonGatherBonusDef
{
    public int Tier { get; set; }
    public double IntervalSeconds { get; set; }
    public double LifetimeSeconds { get; set; }
    /// <summary>Ra lần lượt theo thứ tự, Count vật phẩm mỗi vùng.</summary>
    public List<DungeonSpawnPoint> Points { get; set; } = new();
}

/// <summary>Nhịp ra quái lẻ (siljv): đủ chu kỳ thì ra một con nếu trên sân còn dưới mức tối đa; đủ quân thì lỡ nhịp đó.</summary>
public sealed class DungeonTrickle
{
    private double _timer;

    public bool Tick(DungeonTrickleDef def, double dt, int alive)
    {
        _timer += dt;
        if (_timer < def.IntervalSeconds) return false;
        _timer -= def.IntervalSeconds;
        return alive < def.MaxAlive;
    }
}

/// <summary>Đồng hồ chung của các boss ra theo giờ trong một ải (kbsy, lu1l1): nhảy cóc thì mọi boss chờ phía sau cũng tới sớm hơn.</summary>
public static class DungeonBossClock
{
    /// <param name="remaining">Số giây còn lại của từng boss đang chờ.</param>
    /// <param name="fallen">Boss đã ngã trong ải này.</param>
    /// <returns>Số giây cần tua để boss có điều kiện đã đủ xuất hiện ngay; 0 = không tua.</returns>
    public static double SkipSeconds(IEnumerable<(DungeonBossSpawnDef Boss, double Remaining)> remaining, IReadOnlySet<string> fallen) =>
        remaining.Where(p => p.Boss.SkipWhenDead is { Count: > 0 } need && need.All(fallen.Contains))
            .Select(p => Math.Max(0, p.Remaining)).DefaultIfEmpty(0).Max();
}

/// <summary>Tầng đã vượt của Cửu Tầng Yêu Tháp (S2y).</summary>
public static class TowerProgress
{
    public const double WipeSeconds = 30;

    /// <summary>Tầng bắt đầu (0-based): nối tiếp tầng đã vượt; vượt hết hoặc tầng kế quá sức đội thì đi lại từ đầu.</summary>
    public static int StartStage(int cleared, int availableStages) => cleared >= availableStages ? 0 : Math.Max(0, cleared);
}

/// <summary>nWgfc: sau khi vượt đợt, cứ mỗi nhịp ra một nguyên liệu, lần lượt theo các vùng, tới khi đủ số.</summary>
public sealed class StageGatherSpawner
{
    private DungeonGatherBonusDef? _bonus;
    private double _timer;
    private int _made;

    public void Start(DungeonGatherBonusDef bonus) { _bonus = bonus; _timer = 0; _made = 0; }
    public void Stop() => _bonus = null;

    public (DungeonGatherBonusDef Bonus, DungeonSpawnPoint Point)? Tick(double dt)
    {
        if (_bonus is not { } bonus) return null;
        _timer += dt;
        if (_timer < bonus.IntervalSeconds) return null;
        _timer -= bonus.IntervalSeconds;
        int left = _made++;
        foreach (var p in bonus.Points)
        {
            if (left < p.Count) return (bonus, p);
            left -= p.Count;
        }
        _bonus = null;
        return null;
    }
}
