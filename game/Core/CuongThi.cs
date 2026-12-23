using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một loại Cương Thi (Vek): bậc Thi Phù, máu (×10000), phòng ngoại/nội, sát thương, Trị Tà Linh cần có.</summary>
public sealed record CuongThiType(
    int Tier, string UnitId, string Name, double HpUnits, double NgoaiPhong, double NoiPhong, double Damage,
    int TaLinhRequired, int ThiPhuItem, string Glb, double ModelScale, double AttackRange, double AttackCooldown,
    double MoveSpeed, double CollisionRadius)
{
    /// <summary>Tầm tự tìm mục tiêu (acquireRange, m). Cương Thi theo xey1: 500wc3.</summary>
    public double AcquireRange { get; init; } = 500 / 64.0;
}

public static partial class CuongThiData
{
    public static CuongThiType? ByTier(int tier) => Types.FirstOrDefault(t => t.Tier == tier);
    public static CuongThiType? ByUnit(string unitId) => Types.FirstOrDefault(t => t.UnitId == unitId) ?? Extras.FirstOrDefault(t => t.UnitId == unitId);

    /// <summary>Thú không có Thi Phù (bậc 0): Oán Hồn (n003, Tà Linh Đại Pháp) và Địa Ngục Thi Vương (n08Y, Vô Thiên Ma Công). Số liệu từ unit-types.</summary>
    public static readonly CuongThiType[] Extras =
    {
        new(0, "n003", "[ Thi ] Oán Hồn", 0, 0, 0, 2, 0, 0, "war3mapImported/cuongthi_oanhon.glb", 1, 300 / 64.0, 2, 320, 31 / 64.0),
        new(0, "n08Y", "Địa Ngục Thi Vương", 0, 0, 0, 2, 0, 0, "war3mapImported/NDTH_quyvuongnew.glb", 1.2, 100 / 64.0, 0.5, 522, 31 / 64.0) { AcquireRange = 1500 / 64.0 },
    };

    /// <summary>z1d Phong Ma Tà Chú: xác (đơn vị gốc) → bậc Thi Phù, cần cấp chiêu ô 14 hoặc tầng Mật Tịch Cao Cấp (rl).</summary>
    public static readonly (string Unit, int Tier, int MinLevel, int MinRl)[] SealTiers =
    {
        ("n082", 1, 1, 0), ("n083", 2, 1, 0), ("n03X", 3, 2, 0), ("n084", 5, 2, 0), ("n085", 6, 3, 0), ("n086", 7, 3, 0),
        ("n087", 8, 4, 0), ("n089", 9, 5, 0), ("n03A", 10, 6, 0), ("n08B", 11, 7, 0), ("n054", 12, 8, 0), ("n08D", 13, 9, 0),
        ("n08F", 14, 10, 0), ("n0C4", 15, 0, 2), ("n0B4", 16, 0, 4), ("n0B5", 17, 0, 6), ("n0C5", 18, 0, 8), ("n0C6", 19, 0, 10),
    };
    public static CuongThiType? ByThiPhuItem(int jassItem) => Types.FirstOrDefault(t => t.ThiPhuItem == jassItem);
}

/// <summary>Thi thể nằm trên đất (Thi Phù gọi ra), chờ Ngự Thi Thuật hồi sinh.</summary>
public sealed class Corpse
{
    public string Id { get; init; } = "";
    public string OwnerId { get; init; } = "";
    public string UnitId { get; init; } = "";
    public string Name { get; init; } = "";
    public double X { get; init; }
    public double Z { get; init; }
    public double Remaining { get; set; }
    /// <summary>Hướng xác nằm: theo con thú lúc chết, hoặc theo người đặt Thi Phù.</summary>
    public double FacingDeg { get; init; }
    /// <summary>Xác của chính Cương Thi đã chết (có IG6y): Phong Ma Tà Chú cho Thi Phù cùng bậc với tỉ lệ 10 × rl.</summary>
    public bool FromPet { get; init; }
}

