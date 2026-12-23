using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using VLKT.Core;
using VLKT.Core.Wiki;
using Xunit;

namespace VLKT.Core.Tests;

public class WikiTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
    private static readonly WikiContext Ctx = new(Db, Spawns(), a => a == "map" ? "M" : "", new[] { ("Bản Đồ", "M") });
    private static readonly WikiBook Book = WikiBuilder.Build(Ctx);

    /// <summary>Vị trí thật nếu máy có data/raw; không thì mỗi quái một chỗ giả để vẫn dựng đủ trang.</summary>
    private static List<WikiSpawn> Spawns()
    {
        string path = Path.Combine(TestPaths.RawDir, "world-spawns.json");
        if (!File.Exists(path)) return Db.Sandbox!.Units.Keys.Select(u => new WikiSpawn(u, 0, 0)).ToList();
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Array).SelectMany(p => p.Value.EnumerateArray())
            .Select(e => new WikiSpawn(e.GetProperty("unitId").GetString()!, e.GetProperty("x").GetDouble() / 64, -e.GetProperty("y").GetDouble() / 64)).ToList();
    }

    private static IEnumerable<string> Texts(WikiPage p) => new[] { p.Title, p.Subtitle, p.Group }.Concat(p.Blocks.SelectMany(b =>
        new[] { b.Text, b.Title, b.Meta, b.Keywords }.Concat(b.Items).Concat(b.Facts.SelectMany(f => new[] { f.Label, f.Value }))));

    [Fact]
    public void EveryCategoryHasPages_AndIdsAreUnique()
    {
        foreach (var cat in WikiBuilder.Categories) Assert.Contains(Book.Pages, p => p.Category == cat);
        Assert.Equal(Book.Pages.Count, Book.Pages.Select(p => p.Id).Distinct().Count());
        Assert.All(Book.Pages, p => Assert.Contains(p.Category, WikiBuilder.Categories));
        Assert.All(Book.Pages, p => Assert.NotEmpty(p.Blocks));
    }

    [Fact]
    public void EveryBranchDungeonAndQuestChain_HasAPage()
    {
        foreach (var s in Db.Sects.Values)
            foreach (var b in s.Branches)
            {
                var page = Book.Find($"sect/{s.Id}/{b.Id}")!;
                Assert.NotNull(page);
                foreach (var k in Db.Skills.Values.Where(k => k.SectId == s.Id && k.Branch == b.Id))
                    Assert.Contains(page.Blocks, x => x.Kind == WikiBlockKind.Entry && x.Title == k.Name);
            }
        Assert.All(Db.Dungeons.Keys, d => Assert.NotNull(Book.Find("dungeon/" + d)));
        Assert.All(Db.Story!.Chains.Where(c => c.Value.Name.Length > 0), c => Assert.NotNull(Book.Find($"quest/{c.Key}")));
    }

    [Fact]
    public void EveryScheduledAndDungeonBoss_HasAPage()
    {
        var wb = Db.WorldBosses;
        var ids = wb.HoangKim.Select(h => h.UnitId).Concat(wb.Once.Select(o => o.UnitId)).Concat(wb.FollowUps.Select(f => f.UnitId))
            .Concat(wb.CaoThu!.Entries.Select(e => e.BossUnitId)).Concat(wb.KillRewards.Keys)
            .Concat(Db.Dungeons.Values.SelectMany(d => d.Stages).SelectMany(WikiBuilder.StageBosses)).Distinct();
        Assert.Empty(ids.Where(i => Book.Find(WikiBuilder.BossId(i)) == null).Select(i => $"{i} {Ctx.UnitName(i)}"));
    }

    /// <summary>Host xoá bảng rơi thường của boss có luật thưởng riêng; wiki không được hứa món không rơi.</summary>
    [Fact]
    public void BossesWithOwnRewards_DoNotListTheUnusedDropTable()
    {
        foreach (string id in Db.WorldBosses.KillRewards.Keys.Concat(Db.WorldBosses.CaoThu!.Entries.Select(e => e.BossUnitId)).Append(BoPhiYenRules.UnitId))
            Assert.DoesNotContain(Book.Find(WikiBuilder.BossId(id))!.Blocks, b => b.Text == "Vật phẩm rơi");
        // 6 boss gọi bằng vật phẩm ngoài phụ bản, kể cả khi MapSummon đổi vùng.
        foreach (string id in new[] { "n0E1", "n0E2", "n0E3", "n0E4", "n0DY", "n0E0" }) Assert.NotNull(Book.Find(WikiBuilder.BossId(id)));
    }

    [Fact]
    public void LinksPointToRealPagesOrCategories()
    {
        var broken = Book.Pages.SelectMany(p => p.Blocks.Where(b => b.Link.Length > 0).Select(b => (p.Id, b.Link)))
            .Where(x => x.Link.StartsWith("cat:") ? !WikiBuilder.Categories.Contains(x.Link[4..]) : Book.Find(x.Link) == null);
        Assert.Empty(broken);
    }

    [Fact]
    public void TextIsClean()
    {
        // Mã màu WC3, BBCode, mã unit thô, chỗ trống do thiếu tên, số chưa định dạng.
        var bad = new Regex(@"\|[cC][0-9a-fA-F]{8}|\|[rnRN]\b|\[/?(b|color|url)|\bn0[0-9A-Z]{2}\b|map_equip_|  +|\bNaN\b|∞|vật phẩm \d|: \.|, ,|\(\)|null");
        var hits = Book.Pages.SelectMany(p => Texts(p).Where(t => bad.IsMatch(t)).Select(t => $"{p.Id}: {t}")).ToList();
        Assert.True(hits.Count == 0, string.Join("\n", hits.Take(15)));
    }

    [Fact]
    public void EntriesAndFactsHaveContent()
    {
        foreach (var p in Book.Pages)
            foreach (var b in p.Blocks)
            {
                if (b.Kind == WikiBlockKind.Entry) Assert.False(string.IsNullOrWhiteSpace(b.Title), p.Id);
                if (b.Kind is WikiBlockKind.Text or WikiBlockKind.Heading) Assert.False(string.IsNullOrWhiteSpace(b.Text), p.Id);
                Assert.All(b.Facts, f => Assert.False(string.IsNullOrWhiteSpace(f.Label) || string.IsNullOrWhiteSpace(f.Value), $"{p.Id}: {f}"));
            }
    }

    [Theory]
    [InlineData("tang kiem", "dungeon/tang_kiem")]
    [InlineData("ngu hanh", "mech/element")]
    [InlineData("NGŨ HÀNH", "mech/element")]
    [InlineData("chuyen sinh", "grow/rebirth")]
    [InlineData("da tau", "act/datau")]
    public void Search_IgnoresAccents_AndRanksTitlesFirst(string query, string expected)
        => Assert.Contains(Book.Search(query).Take(3), h => h.Page.Id == expected);

    [Fact]
    public void Search_DropsScatteredWordMatches_WhenThePhraseIsFound()
    {
        var hits = Book.Search("hoa ky lan");
        Assert.Equal("Thượng Cổ Hỏa Kỳ Lân", hits[0].Page.Title);
        Assert.DoesNotContain(hits, h => h.Page.Category == "Môn phái");
    }

    [Fact]
    public void Search_FindsDropsSkillsAndHandlesNoise()
    {
        var skill = Db.Skills.Values.First(k => !k.IsPassive);
        Assert.Contains(Book.Search(skill.Name), h => h.Page.Id == $"sect/{skill.SectId}/{skill.Branch}");
        Assert.Empty(Book.Search(""));
        Assert.Empty(Book.Search("khong co chu nao nhu the nay"));
    }

    /// <summary>Các hằng số chữ trong trang Tiềm năng phải khớp công thức thật.</summary>
    [Fact]
    public void PotentialNumbersMatchTheFormula()
    {
        CombatStats At(int sm, int nc, int gc) => CombatStats.Compute(new CombatStats(),
            new PotentialStats { SucManh = sm, NoiCong = nc, GanCot = gc }, Array.Empty<StatModifier>());
        var zero = At(0, 0, 0);
        Assert.Equal(WikiBuilder.NgoaiCongPerSucManh, At(1, 0, 0).NgoaiCong - zero.NgoaiCong, 6);
        Assert.Equal(WikiBuilder.HpRegenPerSucManh, At(1, 0, 0).HpRegenPer5s - zero.HpRegenPer5s, 6);
        Assert.Equal(WikiBuilder.NoiKichPerNoiCong, At(0, 1, 0).NoiKich - zero.NoiKich, 6);
        Assert.Equal(WikiBuilder.MpPerNoiCong, At(0, 1, 0).MaxMp - zero.MaxMp, 6);
        Assert.Equal(WikiBuilder.MpRegenPerNoiCong, At(0, 1, 0).MpRegenPer5s - zero.MpRegenPer5s, 6);
        Assert.Equal(WikiBuilder.HpPerGanCot, At(0, 0, 1).MaxHp - zero.MaxHp, 6);
        Assert.Equal(0.10, At(0, 0, WikiBuilder.GanCotPerPctReduce * 10).GiamStPhaiChiuPct - zero.GiamStPhaiChiuPct, 6);
    }

    [Fact]
    public void WorksWithoutSpawnsOrKeys() => Assert.NotEmpty(WikiBuilder.Build(new WikiContext(Db)).Pages);
}
