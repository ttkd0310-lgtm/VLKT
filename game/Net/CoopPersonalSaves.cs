using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

public partial class CoopNetworkManager
{
    private string? _slot;
    private readonly Dictionary<long, string> _checkpoints = new();
    private Action? _afterSave;
    private bool _leaving;
    private volatile bool _writeFailed;

    private ulong _nextRetry;

    public override void _Process(double delta)
    {
        TickClientClock(delta);
        if (!_writeFailed || Time.GetTicksMsec() < _nextRetry) return;
        _nextRetry = Time.GetTicksMsec() + 5000;
        _writeFailed = false;
        OnSystemMessage?.Invoke("Ghi save thất bại. Kiểm tra dung lượng và quyền ghi thư mục saves.");
        if (IsHost) _checkpoints.Remove(1);
        else if (IsNetworkConnected && _slot != null) SendChatOrCommand("-save");
    }

    private CharacterSaveData? ReadLocal(string id)
    {
        if (!CharacterNameValidator.AvailableForJoin(id, Array.Empty<string>())) throw new InvalidDataException();
        FlushSaves();
        var data = SaveSystem.LoadPlayerSave(SaveRootDir, id);
        if (data != null && data.PlayerId != id) throw new InvalidDataException("Sai nhân vật.");
        return data;
    }

    public void SavePlayer(PlayerSession s) => Checkpoint(s, force: true);

    // Compare before stamping SavedAtUtc. An idle character never rotates the backup chain.
    private void Checkpoint(PlayerSession s, bool force = false, bool final = false)
    {
        if (s.IsDebugTestMode) return;
        var data = Capture(s);
        string snapshot = PersonalSave.Snapshot(data);
        if (!force && _checkpoints.GetValueOrDefault(s.PeerId) == snapshot) return;
        _checkpoints[s.PeerId] = snapshot;
        if (s.PeerId == 1)
            WriteLocal(s.PlayerId, data);
        else if (IsHost)
            RpcId(s.PeerId, MethodName.RpcPersonalSave, NetCodec.Pack(snapshot), final);
    }

    private void WriteLocal(string slot, CharacterSaveData data)
    {
        string root = SaveRootDir;
        string json = SaveSystem.Serialize(data);
        _saveWrites.Enqueue(slot, () =>
        {
            try { SaveSystem.WriteWithBackup(root, slot, json); }
            catch { _writeFailed = true; throw; }
        });
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 1)]
    private void RpcPersonalSave(byte[] packet, bool final)
    {
        if (IsHost || _slot is not { } slot) return;
        try
        {
            var data = PersonalSave.Read(packet, slot);
            if (!Content.Sects.TryGetValue(data.SectId, out var sect) || !sect.Branches.Any(b => b.Id == data.Branch))
                throw new InvalidDataException();
            WriteLocal(slot, data);
            if (final) FinishLeave();
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Save] Invalid checkpoint: {ex.GetType().Name}");
            OnSystemMessage?.Invoke("Không thể lưu bản cập nhật nhân vật.");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcFinalSave()
    {
        if (IsHost && Sessions.TryGetValue(Multiplayer.GetRemoteSenderId(), out var s))
            Checkpoint(s, force: true, final: true);
    }

    public void SaveAndLeave(Action done)
    {
        if (_leaving) return;
        _leaving = true;
        _afterSave = done;
        if (IsHost)
        {
            SaveAllPlayers();
            if (Sessions.Count > 1)
            {
                GetTree().CreateTimer(0.5).Timeout += FinishLeave;
                return;
            }
        }
        else if (IsNetworkConnected && _slot != null)
        {
            RpcId(1, MethodName.RpcFinalSave);
            GetTree().CreateTimer(3).Timeout += () =>
            {
                if (!_leaving) return;
                GD.PushWarning("[Save] Mất phản hồi từ host, dùng bản tự lưu gần nhất.");
                FinishLeave();
            };
            return;
        }
        FinishLeave();
    }

    private void FinishLeave()
    {
        if (!_leaving) return;
        _leaving = false;
        var done = _afterSave;
        _afterSave = null;
        FlushSaves();
        GD.Print("[Save] Đã xử lý hàng đợi lưu cá nhân.");
        done?.Invoke();
    }
}
