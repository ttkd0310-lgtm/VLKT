namespace VLKT.Core;

public sealed record KimXaCost(int Gold, Dictionary<string,int> Materials, int MinTier);
public sealed record KimXaPiece(int Tier = 0, int School = 0, int Enhance = 0)
{
    public string Label => School switch { 1 => "Sức mạnh", 2 => "Phòng ngự", 3 => "Nội công", _ => "Chưa có" };
}

public sealed record KimXaRule(string Operation, int Part, int School, KimXaCost[] Costs)
{
    public KimXaCost? Quote(ProgressionState state)
    {
        var piece = state.KimXa[Part];
        int index = Operation switch { "upgrade" => piece.Tier, "convert" => piece.Tier-1, "enhance" => piece.Enhance, _ => -1 };
        return index >= 0 && index < Costs.Length && Costs[index].MinTier <= piece.Tier ? Costs[index] : null;
    }

    public bool Execute(ProgressionState state, Inventory inv, ContentDatabase db, out string message)
    {
        var cost = Quote(state);
        if (cost == null) { message = "Chưa đủ cấp Kim Xà hoặc đã đạt giới hạn."; return false; }
        if (inv.Gold < cost.Gold) { message = $"Cần {cost.Gold} vàng."; return false; }
        var piece = state.KimXa[Part];
        var next = Operation switch {
            "upgrade" => piece with { Tier = piece.Tier+1, School = School },
            "convert" => piece with { School = School },
            "enhance" => piece with { Enhance = piece.Enhance+1 },
            _ => throw new InvalidDataException(Operation)
        };
        var reserved = new List<(ItemInstance Item,int Amount)>();
        foreach (var (id,qty) in cost.Materials)
        {
            int left = qty;
            foreach (var stack in inv.Bag)
            {
                if (stack.ItemId != id || stack.Quantity <= 0) continue;
                int n = Math.Min(left, stack.Quantity);
                reserved.Add((stack,n));
                left -= n;
                if (left == 0) break;
            }
            if (left != 0) { message = $"Thiếu {left} {db.Items[id].Name}."; return false; }
        }
        foreach (var (stack,n) in reserved)
        {
            stack.Quantity -= n;
            if (stack.Quantity == 0) inv.Bag.Remove(stack);
        }
        inv.Gold -= cost.Gold;
        state.KimXa[Part] = next;
        message = $"Kim Xà hệ {next.Label}, cấp {next.Tier}, cường hóa +{next.Enhance}.";
        return true;
    }

    /// <summary>Món Kim Xà (thứ tự như <see cref="ProgressionState.KimXa"/>) hiện ở ô trang bị nào; -1 = không phải ô Kim Xà.</summary>
    public static int PartOf(EquipSlot slot) => slot switch
    {
        EquipSlot.KimXaCloak => 0, EquipSlot.KimXaBadge => 1, EquipSlot.KimXaBoots => 2, _ => -1,
    };

    /// <summary>Vật phẩm cho tên và hình của món ở cấp đó.</summary>
    public static string ItemId(int part, int tier) => $"kimxa_{part switch { 0 => "cloak", 1 => "badge", _ => "boots" }}_{tier}";

    /// <summary>Thuộc tính riêng của một món, không tính thưởng bộ.</summary>
    public static IEnumerable<StatModifier> PieceModifiers(KimXaPiece[] parts, int part) =>
        Modifiers(Enumerable.Range(0, 3).Select(i => i == part ? parts[i] : new KimXaPiece()).ToArray(), 0);

    public static IEnumerable<StatModifier> Modifiers(KimXaPiece[] parts, int setTier)
    {
        StatModifier Mod(StatKey key,double value) => new("kimxa",key,value);
        var cloak=parts[0]; var badge=parts[1]; var boots=parts[2];
        if (cloak.School>0 && cloak.Tier>0)
            yield return Mod(cloak.School switch {1=>StatKey.SucManh,2=>StatKey.GanCot,_=>StatKey.NoiCong},40*cloak.Tier+15*cloak.Enhance);
        if (badge.Tier>0 && badge.School==2)
        {
            int armor=12+4*badge.Tier+2*badge.Enhance;
            yield return Mod(StatKey.NgoaiPhong,armor);
            yield return Mod(StatKey.NoiPhong,armor);
        }
        else if (badge.School>0 && badge.Tier>0)
            yield return Mod(badge.School==1?StatKey.TangStNgoaiPct:StatKey.TangStNoiPct,.05*badge.Tier+.02*badge.Enhance);
        if (boots.School>0 && boots.Tier>0)
            yield return boots.School==2 ? Mod(StatKey.ThanPhap,40*boots.Tier+15*boots.Enhance) : Mod(StatKey.BaoKich,28*boots.Tier+10*boots.Enhance);
        if (setTier>=1) yield return Mod(StatKey.HieuLucThuocPct,.15);
        if (setTier>=2) yield return Mod(StatKey.MaxHp,10000);
        if (setTier>=3) yield return Mod(StatKey.PhongThuBaoKich,100);
        if (setTier>=4) yield return Mod(StatKey.StBaoKichPct,.30);
        if (setTier>=5) yield return Mod(StatKey.TiLePhatDongPhuPct,.08);
        if (setTier>=6) yield return Mod(StatKey.PhaDichPct,.30);
        if (setTier>=7) yield return Mod(StatKey.VoCuPct,.30);
        if (setTier>=8)
            foreach (var key in new[]{StatKey.SucManh,StatKey.GanCot,StatKey.NoiCong,StatKey.ThanPhap}) yield return Mod(key,160);
        if (setTier>=9) yield return Mod(StatKey.DamageAmplificationPct,.10);
    }
}
