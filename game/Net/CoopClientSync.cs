using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Đồng bộ host → client (pha 9): phiên gương của client trước đây chỉ được dựng lại sau thao tác UI,
/// nên hồi chiêu, buff, kinh nghiệm, nhặt đồ… không hiện cho tới lần bấm kế tiếp.
/// Host đẩy trạng thái sống 10 lần/giây và đẩy lại toàn bộ nhân vật khi chữ ký trạng thái đổi (kiểm 2 lần/giây).
/// </summary>
public partial class CoopNetworkManager
{
    public const double LiveSelfInterval = 0.1, DirtyCheckInterval = 0.5;
    /// <summary>Bản đủ dự phòng của nhân vật gửi cho máy khách (UiRoot), kể cả khi chữ ký không đổi.</summary>
    public const double FullStateRefreshSeconds = 10;
    /// <summary>Số lượt trạng thái sống giữa hai lần kèm trạng thái phụ bản (đồng hồ, số quái còn lại).</summary>
    private const int DungeonEveryLiveTicks = 3;
    private int _liveSelfTicks;
    private double _liveSelfAccum, _dirtyAccum, _hoangKimAccum, _chienTichAccum;
    private readonly Dictionary<long, double> _playSeconds = new();
    private List<ChienTichRow> _chienTich = new();
    /// <summary>Bảng Chiến Tích mới nhất (host tự dựng, client nhận mỗi giây).</summary>
    public IReadOnlyList<ChienTichRow> ChienTich => _chienTich;
    private readonly Dictionary<int, (double Seconds, bool Alive, ulong At)> _clientHoangKim = new();
    private readonly Dictionary<long, (string? Major, string? Minor, ulong At)> _lastPushedSignature = new();

    /// <summary>Bảng Chiến Tích: host dựng lại mỗi giây, gửi cho client nếu có.</summary>
    private void TickChienTich(double delta)
    {
        if (!IsHost) return;
        foreach (var peer in Sessions.Keys) _playSeconds[peer] = _playSeconds.GetValueOrDefault(peer) + delta;
        _chienTichAccum += delta;
        if (_chienTichAccum < 1.0) return;
        _chienTichAccum = 0;
        _chienTich = Sessions.OrderBy(kv => kv.Key)
            .Select(kv => ChienTichRow.Build(kv.Value.Entity, kv.Value.Progression, (int)_playSeconds.GetValueOrDefault(kv.Key)))
            .ToList();
        if (Multiplayer.MultiplayerPeer != null && Sessions.Keys.Any(p => p != 1))
            Rpc(MethodName.RpcChienTich, JsonSerializer.Serialize(_chienTich));
    }

    private void TickClientSync(double delta)
    {
        TickChienTich(delta);
        if (!IsHost || Multiplayer.MultiplayerPeer == null) return;
        _liveSelfAccum += delta;
        _dirtyAccum += delta;
        if (_liveSelfAccum >= LiveSelfInterval)
        {
            _liveSelfAccum = 0;
            string dungeonJson = ActiveDungeon != null && _liveSelfTicks++ % DungeonEveryLiveTicks == 0
                ? JsonSerializer.Serialize(BuildDungeonDto(ActiveDungeon)) : "";
            foreach (var (peer, s) in Sessions)
                if (peer != 1)
                {
                    var live = LiveSelfSync.Build(s.Entity, (_hostBuffIcons ??= new BuffIcons(Content)).For);
                    live.Auto = BuildLiveAuto(s);
                    if (WorkOf(s) is { } work) (live.WorkLabel, live.WorkTotal, live.WorkRemaining) = work;
                    live.Event = RoadEventFor(s) is { } road ? new[] { road.X, road.Z } : null;
                    live.Mark = MarkOf(s) is { } mark ? new[] { mark.X, mark.Z } : null;
                    live.DungeonJson = dungeonJson;
                    RpcId(peer, MethodName.RpcLiveSelf, JsonSerializer.Serialize(live));
                }
        }
        _hoangKimAccum += delta;
        if (_hoangKimAccum >= 1.0 && WorldBossSchedule is { } sched)
        {
            _hoangKimAccum = 0;
            Rpc(MethodName.RpcHoangKim, JsonSerializer.Serialize(ActivityTimersForClients(sched)));
        }
        if (_dirtyAccum >= DirtyCheckInterval)
        {
            _dirtyAccum = 0;
            ulong now = Time.GetTicksMsec();
            foreach (var (peer, s) in Sessions.ToList())
            {
                if (peer == 1 && s.IsDebugTestMode) continue;
                var (major, minor) = PersistentSignature(s);
                var last = _lastPushedSignature.GetValueOrDefault(peer);
                if (last.Major == major && last.Minor == minor) continue;
                if (peer == 1 && last.Major != major) Checkpoint(s);
                if (peer == 1)
                {
                    _lastPushedSignature[peer] = (major, minor, now);
                    continue;
                }
                // Túi đồ / kỹ năng / cấp… đổi: đẩy ngay. Chỉ tiến trình, nhiệm vụ đổi (đếm quái mỗi lần giết): gom lại tối đa 1 lần / MinorPushInterval.
                if (last.Major == major && last.Major != null && (now - last.At) / 1000.0 < MinorPushInterval) continue;
                PushPlayerState(peer);
            }
        }
    }

