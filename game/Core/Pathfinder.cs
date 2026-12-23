using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Fast 8-directional A* pathfinder on PathingMap with no-corner-cutting
/// and line-of-sight string pulling for smooth WC3-style movement.
/// </summary>
public static class Pathfinder
{
    private static readonly (int dx, int dy, int cost)[] Neighbors =
    {
        ( 1,  0, 10), (-1,  0, 10), ( 0,  1, 10), ( 0, -1, 10),
        ( 1,  1, 14), ( 1, -1, 14), (-1,  1, 14), (-1, -1, 14)
    };

    public static List<(double x, double z)> FindPath(
        PathingMap map,
        double startX, double startZ,
        double goalX, double goalZ,
        int maxExpandedNodes = 3000)
    {
        var result = new List<(double x, double z)>();

        double effStartX = startX, effStartZ = startZ;
        var (sx, sy) = map.WorldToCell(effStartX, effStartZ);
        if (!map.IsCellWalkable(sx, sy))
        {
            (effStartX, effStartZ) = map.FindNearestWalkable(startX, startZ, 12);
            (sx, sy) = map.WorldToCell(effStartX, effStartZ);
            if (!map.IsCellWalkable(sx, sy)) return result;
        }

        double effGoalX = goalX, effGoalZ = goalZ;
        var (gx, gy) = map.WorldToCell(effGoalX, effGoalZ);
        if (!map.IsCellWalkable(gx, gy))
        {
            (effGoalX, effGoalZ) = map.FindNearestWalkable(goalX, goalZ, 24);
            (gx, gy) = map.WorldToCell(effGoalX, effGoalZ);
            if (!map.IsCellWalkable(gx, gy)) return result;
        }

        // A goal point hugging a wall (actor body would overlap it) is unreachable exactly: aim for the cell
        // centre instead, otherwise the unit grinds against the wall trying to reach the clicked point.
        if (!map.IsWalkable(effGoalX, effGoalZ)) (effGoalX, effGoalZ) = map.CellToWorld(gx, gy);

        if (sx == gx && sy == gy)
        {
            result.Add((effGoalX, effGoalZ));
            return result;
        }

        // Fast path: a straight walk with full body clearance needs zero A* search
        if (map.HasLineOfSight(sx, sy, gx, gy) && map.HasClearance(effStartX, effStartZ, effGoalX, effGoalZ))
        {
            result.Add((effGoalX, effGoalZ));
            return result;
        }

        int w = map.Width;
        int startIdx = sy * w + sx;
        int goalIdx = gy * w + gx;

        var open = new PriorityQueue<int, int>();
        var gScore = new Dictionary<int, int>(256) { [startIdx] = 0 };
        var cameFrom = new Dictionary<int, int>(256);
        var closed = new HashSet<int>(256);

        int startH = OctileHeuristic(sx, sy, gx, gy);
        open.Enqueue(startIdx, startH);

        int bestIdx = startIdx;
        int bestH = startH;
        int expanded = 0;

        while (open.Count > 0 && expanded < maxExpandedNodes)
        {
            int cur = open.Dequeue();
            if (!closed.Add(cur)) continue;
            expanded++;

            if (cur == goalIdx)
            {
                bestIdx = goalIdx;
                break;
            }

            int cx = cur % w;
            int cy = cur / w;
            int curG = gScore[cur];

            for (int i = 0; i < Neighbors.Length; i++)
            {
                var (dx, dy, stepCost) = Neighbors[i];
                int nx = cx + dx;
                int ny = cy + dy;
                if (!map.IsCellWalkable(nx, ny)) continue;

                // Prevent corner cutting on diagonals
                if (dx != 0 && dy != 0)
                {
                    if (!map.IsCellWalkable(cx + dx, cy) || !map.IsCellWalkable(cx, cy + dy))
                        continue;
                }

                int nIdx = ny * w + nx;
                if (closed.Contains(nIdx)) continue;

                int tentativeG = curG + stepCost;
                if (!gScore.TryGetValue(nIdx, out int existingG) || tentativeG < existingG)
                {
                    cameFrom[nIdx] = cur;
                    gScore[nIdx] = tentativeG;
                    int h = OctileHeuristic(nx, ny, gx, gy);
                    if (h < bestH)
                    {
                        bestH = h;
                        bestIdx = nIdx;
                    }
                    open.Enqueue(nIdx, tentativeG + h);
                }
            }
        }

        if (bestIdx == startIdx) return result;

        // Reconstruct cell path from start to bestIdx
        var cells = new List<(int x, int y)>();
        int trace = bestIdx;
        while (trace != startIdx)
        {
            cells.Add((trace % w, trace / w));
            if (!cameFrom.TryGetValue(trace, out trace)) break;
        }
        cells.Add((sx, sy));
        cells.Reverse();

        var smoothed = Straighten(map, cells);

        for (int i = 0; i < smoothed.Count; i++)
        {
            if (i == smoothed.Count - 1 && bestIdx == goalIdx)
            {
                result.Add((effGoalX, effGoalZ));
            }
            else
            {
                result.Add(map.CellToWorld(smoothed[i].x, smoothed[i].y));
            }
        }

        return result;
    }

    /// <summary>
    /// String pulling: drop intermediate waypoints only when the straightened segment keeps the whole
    /// actor body off the walls (cell line-of-sight alone lets the body clip wall corners).
    /// <paramref name="longest"/> giới hạn số ô của một đoạn, để đường rất dài không phải thử mọi cặp ô.
    /// </summary>
    public static List<(int x, int y)> Straighten(PathingMap map, List<(int x, int y)> cells, int longest = int.MaxValue)
    {
        var smoothed = new List<(int x, int y)>();
        int anchor = 0;
        while (anchor < cells.Count - 1)
        {
            int furthest = anchor + 1;
            for (int probe = (int)Math.Min(cells.Count - 1, (long)anchor + longest); probe > anchor + 1; probe--)
            {
                if (map.HasLineOfSight(cells[anchor].x, cells[anchor].y, cells[probe].x, cells[probe].y)
                    && SegmentClear(map, cells[anchor], cells[probe]))
                {
                    furthest = probe;
                    break;
                }
            }
            smoothed.Add(cells[furthest]);
            anchor = furthest;
        }
        return smoothed;
    }

    private static bool SegmentClear(PathingMap map, (int x, int y) a, (int x, int y) b)
    {
        var (ax, az) = map.CellToWorld(a.x, a.y);
        var (bx, bz) = map.CellToWorld(b.x, b.y);
        return map.HasClearance(ax, az, bx, bz);
    }

    private static int OctileHeuristic(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = Math.Abs(y1 - y0);
        return 10 * (dx + dy) - 6 * Math.Min(dx, dy);
    }
}
