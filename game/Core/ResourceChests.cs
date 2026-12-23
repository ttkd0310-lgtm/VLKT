namespace VLKT.Core;

// mqds / zX3: each rectangle is 768 by 704 Warcraft units.
public static class ResourceChests
{
    public const int Period = 915, Lifetime = 420;
    private static readonly (string Name,int X,int Y)[] Regions = {
        ("Điểm Thương Sơn",16608,-29120), ("Dã Trư Lâm",28800,-23552),
        ("Vũ Lăng Sơn",16544,-19040), ("Võ Đang",5152,-14016),
        ("Vân Mộng Trạch",26592,-7584), ("Phục Ngưu Sơn",32,-20608),
        ("Núi Thiếu Lâm",-9504,-25856), ("Đại Thảo Nguyên",2784,-28032),
        ("Lương Sơn Bạc",25888,-17024)
    };
    public static IEnumerable<string> RegionNames => Regions.Select(r => r.Name);
    private static readonly string[] Skills = {"Eitn","KW7k","Hz6S","D2NK","KjFc"};
    internal static readonly int[] Thresholds = {0,10,20,40,80,160,320,640,1280,2080};
    private static readonly string[] Supplies = {"Gỗ Quân Dụng","Lúa Mạch Quân Dụng","Thảo Dược Quân Dụng"};

    public static IEnumerable<(string Region,double X,double Z)> Wave(Random rng)
    {
        foreach (var (lo,hi) in new[]{(0,2),(2,4),(4,7),(7,9)})
        {
            var region=Regions[rng.Next(lo,hi)];
            for (int i=0;i<3;i++)
                yield return (region.Name,(region.X+768*rng.NextDouble())/64,-(region.Y+704*rng.NextDouble())/64);
        }
    }

    private static int Level(ProgressionState p,string skill) => Math.Clamp(p.GatherLevels.GetValueOrDefault(skill,1),1,10);
    // z_G picks one profession, even if that profession cannot gain experience.
    public static bool Study(ProgressionState p, Random rng, out string message)
    {
        string skill = Skills[rng.Next(Skills.Length)];
        int level = Level(p, skill);
        if (level is < 6 or >= 10) { message = ""; return false; }
        long xp = (long)p.GatherExperience.GetValueOrDefault(skill) + 40;
        bool up = xp >= Thresholds[level];
        p.GatherExperience[skill] = up ? 0 : (int)xp;
        p.GatherLevels[skill] = level + (up ? 1 : 0);
        message = up ? $"Kỹ năng thu thập tăng lên cấp {level+1}." : "Kinh nghiệm thu thập +40.";
        return true;
    }

    public static double Seconds(ProgressionState p)
    {
        int lowest=Skills.Take(4).Min(skill=>Level(p,skill));
        // Lấy mức giảm lớn hơn giữa kỹ năng sống (xX) và Lịch Duyệt (xC), không cộng dồn.
        double skillCut=Math.Max(0,lowest/2-1)*0.5;
        return 6 - Math.Max(skillCut,LichDuyetRules.ChestCut(LichDuyetRules.Level(p)));
    }

    // vRwqn + pJvx2: supplies and life-skill materials are separate draws.
    public static bool TryReward(ProgressionState p, Random rng, out string message)
    {
        int supply=rng.Next(1,4), merit=rng.Next(80,151);
        string skill=Skills[rng.Next(5)];
        int level=Level(p,skill), tier=Math.Max(1,rng.Next(level-2,level+1)), qty=rng.Next(1,3);
        string key=$"{skill}:{tier}";
        int stock=p.MilitarySupplies.GetValueOrDefault(supply), count=p.CraftResources.GetValueOrDefault(key);
        if (stock==int.MaxValue || count>int.MaxValue-qty)
        {
            message="Kho nguyên liệu đã đầy.";
            return false;
        }
        p.MilitarySupplies[supply]=stock+1;
        p.CraftResources[key]=count+qty;
        if (level<10)
        {
            long exp=(long)p.GatherExperience.GetValueOrDefault(skill)+level*2*qty;
            bool up=exp>=Thresholds[level];
            p.GatherExperience[skill]=up?0:(int)exp;
            p.GatherLevels[skill]=up?level+1:level;
        }
        p.AddPoint("hoat_bat",HoatBatRules.ResourceChest);
        int before=p.CongTrang;
        p.AddPoint("cong_trang",merit);
        message=$"Nhận {Supplies[supply-1]}, {p.CongTrang-before} Công trạng, 1 Hoạt bát và {qty} nguyên liệu cấp {tier}.";
        return true;
    }
}