    /// <summary>Khoảng tối thiểu giữa hai lần đẩy cả nhân vật khi chỉ tiến trình / nhiệm vụ đổi.</summary>
    public const double MinorPushInterval = 2.0;

    /// <summary>
    /// Chữ ký mọi thứ lưu được của nhân vật, bỏ máu/nội lực/vị trí, kinh nghiệm và bạc/vàng (đã đi theo trạng thái sống
    /// và snapshot). Major = túi đồ, kỹ năng, tiềm năng, cấp…; Minor = tiến trình + nhiệm vụ (đổi mỗi lần giết quái).
    /// Dùng JSON nên không sót trường mới thêm vào ProgressionState (bản băm, chỉ so trong cùng một lần chạy).
    /// </summary>
    private (string Major, string Minor) PersistentSignature(PlayerSession s)
    {
        var e = s.Entity;
        string major = SignatureOf(new
        {
            s.Inventory, e.SkillLevels, e.Potentials, e.Level, e.SkillPoints,
            Finished = s.Quests.Where(q => q.Completed || q.TurnedIn).Select(q => new { q.QuestId, q.TurnedIn }),
            s.ZoneId, s.AutoCastSkillId, Dead = s.Death.IsDead, Companion = s.Companion != null, s.IsDebugTestMode,
            Dungeon = ActiveDungeon?.InstanceId, Stage = ActiveDungeon?.CurrentStageIndex, Done = ActiveDungeon?.IsCompleted,
        });
        string minor = SignatureOf(new { s.Progression, s.Quests });
        return (major, minor);
    }

    // Chữ ký chạy 2 lần/giây cho mỗi client: ghi JSON thẳng vào bộ đệm dùng lại rồi băm, không dựng cây JSON
    // hay chuỗi lớn (trước đây tạo nhiều rác bộ nhớ, dễ gây khựng do GC trên máy host).
    private readonly System.Buffers.ArrayBufferWriter<byte> _signatureBuffer = new(64 * 1024);

    private static readonly JsonSerializerOptions SignatureJsonOptions = new()
    {
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver
        {
            Modifiers = { SkipInventoryCurrency }
        }
    };

    /// <summary>Bạc/vàng đã đi theo trạng thái sống, không tính vào chữ ký để nhặt bạc không đẩy lại cả nhân vật.</summary>
    private static void SkipInventoryCurrency(System.Text.Json.Serialization.Metadata.JsonTypeInfo info)
    {
        if (info.Type != typeof(Inventory)) return;
        foreach (var p in info.Properties)
            if (p.Name is nameof(Inventory.Silver) or nameof(Inventory.Gold)) p.ShouldSerialize = (_, _) => false;
    }

    private string SignatureOf<T>(T value)
    {
        _signatureBuffer.Clear();
        using (var writer = new Utf8JsonWriter(_signatureBuffer))
            JsonSerializer.Serialize(writer, value, SignatureJsonOptions);
        var hash = new HashCode();
        hash.AddBytes(_signatureBuffer.WrittenSpan);
        return _signatureBuffer.WrittenCount + ":" + hash.ToHashCode();
    }

