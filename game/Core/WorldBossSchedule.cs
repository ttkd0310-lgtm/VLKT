using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một điểm xuất hiện (toạ độ WC3, tâm rect gốc).</summary>
public sealed class WorldBossPoint
{
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>Boss Hoàng Kim: edpy1 Vvf(chu kỳ) → VbN(unit, rect, thời gian tồn tại, ô TAB).</summary>
public sealed class HoangKimBossDef
{
    public int Slot { get; set; }
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public double PeriodSeconds { get; set; }
    public double LifetimeSeconds { get; set; }
    public string Announce { get; set; } = "";
    /// <summary>Nhiều điểm thì mỗi lần chọn ngẫu nhiên một (Nguyệt Lượng Thố: VOB[GetRandomInt(1,8)]).</summary>
    public List<WorldBossPoint> Spawns { get; set; } = new();
    public string Source { get; set; } = "";

    private const string AppearsMarker = " xuất hiện ", AtPrefix = "tại ";
    /// <summary>Khu vực đọc từ lời rao gốc ("... xuất hiện tại Võ Đang !" → "Võ Đang"), để giao diện không ghi tay lệch với điểm xuất hiện.</summary>
    public string Location
    {
        get
        {
            int i = Announce.IndexOf(AppearsMarker, StringComparison.Ordinal);
            if (i < 0) return "";
            string place = Announce[(i + AppearsMarker.Length)..].TrimEnd(' ', '!');
            if (place.StartsWith(AtPrefix, StringComparison.Ordinal)) return place[AtPrefix.Length..];
            return place.Length == 0 ? "" : char.ToUpper(place[0]) + place[1..];
        }
    }
}

/// <summary>Boss thế giới một lần: edpy1 Vvp(giây) → CreateUnit tại rect, không hồi sinh.</summary>
public sealed class OnceWorldBossDef
{
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public double AtSeconds { get; set; }
    public string Announce { get; set; } = "";
    public WorldBossPoint Spawn { get; set; } = new();
    public string Source { get; set; } = "";
}

/// <summary>Boss xuất hiện sau khi một boss khác bị hạ (cHf6: Thi Hoàng chết → 600 giây sau Vạn Cốt Đế Hoàng, sống 600 giây).</summary>
public sealed class FollowUpBossDef
{
    public string AfterKill { get; set; } = "";
    public double DelaySeconds { get; set; }
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public WorldBossPoint Spawn { get; set; } = new();
    public double LifetimeSeconds { get; set; }
    public string Announce { get; set; } = "";
    public string DespawnAnnounce { get; set; } = "";
    public string Source { get; set; } = "";
}

public sealed class WorldBossScheduleData
{
    public List<HoangKimBossDef> HoangKim { get; set; } = new();
    public List<OnceWorldBossDef> Once { get; set; } = new();
    public List<FollowUpBossDef> FollowUps { get; set; } = new();
    public CaoThuData? CaoThu { get; set; }
    /// <summary>zCw: thưởng hạ boss thế giới theo unit.</summary>
    public Dictionary<string, WorldBossKillReward> KillRewards { get; set; } = new();

    public bool IsScheduled(string unitId) =>
        HoangKim.Any(h => h.UnitId == unitId) || Once.Any(o => o.UnitId == unitId) || FollowUps.Any(f => f.UnitId == unitId)
        || unitId == BoPhiYenRules.UnitId;
}

public enum WorldBossEventKind { Spawn, Despawn }

/// <summary>Sự kiện lịch boss: tạo boss (kèm lời rao và thời hạn) hoặc xoá boss Hoàng Kim hết giờ.</summary>
public readonly record struct WorldBossEvent(WorldBossEventKind Kind, string UnitId, string Name, double X, double Y,
    int Slot, double LifetimeSeconds, string Announce);

/// <summary>Trạng thái một ô TAB của boss Hoàng Kim: EA = lần xuất hiện tới, Fr = mốc hiển thị (hết giờ khi đang sống).</summary>
public readonly record struct HoangKimRemaining(int Slot, double Seconds, bool Alive);

public readonly record struct HoangKimTimer(int Slot, string Name, double NextSpawnAt, double? DespawnAt);

/// <summary>
/// Lịch boss thế giới theo đồng hồ trận (Fv, giây). Hoàng Kim: timer lặp chu kỳ P (lần đầu ở P), mỗi lần tạo boss sống tối đa
/// L giây (lKzoh mỗi 1s đếm L rồi RemoveUnit nếu chưa chết); một lần: timer một phát. Host gọi <see cref="Advance"/>.
/// </summary>
public sealed class WorldBossScheduler
{
    private readonly WorldBossScheduleData _data;
    private readonly Random _rng;
    private readonly Dictionary<int, double> _next = new();
    private readonly Dictionary<int, double> _despawnAt = new();
    private readonly HashSet<int> _onceFired = new();
    /// <summary>Ô giả cho boss nối tiếp: <see cref="FollowUpSlotBase"/> + chỉ số trong FollowUps.</summary>
    public const int FollowUpSlotBase = 1000;
    private readonly Dictionary<int, double> _followAt = new();

