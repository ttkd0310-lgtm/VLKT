namespace VLKT.Core;

/// <summary>
/// Ánh xạ đồng hồ mô phỏng của host sang đồng hồ máy này để vẽ thực thể trễ một khoảng cố định.
/// Độ lệch lấy theo gói đến sớm nhất (ít trễ nhất); gói đến muộn kéo độ lệch xuống từ từ,
/// nên ping tăng thì vẫn theo kịp mà một gói chậm lẻ không làm hình giật lùi.
/// </summary>
public sealed class SnapshotClock
{
    /// <summary>Tốc độ tối đa độ lệch được kéo xuống khi gói đến muộn hơn (giây trên giây).</summary>
    public const double DriftDownPerSecond = 0.05;

    /// <summary>Gói muộn hơn ước lượng quá mức này coi như host khởi động lại / đổi phòng: đặt lại đồng hồ.</summary>
    public const double ResetThresholdSeconds = 1.0;

    private bool _initialized;
    private double _offset;
    private double _lastLocal;

    public bool IsInitialized => _initialized;
    public double Offset => _offset;

    public void Observe(double hostTime, double localTime)
    {
        double sample = hostTime - localTime;
        if (!_initialized || sample > _offset || sample < _offset - ResetThresholdSeconds)
        {
            _offset = sample;
        }
        else
        {
            double elapsed = Math.Max(0, localTime - _lastLocal);
            _offset = Math.Max(sample, _offset - DriftDownPerSecond * elapsed);
        }
        _initialized = true;
        _lastLocal = localTime;
    }

    /// <summary>Thời điểm (theo đồng hồ host) cần vẽ: hiện tại trừ độ trễ đệm.</summary>
    public double RenderTime(double localTime, double delaySeconds) => localTime + _offset - delaySeconds;
}

/// <summary>
/// Đồng hồ vẽ người/quái khác. Bình thường trễ hai nhịp snapshot; khi gói đến muộn thất thường (VPN, wifi, host khựng)
/// thì tự trễ thêm đúng bằng độ muộn vừa thấy để không hết mẫu rồi đứng hình, mạng êm lại thì rút dần về mức thường.
/// Thời điểm vẽ luôn tiến, chạy nhanh/chậm hơn thật tối đa <see cref="MaxSlew"/> khi cần bù nên không giật.
/// </summary>
public sealed class SnapshotPlayout
{
    public const double BaseIntervals = 2.0;
    /// <summary>Trần độ trễ: hơn nữa thì thà khựng còn hơn thấy quái chậm quá lâu.</summary>
    public const double MaxDelaySeconds = 0.3;
    /// <summary>Độ muộn đã thấy phai đi chừng này giây mỗi giây (muộn 100 ms thì 5 giây sau mới hết).</summary>
    public const double JitterDecayPerSecond = 0.02;
    public const double MaxSlew = 0.1;
    /// <summary>Lệch quá mức này (vào phòng, máy treo lâu) thì nhảy thẳng thay vì đuổi dần.</summary>
    public const double SnapSeconds = 0.5;

    private readonly SnapshotClock _clock = new();
    private double _jitter, _interval = 0.05, _lastObserve, _lastAdvance, _render;
    private bool _running;

    public bool IsInitialized => _clock.IsInitialized;
    public double DelaySeconds => Math.Min(MaxDelaySeconds, BaseIntervals * _interval + _jitter);

    public void Observe(double hostTime, double localTime, double intervalSeconds)
    {
        _interval = intervalSeconds;
        bool first = !_clock.IsInitialized;
        _clock.Observe(hostTime, localTime);
        if (first) _lastObserve = localTime;
        double late = Math.Clamp(_clock.Offset - (hostTime - localTime), 0, MaxDelaySeconds);
        _jitter = Math.Max(late, _jitter - JitterDecayPerSecond * Math.Max(0, localTime - _lastObserve));
        _lastObserve = localTime;
    }

    /// <summary>Gọi mỗi khung hình; trả thời điểm (đồng hồ host) cần vẽ.</summary>
    public double Advance(double localTime)
    {
        double wanted = _clock.RenderTime(localTime, DelaySeconds);
        double dt = Math.Max(0, localTime - _lastAdvance);
        _lastAdvance = localTime;
        double error = wanted - (_render + dt);
        if (!_running || Math.Abs(error) > SnapSeconds)
        {
            _running = _clock.IsInitialized;
            return _render = wanted;
        }
        double slew = MaxSlew * dt;
        return _render += dt + Math.Clamp(error, -slew, slew);
    }
}

/// <summary>
/// Dãy vị trí của một thực thể theo thời gian host. Vẽ bằng nội suy giữa hai mẫu bao quanh thời điểm vẽ,
/// nên mất một hai snapshot thì thực thể vẫn đi đều thay vì đứng rồi nhảy.
/// </summary>
public sealed class PositionTimeline
{
    /// <summary>Hai mẫu cách nhau quá mức này là dịch chuyển tức thời: nhảy thẳng, không trượt ngang bản đồ.</summary>
    public const double TeleportMeters = 8.0;

    /// <summary>Hết mẫu mới thì đi tiếp theo vận tốc cuối tối đa chừng này giây rồi đứng lại.</summary>
    public const double MaxExtrapolateSeconds = 0.1;

    public const int MaxSamples = 32;

    private readonly List<(double T, double X, double Z)> _samples = new();

    public int Count => _samples.Count;

    public void Add(double time, double x, double z)
    {
        if (_samples.Count > 0 && time <= _samples[^1].T) return;
        _samples.Add((time, x, z));
        if (_samples.Count > MaxSamples) _samples.RemoveAt(0);
    }

    public void Clear() => _samples.Clear();

    public bool TrySample(double time, out double x, out double z)
    {
        x = z = 0;
        if (_samples.Count == 0) return false;

        // Bỏ các mẫu đã qua nhưng luôn giữ hai mẫu cuối để còn tính vận tốc khi phải ngoại suy.
        while (_samples.Count >= 3 && _samples[1].T <= time) _samples.RemoveAt(0);

        var a = _samples[0];
        if (time <= a.T || _samples.Count == 1)
        {
            (x, z) = (a.X, a.Z);
            return true;
        }

        var b = _samples[1];
        if (time >= b.T)
        {
            // Hết mẫu mới (mất gói): đi tiếp theo vận tốc cuối trong thời gian ngắn rồi đứng lại.
            (x, z) = (b.X, b.Z);
            if (Distance(a, b) <= TeleportMeters)
            {
                double ahead = Math.Min(time - b.T, MaxExtrapolateSeconds);
                double dt = b.T - a.T;
                x += (b.X - a.X) / dt * ahead;
                z += (b.Z - a.Z) / dt * ahead;
            }
            return true;
        }

        if (Distance(a, b) > TeleportMeters)
        {
            (x, z) = (a.X, a.Z);
            return true;
        }
        double t = (time - a.T) / (b.T - a.T);
        x = a.X + (b.X - a.X) * t;
        z = a.Z + (b.Z - a.Z) * t;
        return true;
    }

    private static double Distance((double T, double X, double Z) a, (double T, double X, double Z) b)
        => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
}
