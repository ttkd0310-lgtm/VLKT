using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public enum EquipSlot
{
    None = 0,
    Weapon,     // Vũ khí
    Helm,       // Nón
    Armor,      // Áo
    Pants,      // Quần
    Ring1,      // Ngọc bội / Nhẫn 1
    Ring2,      // Ngọc bội / Nhẫn 2
    KimXaCloak, // Kim Xà Áo Choàng
    KimXaBoots, // Kim Xà Giày
    KimXaBadge, // Kim Xà Huy Chương
    Mount,      // Thú cưỡi
    Book        // Mật tịch
}

public enum ItemRarity
{
    Common = 0,
    Green = 1,
    Blue = 2,
    Purple = 3,
    Gold = 4,      // Hoàng Kim
    Platinum = 5   // Bạch Kim Viêm Đế / Huyết Sát Lệnh
}

public sealed class ItemDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Đường dẫn icon tương đối trong data/raw (vd icons/items/pot_hp_1.png).</summary>
    public string IconPath { get; set; } = "";
    /// <summary>Đường dẫn model 3D rơi đất tương đối trong data/raw/models (vd war3mapImported/Item_trangbi.glb).</summary>
    public string DropModelPath { get; set; } = "";
    /// <summary>Tỉ lệ scale khi hiển thị model 3D vật phẩm rơi trên mặt đất.</summary>
    public float DropModelScale { get; set; } = 1.1f;
    public EquipSlot Slot { get; set; } = EquipSlot.None;
    public ItemRarity Rarity { get; set; } = ItemRarity.Common;
    public int ReqLevel { get; set; } = 1;
    public int ReqChuyenSinh { get; set; } = 0;
    public string? SetId { get; set; }
    public int MaxSockets { get; set; } = 0;
    public int BuyPriceSilver { get; set; }
    public int SellPriceSilver { get; set; }
    // Some definitions acquire their slot or potion rule after JSON loading.
    private ItemCategory? _category;
    public ItemCategory Category { get => _category ?? ItemCategoryRules.Infer(this); set => _category = value; }
    public bool IsConsumable { get; set; }
    public bool IsGem { get; set; }
    public PotionRule? Potion { get; internal set; }
    public double RestoreHp { get; set; }
    public double RestoreMp { get; set; }
    public long ExpandKhiHaiAmount { get; set; }
    public int GrantKinhMachPoints { get; set; }
    public int KinhMachMaxUses { get; set; }
    public long GrantChanKhi { get; set; }
    public BuffDefinition? ConsumeBuff { get; set; }
    public List<StatModifier> BaseModifiers { get; set; } = new();
    public GearRank? Rank { get; internal set; }
    public bool IsMapMount { get; internal set; }
    public int RequiredLevelFor(CombatEntity owner) =>
        IsMapMount && owner.SectId == "duong_gia" ? Math.Max(1, ReqLevel - 10) : ReqLevel;

    internal ItemDefinition Variant(string id, string icon)
    {
        var item = (ItemDefinition)MemberwiseClone();
        item.Id = id;
        if (icon.Length > 0) item.IconPath = icon;
        item.BaseModifiers = new(BaseModifiers);
        return item;
    }
}

