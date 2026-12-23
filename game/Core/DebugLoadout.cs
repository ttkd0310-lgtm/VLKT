using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Builds and applies the Level 100 Debug Test loadout for any sect and branch:
/// - Level 100, CS4, full progression & potentials
/// - All sect & branch skills maxed to their MaxLevel (including Trấn Phái)
/// - Full essential equipment auto-equipped (+10 & socketed) + consumables/gems/materials in bag
/// </summary>
public static class DebugLoadout
{
    public const int DebugLevel = 100;
    public const int DebugChuyenSinh = 4;
    public const int DebugEnhanceLevel = 10;

    public static bool ApplyDebugLevel100(
        CombatEntity entity,
        Inventory inventory,
        ProgressionState progression,
        ContentDatabase content,
        string sectId,
        string? branchId,
        out string summary)
    {
        if (content.Sects.Count == 0)
        {
            summary = "Không có dữ liệu môn phái.";
            return false;
        }

        if (!content.Sects.TryGetValue(sectId, out var sect))
            sect = content.Sects.Values.First();

        var branch = (!string.IsNullOrEmpty(branchId)
            ? sect.Branches.FirstOrDefault(b => b.Id.Equals(branchId, StringComparison.OrdinalIgnoreCase))
            : null) ?? sect.Branches.FirstOrDefault();

        string resolvedBranchId = branch?.Id ?? "";
        DamageKind primaryDamage = branch?.PrimaryDamageKind ?? DamageKind.Physical;

        // 1. Progression (Level 100, CS4, Hoa Canh, Kinh Mach, Kim Xa)
        progression.ChuyenSinh = DebugChuyenSinh;
        progression.CsPath = primaryDamage switch
        {
            DamageKind.Internal => ChuyenSinhPath.Phung,
            DamageKind.Poison => ChuyenSinhPath.Ho,
            _ => ChuyenSinhPath.Long
        };
        progression.HoaCanhLevel = 3;
        progression.HoaCanhMeridian = 0;
        progression.HoaCanhExp = 50000;
        progression.Acupoints.Clear();
        progression.KinhMachPoints = 48;
        progression.TotalKinhMachPointsEarned = 48;
        progression.KhiHaiCap = 2_000_000;
        progression.DanDienChanKhi = 500_000; // Võ Tướng (tầng 2)
        progression.DanDienRealm = KinhMachCatalog.ComputeDanDienRealm(progression.DanDienChanKhi);
        progression.KimXaTier = 6;
        progression.ChanKhi = 1_500_000;
        progression.SuMonPoints = 5000;

        // 2. Entity identity, level, potentials, and base combat stats
        entity.SectId = sect.Id;
        entity.Branch = resolvedBranchId;
        entity.Level = DebugLevel;
        entity.Exp = 0;
        entity.ChuyenSinh = DebugChuyenSinh;
        entity.SkillPoints = 99;
        entity.Potentials = new PotentialStats
        {
            SucManh = 200,
            NoiCong = 200,
            ThanPhap = 150,
            GanCot = 200,
            UnspentPoints = 200
        };
        entity.BaseStats = new CombatStats
        {
            MaxHp = 45000,
            MaxMp = 4000,
            NgoaiCong = 2800,
            NoiKich = 2800,
            NgoaiPhong = 140,
            NoiPhong = 130,
            PhaDichPct = 0.35,
            VoCuPct = 0.25,
            BaoKich = 260,   // thang thô: ≈30% trước phòng bạo
            ChinhXac = 100,
            Element = sect.Element,
            TocChay = JassCombatCurves.HeroBaseMoveSpeed
        };

        // 3. Max ALL skills for this branch (tránh nạp nhầm bị động của nhánh khác cùng phái)
        entity.SkillLevels.Clear();
        entity.SkillCooldowns.Clear();
        entity.MatTichTier = 2;
        entity.MatTichCaoCapLevel = 10;
        progression.MatTichTier = 2;
        progression.MatTichLevel = 100;
        // Debug: sở hữu đủ 12 yếu quyết Cao Cấp (khảm vào ô qua cửa sổ Mật Tịch).
        for (int yq = 1; yq <= 12; yq++)
        {
            if (!progression.Repeatable.YeuQuyet.Contains(yq)) progression.Repeatable.YeuQuyet.Add(yq);
            if (!progression.YeuQuyetCaoCap.Contains(yq)) progression.YeuQuyetCaoCap.Add(yq);
        }

        if (branch != null && branch.SkillIds.Count > 0)
        {
            foreach (var sid in branch.SkillIds)
            {
                int maxLv = content.Skills.TryGetValue(sid, out var skDef) ? skDef.MaxLevel : 10;
                entity.SkillLevels[sid] = maxLv;
            }
            string khinhCongId = $"{sect.Id}_c";
            if (!entity.SkillLevels.ContainsKey(khinhCongId) && content.Skills.TryGetValue(khinhCongId, out var kc))
                entity.SkillLevels[khinhCongId] = kc.MaxLevel;
        }
        else
        {
            var sectSkills = content.Skills.Values.Where(s => s.SectId == sect.Id).ToList();
            foreach (var sk in sectSkills)
                entity.SkillLevels[sk.Id] = sk.MaxLevel;
        }

        // 4. Full essential items: currencies, equipped gear (+10 + gems), and bag consumables/materials
        inventory.Equipped.Clear();
        inventory.Bag.Clear();
        inventory.Silver = 0;
        inventory.Gold = 10000;
        inventory.AddSilver(100000);

        string primaryGemId = primaryDamage == DamageKind.Internal ? "gem_lam_1" : "gem_hong_1";
        string[] equipItemIds =
        {
            "wpn_tang_kiem",
            "arm_tang_kiem",
            "kimxa_cloak_6",
            "kimxa_boots_6",
            "kimxa_badge_6"
        };

        foreach (var itemId in equipItemIds)
        {
            if (!content.Items.TryGetValue(itemId, out var def) || def.Slot == EquipSlot.None) continue;
            var inst = new ItemInstance
            {
                ItemId = def.Id,
                Quantity = 1,
                EnhanceLevel = def.Slot == EquipSlot.Mount ? 0 : DebugEnhanceLevel
            };
            if (def.MaxSockets > 0 && content.Items.ContainsKey(primaryGemId))
            {
                for (int i = 0; i < def.MaxSockets; i++)
                    inst.SocketedGems.Add(primaryGemId);
            }
            inventory.Equipped[def.Slot] = inst;
        }

        // Essential consumables, spare gems, and progression/crafting materials in bag
        (string id, int qty)[] bagItems =
        {
            ("pot_hp_1", 99),
            ("pot_mp_1", 99),
            ("gem_hong_1", 10),
            ("gem_lam_1", 10),
            ("mat_linh_phach", 20),
            ("mat_tay_tam_1", 20),
            ("mat_luyen_lo_1", 20),
            ("km_dong_nhan", 10),
            ("km_ngan_nhan", 10),
            ("km_kim_nhan", 10),
            ("km_huyen_hoang_dan", 5),
            // Vật phẩm chiêu tiêu hao (Bao Tên, Thiên Phật Châu, Phá Ma Chú, Cơ Quan).
            ("orig_12_bao_ten", 99),
            ("orig_10_thien_phat_chau", 99),
            ("orig_11_pha_ma_chu", 99),
            ("orig_13_co_quan", 99)
        };
        foreach (var (id, qty) in bagItems)
        {
            if (content.Items.ContainsKey(id))
                inventory.AddItem(id, qty, stackable: true);
        }
        // Cổ Mẫu: 99 mỗi loại Cổ để thử chiêu Cổ Sư; vài nguyên liệu cho ăn (Đuôi Thỏ, Thiên Tửu).
        foreach (var k in CoMauRules.DisplayOrder) progression.CoMau.Add(k, Math.Max(0, 99 - progression.CoMau.Count(k)));
        foreach (var feed in new[] { "map_item_12", "map_item_13" })
            if (content.Items.ContainsKey(feed)) inventory.AddItem(feed, 20, stackable: true);
        // Thú cưỡi để trong túi, không trang bị sẵn: cưỡi sẵn (+320) đẩy tốc chạy lên trần 840, gấp 3 tốc đi bộ gốc 280.
        if (content.Items.ContainsKey("mount_tuyet_anh"))
            inventory.AddItem("mount_tuyet_anh", 1, stackable: false);

        // 5. Recompute external modifiers and restore HP/MP to full
        entity.ExternalModifiers.Clear();
        entity.ExternalModifiers.AddRange(inventory.CollectEquipmentModifiers(content.Items, content.Sets, entity));
        entity.ExternalModifiers.AddRange(progression.GetProgressionModifiers(entity.SectId, entity.Branch));
        entity.BaseStats.IsMounted = inventory.Equipped.ContainsKey(EquipSlot.Mount);

        var eff = entity.GetEffectiveStats();
        entity.CurrentHp = eff.MaxHp;
        entity.CurrentMp = eff.MaxMp;

        string branchName = branch?.Name ?? resolvedBranchId;
        summary = $"[Debug Lv.{DebugLevel}] Đã chọn {sect.Name} — {branchName}: Full {inventory.Equipped.Count} trang bị (+{DebugEnhanceLevel}), đầy đủ vật phẩm & Max {entity.SkillLevels.Count} kỹ năng (Lv.10 + Trấn Phái)!";
        return true;
    }
}
