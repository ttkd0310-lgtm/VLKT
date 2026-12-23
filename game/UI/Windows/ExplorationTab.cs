using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Nhật ký khám phá: từng vùng tìm được bao nhiêu điểm, và đổi trang mật tịch.</summary>
public static class ExplorationTab
{
    private static readonly (string Kind, string Name)[] Kinds =
    {
        (DiscoverySpot.Vista, "Vọng cảnh"), (DiscoverySpot.Chest, "Rương ẩn"), (DiscoverySpot.Cave, "Hang nhỏ"), (DiscoverySpot.Hermit, "Cao nhân"),
    };

    public static void Fill(VBoxContainer list, ExplorationMap map, ProgressionState p, System.Action<int> exchange)
    {
        foreach (var c in list.GetChildren()) { list.RemoveChild(c); c.QueueFree(); }
        int found = map.Spots.Count(s => ExplorationRules.Found(p, s.Id));
        list.AddChild(ScreenKit.Text($"Đã tìm thấy {found}/{map.Spots.Count()} điểm · Trang mật tịch: {p.Exploration.Pages}", VlktTheme.FontBody, UiColors.Accent));
        list.AddChild(ScreenKit.Dim("Vọng cảnh cho thấy các điểm còn thiếu của vùng trên bản đồ nhỏ. Điểm ở mỏm đá, bãi giữa sông thì tìm vòng sáng rồi dùng Khinh Công."));
        foreach (var r in map.Regions)
        {
            bool visited = p.Exploration.Visited.Contains(r.Id);
            int n = ExplorationRules.FoundIn(p, r);
            var card = ScreenKit.Card(pad: 8);
            var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            box.AddChild(ScreenKit.Text(visited ? $"{r.Name}  {n}/{r.Spots.Count}" : $"{r.Name}  chưa tới", VlktTheme.FontBody,
                n == r.Spots.Count ? UiColors.Good : visited ? UiColors.Text : UiColors.TextDim));
            if (visited)
                box.AddChild(ScreenKit.Dim(string.Join(" · ", Kinds.Select(k =>
                {
                    var all = r.Spots.Where(s => s.Kind == k.Kind).ToList();
                    return $"{k.Name} {all.Count(s => ExplorationRules.Found(p, s.Id))}/{all.Count}";
                }))));
            card.AddChild(box);
            list.AddChild(card);
        }
        list.AddChild(ScreenKit.Text("Linh mạch", VlktTheme.FontBody, UiColors.Accent));
        list.AddChild(ScreenKit.Dim(string.Join(" · ", map.Veins.Select(v => $"{v.Name} ({map.Region(v.RegionId)?.Name})"))));
        list.AddChild(ScreenKit.Dim($"Bay tới bằng điểm đạp rồi bấm vào để tọa thiền: {SpiritVeinRules.DayChanKhi} chân khí mỗi {SpiritVeinRules.TickSeconds:0} giây, ban đêm {SpiritVeinRules.NightChanKhi}. Vùng nào đã ngắm vọng cảnh thì bản đồ nhỏ hiện chấm xanh ở linh mạch."));
        list.AddChild(ScreenKit.Dim($"Đan Điền đạt {KinhMachCatalog.GetRealmDef(SwordFlight.MinRealm).Name}: bấm {Keybinds.Label("ngu_kiem")} để ngự kiếm tới các vùng đã đặt chân."));
        list.AddChild(ScreenKit.Text("Đổi trang lấy mật tịch giang hồ", VlktTheme.FontBody, UiColors.Accent));
        for (int i = 1; i <= JianghuTomeRules.Count; i++)
        {
            int tome = i, cost = ExplorationRules.PageCost(i);
            bool owned = JianghuTomeRules.Owns(p, i);
            var row = new HBoxContainer();
            var name = ScreenKit.Text(JianghuTomeRules.Name(i), VlktTheme.FontSmall, owned ? UiColors.TextDim : UiColors.Text);
            name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(name);
            row.AddChild(new Button
            {
                Text = owned ? "Đã có" : $"{cost} trang", Disabled = owned || p.Exploration.Pages < cost,
                CustomMinimumSize = new Vector2(110, 0), FocusMode = Control.FocusModeEnum.None
            });
            ((Button)row.GetChild(1)).Pressed += () => exchange(tome);
            list.AddChild(row);
        }
    }
}
