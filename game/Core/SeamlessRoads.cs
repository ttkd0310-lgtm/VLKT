using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace VLKT.Core;

/// <summary>
/// Dẫn đường xa trong "thế giới liền mạch". A* trên lưới 0,5 m có ngân sách nút nên không đi hết các lối nối dài hàng trăm mét,
/// nên khi đích ở vùng khác thì chọn chuỗi đầu đường trên <see cref="WorldLayout.Roads"/>; trong mỗi vùng, đường tới từng cổng được
/// tính sẵn cho mọi ô (<see cref="GateField"/>), nên một lệnh đi xa gần như không tốn thời gian tìm.
/// Host và dự đoán di chuyển trên máy khách dùng chung hàm này để đi cùng một đường.
/// </summary>
public static class SeamlessRoads
{
    /// <summary>Ngân sách A* của một lệnh đi bằng chuột.</summary>
    public const int MoveOrderNodes = 12000;
    /// <summary>Đích gần hơn mức này thì thử A* thẳng trước, kể cả khi ở vùng khác.</summary>
    private const double NearMeters = 60;
    private const double ReachMeters = 1.5;
    /// <summary>Số ô gộp thành một đoạn thẳng khi kéo căng đường dài trong vùng.</summary>
    private const int StraightCells = 160;

    /// <summary>Đường đi tới đích; không tới được thì trả đoạn gần đích nhất như <see cref="Pathfinder.FindPath"/>.</summary>
    public static List<(double x, double z)> FindPath(PathingMap map, WorldLayout? layout, double x, double z, double goalX, double goalZ)
    {
        if (layout == null) return Pathfinder.FindPath(map, x, z, goalX, goalZ, MoveOrderNodes);
        // Đích ở bên kia biển: đi ra bến, phần còn lại do thuyền chở
        if (FerryRide.Dock(layout, (x, z), (goalX, goalZ)) is { } dock) (goalX, goalZ) = dock;
        if (SameSide(layout, x, z, goalX, goalZ) || double.Hypot(goalX - x, goalZ - z) < NearMeters)
        {
            var direct = Pathfinder.FindPath(map, x, z, goalX, goalZ, MoveOrderNodes);
            if (Reaches(map, direct, goalX, goalZ)) return ThroughCentres(map, x, z, direct);
            return ThroughCentres(map, x, z, NetworkOf(map, layout).Route(x, z, goalX, goalZ) ?? direct);
        }
        return ThroughCentres(map, x, z, NetworkOf(map, layout).Route(x, z, goalX, goalZ)
            ?? Pathfinder.FindPath(map, x, z, goalX, goalZ, MoveOrderNodes));
    }

    /// <summary>
    /// Đường được kéo căng giữa tâm các ô, còn người đi có thể đứng ở mép ô nên đoạn đầu (và chỗ nối giữa hai chặng) có khi
    /// sượt góc tường rồi đứng đi tại chỗ. Đoạn nào sượt thì ghé tâm ô đang đứng trước.
    /// </summary>
    private static List<(double x, double z)> ThroughCentres(PathingMap map, double x, double z, List<(double x, double z)> path)
    {
        var safe = new List<(double x, double z)>(path.Count + 2);
        var from = (x, z);
        foreach (var to in path)
        {
            if (!IsClear(map, from, to))
            {
                var (cx, cy) = map.WorldToCell(from.x, from.z);
                var centre = map.CellToWorld(cx, cy);
                if (map.IsCellWalkable(cx, cy) && IsClear(map, centre, to)) safe.Add(centre);
            }
            safe.Add(to);
            from = to;
        }
        return safe;
    }

    private static bool IsClear(PathingMap map, (double x, double z) a, (double x, double z) b)
    {
        double length = double.Hypot(b.x - a.x, b.z - a.z);
        for (double at = 0; at < length; at += .2)
            if (!map.IsWalkable(a.x + (b.x - a.x) * at / length, a.z + (b.z - a.z) * at / length)) return false;
        return true;
    }

    public static bool Reaches(PathingMap map, List<(double x, double z)> path, double goalX, double goalZ)
    {
        if (path.Count == 0) return false;
        var (gx, gz) = map.SnapToWalkable(goalX, goalZ, 24);
        return double.Hypot(path[^1].x - gx, path[^1].z - gz) < ReachMeters;
    }

    /// <summary>Chỗ đứng được gần đây nhất mà từ đó đi bộ ra được các vùng khác; null nếu quanh đây không có.</summary>
    public static (double x, double z)? NearestReachable(PathingMap map, WorldLayout layout, double x, double z)
        => NetworkOf(map, layout).NearestReachable(x, z);

    /// <summary>Tính sẵn mạng đường (vài giây, gọi ở luồng phụ lúc nạp map).</summary>
    public static void Prepare(PathingMap map, WorldLayout layout) => NetworkOf(map, layout);

