using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.Tools;

/// <summary>
/// Mở bộ ghi buổi chơi khi game chạy và nạp cho nó những gì chỉ phía Godot biết: thời gian khung hình,
/// độ trễ mạng, bộ nhớ, lỗi của engine, tin hệ thống và kết quả phụ bản. File nằm ở &lt;repo&gt;/playtest-logs.
/// Tắt bằng tham số người dùng "no-playtest-log".
/// </summary>
public partial class PlaytestProbe : Node
{
    public const double SampleSeconds = 10;
    public const int KeepSessions = 60;

    private readonly CoopNetworkManager _net;
    private readonly string _contentHash;
    private PlaytestRecorder? _rec;
    private PlaytestLogger? _logger;
    private double _sampleAccum;
    private string _role = "";

    public PlaytestProbe(CoopNetworkManager net, string contentHash)
    {
        _net = net;
        _contentHash = contentHash;
    }

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Contains("no-playtest-log")) return;
        string dir = Path.Combine(ProjectPaths.RepoRoot, "playtest-logs");
        try
        {
            var start = DateTime.Now;
            _rec = new PlaytestRecorder(dir, PlaytestRecorder.SessionName(start), new Dictionary<string, object?>
            {
                ["started"] = start.ToString("yyyy-MM-dd HH:mm:ss"),
                ["protocol"] = NetProtocol.Version,
                ["contentHash"] = _contentHash,
                ["args"] = string.Join(" ", args),
                ["gpu"] = RenderingServer.GetVideoAdapterName(),
                ["cpu"] = OS.GetProcessorName(),
                ["cores"] = OS.GetProcessorCount(),
                ["os"] = OS.GetName() + " " + OS.GetVersion(),
                ["window"] = DisplayServer.WindowGetSize().ToString(),
                ["debugBuild"] = OS.IsDebugBuild(),
            });
            PruneOldSessions(dir);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[Playtest] Không mở được thư mục ghi buổi chơi {dir}: {e.Message}");
            return;
        }
        PlaytestRecorder.Active = _rec;
        _logger = new PlaytestLogger(_rec);
        OS.AddLogger(_logger);
        _net.OnSystemMessage += OnSystemMessage;
        _net.OnChatMessage += OnChat;
        _net.OnDungeonResult += OnDungeonResult;
        GD.Print($"[Playtest] Ghi buổi chơi vào {_rec.EventsPath}");
    }

    private void OnSystemMessage(string msg) => _rec?.Event("msg", ("text", msg));
    private void OnChat(string who, string msg) => _rec?.Event("chat", ("who", who), ("text", msg));
    private void OnDungeonResult(string name, bool ok, int seconds, int stages, int gold, int chanKhi, string reason) =>
        _rec?.Event("dungeon_result", ("dungeon", name), ("success", ok), ("seconds", seconds), ("stages", stages),
            ("gold", gold), ("chanKhi", chanKhi), ("reason", reason));

    public override void _Process(double delta)
    {
        if (_rec == null) return;
        _rec.Frame(delta);
        _sampleAccum += delta;
        if (_sampleAccum < SampleSeconds) return;
        _sampleAccum = 0;

        int peers = Multiplayer.MultiplayerPeer != null ? Multiplayer.GetPeers().Length : 0;
        string role = !_net.IsHost ? "client" : peers > 0 ? "host" : "solo";
        if (role != _role)
        {
            _role = role;
            _rec.SetHeader("role", role);
            _rec.Event("role", ("role", role), ("peers", peers));
        }
        var extra = new List<(string, object?)>
        {
            ("role", role), ("peers", peers),
            ("quality", VLKT.UI.UiSettings.AppliedQuality.ToString()),
            ("gc0", GC.CollectionCount(0)), ("gc2", GC.CollectionCount(2)),
            ("gcPauseTotalMs", Math.Round(GC.GetTotalPauseDuration().TotalMilliseconds)),
            ("managedMb", Math.Round(GC.GetTotalMemory(false) / 1048576.0)),
            ("staticMb", Math.Round(Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576.0)),
            ("videoMb", Math.Round(Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576.0)),
            ("drawCalls", Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)),
            ("nodes", Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)),
        };
        if (_net.PlaytestLinkToHost() is { } link)
        {
            extra.Add(("pingMs", link.pingMs));
            extra.Add(("lossPct", link.lossPct));
        }
        else
        {
            var links = _net.PlaytestLinksToClients().ToList();
            if (links.Count > 0)
            {
                extra.Add(("clientPingMaxMs", links.Max(l => l.pingMs)));
                extra.Add(("clientLossMaxPct", links.Max(l => l.lossPct)));
            }
        }
        _rec.PerfSample(extra.ToArray());
        _rec.Flush();
    }

    public override void _Notification(int what)
    {
        // Game còn lưu nhân vật rồi mới thoát, nên ở đây chỉ ghi ra đĩa; đóng hẳn ở _ExitTree.
        if (what == NotificationWMCloseRequest) _rec?.Flush();
    }

    public override void _ExitTree() => Close();

    private void Close()
    {
        if (_rec == null) return;
        var rec = _rec;
        _rec = null;
        _net.OnSystemMessage -= OnSystemMessage;
        _net.OnChatMessage -= OnChat;
        _net.OnDungeonResult -= OnDungeonResult;
        if (_logger != null) OS.RemoveLogger(_logger);
        rec.PerfSample();
        rec.Event("session_end");
        rec.Flush();
        if (ReferenceEquals(PlaytestRecorder.Active, rec)) PlaytestRecorder.Active = null;
    }

    /// <summary>Giữ lại <see cref="KeepSessions"/> buổi gần nhất để thư mục không phình mãi.</summary>
    private static void PruneOldSessions(string dir)
    {
        var sessions = Directory.GetFiles(dir, "*.events.jsonl").OrderByDescending(f => f, StringComparer.Ordinal).Skip(KeepSessions);
        foreach (string events in sessions)
        {
            File.Delete(events);
            string summary = events[..^".events.jsonl".Length] + ".summary.json";
            if (File.Exists(summary)) File.Delete(summary);
        }
    }

    /// <summary>Nhận lỗi và cảnh báo của engine (kể cả ngoại lệ C# chưa bắt). Có thể được gọi từ luồng khác.</summary>
    private sealed partial class PlaytestLogger : Logger
    {
        private readonly PlaytestRecorder _rec;
        public PlaytestLogger(PlaytestRecorder rec) => _rec = rec;

        public override void _LogError(string function, string file, int line, string code, string rationale,
            bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            string kind = errorType switch { 1 => "warning", 2 => "script", 3 => "shader", _ => "error" };
            string text = string.IsNullOrEmpty(rationale) ? code : rationale;
            _rec.Error(kind, text, $"{Path.GetFileName(file)}:{line} {function}");
        }

        public override void _LogMessage(string message, bool error)
        {
            if (error) _rec.Error("stderr", message.Trim());
        }
    }
}