    private LiveSelfDto? _lastLiveSelf;

    private BuffIcons? _hostBuffIcons;
    /// <summary>Trạng thái sống mới nhất host gửi (client), null trên host.</summary>
    public LiveSelfDto? LastLiveSelf => _lastLiveSelf;

    private static (string Label, double Total, double Remaining)? WorkOf(PlayerSession s)
        => s.OpeningChest != null ? (s.ChestLabel, s.ChestTotal, s.ChestSeconds)
            : s.Run is { } run ? ("Chạy tới cột sáng", run.Seconds, run.Remaining)
            : s.Tribulation is { } trial ? ("Thiên kiếp", Tribulation.Seconds, Tribulation.Seconds - trial.Elapsed)
            : s.Meditating != null ? ($"Tọa thiền · đã được {s.MeditateGain:N0} chân khí", SpiritVeinRules.TickSeconds, s.MeditateSeconds) : null;

    private static (double X, double Z)? MarkOf(PlayerSession s) => s.Run is { } run ? (run.GoalX, run.GoalZ) : null;

    /// <summary>Sự kiện dọc đường gần người chơi cục bộ.</summary>
    public (double X, double Z)? LocalRoadEvent => IsHost
        ? Sessions.GetValueOrDefault(1) is { } s ? RoadEventFor(s) : null
        : _lastLiveSelf?.Event is { Length: 2 } e ? (e[0], e[1]) : null;

    /// <summary>Nơi người chơi cục bộ cần tới trong việc đang làm.</summary>
    public (double X, double Z)? LocalMark => IsHost
        ? Sessions.GetValueOrDefault(1) is { } s ? MarkOf(s) : null
        : _lastLiveSelf?.Mark is { Length: 2 } m ? (m[0], m[1]) : null;

    /// <summary>Việc có thanh tiến độ mà người chơi cục bộ đang làm (thu thập, mở rương); null nếu không làm gì.</summary>
    public (string Label, double Total, double Remaining)? LocalWork
    {
        get
        {
            if (IsHost) return Sessions.GetValueOrDefault(1) is { } s ? WorkOf(s) : null;
            return _lastLiveSelf is { WorkLabel.Length: > 0 } l ? (l.WorkLabel, l.WorkTotal, l.WorkRemaining) : null;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void RpcLiveSelf(string json)
    {
        if (IsHost) return;
        try
        {
            _lastLiveSelf = JsonSerializer.Deserialize<LiveSelfDto>(json);
            if (_lastLiveSelf != null && _mirrorSession != null) LiveSelfSync.Apply(_mirrorSession.Entity, _lastLiveSelf);
            if (_lastLiveSelf is { DungeonJson.Length: > 0 } withDungeon)
                _mirrorDungeon = JsonSerializer.Deserialize<DungeonStateDto>(withDungeon.DungeonJson);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[CoopClientSync] Bỏ qua trạng thái sống lỗi: {ex.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void RpcChienTich(string json)
    {
        if (IsHost) return;
        try
        {
            if (JsonSerializer.Deserialize<List<ChienTichRow>>(json) is { } rows) _chienTich = rows;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[CoopClientSync] Bỏ qua bảng Chiến Tích lỗi: {ex.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void RpcHoangKim(string json)
    {
        if (IsHost) return;
        try
        {
            var list = JsonSerializer.Deserialize<List<HoangKimRemaining>>(json);
            if (list == null) return;
            ulong now = Time.GetTicksMsec();
            foreach (var r in list) _clientHoangKim[r.Slot] = (r.Seconds, r.Alive, now);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[CoopClientSync] Bỏ qua lịch Hoàng Kim lỗi: {ex.Message}");
        }
    }

    /// <summary>Client: thời gian còn lại của ô Hoàng Kim theo lịch host gửi (null nếu chưa nhận).</summary>
    public (long Remaining, bool Alive)? ClientHoangKimRemaining(int slot)
    {
        if (!_clientHoangKim.TryGetValue(slot, out var r)) return null;
        double left = r.Seconds - (Time.GetTicksMsec() - r.At) / 1000.0;
        return ((long)Math.Ceiling(Math.Max(0, left)), r.Alive);
    }
}
