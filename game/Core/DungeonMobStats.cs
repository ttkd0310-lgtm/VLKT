using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>Chỉnh riêng cho một loại quái phụ bản, cộng trước khi nâng bậc (zKK) rồi nhân giáp sau khi nâng bậc.</summary>
public sealed class DungeonUnitAdjust
{
    public double Dodge { get; set; }
    public double CritDefense { get; set; }
    public double CritDamageReduction { get; set; }
    public double PoisonResist { get; set; }
    public double PhysArmorMul { get; set; } = 1;
    public double InternalArmorMul { get; set; } = 1;
    /// <summary>Bậc gốc và độ lệch bậc đích riêng của loại này (Cổ Đỉnh: z8h(0, CS - 1)).</summary>
    public int? BaseChuyenSinh { get; set; }
    public int TierOffset { get; set; }
}

/// <summary>Chỉ số quái và boss phụ bản theo hai hàm nâng bậc của map gốc: z8h (quái) và z8T (boss).</summary>
public static class DungeonMobStats
{
    /// <summary>Công vật lý còn lại của quái nội công sau khi chuyển công sang EF.</summary>
    private const double InternalMobPhysicalAttack = 10;

    /// <summary>Quái không nằm trong danh mục: chỉ số khởi điểm tạm để ải vẫn chạy được.</summary>
    private static readonly MobCatalogEntry Unknown = new() { MaxHp = 4500, Attack = 85, NgoaiPhong = 25, NoiPhong = 25 };

    /// <summary>Bậc chuyển sinh ghi trên quái sau z8h (c8).</summary>
    public static int MobTier(DungeonDefinition def, DungeonStageDef stage, int dungeonCs, string unitId = "")
    {
        var (from, to) = MobTiers(def, stage, dungeonCs, unitId);
        return Math.Max(from, to);
    }

    private static (int from, int to) MobTiers(DungeonDefinition def, DungeonStageDef stage, int dungeonCs, string unitId)
    {
        var adjust = def.UnitAdjust?.GetValueOrDefault(unitId);
        return (adjust?.BaseChuyenSinh ?? def.MobBaseChuyenSinh, (stage.MobChuyenSinh ?? dungeonCs) + (adjust?.TierOffset ?? 0));
    }

    /// <summary>Bậc chuyển sinh của boss sau z8T.</summary>
    public static int BossTier(MobCatalogEntry? cat, DungeonStageDef stage, int dungeonCs)
        => Math.Max(cat?.ChuyenSinh ?? 0, stage.BossChuyenSinh ?? dungeonCs);

    /// <summary>z8h(quái, ch, c3), sau phần tăng theo ải (zKK, zXa).</summary>
    public static CombatStats BuildMob(MobCatalogEntry? entry, DungeonDefinition def, DungeonStageDef stage, int dungeonCs,
        bool stationary, ElementType element)
    {
        var cat = entry ?? Unknown;
        // Tượng, cọc gỗ khai bằng zLS không đi qua z8h.
        bool scaled = !cat.IsStaticDummy;
        double hp = (stage.MobHp ?? cat.MaxHp) * stage.MobHpArmorMul;
        double armor = (cat.NgoaiPhong + stage.MobArmorBonus) * stage.MobHpArmorMul;
        double attack = stationary ? 0 : (stage.MobAttack ?? cat.Attack) * stage.MobAttackMul;
        bool isInternal = cat.IsInternalAttack && !stationary;

        var (ch, c3) = MobTiers(def, stage, dungeonCs, cat.UnitId);
        if (scaled && c3 > ch)
        {
            var (dHp, dArmor, dDamage) = CaoThuMonPhaiEvent.TierDelta(ch, c3);
            double mul = 1 + 0.1 * (c3 - ch);
            hp = Math.Floor(hp * mul + 0.1 * dHp);
            armor = armor * mul + 0.15 * dArmor;
            // zKK đã chuyển công của quái nội công sang EF trước z8h, nên z8h nâng từ phần vật lý còn 10.
            double raised = stage.MobInternalSplitFirst && isInternal ? InternalMobPhysicalAttack : attack;
            if (!stationary) attack = Math.Floor(raised * mul + 0.2 * dDamage);
        }

        var adjust = def.UnitAdjust?.GetValueOrDefault(cat.UnitId);
        var s = new CombatStats
        {
            MaxHp = hp,
            NgoaiCong = isInternal ? InternalMobPhysicalAttack : attack,
            NoiKich = isInternal ? attack : 0,
            NgoaiPhong = armor * (adjust?.PhysArmorMul ?? 1),
            NoiPhong = armor * (adjust?.InternalArmorMul ?? 1),
            Element = element,
            BaseAttackCooldown = cat.AttackCooldown > 0 ? cat.AttackCooldown : 1.35,
            TocChay = stationary ? 0 : cat.MoveSpeed
        }.WithJassMobStats(cat.RawLevel, Math.Max(ch, c3), isBoss: false, scaled: true);
        if (adjust == null) return s;
        s.NeTranh += adjust.Dodge;
        s.PhongThuBaoKich += adjust.CritDefense;
        s.GiamStBaoKichPct += adjust.CritDamageReduction;
        s.KhangDocPct += adjust.PoisonResist;
        return s;
    }

