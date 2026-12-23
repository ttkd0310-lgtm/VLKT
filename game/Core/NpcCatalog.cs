using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public sealed class NpcMenuOptionDef
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class NpcOptionGridDef
{
    public int OptionId { get; set; }
    public string UnitId { get; set; } = "";
    public List<int> Slots { get; set; } = new();
    public string PointLabel { get; set; } = "";
    public string PointKey { get; set; } = "";
}

public sealed class ShopMaterialReq
{
    public string Name { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string ResourceKey { get; set; } = "";
    public int Qty { get; set; } = 1;
}

public sealed class NpcShopSlotDef
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public ItemRarity Rarity { get; set; } = ItemRarity.Common;
    public string IconPath { get; set; } = "";
    public string TooltipBbcode { get; set; } = "";
    public KimXaRule? KimXa { get; set; }
    public string ActionKind { get; set; } = "buy_item";
    public string TargetId { get; set; } = "";
    public bool UsesThaiHuRings => Id is >= 83 and <= 88 or >= 497 and <= 501 or >= 770 and <= 772;
    public bool RequireFreeSlot { get; set; }
    public Dictionary<string,string> UpgradeTargets { get; set; } = new();
    public bool PendingEquipmentOutput { get; set; }
    public string ActivityFlower { get; set; } = "";
    public string ActivityPill { get; set; } = "";
    public MatchReward? MatchReward { get; set; }
    public RebirthReward? RebirthReward { get; set; }
    public int RebirthTier { get; set; }
    public int ChanKhiCost { get; set; }
    public int RequiredDanhVong { get; set; }
    public int RequiredSuMonPoints { get; set; }
    public int TomeId { get; set; }
    /// <summary>zLg Fg: 7 = đủ 100 Mảnh Thú Cưỡi (Gt, không trừ), 8 = đã nhận mốc 100 Lưu Bút (SDX[2k+2]).</summary>
    public int MountFg { get; set; }
    public string DuplicateFragmentId { get; set; } = "";
    public int OutputQuantity { get; set; } = 1;
    /// <summary>Loại điểm nhận được khi đổi điểm (point_exchange); số lượng là OutputQuantity.</summary>
    public string PointOutput { get; set; } = "";
    public string OutputItemId { get; set; } = "";
    public int PriceGold { get; set; }
    public int PriceSilver { get; set; }
    public string PointType { get; set; } = "";
    public Dictionary<int, int> ExchangeLimits { get; set; } = new();
    public int CraftMinRebirth { get; set; }
    public int RequiredGuildLevel { get; set; }
    public string GuildBoost { get; set; } = "";
    public int PointCost { get; set; }
    public int ReqLevel { get; set; } = 1;
    public int ReqChuyenSinh { get; set; } = 0;
    public string RequiredSect { get; set; } = "";
    public string RequiredBranch { get; set; } = "";
    public string BranchLabel { get; set; } = "";
    public string ResourceOutput { get; set; } = "";
    public List<string> EligibleRingIds { get; set; } = new();
    public string ReqEquipmentName { get; set; } = "";
    public List<ShopMaterialReq> ReqMaterials { get; set; } = new();
    public List<string> SetBonusLines { get; set; } = new();
}

public sealed class NpcUnitBindingDef
{
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public int ShopType { get; set; } = 1; // 1 = Menu 1..6 dòng, 2 = Lưới 5x4 trực tiếp
    public List<int> MenuOptionIds { get; set; } = new();
    public List<int> DirectShopSlots { get; set; } = new();
    public string PointLabel { get; set; } = "";
    public string PointKey { get; set; } = "";
}

public sealed class NpcCatalogData
{
    public Dictionary<string, NpcMenuOptionDef> MenuOptions { get; set; } = new();
    public Dictionary<string, NpcOptionGridDef> OptionGrids { get; set; } = new();
    public Dictionary<string, NpcOptionGridDef> SectOptionGrids { get; set; } = new();
    public Dictionary<string, NpcShopSlotDef> ShopSlots { get; set; } = new();
    public Dictionary<string, NpcUnitBindingDef> NpcsByUnitId { get; set; } = new();

    public NpcUnitBindingDef? FindNpc(string? unitId, string? displayName = null)
    {
        if (!string.IsNullOrWhiteSpace(unitId) && NpcsByUnitId.TryGetValue(unitId, out var byId))
            return byId;

        if (!string.IsNullOrWhiteSpace(displayName))
        {
            string norm = displayName.Trim();
            foreach (var v in NpcsByUnitId.Values)
            {
                if (string.Equals(v.Name, norm, StringComparison.OrdinalIgnoreCase))
                    return v;
            }
            foreach (var v in NpcsByUnitId.Values)
            {
                if (norm.Contains(v.Name, StringComparison.OrdinalIgnoreCase) ||
                    v.Name.Contains(norm, StringComparison.OrdinalIgnoreCase))
                    return v;
            }
        }
        return null;
    }

