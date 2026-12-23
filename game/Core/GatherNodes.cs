namespace VLKT.Core;

/// <summary>
/// Điểm thu thập kỹ năng sống (JASS z_p / z_N / sB6bc / z_b, rect zT..Hg, wYy64..kL6kn).
/// Bản gốc: mỗi nghề 10 cấp, mỗi cấp 1 vùng (rect) có 2 vật phẩm "… Thần Bí"; thu thập 3,5 giây,
/// nhận 1–2 (10% ra 3) nguyên liệu cấp đó, độ thành thục +cấp×2×số lượng; vật phẩm bị ẩn tới đợt làm mới sau.
/// Khác bản gốc (theo yêu cầu): điểm thu thập không biến mất sau khi lấy, cứ đứng đó để lấy tiếp.
/// </summary>
public static class GatherNodes
{
    public const double ChannelSeconds = 3.5, MinChannelSeconds = .5;

    /// <summary>z_N: 3,5 giây trừ phần giảm theo Lịch Duyệt và Cuốc Thần Nông, tối thiểu 0,5 giây.</summary>
    public static double Seconds(ProgressionState p) =>
        Math.Max(MinChannelSeconds, ChannelSeconds - LichDuyetRules.GatherCut(LichDuyetRules.Level(p))
            - (p.KyTran.CuocThanNong ? KyTranCacRules.CuocCut : 0));

    /// <summary>Động tác khi thu thập: clip <see cref="Skill.WorkClip"/> phát lặp suốt thời gian thu thập.</summary>
    public static string WorkAnimState(Skill skill) => SkillCastSpec.RepeatClipState(skill.WorkClip, 1);
    public static bool IsWorkAnimState(string animState) => Skills.Any(s => WorkAnimState(s) == animState);
    /// <summary>Nhãn thanh tiến độ thu thập.</summary>
    public static string WorkLabel(Skill skill) => $"Đang {skill.Verb}";

    public sealed record Skill(string Key, string NodeItemId, string NodeName, string ProfessionName, string Verb, string ModelPath, string WorkClip);

    /// <summary>
    /// Thứ tự 1..5 như m3[] trong JASS: đào khoáng, đốn gỗ, kéo tơ, thuộc da, hái thuốc.
    /// WorkClip (không có trong JASS, chọn cho dễ nhìn): khoáng/gỗ vung đòn như cuốc, đốn; tơ/da/thuốc dùng clip gồng tay.
    /// Model thiếu clip đó thì client dùng đòn đánh.
    /// </summary>
    public static readonly Skill[] Skills =
    {
        new("Eitn", "I01W", "Khoáng Thạch Thần Bí", "Khai Khoáng", "đào khoáng", "war3mapImported/Unit_khoangthach.glb", "Attack"),
        new("KW7k", "I01X", "Gỗ Thần Bí", "Chặt Gỗ", "đốn gỗ", "war3mapImported/Unit_go.glb", "Attack"),
        new("Hz6S", "I01Y", "Tơ Thần Bí", "Tơ Lụa", "kéo tơ", "war3mapImported/Unit_tolua.glb", "Spell Channel"),
        new("D2NK", "I01Z", "Thuộc Da Thần Bí", "Thuộc Da", "thuộc da", "war3mapImported/Unit_thuocda.glb", "Spell Channel"),
        // Bản gốc dùng Shimmerweed.mdl của WC3 (I07B), chuyển bằng tools/extract/src/extract-item-models.mjs.
        new("KjFc", "I07B", "Thảo Dược Thần Bí", "Hái Thuốc", "hái thuốc", "Objects/InventoryItems/Shimmerweed/Shimmerweed.glb", "Spell Channel"),
    };

    public sealed record Region(int SkillIndex, int Tier, double MinX, double MinY, double MaxX, double MaxY)
    {
        public Skill Skill => Skills[SkillIndex];
        /// <summary>Tâm vùng theo toạ độ Godot (x = X/64, z = −Y/64).</summary>
        public (double X, double Z) Center => WorldLayout.Map((MinX + MaxX) / 128, -(MinY + MaxY) / 128);
    }

    public sealed record Node(string Id, Region Region, double X, double Z);

    // Rect gốc theo thứ tự cấp 1..10 cho từng nghề.
    public static readonly Region[] Regions = Build(new[]
    {
        new double[,] { {-24480,-29248,-23488,-28384}, {25792,-25376,27264,-24224}, {-15584,-15744,-14528,-14400}, {-7136,28224,-6112,29088}, {-29056,-9920,-27936,-8960},
                        {-28064,-16064,-27200,-14912}, {736,-28096,2304,-26464}, {-27520,-1312,-26368,800}, {20192,-960,21280,352}, {-17472,-10208,-16000,-8544} },
        new double[,] { {-14016,-24320,-13504,-23808}, {18560,-28448,19872,-27328}, {17472,-17408,18688,-16416}, {-29248,-20032,-28032,-19104}, {1536,-14688,2560,-13504},
                        {27552,-6848,28800,-5696}, {-4960,-25312,-3456,-24352}, {-288,-7456,1344,-5152}, {-16096,-2144,-14592,-960}, {-9728,-3584,-7776,-2464} },
        new double[,] { {-20352,-29504,-19616,-28640}, {28448,-29248,29664,-28288}, {14976,-19040,16096,-17824}, {-29280,-29728,-28672,-28928}, {-23712,-6208,-22432,-5600},
                        {2112,-21344,2880,-20448}, {-10368,-29312,-9472,-28064}, {26848,-1312,28096,-608}, {-6144,-10432,-4832,-9024}, {-20800,-5824,-18944,-5120} },
        new double[,] { {-16256,-23520,-15424,-22624}, {15616,-26944,16768,-25600}, {-16512,-19840,-15136,-18848}, {13760,-16896,14976,-15680}, {3808,-12096,4992,-10720},
                        {-15072,-27232,-14112,-26304}, {-20224,-16960,-19200,-16096}, {8896,-8480,10720,-7296}, {11872,2496,12736,3104}, {-7936,-1280,-7040,-192} },
        new double[,] { {-26784,-24320,-26016,-23712}, {-28640,-27456,-27808,-26816}, {26400,-10272,28416,-8448}, {-17280,-27808,-16416,-26848}, {5408,-18336,6176,-16672},
                        {3328,-7616,6112,-6912}, {-8256,-16000,-6688,-14944}, {14944,224,16160,1536}, {-17152,-160,-16384,512}, {26144,4480,27552,5376} },
    });

