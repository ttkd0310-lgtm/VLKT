using System;
using System.IO;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>
/// 2D walkability grid loaded from WC3 pathing-baked.bin (or pathing.bin) + terrain.json.
/// Resolution: 1920x1920 cells (0.5 Godot meters / 32 WC3 units per cell).
/// Bit 0x02 = NoWalk (walls, buildings, cliffs, deep water, map boundaries).
/// </summary>
public sealed partial class PathingMap
{
    public const byte NoWalkBit = 0x02;
    public const double Wc3PerGodotMeter = 64.0;
    public const double DefaultActorRadius = 0.20;

    public int Width { get; }
    public int Height { get; }
    public double OffsetX { get; }
    public double OffsetY { get; }
    public double CellWc3Size { get; }
    public double CellMeters { get; }
    public byte[] Flags { get; }

    public PathingMap(int width, int height, double offsetX, double offsetY, double cellWc3Size, byte[] flags)
    {
        Width = width;
        Height = height;
        OffsetX = offsetX;
        OffsetY = offsetY;
        CellWc3Size = cellWc3Size;
        CellMeters = cellWc3Size / Wc3PerGodotMeter;
        Flags = flags;
    }

    public static PathingMap? LoadFromRaw(string rawDir)
    {
        string pathJson = Path.Combine(rawDir, "pathing.json");
        string terrainJson = Path.Combine(rawDir, "terrain.json");
        string bakedBin = Path.Combine(rawDir, "pathing-baked.bin");
        string origBin = Path.Combine(rawDir, "pathing.bin");
        string binPath = File.Exists(bakedBin) ? bakedBin : origBin;

        if (!File.Exists(pathJson) || !File.Exists(terrainJson) || !File.Exists(binPath))
            return null;

        using var pDoc = JsonDocument.Parse(File.ReadAllText(pathJson));
        using var tDoc = JsonDocument.Parse(File.ReadAllText(terrainJson));

        int width = pDoc.RootElement.GetProperty("width").GetInt32();
        int height = pDoc.RootElement.GetProperty("height").GetInt32();
        double offsetX = tDoc.RootElement.GetProperty("offsetX").GetDouble();
        double offsetY = tDoc.RootElement.GetProperty("offsetY").GetDouble();
        double tileSize = tDoc.RootElement.GetProperty("tileSize").GetDouble();
        double cellWc3 = tileSize / 4.0;

        byte[] flags = File.ReadAllBytes(binPath);
        if (flags.Length < width * height)
            return null;

        if (WorldLayout.Active is { } layout && width == WorldLayout.SourceTiles * 4 && height == width)
            return new PathingMap(layout.TilesX * 4, layout.TilesY * 4, offsetX, offsetY, cellWc3, SeamlessTerrain.BuildPathing(flags, layout));
        return new PathingMap(width, height, offsetX, offsetY, cellWc3, flags);
    }

    public (int cx, int cy) WorldToCell(double gx, double gz)
    {
        double wx = gx * Wc3PerGodotMeter;
        double wy = -gz * Wc3PerGodotMeter;
        int cx = (int)Math.Floor((wx - OffsetX) / CellWc3Size);
        int cy = (int)Math.Floor((wy - OffsetY) / CellWc3Size);
        return (cx, cy);
    }

    public (double gx, double gz) CellToWorld(int cx, int cy)
    {
        double gx = (OffsetX + (cx + 0.5) * CellWc3Size) / Wc3PerGodotMeter;
        double gz = -((OffsetY + (cy + 0.5) * CellWc3Size) / Wc3PerGodotMeter);
        return (gx, gz);
    }

    public bool InBounds(int cx, int cy) => cx >= 0 && cx < Width && cy >= 0 && cy < Height;

    public bool IsCellWalkable(int cx, int cy)
    {
        if (cx < 0 || cx >= Width || cy < 0 || cy >= Height) return false;
        return (Flags[cy * Width + cx] & NoWalkBit) == 0;
    }

