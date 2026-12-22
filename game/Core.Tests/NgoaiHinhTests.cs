using Xunit;
namespace VLKT.Core.Tests;

public class NgoaiHinhTests
{
    // 12 chuyển sinh + 24 mốc khác đủ cấp 11.
    private static ProgressionState Rank(int level)
    {
        var p = new ProgressionState();
        int need = level == 0 ? 0 : LichDuyetRules.Threshold(level);
        int cs = Math.Min(12, need / 100); p.ChuyenSinh = cs; need -= cs * 100;
        p.DungeonClears = Math.Min(200, (need + 1) / 2); need -= p.DungeonClears * 2;
        p.TotalHoatBat = Math.Max(0, need) * 100L; need -= 400;
        p.Repeatable.SuMonPoints = Math.Clamp(need, 0, 300); need -= 300;
        Assert.True(need <= 0 || level == 11);
        if (need > 0) p.Repeatable.DaTauMilestone = 12;
        Assert.Equal(level, LichDuyetRules.Level(p));
        return p;
    }

    [Theory]
    [InlineData(7, 3, 0, 250, 30, 0)]
    [InlineData(8, 4, 0, 300, 70, 0)]
    [InlineData(9, 5, 0, 350, 0, 1)]
    [InlineData(10, 6, 0, 400, 0, 2)]
    [InlineData(11, 7, 0, 450, 0, 3)]
    [InlineData(12, 8, 0, 500, 0, 4)]
    [InlineData(13, 9, 0, 550, 0, 5)]
    [InlineData(18, 10, 0, 550, 0, 5)]
    [InlineData(20, 11, 0, 600, 0, 6)]
    [InlineData(14, 0, 40, 350, 0, 1)]
    [InlineData(15, 0, 80, 450, 0, 3)]
    [InlineData(19, 0, 100, 500, 0, 4)]
    [InlineData(21, 0, 50, 400, 0, 2)]
    public void StableMountsMatchTheMap(int id, int level, int medals, double speed, int reqLevel, int reqCs)
    {
        var item = NgoaiHinhRules.Find(NgoaiHinhKind.ThuCuoi, id)!;
        var m = NgoaiHinhRules.Mount(id)!;
        Assert.Equal((level, medals, speed, reqLevel, reqCs), (item.Level, item.Medals, m.Speed, m.ReqLevel, m.ReqChuyenSinh));
    }

    [Fact]
    public void EveryItemIsListedOnceWithOneWayToOpenIt()
    {
        int Count(NgoaiHinhKind k) => NgoaiHinhRules.All.Count(i => i.Kind == k);
        Assert.Equal((13, 18, 41, 13, 3, 1), (Count(NgoaiHinhKind.ThuCuoi), Count(NgoaiHinhKind.DongHanh), Count(NgoaiHinhKind.NgoaiTrang),
            Count(NgoaiHinhKind.VongSang), Count(NgoaiHinhKind.VuKhi), Count(NgoaiHinhKind.HieuUngVuKhi)));
        Assert.Equal(NgoaiHinhRules.All.Count, NgoaiHinhRules.All.Select(i => (i.Kind, i.Id)).Distinct().Count());
        Assert.All(NgoaiHinhRules.All, i => Assert.True(i.Level is >= 1 and <= 11 ^ i.Medals > 0));
        // 1,2,3,4,4,5,5,6,6,7,7,8,8,1,... của Ukpe; mốc sự kiện 600 và 200.
        Assert.Equal(1, NgoaiHinhRules.Find(NgoaiHinhKind.NgoaiTrang, 14)!.Level);
        Assert.Equal(60, NgoaiHinhRules.Find(NgoaiHinhKind.NgoaiTrang, 26)!.Medals);
        Assert.Equal(20, NgoaiHinhRules.Find(NgoaiHinhKind.NgoaiTrang, 40)!.Medals);
        Assert.Equal(new[] { 4, 5, 6 }, Enumerable.Range(1, 3).Select(i => NgoaiHinhRules.Find(NgoaiHinhKind.VuKhi, i)!.Level));
        Assert.Contains(LichDuyetRules.PerksAt(3), x => x.Contains("Xích Thố"));
    }

