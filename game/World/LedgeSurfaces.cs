using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.World;

/// <summary>
/// Độ cao đỉnh đá, mái nhà ở những chỗ chỉ khinh công mới tới được. Map gốc để trống ô đi được bên trong khối đá, nên
/// nếu đặt nhân vật theo địa hình thì nhân vật chìm trong đá. Lớp này chỉ có khi bật Mở rộng và chỉ phủ đúng các khoảnh đó.
/// </summary>
public sealed class LedgeSurfaceMap
{
    private const float CellSize = 0.25f;
    /// <summary>Mặt đá thấp hơn chừng này so với đất thì coi như đất.</summary>
    private const float MinAboveGround = 0.3f;
    /// <summary>Chân chìm vào đá nhiều nhất chừng này sau khi làm mượt chỗ lởm chởm.</summary>
    private const float MaxSink = 0.35f;

    private readonly Dictionary<(int, int), float> _top = new();
    private Dictionary<(int, int), float> _height = new();
    private readonly Func<float, float, float> _ground;

    public LedgeSurfaceMap(PathingMap map, IEnumerable<(int cx, int cy)> pathingCells, Func<float, float, float> ground)
    {
        _ground = ground;
        int per = Math.Max(1, (int)Math.Round(map.CellMeters / CellSize));
        foreach (var (cx, cy) in pathingCells)
        {
            var (x, z) = map.CellToWorld(cx, cy);
            for (int i = 0; i < per; i++)
            for (int k = 0; k < per; k++)
            {
                float px = (float)x + (i - (per - 1) * .5f) * CellSize, pz = (float)z + (k - (per - 1) * .5f) * CellSize;
                _top[Cell(px, pz)] = float.MinValue;
            }
        }
        if (_top.Count == 0) return;
        Chunks = _top.Keys.Select(c => Chunk(c.Item1 * CellSize, c.Item2 * CellSize)).ToHashSet();
    }

    private HashSet<(int, int)> Chunks { get; } = new();
    public int CellCount => _height.Count;

    private static (int, int) Cell(float x, float z) => ((int)MathF.Floor(x / CellSize), (int)MathF.Floor(z / CellSize));
    private static (int, int) Chunk(float x, float z) => ((int)MathF.Floor(x / 4), (int)MathF.Floor(z / 4));

    /// <summary>Hộp bao này có chạm khoảnh nào không (loại nhanh doodad ở xa trước khi đọc mesh).</summary>
    public bool Touches(Aabb box)
    {
        var (x0, z0) = Chunk(box.Position.X, box.Position.Z);
        var (x1, z1) = Chunk(box.End.X, box.End.Z);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (Chunks.Contains((x, z))) return true;
        return false;
    }

    public void AddMesh(Mesh mesh, Transform3D xform)
    {
        if (!Touches(xform * mesh.GetAabb())) return;
        var faces = mesh.GetFaces();
        for (int i = 0; i + 2 < faces.Length; i += 3) AddTriangle(xform * faces[i], xform * faces[i + 1], xform * faces[i + 2]);
    }

    private void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
    {
        float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
        if (MathF.Abs(d) < 1e-9f) return;
        var (x0, z0) = Cell(MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Min(a.Z, MathF.Min(b.Z, c.Z)));
        var (x1, z1) = Cell(MathF.Max(a.X, MathF.Max(b.X, c.X)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z)));
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (!_top.TryGetValue((x, z), out float top)) continue;
            float px = (x + .5f) * CellSize, pz = (z + .5f) * CellSize;
            float u = ((b.Z - c.Z) * (px - c.X) + (c.X - b.X) * (pz - c.Z)) / d;
            float v = ((c.Z - a.Z) * (px - c.X) + (a.X - c.X) * (pz - c.Z)) / d;
            if (u < -.01f || v < -.01f || u + v > 1.01f) continue;
            float h = u * a.Y + v * b.Y + (1 - u - v) * c.Y;
            if (h > top) _top[(x, z)] = h;
        }
    }

    /// <summary>Chốt độ cao, làm mượt vùng 5x5 để đi trên đá không giật lên giật xuống.</summary>
    public void Finish()
    {
        var raw = new Dictionary<(int, int), float>(_top.Count);
        foreach (var (key, top) in _top)
            raw[key] = MathF.Max(top, _ground((key.Item1 + .5f) * CellSize, (key.Item2 + .5f) * CellSize));
        _height = new(raw.Count);
        foreach (var (key, h) in raw)
        {
            float sum = 0;
            int n = 0;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                if (raw.TryGetValue((key.Item1 + dx, key.Item2 + dz), out float near)) { sum += near; n++; }
            float smooth = MathF.Max(sum / n, h - MaxSink);
            if (smooth > _ground((key.Item1 + .5f) * CellSize, (key.Item2 + .5f) * CellSize) + MinAboveGround) _height[key] = smooth;
        }
        _top.Clear();
    }

    public float? Sample(float x, float z) => _height.TryGetValue(Cell(x, z), out float h) ? h : null;
}

public partial class WorldManager
{
    /// <summary>Đỉnh đá và mái nhà tới được bằng điểm đạp; null khi tắt Mở rộng.</summary>
    public LedgeSurfaceMap? Ledges { get; private set; }

    /// <summary>Tán cây, bụi, khói không đứng lên được.</summary>
    private static readonly System.Text.RegularExpressions.Regex FoliageFileRe =
        new(@"tree|cay|bamboo|plant|crass|grass|khoi|smoke", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public void RaiseLedges(PathingMap map, ExplorationMap exploration)
    {
        if (_doodadData == null || _doodadTypes == null || Terrain == null) return;
        ulong started = Time.GetTicksMsec();
        var ledges = new LedgeSurfaceMap(map, ExplorationRules.LeapPockets(map, exploration), Terrain.SampleHeightAtWorld);
        foreach (var d in _doodadData.Doodads)
        {
            if (!_doodadTypes.TryGetValue(d.Id, out var type)) continue;
            if (FoliageFileRe.IsMatch((type.File ?? "").Split('\\', '/')[^1])) continue;
            var at = DoodadInstanceTransform(d);
            // Khối lớn nhất trong bản đồ rộng chưa tới 40 m, xa hơn thì khỏi đọc file model.
            if (!ledges.Touches(new Aabb(at.Origin - new Vector3(20, 0, 20), new Vector3(40, 1, 40)))) continue;
            if (TryLoadDoodadGlbMeshes(d.Id) is not { } parts) continue;
            foreach (var (mesh, local) in parts) ledges.AddMesh(mesh, at * local);
        }
        ledges.Finish();
        Ledges = ledges;
        GD.Print($"[VLKT] Leap ledges: {ledges.CellCount} cells in {Time.GetTicksMsec() - started} ms");
    }
}
