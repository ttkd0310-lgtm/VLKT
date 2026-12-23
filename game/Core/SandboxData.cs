namespace VLKT.Core;

public sealed record MapItemLink(int ItemId, string Name, string? RuntimeId);
public sealed record JournalStep(int Step, string Title, string Description);
public sealed record MapJournal(int Id, string Title, int Level, int Cs, string? Npc, string? Location, int Line, JournalStep[] Steps);
public sealed record RewardResolution(string Status, int[] CandidateIds);
public sealed record MapGrant(int Line, string Function, string ItemIdExpression, string QuantityExpression, RewardResolution ItemResolution);
public sealed record WorldItemSite(int Line, string Function, string ItemCodeExpression, string XExpression, string YExpression);
public sealed partial record SandboxData(int Version, RecoveryRate[] Recovery, Dictionary<string,string> MaterialNames, ItemDefinition[] CraftedGear, GearPool[] GearPools, Dictionary<string,string[]> LegacyGear, ItemDefinition[] TierGear, ItemDefinition[] AssassinWeapons, ItemDefinition[] ThaiHu, ItemDefinition[] Rings, PotionRule[] Potions, Dictionary<string, int> StealItems, ItemDefinition[] Additions, Dictionary<string, MobCatalogEntry> Units, NpcCatalogData Npc,
    MapItemLink[] Links, MapJournal[] Quests, MapGrant[] Grants, WorldItemSite[] WorldItems)
{
    public void Apply(ContentDatabase db)
    {
        if (Version != 8 || Recovery is not { Length: 19 } || Recovery.Any(r=>r is null || r.Hp<=0 || r.Mp<=0 || r.Hp+r.Mp!=1) || ThaiHu is not { Length: 6 } || Npc.ShopSlots.Values.Count(s => s.KimXa != null) != 21 || Rings.Length != 9 || Potions.Length != 20 || Units.Count != 359 || Links.Length != 501 || Npc.ShopSlots.Count != 753 ||
            Quests.Length != 19 || Grants.Length != 216 || WorldItems.Length != 10)
            throw new InvalidDataException("Unsupported or incomplete sandbox data");
        var ids = Links.ToDictionary(i => i.ItemId);
        if (StealItems.Count != 64 || StealItems.Any(x => !Units.ContainsKey(x.Key) || !ids.ContainsKey(x.Value)))
            throw new InvalidDataException("Invalid cX/VmP item references");
        var runtimeIds = Links.Select(i => i.RuntimeId).ToHashSet();
        if (runtimeIds.Contains(null) || runtimeIds.Count != Links.Length)
            throw new InvalidDataException("Map item identities must be unique");
        if (AssassinWeapons is not { Length: 18 }) throw new InvalidDataException("Missing assassin weapons");
        for (int i=0;i<AssassinWeapons.Length;i++)
        {
            var weapon=AssassinWeapons[i];
            // Older sandbox exports tagged even the two base attacks as affixes.
            for (int j = 0; j < weapon.BaseModifiers.Count; j++)
                if (weapon.BaseModifiers[j] is { Stat: StatKey.NgoaiCong or StatKey.NoiKich } attack)
                    weapon.BaseModifiers[j] = attack with { Source = "weapon-base" };
            if (weapon.Id!=$"map_equip_{4901+i}" || weapon.Slot!=EquipSlot.Weapon || weapon.BaseModifiers.Count!=5 || !db.Items.TryAdd(weapon.Id,weapon))
                throw new InvalidDataException($"Invalid assassin weapon {weapon.Id}");
        }
        RegisterCraftGear(db);
        if (TierGear is not { Length: 163 }) throw new InvalidDataException("Missing tier gear");
        foreach (var gear in TierGear)
            if (gear.Slot==EquipSlot.None || !db.Items.TryAdd(gear.Id,gear))
                throw new InvalidDataException($"Invalid tier gear {gear.Id}");
        foreach (var item in Additions)
            if (!runtimeIds.Contains(item.Id) || string.IsNullOrWhiteSpace(item.Name) || !db.Items.TryAdd(item.Id, item))
                throw new InvalidDataException($"Invalid map item {item.Id}");
        foreach (var link in Links)
            if (link.RuntimeId != null && !db.Items.ContainsKey(link.RuntimeId))
                throw new InvalidDataException($"Unknown item {link.RuntimeId}");
        LinkShopThiPhu(db);
        for (int i=0;i<ThaiHu.Length;i++)
        {
            var item=ThaiHu[i];
            if (item.Id!=Npc.GetShopSlot(83+i)?.OutputItemId || !db.Items.ContainsKey(item.Id) ||
                item.Slot!=(i<3 ? EquipSlot.Ring1 : EquipSlot.Ring2))
                throw new InvalidDataException("Invalid Thai Hu equipment");
            db.Items[item.Id]=item;
        }
        var ringIds = Rings.Select(x => x.Id).ToHashSet();
        if (ringIds.Count != 9 || Rings.Any(x => x.Slot != EquipSlot.Ring1 || x.MaxSockets != 2))
            throw new InvalidDataException("Invalid ring variants");
        foreach (var ring in Rings) db.Items[ring.Id] = ring;
        // Vet(SVS[1..6,16,17]): speed is a flat bonus. El > 100 denotes rebirth.
        foreach (var (slot, speed, el) in new[] { (39, 200, 30), (40, 250, 70), (41, 300, 101),
            (42, 350, 102), (43, 400, 103), (44, 450, 104), (561, 390, 102), (562, 440, 103) })
        {
            if (Npc.GetShopSlot(slot) is not { } offer || !db.Items.TryGetValue(offer.OutputItemId, out var mount)
                || mount.Slot != EquipSlot.Mount) throw new InvalidDataException($"Invalid mount slot {slot}");
            mount.IsMapMount = true;
            mount.ReqLevel = el > 100 ? 1 : el;
            mount.ReqChuyenSinh = Math.Max(0, el - 100);
            mount.BaseModifiers = [new("mount", StatKey.TocChay, speed)];
        }
        foreach (var link in Links)
        {
            if (link.RuntimeId == null || !db.Items.TryGetValue(link.RuntimeId, out var item)) continue;
            // The source tooltip list is offset here. z1Z and z1U identify items by id.
            if (link.ItemId is >= 451 and <= 457)
                item.Description = link.ItemId switch
                {
                    451 => "Ghép với 1 Bút Mực và 5.000 bạc để tạo 1 Kỷ Yếu.",
                    452 => "Ghép với 1 Kỷ Yếu và 10.000 bạc để tạo 1 Lưu Bút.",
                    453 => "Ghép với 1 Sổ Tay Trống và 5.000 bạc để tạo 1 Kỷ Yếu.",
                    454 => "Nhận 1 điểm sự kiện, 50.000–100.000 kinh nghiệm và phần thưởng ngẫu nhiên.",
                    455 => "Nhận 4 điểm sự kiện, 8.000 bạc và kinh nghiệm. Tối đa 10 Diều Giấy mỗi trận.",
                    456 => "Ghép với Hoa Phượng Đỏ để tạo Lưu Bút hoặc dùng để nhận 3 điểm sự kiện, 10.000 bạc, kinh nghiệm và quà. Kỷ Yếu và Lưu Bút dùng chung giới hạn 30 lần mỗi trận.",
                    _ => "Nhận 5 điểm sự kiện, 30.000 bạc, kinh nghiệm và quà. Kỷ Yếu và Lưu Bút dùng chung giới hạn 30 lần mỗi trận."
                };
            if (link.ItemId == TuLinhRules.TienLo)
            {
                item.IsConsumable = false;
                item.Description = "Dùng để nuôi dưỡng cây Tứ Linh. Mỗi lần tốn 1 Tiên Lộ.";
            }
            if (link.ItemId is YenTiecRules.TuChanYeuQuyet or YeuQuyetRules.TanQuyenMapItem)
            {
                item.Slot = EquipSlot.None;
                item.IsConsumable = link.ItemId == YenTiecRules.TuChanYeuQuyet;
                item.Description = item.IsConsumable
                    ? "Tăng 1 cấp Mật Tịch đang sở hữu, tối đa cấp 100. Lực chiến +30."
                    : "Nguyên liệu nâng cấp Yếu Quyết Cao Cấp. Cần tháo Yếu Quyết trước khi nâng.";
            }
            if (link.ItemId is >= 428 and <= 450)
            {
                item.IsConsumable = true;
                item.GrantKinhMachPoints = 3;
                item.KinhMachMaxUses = link.ItemId == 428 ? 5 : 1;
                item.Description = $"Tăng 3 điểm Kinh Mạch. Dùng tối đa {item.KinhMachMaxUses} lần.";
            }
            if (link.ItemId == 416 || MapSummon.KindFor(link.ItemId) > 0 || MapItemUse.Handles(link.ItemId) || ElixirRules.Kind(link.ItemId) != null ||
                link.ItemId is >= YenTiecRules.FirstToolItem and <= YenTiecRules.LastToolItem)
                item.IsConsumable = true;
            if (TownScroll.FromIndex(link.ItemId) is { } scroll)
                item.Description = $"Đứng yên 8 giây để trở về {scroll.Name}.";
        }
        foreach (var potion in Potions)
        {
            var def = db.Items[potion.Id];
            if (def.Potion != null || potion.Amount <= 0 || potion.Level < 1 || potion.Cs < 0)
                throw new InvalidDataException($"Invalid potion at Ve4:{potion.Line}");
            def.Potion = potion;
            def.IsConsumable = true;
            def.Name = potion.Name;
            def.ReqLevel = potion.Level;
            def.ReqChuyenSinh = potion.Cs;
            def.RestoreHp = potion.Hp ? potion.Amount : 0;
            def.RestoreMp = potion.Hp ? 0 : potion.Amount;
            def.Description = $"Hồi {potion.Amount} {(potion.Hp ? "sinh lực" : "nội lực")}/giây trong 10 giây. Giãn cách 15 giây.";
        }
        foreach (var grant in Grants)
            if (grant.ItemResolution.CandidateIds.Any(id => !ids.ContainsKey(id)) ||
                (grant.ItemResolution.Status == "dynamic_item_expression") != (grant.ItemResolution.CandidateIds.Length == 0))
                throw new InvalidDataException($"Invalid grant at {grant.Line}");
        // VO6 and qs also spawn outside the regular stage list.
        foreach (var (unitId, table) in new (string, string)[]
        {
            ("n0BH", "drop_tl_sub_co_quan"), ("n0BI", "drop_tl_sub_quy_mau"), ("n0BJ", "drop_tl_sub_tram_mo"),
            ("n0DY", "drop_thb_thien_dien"), ("n0DZ", "drop_thb_ky_lan"), ("n0E0", "drop_thb_am_liep"),
            ("n0FA", "drop_thb_bach_ho"), ("n0FB", "drop_thb_cung_ky")
        })
            if (Units.TryGetValue(unitId, out var entry)) entry.DropTableId = table;

        foreach (var (id, unit) in Units)
            if (unit.UnitId != id || unit.MaxHp <= 0 || (!unit.IsStaticDummy && !db.DropTables.ContainsKey(unit.DropTableId)))
                throw new InvalidDataException($"Invalid map unit {id}");
        foreach (var mob in db.Mobs.Values)
        {
            if (mob.RawUnitId == null) continue;
            var unit = Units[mob.RawUnitId];
            mob.Name = unit.Name;
            mob.Level = unit.Level;
            mob.IsBoss = unit.IsBoss;
            mob.MaxHp = unit.MaxHp;
            mob.Attack = unit.Attack;
            mob.Defense = unit.NgoaiPhong;
            mob.TierChuyenSinh = unit.ChuyenSinh;
            mob.DropTableId = unit.DropTableId;
        }
    }
}
