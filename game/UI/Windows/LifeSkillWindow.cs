using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Kỹ Năng Sống (O) theo bảng gốc VLKT 2.396 (JASS lt7i / eG6u / pi0kc / zfm / zfB):
/// nền FrameUI_KNSBackground, cột trái 5 nghề thu thập, cột kế 5 nghề chế tạo, bên phải lưới 10 ô (3×3 + 1).
/// Nghề thu thập: 10 ô là nguyên liệu cấp 1..10 (số lượng đang có), bấm ô để đi tới điểm thu thập cấp đó.
/// Nghề chế tạo: 10 ô là món chế tạo cấp 1..10, rê chuột xem nguyên liệu cần, bấm ô để chế tạo.
/// Luyện Đan: bấm lại nút nghề để đổi giữa thuốc sinh lực và thuốc nội lực (Scs trong JASS).
/// </summary>
public partial class LifeSkillWindow : GameWindow
{
    // Ảnh nền 562×354; bỏ dải tiêu đề 31 px trên cùng vì khung cửa sổ đã có tiêu đề.
    private const float CanvasW = 562, CropTop = 31, CanvasH = 354 - CropTop;
    private const float ProfSize = 50, SlotSize = 52;
    private static readonly float[] ProfColX = { 86, 174 };
    private static readonly float[] ProfRowY = { 88, 144, 199, 254, 309 };
    private static readonly float[] SlotColX = { 295, 372, 447 };
    private static readonly float[] SlotRowY = { 74, 140, 206, 272 };

    private enum Kind { Gather, Gear, Brew }
    private sealed record Profession(string Name, string IconPath, Kind Kind, string GatherKey = "", string MaterialIcon = "", string MaterialUse = "", int Category = 0);

    /// <summary>Thứ tự nút 11..14,19 (thu thập) rồi 15..18,20 (chế tạo) như zfn trong JASS.</summary>
    private static readonly Profession[] Professions =
    {
        new("Khai Khoáng", "ui/exact/kns_khai_khoang.png", Kind.Gather, "Eitn", "khoang", "Nguyên liệu chế tạo vũ khí hệ phái"),
        new("Chặt Gỗ", "ui/exact/kns_chat_go.png", Kind.Gather, "KW7k", "go", "Nguyên liệu chế tạo vũ khí hệ phái"),
        new("Tơ Lụa", "ui/exact/kns_to_lua.png", Kind.Gather, "Hz6S", "to", "Nguyên liệu chế tạo trang bị phòng hộ"),
        new("Thuộc Da", "ui/exact/kns_san_ban.png", Kind.Gather, "D2NK", "da", "Nguyên liệu chế tạo trang bị phòng hộ"),
        new("Hái Thuốc", "ui/exact/kns_hai_thuoc.png", Kind.Gather, "KjFc", "thuoc", "Nguyên liệu chế tạo dược phẩm"),
        new("Chế Tạo Vũ Khí", "ui/exact/kns_ren_vukhi.png", Kind.Gear, Category: 1),
        new("Chế Tạo Nón", "ui/exact/kns_che_non.png", Kind.Gear, Category: 2),
        new("Chế Tạo Áo", "ui/exact/kns_may_ao.png", Kind.Gear, Category: 3),
        new("Chế Tạo Quần", "ui/exact/kns_may_quan.png", Kind.Gear, Category: 4),
        new("Luyện Đan", "ui/exact/kns_luyen_dan.png", Kind.Brew),
    };

    // oF[6][CE] và DMb của 19 nhánh (zxB..zw5): icon vũ khí cấp 1 là VK_<loại>_<DMb>, các cấp sau +1.
    private static readonly string[] WeaponTypes = { "trienthu", "truong", "thuong", "cung", "kiem", "dan", "but", "amkhi", "bong", "songdao", "songtrao", "dao", "quat", "tieu" };
    private static readonly (int Type, int First)[] WeaponIconsByBranch =
    {
        (1, 155), (2, 166), (3, 176), (4, 186), (5, 196), (6, 206), (5, 196), (7, 216), (8, 226), (1, 155),
        (9, 236), (10, 246), (11, 256), (12, 397), (5, 196), (13, 513), (14, 550), (7, 216), (12, 397),
    };

