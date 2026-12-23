using System;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>Ngũ hành của quái / boss theo ability GH[1..6] trong map gốc (z8E, zqE) và hệ gắn ngẫu nhiên lúc sinh.</summary>
public class MobElementTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);

    [Theory]
    [InlineData("n05M", ElementType.Kim)]   // GAP7
    [InlineData("n05O", ElementType.Moc)]   // ADAf
    [InlineData("n05N", ElementType.Thuy)]  // CrOj
    [InlineData("n0B5", ElementType.Tho)]   // PctP
    [InlineData("n05X", ElementType.AmHe)]  // ZNqk
    [InlineData("n07F", ElementType.AmHe)]
    [InlineData("n0ED", ElementType.AmHe)]
    [InlineData("n0EE", ElementType.AmHe)]
    [InlineData("n00J", ElementType.VoHe)]  // Lưu Manh: không mang ability hệ
    public void Unit_KeepsElementOfItsAbility(string unitId, ElementType expected)
    {
        var unit = Db.Sandbox!.Units[unitId];
        Assert.False(unit.RandomElement);
        Assert.Equal(expected, unit.Element);
        Assert.Equal(expected, unit.RollElement(new Random(1)));
    }

    [Theory]
    [InlineData("n07W")] // Lương Sơn Bạc
    [InlineData("n06X")] // Sát Thủ Đường
    [InlineData("n05Q")] // Ngũ Hành Thủ Vệ
    [InlineData("n0F3")]
    public void Unit_WithoutElement_RollsAllFiveElements(string unitId)
    {
        var unit = Db.Sandbox!.Units[unitId];
        var rng = new Random(7);
        var rolled = Enumerable.Range(0, 200).Select(_ => unit.RollElement(rng)).ToHashSet();
        Assert.True(rolled.SetEquals(new[] { ElementType.Kim, ElementType.Moc, ElementType.Thuy, ElementType.Hoa, ElementType.Tho }));
    }

    [Fact]
    public void AllSixElements_AreUsedByCatalog()
        => Assert.Equal(new[] { 43, 36, 34, 38, 40, 26 }, new[] { ElementType.Kim, ElementType.Moc, ElementType.Thuy, ElementType.Hoa, ElementType.Tho, ElementType.AmHe }
            .Select(e => Db.Sandbox!.Units.Values.Count(u => u.Element == e)));
}
