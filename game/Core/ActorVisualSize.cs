using System;

namespace VLKT.Core;

/// <summary>
/// Kích thước hiển thị của quái/boss (mét, chỉ để vẽ; không đổi va chạm hay tầm đánh).
/// Boss to dần theo chuyển sinh để phân biệt với quái thường; map gốc không có quy tắc này, đây là lựa chọn trình bày.
/// </summary>
public static class ActorVisualSize
{
    /// <summary>
    /// Hệ số phóng chung cho mọi nhân vật, NPC, quái, boss so với kích thước người WC3 (~1,9 m),
    /// để zoom xa vẫn dễ nhìn. Các hằng bên dưới là kích thước gốc, dùng qua <see cref="Height"/>.
    /// </summary>
    public const double GlobalScale = 1.2;

    /// <summary>Chiều cao gốc anh hùng (mọi nhánh) và đồng hành.</summary>
    public const double HeroHeight = 1.90, CompanionHeight = 1.68;
    /// <summary>Khoảng chiều cao gốc NPC thân thiện dạng người.</summary>
    public const double NpcMinHeight = 1.72, NpcMaxHeight = 2.05;

    /// <summary>Chiều cao hiển thị thật (mét) của một kích thước gốc, sau hệ số phóng chung.</summary>
    public static double Height(double baseMeters) => baseMeters * GlobalScale;

    /// <summary>Khoảng chiều cao quái thường dạng người (model được kẹp vào khoảng này).</summary>
    public const double MobMinHeight = 1.50, MobMaxHeight = 2.02;
    /// <summary>Thú nhỏ (sói, nhện, rắn, heo, hồ ly...).</summary>
    public const double SmallBeastMinHeight = 0.78, SmallBeastMaxHeight = 1.22;
    /// <summary>Sinh vật tí hon (thỏ, gà, chuột, ếch).</summary>
    public const double TinyCritterMinHeight = 0.42, TinyCritterMaxHeight = 0.68;
    /// <summary>Quái Tinh Anh (xem MobEliteRules.IsEliteName) to hơn bản thường.</summary>
    public const double EliteScale = 1.35;

    /// <summary>Chiều cao gốc thấp nhất của Cương Thi. Không chặn trên: con nào to trong map gốc thì giữ nguyên cỡ đó.</summary>
    public const double PetMinHeight = 1.25;

    /// <summary>Chiều cao hiển thị của Cương Thi từ chiều cao model (mét) và hệ số phóng của map.</summary>
    public static double PetHeight(double modelHeight, double mapScale) => Height(Math.Max(modelHeight * mapScale, PetMinHeight));

    /// <summary>Chiều cao boss chuyển sinh 0.</summary>
    public const double BossBaseHeight = 2.70;
    /// <summary>Chiều cao boss tăng thêm mỗi cấp chuyển sinh.</summary>
    public const double BossHeightPerChuyenSinh = 0.14;
    /// <summary>Bán kính vòng chọn boss chuyển sinh 0 và phần tăng mỗi cấp.</summary>
    public const double BossBaseRingRadius = 0.95, BossRingRadiusPerChuyenSinh = 0.05;
    /// <summary>Từ cấp chuyển sinh này trở lên boss không to thêm.</summary>
    public const int BossSizeMaxChuyenSinh = 10;

    private static int ClampChuyenSinh(int chuyenSinh) => Math.Clamp(chuyenSinh, 0, BossSizeMaxChuyenSinh);

    /// <summary>Chiều cao hiển thị của boss: (2,70 m + 0,14 m mỗi cấp chuyển sinh, dừng ở cấp 10) × hệ số chung.</summary>
    public static double BossHeight(int chuyenSinh) => Height(BossBaseHeight + BossHeightPerChuyenSinh * ClampChuyenSinh(chuyenSinh));

    /// <summary>Chiều cao boss phong ấn được thành Cương Thi: không bao giờ nhỏ hơn cỡ của chính nó trong map gốc.</summary>
    public static double SealBossHeight(int chuyenSinh, double modelHeight, double mapScale) => Math.Max(BossHeight(chuyenSinh), Height(modelHeight * mapScale));

    /// <summary>Bán kính vòng chọn của boss: (0,95 m + 0,05 m mỗi cấp chuyển sinh, dừng ở cấp 10) × hệ số chung.</summary>
    public static double BossRingRadius(int chuyenSinh) => Height(BossBaseRingRadius + BossRingRadiusPerChuyenSinh * ClampChuyenSinh(chuyenSinh));
}
