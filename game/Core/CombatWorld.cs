using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public sealed class PendingStrike
{
    public int CastId, StrikeIndex, EffectIndex, Wave, Level;
    public double WaveAngleDeg;
    public int MissileSeed;
    public double DueAt;
    public bool ScatterLocked;
    public PendingStrike? NextLaunch;
    public int PoisonSourceStrike;
    public CombatEntity Caster = null!;
    public SkillDefinition Skill = null!;
    public double OriginX, OriginZ, DirX, DirZ, CenterX, CenterZ;
    public double DashStartX, DashStartZ;
    public CombatEntity? Target;
    /// <summary>Đòn của thú tính cho chủ (Caster = chủ): thú để hồi máu theo đòn.</summary>
    public CombatEntity? SourcePet;
    /// <summary>Thú mang hào quang vừa gây đòn: chỉ để vẽ, không cộng hồi máu hay hệ số đòn thú như SourcePet.</summary>
    public CombatEntity? VisualPet;
    /// <summary>Đòn do thú của mình phát nổ (PetDetonate).</summary>
    public bool Blast;
    public bool WaveProcResolved;
    /// <summary>Phụ hiệu lăn theo đợt (ProcPerWave) đã phát động: mở OnHit có OnHitRequiresProc.</summary>
    public bool WaveProcHit;
    /// <summary>Nhịp cầm khúc đã qua kiểm tra gồng / trừ nội lực (đạn bay tiếp không bị tính lại).</summary>
    public bool PulseCharged;
    public int ElementPick = -1;
    public PendingStrike CopyStrike() => (PendingStrike)MemberwiseClone();
    public double DamageMult = 1.0;
    public double ExtraStun;
    public double ExtraBuffDuration;
    public BuffDefinition? ExtraBuff;
    /// <summary>Đạn bay dần (SkillEffectDef.TravelSpeed): quãng đường đã quét và các mục tiêu đã trúng.</summary>
    public WanderingMissile? Flight;
    /// <summary>Đạn đuổi mục tiêu ngắm (SteerToAimTarget): −1 chưa xét, −2 không có mục tiêu (bay thẳng), ≥0 số nhịp còn lại.</summary>
    public int SteerTicksLeft = -1;
    public bool SteerArrived;
    public CombatEntity? SteerTarget;
    public double SteerX, SteerZ;
    public double TravelFrom;
    /// <summary>Đạn kéo người thi triển đã gặp điểm không đi được: quét nốt nhịp này rồi dừng.</summary>
    public bool TravelBlocked;
    public System.Collections.Generic.HashSet<string>? TravelHits;
    /// <summary>Hiệu ứng con (OnHit / OnEnd) thay cho Skill.Effects[EffectIndex].</summary>
    public SkillEffectDef? Effect;
    public int TotalWaves = 1;
    public bool KnockbackGuaranteed;
    /// <summary>Tỉ lệ nội lực tối đa mà mục tiêu là người chơi mất khi phụ hiệu của đợt phát động.</summary>
    public double PlayerManaLossOfMaxPct;
    public string? ZoneGroup;
    public int ZoneInstanceId;
    /// <summary>Lần lặp tại chỗ (SkillEffectDef.RepeatTicks) và vị trí người thi triển lúc thi triển (CasterReturnAfterSeconds).</summary>
    public int RepeatIndex;
    public bool RepeatLocked;
    public double ReturnX = double.NaN, ReturnZ = double.NaN;
}

public sealed class ActiveTrap
{
    public string Id = "";
    public CombatEntity Owner = null!;
    public SkillDefinition Skill = null!;
    public int Level, EffectIndex;
    public double X, Z, Radius, Remaining;
}

/// <summary>
/// Trạng thái combat phía host: danh sách thực thể, đòn trễ, bẫy, triệu hồi và cổng sát thương.
/// Logic cast nằm ở CombatWorld.Cast.cs, thực thi đòn ở CombatWorld.Strike.cs.
/// </summary>
public sealed partial class CombatWorld
{
    public Random Rng { get; }
    public CombatDamageSink Sink { get; } = new();
    public IReadOnlyDictionary<string, SkillDefinition> Catalog { get; }
    public Func<IEnumerable<CombatEntity>> EntitySource { get; set; } = () => Array.Empty<CombatEntity>();
    /// <summary>Tạo chỉ số cho triệu hồi thú theo unit id; null = dùng mặc định.</summary>
    public Func<string, CombatEntity, CombatStats?>? SummonStats { get; set; }
    /// <summary>Lưới pathing để chặn Dash không xuyên tường; null = không chặn.</summary>
    public PathingMap? Pathing { get; set; }
    public double Time { get; private set; }

    public List<ActiveTrap> Traps { get; } = new();
    public List<CombatEntity> Summons { get; } = new();
    private readonly List<PendingStrike> _pending = new();
    private int _nextCastId = 1, _nextSpawnId = 1, _nextZoneId = 1;

