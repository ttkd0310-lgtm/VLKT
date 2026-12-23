using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VLKT.Core;

public sealed class SectBranchDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string WeaponType { get; set; } = "";
    public DamageKind PrimaryDamageKind { get; set; } = DamageKind.Physical;
    public List<string> SkillIds { get; set; } = new();
    /// <summary>Luật tiềm năng riêng của nhánh (khi khác mã B2 với nhánh chính của phái).</summary>
    public List<PotentialRule> PotentialRules { get; set; } = new();
}

public sealed class SectDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public ElementType Element { get; set; } = ElementType.Kim;
    public string HomeZoneId { get; set; } = "bien_kinh";
    public List<SectBranchDef> Branches { get; set; } = new();
    /// <summary>Luật tiềm năng riêng của phái (áp mọi lúc).</summary>
    public List<PotentialRule> PotentialRules { get; set; } = new();
}

public sealed class MobDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ZoneId { get; set; } = "ngoai_o_bien_kinh";
    public int Level { get; set; } = 1;
    public int TierChuyenSinh { get; set; } = 0;
    public bool IsBoss { get; set; }
    public ElementType Element { get; set; } = ElementType.VoHe;
    public double MaxHp { get; set; } = 300;
    public double Attack { get; set; } = 25;
    public double Defense { get; set; } = 10;
    public string DropTableId { get; set; } = "";
    public string? RawUnitId { get; set; }
}

public sealed class ContentDatabase
{
    public Dictionary<string, SectDefinition> Sects { get; } = new();
    public Dictionary<string, SkillDefinition> Skills { get; } = new();
    public Dictionary<string, ItemDefinition> Items { get; } = new();
    public Dictionary<string, EquipmentSetDef> Sets { get; } = new();
    public Dictionary<string, DropTable> DropTables { get; } = new();
    public Dictionary<string, MobDefinition> Mobs { get; } = new();
    public Dictionary<string, NpcDefinition> Npcs { get; } = new();
    public Dictionary<string, QuestDefinition> Quests { get; } = new();
    public Dictionary<string, DungeonDefinition> Dungeons { get; } = new();
    public NpcCatalogData NpcCatalog { get; private set; } = new();
    public SandboxData? Sandbox { get; private set; }

    /// <summary>Bản sao có mã riêng (ô cửa hàng, đồ rơi phụ bản) → mã trang bị zok của map gốc.</summary>
    internal Dictionary<string, int> GearCodes { get; } = new();

    public static int? MapEquipCode(string itemId) =>
        itemId.StartsWith("map_equip_", StringComparison.Ordinal) && int.TryParse(itemId.AsSpan("map_equip_".Length), out int c) ? c : null;

