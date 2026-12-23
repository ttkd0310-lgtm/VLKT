using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Cổng dịch chuyển bước-vào của map gốc (cổng thành Biện Kinh...): host kiểm tra mỗi tick cho anh hùng còn sống.</summary>
public partial class CoopNetworkManager
{
    private MapPortals _mapPortals = new(System.Array.Empty<MapPortal>());
    /// <summary>Ô cổng mỗi người chơi đang đứng ở tick trước ("" = không đứng trong ô nào).</summary>
    private readonly Dictionary<long, string> _insidePortal = new();
    /// <summary>Đích thật của lệnh đi đang được dẫn qua cổng: sau khi dịch chuyển thì đi tiếp tới đây.</summary>
    private readonly Dictionary<long, (double x, double z)> _portalPendingGoal = new();

    /// <summary>Số cổng gần nhất thử dẫn đường (mỗi cổng tốn 2 lần A*), và bán kính tìm cổng quanh anh hùng.</summary>
    private const int PortalRouteCandidates = 4;
    private const double PortalRouteSearchRadius = 90.0;

    /// <summary>Lệnh đi của người chơi: A* bình thường, nếu không tới được đích (bên kia tường thành) thì dẫn qua cổng.</summary>
    private void IssueMoveOrder(PlayerSession s, double goalX, double goalZ, bool forceRecompute)
    {
        AssignMovePath(s, goalX, goalZ, forceRecompute);
        RouteViaPortalIfUnreachable(s, goalX, goalZ);
    }

    private void RouteViaPortalIfUnreachable(PlayerSession s, double goalX, double goalZ)
    {
        _portalPendingGoal.Remove(s.PeerId);
        if (Pathing == null || _mapPortals.All.Count == 0) return;
        if (FerryRide.Dock(WorldLayout.Active, (s.Entity.X, s.Entity.Z), (goalX, goalZ)) != null)
        {
            _portalPendingGoal[s.PeerId] = (goalX, goalZ);   // đang đi ra bến, sang bờ bên kia thì đi tiếp
            return;
        }
        var (gx, gz) = Pathing.SnapToWalkable(goalX, goalZ, 24);
        if (s.MoveWaypoints.Count > 0)
        {
            var last = s.MoveWaypoints.Last();
            if (double.Hypot(last.x - gx, last.z - gz) < 1.5) return; // tới được trực tiếp
        }

        var candidates = _mapPortals.All
            .Select(p => (p, d: double.Hypot(p.SrcX - s.Entity.X, p.SrcZ - s.Entity.Z)))
            .Where(c => c.d <= PortalRouteSearchRadius)
            .OrderBy(c => c.d)
            .Take(PortalRouteCandidates);
        foreach (var (p, _) in candidates)
        {
            var toPortal = Pathfinder.FindPath(Pathing, s.Entity.X, s.Entity.Z, p.SrcX, p.SrcZ, maxExpandedNodes: 12000);
            if (toPortal.Count == 0 || !p.Contains(toPortal[^1].x, toPortal[^1].z)) continue;
            var after = Pathfinder.FindPath(Pathing, p.DstX, p.DstZ, gx, gz, maxExpandedNodes: 12000);
            if (after.Count == 0 || double.Hypot(after[^1].x - gx, after[^1].z - gz) >= 1.5) continue;

            s.MoveWaypoints.Clear();
            foreach (var pt in toPortal) s.MoveWaypoints.Enqueue(pt);
            s.HasMoveOrder = true;
            _portalPendingGoal[s.PeerId] = (goalX, goalZ);
            return;
        }
    }

    private void LoadMapPortals()
    {
        _mapPortals = MapPortals.LoadFromRaw(RawDataDir);
        GD.Print($"[VLKT] Map portals loaded: {_mapPortals.All.Count}");
    }

    private void TickMapPortals(PlayerSession s)
    {
        StoryRegionTick(s);
        if (!s.Entity.IsAlive || _mapPortals.All.Count == 0) return;
        _insidePortal.TryGetValue(s.PeerId, out var inside);
        var portal = _mapPortals.FindEntered(s.Entity.X, s.Entity.Z, inside);
        if (portal != null)
        {
            if (FerryRide.Board(WorldLayout.Active, portal) is { } ride) BoardFerry(s, ride);
            else ArriveThroughPortal(s, portal);
        }
        _insidePortal[s.PeerId] = _mapPortals.FindAt(s.Entity.X, s.Entity.Z)?.Id ?? "";
    }

    private void ArriveThroughPortal(PlayerSession s, MapPortal portal)
    {
        MoveSessionTo(s, s.ZoneId, portal.DstX, portal.DstZ, "");
        if (_portalPendingGoal.Remove(s.PeerId, out var goal))
            IssueMoveOrder(s, goal.x, goal.z, forceRecompute: true);
    }

    private void BoardFerry(PlayerSession s, FerryRide ride)
    {
        s.Ferry = ride;
        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
        s.PendingMove = null;
        s.AutoAttackTargetMobId = "";
        s.AttackMoveDest = null;
        SendSystemMsgToPeer(s.PeerId, "Lên thuyền. Đang qua hồ, xin ngồi yên.");
    }

    /// <summary>Đang ngồi thuyền thì vị trí do thuyền quyết định, mọi lệnh khác phải chờ tới bến.</summary>
    private bool TickFerry(PlayerSession s, double delta)
    {
        if (s.Ferry is not { } ride) return false;
        ride.Advance(delta);
        s.Entity.FaceTowards(ride.X, ride.Z);
        s.Entity.X = ride.X;
        s.Entity.Z = ride.Z;
        if (s.Companion is { } friend)
        {
            // Đồng hành ngồi phía sau, trong khoang
            (friend.X, friend.Z) = ride.Behind(1.6);
            friend.FaceTowards(ride.X, ride.Z);
            friend.AnimState = FerryRide.AnimState;
            s.CompanionWaypoints.Clear();
        }
        if (!ride.Done) return true;
        s.Ferry = null;
        ArriveThroughPortal(s, ride.Portal);
        _insidePortal[s.PeerId] = _mapPortals.FindAt(s.Entity.X, s.Entity.Z)?.Id ?? "";
        return true;
    }
}
