using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>Linh mạch: chỗ khó tới trên núi để tọa thiền lấy chân khí. Vị trí đã đổi sang bố cục đang dùng.</summary>
public sealed record SpiritVein(string Id, string RegionId, string Name, double X, double Z);

/// <summary>Tọa thiền ở linh mạch của nội dung "Mở rộng". Mọi con số ở đây tự thiết kế.</summary>
public static class SpiritVeinRules
{
    public const double UseMeters = 3, SightMeters = 40, TickSeconds = 5;
    /// <summary>
    /// Mỗi nhịp 5 giây. Cả ngày đêm trung bình khoảng 55.000 chân khí mỗi giờ, trong khi đi phụ bản (20.000 tới 60.000
    /// mỗi lượt chừng 10 phút) được trên 200.000 mỗi giờ: linh mạch luôn dưới một phần ba nguồn cũ.
    /// </summary>
    public const long DayChanKhi = 60, NightChanKhi = 100;

    public static long PerTick(double hours) => WorldClock.IsNight(hours) ? NightChanKhi : DayChanKhi;
}

public enum TribulationState { Running, Passed, Failed }

/// <summary>
/// Thiên kiếp khi đột phá cảnh giới Đan Điền trong nội dung "Mở rộng" (tự thiết kế): đứng ngoài trời né sét trong một phút.
/// Bạn cùng phòng đứng gần thì chia bớt sét nhắm vào người độ kiếp.
/// </summary>
public sealed class Tribulation
{
    public const double Seconds = 60, FirstBolt = 3, WarnSeconds = 1.2, BoltRadius = 2.5;
    /// <summary>Phần máu tối đa mất khi trúng một tia; trúng tới khi chạm <see cref="HpFloor"/> thì thất bại, không chết.</summary>
    public const double BoltDamage = .2;
    /// <summary>Sét không bao giờ hạ máu xuống dưới mức này, để thua xong không bị quái gần đó đánh chết ngay.</summary>
    public const double HpFloor = .1;
    /// <summary>Khoảng cách giữa hai đợt sét ngắn dần từ đầu tới cuối.</summary>
    public const double SlowestWave = 2.4, FastestWave = 1.2;
    /// <summary>Tia lạc rơi quanh người độ kiếp; cảnh giới càng cao càng nhiều.</summary>
    public const double StrayMeters = 7;
    /// <summary>Rời xa chỗ bắt đầu quá mức này là bỏ cuộc.</summary>
    public const double LeashMeters = 30;
    /// <summary>Bạn đứng trong tầm này thì tính là hộ pháp.</summary>
    public const double GuardMeters = 12;
    public const int RetrySeconds = 600;
    /// <summary>Trong tầm 8 m quanh chỗ độ kiếp, ít nhất chừng này diện tích phải trống.</summary>
    public const double OpenMeters = 8, OpenShare = .7;

    public readonly record struct Bolt(double X, double Z, double At);

    private readonly double _x, _z;
    private readonly Random _rng;
    private readonly List<Bolt> _falling = new();
    private double _nextWave = FirstBolt - WarnSeconds;
    private int _wave;

    public Tribulation(int realm, double x, double z, Random rng) => (Realm, _x, _z, _rng) = (realm, x, z, rng);

    /// <summary>Cảnh giới sẽ đạt được.</summary>
    public int Realm { get; }
    public double Elapsed { get; private set; }
    public int StrayBolts => Math.Max(0, Realm - 2);

    /// <param name="people">Vị trí người độ kiếp, rồi tới các hộ pháp đang ở gần.</param>
    /// <param name="warn">Sét sắp rơi xuống đây sau <see cref="WarnSeconds"/>.</param>
    /// <param name="strike">Sét vừa đánh xuống.</param>
    public TribulationState Tick(double delta, IReadOnlyList<(double X, double Z)> people, Action<Bolt> warn, Action<Bolt> strike)
    {
        Elapsed += delta;
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            if (_falling[i].At > Elapsed) continue;
            var bolt = _falling[i];
            _falling.RemoveAt(i);
            strike(bolt);
        }
        var (x, z) = people[0];
        if (double.Hypot(x - _x, z - _z) > LeashMeters) return TribulationState.Failed;
        if (Elapsed >= Seconds) return TribulationState.Passed;
        if (Elapsed < _nextWave || Elapsed > Seconds - WarnSeconds) return TribulationState.Running;
        _nextWave += SlowestWave + (FastestWave - SlowestWave) * Elapsed / Seconds;
        var target = people[_wave++ % people.Count];
        Drop(target.X, target.Z);
        for (int i = 0; i < StrayBolts; i++)
        {
            double angle = _rng.NextDouble() * Math.Tau, meters = Math.Sqrt(_rng.NextDouble()) * StrayMeters;
            Drop(x + Math.Cos(angle) * meters, z + Math.Sin(angle) * meters);
        }
        return TribulationState.Running;