    /// <summary>Mã zok của một món trang bị, kể cả khi nó mang mã cửa hàng hoặc mã đồ rơi.</summary>
    public int? GearCodeOf(string itemId) => MapEquipCode(itemId) ?? (GearCodes.TryGetValue(itemId, out int c) ? c : null);
    public WorldBossScheduleData WorldBosses { get; private set; } = new();
    /// <summary>Nhiệm vụ cốt truyện trích từ JASS (story-quests.json); null nếu thiếu file.</summary>
    public StoryQuestCatalog? Story { get; private set; }
    /// <summary>Preset Auto mặc định theo từng nhánh phái (auto-presets.json).</summary>
    public Dictionary<string, AutoPlay.AutoBranchPreset> AutoPresets { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    public AutoPlay.AutoBranchPreset? GetAutoPreset(string sectId, string branch)
        => AutoPresets.GetValueOrDefault(AutoPlay.AutoPresetLoader.Key(sectId, branch));
    public string ContentHash { get; private set; } = "";

    private static readonly JsonSerializerOptions Opts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public static ContentDatabase LoadFromDirectory(string contentDir)
    {
        var db = new ContentDatabase();
        if (!Directory.Exists(contentDir)) return db;

        var hashBuilder = new StringBuilder();
        void LoadList<T>(string file, Action<T> add)
        {
            string p = Path.Combine(contentDir, file);
            if (!File.Exists(p)) return;
            string txt = File.ReadAllText(p);
            hashBuilder.Append(file).Append(':').Append(txt);
            var list = JsonSerializer.Deserialize<List<T>>(txt, Opts);
            if (list == null) return;
            foreach (var item in list) add(item);
        }

        LoadList<SectDefinition>("sects.json", x =>
        {
            db.Sects[x.Id] = x;
            SectPotentialRules.Register(x.Id, x.PotentialRules);
            foreach (var b in x.Branches)
            {
                if (b.PotentialRules is { Count: > 0 })
                    SectPotentialRules.Register(x.Id, b.Id, b.PotentialRules);
            }
        });
        LoadList<SkillDefinition>("skills.json", x => db.Skills[x.Id] = x);
        LoadList<MobSkillKitDef>("mob-skills.json", kit =>
        {
            foreach (var s in kit.All()) db.Skills[s.Id] = s;
            MobSkillCatalog.Register(kit);
        });
        LoadList<MobAttackDef>("mob-attacks.json", MobAttackCatalog.Register);
        LoadList<ItemDefinition>("items.json", x =>
        {
            if (!Enum.IsDefined(x.Category)) throw new InvalidDataException($"Invalid category for {x.Id}");
            db.Items[x.Id] = x;
        });
        LoadList<EquipmentSetDef>("sets.json", x => db.Sets[x.SetId] = x);
        LoadList<DropTable>("drops.json", x => db.DropTables[x.Id] = x);
        LoadList<MobDefinition>("mobs.json", x => db.Mobs[x.Id] = x);
        LoadList<NpcDefinition>("npcs.json", x => db.Npcs[x.Id] = x);
        LoadList<QuestDefinition>("quests.json", x => db.Quests[x.Id] = x);
        LoadList<DungeonDefinition>("dungeons.json", x => db.Dungeons[x.Id] = x);

        string wbPath = Path.Combine(contentDir, "world-bosses.json");
        if (File.Exists(wbPath))
        {
            string txt = File.ReadAllText(wbPath);
            hashBuilder.Append("world-bosses.json").Append(':').Append(txt);
            db.WorldBosses = JsonSerializer.Deserialize<WorldBossScheduleData>(txt, Opts) ?? new();
        }

        string storyPath = Path.Combine(contentDir, "story-quests.json");
        if (File.Exists(storyPath))
        {
            string txt = File.ReadAllText(storyPath);
            hashBuilder.Append("story-quests.json").Append(':').Append(txt);
            db.Story = StoryQuestCatalog.Parse(txt);
        }

        string autoPresetsPath = Path.Combine(contentDir, "auto-presets.json");
        if (File.Exists(autoPresetsPath))
        {
            string txt = File.ReadAllText(autoPresetsPath);
            db.AutoPresets = AutoPlay.AutoPresetLoader.LoadFromJson(txt);
        }

        string npcCatPath = Path.Combine(contentDir, "npc-catalog.json");
        if (File.Exists(npcCatPath))
        {
            string txt = File.ReadAllText(npcCatPath);
            hashBuilder.Append("npc-catalog.json").Append(':').Append(txt);
            var cat = JsonSerializer.Deserialize<NpcCatalogData>(txt, Opts);
            if (cat != null) db.NpcCatalog = cat;
        }

        string sandboxPath = Path.Combine(contentDir, "sandbox.json");
        if (File.Exists(sandboxPath))
        {
            string json = File.ReadAllText(sandboxPath);
            db.Sandbox = JsonSerializer.Deserialize<SandboxData>(json, Opts) ?? throw new InvalidDataException(sandboxPath);
            db.Sandbox.Apply(db);
            db.NpcCatalog = db.Sandbox.Npc;
            hashBuilder.Append("sandbox.json:").Append(json);
        }

        // Trang bị zpa(...) của JASS mà sandbox chưa có (tools/extract/src/extract-jass-gear.mjs).
        string jassGearPath = Path.Combine(contentDir, "jass-gear.json");
        if (File.Exists(jassGearPath))
        {
            string txt = File.ReadAllText(jassGearPath);
            hashBuilder.Append("jass-gear.json:").Append(txt);
            var gear = JsonSerializer.Deserialize<JassGearFile>(txt, Opts);
            foreach (var item in gear?.Items ?? new())
                db.Items.TryAdd(item.Id, item);
            gear?.ApplyRanks(db);
        }

        // The shop export also contains menu rows for upgrades and exchanges.
        // Keep their legacy ids for saves, but never equip a menu action as a book or armor.
        foreach (var item in db.Items.Values)
            if (item.Id.StartsWith("orig_", StringComparison.Ordinal) && item.BaseModifiers.Count == 0
                && item.Slot != EquipSlot.None && int.TryParse(item.Id.Split('_')[1], out int slotId)
                && slotId is >= 378 and <= 389 or >= 392 and <= 394 or >= 400 and <= 418
                    or >= 549 and <= 551 or 554 or 586 or >= 668 and <= 670 or >= 741 and <= 743 or 747 or 748)
                item.Slot = EquipSlot.None;

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashBuilder.ToString()));
        db.ContentHash = Convert.ToHexString(hashBytes)[..16];
        return db;
    }
}

public sealed class JassGearFile
{
    public sealed record Range(int First, int Last, int Grade, int Requirement);
    public Range[] Ranges { get; set; } = [];

