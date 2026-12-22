using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class BuffColorRuleTests
{
    private static readonly ContentDatabase Db = ContentDatabase.LoadFromDirectory(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Content")));

    [Theory]
    [InlineData("Kim", "FFD15C", "FFF6D6")]
    [InlineData("Hoa", "FF5400", "FFBD00")]
    [InlineData("Thuy", "4CC9F0", "E0FBFC")]
    [InlineData("Moc", "3CE66B", "9D4EDD")]
    [InlineData("Tho", "E9C46A", "8338EC")]
    [InlineData("Phong", "7FE3C8", "EFFFFA")]
    [InlineData("Loi", "8338EC", "7FB8FF")]
    public void Element_base_and_highlight_follow_the_five_element_table(string element, string baseHex, string highlightHex)
    {
        Assert.Equal(baseHex, BuffColorRule.ElementBase(element)!.Value.Hex);
        Assert.Equal(highlightHex, BuffColorRule.ElementHighlight(element)!.Value.Hex);
    }

    [Theory]
    [InlineData("")]
    [InlineData("AmHe")]
    public void Unknown_element_has_no_element_colour(string element)
    {
        Assert.Null(BuffColorRule.ElementBase(element));
        Assert.Null(BuffColorRule.ElementHighlight(element));
    }

    [Theory]
    // Màu loại buff pha 35 % về tông nền ngũ hành, làm tròn từng kênh.
    [InlineData(BuffMotif.Guard, "Kim", "FFCC50")]
    [InlineData(BuffMotif.Power, "Hoa", "FF5814")]
    [InlineData(BuffMotif.Vital, "Thuy", "52D999")]
    // Không rõ ngũ hành (dược phẩm, trang bị): giữ màu loại buff.
    [InlineData(BuffMotif.Guard, "", "FFC94A")]
    public void Accent_blends_motif_colour_toward_element_base(BuffMotif motif, string element, string hex)
        => Assert.Equal(hex, BuffColorRule.Accent(motif, element).Hex);

    [Fact]
    public void Base_uses_element_when_known_and_motif_otherwise()
    {
        Assert.Equal("FFD15C", BuffColorRule.Base(new BuffLook(BuffMotif.Guard, 1, false) { Element = "Kim" }).Hex);
        Assert.Equal("FFC94A", BuffColorRule.Base(new BuffLook(BuffMotif.Guard, 1, false)).Hex);
    }

    [Fact]
    public void Palette_override_replaces_the_element_base_and_pulls_the_accent_toward_it()
    {
        var look = new BuffLook(BuffMotif.Guard, 1, false) { Element = "Hoa", BaseOverride = Rgb.FromHex("1FD1BA"), HighlightOverride = Rgb.FromHex("B8FFF2") };
        Assert.Equal("1FD1BA", BuffColorRule.Base(look).Hex);
        Assert.Equal("B8FFF2", BuffColorRule.Highlight(look).Hex);
        // Guard FFC94A pha 35 % về 1FD1BA, làm tròn từng kênh.
        Assert.Equal("B1CC71", BuffColorRule.Accent(look).Hex);
    }

    [Fact]
    public void Highlight_falls_back_to_element_then_to_the_motif()
    {
        Assert.Equal("FFF6D6", BuffColorRule.Highlight(new BuffLook(BuffMotif.Guard, 1, false) { Element = "Kim" }).Hex);
        Assert.Equal("FFC94A", BuffColorRule.Highlight(new BuffLook(BuffMotif.Guard, 1, false)).Hex);
    }

    [Fact]
    public void Five_element_ring_follows_the_generating_cycle()
        => Assert.Equal(new[] { "FFD15C", "4CC9F0", "3CE66B", "FF5400", "E9C46A" },
            BuffColorRule.FiveElementRing.Select(c => c.Hex).ToArray());

    [Fact]
    public void Colour_exceptions_come_from_skill_vfx_data()
    {
        var catalog = new BuffCatalog(Db.Skills.Values);
        var bich = catalog.LookFor(catalog.Find("buff_mg_ngung_bich_hoa")!);
        Assert.Equal("1FD1BA", BuffColorRule.Base(bich).Hex);
        Assert.False(bich.FiveElements);
        Assert.True(catalog.LookFor(catalog.Find("buff_mgtb_quang_minh_ngu_hanh")!).FiveElements);
        Assert.True(catalog.LookFor(catalog.Find("buff_mgtb_phu_ky_lenh")!).FiveElements);
        Assert.Null(catalog.LookFor(catalog.Find("buff_thieu_lam_kim_chung_trao")!).BaseOverride);
    }

    [Fact]
    public void Buff_forcing_an_element_uses_that_element_for_its_colour()
    {
        var catalog = new BuffCatalog(Db.Skills.Values);
        var seen = catalog.Find("buff_mgtb_phu_ky_lenh")!.CloneDefinition();
        seen.OverrideElement = ElementType.Thuy;
        var look = catalog.LookFor(seen);
        Assert.Equal("Thuy", look.Element);
        // Đang mang một hành cụ thể thì vẽ đúng hành đó, không vẽ đủ năm màu.
        Assert.False(look.FiveElements);
        Assert.Equal("4CC9F0", BuffColorRule.Base(look).Hex);
    }

    [Fact]
    public void Current_element_reported_by_the_host_wins_over_the_skill_element()
    {
        var catalog = new BuffCatalog(Db.Skills.Values);
        var def = catalog.Find("buff_mgtb_phu_ky_lenh")!;
        var look = catalog.LookFor(def, "Moc");
        Assert.Equal("Moc", look.Element);
        Assert.False(look.FiveElements);
        Assert.Equal("Hoa", catalog.LookFor(def, "").Element);
    }

    [Fact]
    public void Sect_buff_gets_the_element_of_the_skill_that_grants_it()
    {
        var catalog = new BuffCatalog(Db.Skills.Values);
        Assert.Equal("Kim", catalog.ElementOf("buff_thieu_lam_kim_chung_trao"));
        Assert.Equal("", catalog.ElementOf("no_such_buff"));
        var def = catalog.Find("buff_thieu_lam_kim_chung_trao")!;
        Assert.Equal("Kim", catalog.LookFor(def).Element);
    }
}