    public bool IsWalkable(double gx, double gz, double radius = DefaultActorRadius)
    {
        var (cx, cy) = WorldToCell(gx, gz);
        if (!IsCellWalkable(cx, cy)) return false;

        if (radius <= 0.05) return true;

        // Check 4 cardinal + 4 diagonal perimeter samples around actor radius
        double diag = radius * 0.70710678;
        return IsPointWalkable(gx + radius, gz)
            && IsPointWalkable(gx - radius, gz)
            && IsPointWalkable(gx, gz + radius)
            && IsPointWalkable(gx, gz - radius)
            && IsPointWalkable(gx + diag, gz + diag)
            && IsPointWalkable(gx - diag, gz + diag)
            && IsPointWalkable(gx + diag, gz - diag)
            && IsPointWalkable(gx - diag, gz - diag);
    }

    private bool IsPointWalkable(double gx, double gz)
    {
        var (cx, cy) = WorldToCell(gx, gz);
        return IsCellWalkable(cx, cy);
    }

    /// <summary>
    /// Resolves a movement step from (x, z) to (targetX, targetZ) with wall sliding.
    /// Returns true if the actor moved, false if completely blocked.
    /// </summary>
    public bool TryResolveStep(
        double x, double z,
        double targetX, double targetZ,
        double radius,
        out double outX, out double outZ)
    {
        if (RingWalls.Count > 0 && CrossesRingWall(x, z, targetX, targetZ, radius))
        {
            outX = x;
            outZ = z;
            return false;
        }
        if (IsWalkable(targetX, targetZ, radius))
        {
            outX = targetX;
            outZ = targetZ;
            return true;
        }

        // If currently stuck inside a blocked cell, allow escaping onto any walkable point
        if (!IsWalkable(x, z, radius))
        {
            if (IsPointWalkable(targetX, targetZ))
            {
                outX = targetX;
                outZ = targetZ;
                return true;
            }
            var (escX, escZ) = FindNearestWalkable(x, z, 8);
            double edx = escX - x, edz = escZ - z;
            double edist = double.Hypot(edx, edz);
            double stepLen = double.Hypot(targetX - x, targetZ - z);
            if (edist > 0.01 && stepLen > 0.001)
            {
                double mv = Math.Min(edist, stepLen);
                outX = x + (edx / edist) * mv;
                outZ = z + (edz / edist) * mv;
                return true;
            }
        }

        double dx = targetX - x;
        double dz = targetZ - z;

        // Axis-separated wall sliding (prefer the dominant axis first)
        if (Math.Abs(dx) >= Math.Abs(dz))
        {
            if (Math.Abs(dx) > 1e-5 && IsWalkable(targetX, z, radius))
            {
                outX = targetX;
                outZ = z;
                return true;
            }
            if (Math.Abs(dz) > 1e-5 && IsWalkable(x, targetZ, radius))
            {
                outX = x;
                outZ = targetZ;
                return true;
            }
        }
        else
        {
            if (Math.Abs(dz) > 1e-5 && IsWalkable(x, targetZ, radius))
            {
                outX = x;
                outZ = targetZ;
                return true;
            }
            if (Math.Abs(dx) > 1e-5 && IsWalkable(targetX, z, radius))
            {
                outX = targetX;
                outZ = z;
                return true;
            }
        }

        // Angled slide fallback for diagonal walls (±35° and ±65°)
        double len = double.Hypot(dx, dz);
        if (len > 1e-4)
        {
            double baseAngle = Math.Atan2(dz, dx);
            ReadOnlySpan<double> offsets = stackalloc double[] { 0.61, -0.61, 1.13, -1.13 };
            foreach (double off in offsets)
            {
                double a = baseAngle + off;
                double sx = x + Math.Cos(a) * len * 0.78;
                double sz = z + Math.Sin(a) * len * 0.78;
                if (IsWalkable(sx, sz, radius))
                {
                    outX = sx;
                    outZ = sz;
                    return true;
                }
            }
        }

        // No "centre cell is walkable" fallback here: it ignored the actor radius and let units clip into walls.
        // 1-cell gaps stay passable because a cell centre always clears DefaultActorRadius (0.2 < half-cell 0.25).
        outX = x;
        outZ = z;
        return false;
    }