    /// <summary>Các đầu đường phải đi qua (mét); rỗng nếu hai điểm cùng vùng hoặc có điểm không thuộc phần đất đã nối.</summary>
    public static List<(double x, double z)> Stops(PathingMap map, WorldLayout layout, (double x, double z) from, (double x, double z) to)
        => NetworkOf(map, layout).Stops(from, to).Select(n => Meters(NetworkOf(map, layout).Nodes[n])).ToList();

    private static readonly ConditionalWeakTable<PathingMap, Lazy<Network>> Networks = new();

    private static Network NetworkOf(PathingMap map, WorldLayout layout)
        => Networks.GetValue(map, m => new Lazy<Network>(() => new Network(m, layout))).Value;

    private static bool SameSide(WorldLayout l, double x, double z, double goalX, double goalZ)
        => BlockAt(l, Tile(x, z)) is var a && a >= 0 && a == BlockAt(l, Tile(goalX, goalZ));

    private static int BlockAt(WorldLayout l, (double X, double Y) tile)
    {
        for (int i = 0; i < l.Blocks.Count; i++) if (l.Blocks[i].ContainsDst(tile.X, tile.Y)) return i;
        return -1;
    }

    private static (double X, double Y) Tile(double x, double z)
        => ((x + WorldLayout.HalfExtent) / WorldLayout.TileMeters, (WorldLayout.HalfExtent - z) / WorldLayout.TileMeters);

    private static (double x, double z) Meters((double X, double Y) tile)
        => (tile.X * WorldLayout.TileMeters - WorldLayout.HalfExtent, WorldLayout.HalfExtent - tile.Y * WorldLayout.TileMeters);

    private static double Distance((double X, double Y) a, (double X, double Y) b) => double.Hypot(a.X - b.X, a.Y - b.Y);

    /// <summary>Chi phí đi từ mọi ô của một vùng tới một cổng của vùng đó (Dijkstra, tránh đi sát tường).</summary>
    private sealed class GateField
    {
        private const int SearchCells = 120;
        private const int MarginTiles = 3, NearWallCost = 10, Unreached = int.MaxValue;
        /// <summary>Chi phí của một ô địa hình đi thẳng (4 ô nhỏ × 10).</summary>
        private const double CostPerTile = 40;
        private static readonly (int dx, int dy, int cost)[] Steps =
            { (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14) };

        private readonly PathingMap _map;
        private readonly int _x0, _y0, _w, _h;
        private readonly int[] _cost;

        public GateField(PathingMap map, WorldBlock block, (double X, double Y) gate)
        {
            _map = map;
            _x0 = Math.Max(0, (block.DstX - MarginTiles) * 4);
            _y0 = Math.Max(0, (block.DstY - MarginTiles) * 4);
            _w = Math.Min(map.Width, (block.DstX + block.Width + MarginTiles) * 4) - _x0;
            _h = Math.Min(map.Height, (block.DstY + block.Height + MarginTiles) * 4) - _y0;
            _cost = new int[_w * _h];
            Array.Fill(_cost, Unreached);

            var (gx, gz) = Meters(gate);
            (gx, gz) = map.SnapToWalkable(gx, gz, 8);
            var (sx, sy) = map.WorldToCell(gx, gz);
            if (!Inside(sx, sy) || !map.IsCellWalkable(sx, sy)) return;
            var open = new PriorityQueue<int, int>();
            _cost[Index(sx, sy)] = 0;
            open.Enqueue(Index(sx, sy), 0);
            while (open.TryDequeue(out int at, out int cost))
            {
                if (cost > _cost[at]) continue;
                int cx = at % _w + _x0, cy = at / _w + _y0;
                foreach (var (dx, dy, step) in Steps)
                {
                    if (!CanStep(cx, cy, dx, dy)) continue;
                    int next = Index(cx + dx, cy + dy), total = cost + step + (NearWall(cx + dx, cy + dy) ? NearWallCost : 0);
                    if (total >= _cost[next]) continue;
                    _cost[next] = total;
                    open.Enqueue(next, total);
                }
            }
        }

        private int Index(int cx, int cy) => (cy - _y0) * _w + cx - _x0;
        private bool Inside(int cx, int cy) => cx >= _x0 && cy >= _y0 && cx < _x0 + _w && cy < _y0 + _h;

        private bool CanStep(int cx, int cy, int dx, int dy)
            => Inside(cx + dx, cy + dy) && _map.IsCellWalkable(cx + dx, cy + dy)
               && (dx == 0 || dy == 0 || (_map.IsCellWalkable(cx + dx, cy) && _map.IsCellWalkable(cx, cy + dy)));