    /// <summary>z8T(boss, c3): chỉ số zLS cộng chênh lệch bảng khi c3 lớn hơn bậc gốc của boss.</summary>
    public static CombatStats BuildBoss(MobCatalogEntry cat, int targetCs, ElementType element)
    {
        var (dHp, dArmor, dDamage) = CaoThuMonPhaiEvent.TierDelta(cat.ChuyenSinh, targetCs);
        double attack = cat.Attack + dDamage;
        return new CombatStats
        {
            MaxHp = cat.MaxHp + dHp,
            NgoaiCong = cat.IsInternalAttack ? InternalMobPhysicalAttack : attack,
            NoiKich = cat.IsInternalAttack ? attack : 0,
            NgoaiPhong = cat.NgoaiPhong + dArmor,
            NoiPhong = cat.NoiPhong + dArmor,
            Element = element,
            BaseAttackCooldown = cat.AttackCooldown > 0 ? cat.AttackCooldown : 1.35,
            TocChay = cat.MoveSpeed
        }.WithJassMobStats(cat.RawLevel, Math.Max(cat.ChuyenSinh, targetCs), isBoss: true, scaled: true,
            baseChuyenSinh: cat.ChuyenSinh, bossBase: cat.JassCombatStats);
    }
}

public sealed partial class DungeonStageDef
{
    /// <summary>Bậc nâng quái cố định của ải (Yến Tiệc: đợt + 1; Quỷ Môn, Tần Lăng: 0). Rỗng = bậc phụ bản.</summary>
    public int? MobChuyenSinh { get; set; }
    /// <summary>Bậc nâng boss cố định của ải (Yêu Tháp: tầng + 1; 0 = giữ chỉ số gốc). Rỗng = bậc phụ bản.</summary>
    public int? BossChuyenSinh { get; set; }
    /// <summary>Máu, công đặt thẳng trước khi nâng bậc (Sát Thủ Đường zXa).</summary>
    public double? MobHp { get; set; }
    public double? MobAttack { get; set; }
    public double MobArmorBonus { get; set; }
    /// <summary>Hệ số theo ải nhân trước khi nâng bậc (Thái Hư zKK).</summary>
    public double MobHpArmorMul { get; set; } = 1;
    public double MobAttackMul { get; set; } = 1;
    /// <summary>Quái nội công đã tách công sang EF trước khi nâng bậc (Thái Hư zKK).</summary>
    public bool MobInternalSplitFirst { get; set; }
}

public sealed partial class DungeonDefinition
{
    /// <summary>Tham số ch của z8h: bậc mà chỉ số gốc của quái phụ bản này đã ứng với.</summary>
    public int MobBaseChuyenSinh { get; set; }
    public Dictionary<string, DungeonUnitAdjust>? UnitAdjust { get; set; }
}