    public NpcMenuOptionDef? GetMenuOption(int optionId)
        => MenuOptions.GetValueOrDefault(optionId.ToString());

    public NpcShopSlotDef? GetShopSlot(int slotId)
        => ShopSlots.GetValueOrDefault(slotId.ToString());

    public NpcOptionGridDef? GetOptionGrid(int optionId, string? unitId = null)
    {
        if (!string.IsNullOrWhiteSpace(unitId) &&
            SectOptionGrids.TryGetValue($"{optionId}:{unitId}", out var sectGrid))
            return sectGrid;
        return OptionGrids.GetValueOrDefault(optionId.ToString());
    }
}

public static class NpcShopLogic
{
    private static MapItemLink? BranchBook(CombatEntity entity, ContentDatabase db)
    {
        if (!db.Sects.TryGetValue(entity.SectId, out var sect) || !sect.Branches.Any(b => b.Id == entity.Branch))
        return null;
        // SzB is not contiguous after the first fifteen branches.
        int bookId = KinhMachCatalog.ResolveWc3SectIndex(entity.SectId, entity.Branch) switch
        {
            >= 1 and <= 15 and var branch => 225 + branch,
            16 => 417, 17 => 418, 18 => 479, 19 => 480, _ => 0
        };
        return db.Sandbox?.Links.FirstOrDefault(x => x.ItemId == bookId);
    }

    /// <summary>Đổi loại điểm này lấy loại điểm khác, không qua túi đồ.</summary>
    private static bool ExchangePoints(NpcShopSlotDef slot, ProgressionState prog, int qty, out string message)
    {
        long cost = (long)slot.PointCost * qty, gain = (long)slot.OutputQuantity * qty;
        if (qty <= 0 || qty > Inventory.MaxPurchaseBatch || cost <= 0 || gain <= 0)
        { message = "Số lượng không hợp lệ."; return false; }
        int have = prog.GetPoint(slot.PointType);
        if (have < cost)
        { message = $"Không đủ {PointDisplayName(slot.PointType)} (cần {cost:N0}, hiện có {have:N0})."; return false; }
        if (prog.GetPoint(slot.PointOutput) > int.MaxValue - gain)
        { message = "Không thể cộng thêm điểm."; return false; }
        prog.AddPoint(slot.PointType, -(int)cost);
        prog.AddPoint(slot.PointOutput, (int)gain);
        message = $"Nhận {gain:N0} {PointDisplayName(slot.PointOutput)}.";
        return true;
    }

    private static bool ExchangeHiepNghia(NpcShopSlotDef slot, CombatEntity entity, Inventory inv,
        ProgressionState prog, ContentDatabase db, int qty, out string message)
    {
        if (qty != 1 || slot.PointCost <= 0 || prog.HiepNghiaChiChung < slot.PointCost)
        { message = $"Không đủ yêu cầu Hiệp Nghĩa Chi Chứng: {prog.HiepNghiaChiChung}/{slot.PointCost}"; return false; }
        // z1i credits these balances directly, without a token in the bag.
        var (key, amount) = slot.Id switch
        {
            588 => ("tang_kiem", 9000), 589 => ("tu_quang", 15000),
            590 => ("cong_trang", 9000), 591 => ("su_mon", 6000), _ => ("", 0)
        };
        if (amount > 0)
        {
            if (prog.GetPoint(key) > int.MaxValue - amount)
            { message = "Không thể cộng thêm điểm."; return false; }
            prog.AddPoint(key, amount);
            message = $"Nhận {amount:N0} {PointDisplayName(key)}.";
        }
        else
        {
            if (slot.Id == 587)
            {
                if (!db.Sects.TryGetValue(entity.SectId,out var sect) || !sect.Branches.Any(b=>b.Id==entity.Branch))
                { message="Chưa xác định nhánh môn phái."; return false; }
                int branch=KinhMachCatalog.ResolveWc3SectIndex(entity.SectId,entity.Branch);
                int code=branch switch { 16=>0x1333, 17=>0x1334, 14 or 19=>0x1332,
                    15=>0x132B, 18=>0x1335, _=>0x1324+branch };
                if (!db.Items.TryGetValue($"map_equip_{code}",out var weapon) || !inv.AddItem(weapon.Id,1,false))
                { message="Không thể nhận vũ khí."; return false; }
                prog.HiepNghiaChiChung-=slot.PointCost;
                message=$"Nhận {weapon.Name}.";
                return true;
            }
            var id = slot.Id == 582 ? BranchBook(entity, db)?.RuntimeId : slot.OutputItemId;
            if (id == null || !db.Items.TryGetValue(id, out var item))
            { message = "Không xác định được vật phẩm đổi thưởng."; return false; }
            int count = slot.Id switch { 583 => 5, 585 => 100, 586 => 7, _ => 1 };
            if (inv.Bag.Any(x => x.ItemId == id && x.Quantity > int.MaxValue - count) || !inv.AddItem(id, count))
            { message = "Không thể nhận vật phẩm."; return false; }
            message = $"Nhận {count} {item.Name}.";
        }
        prog.HiepNghiaChiChung -= slot.PointCost;
        return true;
    }

