using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Giờ chung của nội dung "Mở rộng": host giữ, mọi máy theo. Tắt công tắc thì mỗi máy tự chạy cảnh trời như trước.</summary>
public partial class CoopNetworkManager
{
    private const double ClockSendSeconds = 5, ClockSnapHours = .05;
    private double _worldHours = WorldClock.StartHours;
    private double _clockSendAccum = ClockSendSeconds;

    /// <summary>Tổng số giờ trong game đã trôi qua; null khi phòng tắt "Mở rộng".</summary>
    public double? WorldHours => WorldLayout.Active == null ? null : _worldHours;

    /// <summary>Máy khách tự chạy tiếp giữa hai lần host báo giờ.</summary>
    private void TickClientClock(double delta)
    {
        if (!IsHost) _worldHours = WorldClock.Advance(_worldHours, delta);
    }

    private void TickWorldClock(double delta)
    {
        if (WorldLayout.Active == null) return;
        _worldHours = WorldClock.Advance(_worldHours, delta);
        if ((_clockSendAccum += delta) < ClockSendSeconds) return;
        _clockSendAccum = 0;
        if (Multiplayer.MultiplayerPeer != null && Sessions.Keys.Any(p => p != 1)) Rpc(MethodName.RpcWorldClock, _worldHours);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void RpcWorldClock(double hours)
    {
        if (!IsHost && Math.Abs(hours - _worldHours) > ClockSnapHours) _worldHours = hours;
    }
}