        private bool NearWall(int cx, int cy)
        {
            foreach (var (dx, dy, _) in Steps) if (!_map.IsCellWalkable(cx + dx, cy + dy)) return true;
            return false;
        }

        /// <summary>Quãng đường (ô địa hình) từ điểm tới cổng; null nếu không tới được.</summary>
        public double? TilesFrom(double x, double z)
        {
            (x, z) = _map.SnapToWalkable(x, z, 24);
            var (cx, cy) = _map.WorldToCell(x, z);
            return Inside(cx, cy) && _cost[Index(cx, cy)] is var c && c != Unreached ? c / CostPerTile : null;
        }

        /// <summary>Chỗ gần điểm này nhất mà từ cổng đi tới được (bấm vào giữa mái nhà, sang bên kia tường...).</summary>
        public (double x, double z)? NearestReached(double x, double z)
        {
            var (cx, cy) = _map.WorldToCell(x, z);
            (int d, int x, int y)? best = null;
            for (int r = 0; r <= SearchCells && (best == null || r * r <= best.Value.d); r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx += Math.Abs(dy) == r ? 1 : Math.Max(1, 2 * r))
                    {
                        if (!Inside(cx + dx, cy + dy) || _cost[Index(cx + dx, cy + dy)] == Unreached) continue;
                        int d = dx * dx + dy * dy;
                        if (best == null || d < best.Value.d) best = (d, cx + dx, cy + dy);
                    }
            return best is { } b ? _map.CellToWorld(b.x, b.y) : null;
        }

        /// <summary>Đường từ điểm tới cổng (hoặc chiều ngược lại).</summary>
        public List<(double x, double z)> Path(double x, double z, bool towardsGate)
        {
            (x, z) = _map.SnapToWalkable(x, z, 24);
            var (cx, cy) = _map.WorldToCell(x, z);
            var cells = new List<(int x, int y)> { (cx, cy) };
            while (_cost[Index(cx, cy)] > 0)
            {
                int best = _cost[Index(cx, cy)];
                var to = (cx, cy);
                foreach (var (dx, dy, _) in Steps)
                    if (CanStep(cx, cy, dx, dy) && _cost[Index(cx + dx, cy + dy)] < best) { best = _cost[Index(cx + dx, cy + dy)]; to = (cx + dx, cy + dy); }
                if (to == (cx, cy)) break;
                (cx, cy) = to;
                cells.Add(to);
            }
            if (!towardsGate) cells.Reverse();
            return Pathfinder.Straighten(_map, cells, StraightCells).Select(c => _map.CellToWorld(c.x, c.y)).ToList();
        }
    }

    /// <summary>Đầu đường, đoạn đường và các cổng của từng vùng.</summary>
    private sealed class Network
    {
        private readonly PathingMap _map;
        private readonly WorldLayout _layout;
        public readonly List<(double X, double Y)> Nodes = new();
        /// <summary>Đoạn đường nối với chi phí (ô) và đường đi đã tìm sẵn theo chiều a → b.</summary>
        private readonly Dictionary<(int a, int b), (double cost, List<(double x, double z)> path)> _legs = new();
        private readonly List<Dictionary<int, GateField>> _gates;

        public Network(PathingMap map, WorldLayout l)
        {
            _map = map;
            _layout = l;
            var roads = l.Roads.Select(r => (a: AddNode(r.X1, r.Y1), b: AddNode(r.X2, r.Y2))).ToList();
            _gates = l.Blocks.Select(_ => new Dictionary<int, GateField>()).ToList();
            var fields = l.Blocks.SelectMany((b, i) => Enumerable.Range(0, Nodes.Count)
                .Where(n => WorldLayout.RectDistance(b, Nodes[n].X, Nodes[n].Y) < 2).Select(n => (i, n))).ToList();
            var built = new GateField[fields.Count];
            Parallel.For(0, fields.Count, k => built[k] = new GateField(map, l.Blocks[fields[k].i], Nodes[fields[k].n]));
            for (int k = 0; k < fields.Count; k++) _gates[fields[k].i][fields[k].n] = built[k];

            foreach (var (a, b) in roads)
                foreach (var (from, to) in new[] { (a, b), (b, a) })
                {
                    var (ax, az) = Snap(from);
                    var (bx, bz) = Snap(to);
                    _legs[(from, to)] = (Distance(Nodes[a], Nodes[b]), Pathfinder.FindPath(map, ax, az, bx, bz, MoveOrderNodes));
                }
            foreach (var gates in _gates)
                foreach (int from in gates.Keys)
                    foreach (var (to, field) in gates)
                    {
                        if (from == to || _legs.ContainsKey((from, to))) continue;
                        var (x, z) = Snap(from);
                        if (field.TilesFrom(x, z) is { } cost) _legs[(from, to)] = (cost, field.Path(x, z, towardsGate: true));
                    }
        }

