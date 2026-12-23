using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>Một ô dịch chuyển bước-vào của map gốc (cổng thành...): hình chữ nhật nguồn và điểm đến, đơn vị mét Godot.</summary>
public sealed record MapPortal(string Id, double SrcX, double SrcZ, double HalfW, double HalfD, double DstX, double DstZ)
{
    public bool Contains(double x, double z) => Math.Abs(x - SrcX) <= HalfW && Math.Abs(z - SrcZ) <= HalfD;
}

/// <summary>
/// Cổng dịch chuyển bước-vào của map gốc (JASS sv3h8: Vvb(rect, ...) -> z1I(anh hùng, rect đích)).
/// Tường thành là khối chặn đường, nên đi qua cổng thành = bước vào ô cổng rồi được chuyển sang phía bên kia.
/// Dữ liệu: data/raw/map-portals.json (tools/extract/src/extract-map-portals.mjs).
/// </summary>
public sealed class MapPortals
{
    public IReadOnlyList<MapPortal> All { get; }

    /// <summary>Đầu ra của mọi cổng, kể cả cổng đã thay bằng đường đi bộ.</summary>
    public IReadOnlyList<(double X, double Z)> Exits { get; }

    public MapPortals(IReadOnlyList<MapPortal> portals, IReadOnlyList<(double X, double Z)>? exits = null)
    {
        All = portals;
        Exits = exits ?? portals.Select(p => (p.DstX, p.DstZ)).ToList();
    }

    /// <summary>Đưa cổng sang vị trí mới; bỏ các cổng đã thay bằng đường đi bộ.</summary>
    public static MapPortals ForLayout(IEnumerable<MapPortal> portals, WorldLayout? layout)
    {
        if (layout == null) return new MapPortals(portals.ToList());
        var moved = portals.Select(p =>
        {
            var (sx, sz) = layout.Forward(p.SrcX, p.SrcZ);
            var (dx, dz) = layout.Forward(p.DstX, p.DstZ);
            return p with { SrcX = sx, SrcZ = sz, DstX = dx, DstZ = dz };
        }).ToList();
        return new MapPortals(moved.Where(p => !layout.RemovedPortals.Contains(p.Id)).ToList(), moved.Select(p => (p.DstX, p.DstZ)).ToList());
    }

    public static MapPortals LoadFromRaw(string rawDir)
    {
        return ForLayout(LoadRawPoints(rawDir), WorldLayout.Active);
    }

    /// <summary>Danh sách cổng theo toạ độ map gốc, chưa đổi theo bố cục.</summary>
    public static List<MapPortal> LoadRawPoints(string rawDir)
    {
        string file = Path.Combine(rawDir, "map-portals.json");
        if (!File.Exists(file)) return new List<MapPortal>();
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<List<MapPortal>>(File.ReadAllText(file), opts) ?? new List<MapPortal>();
    }

    /// <summary>Ô cổng đang chứa điểm (x, z), hoặc null.</summary>
    public MapPortal? FindAt(double x, double z)
    {
        foreach (var p in All)
            if (p.Contains(x, z)) return p;
        return null;
    }

    /// <summary>
    /// Như sự kiện "unit vào vùng" của WC3: chỉ kích hoạt khi bước từ ngoài vào ô cổng, không kích hoạt lại khi
    /// vẫn đứng trong ô (tránh dịch chuyển qua lại liên tục). <paramref name="insidePortalId"/> là ô đứng ở tick trước.
    /// </summary>
    public MapPortal? FindEntered(double x, double z, string? insidePortalId)
    {
        var p = FindAt(x, z);
        return p != null && p.Id != insidePortalId ? p : null;
    }
}
