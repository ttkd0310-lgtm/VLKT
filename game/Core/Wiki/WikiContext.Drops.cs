using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>Đổi bảng rơi đồ và phần thưởng hạ boss thành các dòng wiki.</summary>
public sealed partial class WikiContext
{
    public void AddDrops(WikiPage page, string tableId, string heading)
    {
        if (!Db.DropTables.TryGetValue(tableId, out var t)) return;
        var money = new List<string>();
        if (t.MaxSilver > 0) money.Add($"{N(t.MinSilver)} đến {N(t.MaxSilver)} bạc" + (t.SilverChance < 1 ? $" (tỉ lệ {Pct(t.SilverChance)})" : ""));
        if (t.MaxGold > 0 && t.GoldChance > 0) money.Add($"{N(t.MinGold)} đến {N(t.MaxGold)} vàng" + (t.GoldChance < 1 ? $" (tỉ lệ {Pct(t.GoldChance)})" : ""));
        if (t.Entries.Count == 0 && money.Count == 0) return;
        page.Heading(heading);
        if (money.Count > 0) page.Text("Tiền: " + string.Join(", ", money) + ".");
        if (t.MaxDrops > 0) page.Text($"Mỗi lần hạ rơi tối đa {t.MaxDrops} món ngoài các món chắc chắn.");
        foreach (var e in t.Entries.OrderBy(e => e.MinChuyenSinh)) AddDrop(page, e);
    }

    private void AddDrop(WikiPage page, DropEntry e)
    {
        var ids = e.PoolItemIds is { Count: > 0 } pool ? pool : new List<string> { e.ItemId };
        var defs = ids.Select(id => Db.Items.GetValueOrDefault(id)).OfType<ItemDefinition>().ToList();
        if (defs.Count == 0) return;
        var meta = new List<string> { e.Guaranteed || e.BaseChance >= 1 ? "Chắc chắn" : $"Tỉ lệ {Pct(e.BaseChance)}" };
        if (!e.Guaranteed && e.BaseChance < 1 && e.ChancePerChuyenSinh > 0)
            meta.Add($"+{Pct(e.ChancePerChuyenSinh)} mỗi cấp chuyển sinh" + (e.ChanceCsOffset > 0 ? $" từ chuyển sinh {e.ChanceCsOffset + 1}" : ""));
        if (e.MaxQty > 1) meta.Add(e.MinQty == e.MaxQty ? $"x{e.MaxQty}" : $"x{e.MinQty} đến {e.MaxQty}");
        if (e.MinChuyenSinh > 0) meta.Add($"từ chuyển sinh {e.MinChuyenSinh}");
        if (e.OnStageClear) meta.Add("khi xong ải");
        AddItems(page, defs, string.Join(" · ", meta));
    }

    /// <summary>Một món, hoặc "một trong N món" cho nhóm rơi ngẫu nhiên; tên từng món vẫn tìm được.</summary>
    private static void AddItems(WikiPage page, IReadOnlyList<ItemDefinition> defs, string meta)
    {
        string names = string.Join(", ", defs.Select(d => d.Name).Distinct());
        if (defs.Count == 1) page.Entry(defs[0].IconPath, defs[0].Name, meta, ItemSummary(defs[0]));
        else page.Entry(defs[0].IconPath, $"Ngẫu nhiên 1 trong {defs.Count} món", meta, names + ".");
    }

    private static string ItemSummary(ItemDefinition d)
        => d.Slot == EquipSlot.None ? "" : $"{UiTextFormatter.Slot(d.Slot)}, cần {UiTextFormatter.LevelReq(d.ReqLevel, d.ReqChuyenSinh).Replace("•", "và").Replace("CS", "chuyển sinh ").Replace("Cấp", "cấp")}";

    /// <summary>Thưởng hạ boss thế giới: phần chung cho đội, đá cho người hạ và đồ rơi tại chỗ.</summary>
    public void AddKillReward(WikiPage page, WorldBossKillReward r)
    {
        page.Heading("Phần thưởng");
        page.Facts(
            ("Cả đội", r.Party is { } p ? $"{N(p.DanhVong)} danh vọng, {N(p.Silver)} bạc, {p.HoatBat} hoạt bát" : ""),
            ("Người kết liễu", string.Join(", ", new[] { r.KillerSilver > 0 ? $"{N(r.KillerSilver)} bạc" : "" }
                .Concat(r.Stones.Select(s => $"{s.Min} đến {s.Max} {StoneName(s.Slot)}")).Where(s => s.Length > 0))));
        foreach (var g in r.Gear)
        {
            string meta = g.ChancePct >= 100 ? "Chắc chắn" : $"Tỉ lệ {Pct(g.ChancePct / 100)}";
            if (g.TuyetThe)
            {
                page.Entry(Item(g.Min)?.IconPath ?? "", "Vũ khí Tuyệt Thế", meta, "Một vũ khí Tuyệt Thế ngẫu nhiên theo môn phái.",
                    keywords: string.Join(' ', Enumerable.Range(g.Min, g.Max - g.Min + 1).Select(ItemName)));
                continue;
            }
            var defs = Range(g);
            if (defs.Count > 0) AddItems(page, defs, meta);
        }
        foreach (var d in r.Items.OrderByDescending(d => d.ChancePct))
        {
            var defs = Range(d);
            if (defs.Count > 0) AddItems(page, defs, d.ChancePct >= 100 ? "Chắc chắn" : $"Tỉ lệ {Pct(d.ChancePct / 100)}");
        }
        foreach (var l in r.LinhUan)
            page.Entry(Item(0xF3 + 6 + l.Tier)?.IconPath ?? "", $"Linh Uẩn Phù cấp {l.Tier}", l.ChancePct >= 100 ? "Chắc chắn" : $"Tỉ lệ {Pct(l.ChancePct / 100)}",
                "Ngẫu nhiên một trong ba loại: nón, áo hoặc quần.");
    }

    private List<ItemDefinition> Range(WorldBossDropRange d)
        => Enumerable.Range(d.Min, d.Max - d.Min + 1).Select(Item).OfType<ItemDefinition>().ToList();

    private static string StoneName(int slot) => slot switch { 1 => "Mảnh Thiên Thạch", 2 => "Thiên Thạch", _ => "Thiên Thạch Tinh Thạch" };
}
