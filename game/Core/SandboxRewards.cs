namespace VLKT.Core;

// Only trusted gameplay handlers supply locals after checking their JASS conditions.
public sealed record GrantContext(string? UnitId = null, int? Branch = null,
    IReadOnlyDictionary<string, int>? Locals = null);

public sealed partial record SandboxData
{
    public List<string> RollCheckpointRewards(string dungeon, int stage, Random rng)
    {
        string? handler = (dungeon,stage) switch
        {
            ("luong_son_bac",9) => "zXm",
            ("sat_thu_duong",18) => "zXr",
            ("tang_kiem",7) => "zX5",
            ("nhat_pham_duong",5) => "zKm",
            ("yen_tiec_long_mon",7) => "z1T",
            ("tu_quang_cac",6) => "zCc",
            ("thai_hu",10) => "zKC",
            ("thien_mon_tran",5) => "zKJ",
            ("thu_vien_thach_co",5) => "zC8",
            _ => null
        };
        var result = new List<string>();
        if (handler != null)
        {
            var draw = Grants.Single(g=>g.Function==handler && g.ItemIdExpression=="GetRandomInt($1F1,$1F5)");
            var flame = ResolveGrant(draw.Line,new GrantContext(),rng) ?? throw new InvalidDataException(handler);
            result.Add(flame.ItemId);
        }
        if (dungeon=="thai_hu" && stage is 10 or 15)
            result.Add(Links.Single(x=>x.ItemId==187).RuntimeId!);
        return result;
    }

    public IEnumerable<string> RollPersonalRewards(DungeonInstance run, Random rng)
    {
        int stage = run.CurrentStageIndex + 1;
        string dungeon = run.Def.Id;
        string Item(int index) => Links.Single(x => x.ItemId == index).RuntimeId!;
        if (dungeon == "quang_minh_dinh" && !run.HasNextStage)
        {
            var flame = Grants.Single(g => g.Function == "zKu" && g.ItemIdExpression == "GetRandomInt($1F1,$1F5)");
            yield return ResolveGrant(flame.Line, new GrantContext(), rng)!.Value.ItemId;
        }
        if (dungeon == "quy_mon_hoi_lang" && stage is >= 2 and <= 6)
        {
            int stones = rng.Next(2 * stage, 2 * stage + 7);
            for (int i = 0; i < stones; i++) yield return EquipmentEnhanceLogic.StoneThienThachId;
        }
        if (dungeon is "tu_quang_cac" or "yen_tiec_long_mon")
            foreach (var id in RollCheckpointRewards(dungeon, stage, rng)) yield return id;
        if (dungeon == "thai_hu" && rng.NextDouble() < 0.08) yield return Item(187);

        // zoy rolls a closed integer range [0,100], unlike zo5.
        int threshold = dungeon switch
        {
            "thai_hu" => 10,
            "sat_thu_duong" or "yen_tiec_long_mon" => 5,
            "tang_kiem" when stage == 6 => -1,
            "nhat_pham_duong" when stage == 1 => -1,
            "luong_son_bac" when stage is >= 2 and <= 5 => -1,
            "quy_mon_hoi_lang" when stage == 1 => -1,
            "tang_kiem" or "thien_mon_tran" or "thu_vien_thach_co" or "tu_quang_cac"
                or "nhat_pham_duong" or "luong_son_bac" or "tan_lang" or "quy_mon_hoi_lang"
                or "quang_minh_dinh" => 15,
            _ => -1
        };
        if (threshold >= 0 && rng.Next(101) <= threshold) yield return Item(451);
        if (dungeon == "sat_thu_duong" && stage is 6 or 12 or 18 && rng.Next(101) <= 15)
            yield return Item(451);
    }

    public string AwardThaiHuRing(ProgressionState player, int stage, string unitId, Random rng)
    {
        int index = stage switch
        {
            >= 1 and <= 10 => Array.IndexOf(new[]{"n068","n069","n06A","n06B","n06C","n06D","n06E","n06F"},unitId),
            >= 11 and <= 15 => rng.Next(8),
            _ => -1
        };
        if (index < 0) return "Không xác định được loại vòng Bát Quái.";
        var ring = Array.Find(Links,x=>x.ItemId==153+index)!;
        string key = "bat-quai:"+ring.RuntimeId;
        int count = player.CraftResources.GetValueOrDefault(key);
        if (count == int.MaxValue) return "Kho vòng Bát Quái đã đầy.";
        player.CraftResources[key]=count+1;
        return $"Nhận {ring.Name} (kho: {count+1}).";
    }

    public List<string> DeliverCheckpoint(string dungeon, int stage, Inventory inv, Random rng)
    {
        var result = RollCheckpointRewards(dungeon, stage, rng);
        foreach (string id in result)
            inv.PendingStageRewards[id]=checked(inv.PendingStageRewards.GetValueOrDefault(id)+1);
        inv.DeliverStageRewards();
        return result;
    }

    private static int? Number(string token)
    {
        if (token.StartsWith('$')) return int.TryParse(token.AsSpan(1), System.Globalization.NumberStyles.HexNumber,
            null, out int hex) ? hex : null;
        return int.TryParse(token, out int n) ? n : null;
    }

    public (string ItemId, int Quantity)? ResolveGrant(int line, GrantContext state, Random rng)
    {
        var grant = Array.Find(Grants, g => g.Line == line);
        if (grant == null) return null;
        int? Local(string key) => state.Locals != null && state.Locals.TryGetValue(key, out int n) ? n : null;
        int? qty = grant.QuantityExpression switch
        {
            "cS" or "lu" or "B4" or "Ao" or "c8" => Local(grant.QuantityExpression),
            _ => Number(grant.QuantityExpression)
        };
        if (qty is null or <= 0) return null;
        var pool = grant.ItemResolution.CandidateIds;
        long? id = grant.ItemResolution.Status switch
        {
            "resolved_exact_map_item" when pool.Length == 1 => pool[0],
            "resolved_random_map_item_range" when pool.Length > 0 => pool[rng.Next(pool.Length)],
            "dynamic_item_expression" => grant.ItemIdExpression switch
            {
                "LoadInteger(cX,GetUnitTypeId(BL),VmP)" when state.UnitId != null => StealItems.GetValueOrDefault(state.UnitId),
                "$E1+B2[lk]" when state.Branch is >= 1 and <= 15 => 225 + state.Branch,
                "$E9+(XC+lx)" => 233L + Local("XC") + Local("lx"),
                "$168+(XC+lx)" => 360L + Local("XC") + Local("lx"),
                "cS+$F2" => 242L + Local("cS"),
                "lu+$1AB" => 427L + Local("lu"),
                "lv" or "XA" or "cS" or "Fg" or "Op" => Local(grant.ItemIdExpression),
                _ => null
            },
            _ => null
        };
        var item = Array.Find(Links, i => i.ItemId == id);
        return item?.RuntimeId is string key ? (key, qty.Value) : null;
    }
}
