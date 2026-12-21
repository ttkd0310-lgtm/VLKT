using VLKT.Core;
using Xunit;

public class XaPhuTeleportTests
{
    private static (double X, double Z) Wc3(double x, double y) => (x / 64d, -y / 64d);

    private static double Dist((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    [Theory]
    // slot id, Xa Phu Môn Phái đứng cạnh rect đích (JASS CreateUnit 'n01U')
    [InlineData(1, -4160, -21568)]    // Thiếu Lâm
    [InlineData(2, 11968, -26816)]    // Dương Môn
    [InlineData(3, 16256, -15488)]    // Nga My
    [InlineData(4, 576, -13568)]      // Võ Đang
    [InlineData(5, 19520, -23936)]    // Đường Môn
    [InlineData(6, 26048, -29568)]    // Cái Bang
    [InlineData(7, 21120, -8768)]     // Ngũ Độc
    [InlineData(66, 12480, 9408)]     // Côn Lôn
    [InlineData(673, -2688, 26176)]   // Thúy Yên
    [InlineData(756, -12928, 15744)]  // Minh Giáo
    [InlineData(9, 21120, 4544)]      // Đại Lý ('n08Z')
    public void SectAndCitySlotsLandNextToTheirXaPhu(int slot, double npcX, double npcY)
    {
        var dest = XaPhuTeleport.ForSlot(slot);
        Assert.NotNull(dest);
        Assert.Single(dest!.Points);
        Assert.True(Dist(dest.Points[0], Wc3(npcX, npcY)) < 15, $"{dest.Name} lands {Dist(dest.Points[0], Wc3(npcX, npcY)):F1}m from its Xa Phu");
    }

    [Fact]
    public void BienKinhReturnsToTheGateYouLeftFrom()
    {
        var dest = XaPhuTeleport.ForSlot(8)!;
        Assert.Equal("bien_kinh", dest.ZoneId);
        Assert.Equal(4, dest.Points.Length);
        var (ex, ez) = Wc3(-18880, -21568); // Xa Phu Biện Kinh cổng Đông
        int gate = XaPhuTeleport.GateAt(XaPhuTeleport.BienKinhGates, ex, ez);
        Assert.Equal(1, gate);
        Assert.Equal(dest.Points[0], XaPhuTeleport.PickPoint(dest, gate, new Random(1)));
        Assert.Equal(0, XaPhuTeleport.GateAt(XaPhuTeleport.BienKinhGates, 0, 0));
    }

    [Fact]
    public void PhuongTuongGatesMatchItsThreeXaPhu()
    {
        var dest = XaPhuTeleport.ForSlot(65)!;
        Assert.Equal(3, dest.Points.Length);
        Assert.Equal(1, XaPhuTeleport.GateAt(XaPhuTeleport.PhuongTuongGates, 3840 / 64d, -4608 / 64d));
        Assert.Equal(2, XaPhuTeleport.GateAt(XaPhuTeleport.PhuongTuongGates, 6272 / 64d, -5504 / 64d));
        Assert.Equal(3, XaPhuTeleport.GateAt(XaPhuTeleport.PhuongTuongGates, 8896 / 64d, -4224 / 64d));
    }

    [Fact]
    public void CatalogTeleportSlotsAreFreeAndAllMapped()
    {
        var catalog = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.ContentDir, "npc-catalog.json")));
        int n = 0;
        foreach (var slot in catalog.RootElement.GetProperty("shopSlots").EnumerateObject())
        {
            if (slot.Value.GetProperty("actionKind").GetString() != "teleport") continue;
            n++;
            int id = slot.Value.GetProperty("id").GetInt32();
            Assert.NotNull(XaPhuTeleport.ForSlot(id));
            Assert.Equal(0, slot.Value.GetProperty("priceSilver").GetInt32());
        }
        Assert.Equal(13, n);
    }
}
