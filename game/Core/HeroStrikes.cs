using System.Linq;

namespace VLKT.Core;

/// <summary>Kiểu vết trúng của đòn đánh thường, theo vũ khí của nhánh môn phái.</summary>
public enum HeroStrike { Slash, Thrust, Blunt, Claw, Pierce, Ink, Wind }

public static class HeroStrikes
{
    /// <summary>Vũ khí lạ trả null để test chỉ ra ngay thay vì vẽ đại một kiểu.</summary>
    public static HeroStrike? ForWeapon(string weaponType) => weaponType switch
    {
        "Đao" or "Song Đao" or "Kiếm" => HeroStrike.Slash,
        "Thương" => HeroStrike.Thrust,
        "Đao / Côn" or "Côn" or "Thiền Trượng" or "Triền Thủ" or "Thủ Sáo" => HeroStrike.Blunt,
        "Trảo" => HeroStrike.Claw,
        "Cung" or "Ám Khí" => HeroStrike.Pierce,
        "Bút" => HeroStrike.Ink,
        "Cầm" or "Sáo" or "Quạt" => HeroStrike.Wind,
        _ => null,
    };

    public static HeroStrike? For(ContentDatabase content, string sectId, string branchId) =>
        content.Sects.TryGetValue(sectId, out var sect) && sect.Branches.FirstOrDefault(b => b.Id == branchId) is { } branch ? ForWeapon(branch.WeaponType) : null;
}