/// <summary>Ngự Thi Thuật (zmO/zmm/zmB): hồi sinh thi thể của bản thân trong bán kính thành Cương Thi.</summary>
public sealed class RaiseCorpseDef
{
    /// <summary>Bán kính tìm thi thể quanh điểm thi triển (vtkaq: 200 wc3).</summary>
    public double Radius { get; set; } = 3.125;
    /// <summary>Hệ số chỉ số = StatBase + StatPerLevel × cấp chiêu (zmB: .9 + .1 × cấp).</summary>
    public double StatBase { get; set; } = 0.9;
    public double StatPerLevel { get; set; } = 0.1;
    public string PetKind { get; set; } = "cuong_thi";
    /// <summary>Mật tịch (zmB): máu ×(1+qd ô 2), công kích gốc ×(1+qo ô 2), phòng ngoại/nội ×(1+qd ô 6).</summary>
    public double HpMult { get; set; } = 1;
    public double DamageMult { get; set; } = 1;
    public double DefenseMult { get; set; } = 1;
}

/// <summary>Thi Bộc Thuật (tl467): thú của mình có máu ≤ MaxHpPct% thì nổ tại chỗ, gây (ScaleBase + ScalePerLevel × L) × công kích gốc
/// lên kẻ địch trong Radius, thú biến mất, và các effect sát thương còn lại của chiêu nhân ThenDamageMult.</summary>
public sealed class PetDetonateDef
{
    public string PetKind { get; set; } = "cuong_thi";
    public double MaxHpPct { get; set; } = 20;
    public double Radius { get; set; } = 250 / 64.0;
    public double ScaleBase { get; set; } = 7;
    public double ScalePerLevel { get; set; } = 3;
    public DamageKind DamageKind { get; set; } = DamageKind.Physical;
    /// <summary>tl467 VrK(...,fZ): hệ của vụ nổ (null = hệ người thi triển).</summary>
    public ElementType? Element { get; set; }
    public double ThenDamageMult { get; set; } = 2;
}

/// <summary>Triệu hồi thú riêng (zBS Oán Hồn, znB Địa Ngục Thi Vương) tại ForwardWc3 trước mặt người thi triển.</summary>
public sealed class SummonPetDef
{
    public string UnitId { get; set; } = "";
    public string PetKind { get; set; } = "cuong_thi";
    /// <summary>Chỉ một thú loại PetKind: đã có thì báo "Cương thi đang được triệu hồi!" (zB7).</summary>
    public bool Unique { get; set; } = true;
    public double ForwardWc3 { get; set; } = 200;
    public double HpFlat { get; set; } = 10000;
    public double HpPerLevel { get; set; }
    public double DefBase { get; set; }
    public double DefPerLevel { get; set; }
    /// <summary>0 = không hết hạn.</summary>
    public double Lifetime { get; set; }
    public bool Invulnerable { get; set; }
    public bool ControlImmune { get; set; }
    /// <summary>Chủ chết thì thú biến mất ngay (ihs3 của Địa Ngục Thi Vương: VjQ(V2J)).</summary>
    public bool DiesWithOwner { get; set; }
    /// <summary>Mật tịch: máu ×HpMult (zBS qd ô 10), sát thương đòn ×AttackMult (zcg qd ô 10, tB0c qo ô 13).
    /// tB0c W9 ô 13 tính bán kính To nhưng GroupEnumUnitsInRange vẫn dùng 150 nên không có tác dụng.</summary>
    public double HpMult { get; set; } = 1;
    public double AttackMult { get; set; } = 1;
    /// <summary>zcg/qG7sb uO ô 10: đợt đầu của một đòn gây độc (AttackPoisonScale × Nội công + Độc sát) mỗi 1s trong AttackPoisonTicks giây
    /// lên mọi kẻ trúng, rồi chờ AttackPoisonCooldown giây.</summary>
    public double AttackPoisonScale { get; set; }
    public int AttackPoisonTicks { get; set; } = 5;
    public double AttackPoisonCooldown { get; set; } = 5;
}

/// <summary>Phong Ma Tà Chú (qCemb/z1d): phong ấn xác trong bán kính thành Thi Phù.</summary>
public sealed class SealCorpseDef
{
    public double Radius { get; set; } = 200 / 64.0;
}

