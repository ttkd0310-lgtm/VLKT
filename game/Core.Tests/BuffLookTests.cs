using VLKT.Core;
using Xunit;

public class BuffLookTests
{
    private static BuffDefinition Buff(string id, params (StatKey s, double v)[] mods)
    {
        var d = new BuffDefinition { Id = id, Name = id };
        foreach (var (s, v) in mods) d.Modifiers.Add(new StatModifier(id, s, v));
        return d;
    }

    [Theory]
    [InlineData(StatKey.NgoaiCong, BuffMotif.Power)]
    [InlineData(StatKey.NgoaiPhong, BuffMotif.Guard)]
    [InlineData(StatKey.TocChayPct, BuffMotif.Swift)]
    [InlineData(StatKey.MaxHp, BuffMotif.Vital)]
    [InlineData(StatKey.MaxMp, BuffMotif.Spirit)]
    [InlineData(StatKey.BaoKich, BuffMotif.Precision)]
    [InlineData(StatKey.ControlImmunePct, BuffMotif.Immune)]
    [InlineData(StatKey.DocSat, BuffMotif.Toxin)]
    [InlineData(StatKey.MayMan, BuffMotif.Fortune)]
    public void Positive_buff_motif_follows_its_main_stat(StatKey stat, BuffMotif motif)
        => Assert.Equal(motif, BuffLooks.For(Buff("b", (stat, 10))).Motif);

    [Fact]
    public void Majority_stat_group_wins()
    {
        var d = Buff("x", (StatKey.NgoaiPhong, 5), (StatKey.NoiPhong, 5), (StatKey.NgoaiCong, 5));
        Assert.Equal(BuffMotif.Guard, BuffLooks.For(d).Motif);
    }

    [Theory]
    [InlineData(ControlStatus.Stun, BuffMotif.Stun)]
    [InlineData(ControlStatus.Root, BuffMotif.Root)]
    [InlineData(ControlStatus.Slow, BuffMotif.Slow)]
    [InlineData(ControlStatus.Seal, BuffMotif.Seal)]
    [InlineData(ControlStatus.Confuse, BuffMotif.Confuse)]
    [InlineData(ControlStatus.Wounded, BuffMotif.Wounded)]
    [InlineData(ControlStatus.Knockdown, BuffMotif.Knock)]
    public void Control_debuff_motif(ControlStatus c, BuffMotif motif)
        => Assert.Equal(motif, BuffLooks.For(new BuffDefinition { Id = "d", IsDebuff = true, Control = c }).Motif);

    [Fact]
    public void Dot_debuffs_split_into_poison_and_burn()
    {
        var poison = new BuffDefinition { Id = "dot1", Name = "Trúng độc", IsDebuff = true, TickDamage = 10, TickInterval = 1 };
        var burn = new BuffDefinition { Id = "dot2", Name = "Oanh Lôi Phù (thiêu đốt)", IsDebuff = true, TickDamage = 10, TickInterval = 1 };
        Assert.Equal(BuffMotif.Poison, BuffLooks.For(poison).Motif);
        Assert.Equal(BuffMotif.Burn, BuffLooks.For(burn).Motif);
    }

    [Fact]
    public void Stat_down_debuffs()
    {
        var sunder = Buff("s", (StatKey.NgoaiPhong, -50)); sunder.IsDebuff = true;
        var weaken = Buff("w", (StatKey.NgoaiCong, -50)); weaken.IsDebuff = true;
        Assert.Equal(BuffMotif.Sunder, BuffLooks.For(sunder).Motif);
        Assert.Equal(BuffMotif.Weaken, BuffLooks.For(weaken).Motif);
    }

    [Fact]
    public void Stealth_has_no_extra_look_and_seed_is_stable_per_id()
    {
        Assert.False(BuffLooks.For(new BuffDefinition { Id = "an_than", Stealth = true }).Visible);
        Assert.Equal(BuffLooks.Hash("buff_a"), BuffLooks.For(Buff("buff_a", (StatKey.NgoaiCong, 1))).Seed);
        Assert.NotEqual(BuffLooks.Hash("buff_a"), BuffLooks.Hash("buff_b"));
    }

    [Fact]
    public void Catalog_guesses_control_from_id_for_client_events()
    {
        var cat = new BuffCatalog(System.Array.Empty<SkillDefinition>());
        Assert.Equal(BuffMotif.Stun, BuffLooks.For(cat.ResolveId("stun_x")).Motif);
        Assert.Equal(BuffMotif.Slow, BuffLooks.For(cat.ResolveId("slow_oanh_loi")).Motif);
        Assert.Equal(BuffMotif.Poison, BuffLooks.For(cat.ResolveId("dot_pet_attack_n003")).Motif);
    }

    [Fact]
    public void Every_skill_buff_gets_a_look()
    {
        var content = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
        var cat = new BuffCatalog(content.Skills.Values);
        int total = 0, generic = 0;
        foreach (var sk in content.Skills.Values)
            foreach (var b in BuffIcons.FindBuffs(sk))
            {
                total++;
                var look = BuffLooks.For(b);
                if (look.Motif is BuffMotif.Blessing or BuffMotif.Curse) generic++;
            }
        Assert.True(total > 50, $"chỉ thấy {total} buff");
        // Phần lớn buff phải vào kiểu hình có nghĩa, không rơi vào hình chung.
        Assert.True(generic * 3 < total, $"{generic}/{total} buff rơi vào hình chung");
    }
}