    public double Time { get; private set; }

    public WorldBossScheduler(WorldBossScheduleData data, Random rng)
    {
        _data = data;
        _rng = rng;
        foreach (var h in data.HoangKim) _next[h.Slot] = h.PeriodSeconds;
    }

    public List<WorldBossEvent> Advance(double dt)
    {
        Time += dt;
        var events = new List<WorldBossEvent>();
        foreach (var h in _data.HoangKim)
        {
            if (_despawnAt.TryGetValue(h.Slot, out double until) && Time >= until)
            {
                _despawnAt.Remove(h.Slot);
                events.Add(new(WorldBossEventKind.Despawn, h.UnitId, h.Name, 0, 0, h.Slot, 0, ""));
            }
            while (h.PeriodSeconds > 0 && Time >= _next[h.Slot])
            {
                double at = _next[h.Slot];
                _next[h.Slot] = at + h.PeriodSeconds;
                if (h.Spawns.Count == 0) continue;
                var p = h.Spawns[h.Spawns.Count == 1 ? 0 : _rng.Next(h.Spawns.Count)];
                _despawnAt[h.Slot] = at + h.LifetimeSeconds;
                events.Add(new(WorldBossEventKind.Spawn, h.UnitId, h.Name, p.X, p.Y, h.Slot, h.LifetimeSeconds, h.Announce));
            }
        }
        for (int i = 0; i < _data.Once.Count; i++)
        {
            var o = _data.Once[i];
            if (_onceFired.Contains(i) || Time < o.AtSeconds) continue;
            _onceFired.Add(i);
            events.Add(new(WorldBossEventKind.Spawn, o.UnitId, o.Name, o.Spawn.X, o.Spawn.Y, 0, 0, o.Announce));
        }
        for (int i = 0; i < _data.FollowUps.Count; i++)
        {
            var f = _data.FollowUps[i];
            int slot = FollowUpSlotBase + i;
            if (_despawnAt.TryGetValue(slot, out double until) && Time >= until)
            {
                _despawnAt.Remove(slot);
                events.Add(new(WorldBossEventKind.Despawn, f.UnitId, f.Name, 0, 0, slot, 0, f.DespawnAnnounce));
            }
            if (_followAt.TryGetValue(slot, out double at) && Time >= at)
            {
                _followAt.Remove(slot);
                _despawnAt[slot] = at + f.LifetimeSeconds;
                events.Add(new(WorldBossEventKind.Spawn, f.UnitId, f.Name, f.Spawn.X, f.Spawn.Y, slot, f.LifetimeSeconds, f.Announce));
            }
        }
        return events;
    }

    /// <summary>Một boss bị hạ: hẹn giờ các boss nối tiếp (cHf6 tạo timer mới mỗi lần, lần sau đè lần trước).</summary>
    public void NotifyUnitKilled(string unitId)
    {
        for (int i = 0; i < _data.FollowUps.Count; i++)
            if (_data.FollowUps[i].AfterKill == unitId) _followAt[FollowUpSlotBase + i] = Time + _data.FollowUps[i].DelaySeconds;
    }

    /// <summary>Boss Hoàng Kim chết: lKzoh thấy VjQ → đặt lại Fr = EA (ô TAB quay về đếm tới lần sau).</summary>
    public void NotifyKilled(int slot) => _despawnAt.Remove(slot);

    /// <summary>Giây còn lại của từng ô Hoàng Kim (đang sống: tới lúc biến mất; không: tới lần xuất hiện sau), gửi cho client.</summary>
    public List<HoangKimRemaining> Remaining() => Timers().Select(t => t.DespawnAt is double d
        ? new HoangKimRemaining(t.Slot, d - Time, true) : new HoangKimRemaining(t.Slot, t.NextSpawnAt - Time, false)).ToList();