    public static bool TryAdvanceTranPhaiBook(Inventory inv, ProgressionState prog, CombatEntity entity,
        ContentDatabase db, bool activate, out string message)
    {
        if (activate && prog.TranPhaiBookLevel > 0)
        { message = "Bạn đã sở hữu Bảo Điển Trấn Phái!"; return false; }
        if (!activate && prog.TranPhaiBookLevel <= 0)
        { message = "Cần kích hoạt Bảo Điển Trấn Phái trước!"; return false; }
        if (prog.TranPhaiBookLevel >= 10)
        { message = "Bảo Điển Trấn Phái đã đạt cấp tối đa!"; return false; }
        if (activate && (prog.ChuyenSinh < 4 || prog.SuMonPoints < 90000))
        { message = "Cần Chuyển Sinh 4 và 90.000 điểm sư môn!"; return false; }
        int cost = activate ? 1000 : 300;
        if (inv.Gold < cost)
        { message = $"Cần {cost:N0} vàng!"; return false; }
        var book = BranchBook(entity, db);
        if (book?.RuntimeId is not string id || !db.Items.ContainsKey(id))
        { message = "Thiếu dữ liệu Bảo Điển Trấn Phái!"; return false; }
        if (!inv.RemoveItem(id))
        { message = $"Cần mang theo {book.Name}!"; return false; }
        inv.Gold -= cost;
        prog.TranPhaiBookLevel++;
        message = $"Bảo Điển Trấn Phái đã đạt cấp {prog.TranPhaiBookLevel}!";
        return true;
    }

    public static string PointDisplayName(string pointType) => pointType switch
    {
        "tang_kiem" => "Tích lũy Tàng Kiếm",
        "cong_trang" => "Công trạng",
        "quan_cong" => "Quân công",
        "su_mon" => "Điểm Sư Môn",
        "hiep_nghia" => "Hiệp Nghĩa",
        "ngan_quy" => "Ngân quỹ",
        "hoat_bat" => "Hoạt bát",
        "moc_nhan" => "Tích lũy Mộc Nhân",
        "su_kien" => "Điểm sự kiện",
        "ngu_sac" => "Ngũ Sắc Chi Tinh",
        _ => "Tích lũy"
    };

    public static int ResourceCount(ProgressionState p, string key) => key == "military:3"
        ? p.MilitarySupplies.GetValueOrDefault(3) : p.CraftResources.GetValueOrDefault(key);

    public static int CountMatchingMaterial(Inventory inv, ShopMaterialReq req, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        int total = 0;
        foreach (var inst in inv.Bag)
        {
            if (IsMaterialMatch(inst, req, items))
                total += inst.Quantity;
        }
        return total;
    }