    public event Action<SkillCastResult>? OnCast;
    public event Action<MissileLaunchDto>? OnMissileLaunch;
    public event Action<HitEventDto>? OnGroundWarning;
    public event Action<StrikeRecord>? OnStrike;
    /// <summary>Vùng nhiều đợt ngừng gây sát thương trước hạn (JASS xoá hiệu ứng của trận khi Dyz = 0 hoặc người đặt tử vong).</summary>
    public event Action<ZoneEndDto>? OnZoneEnd;
    public event Action<CombatEntity>? OnStopOrder;
    public event Action<BuffRecord>? OnBuff;
    public event Action<TrapRecord, string>? OnTrap;      // "created" | "triggered" | "expired" | "cleared"
    public event Action<SummonRecord, string>? OnSummon;  // "created" | "expired"
    /// <summary>Chiêu phụ phát động (ProcDef.ShowText): tên chiêu để hiện chữ nổi như V5y của map gốc.</summary>
    public event Action<ProcTextEventDto>? OnProcText;
    /// <summary>Buff vừa phát huy tác dụng (phản đòn, hoá giải, triệt tiêu khống chế...), phát ở cuối mỗi nhịp để vẽ.</summary>
    public event Action<BuffProcRecord>? OnBuffProc;

    public CombatWorld(IReadOnlyDictionary<string, SkillDefinition> catalog, Random? rng = null)
    {
        Catalog = catalog;
        Rng = rng ?? new Random();
        Sink.ResolveEntity = FindEntity;
        Sink.Roll = () => Rng.NextDouble();
        Sink.OnBuffTick = OnWorldBuffTick;
        Sink.DotMult = (src, victim, buffId) => src != null && IsPetDotBuff(buffId) ? DanHonMult(src, victim) : 1.0;
    }

    private readonly List<CombatEntity> _tickEntities = new();

    public IEnumerable<CombatEntity> AllEntities() => EntitySource().Concat(Summons);

    public CombatEntity? FindEntity(string id) => AllEntities().FirstOrDefault(e => e.Id == id);

    public void Register(CombatEntity e)
    {
        e.SkillCatalog = Catalog;
        e.DamageSink = Sink;
    }

    public int PendingCount => _pending.Count;

    /// <summary>Xóa hết đòn trễ, bẫy, triệu hồi, buff trên các thực thể (lệnh /reset).</summary>
    public void ResetTransient()
    {
        foreach (int zone in _pending.Where(p => p.ZoneInstanceId > 0).Select(p => p.ZoneInstanceId).Distinct().ToList()) EndZone(zone);
        _pending.Clear();
        _silencedWaves.Clear();
        _chaseCenters.Clear();
        _relocations.Clear();
        _boundBuffs.Clear();
        foreach (var d in _displacements) d.Entity.IsDisplaced = false;
        _displacements.Clear();
        foreach (var c in _channels.ToArray()) InterruptChannel(c.Caster);
        ResetForms();
        foreach (var t in Traps) OnTrap?.Invoke(ToRecord(t), "cleared");
        Traps.Clear();
        foreach (var s in Summons) OnSummon?.Invoke(new SummonRecord(s.Id, s.OwnerId, "", s.UnitTypeId, s.X, s.Z, 0), "expired");
        Summons.Clear();
        foreach (var e in EntitySource()) e.Buffs.Dispel(false);
    }

    /// <summary>Hiệu ứng nhiều đợt đã báo tắt hình vì người thi triển tử vong (mỗi lần thi triển báo một lần).</summary>
    private readonly HashSet<(int CastId, int EffectIndex)> _silencedWaves = new();

    /// <summary>Huỷ mọi đợt còn lại của một vùng và báo để tắt hình.</summary>
    private void EndZone(int zoneInstanceId)
    {
        var first = _pending.Find(p => p.ZoneInstanceId == zoneInstanceId);
        if (first == null) return;
        _pending.RemoveAll(p => p.ZoneInstanceId == zoneInstanceId);
        OnZoneEnd?.Invoke(new ZoneEndDto(first.CastId, first.EffectIndex));
    }