    public EquipmentSetDef[] Sets { get; set; } = [];
    public Dictionary<int, string> SetMembers { get; set; } = new();
    public Dictionary<int, int> ShopGear { get; set; } = new();

    internal void ApplyRanks(ContentDatabase db)
    {
        var items = db.Items;
        foreach (var set in Sets) db.Sets.Add(set.SetId, set);
        foreach (var (code, setId) in SetMembers)
        {
            if (!db.Sets.ContainsKey(setId) || !items.TryGetValue($"map_equip_{code}", out var member)
                || member.Slot is not (EquipSlot.Helm or EquipSlot.Armor or EquipSlot.Pants))
                throw new InvalidDataException($"Invalid gear set {setId} member {code}");
            member.SetId = setId;
        }
        foreach (var row in Ranges)
        {
            if (row.First < 1 || row.Last < row.First || row.Last > 9999 || row.Grade <= 0 || row.Requirement <= 0)
                throw new InvalidDataException($"Invalid zpa range {row}");
            for (int code = row.First; code <= row.Last; code++)
            {
                if (!items.TryGetValue($"map_equip_{code}", out var def)) continue;
                var rank = new GearRank(row.Grade, row.Requirement, def.Slot);
                def.Rank = rank;
                def.ReqLevel = row.Requirement <= 100 ? row.Requirement : 1;
                def.ReqChuyenSinh = Math.Max(0, row.Requirement - 100);
                def.SellPriceSilver = rank.SellPrice;
            }
        }

        // Dungeon drops use the hexadecimal zpa code in their saved id.
        int resolved = 0;
        foreach (var drop in items.Values.Where(x => x.Id.StartsWith("eq_", StringComparison.Ordinal) && x.BaseModifiers.Count == 0).ToArray())
        {
            var parts = drop.Id.Split('_', 3);
            if (parts.Length != 3 || !int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out int code)
                || !items.TryGetValue($"map_equip_{code}", out var source) || source.Name != drop.Name) continue;
            items[drop.Id] = source.Variant(drop.Id, drop.IconPath);
            db.GearCodes[drop.Id] = code;
            resolved++;
        }
        foreach (var (id, code) in ShopGear)
        {
            var slot = db.NpcCatalog.GetShopSlot(id);
            if (slot == null || !items.TryGetValue($"map_equip_{code}", out var gear)) continue;
            // Do not collapse two same-name recipes into the same saved item.
            if (!slot.OutputItemId.StartsWith($"orig_{id}_", StringComparison.Ordinal))
                slot.OutputItemId = gear.Id;
            else
            {
                var output = gear.Variant(slot.OutputItemId, slot.IconPath);
                output.Description = gear.SetId == null ? string.Join("\n", slot.SetBonusLines) : "";
                items[output.Id] = output;
                db.GearCodes[output.Id] = code;
            }
            slot.Rarity = gear.Rarity;
            slot.ReqLevel = gear.ReqLevel;
            slot.ReqChuyenSinh = gear.ReqChuyenSinh;
            // zKz consumes the corresponding Tàng Kiếm Cao Cấp piece (5301..5306).
            if (code is >= 6001 and <= 6006)
            {
                slot.UpgradeTargets[$"map_equip_{code - 700}"] = slot.OutputItemId;
                if (db.NpcCatalog.GetShopSlot(576 + code - 6001) is { } bought)
                    slot.UpgradeTargets[bought.OutputItemId] = slot.OutputItemId;
            }
        }
        // zXw đọc nhẫn 7201..7206 (Thiên Địa / Nhật Nguyệt) đã ghép ở sáu ô 460..465.
        for (int ring = 0; ring < 6; ring++)
            if (db.NpcCatalog.GetShopSlot(460 + ring) is { OutputItemId.Length: > 0 } offer) db.GearCodes[offer.OutputItemId] = 7201 + ring;
        // Fg == 7: the actual weapon (7401..7419), not the current branch, selects the output.
        if (db.NpcCatalog.GetShopSlot(748) is { } ultimate && items.ContainsKey("map_equip_8619"))
        {
            ultimate.ReqEquipmentName = "Vũ khí Hoàng Kim Môn Phái";
            ultimate.ReqMaterials.RemoveAll(m => m.ItemId.Length == 0 && m.Name == ultimate.ReqEquipmentName);
            ultimate.OutputItemId = "";
            for (int branch = 1; branch <= 19; branch++)
                ultimate.UpgradeTargets[$"map_equip_{7400 + branch}"] = $"map_equip_{8600 + branch}";
        }
        System.Diagnostics.Debug.WriteLine($"[Gear] zpa ranges={Ranges.Length}, dungeon drops resolved={resolved}, shop={ShopGear.Count}");
    }

    public List<ItemDefinition> Items { get; set; } = new();
}
