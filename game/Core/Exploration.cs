using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>Một điểm khám phá. Vị trí đã đổi sang bố cục đang dùng.</summary>
public sealed record DiscoverySpot(string Id, string RegionId, string Kind, string Name, double X, double Z, HermitTrial? Trial)
{
    public const string Vista = "vong_canh", Chest = "ruong", Cave = "hang", Hermit = "cao_nhan";
}

/// <summary>Thử thách của cao nhân: có <see cref="Answers"/> là câu đố, có <see cref="Goal"/> là chạy tới đích trong <see cref="Seconds"/> giây.</summary>
public sealed record HermitTrial(string Text, IReadOnlyList<string> Answers, int Correct, (double X, double Z)? Goal, double Seconds, string ModelPath)
{
    public bool IsRiddle => Answers.Count > 0;
}

public sealed record DiscoveryRegion(string Id, string Name, IReadOnlyList<DiscoverySpot> Spots);

/// <summary>Cặp điểm đạp: đứng ở đầu này, dùng Khinh Công hướng sang đầu kia thì bay tới đó.</summary>
public sealed record LeapSpot(string Id, string RegionId, double Ax, double Az, double Bx, double Bz)
{
    public double Meters => double.Hypot(Bx - Ax, Bz - Az);
}

/// <summary>Phần khám phá của một nhân vật. Bản lưu cũ không có thì coi như chưa tìm thấy gì.</summary>
public sealed class ExplorationState
{
    public List<string> Found { get; set; } = new();
    public List<string> Visited { get; set; } = new();
    /// <summary>Trang mật tịch đang giữ.</summary>
    public int Pages { get; set; }
    /// <summary>Giây Unix từ lúc nào được độ thiên kiếp lại sau khi thất bại.</summary>
    public long TribulationReadyAt { get; set; }
}

/// <summary>
/// Điểm đạp và điểm khám phá của nội dung "Mở rộng" (tự thiết kế, không có trong map gốc), nạp từ mo-rong/kham-pha.json.
/// </summary>
public sealed class ExplorationMap
{
    public IReadOnlyList<DiscoveryRegion> Regions { get; }
    public IReadOnlyList<LeapSpot> Leaps { get; }
    public IReadOnlyList<SpiritVein> Veins { get; }
    private readonly Dictionary<string, DiscoverySpot> _spots;

    public ExplorationMap(IReadOnlyList<DiscoveryRegion> regions, IReadOnlyList<LeapSpot> leaps, IReadOnlyList<SpiritVein> veins)
    {
        Veins = veins;
        Regions = regions;
        Leaps = leaps;
        _spots = regions.SelectMany(r => r.Spots).ToDictionary(s => s.Id);
    }

    public DiscoverySpot? Spot(string id) => _spots.GetValueOrDefault(id);
    public IEnumerable<DiscoverySpot> Spots => _spots.Values;
    public DiscoveryRegion? Region(string id) => Regions.FirstOrDefault(r => r.Id == id);

    public static string FileIn(string contentDir) => Path.Combine(contentDir, "mo-rong", "kham-pha.json");