/// <summary>Trị Tà Linh (Vạn Độc Tâm Pháp): (Base + PerLevel × cấp) × Thân pháp.</summary>
public sealed class TaLinhDef
{
    public double Base { get; set; } = 5;
    public double PerLevel { get; set; } = 1;
}

/// <summary>Chỉ số bị động cộng cho thú triệu hồi của chủ (vd. Tạp Thi Tà Khí: Cương Thi miễn dịch .08 + .02L).</summary>
public sealed class PetModDef
{
    public string PetKind { get; set; } = "cuong_thi";
    public StatKey Stat { get; set; }
    public double Base { get; set; }
    public double PerLevel { get; set; }
}

public static class CuongThiRules
{
    /// <summary>Thời gian thi thể nằm lại (mặc định WC3: thịt 2s + xương 88s).</summary>
    public const double CorpseSeconds = 90;

    /// <summary>Xác quái thường chỉ đủ diễn hoạt cảnh ngã (map gốc dọn xác bằng zzm82).</summary>
    public const double MobCorpseSeconds = 1.6;

    /// <summary>Số giây xác quái nằm lại sau khi chết: boss có Tạo Thi Phù (T6aG) được zzm82 chừa ra nên đủ CorpseSeconds.</summary>
    public static double CorpseSecondsAfterDeath(string rawUnitId)
        => CuongThiData.SealTiers.Any(t => t.Unit == rawUnitId) ? CorpseSeconds : MobCorpseSeconds;

    public const double HpUnit = 10000;

    public static double TaLinh(CombatEntity e)
    {
        double factor = 0;
        if (e.SkillCatalog == null) return 0;
        foreach (var (id, lv) in e.SkillLevels)
            if (lv > 0 && e.SkillCatalog.TryGetValue(id, out var sk) && sk.TaLinh is { } t) factor += t.Base + t.PerLevel * lv;
        return Math.Floor(factor * e.GetEffectiveStats().ThanPhapTotal);
    }

    /// <summary>Dựng thực thể Cương Thi theo zmB (mật tịch qua def.HpMult/DamageMult/DefenseMult).</summary>
    public static CombatEntity Build(CuongThiType t, CombatEntity owner, int level, string id, RaiseCorpseDef? def = null)
    {
        double k = 0.9 + 0.1 * level;
        def ??= new RaiseCorpseDef();
        var stats = new CombatStats
        {
            MaxHp = Math.Floor(t.HpUnits * HpUnit * k * def.HpMult),
            NgoaiCong = Math.Floor(t.Damage * k * def.DamageMult),
            NgoaiPhong = t.NgoaiPhong * k * def.DefenseMult,
            NoiPhong = t.NoiPhong * k * def.DefenseMult,
            BaseAttackCooldown = t.AttackCooldown,
            TocChay = t.MoveSpeed,
        };
        return new CombatEntity
        {
            Id = id, Name = t.Name, UnitTypeId = t.UnitId, Team = owner.Team, OwnerId = owner.Id, IsSummon = true,
            PetKind = "cuong_thi", LifetimeRemaining = double.PositiveInfinity, Level = owner.Level,
            CollisionRadius = t.CollisionRadius, BaseStats = stats, CurrentHp = stats.MaxHp,
            X = owner.X, Z = owner.Z, FacingDeg = owner.FacingDeg,
        };
    }

    /// <summary>Cộng chỉ số bị động của chủ cho thú (PetMods của các kỹ năng chủ đã học).</summary>
    public static void ApplyOwnerPetMods(CombatEntity pet, CombatEntity owner)
    {
        if (owner.SkillCatalog == null) return;
        foreach (var (id, lv) in owner.SkillLevels)
        {
            if (lv <= 0 || !owner.SkillCatalog.TryGetValue(id, out var sk)) continue;
            foreach (var m in sk.PetMods.Where(m => m.PetKind == pet.PetKind))
                pet.ExternalModifiers.Add(new StatModifier($"pet_{id}", m.Stat, m.Base + m.PerLevel * lv));
        }
    }
}