    private readonly MainController _main;
    private readonly ItemSlot[] _profSlots = new ItemSlot[10];
    private readonly ItemSlot[] _slots = new ItemSlot[10];
    private Label _leftHeader = null!, _rightHeader = null!;
    private Dictionary<string, GatherNodes.Node>? _nodeByRegion;
    private int _selected;
    private bool _brewHp = true;

    public LifeSkillWindow(MainController main)
    {
        _main = main;
        WindowId = "lifeskill"; WindowTitle = "Kỹ Năng Sống"; HotkeyHint = "O";
        HelpText = "Chọn nghề ở bên trái. Nghề thu thập: rê chuột vào ô để xem số nguyên liệu đang có, bấm ô để đi tới điểm thu thập cấp đó " +
                   "(đứng cạnh rồi bấm vào điểm để thu thập liên tục). Nghề chế tạo: rê chuột xem nguyên liệu cần, bấm ô để chế tạo. " +
                   "Luyện Đan: bấm lại nút nghề để đổi thuốc sinh lực / nội lực.";
        SetContentSize(new Vector2(CanvasW, CanvasH));
    }

    protected override void Build()
    {
        var canvas = new Control { CustomMinimumSize = new Vector2(CanvasW, CanvasH), ClipContents = true, MouseFilter = MouseFilterEnum.Pass };
        Body.AddChild(canvas);
        if (UiAssets.Load("ui/frames/FrameUI_KNSBackground.png") is { } bg)
            canvas.AddChild(new TextureRect
            {
                Texture = new AtlasTexture { Atlas = bg, Region = new Rect2(0, CropTop, CanvasW, CanvasH) },
                Size = new Vector2(CanvasW, CanvasH), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
            });

        _leftHeader = Header(canvas, 20, 238, "Nghề Nghiệp");
        _rightHeader = Header(canvas, 270, 272, "");

        for (int i = 0; i < Professions.Length; i++)
        {
            int idx = i;
            var prof = Professions[i];
            var slot = _profSlots[i] = new ItemSlot(ProfSize);
            slot.Position = new Vector2(ProfColX[i / 5] - ProfSize / 2, ProfRowY[i % 5] - CropTop - ProfSize / 2);
            slot.SetContent(UiAssets.Load(prof.IconPath), prof.Name[..1], UiColors.JadeLight);
            slot.LeftClicked = () => SelectProfession(idx);
            slot.TooltipProvider = () => ProfessionTooltip(prof);
            canvas.AddChild(slot);
        }
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i] = new ItemSlot(SlotSize);
            slot.Position = new Vector2(SlotColX[i % 3], SlotRowY[i / 3] - CropTop);
            canvas.AddChild(slot);
        }
    }

    private static Label Header(Control parent, float x, float width, string text)
    {
        var label = ScreenKit.Text(text, VlktTheme.FontSmall, UiColors.GoldBright, true, HorizontalAlignment.Center);
        label.Position = new Vector2(x, 41 - CropTop);
        label.Size = new Vector2(width, 18);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Ignore;
        parent.AddChild(label);
        return label;
    }

    /// <summary>pi0kc: nghề thu thập hiện cấp độ, độ thành thục và nguyên liệu thu thập được tới cấp hiện tại.</summary>
    private string ProfessionTooltip(Profession prof)
    {
        if (prof.Kind != Kind.Gather)
            return prof.Kind == Kind.Brew
                ? $"[b]{prof.Name}[/b]\nChế tạo dược phẩm từ thảo dược.\nBấm lại để đổi thuốc sinh lực / nội lực."
                : $"[b]{prof.Name}[/b]\nChế tạo trang bị từ nguyên liệu thu thập.";
        var p = _main.Net.LocalSession?.Progression;
        var data = _main.Content.Sandbox;
        if (p == null || data == null) return $"[b]{prof.Name}[/b]";
        int level = GatherNodes.Level(p, prof.GatherKey);
        string progress = level >= 10 ? $"Cấp độ: {level}" : $"Cấp độ: {level}  Độ thành thục: {GatherNodes.Experience(p, prof.GatherKey)}/{GatherNodes.Threshold(level)}";
        var mats = Enumerable.Range(1, level).Select(t => $"- {data.MaterialName(prof.GatherKey, t)}");
        return $"[b]{prof.Name}[/b]\n{progress}\n\nNguyên liệu có thể thu thập:\n{string.Join("\n", mats)}";
    }

    private void SelectProfession(int index)
    {
        // eG6u nút 20: bấm Luyện Đan khi đang mở Luyện Đan thì đổi trang thuốc sinh lực / nội lực.
        _brewHp = Professions[index].Kind != Kind.Brew || _selected != index || !_brewHp;
        _selected = index;
        Refresh();
    }

    public override void Refresh()
    {
        if (_slots[0] == null) return;
        var prof = Professions[_selected];
        for (int i = 0; i < _profSlots.Length; i++) _profSlots[i].SetSelected(i == _selected);
        var s = _main.Net.LocalSession;
        var data = _main.Content.Sandbox;
        if (s == null || data == null)
        {
            foreach (var slot in _slots) { slot.SetEmpty(); slot.LeftClicked = null; slot.TooltipProvider = null; }
            return;
        }
        var stock = s.Progression.CraftResources;
        _rightHeader.Text = prof.Kind switch
        {
            Kind.Gather => GatherHeader(s.Progression, prof),
            Kind.Brew => _brewHp ? "Luyện Đan · Thuốc sinh lực" : "Luyện Đan · Thuốc nội lực",
            _ => prof.Name,
        };
        for (int i = 0; i < _slots.Length; i++)
        {
            int tier = i + 1;
            var slot = _slots[i];
            switch (prof.Kind)
            {
                case Kind.Gather:
                    BindMaterial(slot, prof, tier, stock.GetValueOrDefault($"{prof.GatherKey}:{tier}"), GatherNodes.Level(s.Progression, prof.GatherKey) >= tier, data);
                    break;
                case Kind.Gear:
                    BindGear(slot, prof, tier, s, data);
                    break;
                default:
                    BindBrew(slot, tier, s.Progression, data);
                    break;
            }
        }
    }

    private static string GatherHeader(ProgressionState p, Profession prof)
    {
        int level = GatherNodes.Level(p, prof.GatherKey);
        return level >= 10 ? $"{prof.Name} · Cấp {level}"
            : $"{prof.Name} · Cấp {level} · Thành thục {GatherNodes.Experience(p, prof.GatherKey)}/{GatherNodes.Threshold(level)}";
    }

    private void BindMaterial(ItemSlot slot, Profession prof, int tier, int have, bool unlocked, SandboxData data)
    {
        string name = data.MaterialName(prof.GatherKey, tier);
        slot.SetContent(UiAssets.Load($"icons/lifeskill/BTNnguyenlieu_{prof.MaterialIcon}{tier}.png"), name[..1], UiColors.JadeLight, have, dimmed: have == 0);
        slot.TooltipProvider = () => $"[b]{name}[/b]\nSố lượng: {have}\n\n{prof.MaterialUse}" +
            (unlocked ? "\n\n[color=#9fe8e0]Bấm để đi tới điểm thu thập.[/color]" : $"\n\n[color=#ff8a7a]Cần {prof.Name} cấp {tier} mới thu thập được.[/color]");
        slot.LeftClicked = () => GoToNode(prof, tier);
    }

    private void GoToNode(Profession prof, int tier)
    {
        var nodes = _nodeByRegion ??= BuildNodeIndex();
        if (!nodes.TryGetValue($"{prof.GatherKey}:{tier}", out var node)) return;
        _main.Net.SendMoveOrder((float)node.X, (float)node.Z);
        ToastService.Show($"Đang đi tới {node.Region.Skill.NodeName} cấp {tier}.", ToastKind.Info, 3);
    }

    private void BindGear(ItemSlot slot, Profession prof, int tier, VLKT.Net.PlayerSession s, SandboxData data)
    {
        var stock = s.Progression.CraftResources;
        // TryCraftGear: vũ khí = khoáng + gỗ, nón/áo/quần = tơ + da, mỗi loại 3.
        string a = prof.Category == 1 ? "Eitn" : "Hz6S", b = prof.Category == 1 ? "KW7k" : "D2NK";
        int haveA = stock.GetValueOrDefault($"{a}:{tier}"), haveB = stock.GetValueOrDefault($"{b}:{tier}");
        bool ready = haveA >= 3 && haveB >= 3;
        int branch = prof.Category == 1 ? KinhMachCatalog.ResolveWc3SectIndex(s.Entity.SectId, s.Entity.Branch) : 0;
        var pool = data.GearPools.FirstOrDefault(x => x.Tier == tier && x.Category == prof.Category && x.Branch == branch);
        int reqLevel = pool != null && _main.Content.Items.TryGetValue($"map_equip_{pool.First}", out var sample) ? sample.ReqLevel : 0;
        slot.SetContent(UiAssets.Load(GearIcon(prof.Category, tier, branch)), "?", ready ? UiColors.GoldBright : UiColors.JadeLight, dimmed: !ready);
        slot.TooltipProvider = () => $"[b]{prof.Name} Cấp {tier}[/b]\n" +
            (prof.Category == 1 ? "Vũ khí được tạo ra phù hợp với hệ phái\n\n" : "") +
            (reqLevel > 0 ? $"Cấp độ sử dụng: {reqLevel}\n\n" : "") +
            $"Nguyên liệu cần:\n- {data.MaterialName(a, tier)} x3 (có {haveA})\n- {data.MaterialName(b, tier)} x3 (có {haveB})\n\n" +
            "Thuộc tính trang bị được tạo thành ngẫu nhiên\n" + ReadyLine(ready);
        slot.LeftClicked = () => Craft("craft_gear", prof.Category.ToString(), tier);
    }

    private static string GearIcon(int category, int tier, int branch)
    {
        if (category == 1)
        {
            var (type, first) = WeaponIconsByBranch[System.Math.Clamp(branch, 1, WeaponIconsByBranch.Length) - 1];
            return $"icons/lifeskill/VK_{WeaponTypes[type - 1]}_{first + tier - 1}.png";
        }
        // zfB: nón 61, áo 62, quần 63, mỗi cấp +3.
        string kind = category switch { 2 => "non", 3 => "ao", _ => "quan" };
        return $"icons/lifeskill/TB_{kind}_{59 + category + (tier - 1) * 3}.png";
    }

    private void BindBrew(ItemSlot slot, int tier, ProgressionState p, SandboxData data)
    {
        var (first, cost) = SandboxData.BrewCost(tier);
        int haveA = p.CraftResources.GetValueOrDefault($"KjFc:{first}"), haveB = p.CraftResources.GetValueOrDefault($"KjFc:{first + 1}");
        bool ready = haveA >= cost && haveB >= cost;
        var rule = data.BrewOutput(_brewHp, tier);
        // zfB trang thuốc: sinh lực vatpham_1..5, 270..274; nội lực vatpham_6..10, 275..279.
        int icon = (tier <= 5 ? tier : 264 + tier) + (_brewHp ? 0 : 5);
        slot.SetContent(UiAssets.Load($"icons/lifeskill/vatpham_{icon}.png"), rule.Name[..1], ready ? UiColors.GoldBright : UiColors.JadeLight, dimmed: !ready);
        string level = rule.Cs > 0 ? $"chuyển sinh {rule.Cs}" : rule.Level.ToString();
        slot.TooltipProvider = () => $"[b]Chế Tạo {rule.Name}[/b]\nDược phẩm hồi phục {(_brewHp ? "sinh lực" : "nội lực")}\n\n" +
            $"Cấp độ sử dụng: {level}\n\nNguyên liệu cần:\n- {data.MaterialName("KjFc", first)} x{cost} (có {haveA})\n- {data.MaterialName("KjFc", first + 1)} x{cost} (có {haveB})\n\n" +
            "Mỗi lần chế tạo được 20 viên\n" + ReadyLine(ready);
        bool hp = _brewHp;
        slot.LeftClicked = () => Craft("brew_potion", hp ? "hp" : "mp", tier);
    }

    private static string ReadyLine(bool ready) => ready
        ? "[color=#7ee081](Đủ nguyên liệu chế tạo)[/color]"
        : "[color=#ff8a7a](Không đủ nguyên liệu chế tạo)[/color]";

    private void Craft(string action, string arg, int tier)
    {
        // Kết quả (thành công / thiếu nguyên liệu) hiện qua OnUiActionResult như các thao tác khác.
        _main.Net.DoUiAction(action, arg, "", tier);
        Refresh();
    }

    private Dictionary<string, GatherNodes.Node> BuildNodeIndex()
    {
        var pathing = _main.Net.Pathing;
        var index = new Dictionary<string, GatherNodes.Node>();
        foreach (var node in GatherNodes.Layout(pathing == null ? null : (x, z) => pathing.IsWalkable(x, z)))
            index.TryAdd($"{node.Region.Skill.Key}:{node.Region.Tier}", node);
        return index;
    }
}
