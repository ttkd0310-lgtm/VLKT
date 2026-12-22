using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Tấn công-di chuyển kiểu WC3 (phím A rồi click đất): đi tới điểm đã chọn, gặp quái trong tầm tìm mục tiêu
/// của anh hùng thì đánh, giết xong tự đi tiếp tới điểm đó; tới nơi thì hết lệnh.
/// Lệnh đi / lệnh đánh / chết / thu thập / về thành đều huỷ lệnh này.
/// </summary>
public partial class CoopNetworkManager
{
    public void SendAttackMove(float x, float z)
    {
        StopClientChase();
        LocalMove.Cancel();
        if (IsHost) HandleAttackMove(1, x, z);
        else RpcId(1, MethodName.RpcRequestAttackMove, x, z);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = MoveOrderChannel)]
    private void RpcRequestAttackMove(float x, float z) { if (IsHost) HandleAttackMove(Multiplayer.GetRemoteSenderId(), x, z); }

    private void HandleAttackMove(long peerId, float x, float z)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return;
        if (s.Death.IsDead || BusyWithWork(s) || s.ReturnScroll != null) return;
        // Đang múa (YeC2): map gốc zww/Vjf huỷ mọi lệnh đi/đánh.
        if (s.Entity.IsDancing) return;
        Combat?.InterruptChannel(s.Entity);
        s.AutoAttackTargetMobId = "";
        s.AttackSwing.Cancel();
        s.PendingMove = null;
        s.AttackMoveDest = (x, z);
        // Có quái ngay trong tầm thì đánh luôn, không thì bắt đầu đi.
        if (!TryAcquireAttackMoveTarget(s))
            IssueMoveOrder(s, x, z, forceRecompute: true);
    }

    /// <summary>Mỗi khung vật lý (khi không bị khoá lệnh): tìm mục tiêu, hoặc đi tiếp tới đích sau khi đánh xong.</summary>
    private void TickAttackMove(PlayerSession s)
    {
        if (s.AttackMoveDest is not { } dest) return;
        if (s.Death.IsDead || s.OpeningChest != null || s.ReturnScroll != null || s.Entity.Buffs.IsConfused)
        {
            s.AttackMoveDest = null;
            return;
        }
        if (!string.IsNullOrEmpty(s.AutoAttackTargetMobId)) return; // đang đánh
        if (TryAcquireAttackMoveTarget(s)) return;
        if (s.HasMoveOrder) return; // đang đi

        if (AttackMoveRules.HasArrived(s.Entity, dest.x, dest.z))
        {
            s.AttackMoveDest = null;
            return;
        }
        // Vừa giết xong (đánh thường đã dừng chân): đi tiếp. Không tìm được đường thì bỏ lệnh để không lặp mãi.
        IssueMoveOrder(s, dest.x, dest.z, forceRecompute: true);
        if (!s.HasMoveOrder) s.AttackMoveDest = null;
    }

    private bool TryAcquireAttackMoveTarget(PlayerSession s)
    {
        string? id = AttackMoveRules.PickTarget(s.Entity, MobsInZoneOf(s), AttackMoveRules.HeroAcquireRangeMeters);
        if (id == null) return false;
        s.AutoAttackTargetMobId = id;
        return true;
    }

    private IEnumerable<KeyValuePair<string, CombatEntity>> MobsInZoneOf(PlayerSession s)
    {
        foreach (var kv in Mobs)
        {
            var m = kv.Value;
            if (m.zoneId == "world" || ZoneSpace.Same(m.zoneId, s.ZoneId))
                yield return new KeyValuePair<string, CombatEntity>(kv.Key, m.entity);
        }
    }
}