    public void Tick(double dt)
    {
        Time += dt;
        foreach (var e in EntitySource()) if (e.DamageSink == null) Register(e);
        TickRingWalls();
        TickBoundDetonations();
        TickAllyAuras(dt);

        // Đòn trễ đến hạn (theo thứ tự thời gian)
        // Cộng dồn dt và tính delay + wave * interval có thể lệch vài ulp ở cùng nhịp.
        const double schedulingTolerance = 1e-9;
        foreach (var p in _pending.Where(p => p.DueAt <= Time + schedulingTolerance).OrderBy(p => p.DueAt).ToList())
        {
            _pending.Remove(p);
            ExecuteStrike(p);
        }

        TickRelocations();

        // Catch up projectile samples when a frame spans multiple missile ticks.
        while (true)
        {
            PendingStrike? next = null;
            foreach (var p in _pending)
                if (p.DueAt <= Time + schedulingTolerance && (next == null || p.DueAt < next.DueAt) &&
                    (p.Flight != null || p.RepeatLocked && (p.Effect ?? p.Skill.Effects[p.EffectIndex]).HomingSpeed > 0 ||
                        p.TravelFrom > 0 && (p.Effect ?? p.Skill.Effects[p.EffectIndex]).BurstOnContactOnly ||
                        p.ScatterLocked && p.TravelFrom > 0 &&
                        ((p.Effect ?? p.Skill.Effects[p.EffectIndex]).LaunchFacingJitterDeg > 0 ||
                         (p.Effect ?? p.Skill.Effects[p.EffectIndex]).LiveFacingVolley) || p.TravelHits != null &&
                        (p.Effect ?? p.Skill.Effects[p.EffectIndex]) is { SampleMissileDisc: true, MissileInterval: > schedulingTolerance }))
                    next = p;
            if (next == null) break;
            _pending.Remove(next);
            ExecuteStrike(next);
        }
        // Điệu múa không còn nhịp nào chờ (đổi màn / reset xóa đòn trễ) hoặc người múa tử vong: ngưng múa.
        foreach (var e in EntitySource())
            if (e.IsDancing && (!e.IsAlive || !HasPendingStrike(e.DanceCastId))) EndDance(e);
        TickDisplacements(dt);
        TickChannels(dt);
        // Một danh sách dùng lại cho cả hai luật hào quang, thay vì dựng lại từ LINQ mỗi luật mỗi nhịp.
        _tickEntities.Clear();
        _tickEntities.AddRange(AllEntities());
        BossRageRules.ApplyAura(_tickEntities);
        MobEliteRules.ApplyAura(_tickEntities);
        SkillAuraRules.Apply(_tickEntities);
        _tickEntities.Clear();
        TickForms(dt);
        TickTraps(dt);
        TickSummons(dt);
        TickCorpses(dt);
        RaiseBuffProcs();
    }

    // Hàm riêng để vòng lặp mỗi nhịp không cấp phát lambda cho từng thực thể.
    private bool HasPendingStrike(int castId)
    {
        foreach (var p in _pending) if (p.CastId == castId) return true;
        return false;
    }

    private void RaiseBuffProcs()
    {
        foreach (var e in AllEntities())
            if (e.TakeBuffProcs() is { } procs && OnBuffProc != null)
                foreach (var p in procs) OnBuffProc(p);
    }

    private void TickTraps(double dt)
    {
        for (int i = Traps.Count - 1; i >= 0; i--)
        {
            var t = Traps[i];
            t.Remaining -= dt;
            if (t.Remaining <= 0)
            {
                Traps.RemoveAt(i);
                OnTrap?.Invoke(ToRecord(t), "expired");
                continue;
            }
            bool tripped = AllEntities().Any(e => e.IsAlive && e.Team != t.Owner.Team && double.Hypot(e.X - t.X, e.Z - t.Z) <= t.Radius);
            if (!tripped) continue;
            Traps.RemoveAt(i);
            OnTrap?.Invoke(ToRecord(t), "triggered");
            ExecuteStrike(new PendingStrike
            {
                CastId = 0, StrikeIndex = NextStrikeIndex(0), EffectIndex = t.EffectIndex, Level = t.Level,
                Caster = t.Owner, Skill = t.Skill, OriginX = t.X, OriginZ = t.Z, DirX = 1, DirZ = 0,
                CenterX = t.X, CenterZ = t.Z, DashStartX = t.X, DashStartZ = t.Z
            });
        }
    }

    private void TickSummons(double dt)
    {
        for (int i = Summons.Count - 1; i >= 0; i--)
        {
            var s = Summons[i];
            s.LifetimeRemaining -= dt;
            if (s.DiesWithOwner && AllEntities().FirstOrDefault(e => e.Id == s.OwnerId) is not { IsAlive: true }) s.LifetimeRemaining = 0;
            if (s.IsAlive && s.LifetimeRemaining > 0) continue;
            Summons.RemoveAt(i);
            // Cương Thi chết để lại xác của chủ: Ngự Thi Thuật gọi lại được, Phong Ma Tà Chú phong ấn được.
            if (!s.IsAlive && s.PetKind != "" && CuongThiData.ByUnit(s.UnitTypeId) is { Tier: > 0 } ct)
                Corpses.Add(new Corpse { Id = NewSpawnId("corpse"), OwnerId = s.OwnerId, UnitId = ct.UnitId, Name = ct.Name, X = s.X, Z = s.Z, FacingDeg = s.FacingDeg, Remaining = CuongThiRules.CorpseSeconds, FromPet = true });
            OnSummon?.Invoke(new SummonRecord(s.Id, s.OwnerId, "", s.UnitTypeId, s.X, s.Z, 0), "expired");
        }
    }

    private static TrapRecord ToRecord(ActiveTrap t)
        => new(t.Id, t.Owner.Id, t.Skill.Id, t.X, t.Z, t.Radius, t.Remaining);

    private readonly Dictionary<int, int> _strikeCounters = new();
    private int NextStrikeIndex(int castId)
    {
        _strikeCounters.TryGetValue(castId, out int n);
        _strikeCounters[castId] = n + 1;
        return n;
    }

    private void RaiseBuff(BuffRecord r) => OnBuff?.Invoke(r);
    private string NewSpawnId(string prefix) => $"{prefix}_{_nextSpawnId++}";
}
