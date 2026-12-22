using System;
using System.Collections.Generic;

namespace VLKT.Core.AutoPlay;

/// <summary>
/// Trạng thái nội bộ của auto theo phiên (không lưu vào save):
/// điểm neo, chống kẹt, danh sách đen, lịch sử mất máu 3s, thông báo đã báo, nhật ký.
/// </summary>
public sealed class AutoPlayState
{
    /// <summary>Lúc Auto bắt đầu thấy nhân vật đang niệm chiêu (-1 = không niệm).</summary>
    public double ChannelSinceSeconds { get; set; } = -1;
    public AutoSequence Sequence { get; } = new();
    public bool HasAnchor { get; private set; }
    public double AnchorX { get; private set; }
    public double AnchorZ { get; private set; }

    // Theo dõi thời gian vào trận (cho điều kiện bộc phát >= 2s)
    public string LastCombatTargetId { get; set; } = "";
    public double CombatStartSeconds { get; set; } = -1;

    // Lịch sử % máu trong 3 giây gần nhất
    private readonly Queue<(double Time, double HpPct)> _hpHistory = new();

    // Chống kẹt mức 3
    public string LastMoveTargetId { get; set; } = "";
    public double LastMoveCheckTime { get; set; } = -1;
    public double LastMoveCheckX { get; set; }
    public double LastMoveCheckZ { get; set; }
    public bool WasMovingTowardTarget { get; set; }

    // Danh sách đen quái: entityId -> thời điểm hết hạn
    public Dictionary<string, double> BlacklistUntil { get; } = new();

    // Chống lặp cảnh báo toast
    public HashSet<string> SentWarnings { get; } = new();

    // Nhật ký 50 dòng (dùng ở giai đoạn 6, có sẵn từ đầu)
    public AutoPlayLog Log { get; } = new();

    public void SetAnchor(double x, double z)
    {
        BlacklistUntil.Remove("anchor");
        BlacklistUntil.Remove("retreat");
        HasAnchor = true;
        AnchorX = x;
        AnchorZ = z;
    }

    public void ClearAnchor() => HasAnchor = false;

    public void ResetSession()
    {
        Sequence.Reset();
        ChannelSinceSeconds = -1;
        ClearAnchor();
        LastCombatTargetId = "";
        CombatStartSeconds = -1;
        _hpHistory.Clear();
        LastMoveTargetId = "";
        LastMoveCheckTime = -1;
        WasMovingTowardTarget = false;
        BlacklistUntil.Clear();
        SentWarnings.Clear();
    }

    public void RecordHpSample(double now, double hpPct)
    {
        _hpHistory.Enqueue((now, hpPct));
        while (_hpHistory.Count > 0 && now - _hpHistory.Peek().Time > 3.05)
            _hpHistory.Dequeue();
    }

    /// <summary>Tỉ lệ % máu tối đa đã mất trong 3 giây gần nhất (max trước đó - hiện tại).</summary>
    public double RecentHpLossPct3s(double currentHpPct)
    {
        double maxHpPct = currentHpPct;
        foreach (var (_, hp) in _hpHistory)
            if (hp > maxHpPct) maxHpPct = hp;
        return Math.Max(0, maxHpPct - currentHpPct);
    }

    public void UpdateCombatTimer(double now, AutoEntityInfo? target)
    {
        if (target == null || !target.IsAlive)
        {
            LastCombatTargetId = "";
            CombatStartSeconds = -1;
            return;
        }
        if (CombatStartSeconds < 0)
        {
            CombatStartSeconds = now;
            LastCombatTargetId = target.Id;
        }
    }

    public double CombatElapsedSeconds(double now) =>
        CombatStartSeconds < 0 ? 0 : Math.Max(0, now - CombatStartSeconds);

    public bool IsBlacklisted(string targetId, double now)
    {
        if (string.IsNullOrEmpty(targetId)) return false;
        if (!BlacklistUntil.TryGetValue(targetId, out double until)) return false;
        if (now >= until)
        {
            BlacklistUntil.Remove(targetId);
            return false;
        }
        return true;
    }

    public void Blacklist(string targetId, double now, double durationSeconds = 10.0)
    {
        if (!string.IsNullOrEmpty(targetId))
            BlacklistUntil[targetId] = now + durationSeconds;
    }

    public bool TryMarkWarningSent(string key) => !string.IsNullOrEmpty(key) && SentWarnings.Add(key);
}

public sealed record AutoLogEntry(double TimeSeconds, string Action, string Reason, string Result = "");

/// <summary>Vòng đệm nhật ký auto, giữ tối đa MaxEntries dòng.</summary>
public sealed class AutoPlayLog
{
    public const int DefaultCapacity = 50;
    private readonly int _capacity;
    private readonly List<AutoLogEntry> _entries = new();

    public AutoPlayLog(int capacity = DefaultCapacity) => _capacity = Math.Max(1, capacity);

    public IReadOnlyList<AutoLogEntry> Entries => _entries;

    public void Add(double timeSeconds, string action, string reason, string result = "")
    {
        if (_entries.Count >= _capacity) _entries.RemoveAt(0);
        _entries.Add(new AutoLogEntry(timeSeconds, action, reason, result));
    }

    public void UpdateLastResult(string result)
    {
        if (_entries.Count == 0) return;
        var last = _entries[^1];
        _entries[^1] = last with { Result = result };
    }

    public void Clear() => _entries.Clear();
}
