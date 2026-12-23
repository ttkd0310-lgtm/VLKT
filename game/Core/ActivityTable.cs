using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Bảng Thời Gian Hoạt Động (zfv) — các ô 1..10 của map gốc. Period = EA[slot] cộng dồn, Active = số giây hoạt động còn mở;
/// lần đầu mở sau đúng một chu kỳ, giống EA khởi tạo bằng chu kỳ.
/// </summary>
public static class ActivityTable
{
    public const int TangKiem = 1, ThaiHu = 2, SatThuDuong = 3, LuongSonBac = 4, TanLang = 5, TanLangLangChu = 6,
        QuyMon = 7, CaoThu = 8, LongMonYen = 9, TaiNguyen = 10;

    public readonly record struct Row(int Slot, int Period, int Active);

    public static readonly IReadOnlyDictionary<int, Row> Rows = new Dictionary<int, Row>
    {
        [TangKiem] = new(TangKiem, 1500, 540),
        [ThaiHu] = new(ThaiHu, 1200, 540),
        [SatThuDuong] = new(SatThuDuong, 1800, 600),
        [LuongSonBac] = new(LuongSonBac, 2700, 1200),
        [TanLang] = new(TanLang, 1681, 1620),
        [TanLangLangChu] = new(TanLangLangChu, TombBossSchedule.Period, TombBossSchedule.Lifetime),
        [QuyMon] = new(QuyMon, 1084, 300),
        [CaoThu] = new(CaoThu, 1063, 600),
        [LongMonYen] = new(LongMonYen, (int)LongMonYenRules.PeriodSeconds, (int)LongMonYenRules.LifetimeSeconds),
        [TaiNguyen] = new(TaiNguyen, ResourceChests.Period, ResourceChests.Lifetime),
    };

    /// <summary>Đang mở: giây còn lại tới lúc đóng. Chưa mở: giây còn lại tới lần mở kế.</summary>
    public static (double Seconds, bool Alive) Remaining(int slot, double time)
    {
        var row = Rows[slot];
        double into = time % row.Period;
        return time >= row.Period && into < row.Active ? (row.Active - into, true) : (row.Period - into, false);
    }
}
