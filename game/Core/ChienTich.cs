namespace VLKT.Core;

/// <summary>
/// Một dòng bảng Chiến Tích (multiboard cq của bản gốc): Tên · Cấp (chuyển sinh) · LC · TG · Hoạt bát.
/// </summary>
public sealed record ChienTichRow(string Name, int Level, int ChuyenSinh, long Power, int PlaySeconds, int HoatBat, long TotalHoatBat)
{
    public static ChienTichRow Build(CombatEntity e, ProgressionState p, int playSeconds) =>
        new(e.Name, e.Level, Math.Max(e.ChuyenSinh, p.ChuyenSinh), CombatPowerCalculator.Calculate(e.GetEffectiveStats(), p),
            playSeconds, p.HoatBat, Math.Max(p.TotalHoatBat, p.HoatBat));

    /// <summary>Cột TG gốc: "{giờ}h{phút}".</summary>
    public string PlayTimeText => $"{PlaySeconds / 3600}h{PlaySeconds / 60 % 60}";
}