    private static Region[] Build(double[][,] rects)
    {
        var list = new List<Region>();
        for (int s = 0; s < rects.Length; s++)
            for (int t = 0; t < 10; t++)
                list.Add(new Region(s, t + 1, rects[s][t, 0], rects[s][t, 1], rects[s][t, 2], rects[s][t, 3]));
        return list.ToArray();
    }

    public static Skill? SkillForItem(string itemId) => Skills.FirstOrDefault(s => s.NodeItemId == itemId);
    public static int SkillIndex(string key) => Array.FindIndex(Skills, s => s.Key == key);

    /// <summary>Hai điểm mỗi vùng như bản gốc, đặt cố định (không đổi chỗ) và chỉ chọn chỗ đi tới được.</summary>
    public static IEnumerable<Node> Layout(Func<double, double, bool>? walkable = null)
    {
        foreach (var r in Regions)
        {
            var rng = new Random(r.SkillIndex * 100 + r.Tier);
            for (int i = 0; i < 2; i++)
            {
                double x = 0, z = 0;
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    double fx = attempt == 0 ? (i == 0 ? 0.35 : 0.65) : 0.1 + 0.8 * rng.NextDouble();
                    double fy = attempt == 0 ? (i == 0 ? 0.35 : 0.65) : 0.1 + 0.8 * rng.NextDouble();
                    x = (r.MinX + (r.MaxX - r.MinX) * fx) / 64;
                    z = -(r.MinY + (r.MaxY - r.MinY) * fy) / 64;
                    (x, z) = WorldLayout.Map(x, z);
                    if (walkable == null || walkable(x, z)) break;
                }
                yield return new Node($"gather_{r.Skill.Key}_{r.Tier}_{i}", r, x, z);
            }
        }
    }

    public static int Level(ProgressionState p, string skill) => Math.Clamp(p.GatherLevels.GetValueOrDefault(skill, 1), 1, 10);
    public static int Experience(ProgressionState p, string skill) => p.GatherExperience.GetValueOrDefault(skill);
    /// <summary>me[1..9]: độ thành thục cần để lên cấp kế; cấp 10 là tối đa.</summary>
    public static int Threshold(int level) => level is >= 1 and < 10 ? ResourceChests.Thresholds[level] : 0;

    public static bool CanGather(ProgressionState p, Region region, out string message)
    {
        if (Level(p, region.Skill.Key) >= region.Tier) { message = ""; return true; }
        message = $"Cấp độ kỹ năng {region.Skill.Verb} không đủ để thu thập nguyên liệu này!";
        return false;
    }

    /// <summary>z_b: 1–2 nguyên liệu, 10% ra 3; rồi bonusPct % thêm 1 (Thần Nông Đơn, Cuốc Thần Nông).</summary>
    public static int RollQuantity(Random rng, int bonusPct = 0)
    {
        int qty = rng.NextDouble() * 100 < 10 ? 3 : rng.Next(1, 3);
        return bonusPct > 0 && rng.NextDouble() * 100 < bonusPct ? qty + 1 : qty;
    }

    /// <summary>sB6bc: cộng nguyên liệu và độ thành thục, lên cấp khi đạt me[cấp]. <paramref name="extra"/>: phần thêm của nội dung "Mở rộng".</summary>
    public static bool Gather(ProgressionState p, Region region, Random rng, string materialName, out string message, int extra = 0)
    {
        if (!CanGather(p, region, out message)) return false;
        string skill = region.Skill.Key;
        string key = $"{skill}:{region.Tier}";
        int qty = RollQuantity(rng, KyTranCacRules.GatherBonus(p)) + extra;
        int count = p.CraftResources.GetValueOrDefault(key);
        if (count > int.MaxValue - qty)
        {
            message = "Kho nguyên liệu đã đầy.";
            return false;
        }
        p.CraftResources[key] = count + qty;
        int level = Level(p, skill);
        int gain = region.Tier * 2 * qty;
        message = $"Bạn đã thu thập được {qty} {materialName}, độ thành thục kỹ năng sống tăng {gain}";
        if (level < 10)
        {
            long exp = (long)Experience(p, skill) + gain;
            bool up = exp >= Threshold(level);
            p.GatherExperience[skill] = up ? 0 : (int)exp;
            p.GatherLevels[skill] = up ? level + 1 : level;
            if (up) message += $". Độ thành thục đạt giới hạn, {region.Skill.ProfessionName} lên cấp {level + 1}!";
        }
        return true;
    }
}