    public static bool IsMaterialMatch(ItemInstance inst, ShopMaterialReq req, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        if (!string.IsNullOrEmpty(req.ItemId) && string.Equals(inst.ItemId, req.ItemId, StringComparison.OrdinalIgnoreCase))
            return true;
        if (items.TryGetValue(inst.ItemId, out var def) && !string.IsNullOrWhiteSpace(req.Name))
        {
            if (string.Equals(def.Name.Trim(), req.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static ItemInstance? FindPrerequisite(Inventory inv, NpcShopSlotDef slot, IReadOnlyDictionary<string, ItemDefinition> items)
        => slot.UpgradeTargets.Count > 0 ? inv.Bag.FirstOrDefault(i=>i.Quantity==1 && slot.UpgradeTargets.ContainsKey(i.ItemId))
            : slot.EligibleRingIds.Count == 0 ? FindPrerequisiteEquipment(inv, slot.ReqEquipmentName, items)
            : inv.Bag.FirstOrDefault(i => (i.Quantity == 1 || (i.Quantity > 1 && i.EnhanceLevel == 0 && i.SocketedGems.Count == 0)) && slot.EligibleRingIds.Contains(i.ItemId));

    public static ItemInstance? FindPrerequisiteEquipment(Inventory inv, string reqEquipName, IReadOnlyDictionary<string, ItemDefinition> items)
    {
        if (string.IsNullOrWhiteSpace(reqEquipName)) return null;
        string needle = reqEquipName.Trim();
        foreach (var inst in inv.Bag)
        {
            if (items.TryGetValue(inst.ItemId, out var def) &&
                def.Slot != EquipSlot.None &&
                def.Name.Contains(needle, StringComparison.OrdinalIgnoreCase))
                return inst;
        }
        return null;
    }

    public static string OutputForBranch(NpcShopSlotDef slot, CombatEntity entity)
    {
        if (slot.Id is not (348 or >= 668 and <= 672 or 747)) return slot.OutputItemId;
        if (string.IsNullOrWhiteSpace(entity.SectId) || string.IsNullOrWhiteSpace(entity.Branch)) return "";
        int b2 = KinhMachCatalog.ResolveWc3SectIndex(entity.SectId, entity.Branch);
        int code = slot.Id switch
        {
            348 => 5412 + b2, // zC1
            747 => 7400 + b2,
            _ => 7900 + (b2 - 1) * 5 + slot.Id - 667
        };
        return $"map_equip_{code}";
    }

    public static bool TryPurchaseOrCraft(
        NpcShopSlotDef slot,
        CombatEntity entity,
        Inventory inv,
        ProgressionState prog,
        ContentDatabase content,
        int qty,
        out string message)
    {
        if (slot.Id is >= 378 and <= 389)
        {
            string? piece = content.Sandbox?.Links.SingleOrDefault(l => l.ItemId == YeuQuyetRules.TanQuyenMapItem)?.RuntimeId;
            if (piece == null) { message = "Không xác định được Yếu Quyết Tàn Quyển."; return false; }
            message = YeuQuyetRules.UpgradeWithInventory(prog, inv, piece, slot.Id - 377);
            if (message.Length != 0) return false;
            message = "Bạn đã nâng cấp Yếu Quyết Cao Cấp!";
            return true;
        }
        if (slot.ActionKind == "point_exchange")
            return ExchangePoints(slot, prog, qty, out message);
        if (slot.ActionKind == "guild_shop")
            return GuildShop.Buy(slot,inv,prog,content,qty,DateTimeOffset.UtcNow,out message);
        if (slot.ActionKind == "hiep_nghia_exchange")
            return ExchangeHiepNghia(slot, entity, inv, prog, content, qty, out message);
        if (slot.MatchReward is { } match) return match.Claim(prog,inv,content,qty,out message);
        if (slot.ActionKind == "activity_total")
            return RebirthReward.ClaimActivity(slot,prog,inv,content,qty,out message);
        if (slot.RebirthReward is { } reward)
            return reward.TryClaim(prog, inv, content, qty, out message);
        if (slot.Id is >= 395 and <= 398)
        {
            // z1A charges only after the first rebirth.
            int cost = prog.ChuyenSinh == 0 ? 0 : 100;
            if (qty != 1) { message = "Chỉ được chọn một hướng chuyển sinh."; return false; }
            if (inv.Gold < cost) { message = "Cần 100 vàng để đổi hướng chuyển sinh."; return false; }
            prog.CsPath = slot.Id switch
            {
                395 => ChuyenSinhPath.Long, 396 => ChuyenSinhPath.Phung,
                397 => ChuyenSinhPath.Ho, _ => ChuyenSinhPath.Quy
            };
            inv.Gold -= cost;
            message = $"Đã chọn hướng chuyển sinh: {slot.Title}." + (cost > 0 ? " (-100 vàng)" : "");
            return true;
        }
        if (slot.RebirthTier > 0)
        {
            if (qty != 1 || slot.RebirthTier != prog.ChuyenSinh + 1 || prog.CsPath == ChuyenSinhPath.None)
            { message = "Cần chọn hướng và chuyển sinh đúng thứ tự."; return false; }
            if (prog.DanhVong < slot.RequiredDanhVong || prog.SuMonPoints < slot.RequiredSuMonPoints)
            { message = $"Cần {slot.RequiredDanhVong:N0} danh vọng và {slot.RequiredSuMonPoints:N0} điểm sư môn."; return false; }
            if (slot.PriceGold <= 0 || slot.ChanKhiCost <= 0 || inv.Gold < slot.PriceGold || prog.ChanKhi < slot.ChanKhiCost)
            { message = $"Cần {slot.PriceGold:N0} vàng và {slot.ChanKhiCost:N0} chân khí."; return false; }
            var req = slot.ReqMaterials.Single();
            var book = inv.Bag.FirstOrDefault(x => x.ItemId == req.ItemId && x.Quantity > 0);
            if (book == null) { message = $"Thiếu {req.Name}."; return false; }
            if (!prog.TryChuyenSinh(entity, prog.CsPath, out message)) return false;
            inv.Gold -= slot.PriceGold;
            prog.ChanKhi -= slot.ChanKhiCost;
            if (--book.Quantity == 0) inv.Bag.Remove(book);
            message += $" (-{slot.PriceGold:N0} vàng, -{slot.ChanKhiCost:N0} chân khí, -1 {req.Name})";
            return true;
        }
        if (prog.ChuyenSinh < slot.CraftMinRebirth)
        { message = $"Cần đạt Chuyển Sinh {slot.CraftMinRebirth} để chế tạo."; return false; }
        if (slot.PendingEquipmentOutput)
        {
            message = "Chưa xác định được trang bị sau nâng cấp. Không trừ nguyên liệu.";
            return false;
        }
        if (slot.KimXa is { } rule) return rule.Execute(prog, inv, content, out message);
        if (slot.ActionKind == "military_exchange")
        {
            int resource = slot.Id - 29;
            int stock = prog.MilitarySupplies.GetValueOrDefault(resource);
            if (qty != 1 || resource is < 1 or > 3 || stock < 10)
            {
                message = "Số lượng tài nguyên không đủ!";
                return false;
            }
            if (prog.MilitaryExchanges >= slot.ExchangeLimits.GetValueOrDefault(prog.MilitaryRank) ||
                prog.CongTrang > int.MaxValue - 800 || prog.QuanCong > int.MaxValue - 2)
            {
                message = "Đã đạt giới hạn đổi tài nguyên của quân hàm hiện tại.";
                return false;
            }
            prog.MilitarySupplies[resource] = stock - 10;
            prog.MilitaryExchanges++;
            prog.AddPoint("cong_trang", 800);
            prog.AddPoint("quan_cong", 2);
            message = "Nhận 800 Công trạng và 2 Quân công.";
            return true;
        }
        if (prog.SuMonPoints < slot.RequiredSuMonPoints)
        {
            message = $"Cần đạt {slot.RequiredSuMonPoints:N0} điểm cống hiến sư môn.";
            return false;
        }
        if (slot.RequiredBranch.Length > 0 && (entity.SectId != slot.RequiredSect || entity.Branch != slot.RequiredBranch))
        {
            message = $"Yêu cầu nhánh {slot.BranchLabel}.";
            return false;
        }
        if (qty <= 0 || qty > Inventory.MaxPurchaseBatch || (long)qty * slot.PointCost > int.MaxValue)
        {
            message = "Số lượng không hợp lệ.";
            return false;
        }
        if (slot.MountFg == 7 && prog.Repeatable.MountShards < 100)
        {
            message = $"Không đủ Mảnh Thú Cưỡi: {prog.Repeatable.MountShards}/100";
            return false;
        }
        if (slot.MountFg == 8 && !prog.Repeatable.LuuButClaimed)
        {
            message = "Cần nhận thưởng mốc sự kiện 100 Lưu Bút.";
            return false;
        }
        bool isCraft = slot.ActionKind == "craft_upgrade";
        if (isCraft || slot.TomeId > 0) qty = 1;

        long needGold = (long)slot.PriceGold * qty;
        long needSilver = (long)slot.PriceSilver * qty;
        // zb0: danh hiệu Có Tiền Mới Vui hoàn trả 10% ngân lượng khi mua dược phẩm/đạo cụ.
        if (!isCraft && slot.TomeId == 0 && content.Items.GetValueOrDefault(slot.OutputItemId)?.IsConsumable == true)
        {
            needGold = TitleRules.ApplyRefund(prog, needGold);
            needSilver = TitleRules.ApplyRefund(prog, needSilver);
        }
        int needPoints = slot.PointCost * qty;

        if (needGold > 0 && inv.Gold < needGold)
        {
            message = $"Không đủ vàng (cần {needGold:N0} vàng, hiện có {inv.Gold:N0}).";
            return false;
        }
        if (needSilver > 0 && !inv.CanAffordSilver(needSilver, reserveGold: needGold))
        {
            message = $"Không đủ ngân lượng (cần {needSilver:N0} bạc, hiện có {inv.Silver:N0} bạc + {Math.Max(0, inv.Gold - needGold):N0} vàng bù).";
            return false;
        }
        if (needPoints > 0 && !string.IsNullOrEmpty(slot.PointType))
        {
            int curPts = prog.GetPoint(slot.PointType);
            if (curPts < needPoints)
            {
                message = $"Không đủ {PointDisplayName(slot.PointType)} (cần {needPoints:N0}, hiện có {curPts:N0}).";
                return false;
            }
        }

        // Kiểm tra trang bị tiền đề (ví dụ: Trang bị Thiên Chi Tàng Kiếm)
        ItemInstance? prereqEquip = null;
        if (!string.IsNullOrWhiteSpace(slot.ReqEquipmentName))
        {
            prereqEquip = FindPrerequisite(inv, slot, content.Items);
            if (prereqEquip == null)
            {
                if (slot.UpgradeTargets.Count>0 && content.Sandbox is { } sandbox && inv.Bag.Any(item =>
                    sandbox.LegacyGear.TryGetValue(item.ItemId,out var choices) && choices.Any(slot.UpgradeTargets.ContainsKey)))
                {
                    message="Không xác định được biến thể hoặc số lượng trang bị cũ. Đã giữ nguyên trang bị và nguyên liệu.";
                    return false;
                }
                message = $"Cần mang theo trong hành trang: Trang bị {slot.ReqEquipmentName}.";
                return false;
            }
        }

        // Reserve ingredients without touching inventory. Never spend a prerequisite twice.
        var bagCosts = new Dictionary<ItemInstance, int>();
        var resources = new Dictionary<string, int>();
        foreach (var mat in slot.ReqMaterials)
        {
            long need = (long)mat.Qty * qty;
            if (need <= 0 || need > int.MaxValue) { message = "Số lượng không hợp lệ."; return false; }
            // SSr counters are separate from the bag. Retain legacy bag rings as fallback.
            if (slot.UsesThaiHuRings)
            {
                string key="bat-quai:"+mat.ItemId;
                int reserved=resources.GetValueOrDefault(key);
                int available=ResourceCount(prog,key)-reserved;
                if (available>0)
                {
                    int take=(int)Math.Min(need,available);
                    resources[key]=reserved+take;
                    need-=take;
                    if (need==0) continue;
                }
            }
            if (mat.ResourceKey.Length > 0)
            {
                long total = need + resources.GetValueOrDefault(mat.ResourceKey);
                if (ResourceCount(prog, mat.ResourceKey) < total)
                { message = $"Thiếu nguyên liệu: {mat.Name} (cần {total})."; return false; }
                resources[mat.ResourceKey] = (int)total;
                continue;
            }
            for (int i = inv.Bag.Count - 1; i >= 0 && need > 0; --i)
            {
                var stack = inv.Bag[i];
                if (stack == prereqEquip || !IsMaterialMatch(stack, mat, content.Items)) continue;
                int used = bagCosts.GetValueOrDefault(stack);
                int take = Math.Min((int)need, stack.Quantity - used);
                if (take <= 0) continue;
                bagCosts[stack] = used + take;
                need -= take;
            }
            if (need > 0) { message = $"Thiếu nguyên liệu: {mat.Name} (thiếu {need})."; return false; }
        }
        // z0z: cuốn chưa có (hoặc Lăng Ba Vi Bộ chưa cấp 10) thì hấp thụ, còn lại trả Tier(c8) Mảnh Mật Tịch mỗi lần.
        bool unlock = slot.TomeId > 0 && (!JianghuTomeRules.Owns(prog, slot.TomeId)
            || slot.TomeId == JianghuTomeRules.LangBaVuBo && JianghuTomeRules.Level(prog, slot.TomeId) < JianghuTomeRules.MaxLevel);
        string outputId = slot.TomeId > 0 ? slot.DuplicateFragmentId : OutputForBranch(slot, entity);
        if (slot.UpgradeTargets.Count > 0)
        {
            if (prereqEquip == null || !slot.UpgradeTargets.TryGetValue(prereqEquip.ItemId,out var target) ||
                !content.Items.TryGetValue(target,out var next) || next.Slot==EquipSlot.None ||
                next.Slot!=content.Items[prereqEquip.ItemId].Slot || prereqEquip.SocketedGems.Count>next.MaxSockets)
            { message="Không thể chuyển trang bị. Không trừ nguyên liệu."; return false; }
            outputId=target;
        }
        if (slot.ResourceOutput.Length > 0)
        {
            if (ResourceCount(prog, slot.ResourceOutput) == int.MaxValue)
            { message = "Kho nguyên liệu đầy."; return false; }
        }
        else if (!content.Items.ContainsKey(outputId))
        { message = $"Không tìm thấy vật phẩm đầu ra cho {slot.Title}."; return false; }
        ItemDefinition? outDef = content.Items.GetValueOrDefault(outputId);
        // zKL, zK5, zKQ, zKj and zKe pass both socket fields to zok.
        bool keepSockets = slot.EligibleRingIds.Count > 0 || outDef?.Rank != null;
        if (keepSockets && prereqEquip != null &&
            (prereqEquip.SocketedGems.Count > outDef!.MaxSockets ||
             (prereqEquip.Quantity != 1 && (prereqEquip.EnhanceLevel > 0 || prereqEquip.SocketedGems.Count > 0))))
        {
            message = "Không thể chuyển nguyên trạng trang bị. Đã giữ nguyên nguyên liệu.";
            return false;
        }
        bool stackable = outDef?.Slot == EquipSlot.None;
        if (slot.OutputQuantity < 1 || (slot.OutputQuantity != 1 && (!stackable || slot.ActionKind != "buy_item")) ||
            qty > int.MaxValue / slot.OutputQuantity)
        { message = "Số lượng vật phẩm không hợp lệ."; return false; }
        int delivered = slot.TomeId > 0 ? JianghuTomeRules.Tier(slot.TomeId) : qty * slot.OutputQuantity;
        var merge = stackable ? inv.Bag.FirstOrDefault(i => i.ItemId == outputId && i.EnhanceLevel == 0
            && i.SocketedGems.Count == 0 && i.Quantity > bagCosts.GetValueOrDefault(i)) : null;
        if (!unlock && merge != null && merge.Quantity - bagCosts.GetValueOrDefault(merge) > int.MaxValue - delivered)
        { message = "Số lượng vật phẩm vượt giới hạn chồng."; return false; }

        // Trừ tài nguyên
        if (needGold > 0) inv.Gold -= needGold;
        if (needSilver > 0) inv.TrySpendSilver(needSilver);
        // Công trạng trong bản gốc là ngưỡng đạt cấp (không trừ), các loại tích lũy/quân công/hiệp nghĩa thì trừ
        if (needPoints > 0 && !string.IsNullOrEmpty(slot.PointType) && slot.PointType != "cong_trang")
            prog.TrySpendPoint(slot.PointType, needPoints);

        foreach (var (key, cost) in resources)
        {
            if (key == "military:3") prog.MilitarySupplies[3] -= cost;
            else prog.CraftResources[key] -= cost;
        }
        foreach (var (stack, cost) in bagCosts)
        {
            stack.Quantity -= cost;
            if (stack.Quantity == 0) inv.Bag.Remove(stack);
        }
        if (slot.ResourceOutput.Length > 0)
        {
            prog.CraftResources[slot.ResourceOutput] = ResourceCount(prog, slot.ResourceOutput) + 1;
            message = $"Nhận được 1 {slot.Title}.";
            return true;
        }
        if (unlock)
        {
            JianghuTomeRules.Learn(prog, slot.TomeId, out message);
            return true;
        }
        if (slot.UpgradeTargets.Count > 0)
        {
            prereqEquip!.ItemId=outputId;
            message=$"Đã nâng cấp thành {outDef!.Name}, giữ nguyên cường hóa và khảm.";
            return true;
        }
        int carryEnhance = 0;
        if (prereqEquip != null)
        {
            carryEnhance = prereqEquip.EnhanceLevel;
            if (--prereqEquip.Quantity == 0) inv.Bag.Remove(prereqEquip);
        }

        if (stackable)
        {
            inv.AddItem(outDef!.Id, delivered, true);
        }
        else
        {
            inv.EnsureCapacity(qty);
            for (int i = 0; i < qty; i++)
            {
                var created = new ItemInstance { ItemId = outDef!.Id, Quantity = 1, EnhanceLevel = carryEnhance };
                if (keepSockets && prereqEquip != null)
                    created.SocketedGems.AddRange(prereqEquip.SocketedGems);
                inv.Bag.Add(created);
            }
        }

        message = isCraft
            ? $"Chế tạo / nâng cấp thành công: {outDef!.Name}!"
            : $"Đã mua {outDef!.Name}{(delivered > 1 ? $" x{delivered}" : "")}.";
        return true;
    }
}

public static class EquipmentEnhanceLogic
{
    public const string StoneManhId = "mat_manh_thien_thach";
    public const string StoneThienThachId = "mat_thien_thach";
    public const string StoneTinhThachId = "mat_thien_thach_tinh_thach";

    public static (int goldCost, string stoneId, string stoneName, int stoneQty) GetEnhanceCost(int currentLevel)
    {
        if (currentLevel < 5)
            return (Math.Max(1, currentLevel + 1), StoneManhId, "Mảnh Thiên Thạch", 1);
        if (currentLevel < 10)
            return (5 + (currentLevel - 4) * 2, StoneThienThachId, "Thiên Thạch", 1);
        return (15 + (currentLevel - 9) * 5, StoneTinhThachId, "Thiên Thạch Tinh Thạch", 1);
    }

    public static bool TryEnhanceAuthentic(Inventory inv, string equipInstanceId, ContentDatabase db, out string message)
    {
        var eq = inv.Equipped.Values.Concat(inv.Bag).FirstOrDefault(i => i.InstanceId == equipInstanceId);
        if (eq == null) { message = "Không tìm thấy trang bị."; return false; }
        if (eq.EnhanceLevel >= 15) { message = "Trang bị đã đạt cường hóa tối đa (+15)."; return false; }

        var (goldCost, stoneId, stoneName, stoneQty) = GetEnhanceCost(eq.EnhanceLevel);
        if (inv.Gold < goldCost)
        {
            message = $"Cần {goldCost} vàng để cường hóa trang bị (hiện có {inv.Gold} vàng).";
            return false;
        }
        int haveStone = inv.Bag.Where(i => i.ItemId == stoneId).Sum(i => i.Quantity);
        if (haveStone < stoneQty)
        {
            message = $"Cần {stoneQty} {stoneName} để cường hóa lên +{eq.EnhanceLevel + 1}.";
            return false;
        }

        inv.Gold -= goldCost;
        inv.RemoveItem(stoneId, stoneQty);
        eq.EnhanceLevel++;
        string name = db.Items.GetValueOrDefault(eq.ItemId)?.Name ?? "Trang bị";
        message = $"Cường hóa {name} thành công lên +{eq.EnhanceLevel} (-{goldCost} vàng, -{stoneQty} {stoneName})!";
        return true;
    }

    public static bool TryDowngrade(Inventory inv, string equipInstanceId, ContentDatabase db, out string message)
    {
        var eq = inv.Equipped.Values.Concat(inv.Bag).FirstOrDefault(i => i.InstanceId == equipInstanceId);
        if (eq == null) { message = "Không tìm thấy trang bị."; return false; }
        if (eq.EnhanceLevel <= 0) { message = "Trang bị đang ở +0, không thể hạ cấp."; return false; }

        int prevLv = eq.EnhanceLevel - 1;
        var (_, stoneId, stoneName, _) = GetEnhanceCost(prevLv);
        eq.EnhanceLevel = prevLv;
        inv.AddItem(stoneId, 1, true);
        string name = db.Items.GetValueOrDefault(eq.ItemId)?.Name ?? "Trang bị";
        message = $"Đã hạ cấp {name} xuống +{eq.EnhanceLevel} và thu hồi 1 {stoneName}.";
        return true;
    }

    public static bool TryCombineStone(Inventory inv, int tier, out string message)
    {
        if (tier == 1)
        {
            if (inv.Gold < 1) { message = "Cần 1 vàng để ghép Mảnh Thiên Thạch."; return false; }
            int have = inv.Bag.Where(i => i.ItemId == StoneManhId).Sum(i => i.Quantity);
            if (have < 5) { message = $"Cần 5 Mảnh Thiên Thạch (hiện có {have})."; return false; }
            inv.Gold -= 1;
            inv.RemoveItem(StoneManhId, 5);
            inv.AddItem(StoneThienThachId, 1, true);
            message = "Ghép thành công 1 Thiên Thạch (-5 Mảnh Thiên Thạch, -1 vàng)!";
            return true;
        }
        if (tier == 2)
        {
            if (inv.Gold < 4) { message = "Cần 4 vàng để ghép Thiên Thạch."; return false; }
            int have = inv.Bag.Where(i => i.ItemId == StoneThienThachId).Sum(i => i.Quantity);
            if (have < 5) { message = $"Cần 5 Thiên Thạch (hiện có {have})."; return false; }
            inv.Gold -= 4;
            inv.RemoveItem(StoneThienThachId, 5);
            inv.AddItem(StoneTinhThachId, 1, true);
            message = "Ghép thành công 1 Thiên Thạch Tinh Thạch (-5 Thiên Thạch, -4 vàng)!";
            return true;
        }
        message = "Cấp ghép đá không hợp lệ.";
        return false;
    }
}