        void Drop(double bx, double bz)
        {
            var bolt = new Bolt(bx, bz, Elapsed + WarnSeconds);
            _falling.Add(bolt);
            warn(bolt);
        }
    }

    /// <summary>Trừ máu một người bị trúng.</summary>
    /// <returns>false nếu người đó không chịu nổi nữa.</returns>
    public static bool Hit(CombatEntity e, double maxHp)
    {
        double left = e.CurrentHp - maxHp * BoltDamage, floor = maxHp * HpFloor;
        e.CurrentHp = Math.Max(Math.Min(e.CurrentHp, floor), left);
        return left >= floor;
    }

    /// <summary>Chỗ này có đủ trống trải để né sét không.</summary>
    public static bool IsOpen(PathingMap map, double x, double z)
    {
        int open = 0, all = 0;
        for (double dx = -OpenMeters; dx <= OpenMeters; dx++)
            for (double dz = -OpenMeters; dz <= OpenMeters; dz++)
            {
                if (double.Hypot(dx, dz) > OpenMeters) continue;
                all++;
                if (map.IsWalkable(x + dx, z + dz)) open++;
            }
        return open >= all * OpenShare;
    }
}

/// <summary>Ngự kiếm phi hành của nội dung "Mở rộng" (tự thiết kế): bay thẳng trên cao tới những vùng đã đặt chân.</summary>
public sealed class SwordFlight
{
    /// <summary>Trạng thái gửi cho mọi máy trong lúc bay: nâng nhân vật lên cao và vẽ kiếm dưới chân.</summary>
    public const string AnimState = "Fly";
    public const double MetersPerSecond = 20, HeightMeters = 12;
    /// <summary>Võ Vương.</summary>
    public const int MinRealm = 3;
    /// <summary>Lệch tối đa giữa chỗ bấm đáp và chỗ đứng được gần nhất.</summary>
    public const double LandingMeters = 30;

    /// <summary>Có quái ở gần hơn mức này thì chưa bay lên được.</summary>
    public const double CalmMeters = 8;

    public (double X, double Z)? Goal { get; set; }
    /// <summary>Đang hạ xuống chỗ đã chọn, không đổi hướng nữa.</summary>
    public bool Landing { get; set; }
    /// <summary>Chỗ bay lên: thoát game giữa chừng thì lần sau đứng ở đây.</summary>
    public double TakeoffX { get; init; }
    public double TakeoffZ { get; init; }
    public bool WasInvulnerable { get; init; }
    /// <summary>Không nhắc lại lý do từ chối trước thời điểm này (giờ mô phỏng của host).</summary>
    public double QuietUntil { get; set; }

    /// <returns>Vị trí mới; không đổi khi đang lơ lửng.</returns>
    public (double X, double Z) Advance(double x, double z, double delta)
    {
        if (Goal is not { } goal) return (x, z);
        double left = double.Hypot(goal.X - x, goal.Z - z), step = MetersPerSecond * delta;
        if (left <= step) { Goal = null; return goal; }
        return (x + (goal.X - x) / left * step, z + (goal.Z - z) / left * step);
    }

    private static (double X, double Y) Tile(double x, double z)
        => ((x + WorldLayout.HalfExtent) / WorldLayout.TileMeters, (WorldLayout.HalfExtent - z) / WorldLayout.TileMeters);

    /// <summary>Có nằm trên phần thế giới đã nối không (hang động và phó bản thì không).</summary>
    public static bool OnJoinedLand(WorldLayout layout, double x, double z)
    {
        var (tx, ty) = Tile(x, z);
        return tx >= 0 && tx <= layout.TilesX && ty >= WorldLayout.SourceTiles && ty <= layout.TilesY;
    }

    /// <summary>Lý do không bay tới đây được; null nếu được.</summary>
    public static string? Refuse(WorldLayout layout, ProgressionState p, double x, double z)
    {
        if (!OnJoinedLand(layout, x, z)) return "Không bay ra ngoài thế giới được.";
        return ExplorationRules.RegionAt(layout, x, z) is { } id && !p.Exploration.Visited.Contains(id)
            ? "Chỉ ngự kiếm tới được những vùng đã từng đặt chân." : null;
    }

    /// <summary>Chỗ đáp gần đây nhất mà sau đó đi bộ tiếp được; null nếu quanh đây không có.</summary>
    public static (double X, double Z)? LandingAt(PathingMap map, WorldLayout layout, double x, double z)
        => SeamlessRoads.NearestReachable(map, layout, x, z) is { } at && double.Hypot(at.x - x, at.z - z) <= LandingMeters ? at : null;
}
