using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>
/// Ghi lại một buổi chơi để xem lại sau: dòng sự kiện (JSONL) và bảng tổng hợp theo chiêu, lỗi, hiệu năng.
/// Không đổi luật chơi; mọi hàm đều an toàn khi gọi từ nhiều luồng. Tắt khi <see cref="Active"/> là null.
/// </summary>
public sealed class PlaytestRecorder
{
    /// <summary>Bộ ghi của buổi chơi hiện tại; null nghĩa là không ghi.</summary>
    public static PlaytestRecorder? Active { get; set; }

    public const int MaxDistinctErrors = 200, MaxTextLength = 400, MaxPendingCasts = 4096;

    /// <summary>Thống kê một chiêu của một loại người thi triển (nhánh môn phái hoặc loại quái).</summary>
    public sealed class SkillStat
    {
        public int Casts { get; set; }
        /// <summary>Lần thi triển có ít nhất một đòn đánh ra (trúng hoặc trượt đều tính).</summary>
        public int CastsWithStrike { get; set; }
        public int Strikes { get; set; }
        /// <summary>Đòn không chạm mục tiêu nào.</summary>
        public int EmptyStrikes { get; set; }
        public int Hits { get; set; }
        public int Dodged { get; set; }
        public int Crits { get; set; }
        public int Kills { get; set; }
        public double Damage { get; set; }
        public double MaxHit { get; set; }
    }

    public sealed class ErrorStat
    {
        public int Count { get; set; }
        public double FirstAt { get; set; }
        public double LastAt { get; set; }
    }

