using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

public enum RoadEventKind { Escort, Robbery, SectFight, Stranger }

/// <summary>Kết quả của một lựa chọn khi gặp người lạ. Máu mất tính theo phần trăm máu tối đa và không làm chết.</summary>
public sealed class StrangerOutcome
{
    public string Text { get; set; } = "";
    public int Weight { get; set; } = 1;
    public int Silver { get; set; }
    public int DanhVong { get; set; }
    public int LoseHpPct { get; set; }
    public bool Heal { get; set; }
    /// <summary>Số nguyên liệu kỹ năng sống ở cấp của nhân vật.</summary>
    public int Materials { get; set; }
}

public sealed class StrangerChoice
{
    public string Label { get; set; } = "";
    /// <summary>Bạc phải trả khi chọn.</summary>
    public int Cost { get; set; }
    public List<StrangerOutcome> Outcomes { get; set; } = new();
}

public sealed class StrangerMeeting
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Model { get; set; } = "";
    public string Text { get; set; } = "";
    public List<StrangerChoice> Choices { get; set; } = new();
}

/// <summary>Sự kiện dọc đường của nội dung "Mở rộng" (tự thiết kế): khi nào, ở đâu, gặp gì, thưởng bao nhiêu.</summary>
public static class RoadEventRules
{
    /// <summary>Lần đầu sau khi vào game và khoảng nghỉ giữa hai sự kiện của một người chơi (giây).</summary>
    public const double FirstWait = 30, Gap = 180;
    /// <summary>Quanh một điểm chỉ có một sự kiện; cả thế giới tối đa bằng số này.</summary>
    public const double AreaMeters = 200;
    public const int MaxActive = 3;
    /// <summary>Người chơi phải ở gần đường chừng này; sự kiện hiện cách người chơi trong khoảng này.</summary>
    public const double RoadReach = 20, AheadMin = 24, AheadMax = 70;
    /// <summary>Ai đứng trong tầm này lúc xong việc thì cùng nhận thưởng.</summary>
    public const double ShareMeters = 45;
    /// <summary>Không ai ngó tới thì tự hết.</summary>
    public const double IgnoreSeconds = 120;

    public const int RobberyBandits = 4, FightSide = 3, AmbushBandits = 3;
    public const double CartSpeed = 3, CartTripMin = 90, CartTripMax = 330, CartLostSeconds = 30, CartLostMeters = 60;
    /// <summary>Xe chịu được chừng này đòn của một tên cướp.</summary>
    public const double CartHits = 60;
    public static readonly double[] AmbushAt = { .3, .65 };

    /// <summary>Quái hình người có sẵn trong map gốc, theo cấp gốc: chọn tên mạnh nhất không quá cấp người chơi 4 cấp.</summary>
    private static readonly (string Unit, int Level)[] Bandits =
    {
        ("n00J", 8), ("n00N", 24), ("n00Y", 44), ("n00P", 64), ("n01D", 84), ("n019", 96), ("n017", 104), ("n018", 124), ("n01B", 128),
        ("n01K", 156), ("n01X", 172), ("n01R", 196), ("n01S", 200), ("n0AH", 220), ("n0AL", 236), ("n0BN", 256),
    };
    public static IEnumerable<string> BanditUnits => Bandits.Select(b => b.Unit);

    public static string BanditFor(int playerLevel)
    {
        string unit = Bandits[0].Unit;
        foreach (var b in Bandits) if (b.Level <= playerLevel + 4) unit = b.Unit;
        return unit;
    }

    /// <summary>Bạc thưởng: một nửa mức của Tinh Anh (cấp × 200, ít nhất 500); hộ tống mất công hơn nên bằng Tinh Anh.</summary>
    public static int Silver(RoadEventKind kind, int level) => kind == RoadEventKind.Escort ? Math.Max(1000, level * 200) : Math.Max(500, level * 100);
    public static int DanhVong(RoadEventKind kind) => kind == RoadEventKind.Escort ? 100 : 50;

    /// <summary>Không lặp lại loại vừa gặp.</summary>
    public static RoadEventKind Next(Random rng, RoadEventKind? last)
    {
        var kinds = Enum.GetValues<RoadEventKind>().Where(k => k != last).ToArray();
        return kinds[rng.Next(kinds.Length)];
    }