    [Fact]
    public void MountNeedsRankAndRiderLevelAndYangGetsHalfSpeed()
    {
        var hero = new CombatEntity { Level = 29 };
        var p = Rank(2);
        Assert.False(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 7, out _));
        p = Rank(3);
        Assert.False(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 7, out var why));
        Assert.Contains("cấp 30", why);
        hero.Level = 30;
        Assert.True(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 7, out _));
        Assert.Equal(250, NgoaiHinhRules.RideSpeed(hero, NgoaiHinhRules.ActiveMount(p, hero)!));
        var yang = new CombatEntity { Level = 20, SectId = "duong_gia" };
        Assert.Equal(125, NgoaiHinhRules.RideSpeed(yang, NgoaiHinhRules.ActiveMount(p, yang)!));
        // Thú của Trại Ngựa thay thú đang trang bị; tháo ra thì lại thấy thú trang bị.
        Assert.Equal(7, NgoaiHinhRules.LookOf(p, hero, "orig_44_thu_cuoi_phieu_vu").Mount);
        Assert.True(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 7, out _));
        Assert.Equal(6, NgoaiHinhRules.LookOf(p, hero, "orig_44_thu_cuoi_phieu_vu").Mount);
    }

    [Fact]
    public void OutfitsStopAtFourAndTogglingAgainTakesThemOff()
    {
        var hero = new CombatEntity { Level = 100 };
        var p = Rank(4);
        foreach (int id in new[] { 1, 2, 3, 4 }) Assert.True(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.NgoaiTrang, id, out _));
        Assert.False(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.NgoaiTrang, 14, out var why));
        Assert.Contains("tối đa 4", why);
        Assert.True(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.NgoaiTrang, 2, out _));
        Assert.Equal(new[] { 1, 3, 4 }, p.NgoaiHinh.Outfits);
        Assert.True(NgoaiHinhRules.ClearOutfits(p, out _));
        Assert.Empty(p.NgoaiHinh.Outfits);
    }

    [Fact]
    public void EventItemsCostMedalsOnce()
    {
        var hero = new CombatEntity { Level = 100, ChuyenSinh = 1 };
        var p = new ProgressionState { HeroMedals = 39 };
        Assert.False(NgoaiHinhRules.Buy(p, NgoaiHinhKind.ThuCuoi, 14, out _));
        Assert.False(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 14, out _));
        p.HeroMedals = 100;
        Assert.False(NgoaiHinhRules.Buy(p, NgoaiHinhKind.ThuCuoi, 7, out _));
        Assert.True(NgoaiHinhRules.Buy(p, NgoaiHinhKind.ThuCuoi, 14, out _));
        Assert.False(NgoaiHinhRules.Buy(p, NgoaiHinhKind.ThuCuoi, 14, out _));
        Assert.Equal(60, p.HeroMedals);
        Assert.True(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 14, out _));
    }

    [Fact]
    public void LookHidesItemsThatAreNotUnlockedAndRoundTrips()
    {
        var hero = new CombatEntity { Level = 100 };
        var p = Rank(4);
        p.NgoaiHinh.Outfits = new() { 1, 39, 1, 3 };   // 39 cần cấp 11
        p.NgoaiHinh.Aura = 13; p.NgoaiHinh.Weapon = 1; p.NgoaiHinh.Glow = true; p.NgoaiHinh.Pet = 40;
        var look = NgoaiHinhRules.LookOf(p, hero, null);
        Assert.Equal("0.0.1.0.1,3", look.Encode());
        Assert.Equal(0, NgoaiHinhRules.PetOf(p));
        var back = NgoaiHinhLook.Parse("7.2.3.1.5,6,7,8,9");
        Assert.Equal((7, 2, 3, true), (back.Mount, back.Aura, back.Weapon, back.Glow));
        Assert.Equal(new[] { 5, 6, 7, 8 }, back.Outfits);
        Assert.Equal("", NgoaiHinhLook.None.Encode());
        Assert.Same(NgoaiHinhLook.None, NgoaiHinhLook.Parse("rác"));
        Assert.Equal(130, NgoaiHinhRules.RideHeight(7, 1));
        Assert.Equal(-5, NgoaiHinhRules.RideHeight(7, 12));
    }

    [Fact]
    public void RideKeyDismountsAndBringsBackTheSameMount()
    {
        var hero = new CombatEntity { Level = 100 };
        var p = Rank(4);
        Assert.Equal(8, NgoaiHinhRules.MountToRide(p, hero, false));   // chưa chọn con nào: con nhanh nhất cưỡi được
        Assert.True(NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 7, out _));
        Assert.True(NgoaiHinhRules.ToggleRide(p, hero, false, out _));
        Assert.Null(NgoaiHinhRules.ActiveMount(p, hero));
        Assert.Equal(0, NgoaiHinhRules.LookOf(p, hero, null).Mount);
        Assert.True(NgoaiHinhRules.ToggleRide(p, hero, false, out _));
        Assert.Equal(7, NgoaiHinhRules.ActiveMount(p, hero)!.Id);
        // Tháo trong cửa sổ rồi bấm phím vẫn lên lại đúng con đó.
        NgoaiHinhRules.Toggle(p, hero, NgoaiHinhKind.ThuCuoi, 7, out _);
        Assert.True(NgoaiHinhRules.ToggleRide(p, hero, false, out _));
        Assert.Equal(7, p.NgoaiHinh.Mount);
    }

    [Fact]
    public void RideKeyWorksWithEquippedMountAndFailsWithoutAny()
    {
        var hero = new CombatEntity { Level = 100 };
        var p = Rank(0);
        Assert.False(NgoaiHinhRules.ToggleRide(p, hero, false, out string none));
        Assert.Contains("Lịch Duyệt cấp 3", none);
        Assert.False(p.NgoaiHinh.Dismounted);
        Assert.True(NgoaiHinhRules.IsRiding(p, hero, true));
        Assert.True(NgoaiHinhRules.ToggleRide(p, hero, true, out _));
        Assert.False(NgoaiHinhRules.IsRiding(p, hero, true));
        Assert.Equal(0, NgoaiHinhRules.LookOf(p, hero, "mount_xich_tho").Mount);
        Assert.True(NgoaiHinhRules.ToggleRide(p, hero, true, out _));
        Assert.Equal(7, NgoaiHinhRules.LookOf(p, hero, "mount_xich_tho").Mount);
    }

    [Fact]
    public void ChoicesSurviveSaving()
    {
        var p = new ProgressionState { HeroMedals = 40 };
        NgoaiHinhRules.Buy(p, NgoaiHinhKind.ThuCuoi, 14, out _);
        p.NgoaiHinh.Outfits = new() { 1 }; p.KyTran.TuLuyenSeconds = 90; p.KyTran.Bought[24] = 1;
        var q = System.Text.Json.JsonSerializer.Deserialize<ProgressionState>(System.Text.Json.JsonSerializer.Serialize(p))!;
        Assert.True(NgoaiHinhRules.Unlocked(q, NgoaiHinhRules.Find(NgoaiHinhKind.ThuCuoi, 14)!));
        Assert.Equal((1, 90, 1), (q.NgoaiHinh.Outfits.Single(), q.KyTran.TuLuyenSeconds, q.KyTran.Bought[24]));
    }
}