public sealed class ItemInstance
{
    public string InstanceId { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string ItemId { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public int EnhanceLevel { get; set; } = 0; // +0 .. +15
    public List<string> SocketedGems { get; set; } = new();
}

public sealed class EquipmentSetDef
{
    public string SetId { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<int, List<StatModifier>> PieceBonuses { get; set; } = new();
}

public sealed class Inventory
{
    public Dictionary<string,int> PendingStageRewards { get; set; } = new();

    public void DeliverStageRewards()
    {
        foreach (var (id,qty) in PendingStageRewards.ToArray())
        {
            var stack=Bag.FirstOrDefault(i=>i.ItemId==id && i.EnhanceLevel==0 && i.SocketedGems.Count==0);
            if (qty>0 && (stack==null || stack.Quantity<=int.MaxValue-qty) && AddItem(id,qty))
                PendingStageRewards.Remove(id);
        }
    }

    // Bound work per network request independently of the size of the bag.
    public const int MaxPurchaseBatch = 1000;
    public const int DefaultBagSlots = 400;
    public const int BagGrowStep = 8;
    public int MaxBagSlots { get; set; } = DefaultBagSlots;

    public bool HasFreeSlot(int n = 1) => true;

    public void EnsureCapacity(int extra)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(extra);
        int needed = checked(Bag.Count + extra);
        if (needed <= MaxBagSlots) return;
        int previous = MaxBagSlots;
        MaxBagSlots = checked((needed + BagGrowStep - 1) / BagGrowStep * BagGrowStep);
        System.Diagnostics.Debug.WriteLine($"[Inventory] slots {previous} -> {MaxBagSlots}");
    }

    public bool TryUnequip(EquipSlot slot, out ItemInstance? item)
    {
        if (!Equipped.TryGetValue(slot, out item)) return false;
        EnsureCapacity(1);
        Equipped.Remove(slot);
        Bag.Add(item);
        return true;
    }

    public long Silver { get; set; } = 500; // Bạc
    public long Gold { get; set; } = 0;     // Vàng

    /// <summary>Tổng ngân lượng quy ra bạc (1 vàng = Fh bạc), như bản gốc: thiếu bạc thì vàng bù vào.</summary>
    public long TotalSilverValue => Gold > (long.MaxValue - Silver) / RepeatableQuestConst.Fh ? long.MaxValue : Gold * RepeatableQuestConst.Fh + Silver;

    /// <summary>
    /// Cộng bạc rồi tự đổi mỗi Fh bạc thành 1 vàng như VsS bản gốc, nên phần bạc luôn dưới Fh.
    /// Gọi với 0 để quy đổi số bạc đang dồn (file lưu cũ).
    /// </summary>
    public void AddSilver(long amount)
    {
        if (amount < 0) return;
        const long fh = RepeatableQuestConst.Fh;
        // Cộng riêng phần bạc và phần vàng để không phải quy đổi cả ví ra bạc (dễ tràn long).
        long silver = Silver % fh + amount % fh;
        long addGold = Silver / fh + amount / fh + silver / fh;
        if (Gold > long.MaxValue - addGold) { Gold = long.MaxValue; Silver = fh - 1; return; }
        Gold += addGold;
        Silver = silver % fh;
    }

    /// <summary>Đủ trả <paramref name="silverCost"/> bạc (tính cả vàng bù), sau khi đã giữ lại <paramref name="reserveGold"/> vàng.</summary>
    public bool CanAffordSilver(long silverCost, long reserveGold = 0)
    {
        if (silverCost <= 0) return Gold >= reserveGold;
        if (Gold < reserveGold) return false;
        if (Silver >= silverCost) return true;
        long goldNeeded = (silverCost - Silver + RepeatableQuestConst.Fh - 1) / RepeatableQuestConst.Fh;
        return Gold - reserveGold >= goldNeeded;
    }

    /// <summary>Trừ bạc; thiếu thì đổi số vàng tối thiểu ra bạc để bù (giữ nguyên phần bạc thừa). false nếu không đủ, không trừ gì.</summary>
    public bool TrySpendSilver(long silverCost)
    {
        if (silverCost <= 0) return true;
        if (!CanAffordSilver(silverCost)) return false;
        if (Silver >= silverCost) { Silver -= silverCost; return true; }
        long goldNeeded = (silverCost - Silver + RepeatableQuestConst.Fh - 1) / RepeatableQuestConst.Fh;
        Gold -= goldNeeded;
        Silver = Silver + goldNeeded * RepeatableQuestConst.Fh - silverCost;
        return true;
    }
    public List<ItemInstance> Bag { get; set; } = new();
    public Dictionary<EquipSlot, GearSpirit> Spirits { get; set; } = new();
    public Dictionary<EquipSlot, ItemInstance> Equipped { get; set; } = new();

    public bool AddItem(string itemId, int qty = 1, bool stackable = true)
    {
        if (qty <= 0) return false;
        if (stackable)
        {
            var existing = Bag.FirstOrDefault(i => i.ItemId == itemId && i.EnhanceLevel == 0 && i.SocketedGems.Count == 0);
            if (existing != null)
            {
                if (existing.Quantity > int.MaxValue - (long)qty) return false;
                existing.Quantity += qty;
                return true;
            }
        }
        EnsureCapacity(1);
        Bag.Add(new ItemInstance { ItemId = itemId, Quantity = qty });
        return true;
    }

    public int CountOf(string itemId) => Bag.Where(i => i.ItemId == itemId).Sum(i => i.Quantity);

    /// <summary>Trừ qty vật phẩm gộp qua nhiều chồng; không đủ thì không trừ gì.</summary>
    public bool TryConsume(string itemId, int qty)
    {
        if (qty <= 0) return true;
        if (CountOf(itemId) < qty) return false;
        foreach (var item in Bag.Where(i => i.ItemId == itemId).ToList())
        {
            int take = Math.Min(qty, item.Quantity);
            item.Quantity -= take;
            qty -= take;
            if (item.Quantity <= 0) Bag.Remove(item);
            if (qty == 0) break;
        }
        return true;
    }

    public bool RemoveItem(string itemId, int qty = 1)
    {
        var item = Bag.FirstOrDefault(i => i.ItemId == itemId && i.Quantity >= qty);
        if (item == null) return false;
        item.Quantity -= qty;
        if (item.Quantity <= 0) Bag.Remove(item);
        return true;
    }

    public bool TryEquip(string instanceId, CombatEntity owner, IReadOnlyDictionary<string, ItemDefinition> catalog, out string error)
    {
        var inst = Bag.FirstOrDefault(i => i.InstanceId == instanceId);
        if (inst == null) { error = "Không tìm thấy vật phẩm trong túi."; return false; }
        if (!catalog.TryGetValue(inst.ItemId, out var def) || def.Slot == EquipSlot.None)
        {
            error = "Vật phẩm này không thể trang bị.";
            return false;
        }
        int requiredLevel = def.RequiredLevelFor(owner);
        if (owner.Level < requiredLevel || owner.ChuyenSinh < def.ReqChuyenSinh)
        {
            error = $"Yêu cầu cấp {requiredLevel}, Chuyển Sinh {def.ReqChuyenSinh}.";
            return false;
        }

        // Old saves may stack items that were previously classified as materials.
        if (inst.Quantity <= 0) { error = "Số lượng không hợp lệ."; return false; }
        if (inst.Quantity > 1)
        {
            if (inst.EnhanceLevel != 0 || inst.SocketedGems.Count != 0)
            { error = "Không thể tách trang bị trong túi."; return false; }
            inst.Quantity--;
            inst = new ItemInstance { ItemId = inst.ItemId };
        }
        else Bag.Remove(inst);
        if (Equipped.TryGetValue(def.Slot, out var prev))
        {
            EnsureCapacity(1);
            Bag.Add(prev);
        }
        Equipped[def.Slot] = inst;
        error = "";
        return true;
    }

    // Resolve both ends on the host. A stale target must never move an unrelated item.
    public bool TryMoveInSection(string source, string target, bool append,
        IReadOnlyDictionary<string, ItemDefinition> catalog, out string error)
    {
        ItemCategory Category(ItemInstance i) => catalog.GetValueOrDefault(i.ItemId)?.Category ?? ItemCategory.Special;
        int from = Bag.FindIndex(i => i.InstanceId == source);
        int to = Bag.FindIndex(i => i.InstanceId == target);
        if (from < 0 || to < 0 || Category(Bag[from]) != Category(Bag[to]))
        {
            error = "Chỉ có thể di chuyển trong cùng nhóm vật phẩm.";
            return false;
        }
        if (append)
        {
            var category = Category(Bag[from]);
            return TryMoveBagItem(source, Bag.FindLastIndex(i => Category(i) == category), out error);
        }
        (Bag[from], Bag[to]) = (Bag[to], Bag[from]);
        error = "";
        return true;
    }

    /// <summary>Đổi vị trí một vật phẩm trong túi sang ô <paramref name="toIndex"/> (ô trống phía sau thì chuyển xuống cuối).</summary>
    public bool TryMoveBagItem(string instanceId, int toIndex, out string error)
    {
        int from = Bag.FindIndex(i => i.InstanceId == instanceId);
        if (from < 0) { error = "Không tìm thấy vật phẩm trong túi."; return false; }
        int to = Math.Clamp(toIndex, 0, Bag.Count - 1);
        var item = Bag[from];
        Bag.RemoveAt(from);
        Bag.Insert(to, item);
        error = "";
        return true;
    }

    /// <summary>Tách <paramref name="qty"/> từ chồng vật phẩm thành chồng mới (phải để lại ít nhất 1).</summary>
    public bool TrySplitStack(string instanceId, int qty, out string error)
    {
        var inst = Bag.FirstOrDefault(i => i.InstanceId == instanceId);
        if (inst == null) { error = "Không tìm thấy vật phẩm trong túi."; return false; }
        if (qty < 1 || qty >= inst.Quantity) { error = "Số lượng tách không hợp lệ."; return false; }
        EnsureCapacity(1);
        inst.Quantity -= qty;
        Bag.Insert(Bag.IndexOf(inst) + 1, new ItemInstance { ItemId = inst.ItemId, Quantity = qty });
        error = "";
        return true;
    }

    /// <summary>Sắp xếp túi: theo nhóm, rồi theo độ hiếm giảm dần, tên, cường hoá giảm dần.</summary>
    public void SortBag(IReadOnlyDictionary<string, ItemDefinition> catalog)
    {
        ItemDefinition? Def(ItemInstance i) => catalog.TryGetValue(i.ItemId, out var d) ? d : null;
        var sorted = Bag
            .OrderBy(i => Def(i)?.Category ?? ItemCategory.Special)
            .ThenByDescending(i => (int)(Def(i)?.Rarity ?? ItemRarity.Common))
            .ThenBy(i => Def(i)?.Name ?? i.ItemId, StringComparer.CurrentCulture)
            .ThenByDescending(i => i.EnhanceLevel)
            .ToList();
        Bag.Clear();
        Bag.AddRange(sorted);
    }

    public bool TrySocketGem(string equipInstanceId, string gemItemId, IReadOnlyDictionary<string, ItemDefinition> catalog, out string error)
    {
        var eq = Equipped.Values.Concat(Bag).FirstOrDefault(i => i.InstanceId == equipInstanceId);
        if (eq == null || !catalog.TryGetValue(eq.ItemId, out var eqDef)) { error = "Không tìm thấy trang bị."; return false; }
        if (eq.SocketedGems.Count >= eqDef.MaxSockets) { error = "Trang bị đã kín lỗ khảm."; return false; }
        if (!catalog.TryGetValue(gemItemId, out var gemDef) || !gemDef.IsGem) { error = "Vật phẩm không phải đá khảm."; return false; }
        if (!RemoveItem(gemItemId, 1)) { error = "Không có đá khảm trong túi."; return false; }

        eq.SocketedGems.Add(gemItemId);
        error = "";
        return true;
    }

    public bool TryEnhance(string equipInstanceId, int silverCost, out string error)
    {
        var eq = Equipped.Values.Concat(Bag).FirstOrDefault(i => i.InstanceId == equipInstanceId);
        if (eq == null) { error = "Không tìm thấy trang bị."; return false; }
        if (eq.EnhanceLevel >= 15) { error = "Đã đạt cường hóa tối đa (+15)."; return false; }
        if (!TrySpendSilver(silverCost)) { error = $"Cần {silverCost} bạc (thiếu bạc sẽ dùng vàng bù)."; return false; }
        eq.EnhanceLevel++;
        error = "";
        return true;
    }

    public List<StatModifier> CollectEquipmentModifiers(
        IReadOnlyDictionary<string, ItemDefinition> catalog,
        IReadOnlyDictionary<string, EquipmentSetDef>? sets = null, CombatEntity? owner = null)
    {
        var mods = new List<StatModifier>();
        var setCounts = new Dictionary<string, int>();

        foreach (var (_, inst) in Equipped)
        {
            if (!catalog.TryGetValue(inst.ItemId, out var def)) continue;
            mods.AddRange(GearStats.Modifiers(def, inst, catalog, owner));
            if (Spirits.TryGetValue(def.Slot, out var spirit)) mods.AddRange(spirit.Modifiers(def.Slot));

            if (!string.IsNullOrEmpty(def.SetId))
                setCounts[def.SetId] = setCounts.GetValueOrDefault(def.SetId, 0) + 1;
        }

        if (sets != null)
        {
            foreach (var (setId, count) in setCounts)
            {
                if (!sets.TryGetValue(setId, out var setDef)) continue;
                foreach (var (reqPieces, bonusMods) in setDef.PieceBonuses)
                {
                    if (count >= reqPieces) mods.AddRange(bonusMods);
                }
            }
        }
        return mods;
    }
}

public sealed class DropEntry
{
    public string ItemId { get; set; } = "";
    /// <summary>Nếu khai báo nhiều mã vật phẩm, mỗi lần rơi sẽ chọn ngẫu nhiên đồng đều 1 món (khớp GetRandomInt(a,b) trong bản gốc).</summary>
    public List<string>? PoolItemIds { get; set; }
    public int[]? PoolWeights { get; set; }
    public string? OtherwiseItemId { get; set; }
    public int MinStage { get; set; } = 1;
    public bool OnStageClear { get; set; }
    public bool OncePerRun { get; set; }
    public double ChancePerStage { get; set; }
    public string? ExclusiveGroup { get; set; }
    public int QuantityRolls { get; set; } = 1;
    public bool AddPlayerCount { get; set; }

    internal string PickItem(Random rng)
    {
        if (PoolItemIds is not { Count: > 0 } pool) return ItemId;
        if (PoolWeights == null) return pool[rng.Next(pool.Count)];
        if (PoolWeights.Length != pool.Count || PoolWeights.Any(w => w <= 0))
            throw new InvalidOperationException($"Invalid drop weights for {pool[0]}");
        int roll = rng.Next(PoolWeights.Sum());
        for (int i = 0; i < pool.Count; i++)
            if ((roll -= PoolWeights[i]) < 0) return pool[i];
        throw new InvalidOperationException("Invalid weighted drop roll");
    }
    public double BaseChance { get; set; } // 0..1
    /// <summary>Tăng tỉ lệ rơi theo mỗi bậc Chuyển Sinh hiệu dụng: BaseChance + ChancePerChuyenSinh * max(0, effectiveCs - ChanceCsOffset).</summary>
    public double ChancePerChuyenSinh { get; set; } = 0.0;
    public int ChanceCsOffset { get; set; } = 0;
    /// <summary>Chỉ xét rơi khi cấp Chuyển Sinh hiệu dụng của phụ bản/boss >= MinChuyenSinh.</summary>
    public int MinChuyenSinh { get; set; } = 0;
    public int MinQty { get; set; } = 1;
    public int MaxQty { get; set; } = 1;
    /// <summary>Cộng thêm số lượng theo Chuyển Sinh hiệu dụng: + QtyPerChuyenSinh * max(0, effectiveCs - QtyCsOffset).</summary>
    public int QtyPerChuyenSinh { get; set; } = 0;
    public int QtyCsOffset { get; set; } = 0;
    public bool Guaranteed { get; set; } = false;
    /// <summary>True = tỉ lệ cố định chuẩn JASS (không nhân thêm luck/dropRateMul).</summary>
    public bool ExactChance { get; set; } = false;
}

public readonly record struct DropRollResult(int Silver, int Gold, List<(string ItemId, int Qty)> Items);

public sealed class DropTable
{
    public string Id { get; set; } = "";
    public double SilverChance { get; set; } = 1.0; // 0..1
    public int MinSilver { get; set; }
    public int MaxSilver { get; set; }
    public int SilverPerChuyenSinh { get; set; }
    public double GoldChance { get; set; } = 0.0; // 0..1
    public int MinGold { get; set; }
    public int MaxGold { get; set; }
    /// <summary>Giới hạn tối đa số món đồ không-guaranteed rơi trong một lần hạ quái (0 = không giới hạn).</summary>
    public int MaxDrops { get; set; } = 0;
    public List<DropEntry> Entries { get; set; } = new();

    public (int silver, List<(string itemId, int qty)> items) Roll(double luckStat, Random rng)
    {
        var res = RollDetailed(luckStat, rng);
        return (res.Silver, res.Items);
    }

    public DropRollResult RollDetailed(double luckStat, Random rng, double dropRateMul = 1.0, double currencyMul = 1.0, int effectiveCs = 0, int playerCount = 1, DungeonInstance? dungeon = null, bool? stageClear = null, string owner = "")
    {
        double clampedRateMul = Math.Max(0.0, dropRateMul);
        double clampedCurrencyMul = Math.Max(0.0, currencyMul);
        double luckMul = 1.0 + Math.Clamp(luckStat, 0.0, 200.0) * 0.01;

        int silver = 0;
        if (stageClear != true && (MaxSilver > 0 || MinSilver > 0))
        {
            double sChance = Math.Clamp(SilverChance, 0.0, 1.0);
            if (sChance > 0.0 && (sChance >= 1.0 || rng.NextDouble() < sChance))
            {
                int lo = Math.Max(0, MinSilver);
                int hi = Math.Max(lo, MaxSilver);
                silver = (int)Math.Round((rng.Next(lo, hi + 1) + SilverPerChuyenSinh * Math.Max(0, effectiveCs)) * clampedCurrencyMul);
            }
        }

        int gold = 0;
        if (stageClear != true && (MaxGold > 0 || MinGold > 0))
        {
            double gChance = Math.Clamp(GoldChance, 0.0, 1.0);
            if (gChance > 0.0 && (gChance >= 1.0 || rng.NextDouble() < gChance))
            {
                int lo = Math.Max(0, MinGold);
                int hi = Math.Max(lo, MaxGold);
                gold = (int)Math.Round(rng.Next(lo, hi + 1) * clampedCurrencyMul);
            }
        }

        var guaranteedDrops = new List<(string ItemId, int Qty)>();
        var optionalDrops = new List<(string ItemId, int Qty)>();
        int stage = (dungeon?.CurrentStageIndex ?? 0) + 1;
        HashSet<string>? claimed = null;
        foreach (var e in Entries)
        {
            if (stageClear.HasValue && e.OnStageClear != stageClear.Value) continue;
            if (effectiveCs < e.MinChuyenSinh || stage < e.MinStage) continue;
            if (e.OncePerRun && dungeon?.AwardedDrops.Contains((owner, e.ItemId)) == true) continue;
            if (e.ExclusiveGroup != null && claimed?.Contains(e.ExclusiveGroup) == true) continue;
            string pickedId = e.PickItem(rng);
            if (string.IsNullOrWhiteSpace(pickedId)) continue;

            int csQtyBonus = e.QtyPerChuyenSinh > 0
                ? e.QtyPerChuyenSinh * Math.Max(0, effectiveCs - e.QtyCsOffset)
                : 0;
            int minQ = Math.Max(1, e.MinQty);
            int maxQ = Math.Max(minQ, e.MaxQty);
            int qty = csQtyBonus + (e.AddPlayerCount ? Math.Max(1, playerCount) : 0);
            for (int i = 0; i < e.QuantityRolls; i++) qty += rng.Next(minQ, maxQ + 1);

            double rawChance = Math.Max(0.0, e.BaseChance + e.ChancePerStage * (stage - 1) + e.ChancePerChuyenSinh * Math.Max(0, effectiveCs - e.ChanceCsOffset));
            double chance = e.ExactChance
                ? Math.Min(1.0, rawChance)
                : Math.Min(1.0, rawChance * luckMul * clampedRateMul);
            if (e.Guaranteed || (chance > 0.0 && rng.NextDouble() < chance))
            {
                if (e.ExclusiveGroup != null) (claimed ??= new()).Add(e.ExclusiveGroup);
                if (e.OncePerRun) dungeon?.AwardedDrops.Add((owner, e.ItemId));
                (e.Guaranteed ? guaranteedDrops : optionalDrops).Add((pickedId, qty));
            }
            else if (!string.IsNullOrEmpty(e.OtherwiseItemId))
                optionalDrops.Add((e.OtherwiseItemId, qty));
        }

        if (MaxDrops > 0 && optionalDrops.Count > MaxDrops)
        {
            // Fisher-Yates shuffle rồi lấy MaxDrops món để không thiên vị thứ tự khai báo trong JSON
            for (int i = optionalDrops.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (optionalDrops[i], optionalDrops[j]) = (optionalDrops[j], optionalDrops[i]);
            }
            optionalDrops.RemoveRange(MaxDrops, optionalDrops.Count - MaxDrops);
        }

        var dropped = new List<(string ItemId, int Qty)>(guaranteedDrops.Count + optionalDrops.Count);
        dropped.AddRange(guaranteedDrops);
        dropped.AddRange(optionalDrops);
        return new DropRollResult(silver, gold, dropped);
    }
}

public sealed class QuestObjectiveDef
{
    public string Kind { get; set; } = "kill"; // kill | collect | talk | dungeon
    public string TargetId { get; set; } = "";
    public int RequiredCount { get; set; } = 1;
}

public sealed class QuestDefinition
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string GiverNpcId { get; set; } = "";
    public string Description { get; set; } = "";
    public int ReqLevel { get; set; } = 1;
    public int ReqChuyenSinh { get; set; } = 0;
    public List<QuestObjectiveDef> Objectives { get; set; } = new();
    public long RewardExp { get; set; }
    public int RewardSilver { get; set; }
    public int RewardGold { get; set; }
    public long RewardChanKhi { get; set; }
    public int RewardKinhMachPoints { get; set; }
    public int RewardSuMonPoints { get; set; }
    public List<string> RewardItems { get; set; } = new();
}

public sealed class QuestProgress
{
    public string QuestId { get; set; } = "";
    public Dictionary<string, int> Counts { get; set; } = new();
    public bool Completed { get; set; }
    public bool TurnedIn { get; set; }

    public void RecordEvent(string kind, string targetId, QuestDefinition def, int delta = 1)
    {
        if (TurnedIn) return;
        foreach (var obj in def.Objectives)
        {
            if (obj.Kind == kind && obj.TargetId == targetId)
            {
                string key = $"{obj.Kind}:{obj.TargetId}";
                Counts[key] = Math.Min(obj.RequiredCount, Counts.GetValueOrDefault(key, 0) + delta);
            }
        }
        Completed = def.Objectives.All(o => Counts.GetValueOrDefault($"{o.Kind}:{o.TargetId}", 0) >= o.RequiredCount);
    }
}

public sealed class NpcDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ZoneId { get; set; } = "bien_kinh";
    public string Greeting { get; set; } = "";
    public List<string> ShopItemIds { get; set; } = new();
    public List<string> QuestIds { get; set; } = new();
    public string? TeleportZoneId { get; set; }
    public List<string> TeleportZones { get; set; } = new();
    public string? DungeonId { get; set; }
    public string? OpenWindowId { get; set; }
    public bool CanHealFull { get; set; }
    public bool CanSaveGame { get; set; }
}