    private sealed class Window
    {
        public int N; public double Sum, Max;
        public void Add(double v) { N++; Sum += v; if (v > Max) Max = v; }
        public double Avg => N == 0 ? 0 : Sum / N;
        public void Reset() { N = 0; Sum = 0; Max = 0; }
    }

    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly JsonSerializerOptions JsonIndented = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };

    private readonly object _lock = new();
    private readonly Func<double> _now;
    private readonly List<string> _pendingLines = new();
    private readonly SortedDictionary<string, SkillStat> _skills = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ErrorStat> _errors = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, int> _counters = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _castsAwaitingStrike = new();
    private readonly Window _frame = new(), _hostTick = new(), _snapBytes = new();
    private int _slowFrames, _snapshotsReceived, _snapshotsLost, _totalFrames, _totalSlowFrames;
    private long _lastSnapshotSeq = -1;
    private double _worstFrameMs, _worstHostTickMs;
    private readonly Dictionary<string, object?> _header;

    public string EventsPath { get; }
    public string SummaryPath { get; }

    /// <param name="now">Đồng hồ giây tính từ lúc bắt đầu; null dùng đồng hồ thật.</param>
    public PlaytestRecorder(string directory, string sessionName, IReadOnlyDictionary<string, object?> header, Func<double>? now = null)
    {
        Directory.CreateDirectory(directory);
        EventsPath = Path.Combine(directory, sessionName + ".events.jsonl");
        SummaryPath = Path.Combine(directory, sessionName + ".summary.json");
        if (now == null) { var sw = Stopwatch.StartNew(); now = () => sw.Elapsed.TotalSeconds; }
        _now = now;
        _header = new Dictionary<string, object?>(header);
        Event("session_start", header.Select(kv => (kv.Key, kv.Value)).ToArray());
    }

    /// <summary>Tên file buổi chơi: thời điểm bắt đầu theo giờ máy.</summary>
    public static string SessionName(DateTime localStart) => localStart.ToString("yyyyMMdd-HHmmss");

    /// <summary>Thêm thông tin vào đầu bảng tổng hợp (ví dụ vai trò host/khách biết sau khi vào phòng).</summary>
    public void SetHeader(string key, object? value)
    {
        lock (_lock) _header[key] = value;
    }

    public void Event(string type, params (string key, object? value)[] fields)
    {
        var row = new Dictionary<string, object?> { ["t"] = Math.Round(_now(), 2), ["type"] = type };
        foreach (var (key, value) in fields) row[key] = value is string s ? Clip(s) : value;
        string line = JsonSerializer.Serialize(row, Json);
        lock (_lock)
        {
            _pendingLines.Add(line);
            _counters[type] = _counters.GetValueOrDefault(type) + 1;
        }
    }

    /// <summary>Một lần thi triển. <paramref name="caster"/> là nhãn loại người thi triển, ví dụ "ngu_doc/co_su" hay "mob:n00R".</summary>
    public void Cast(int castId, string caster, string skillId)
    {
        string key = caster + "|" + skillId;
        lock (_lock)
        {
            Stat(key).Casts++;
            if (_castsAwaitingStrike.Count >= MaxPendingCasts) _castsAwaitingStrike.Clear();
            _castsAwaitingStrike[castId] = key;
        }
    }

    public void Strike(int castId, string caster, string skillId, int hits, int dodged, int crits, int kills, double damage, double maxHit)
    {
        string key = caster + "|" + skillId;
        lock (_lock)
        {
            var s = Stat(key);
            if (_castsAwaitingStrike.Remove(castId)) s.CastsWithStrike++;
            s.Strikes++;
            if (hits + dodged == 0) s.EmptyStrikes++;
            s.Hits += hits; s.Dodged += dodged; s.Crits += crits; s.Kills += kills;
            s.Damage += damage;
            if (maxHit > s.MaxHit) s.MaxHit = maxHit;
        }
    }

    /// <summary>Lỗi hoặc cảnh báo của game. Lỗi trùng nội dung chỉ đếm, không ghi lại thành dòng mới.</summary>
    public void Error(string kind, string text, string? where = null)
    {
        string key = kind + ": " + Clip(text) + (string.IsNullOrEmpty(where) ? "" : " @ " + where);
        bool first = false;
        double t = Math.Round(_now(), 2);
        lock (_lock)
        {
            if (_errors.TryGetValue(key, out var e)) { e.Count++; e.LastAt = t; }
            else if (_errors.Count < MaxDistinctErrors) { _errors[key] = new ErrorStat { Count = 1, FirstAt = t, LastAt = t }; first = true; }
        }
        if (first) Event("error", ("kind", kind), ("text", text), ("where", where));
    }

    public void Frame(double seconds)
    {
        double ms = seconds * 1000;
        lock (_lock)
        {
            _frame.Add(ms);
            _totalFrames++;
            if (ms > 50) { _slowFrames++; _totalSlowFrames++; }
            if (ms > _worstFrameMs) _worstFrameMs = ms;
        }
    }

    public void HostTick(double milliseconds)
    {
        lock (_lock)
        {
            _hostTick.Add(milliseconds);
            if (milliseconds > _worstHostTickMs) _worstHostTickMs = milliseconds;
        }
    }

    public void SnapshotSent(int bytes)
    {
        lock (_lock) _snapBytes.Add(bytes);
    }

    /// <summary>Khách nhận được một khung trạng thái; số thứ tự nhảy cóc được tính là khung mất.</summary>
    public void SnapshotReceived(long sequence)
    {
        lock (_lock)
        {
            _snapshotsReceived++;
            if (_lastSnapshotSeq >= 0 && sequence > _lastSnapshotSeq + 1) _snapshotsLost += (int)Math.Min(1000, sequence - _lastSnapshotSeq - 1);
            if (sequence > _lastSnapshotSeq) _lastSnapshotSeq = sequence;
        }
    }

    /// <summary>Ghi một dòng "perf" cho khoảng thời gian vừa qua rồi đặt lại bộ đếm. Gọi định kỳ (khoảng 10 giây).</summary>
    public void PerfSample(params (string key, object? value)[] extra)
    {
        var fields = new List<(string, object?)>();
        lock (_lock)
        {
            if (_frame.N > 0)
            {
                fields.Add(("fps", Math.Round(1000.0 / Math.Max(0.001, _frame.Avg), 1)));
                fields.Add(("frameMaxMs", Math.Round(_frame.Max, 1)));
                fields.Add(("slowFrames", _slowFrames));
            }
            if (_hostTick.N > 0)
            {
                fields.Add(("hostTickAvgMs", Math.Round(_hostTick.Avg, 2)));
                fields.Add(("hostTickMaxMs", Math.Round(_hostTick.Max, 2)));
            }
            if (_snapBytes.N > 0)
            {
                fields.Add(("snapSent", _snapBytes.N));
                fields.Add(("snapAvgBytes", Math.Round(_snapBytes.Avg)));
                fields.Add(("snapMaxBytes", _snapBytes.Max));
            }
            if (_snapshotsReceived > 0 || _snapshotsLost > 0)
            {
                fields.Add(("snapReceived", _snapshotsReceived));
                fields.Add(("snapLost", _snapshotsLost));
            }
            _frame.Reset(); _hostTick.Reset(); _snapBytes.Reset();
            _slowFrames = 0; _snapshotsReceived = 0; _snapshotsLost = 0;
        }
        fields.AddRange(extra);
        Event("perf", fields.ToArray());
    }

    /// <summary>Ghi các dòng đang chờ ra file sự kiện và viết lại bảng tổng hợp.</summary>
    public void Flush()
    {
        string[] lines;
        string summary;
        lock (_lock)
        {
            lines = _pendingLines.ToArray();
            _pendingLines.Clear();
            summary = JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["header"] = _header,
                ["seconds"] = Math.Round(_now(), 1),
                ["eventCounts"] = _counters,
                ["frames"] = _totalFrames,
                ["slowFrames"] = _totalSlowFrames,
                ["worstFrameMs"] = Math.Round(_worstFrameMs, 1),
                ["worstHostTickMs"] = Math.Round(_worstHostTickMs, 2),
                ["skills"] = _skills,
                ["errors"] = _errors.OrderByDescending(e => e.Value.Count).ToDictionary(e => e.Key, e => e.Value),
            }, JsonIndented);
        }
        try
        {
            if (lines.Length > 0) File.AppendAllLines(EventsPath, lines, new UTF8Encoding(false));
            string temp = SummaryPath + ".tmp";
            File.WriteAllText(temp, summary, new UTF8Encoding(false));
            File.Move(temp, SummaryPath, overwrite: true);
        }
        catch (IOException) { /* Ổ đĩa bận hoặc đầy: bỏ lượt ghi này, không làm hỏng buổi chơi. */ }
        catch (UnauthorizedAccessException) { }
    }

    public IReadOnlyDictionary<string, SkillStat> SkillStats
    {
        get { lock (_lock) return new Dictionary<string, SkillStat>(_skills); }
    }

    public IReadOnlyDictionary<string, ErrorStat> ErrorStats
    {
        get { lock (_lock) return new Dictionary<string, ErrorStat>(_errors); }
    }

    private SkillStat Stat(string key)
    {
        if (!_skills.TryGetValue(key, out var s)) _skills[key] = s = new SkillStat();
        return s;
    }

    private static string Clip(string s) => s.Length <= MaxTextLength ? s : s[..MaxTextLength] + "…";
}