        private (double x, double z) Snap(int node)
        {
            var (x, z) = Meters(Nodes[node]);
            return _map.SnapToWalkable(x, z, 8);
        }

        private int AddNode(double tx, double ty)
        {
            int i = Nodes.FindIndex(n => double.Hypot(n.X - tx, n.Y - ty) < .5);
            if (i >= 0) return i;
            Nodes.Add((tx, ty));
            return Nodes.Count - 1;
        }

        /// <summary>Các đầu đường nối được với một điểm: trong vùng là các cổng tới được, trên đường nối là hai đầu đoạn gần nhất.</summary>
        private Dictionary<int, double> Attach((double x, double z) p, out int block)
        {
            var tile = Tile(p.x, p.z);
            block = BlockAt(_layout, tile);
            var found = new Dictionary<int, double>();
            if (block >= 0)
            {
                foreach (var (node, field) in _gates[block]) if (field.TilesFrom(p.x, p.z) is { } cost) found[node] = cost;
                return found;
            }
            var road = _layout.Roads.MinBy(r => r.Distance(tile.X, tile.Y) - r.HalfWidth)!;
            if (road.Distance(tile.X, tile.Y) > road.HalfWidth + 3) return found;
            foreach (int n in new[] { AddNode(road.X1, road.Y1), AddNode(road.X2, road.Y2) }) found[n] = Distance(tile, Nodes[n]);
            return found;
        }

        public (double x, double z)? NearestReachable(double x, double z)
        {
            var tile = Tile(x, z);
            int block = BlockAt(_layout, tile);
            if (block >= 0)
                return _gates[block].Values.Select(f => f.NearestReached(x, z)).Where(p => p != null)
                    .MinBy(p => double.Hypot(p!.Value.x - x, p.Value.z - z));
            if (!_layout.Roads.Any(r => r.Distance(tile.X, tile.Y) <= r.HalfWidth)) return null;
            var at = _map.SnapToWalkable(x, z, 8);
            return _map.IsWalkable(at.x, at.z) ? at : null;
        }

        public List<int> Stops((double x, double z) from, (double x, double z) to)
        {
            var stops = new List<int>();
            var start = Attach(from, out int startBlock);
            var goal = Attach(to, out int goalBlock);
            if (start.Count == 0 || goal.Count == 0 || (startBlock >= 0 && startBlock == goalBlock)) return stops;

            var cost = Enumerable.Repeat(double.MaxValue, Nodes.Count).ToArray();
            var previous = Enumerable.Repeat(-1, Nodes.Count).ToArray();
            foreach (var (n, d) in start) cost[n] = d;
            for (bool changed = true; changed;)
            {
                changed = false;
                foreach (var ((a, b), leg) in _legs)
                    if (cost[a] < double.MaxValue && cost[a] + leg.cost < cost[b] - 1e-9) { cost[b] = cost[a] + leg.cost; previous[b] = a; changed = true; }
            }
            int at = goal.MinBy(g => cost[g.Key] == double.MaxValue ? double.MaxValue : cost[g.Key] + g.Value).Key;
            if (cost[at] == double.MaxValue) return stops;
            for (; at >= 0; at = previous[at]) stops.Add(at);
            stops.Reverse();
            return stops;
        }

        public List<(double x, double z)>? Route(double x, double z, double goalX, double goalZ)
        {
            var stops = Stops((x, z), (goalX, goalZ));
            if (stops.Count == 0)
            {
                // Đích không đứng được: tới chỗ gần đó nhất
                int block = BlockAt(_layout, Tile(goalX, goalZ));
                if (block < 0 || block == BlockAt(_layout, Tile(x, z)) || _gates[block].Count == 0) return null;
                if (_gates[block].Values.First().NearestReached(goalX, goalZ) is not { } near) return null;
                (goalX, goalZ) = near;
                stops = Stops((x, z), near);
                if (stops.Count == 0) return null;
            }
            var path = Leg((x, z), stops[0], towardsNode: true);
            for (int i = 1; i < stops.Count; i++) path.AddRange(_legs[(stops[i - 1], stops[i])].path);
            path.AddRange(Leg((goalX, goalZ), stops[^1], towardsNode: false));
            return path;
        }

        private List<(double x, double z)> Leg((double x, double z) p, int node, bool towardsNode)
        {
            int block = BlockAt(_layout, Tile(p.x, p.z));
            if (block >= 0) return _gates[block][node].Path(p.x, p.z, towardsNode);
            var (nx, nz) = Snap(node);
            return towardsNode ? Pathfinder.FindPath(_map, p.x, p.z, nx, nz, MoveOrderNodes) : Pathfinder.FindPath(_map, nx, nz, p.x, p.z, MoveOrderNodes);
        }
    }
}
