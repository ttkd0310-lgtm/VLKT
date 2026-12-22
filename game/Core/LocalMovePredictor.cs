using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Dự đoán di chuyển của chính nhân vật trên máy khách co-op: đi ngay theo lệnh chuột thay vì chờ host trả snapshot
/// (độ trễ = ping + chu kỳ snapshot). Bước đi giống host: A* cùng PathingMap, tốc độ từ host, cùng ngưỡng bỏ waypoint,
/// trượt tường bằng TryResolveStep. Host vẫn là gốc: nếu vị trí host lệch khỏi vết đi gần đây quá ngưỡng thì
/// bỏ dự đoán và theo host (bị choáng, bị đẩy, khinh công…).
/// </summary>
public sealed class LocalMovePredictor
{
    /// <summary>Phải tới đúng waypoint rồi mới rẽ: A* chỉ bảo đảm đoạn nối giữa hai waypoint là trống, rẽ sớm sẽ quệt góc tường rồi kẹt.</summary>
    public const double WaypointReach = 0.02;
    /// <summary>Lệch tối đa giữa vị trí host và vết đi dự đoán trước khi chịu theo host.</summary>
    public const double DivergeMeters = 1.6;
    /// <summary>Độ dài vết đi giữ lại để so với vị trí host (host trễ khoảng ping + 1 snapshot).</summary>
    public const double TrailSeconds = 1.2;
    /// <summary>Thời gian dừng sau khi tới đích vẫn còn tin dự đoán, chờ host tới cùng chỗ.</summary>
    public const double SettleSeconds = 0.6;

    private readonly Queue<(double x, double z)> _waypoints = new();
    private (double x, double z) _goal;
    private double _stopWithin;
    private readonly List<(double t, double x, double z)> _trail = new();
    private double _clock, _settle;

    public double X { get; private set; }
    public double Z { get; private set; }
    public bool HasPosition { get; private set; }
    /// <summary>Đang tự đi theo lệnh (true) hay đang theo vị trí host.</summary>
    public bool Active { get; private set; }
    public bool IsMoving => Active && _waypoints.Count > 0;
    public double FacingDeg { get; private set; }

    /// <summary>
    /// Lệnh đi mới từ người chơi. Trả false khi không tìm được đường (để host tự xử lý).
    /// <paramref name="stopWithin"/> &gt; 0: dừng khi còn cách đích chừng đó (đuổi tới tầm đánh như host).
    /// </summary>
    public bool Order(PathingMap? map, double goalX, double goalZ, double stopWithin = 0)
    {
        if (!HasPosition) return false;
        _goal = (goalX, goalZ);
        _stopWithin = Math.Max(0, stopWithin);
        _waypoints.Clear();
        if (_stopWithin > 0 && Math.Sqrt((goalX - X) * (goalX - X) + (goalZ - Z) * (goalZ - Z)) <= _stopWithin)
        {
            // Đã trong tầm: không đi, chỉ quay mặt về mục tiêu.
            FacingDeg = Math.Atan2(-(goalZ - Z), goalX - X) * (180.0 / Math.PI);
            if (!Active) { _trail.Clear(); Mark(); }
            Active = true;
            _settle = 0;
            return true;
        }
        if (map == null) _waypoints.Enqueue((goalX, goalZ));
        else
        {
            var path = Pathfinder.FindPath(map, X, Z, goalX, goalZ, maxExpandedNodes: 12000);
            if (path.Count == 0) { Cancel(); return false; }
            foreach (var p in path) _waypoints.Enqueue(p);
        }
        if (!Active) { _trail.Clear(); Mark(); }
        Active = true;
        _settle = 0;
        return true;
    }

    /// <summary>Bỏ dự đoán, theo host (lệnh đánh, nhặt đồ, ra chiêu…).</summary>
    public void Cancel()
    {
        Active = false;
        _waypoints.Clear();
        _trail.Clear();
    }

