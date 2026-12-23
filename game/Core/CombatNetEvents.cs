using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>Phiên bản giao thức chiến đấu co-op. Tăng khi đổi định dạng sự kiện; host từ chối client lệch bản.</summary>
public static class NetProtocol
{
    public const int Version = 11; // Vết đánh thường của nhân vật (herohit).
}

public readonly record struct ScatterPoint(double X, double Z);
public sealed class CastGeometry
{
    public int? ProjectileWaves { get; set; }
    public List<int>? MissileSeeds { get; set; }
    public List<ScatterPoint>? MissileOrigins { get; set; }
    public List<ScatterPoint>? Scatter { get; set; }
    public List<double>? Angles { get; set; }
}

public sealed record CastEventDto(int CastId, string CasterId, string SkillId, int Level,
    double Ox, double Oz, double Dx, double Dz, double Tx, double Tz, string TargetId,
    bool Dashed, double DashEx, double DashEz, double DashSeconds = 0, double DashJumpHeight = 0, CastGeometry? Geometry = null);

public sealed record HitDto(string VictimId, double Damage, bool IsCrit, bool IsDodged, bool Killed, double Vx, double Vz)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double DirectHpLoss { get; init; }
}

/// <summary>TargetId khác null: đạn đuổi (ziD/zHg/zH1, zmv) bay Speed m/s về mục tiêu tối đa Seconds giây; StopRadius &gt; 0 thì tan khi chạm,
/// ArrivalRadius/TailSeconds: tới gần (hoặc mục tiêu chết) thì bay tiếp TailSeconds rồi tan.</summary>
public sealed record MissileLaunchDto(int CastId, string CasterId, string SkillId, int EffectIndex, int Wave,
    double X, double Z, double AngleDeg, string? TargetId = null, double Speed = 0, double Seconds = 0,
    double StopRadius = 0, double ArrivalRadius = 0, double TailSeconds = 0);
public sealed record HitEventDto(int CastId, int StrikeIndex, string CasterId, string SkillId, int EffectIndex,
    int Wave, double X, double Z, List<HitDto> Hits, bool GroundWarning = false, bool FollowUp = false,
    string PetId = "", string PetUnit = "", double DirX = 0, double DirZ = 0, bool Blast = false);

/// <summary>Trận pháp / vùng bị huỷ trước hạn (đặt quá số vùng cho phép, người đặt tử vong, đổi màn): hình của vùng phải tắt theo.</summary>
public sealed record ZoneEndDto(int CastId, int EffectIndex);

public sealed record ChannelEventDto(int CastId, string CasterId, string SkillId, string Phase, double Seconds, double GateSeconds, CastGeometry? Geometry = null, double BarSeconds = 0, double Radius = 0);

/// <summary>Stacks / Charges / Element: số tầng, số lần triệt tiêu khống chế còn lại và ngũ hành buff đang ép, để vẽ (bản cũ thiếu trường thì 1 / 0 / rỗng).</summary>
public sealed record BuffEventDto(string EntityId, string BuffId, double Duration, bool Applied, int Stacks = 1, int Charges = 0, string Element = "");
public sealed record TrapEventDto(string Phase, string TrapId, string OwnerId, string SkillId, double X, double Z, double Radius, double Lifetime);
public sealed record SummonEventDto(string Phase, string EntityId, string OwnerId, string SkillId, string UnitId, double X, double Z, double Lifetime);
/// <summary>Tên chiêu phụ vừa phát động (JASS V5y), hiện thành chữ nổi tại vị trí người thi triển.</summary>
public sealed record ProcTextEventDto(string CasterId, string Text, double X, double Z);

/// <summary>Quái bắn đạn đánh thường; hình bay đuổi mục tiêu với tốc độ trong mob-attacks.json.</summary>
public sealed record MobShotDto(string MobId, string UnitId, string TargetId);
/// <summary>Đòn đánh thường của quái trúng mục tiêu (không gửi khi bị né), để vẽ vết đánh / đạn vỡ.</summary>
public sealed record MobHitDto(string MobId, string UnitId, string VictimId, double X, double Z, bool Crit);

/// <summary>Đòn đánh thường của nhân vật hay đồng hành trúng mục tiêu (không gửi khi bị né), để vẽ vết trúng theo vũ khí.</summary>
public sealed record HeroHitDto(string AttackerId, string VictimId, HeroStrike Strike, double X, double Z, bool Crit);

/// <summary>Tuần tự hoá sự kiện chiến đấu thành JSON để gửi qua RPC và để test round-trip.</summary>
public static class CombatNetEvents
{
    public const string Launch = "launch", Cast = "cast", Hit = "hit", Buff = "buff", Trap = "trap", Summon = "summon", Channel = "channel", ProcText = "proc", BuffProc = "buffproc", ZoneEnd = "zoneend", MobShot = "mobshot", MobHit = "mobhit", HeroHit = "herohit";

    public static CastEventDto ToDto(SkillCastResult r) => new(r.CastId, r.CasterId, r.SkillId, r.Level,
        r.OriginX, r.OriginZ, r.DirX, r.DirZ, r.TargetX, r.TargetZ, r.TargetId, r.Dashed, r.DashEndX, r.DashEndZ,
        r.DashSeconds, r.DashJumpHeight, r.Geometry);

    public static HitEventDto ToDto(StrikeRecord s, System.Func<string, CombatEntity?> find) => new(
        s.CastId, s.StrikeIndex, s.CasterId, s.SkillId, s.EffectIndex, s.Wave, s.X, s.Z,
        s.Hits.Select(h => { var v = find(h.VictimId); return new HitDto(h.VictimId, h.Damage, h.IsCrit, h.IsDodged, h.Killed, v?.X ?? s.X, v?.Z ?? s.Z) { DirectHpLoss = h.DirectHpLoss }; }).ToList(), false, s.FollowUp, s.PetId, s.PetUnit, s.DirX, s.DirZ, s.Blast);

    public static ChannelEventDto ToDto(ChannelRecord c) => new(c.CastId, c.CasterId, c.SkillId, c.Phase, c.Seconds, c.GateSeconds, c.Geometry, c.BarSeconds, c.Radius);

    public static BuffEventDto ToDto(BuffRecord b) => new(b.EntityId, b.BuffId, b.Duration, b.Applied, b.Stacks, b.Charges, b.Element);
    public static BuffProcEventDto ToDto(BuffProcRecord p) => new(p.EntityId, p.BuffId, p.Kind, p.OtherEntityId, p.ChargesLeft);
    public static TrapEventDto ToDto(TrapRecord t, string phase) => new(phase, t.TrapId, t.OwnerId, t.SkillId, t.X, t.Z, t.Radius, t.Lifetime);
    public static SummonEventDto ToDto(SummonRecord s, string phase) => new(phase, s.EntityId, s.OwnerId, s.SkillId, s.UnitId, s.X, s.Z, s.Lifetime);

    public static string Serialize<T>(T dto) => JsonSerializer.Serialize(dto);
    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json);
}