    public static ExplorationMap Load(string contentDir, WorldLayout layout)
    {
        var file = JsonSerializer.Deserialize<FileDto>(File.ReadAllText(FileIn(contentDir)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("kham-pha.json rỗng");
        var regions = file.Regions.Select(r => new DiscoveryRegion(r.Id, r.Name, r.Spots.Select(s => Spot(r.Id, s, layout)).ToList())).ToList();
        var leaps = file.Leaps.Select(l =>
        {
            var (ax, az) = layout.Forward(l.A.X, l.A.Z);
            var (bx, bz) = layout.Forward(l.B.X, l.B.Z);
            return new LeapSpot(l.Id, l.Region, ax, az, bx, bz);
        }).ToList();
        var veins = file.Veins.Select(v =>
        {
            var (x, z) = layout.Forward(v.X, v.Z);
            return new SpiritVein(v.Id, v.Region, v.Name, x, z);
        }).ToList();
        return new ExplorationMap(regions, leaps, veins);
    }

    private static DiscoverySpot Spot(string region, SpotDto s, WorldLayout layout)
    {
        var (x, z) = layout.Forward(s.X, s.Z);
        (double, double)? goal = s.Goal is { } g ? layout.Forward(g.X, g.Z) : null;
        var trial = s.Kind == DiscoverySpot.Hermit
            ? new HermitTrial(s.Text ?? "", s.Answers ?? new(), s.Correct, goal, s.Seconds, s.Model ?? "")
            : null;
        return new DiscoverySpot(s.Id, region, s.Kind, s.Name, x, z, trial);
    }

    /// <summary>
    /// Đầu bên kia của điểm đạp nếu người ở (x, z) đang đứng ở một đầu và nhắm về phía đầu kia; null nếu không.
    /// </summary>
    public (double X, double Z)? Landing(double x, double z, double aimX, double aimZ)
    {
        (double, double)? best = null;
        double bestScore = double.MaxValue;
        foreach (var l in Leaps)
        {
            Try(l.Ax, l.Az, l.Bx, l.Bz);
            Try(l.Bx, l.Bz, l.Ax, l.Az);
        }
        return best;

        void Try(double fromX, double fromZ, double toX, double toZ)
        {
            double off = double.Hypot(fromX - x, fromZ - z);
            if (off > ExplorationRules.LeapReach) return;
            double dx = toX - x, dz = toZ - z, ax = aimX - x, az = aimZ - z;
            double cos = (dx * ax + dz * az) / Math.Max(1e-9, double.Hypot(dx, dz) * double.Hypot(ax, az));
            if (cos < ExplorationRules.LeapAimCos) return;
            double score = off - cos * ExplorationRules.LeapReach;
            if (score < bestScore) { bestScore = score; best = (toX, toZ); }
        }
    }

    private sealed class FileDto { public List<RegionDto> Regions { get; set; } = new(); public List<LeapDto> Leaps { get; set; } = new(); public List<VeinDto> Veins { get; set; } = new(); }
    private sealed class RegionDto { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public List<SpotDto> Spots { get; set; } = new(); }
    private sealed class LeapDto { public string Id { get; set; } = ""; public string Region { get; set; } = ""; public PointDto A { get; set; } = new(); public PointDto B { get; set; } = new(); }
    private sealed class VeinDto : PointDto { public string Id { get; set; } = ""; public string Region { get; set; } = ""; public string Name { get; set; } = ""; }
    private class PointDto { public double X { get; set; } public double Z { get; set; } }
    private sealed class SpotDto : PointDto
    {
        public string Id { get; set; } = "";
        public string Kind { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Text { get; set; }
        public string? Model { get; set; }
        public List<string>? Answers { get; set; }
        public int Correct { get; set; }
        public PointDto? Goal { get; set; }
        public double Seconds { get; set; }
    }
}

/// <summary>Luật khám phá của nội dung "Mở rộng". Mọi con số ở đây tự thiết kế.</summary>
public static class ExplorationRules
{
    /// <summary>Đứng cách điểm đạp chừng này thì bay được.</summary>
    public const double LeapReach = 2.5;
    /// <summary>Hướng nhắm lệch hướng sang bờ bên kia tối đa 60 độ.</summary>
    public const double LeapAimCos = .5;
    /// <summary>Cùng tốc độ và độ cao thấp nhất với Khinh Công của map gốc (24 m/giây, đỉnh 5 m).</summary>
    public const double LeapSpeed = 24, LeapMinPeak = 5, LeapPeakPerMeter = .25;

    /// <summary>Phải đứng sát mới mở được, để không với tay qua khe thay cho khinh công.</summary>
    public const double UseMeters = 3;
    public const double ChannelSeconds = 2;
    /// <summary>Tầm hiện của rương / hang và của vọng cảnh / cao nhân.</summary>
    public const double HiddenSightMeters = 25, OpenSightMeters = 40;

    /// <summary>Rương ẩn: bằng 1 vàng, cỡ thưởng của một nhiệm vụ đầu game.</summary>
    public const int ChestSilver = 1000, ChestMaterials = 3;
    /// <summary>Danh vọng của cao nhân, giữa mức 100 của nhiệm vụ cốt truyện và 500 của mốc Sư Môn.</summary>
    public const int HermitDanhVong = 300;
    public const double WrongAnswerWaitSeconds = 60, FailedRunWaitSeconds = 30, RunGoalMeters = 3;

    /// <summary>Trang mật tịch cần để đổi một cuốn, theo bậc 1..4. Cả thế giới có 16 trang.</summary>
    private static readonly int[] PageCosts = { 0, 3, 5, 8, 16 };

    public static double LeapPeak(double meters) => Math.Max(LeapMinPeak, meters * LeapPeakPerMeter);
    public static double SightMeters(DiscoverySpot s) => s.Kind is DiscoverySpot.Chest or DiscoverySpot.Cave ? HiddenSightMeters : OpenSightMeters;
    /// <summary>Khoảnh rộng hơn chừng này ô là đất liền chứ không phải mỏm đá.</summary>
    public const int MaxPocketCells = 5000;

    /// <summary>Các ô đi được chỉ tới được bằng điểm đạp: vùng liền nhau quanh mỗi đầu đáp mà không nối với đất liền.</summary>
    public static HashSet<(int cx, int cy)> LeapPockets(PathingMap map, ExplorationMap exploration)
    {
        var pockets = new HashSet<(int, int)>();
        foreach (var (x, z) in exploration.Leaps.SelectMany(l => new[] { (l.Ax, l.Az), (l.Bx, l.Bz) }))
        {
            var start = map.WorldToCell(x, z);
            if (pockets.Contains(start)) continue;
            var seen = new HashSet<(int, int)> { start };
            var queue = new Queue<(int cx, int cy)>(seen);
            while (queue.Count > 0 && seen.Count <= MaxPocketCells)
            {
                var (cx, cy) = queue.Dequeue();
                foreach (var next in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) })
                    if (map.IsCellWalkable(next.Item1, next.Item2) && seen.Add(next)) queue.Enqueue(next);
            }
            if (seen.Count <= MaxPocketCells) pockets.UnionWith(seen);
        }
        return pockets;
    }

    public static int PageCost(int tome) => PageCosts[JianghuTomeRules.Tier(tome)];

    public static bool Found(ProgressionState p, string spotId) => p.Exploration.Found.Contains(spotId);
    public static int FoundIn(ProgressionState p, DiscoveryRegion r) => r.Spots.Count(s => Found(p, s.Id));
    public static bool VistaOpen(ProgressionState p, DiscoveryRegion r) => r.Spots.Any(s => s.Kind == DiscoverySpot.Vista && Found(p, s.Id));

    /// <summary>Vùng (vị trí đang dùng) chứa điểm này; null nếu đứng trên đường nối.</summary>
    public static string? RegionAt(WorldLayout layout, double x, double z)
    {
        double tx = (x + WorldLayout.HalfExtent) / WorldLayout.TileMeters, ty = (WorldLayout.HalfExtent - z) / WorldLayout.TileMeters;
        return layout.Blocks.FirstOrDefault(b => b.ContainsDst(tx, ty))?.Id;
    }

    /// <returns>true nếu đây là lần đầu nhân vật tới vùng này.</returns>
    public static bool Visit(ProgressionState p, string regionId)
    {
        if (p.Exploration.Visited.Contains(regionId)) return false;
        p.Exploration.Visited.Add(regionId);
        return true;
    }

    /// <summary>Ghi nhận điểm khám phá và phát thưởng; mỗi nhân vật chỉ nhận một lần.</summary>
    public static bool Claim(RepeatableQuestEnv env, DiscoverySpot spot, Func<string, int, string> materialName, out string message)
    {
        var p = env.Prog;
        if (Found(p, spot.Id)) { message = "Bạn đã khám phá nơi này rồi."; return false; }
        switch (spot.Kind)
        {
            case DiscoverySpot.Vista:
                message = "Từ đây nhìn rõ cả vùng, bản đồ đã hiện những nơi còn chưa tìm thấy.";
                break;
            case DiscoverySpot.Chest:
                var skill = GatherNodes.Skills[env.Rng.Next(GatherNodes.Skills.Length)];
                int tier = GatherNodes.Level(p, skill.Key);
                string key = $"{skill.Key}:{tier}";
                int have = p.CraftResources.GetValueOrDefault(key);
                if (have > int.MaxValue - ChestMaterials) { message = "Kho nguyên liệu đã đầy."; return false; }
                p.CraftResources[key] = have + ChestMaterials;
                env.GiveBac(ChestSilver);
                message = $"Nhận {ChestSilver} bạc và {ChestMaterials} {materialName(skill.Key, tier)}.";
                break;
            case DiscoverySpot.Cave:
                p.Exploration.Pages++;
                message = $"Nhặt được 1 trang mật tịch, đang có {p.Exploration.Pages} trang. Đổi ở mục Khám phá của bản đồ (M).";
                break;
            default:
                env.GiveDanhVong(HermitDanhVong);
                message = $"{spot.Name} gật đầu hài lòng. Nhận {HermitDanhVong} danh vọng.";
                break;
        }
        p.Exploration.Found.Add(spot.Id);
        return true;
    }

    /// <summary>Đổi trang lấy một trong 20 mật tịch giang hồ có sẵn, chỉ với cuốn chưa có.</summary>
    public static bool Exchange(ProgressionState p, int tome, out string message)
    {
        if (tome is < 1 or > JianghuTomeRules.Count) { message = "Không có mật tịch này."; return false; }
        if (JianghuTomeRules.Owns(p, tome)) { message = "Bạn đã có mật tịch này."; return false; }
        int cost = PageCost(tome);
        if (p.Exploration.Pages < cost) { message = $"Cần {cost} trang, bạn có {p.Exploration.Pages}."; return false; }
        p.Exploration.Pages -= cost;
        JianghuTomeRules.Learn(p, tome, out message);
        return true;
    }
}
