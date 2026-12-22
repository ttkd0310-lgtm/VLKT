using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class ZoneSpaceTests
{
    [Theory]
    [InlineData("bien_kinh", "toan_map")]
    [InlineData("ngoai_o_bien_kinh", "bien_kinh")]
    [InlineData("thieu_lam_son", "toan_map")]
    [InlineData("world", "bien_kinh")]
    [InlineData("tan_lang", "tan_lang")]
    public void OverworldZones_AndSameDungeon_ShareSpace(string a, string b)
        => Assert.True(ZoneSpace.Same(a, b));

    [Theory]
    [InlineData("bien_kinh", "tan_lang")]
    [InlineData("tan_lang", "quang_minh_dinh")]
    [InlineData("world", "mat_that_su_mon")]
    [InlineData(null, "bien_kinh")]
    public void Dungeons_StaySeparate(string? a, string b)
        => Assert.False(ZoneSpace.Same(a, b));
}
