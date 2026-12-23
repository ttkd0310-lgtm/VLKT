using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VLKT.Core.Wiki;

/// <summary>Một điểm đứng của NPC / quái trên bản đồ, toạ độ mét Godot (+X đông, +Z nam).</summary>
public readonly record struct WikiSpawn(string UnitId, double X, double Z);

/// <summary>
/// Dữ liệu mà các trang wiki cùng dùng: nội dung game, chỗ đứng của NPC / quái (rỗng nếu máy không có dữ liệu bản đồ)
/// và nhãn phím tắt hiện hành. Mọi tên, toạ độ và tỉ lệ rơi đều qua đây để wiki không in mã nội bộ.
/// </summary>
public sealed partial class WikiContext
{
    private readonly ILookup<string, WikiSpawn> _spawns;
    private readonly Dictionary<int, string?> _runtimeIds;
    private readonly Func<string, string> _key;
    private readonly List<(string Name, double X, double Z)> _places;

    public ContentDatabase Db { get; }
    public IReadOnlyList<(string Label, string Key)> Keys { get; }

    public WikiContext(ContentDatabase db, IEnumerable<WikiSpawn>? spawns = null, Func<string, string>? key = null,
        IReadOnlyList<(string Label, string Key)>? keys = null)
    {
        Db = db;
        Keys = keys ?? Array.Empty<(string, string)>();
        _key = key ?? (_ => "");
        _spawns = (spawns ?? Array.Empty<WikiSpawn>()).ToLookup(s => s.UnitId);
        _runtimeIds = (db.Sandbox?.Links ?? Array.Empty<MapItemLink>()).GroupBy(l => l.ItemId).ToDictionary(g => g.Key, g => g.First().RuntimeId);
        _places = XaPhuAreas.All.Select(a => (a.Name, a.Point.X, a.Point.Z)).ToList();
        for (int f = 1; f <= 13; f++)
            if (XaPhuTeleport.ForJassIndex(f) is { } d)
                _places.AddRange(d.Points.Select(p => (d.Name, p.X, p.Z)));
    }

    /// <summary>" (phím M)", rỗng khi hành động chưa gắn phím.</summary>
    public string Key(string action) => _key(action) is { Length: > 0 } k ? $" (phím {k})" : "";

    public static string N(long v) => UiTextFormatter.Number(v);
    public static string Pct(double fraction) => $"{Math.Round(fraction * 100, 2):0.##}%".Replace('.', ',');
    public static string Num(double v) => $"{Math.Round(v, 2):0.##}".Replace('.', ',');

    /// <summary>"90 giây", "7 phút", "20 phút 30 giây".</summary>
    public static string Time(double seconds)
    {
        int s = (int)Math.Round(seconds);
        if (s < 120) return $"{s} giây";
        return s % 60 == 0 ? $"{s / 60} phút" : $"{s / 60} phút {s % 60} giây";
    }

    public string UnitName(string id)
        => Db.NpcCatalog.NpcsByUnitId.TryGetValue(id, out var n) && n.Name.Length > 0 ? n.Name
        : Db.Sandbox?.Units.TryGetValue(id, out var u) == true && !string.IsNullOrWhiteSpace(u.Name) ? u.Name
        : Db.Mobs.Values.FirstOrDefault(m => m.RawUnitId == id)?.Name ?? "";

    /// <summary>Vật phẩm theo chỉ số map gốc; trang bị không có trong bảng liên kết mang mã "map_equip_N" (như ResolveJassItem của host).</summary>
    public ItemDefinition? Item(int jassIndex)
        => (_runtimeIds.GetValueOrDefault(jassIndex) is { } id ? Db.Items.GetValueOrDefault(id) : null) ?? Db.Items.GetValueOrDefault($"map_equip_{jassIndex}");

    public string ItemName(int jassIndex)
        => Item(jassIndex)?.Name ?? Db.Sandbox?.Links.FirstOrDefault(l => l.ItemId == jassIndex)?.Name ?? "";

    public IEnumerable<WikiSpawn> Spawns(string unitId) => _spawns[unitId];

    /// <summary>Tên nơi gần toạ độ này nhất, kèm hướng và khoảng cách khi không đứng ngay đó. Rỗng khi quá xa mọi nơi đã đặt tên.</summary>
    public string Place(double x, double z)
    {
        var (name, px, pz) = _places.MinBy(p => double.Hypot(p.X - x, p.Z - z));
        double dist = double.Hypot(px - x, pz - z);
        if (dist <= XaPhuAreas.HereRadius) return name;
        if (dist > 160) return "";
        return $"{Direction(x - px, z - pz)} {name}, cách khoảng {Math.Round(dist / 10) * 10:0} m";
    }

    /// <summary>Hướng nhìn từ gốc: +X là đông, +Z là nam.</summary>
    private static string Direction(double dx, double dz)
    {
        string[] dirs = { "phía đông", "phía đông nam", "phía nam", "phía tây nam", "phía tây", "phía tây bắc", "phía bắc", "phía đông bắc" };
        int oct = ((int)Math.Round(Math.Atan2(dz, dx) / (Math.PI / 4)) + 8) % 8;
        return dirs[oct];
    }

    /// <summary>Những nơi một loại quái / NPC đứng, nơi đông nhất trước.</summary>
    public string Where(string unitId, int max = 2) => string.Join("; ", Spawns(unitId)
        .Select(s => Place(s.X, s.Z)).Where(p => p.Length > 0)
        .GroupBy(p => p).OrderByDescending(g => g.Count()).Take(max).Select(g => g.Key));

    private static readonly Regex Announced = new(@"xuất hiện (?:tại|ở) (.+?)\s*!", RegexOptions.CultureInvariant);

    /// <summary>Nơi xuất hiện trong câu thông báo boss ("... xuất hiện tại Linh Bảo Sơn !").</summary>
    public static string AnnouncedPlace(string announce) => Announced.Match(announce) is { Success: true } m ? m.Groups[1].Value : "";
}