    /// <summary>
    /// Raymarches a dash/blink along (x, z) -> (targetX, targetZ) up to maxDist,
    /// stopping cleanly before any wall or unwalkable obstacle.
    /// </summary>
    public (double x, double z) ClampDash(
        double x, double z,
        double targetX, double targetZ,
        double maxDist,
        double radius = DefaultActorRadius)
    {
        double dx = targetX - x, dz = targetZ - z;
        double d = double.Hypot(dx, dz);
        if (d < 0.01) return (x, z);

        double totalDist = Math.Min(d, maxDist);
        double dirX = dx / d, dirZ = dz / d;
        const double stepSize = 0.25;
        int steps = Math.Max(1, (int)Math.Ceiling(totalDist / stepSize));

        double lastX = x, lastZ = z;
        for (int i = 1; i <= steps; i++)
        {
            double dist = Math.Min(totalDist, i * stepSize);
            double nx = x + dirX * dist;
            double nz = z + dirZ * dist;
            if (!IsWalkable(nx, nz, radius)) break;
            if (RingWalls.Count > 0 && CrossesRingWall(lastX, lastZ, nx, nz, radius)) break;
            lastX = nx;
            lastZ = nz;
        }
        return (lastX, lastZ);
    }

    /// <summary>
    /// Finds the nearest walkable cell center to (gx, gz) within maxRadiusCells.
    /// </summary>
    public (double gx, double gz) FindNearestWalkable(double gx, double gz, int maxRadiusCells = 20)
    {
        var (scx, scy) = WorldToCell(gx, gz);
        if (IsCellWalkable(scx, scy)) return (gx, gz);

        for (int r = 1; r <= maxRadiusCells; r++)
        {
            int bestCx = -1, bestCy = -1;
            double bestDistSq = double.MaxValue;

            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    int cx = scx + dx, cy = scy + dy;
                    if (!IsCellWalkable(cx, cy)) continue;
                    double dSq = dx * dx + dy * dy;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestCx = cx;
                        bestCy = cy;
                    }
                }
            }

            if (bestCx >= 0) return CellToWorld(bestCx, bestCy);
        }

        return (gx, gz);
    }

    /// <summary>
    /// True when an actor of <paramref name="radius"/> can walk the straight segment (x0, z0) -> (x1, z1)
    /// without any part of its body touching a NoWalk cell. Used for path smoothing so straightened
    /// segments never graze wall corners.
    /// </summary>
    public bool HasClearance(double x0, double z0, double x1, double z1, double radius = DefaultActorRadius)
    {
        double dx = x1 - x0, dz = z1 - z0;
        double len = double.Hypot(dx, dz);
        // Sample finer than a cell so a body sweep can never skip over a 1-cell wall.
        const double sampleStep = 0.125;
        int steps = Math.Max(1, (int)Math.Ceiling(len / sampleStep));
        for (int i = 0; i <= steps; i++)
        {
            double t = (double)i / steps;
            if (!IsWalkable(x0 + dx * t, z0 + dz * t, radius)) return false;
        }
        return true;
    }

    /// <summary>
    /// Returns (x, z) when the actor fits there, otherwise the nearest walkable cell centre (which always fits).
    /// </summary>
    public (double x, double z) SnapToWalkable(double x, double z, int maxRadiusCells = 28, double radius = DefaultActorRadius)
    {
        if (IsWalkable(x, z, radius)) return (x, z);
        var (cx, cy) = WorldToCell(x, z);
        if (IsCellWalkable(cx, cy)) return CellToWorld(cx, cy);
        return FindNearestWalkable(x, z, maxRadiusCells);
    }

    /// <summary>
    /// Conservative grid line-of-sight check (prevents corner cutting across diagonal walls).
    /// </summary>
    public bool HasLineOfSight(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;

        int cx = x0, cy = y0;
        while (true)
        {
            if (!IsCellWalkable(cx, cy)) return false;
            if (cx == x1 && cy == y1) return true;

            int e2 = err * 2;
            bool stepX = e2 > -dy;
            bool stepY = e2 < dx;

            if (stepX && stepY)
            {
                // Diagonal step: require both orthogonal neighbors to be walkable (no corner cutting)
                if (!IsCellWalkable(cx + sx, cy) || !IsCellWalkable(cx, cy + sy))
                    return false;
            }

            if (stepX) { err -= dy; cx += sx; }
            if (stepY) { err += dx; cy += sy; }
        }
    }
}