    /// <summary>Tiến một khung. speedMps = tốc độ chạy hiệu lực /64 như host.</summary>
    public void Step(PathingMap? map, double dt, double speedMps, bool canMove)
    {
        _clock += dt;
        if (!Active) return;
        if (canMove)
        {
            if (_stopWithin > 0 && _waypoints.Count > 0 &&
                Math.Sqrt((_goal.x - X) * (_goal.x - X) + (_goal.z - Z) * (_goal.z - Z)) <= _stopWithin)
                _waypoints.Clear();
            while (_waypoints.Count > 0)
            {
                var wp = _waypoints.Peek();
                if (Math.Sqrt((wp.x - X) * (wp.x - X) + (wp.z - Z) * (wp.z - Z)) < WaypointReach) _waypoints.Dequeue();
                else break;
            }
            if (_waypoints.Count > 0)
            {
                var (tx, tz) = _waypoints.Peek();
                double dx = tx - X, dz = tz - Z, dist = Math.Sqrt(dx * dx + dz * dz);
                if (dist >= 0.02)
                {
                    double step = Math.Min(dist, Math.Max(0, speedMps) * dt);
                    double nx = X + dx / dist * step, nz = Z + dz / dist * step;
                    if (map != null)
                    {
                        if (map.TryResolveStep(X, Z, nx, nz, PathingMap.DefaultActorRadius, out double rx, out double rz)) { nx = rx; nz = rz; }
                        else { nx = X; nz = Z; }
                    }
                    if (Math.Abs(nx - X) + Math.Abs(nz - Z) > 1e-6)
                    {
                        FacingDeg = Math.Atan2(-dz, dx) * (180.0 / Math.PI);
                        X = nx; Z = nz;
                    }
                }
            }
        }
        Mark();
        if (_waypoints.Count == 0)
        {
            _settle += dt;
            if (_settle >= SettleSeconds) Cancel();
        }
    }

    /// <summary>
    /// Nhận vị trí host (snapshot). Khi không dự đoán: lấy luôn vị trí host. Khi đang dự đoán: nếu host không nằm gần
    /// vết đi gần đây thì coi như lệch (bị khống chế, bị kéo…) và chuyển sang theo host. Trả true nếu vừa bỏ dự đoán.
    /// </summary>
    public bool Reconcile(double hostX, double hostZ)
    {
        if (!HasPosition || !Active)
        {
            X = hostX; Z = hostZ; HasPosition = true;
            return false;
        }
        double best = double.MaxValue;
        foreach (var p in _trail)
        {
            double d = (p.x - hostX) * (p.x - hostX) + (p.z - hostZ) * (p.z - hostZ);
            if (d < best) best = d;
        }
        if (best <= DivergeMeters * DivergeMeters) return false;
        Cancel();
        X = hostX; Z = hostZ;
        return true;
    }

    private void Mark()
    {
        _trail.Add((_clock, X, Z));
        int drop = 0;
        while (drop < _trail.Count - 1 && _clock - _trail[drop].t > TrailSeconds) drop++;
        if (drop > 0) _trail.RemoveRange(0, drop);
    }
}

/// <summary>Giới hạn lệnh đi khi giữ chuột phải: tối đa Hz lần/giây và chỉ khi đích đổi đủ xa.</summary>
public sealed class MoveOrderThrottle
{
    public double MinInterval { get; init; } = 0.1;
    public double MinGoalDelta { get; init; } = 0.5;
    private double _since = double.MaxValue;
    private double _lastX = double.NaN, _lastZ = double.NaN;

    public void Tick(double dt) { if (_since < double.MaxValue) _since += dt; }

    /// <summary>Lệnh từ cú click: luôn gửi và đặt lại mốc.</summary>
    public void Force(double x, double z) { _since = 0; _lastX = x; _lastZ = z; }

    /// <summary>Lệnh từ giữ chuột: true nếu nên gửi.</summary>
    public bool ShouldSend(double x, double z)
    {
        if (_since < MinInterval) return false;
        if (!double.IsNaN(_lastX) && Math.Sqrt((x - _lastX) * (x - _lastX) + (z - _lastZ) * (z - _lastZ)) < MinGoalDelta) return false;
        Force(x, z);
        return true;
    }
}
