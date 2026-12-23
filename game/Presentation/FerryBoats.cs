using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>Thuyền ra đảo của bố cục "Mở rộng": một chiếc đậu ở mỗi bến, và một chiếc dưới chân mỗi người đang qua hồ.</summary>
public partial class FerryBoats : Node3D
{
    private const float WaterY = -3.4f;
    /// <summary>Sàn thuyền cao hơn mặt nước chừng này.</summary>
    public const float DeckHeight = WaterY + .2f;
    /// <summary>Khách đứng ở mũi, trước khoang có mái.</summary>
    private const float BowMeters = 1.46f;
    /// <summary>Thuyền đậu lệch sang bên để không chắn lối xuống bến.</summary>
    private const float MooringOffset = 3.2f;

    private static readonly GDScript BoatScript = GD.Load<GDScript>("res://Presentation/Living/Ferry.gd");
    private readonly List<Node3D> _moored = new();
    private readonly Dictionary<string, (Node3D boat, bool used)> _carrying = new();

    public override void _Ready()
    {
        foreach (var ferry in WorldLayout.Active?.Ferries ?? System.Array.Empty<WorldFerry>())
        {
            Moor(ferry.Points[0], ferry.Points[1]);
            Moor(ferry.Points[^1], ferry.Points[^2]);
        }
    }

    private void Moor((double X, double Y) dock, (double X, double Y) outward)
    {
        Vector3 at = Water(dock), heading = (Water(outward) - at).Normalized();
        float yaw = Mathf.Atan2(-heading.Z, heading.X);
        _moored.Add(Launch(at + heading * 2.5f + heading.Cross(Vector3.Up) * MooringOffset, yaw));
    }

    private static Vector3 Water((double X, double Y) tile)
        => new((float)(tile.X * WorldLayout.TileMeters - WorldLayout.HalfExtent), WaterY, (float)(WorldLayout.HalfExtent - tile.Y * WorldLayout.TileMeters));

    private Node3D Launch(Vector3 at, float yaw)
    {
        var boat = BoatScript.New().As<Node3D>();
        boat.Set("berth", at);
        boat.Set("heading", yaw);
        AddChild(boat);
        return boat;
    }

    /// <summary>Gọi mỗi khung cho từng người đang ngồi thuyền.</summary>
    public void Carry(string key, Vector3 rider, float yaw)
    {
        var bow = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
        var at = new Vector3(rider.X, WaterY, rider.Z) - bow * BowMeters;
        if (!_carrying.TryGetValue(key, out var ride)) ride.boat = Launch(at, yaw);
        ride.boat.Position = at;
        ride.boat.Rotation = new Vector3(0, yaw, 0);
        _carrying[key] = (ride.boat, true);
    }

    public void Tick(double delta, Vector3 focus, float hour)
    {
        foreach (var key in _carrying.Keys.ToList())
        {
            var (boat, used) = _carrying[key];
            if (!used)
            {
                boat.QueueFree();
                _carrying.Remove(key);
                continue;
            }
            _carrying[key] = (boat, false);
            Animate(boat, delta, focus, hour);
        }
        foreach (var boat in _moored) Animate(boat, delta, focus, hour);
    }

    private static void Animate(Node3D boat, double delta, Vector3 focus, float hour)
        => boat.Call(Interned.Name("update"), delta, focus, true, hour);
}