    /// <summary>
    /// Chỗ trên đường để bày sự kiện: cách người chơi AheadMin..AheadMax mét, ưu tiên phía đang đi tới. Null nếu không ở gần con đường nào.
    /// </summary>
    public static (double X, double Z, double DirX, double DirZ)? Spot(WorldLayout layout, double x, double z, double headX, double headZ)
    {
        double tx = (x + WorldLayout.HalfExtent) / WorldLayout.TileMeters, ty = (WorldLayout.HalfExtent - z) / WorldLayout.TileMeters;
        if (layout.Roads.Min(r => r.Distance(tx, ty)) * WorldLayout.TileMeters > RoadReach) return null;
        (double, double, double, double)? best = null;
        double bestScore = double.MinValue;
        foreach (var r in layout.Roads)
        {
            double len = double.Hypot(r.X2 - r.X1, r.Y2 - r.Y1);
            for (int k = 0, last = (int)Math.Ceiling(len / 2); k <= last; k++)
            {
                double s = Math.Min(len, k * 2);
                double px = (r.X1 + (r.X2 - r.X1) * s / len) * WorldLayout.TileMeters - WorldLayout.HalfExtent;
                double pz = WorldLayout.HalfExtent - (r.Y1 + (r.Y2 - r.Y1) * s / len) * WorldLayout.TileMeters;
                double d = double.Hypot(px - x, pz - z);
                if (d is < AheadMin or > AheadMax) continue;
                double score = ((px - x) * headX + (pz - z) * headZ) / d - Math.Abs(d - 48) / 100;
                if (score > bestScore) { bestScore = score; best = (px, pz, (r.X2 - r.X1) / len, (r.Y1 - r.Y2) / len); }
            }
        }
        return best;
    }

    /// <summary>Đầu đường ở cửa một vùng, để xe tiêu có nơi tới.</summary>
    public static IEnumerable<(string Region, double X, double Z)> Gates(WorldLayout layout)
    {
        foreach (var r in layout.Roads)
            foreach (var (tx, ty) in new[] { (r.X1, r.Y1), (r.X2, r.Y2) })
                if (layout.Blocks.FirstOrDefault(b => WorldLayout.RectDistance(b, tx, ty) < 2) is { } block)
                    yield return (block.Id, tx * WorldLayout.TileMeters - WorldLayout.HalfExtent, WorldLayout.HalfExtent - ty * WorldLayout.TileMeters);
    }

    public static List<StrangerMeeting> LoadStrangers(string contentDir)
    {
        var file = JsonSerializer.Deserialize<StrangerFile>(File.ReadAllText(Path.Combine(contentDir, "mo-rong", "ky-ngo.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        return file?.Meetings ?? new();
    }

    private sealed class StrangerFile { public List<StrangerMeeting> Meetings { get; set; } = new(); }

    public static bool CanAfford(RepeatableQuestEnv env, StrangerChoice c) => c.Cost == 0 || env.Inv.CanAffordSilver(c.Cost);

    /// <summary>Trả tiền, bốc một kết quả theo trọng số rồi áp vào nhân vật.</summary>
    public static StrangerOutcome Resolve(RepeatableQuestEnv env, StrangerChoice choice)
    {
        if (choice.Cost > 0) env.Inv.TrySpendSilver(choice.Cost);
        int roll = env.Rng.Next(choice.Outcomes.Sum(o => o.Weight));
        var outcome = choice.Outcomes.First(o => (roll -= o.Weight) < 0);
        env.GiveBac(outcome.Silver);
        env.GiveDanhVong(outcome.DanhVong);
        var hero = env.Hero;
        double max = hero.GetEffectiveStats().MaxHp;
        if (outcome.Heal) { hero.CurrentHp = max; hero.CurrentMp = hero.GetEffectiveStats().MaxMp; }
        if (outcome.LoseHpPct > 0) hero.CurrentHp = Math.Max(Math.Min(hero.CurrentHp, 1), hero.CurrentHp - max * outcome.LoseHpPct / 100);
        if (outcome.Materials > 0)
        {
            var skill = GatherNodes.Skills[env.Rng.Next(GatherNodes.Skills.Length)];
            string key = $"{skill.Key}:{GatherNodes.Level(env.Prog, skill.Key)}";
            env.Prog.CraftResources[key] = (int)Math.Min(int.MaxValue, (long)env.Prog.CraftResources.GetValueOrDefault(key) + outcome.Materials);
        }
        return outcome;
    }
}