    public IEnumerable<HoangKimTimer> Timers() => _data.HoangKim.Select(h => new HoangKimTimer(h.Slot, h.Name, _next[h.Slot],
        _despawnAt.TryGetValue(h.Slot, out double d) ? d : null));
}

/// <summary>Hồi sinh quái thế giới theo zzc/tC09 của map gốc.</summary>
public static class MobRespawnRules
{
    /// <summary>zzc: 10s; TAUREN +90; n01V +120; có Dxbf (Mật Thất) = 600; n04W +300.</summary>
    public static double Seconds(string unitId, bool isBoss, bool matThatSuMon)
    {
        double s = 10;
        if (isBoss) s += 90;
        if (unitId == "n01V") s += 120;
        if (matThatSuMon) s = 600;
        if (unitId == "n04W") s += 300;
        return s;
    }

    /// <summary>Quái có Dxbf (CREEP_MAT_THAT_SU_MON) trong object data.</summary>
    public static readonly HashSet<string> MatThatSuMon = new() { "n0A2", "n0A3", "n0A4", "n0A5", "n0A6" };

    /// <summary>
    /// tC09: quái không phải TAUREN hồi sinh thành Tinh Anh nếu GetRandomReal(0,100) ≤ 2 + OV, với OV = 2 − m6
    /// (mỗi 100 lần hạ của người giết: 17 − m6), m6 = 2.4 + May mắn (X7) của người giết.
    /// </summary>
    public static double EliteChancePct(double killerMayMan, bool hundredthKill) => 2 + (hundredthKill ? 17 : 2) - (2.4 + killerMayMan);

    /// <summary>zzl: công ×1.6, giáp ×2, nội phòng ×2, máu ×4.</summary>
    public const double EliteAttackMult = 1.6, EliteDefenseMult = 2, EliteHpMult = 4;
    public const string EliteNamePrefix = "[ Tinh Anh ] ";
}

public sealed class WorldBossPartyReward
{
    public int DanhVong { get; set; }
    public long Silver { get; set; }
    public int HoatBat { get; set; }
}

public sealed class WorldBossDropRange
{
    public int Min { get; set; }
    public int Max { get; set; }
    public double ChancePct { get; set; } = 100;
    public bool TuyetThe { get; set; }
}

public sealed class WorldBossLinhUan
{
    public int Tier { get; set; }
    public double ChancePct { get; set; }
}

public sealed class WorldBossStoneRoll
{
    public int Slot { get; set; }
    public int Min { get; set; }
    public int Max { get; set; }
}

public sealed class WorldBossKillReward
{
    public long KillerSilver { get; set; }
    public WorldBossPartyReward? Party { get; set; }
    public List<WorldBossDropRange> Items { get; set; } = new();
    public List<WorldBossDropRange> Gear { get; set; } = new();
    public List<WorldBossLinhUan> LinhUan { get; set; } = new();
    public List<WorldBossStoneRoll> Stones { get; set; } = new();
}

/// <summary>Kết quả tung thưởng zCw: chỉ số vật phẩm JASS rơi tại chỗ, đá cho người hạ (slot → số).</summary>
public sealed record WorldBossDrops(List<int> Items, List<(int slot, int qty)> Stones);

public static class WorldBossRewards
{
    /// <summary>zo5: GetRandomReal(0,100) ≤ m6; Vby: Linh Uẩn Phù zNT($F3 + 6·rand(1,3) + cấp).</summary>
    public static WorldBossDrops Roll(WorldBossKillReward r, Random rng, Func<int> tuyetThe)
    {
        var items = new List<int>();
        bool Hit(double pct) => pct >= 100 || rng.NextDouble() * 100 <= pct;
        foreach (var g in r.Gear)
            if (Hit(g.ChancePct)) items.Add(g.TuyetThe ? tuyetThe() : rng.Next(g.Min, g.Max + 1));
        foreach (var d in r.Items)
        {
            int idx = rng.Next(d.Min, d.Max + 1); // GetRandomInt được gọi trước khi zo5 tung xác suất
            if (Hit(d.ChancePct)) items.Add(idx);
        }
        foreach (var l in r.LinhUan)
        {
            int mz = rng.Next(1, 4);
            if (Hit(l.ChancePct)) items.Add(0xF3 + mz * 6 + l.Tier);
        }
        var stones = r.Stones.Select(s => (s.Slot, rng.Next(s.Min, s.Max + 1))).ToList();
        return new WorldBossDrops(items, stones);
    }
}
