namespace VLKT.Core;

// Vvf($3BD, lQze7) and zKl run independently of the main dungeon.
public sealed class TombBossSchedule
{
    public const int Period = 957, Lifetime = 666;
    private double elapsed;
    /// <summary>Giây đã qua trong chu kỳ hiện tại.</summary>
    public double Elapsed => elapsed;

    public (string unit, int x, int y)? Tick(double delta, Random rng)
    {
        elapsed += delta;
        if (elapsed < Period) return null;
        elapsed %= Period;
        if (elapsed >= Lifetime) return null;
        return rng.Next(3) switch
        {
            0 => ("n0BH",368,3152),
            1 => ("n0BJ",464,12368),
            _ => ("n0BI",-5456,12560)
        };
    }

    public bool Expiring(double delta) => elapsed + delta >= Lifetime;

    // HN is expressed in Warcraft coordinates.
    public static bool InRegion(double x, double z) =>
        x * 64 is >= -6912 and <= 1664 && -z * 64 is >= 2176 and <= 13888;

    // zK2(1). zoy uses a closed integer range, independently for each hero.
    public static void Award(RepeatableQuestEnv env, bool guildFlag = false)
    {
        env.GiveDanhVong(200);
        env.GiveBac(6 * RepeatableQuestConst.Fh);
        int remaining = 180 * RepeatableQuestConst.Fh - env.Prog.HiepNghia;
        if (env.Rng.NextDouble() * 100 <= (guildFlag ? 15 : 10) && remaining > 0)
            env.Prog.AddPoint("hiep_nghia",Math.Min(100,remaining));
        if (env.Rng.Next(101) <= 15 && env.ResolveItem(451) is { } id)
            DungeonRewards.Give(env.Inv,id);
        env.GiveHoatBat(HoatBatRules.TombBoss);
    }
}
