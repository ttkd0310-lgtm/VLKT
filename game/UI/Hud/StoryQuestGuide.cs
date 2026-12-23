using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using VLKT.Core;
using VLKT.Net;
using VLKT.World;

namespace VLKT.UI;

/// <summary>
/// Chỉ đường cho nhiệm vụ cốt truyện: tên NPC / quái / vật phẩm, số vật phẩm đang có, vị trí trên bản đồ (từ world-spawns.json,
/// boss nhiệm vụ triệu hồi, boss thế giới theo lịch, trigger vùng) và hướng / khoảng cách từ nhân vật.
/// </summary>
public sealed class StoryQuestGuide
{
    private readonly ContentDatabase _content;
    private readonly Dictionary<string, List<Vector2>> _pos = new();
    private readonly Dictionary<string, string> _names = new();
    private readonly Dictionary<int, MapItemLink> _links;
    private readonly Dictionary<int, List<string>> _droppedBy = new();
    private readonly Dictionary<string, string> _bossPlace = new();
    private static readonly Regex PlaceRe = new(@"xuất hiện tại (.+?)\s*!?\s*$");

    public StoryQuestGuide(ContentDatabase content, WorldSpawnsFile? spawns)
    {
        _content = content;
        void Add(string id, double jx, double jy, string? name)
        {
            if (!_pos.TryGetValue(id, out var l)) _pos[id] = l = new();
            l.Add(SeamlessWorldSwitch.Map((float)(jx / 64.0), (float)(-jy / 64.0)));
            if (!string.IsNullOrWhiteSpace(name)) _names.TryAdd(id, name!);
        }
        if (spawns != null)
            foreach (var s in spawns.Npcs.Concat(spawns.WorldBosses).Concat(spawns.WorldCreeps)) Add(s.UnitId, s.X, s.Y, s.Name);
        if (content.Story != null)
        {
            foreach (var sp in content.Story.Spawns.Values) Add(sp.Unit, sp.X, sp.Y, null);
            foreach (var r in content.Story.Regions)
            {
                var (x, z) = r.CenterWorld;
                _pos["region:" + r.Fn] = new() { new Vector2((float)x, (float)z) };
            }
        }
        var wb = content.WorldBosses;
        foreach (var h in wb.HoangKim)
        {
            foreach (var p in h.Spawns) Add(h.UnitId, p.X, p.Y, h.Name);
            if (PlaceRe.Match(h.Announce) is { Success: true } m) _bossPlace.TryAdd(h.UnitId, m.Groups[1].Value);
        }
        foreach (var o in wb.Once)
        {
            Add(o.UnitId, o.Spawn.X, o.Spawn.Y, o.Name);
            if (PlaceRe.Match(o.Announce) is { Success: true } m) _bossPlace.TryAdd(o.UnitId, m.Groups[1].Value);
        }
        foreach (var f in wb.FollowUps)
        {
            Add(f.UnitId, f.Spawn.X, f.Spawn.Y, f.Name);
            if (PlaceRe.Match(f.Announce) is { Success: true } m) _bossPlace.TryAdd(f.UnitId, m.Groups[1].Value);
        }
        _links = (content.Sandbox?.Links ?? Array.Empty<MapItemLink>()).GroupBy(l => l.ItemId).ToDictionary(g => g.Key, g => g.First());
        foreach (var (unit, item) in StealData.ItemByUnit)
        {
            if (!_droppedBy.TryGetValue(item, out var l)) _droppedBy[item] = l = new();
            l.Add(unit);
        }
    }

    public string UnitName(string id) =>
        _names.TryGetValue(id, out var n) ? n
        : _content.Sandbox?.Units.TryGetValue(id, out var u) == true && !string.IsNullOrWhiteSpace(u.Name) ? u.Name
        : _content.Mobs.Values.FirstOrDefault(m => m.RawUnitId == id)?.Name ?? id;

    public StoryObjectiveContext Context(PlayerSession s) => new()
    {
        UnitName = UnitName,
        ItemName = i => _links.TryGetValue(i, out var l) ? (l.RuntimeId != null && _content.Items.TryGetValue(l.RuntimeId, out var d) ? d.Name : l.Name) : $"vật phẩm {i}",
        ItemCount = i => _links.TryGetValue(i, out var l) && l.RuntimeId != null ? s.Inventory.CountOf(l.RuntimeId) : 0,
        ScheduledBossPlace = id => _bossPlace.GetValueOrDefault(id),
        CreepsDropping = i => _droppedBy.TryGetValue(i, out var l) ? l : Array.Empty<string>(),
    };

    /// <summary>Vị trí gần nhân vật nhất của mục tiêu (mã unit hoặc "region:...").</summary>
    public Vector2? Nearest(string target, Vector2 from)
    {
        if (!_pos.TryGetValue(target, out var l) || l.Count == 0) return null;
        return l.MinBy(p => p.DistanceSquaredTo(from));
    }

    private static readonly string[] Dirs = { "Đông", "Đông Nam", "Nam", "Tây Nam", "Tây", "Tây Bắc", "Bắc", "Đông Bắc" };

    /// <summary>"~120m hướng Đông Bắc" (bản đồ Godot: +X = Đông, +Z = Nam).</summary>
    public static string Bearing(Vector2 from, Vector2 to)
    {
        var d = to - from;
        float dist = d.Length();
        if (dist < 6) return "ngay gần đây";
        int oct = (int)Mathf.PosMod(Mathf.Round(Mathf.Atan2(d.Y, d.X) / (Mathf.Pi / 4)), 8);
        return $"~{Mathf.Round(dist)}m hướng {Dirs[oct]}";
    }

    /// <summary>Chuỗi cốt truyện đang làm (bước 1..max-1) kèm các dòng mục tiêu.</summary>
    public List<(int Chain, string Title, List<StoryObjectiveLine> Lines)> Active(PlayerSession s)
    {
        var res = new List<(int, string, List<StoryObjectiveLine>)>();
        if (_content.Story is not { } cat) return res;
        var ctx = Context(s);
        foreach (var (id, def) in cat.Chains.OrderBy(k => k.Key))
        {
            if (id == 15) continue;
            int step = StoryQuestRules.GetStep(s.Progression, id);
            if (step <= 0 || step >= def.Steps) continue;
            res.Add((id, def.Name, StoryObjectives.Describe(cat, id, s.Progression, s.Entity.Level, s.Entity.ChuyenSinh, ctx)));
        }
        return res;
    }

    /// <summary>Vị trí mục tiêu chính (dòng đầu chưa xong có đích) của mọi chuỗi đang làm: cho minimap.</summary>
    public List<Vector2> TargetPoints(PlayerSession s, Vector2 from)
    {
        var pts = new List<Vector2>();
        foreach (var (_, _, lines) in Active(s))
        {
            var line = lines.FirstOrDefault(l => !l.Done && !l.Blocked && l.Target != null);
            if (line != null && Nearest(line.Target!, from) is { } p) pts.Add(p);
        }
        return pts;
    }
}
