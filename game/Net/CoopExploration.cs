using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Một lựa chọn trong hộp thoại host mở cho người chơi; bấm vào thì gửi thao tác UI tương ứng.</summary>
public sealed record ChoiceOption(string Label, string Kind, string A = "", string B = "", int N = 0);
public sealed record ChoiceDialog(string Title, string Text, IReadOnlyList<ChoiceOption> Options);

/// <summary>Khám phá của nội dung "Mở rộng": điểm đạp, điểm khám phá, thử thách của cao nhân.</summary>
public partial class CoopNetworkManager
{
    /// <summary>Chạy tới đích trong thời gian hạn định.</summary>
    internal sealed record HermitRun(DiscoverySpot Spot, double GoalX, double GoalZ, double Seconds) { public double Remaining = Seconds; }

    private const string DiscoveryItemPrefix = "kp:";
    private ExplorationMap? _exploration;
    private double _regionAccum;

    /// <summary>Dữ liệu khám phá; null khi phòng tắt "Mở rộng".</summary>
    public ExplorationMap? Exploration => WorldLayout.Active is { } layout
        ? _exploration ??= ExplorationMap.Load(ProjectSettings.GlobalizePath("res://Content"), layout) : null;

    public event Action<ChoiceDialog>? OnChoiceDialog;

    /// <summary>Tên model và tỷ lệ của vật thể khám phá từ khoá trong snapshot; null nếu không phải.</summary>
    public static (string Model, float Scale)? DiscoveryModel(string itemKey)
        => !itemKey.StartsWith(DiscoveryItemPrefix) ? null : itemKey[DiscoveryItemPrefix.Length..] switch
        {
            DiscoverySpot.Chest => ("war3mapImported/Unit_ruongrong.glb", 2f),
            DiscoverySpot.Cave => ("war3mapImported/DD_hangdong1.glb", .5f),
            DiscoverySpot.Vista => ("war3mapImported/DD_biada.glb", .28f),
            "linh_mach" => ("buildings/other/FountainOfLife/FountainOfHealth.glb", .45f),
            var npc => (npc, 1f),
        };

    private void EnsureDiscoveries()
    {
        if (Exploration is not { } map || GroundLoots.ContainsKey(map.Regions[0].Spots[0].Id)) return;
        EnsureVeins(map);
        foreach (var s in map.Spots)
            GroundLoots[s.Id] = new GroundLoot
            {
                LootId = s.Id, Discovery = s, ZoneId = "world", DisplayName = s.Name,
                ItemId = DiscoveryItemPrefix + (s.Trial?.ModelPath ?? s.Kind),
                Rarity = s.Kind switch { DiscoverySpot.Hermit => ItemRarity.Purple, DiscoverySpot.Vista => ItemRarity.Blue, _ => ItemRarity.Green },
                X = s.X, Z = s.Z, DespawnTimer = double.PositiveInfinity
            };
    }

    private bool CanSeeDiscovery(PlayerSession s, DiscoverySpot spot)
        => s.ZoneId != ActiveDungeonZoneId && !ExplorationRules.Found(s.Progression, spot.Id)
           && double.Hypot(spot.X - s.Entity.X, spot.Z - s.Entity.Z) <= ExplorationRules.SightMeters(spot);

    private void BeginDiscovery(PlayerSession s, DiscoverySpot spot)
    {
        double meters = double.Hypot(spot.X - s.Entity.X, spot.Z - s.Entity.Z);
        bool beside = meters <= ExplorationRules.UseMeters;
        if (beside && Pathing != null)
        {
            var (x, z) = Pathing.ClampDash(s.Entity.X, s.Entity.Z, spot.X, spot.Z, meters);
            beside = double.Hypot(x - spot.X, z - spot.Z) < 1;
        }
        if (!beside)
        {
            // Đích ở bên kia khe thì lệnh đi dừng ở bờ; nhắc dùng điểm đạp.
            AssignMovePath(s, spot.X, spot.Z, forceRecompute: true);
            if (meters <= 6) SendSystemMsgToPeer(s.PeerId, $"Chưa với tới {spot.Name}. Nếu bị ngăn cách, tìm vòng sáng điểm đạp rồi dùng Khinh Công.");
            return;
        }
        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
        s.AutoAttackTargetMobId = "";
        s.Entity.FaceTowards(spot.X, spot.Z);
        if (spot.Trial is { } trial) { TalkToHermit(s, spot, trial); return; }
        s.OpeningChest = spot.Id;
        s.ChestSeconds = s.ChestTotal = ExplorationRules.ChannelSeconds;
        s.ChestLabel = spot.Kind switch
        {
            DiscoverySpot.Vista => "Ngắm cảnh",
            DiscoverySpot.Cave => "Lục soát hang",
            _ => "Mở rương"
        };
    }

    private void ClaimDiscovery(PlayerSession s, DiscoverySpot spot)
    {
        bool ok = ExplorationRules.Claim(BuildRepeatableEnv(s), spot,
            (skill, tier) => Content.Sandbox?.MaterialName(skill, tier) ?? $"nguyên liệu cấp {tier}", out string message);
        if (ok && Exploration?.Region(spot.RegionId) is { } region)
            message += $" {region.Name}: {ExplorationRules.FoundIn(s.Progression, region)}/{region.Spots.Count} điểm khám phá.";
        SendSystemMsgToPeer(s.PeerId, message);
        OnAudioEvent?.Invoke(ok ? "quest_complete" : "error");
        if (!ok) return;
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }

    internal void ShowChoice(PlayerSession s, ChoiceDialog dialog)
    {
        if (s.PeerId == 1) OnChoiceDialog?.Invoke(dialog);
        else RpcId(s.PeerId, MethodName.RpcChoiceDialog, JsonSerializer.Serialize(dialog));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcChoiceDialog(string json)
    {
        if (JsonSerializer.Deserialize<ChoiceDialog>(json) is { } dialog) OnChoiceDialog?.Invoke(dialog);
    }

    private void TalkToHermit(PlayerSession s, DiscoverySpot spot, HermitTrial trial)
    {
        if (s.Run != null) return;
        if (s.HermitWaits.GetValueOrDefault(spot.Id) - _hostSimTime is > 0 and var wait)
        {
            SendSystemMsgToPeer(s.PeerId, $"{spot.Name} đang nhắm mắt nghỉ, {Math.Ceiling(wait):0} giây nữa hãy quay lại.");
            return;
        }
        var options = trial.IsRiddle
            ? trial.Answers.Select((a, i) => new ChoiceOption(a, "kham_pha", "tra_loi", spot.Id, i)).ToList()
            : new List<ChoiceOption> { new($"Nhận lời ({trial.Seconds:0} giây)", "kham_pha", "chay", spot.Id) };
        ShowChoice(s, new ChoiceDialog(spot.Name, trial.Text, options));
    }

    private UiActionResult ActionExploration(PlayerSession s, string what, string id, int n)
    {
        UiActionResult Result(bool ok, string text) => new(ok, ok ? "kham_pha.ok" : "kham_pha.fail", text);
        if (Exploration is not { } map) return Result(false, "Phòng này không bật nội dung mở rộng.");
        if (what == "doi_trang")
        {
            bool done = ExplorationRules.Exchange(s.Progression, n, out string message);
            if (done) RefreshEntityModifiers(s);
            return Result(done, message);
        }
        if (map.Spot(id) is not { Trial: { } trial } spot || !CanSeeDiscovery(s, spot) || s.Run != null
            || s.HermitWaits.GetValueOrDefault(id) > _hostSimTime
            || double.Hypot(spot.X - s.Entity.X, spot.Z - s.Entity.Z) > ExplorationRules.UseMeters * 2)
            return Result(false, "Hãy lại gần cao nhân rồi thử lại.");
        if (trial.IsRiddle && what == "tra_loi")
        {
            if (n == trial.Correct) { ClaimDiscovery(s, spot); return Result(true, "Đáp đúng!"); }
            s.HermitWaits[id] = _hostSimTime + ExplorationRules.WrongAnswerWaitSeconds;
            return Result(false, $"{spot.Name} lắc đầu. {ExplorationRules.WrongAnswerWaitSeconds:0} giây nữa hãy trả lời lại.");
        }
        if (trial.Goal is { } goal && what == "chay")
        {
            s.Run = new HermitRun(spot, goal.X, goal.Z, trial.Seconds);
            return Result(true, "Chạy tới cột sáng trước khi hết giờ!");
        }
        return Result(false, "Thao tác không được hỗ trợ.");
    }

    private void TickExploration(double delta)
    {
        if (Exploration is not { } map) return;
        EnsureDiscoveries();
        foreach (var s in Sessions.Values)
        {
            if (s.Run is not { } run) continue;
            run.Remaining -= delta;
            if (double.Hypot(run.GoalX - s.Entity.X, run.GoalZ - s.Entity.Z) <= ExplorationRules.RunGoalMeters && s.Entity.IsAlive)
            {
                s.Run = null;
                ClaimDiscovery(s, run.Spot);
            }
            else if (run.Remaining <= 0 || !s.Entity.IsAlive)
            {
                s.Run = null;
                s.HermitWaits[run.Spot.Id] = _hostSimTime + ExplorationRules.FailedRunWaitSeconds;
                SendSystemMsgToPeer(s.PeerId, $"Không kịp rồi. {ExplorationRules.FailedRunWaitSeconds:0} giây nữa gặp lại {run.Spot.Name} để thử tiếp.");
            }
        }
        if ((_regionAccum += delta) < 1) return;
        _regionAccum = 0;
        foreach (var s in Sessions.Values)
        {
            if (s.ZoneId == ActiveDungeonZoneId || s.Flight != null || ExplorationRules.RegionAt(WorldLayout.Active!, s.Entity.X, s.Entity.Z) is not { } id
                || map.Region(id) is not { } region || !ExplorationRules.Visit(s.Progression, id)) continue;
            SendSystemMsgToPeer(s.PeerId, $"Lần đầu đặt chân tới {region.Name}. Nơi đây có {region.Spots.Count} điểm khám phá, xem ở mục Khám phá của bản đồ (M).");
            PushAllPlayerStates();
            OnPlayerStateChanged?.Invoke();
        }
    }
}
