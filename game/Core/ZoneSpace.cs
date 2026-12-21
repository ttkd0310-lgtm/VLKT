using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Không gian chung giữa các khu: Biện Kinh, Ngoại Ô Biện Kinh, Núi Thiếu Lâm, Toàn Bản Đồ và quái "world" đều nằm trên
/// cùng một bản đồ 480x480 liền nhau (WorldManager.Zones phủ đủ chunk 0..14), chỉ khác điểm dịch chuyển tới.
/// Người chơi đi bộ qua lại giữa chúng mà ZoneId không đổi, nên so ZoneId bằng nhau sẽ làm hai người đứng cạnh nhau
/// không thấy nhau (vẫn thấy hiệu ứng chiêu vì sự kiện chiến đấu phát cho mọi người). Phụ bản vẫn tách riêng theo đúng mã.
/// </summary>
public static class ZoneSpace
{
    public const string World = "world";

    private static readonly HashSet<string> Overworld = new(StringComparer.Ordinal)
    {
        World, "bien_kinh", "ngoai_o_bien_kinh", "thieu_lam_son", "toan_map"
    };

    public static bool IsOverworld(string? zoneId) => zoneId != null && Overworld.Contains(zoneId);

    /// <summary>Hai khu có cùng một không gian hay không (cùng mã, hoặc đều là bản đồ ngoài trời).</summary>
    public static bool Same(string? a, string? b)
        => string.Equals(a, b, StringComparison.Ordinal) || (IsOverworld(a) && IsOverworld(b));
}
