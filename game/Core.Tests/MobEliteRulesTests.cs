using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Quái Tinh Anh: nhận diện theo tên và hào quang Boss_Tinh_Anh (Dl9M) của map gốc.</summary>
public sealed class MobEliteRulesTests
{
    private static CombatEntity Mob(string id, double x, int team = 1, bool elite = false) => new()
    {
        Id = id, Name = id, Team = team, X = x, IsElite = elite, CurrentHp = 1,
        BaseStats = new CombatStats { MaxHp = 1, TocChay = 2, TocDanh = 100 }
    };

    [Theory]
    [InlineData("[ Tinh Anh ] Sói Xám", true)]
    [InlineData("★ Tinh Anh Sói Xám", true)]
    [InlineData("Sói Xám", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void RecognisesEliteNames(string? name, bool elite) => Assert.Equal(elite, MobEliteRules.IsEliteName(name));

    [Fact]
    public void EliteAuraBoostsItselfAndNearbyAlliesOnly()
    {
        var elite = Mob("elite", 0, elite: true);
        var near = Mob("near", 14);
        var far = Mob("far", 14.2);
        var player = Mob("player", 1, team: 0);
        player.IsPlayer = true;
        MobEliteRules.ApplyAura(new[] { elite, near, far, player });
        Assert.Equal(2.6, elite.GetEffectiveStats().TocChay, 6);
        Assert.Equal(130, elite.GetEffectiveStats().TocDanh, 6);
        Assert.Equal(2.6, near.GetEffectiveStats().TocChay, 6);
        Assert.Equal(2.0, far.GetEffectiveStats().TocChay, 6);
        Assert.Equal(2.0, player.GetEffectiveStats().TocChay, 6);

        elite.CurrentHp = 0; // Tinh Anh chết thì hết hào quang
        MobEliteRules.ApplyAura(new[] { elite, near, far, player });
        Assert.Equal(2.0, near.GetEffectiveStats().TocChay, 6);
    }
}
