using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một phương án đi: xuống xe ở <paramref name="Stop"/> (null = chạy bộ từ chỗ đứng) rồi chạy tới <paramref name="Goal"/>.</summary>
public readonly record struct SuMonRoute((double X, double Z)? Stop, (double X, double Z) Goal, double Walk);

/// <summary>Đưa người chơi tới bãi quái Sư Môn hoặc về Chưởng Môn bằng Xa Phu miễn phí.</summary>
public static class SuMonTravel
{
    public const double CastSeconds = 3;
    /// <summary>Chỉ lên xe khi rút ngắn được ít nhất chừng này mét chạy bộ.</summary>
    public const double MinSaving = 25;
    /// <summary>Dừng trước đàn quái chừng này mét.</summary>
    public const double StopShort = 6;

    // Thứ tự khớp chỉ số 1..10 của XaPhuTeleport.
    private static readonly (string Sect, string Master)[] Masters =
    {
        ("thieu_lam", "n02L"), ("duong_gia", "n02O"), ("nga_my", "n05F"), ("vo_dang", "n02V"), ("duong_mon", "n05H"),
        ("cai_bang", "n02N"), ("ngu_doc", "n04C"), ("con_lon", "n0AC"), ("thuy_yen", "n0D9"), ("minh_giao", "n0EO"),
    };

    public static string? MasterOf(string sectId) => Masters.FirstOrDefault(m => m.Sect == sectId).Master;

    /// <summary>Chỉ số Xa Phu (1..10) của môn phái, null nếu chưa nhập phái.</summary>
    public static int? CoachIndexOf(string sectId) => Array.FindIndex(Masters, m => m.Sect == sectId) is >= 0 and var i ? i + 1 : null;

    public static IEnumerable<(double X, double Z)> CoachStops =>
        Enumerable.Range(1, 13).SelectMany(f => XaPhuTeleport.ForJassIndex(f)!.Points);

    /// <summary>Điểm Xa Phu cộng đầu ra của các cổng dịch chuyển: nhiều bãi quái bị tường bao, chỉ vào được qua cổng.</summary>
    public static List<(double X, double Z)> StopsWith(MapPortals portals) =>
        CoachStops.Concat(portals.All.Select(p => (p.DstX, p.DstZ))).ToList();

    /// <summary>Các phương án theo quãng chạy bộ (đường chim bay) tăng dần; phương án đi bộ được ưu tiên khi lên xe không lợi hơn rõ rệt.</summary>
    public static List<SuMonRoute> Routes((double X, double Z) from, IReadOnlyCollection<(double X, double Z)> targets,
        IEnumerable<(double X, double Z)> stops)
    {
        static double D((double X, double Z) a, (double X, double Z) b) => double.Hypot(a.X - b.X, a.Z - b.Z);
        var res = new List<SuMonRoute>();
        if (targets.Count == 0) return res;
        var near = targets.MinBy(t => D(from, t));
        res.Add(new(null, near, D(from, near)));
        foreach (var stop in stops)
        {
            // Vài con gần nhất: con gần nhất theo đường chim bay có thể ở sau tường.
            foreach (var goal in targets.OrderBy(t => D(stop, t)).Take(3))
                res.Add(new(stop, goal, D(stop, goal)));
        }
        return res.OrderBy(r => r.Stop == null ? r.Walk - MinSaving : r.Walk).ToList();
    }

    /// <summary>Số phương án thử tìm đường trước khi bỏ cuộc.</summary>
    public const int MaxTries = 30;
    /// <summary>Ngân sách A* mỗi lần thử; vài bãi nằm sau đường vòng dài nên thử lại với ngân sách lớn khi mọi phương án đều hụt.</summary>
    public const int PathNodes = 12000, DeepPathNodes = 60000;

    /// <summary>Phương án đầu tiên có đường đi bộ thật, kèm điểm dừng cách mục tiêu <paramref name="stopShort"/> mét.</summary>
    public static (SuMonRoute Route, (double x, double z) RunTo)? Find(PathingMap map, (double X, double Z) from,
        IReadOnlyCollection<(double X, double Z)> targets, IEnumerable<(double X, double Z)> stops, bool mayWalk, double stopShort)
    {
        var routes = Routes(from, targets, stops).Where(r => mayWalk || r.Stop != null).Take(MaxTries).ToList();
        foreach (int nodes in new[] { PathNodes, DeepPathNodes })
            foreach (var r in routes)
            {
                var start = r.Stop ?? from;
                if (TryPath(map, start, r.Goal, out var path, nodes)) return (r, PointBeforeEnd(start, path, stopShort));
            }
        return null;
    }

    /// <summary>Đường đi bộ thật tới đích; false nếu bị tường chặn.</summary>
    public static bool TryPath(PathingMap map, (double X, double Z) from, (double X, double Z) goal, out List<(double x, double z)> path,
        int maxNodes = PathNodes)
    {
        var (sx, sz) = map.SnapToWalkable(from.X, from.Z, 28);
        var (gx, gz) = map.SnapToWalkable(goal.X, goal.Z, 24);
        path = Pathfinder.FindPath(map, sx, sz, gx, gz, maxExpandedNodes: maxNodes);
        return path.Count > 0 && double.Hypot(path[^1].x - gx, path[^1].z - gz) < 1.5;
    }

    /// <summary>Lùi lại <paramref name="meters"/> mét dọc theo đường đi từ điểm cuối.</summary>
    public static (double x, double z) PointBeforeEnd((double x, double z) start, IReadOnlyList<(double x, double z)> path, double meters)
    {
        double left = meters;
        for (int i = path.Count - 1; i >= 0; i--)
        {
            var a = i == 0 ? start : path[i - 1];
            var b = path[i];
            double len = double.Hypot(b.x - a.x, b.z - a.z);
            if (len >= left && len > 0) return (b.x + (a.x - b.x) * left / len, b.z + (a.z - b.z) * left / len);
            left -= len;
        }
        return start;
    }
}
