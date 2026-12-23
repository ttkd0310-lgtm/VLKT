using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một chuyến thuyền ra đảo: vị trí theo quãng đường đã đi dọc tuyến, tới bến thì khách bước ra ở đầu bên kia của ô cổng.</summary>
public sealed class FerryRide
{
    /// <summary>Trạng thái gửi cho mọi máy trong lúc ngồi thuyền: vẽ thuyền dưới chân và đứng yên trên sàn.</summary>
    public const string AnimState = "Boat";
    public const double MetersPerSecond = 11;

    public MapPortal Portal { get; }
    private readonly IReadOnlyList<(double X, double Z)> _route;
    private readonly double _length;
    private double _travelled;

    public FerryRide(MapPortal portal, IReadOnlyList<(double X, double Z)> route)
    {
        Portal = portal;
        _route = route;
        for (int i = 1; i < route.Count; i++) _length += Gap(route[i - 1], route[i]);
        (X, Z) = route[0];
    }

    public double X { get; private set; }
    public double Z { get; private set; }
    public double Seconds => _length / MetersPerSecond;
    public bool Done => _travelled >= _length;

    public void Advance(double dt)
    {
        _travelled = Math.Min(_length, _travelled + dt * MetersPerSecond);
        (X, Z) = At(_travelled);
    }

    /// <summary>Điểm trên tuyến cách khách một quãng về phía sau.</summary>
    public (double X, double Z) Behind(double meters) => At(Math.Max(0, _travelled - meters));

    private (double X, double Z) At(double travelled)
    {
        for (int i = 1; i < _route.Count; i++)
        {
            double gap = Gap(_route[i - 1], _route[i]);
            if (travelled <= gap)
            {
                double t = travelled / gap;
                return (_route[i - 1].X + (_route[i].X - _route[i - 1].X) * t, _route[i - 1].Z + (_route[i].Z - _route[i - 1].Z) * t);
            }
            travelled -= gap;
        }
        return _route[^1];
    }

    private static double Gap((double X, double Z) a, (double X, double Z) b) => double.Hypot(a.X - b.X, a.Z - b.Z);

    /// <summary>Chuyến thuyền của ô cổng này; null nếu cổng không phải bến thuyền.</summary>
    public static FerryRide? Board(WorldLayout? layout, MapPortal portal)
    {
        foreach (var f in layout?.Ferries ?? Array.Empty<WorldFerry>())
        {
            if (portal.Id != f.OutPortal && portal.Id != f.BackPortal) continue;
            var route = f.Points.Select(Meters);
            return new FerryRide(portal, (portal.Id == f.OutPortal ? route : route.Reverse()).ToList());
        }
        return null;
    }

    /// <summary>Bến phải ra khi hai điểm ở hai bờ khác nhau của một tuyến thuyền; null nếu không cần thuyền.</summary>
    public static (double x, double z)? Dock(WorldLayout? layout, (double x, double z) from, (double x, double z) to)
    {
        if (layout == null || Side(layout, from) is not { } start || Side(layout, to) is not { } goal || start == goal) return null;
        var island = layout.Blocks.First(b => b.Island);
        var ferry = layout.Ferries.First(f => WorldLayout.RectDistance(island, f.Points[^1].X, f.Points[^1].Y) < 1);
        return Meters(goal ? ferry.Points[0] : ferry.Points[^1]);
    }

    /// <summary>true = trên đảo, false = trên đất liền đã nối, null = map cũ (hang động, phó bản).</summary>
    private static bool? Side(WorldLayout l, (double x, double z) p)
    {
        double tx = (p.x + WorldLayout.HalfExtent) / WorldLayout.TileMeters, ty = (WorldLayout.HalfExtent - p.z) / WorldLayout.TileMeters;
        if (ty <= WorldLayout.SourceTiles) return null;
        return l.Blocks.Any(b => b.Island && b.ContainsDst(tx, ty));
    }

    private static (double X, double Z) Meters((double X, double Y) tile)
        => (tile.X * WorldLayout.TileMeters - WorldLayout.HalfExtent, WorldLayout.HalfExtent - tile.Y * WorldLayout.TileMeters);
}
