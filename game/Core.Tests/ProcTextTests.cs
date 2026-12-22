using System.Collections.Generic;
using System.Linq;
using VLKT.Core;
using Xunit;
using static VLKT.Core.Tests.CombatTestKit;

namespace VLKT.Core.Tests;

/// <summary>JASS V5y: chiêu phụ phát động thì hiện tên chiêu tại người thi triển (chữ vàng nổi 1 giây).</summary>
public class ProcTextTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    private static List<ProcTextEventDto> CastAndCollect(ProcDef proc, string sharedKey = "", int effectCount = 1)
    {
        var effects = Enumerable.Range(0, effectCount).Select(_ =>
        {
            var e = Dmg(SkillShape.Single);
            e.SharedProcKey = sharedKey;
            e.Procs.Add(proc);
            return e;
        }).ToArray();
        var sk = Skill("proc_text", effects);
        var (w, hero, dummies) = Setup(sk);
        var seen = new List<ProcTextEventDto>();
        w.OnProcText += seen.Add;
        Assert.True(w.TryCast(hero, sk, dummies[0], 4, 0, out _, out var err), err);
        return seen;
    }

    [Fact]
    public void ProcHit_RaisesNameAtCaster()
    {
        var seen = CastAndCollect(new ProcDef { Name = "Du Long Súy Vĩ", ChanceBase = 100, ChanceCap = 100 });
        var p = Assert.Single(seen);
        Assert.Equal("Du Long Súy Vĩ", p.Text);
        Assert.Equal("hero", p.CasterId);
        Assert.Equal(0, p.X);
        Assert.Equal(0, p.Z);
    }

    [Fact]
    public void ProcMiss_RaisesNothing()
    {
        Assert.Empty(CastAndCollect(new ProcDef { Name = "x", ChanceBase = 0, ChanceCap = 0 }));
    }

    [Fact]
    public void SilentProc_RaisesNothing()
    {
        Assert.Empty(CastAndCollect(new ProcDef { Name = "cggyd", ChanceBase = 100, ChanceCap = 100, ShowText = false }));
    }

    [Fact]
    public void SharedRoll_AcrossEffects_RaisesOnce()
    {
        var seen = CastAndCollect(new ProcDef { Name = "Chung", ChanceBase = 100, ChanceCap = 100 }, sharedKey: "k", effectCount: 2);
        Assert.Single(seen);
    }

    [Fact]
    public void Content_HeroProcsShowName_BossCggydSilent()
    {
        var silent = Db.Skills.Values.SelectMany(s => s.Effects).SelectMany(e => e.Procs)
            .Where(p => !p.ShowText).Select(p => p.Name).Distinct().ToList();
        Assert.Equal(new[] { "cggyd" }, silent);
        var attack = MobSkillCatalog.For("n0C4")?.Attack;
        Assert.NotNull(attack);
        var cggyd = attack!.Effects.SelectMany(e => e.Procs).Single(p => p.Name == "cggyd");
        Assert.False(cggyd.ShowText);
    }

    [Fact]
    public void Dto_RoundTrips()
    {
        var dto = new ProcTextEventDto("hero", "Phiêu Tuyết Xuyên Vân", 1.5, -2);
        Assert.Equal(dto, CombatNetEvents.Deserialize<ProcTextEventDto>(CombatNetEvents.Serialize(dto)));
    }
}
