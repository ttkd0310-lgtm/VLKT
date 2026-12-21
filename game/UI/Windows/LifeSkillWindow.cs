using System.Linq;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Kỹ Năng Sống (O) chuẩn VLKT 2.396:
/// Cột trái: 10 nghề (2×5) dùng toàn bộ icon PNG gốc của game, có viền sáng chọn nghề;
/// Cột phải: lưới công thức 3×4 dùng icon PNG thật + bảng chi tiết nguyên liệu, tỉ lệ thành công và nút Chế tạo.
/// </summary>
public partial class LifeSkillWindow : GameWindow
{
    private sealed record RecipeDef(string Name, string IconPath, string Desc, string MatName, int MatCount, int SilverCost, int SuccessPct);
    private sealed record ProfessionDef(string Id, string Name, string IconPath, string Desc, RecipeDef[] Recipes);

    private static readonly ProfessionDef[] Professions =
    {
        // Đúng thứ tự 2×5 của FrameUI_KNSBackground.png (hàng 1..5, mỗi hàng Trái → Phải)
        new("khai_khoang", "Khai Khoáng", "ui/exact/kns_khai_khoang.png", "Đào quặng sắt, đồng và huyền tinh rèn vũ khí.", new[]
        {
            new RecipeDef("Tinh Thiết Thỏi", "icons/items/material.png", "Nguyên liệu rèn vũ khí cấp thấp.", "Quặng Sắt Thô", 4, 40, 95),
            new RecipeDef("Huyền Thiết Tinh", "icons/items/mat_luyen_lo_1.png", "Nguyên liệu rèn vũ khí Hoàng Kim.", "Quặng Huyền Thiết", 5, 200, 82),
        }),
        new("ren_vukhi", "Rèn Vũ Khí", "ui/exact/kns_ren_vukhi.png", "Chế tác đao, kiếm, thương, côn các phái.", new[]
        {
            new RecipeDef("Thanh Cương Kiếm", "icons/shop/VK_kiem_335.png", "Vũ khí Ngoại/Nội công cân bằng.", "Tinh Thiết Thỏi", 3, 180, 85),
            new RecipeDef("Huyền Thiết Đao", "icons/shop/VK_dao_399.png", "Sát thương Ngoại công cao.", "Huyền Thiết Tinh", 4, 450, 75),
        }),
        new("chat_go", "Chặt Gỗ", "ui/exact/kns_chat_go.png", "Thu thập gỗ quý làm binh khí và kiến trúc bang.", new[]
        {
            new RecipeDef("Gỗ Bách Niên", "icons/shop/BTNButton_doigoquandung.png", "Dùng chế tác cung, côn và lệnh bài.", "Gỗ Rừng Sâu", 4, 40, 95),
        }),
        new("che_non", "Chế Nón", "ui/exact/kns_che_non.png", "Chế tạo mũ, nón bảo hộ tăng sinh lực & kháng.", new[]
        {
            new RecipeDef("Lăng Ba Quán", "icons/items/helm.png", "Tăng Sinh lực và Nội phòng.", "Tơ Tằm Mịn", 3, 150, 88),
        }),
        new("to_lua", "Tơ Lụa", "ui/exact/kns_to_lua.png", "Thu thập tơ tằm, vải lụa may y phục thượng hạng.", new[]
        {
            new RecipeDef("Tơ Tằm Mịn", "icons/shop/BTNchetaokx2_1.png", "Nguyên liệu may nón, áo, quần.", "Kén Tằm Rừng", 4, 50, 95),
        }),
        new("may_ao", "May Áo", "ui/exact/kns_may_ao.png", "May áo giáp, chiến bào tăng phòng thủ và sinh lực.", new[]
        {
            new RecipeDef("Hiệp Khách Y", "icons/items/arm_bach_kim_cs10.png", "Tăng Sinh lực và Ngoại phòng.", "Da Hổ Thuộc", 3, 160, 88),
        }),
        new("san_ban", "Thuộc Da", "ui/exact/kns_san_ban.png", "Lấy da thú và gân cốt chế tạo y phục, giày.", new[]
        {
            new RecipeDef("Da Hổ Thuộc", "icons/shop/BTNchetaokx1_1.png", "Lót giáp tăng ngoại phòng.", "Da Thú Hoang", 4, 60, 92),
        }),
        new("may_quan", "May Quần", "ui/exact/kns_may_quan.png", "May hạ y tăng tốc chạy và né tránh.", new[]
        {
            new RecipeDef("Thanh Phong Khố", "icons/items/pants.png", "Tăng Né tránh và Tốc chạy.", "Da Hổ Thuộc", 3, 140, 90),
        }),
        new("hai_thuoc", "Hái Thuốc", "ui/exact/kns_hai_thuoc.png", "Thu thập thảo dược chữa thương và luyện đan.", new[]
        {
            new RecipeDef("Kim Sang Tán", "icons/items/pot_hp_1.png", "Hồi nhanh 500 Sinh lực.", "Thảo Dược Sơ Cấp", 3, 50, 95),
            new RecipeDef("Tiểu Hoàn Đan", "icons/shop/BTNnguyenlieu_thuoc2.png", "Hồi nhanh 1.500 Sinh lực.", "Nhân Sâm Rừng", 4, 120, 88),
            new RecipeDef("Đại Hoàn Đan", "icons/shop/BTNnguyenlieu_thuoc5.png", "Hồi 4.000 Sinh lực lập tức.", "Linh Chi Ngàn Năm", 5, 300, 80),
        }),
        new("luyen_dan", "Luyện Đan", "ui/exact/kns_luyen_dan.png", "Điều chế đan dược tăng nội lực, chân khí.", new[]
        {
            new RecipeDef("Tụ Khí Đan", "icons/items/pot_mp_1.png", "Hồi phục nhanh Nội lực.", "Bạch Thảo", 3, 80, 90),
            new RecipeDef("Chân Khí Đan", "icons/items/mat_linh_phach.png", "Bổ sung 500 Chân Khí cho Kinh Mạch.", "Linh Thảo", 5, 250, 80),
        }),
    };

    /// <summary>5 nghề thu thập (JASS m3[1..5]) ứng với ô nghề trong bảng.</summary>
    private static readonly Dictionary<string, string> GatherSkillOf = new()
    {
        ["khai_khoang"] = "Eitn", ["chat_go"] = "KW7k", ["to_lua"] = "Hz6S", ["san_ban"] = "D2NK", ["hai_thuoc"] = "KjFc",
    };

    private readonly MainController _main;
    private PanelContainer _recipeCard = null!, _detailCard = null!, _gatherCard = null!;
    private Label _gatherHeader = null!, _gatherHint = null!;
    private VBoxContainer _gatherRows = null!;
    private Dictionary<string, GatherNodes.Node>? _nodeByRegion;
    private readonly List<ItemSlot> _profSlots = new();
    private ItemSlot[] _recipeSlots = null!;
    private Label _profHeader = null!;
    private TextureRect _detailIcon = null!;
    private Label _detailTitle = null!;
    private Label _detailDesc = null!;
    private Label _detailCost = null!;
    private Button _craftBtn = null!;
    private int _selectedProf;
    private int _selectedRecipe;

    public LifeSkillWindow(MainController main)
    {
        _main = main;
        WindowId = "lifeskill"; WindowTitle = "Kỹ Năng Sống"; HotkeyHint = "O";
        HelpText = "Nghề thu thập (Khai Khoáng, Chặt Gỗ, Tơ Lụa, Thuộc Da, Hái Thuốc): tới điểm thu thập ngoài dã ngoại (ô vuông màu trên bản đồ nhỏ), bấm vào để lấy nguyên liệu và lên cấp. Điểm thu thập không mất sau khi lấy. Nguyên liệu dùng ở Tiến Cấp (U) → Rèn / Chế thuốc.";
        SetContentSize(new Vector2(560, 470));
    }

    protected override void Build()
    {
        var split = new HBoxContainer();
        split.AddThemeConstantOverride("separation", 10);
        Body.AddChild(split);

        // Cột trái: 10 nghề (2x5) dùng icon PNG gốc
        var leftCard = new PanelContainer { ThemeTypeVariation = "InsetPanel", CustomMinimumSize = new Vector2(142, 0) };
        var leftV = new VBoxContainer();
        leftV.AddThemeConstantOverride("separation", 6);
        leftV.AddChild(ScreenKit.Text("Nghề Nghiệp", VlktTheme.FontSmall, UiColors.GoldBright, true, HorizontalAlignment.Center));

        var profGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        profGrid.AddThemeConstantOverride("h_separation", 8);
        profGrid.AddThemeConstantOverride("v_separation", 8);
        for (int i = 0; i < Professions.Length; i++)
        {
            int idx = i;
            var p = Professions[i];
            var slot = new ItemSlot(52);
            slot.SetContent(UiAssets.Load(p.IconPath), p.Name[..1], UiColors.JadeLight);
            slot.LeftClicked = () => { _selectedProf = idx; _selectedRecipe = 0; Refresh(); };
            slot.TooltipProvider = () => $"[b]{p.Name}[/b]\n{p.Desc}";
            profGrid.AddChild(slot);
            _profSlots.Add(slot);
        }
        leftV.AddChild(profGrid);
        leftCard.AddChild(leftV);
        split.AddChild(leftCard);

        // Cột phải: Lưới công thức 3x4 + khung chi tiết chế tạo
        var rightV = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rightV.AddThemeConstantOverride("separation", 8);

        var recipeCard = _recipeCard = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 6);
        _profHeader = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
        rv.AddChild(_profHeader);

        var rGrid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        rGrid.AddThemeConstantOverride("h_separation", 8);
        rGrid.AddThemeConstantOverride("v_separation", 8);
        _recipeSlots = new ItemSlot[12];
        for (int i = 0; i < 12; i++)
        {
            _recipeSlots[i] = new ItemSlot(54);
            rGrid.AddChild(_recipeSlots[i]);
        }
        rv.AddChild(rGrid);
        recipeCard.AddChild(rv);
        rightV.AddChild(recipeCard);

        // Khung chi tiết công thức & nút Chế tạo
        var detailCard = _detailCard = new PanelContainer { ThemeTypeVariation = "InsetPanel", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var dv = new VBoxContainer();
        dv.AddThemeConstantOverride("separation", 6);
        var dHead = new HBoxContainer();
        dHead.AddThemeConstantOverride("separation", 8);
        _detailIcon = new TextureRect { CustomMinimumSize = new Vector2(36, 36), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        _detailTitle = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
        _detailTitle.VerticalAlignment = VerticalAlignment.Center;
        dHead.AddChild(_detailIcon);
        dHead.AddChild(_detailTitle);
        _detailDesc = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.TextDim, false);
        _detailDesc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _detailCost = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Text, false);
        _craftBtn = ScreenKit.Small("Chế tạo", OnCraft, 140);
        dv.AddChild(dHead);
        dv.AddChild(_detailDesc);
        dv.AddChild(_detailCost);
        dv.AddChild(_craftBtn);
        detailCard.AddChild(dv);
        rightV.AddChild(detailCard);

        // Khung nghề thu thập: cấp, độ thành thục, nguyên liệu đang có và chỗ thu thập từng cấp
        _gatherCard = new PanelContainer { ThemeTypeVariation = "InsetPanel", SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
        var gv = new VBoxContainer();
        gv.AddThemeConstantOverride("separation", 6);
        _gatherHeader = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
        _gatherHint = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.TextDim, false);
        _gatherHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _gatherRows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _gatherRows.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_gatherRows);
        gv.AddChild(_gatherHeader);
        gv.AddChild(_gatherHint);
        gv.AddChild(scroll);
        _gatherCard.AddChild(gv);
        rightV.AddChild(_gatherCard);

        split.AddChild(rightV);
    }

    public override void Refresh()
    {
        if (_recipeSlots == null) return;
        var s = _main.Net.LocalSession;
        var prof = Professions[_selectedProf];
        _profHeader.Text = $"{prof.Name}  ·  Cấp 1 (Sơ Cấp)";

        for (int i = 0; i < _profSlots.Count; i++)
            _profSlots[i].SetSelected(i == _selectedProf);

        bool gather = GatherSkillOf.TryGetValue(prof.Id, out var gatherSkill);
        _recipeCard.Visible = _detailCard.Visible = !gather;
        _gatherCard.Visible = gather;
        if (gather)
        {
            RefreshGather(s, gatherSkill!);
            return;
        }

        for (int i = 0; i < _recipeSlots.Length; i++)
        {
            var slot = _recipeSlots[i];
            if (i < prof.Recipes.Length)
            {
                int rIdx = i;
                var rec = prof.Recipes[i];
                slot.SetContent(UiAssets.Load(rec.IconPath), rec.Name[..1], i == _selectedRecipe ? UiColors.GoldBright : UiColors.JadeLight);
                slot.SetSelected(i == _selectedRecipe);
                slot.LeftClicked = () => { _selectedRecipe = rIdx; Refresh(); };
                slot.TooltipProvider = () => $"[b]{rec.Name}[/b]\n{rec.Desc}\nNguyên liệu: {rec.MatName} x{rec.MatCount}\nPhí: {rec.SilverCost} Bạc · Tỉ lệ: {rec.SuccessPct}%";
            }
            else
            {
                slot.SetEmpty();
                slot.SetSelected(false);
                slot.LeftClicked = null;
                slot.TooltipProvider = () => "[color=#9fb5b0]Chưa học thêm công thức cho nghề này.[/color]";
            }
        }

        if (_selectedRecipe < prof.Recipes.Length)
        {
            var rec = prof.Recipes[_selectedRecipe];
            long silver = s?.Inventory.Silver ?? 0;
            bool enoughSilver = silver >= rec.SilverCost;
            _detailIcon.Texture = UiAssets.Load(rec.IconPath);
            _detailTitle.Text = $"{rec.Name}  (Thành công {rec.SuccessPct}%)";
            _detailDesc.Text = rec.Desc;
            _detailCost.Text = $"Nguyên liệu: {rec.MatName} x{rec.MatCount}  ·  Phí chế tạo: {rec.SilverCost} Bạc";
            _detailCost.AddThemeColorOverride("font_color", enoughSilver ? UiColors.Good : UiColors.Warn);
            _craftBtn.Disabled = !enoughSilver;
        }
    }

    private void OnCraft()
    {
        ToastService.Show("Chế tạo bằng nguyên liệu thu thập ở Tiến Cấp (U) → Rèn / Chế thuốc.", ToastKind.Info, 4);
        _main.Ui.Windows.Open("progression");
    }

    private void RefreshGather(VLKT.Net.PlayerSession? s, string skillKey)
    {
        foreach (var c in _gatherRows.GetChildren()) { _gatherRows.RemoveChild(c); c.QueueFree(); }
        var skill = GatherNodes.Skills[GatherNodes.SkillIndex(skillKey)];
        if (s == null) return;
        var p = s.Progression;
        int level = GatherNodes.Level(p, skillKey);
        int exp = GatherNodes.Experience(p, skillKey);
        _profHeader.Text = $"{skill.ProfessionName}  ·  Cấp {level}/10";
        _gatherHeader.Text = level >= 10
            ? $"{skill.ProfessionName} cấp {level} (tối đa)"
            : $"{skill.ProfessionName} cấp {level}  ·  Thành thục {exp}/{GatherNodes.Threshold(level)}";
        _gatherHint.Text = $"Bấm vào {skill.NodeName} ngoài dã ngoại (ô vuông màu trên bản đồ nhỏ) để thu thập {GatherNodes.ChannelSeconds:0.#} giây. " +
                           "Mỗi lần được 1–3 nguyên liệu, thành thục tăng cấp×2×số lượng. Điểm thu thập không mất, lấy bao nhiêu lần cũng được.";
        var nodes = _nodeByRegion ??= BuildNodeIndex();
        var sandbox = _main.Content.Sandbox;
        foreach (var region in GatherNodes.Regions.Where(r => r.Skill.Key == skillKey))
        {
            int tier = region.Tier;
            bool ok = level >= tier;
            string mat = sandbox?.MaterialName(skillKey, tier) ?? $"Nguyên liệu cấp {tier}";
            int have = p.CraftResources.GetValueOrDefault($"{skillKey}:{tier}");
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var label = ScreenKit.Text($"Cấp {tier}  ·  {mat}  ·  Có {have}", VlktTheme.FontSmall, ok ? UiColors.Text : UiColors.TextDim, false);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(label);
            var go = ScreenKit.Small("Đi tới", () =>
            {
                if (nodes.TryGetValue($"{skillKey}:{tier}", out var node))
                {
                    _main.Net.SendMoveOrder((float)node.X, (float)node.Z);
                    ToastService.Show($"Đang đi tới {skill.NodeName} cấp {tier}.", ToastKind.Info, 3);
                }
            }, 80);
            TooltipService.Attach(go, ok ? $"Đi tới điểm {skill.NodeName} cấp {tier}." : $"Cần {skill.ProfessionName} cấp {tier} mới thu thập được (vẫn có thể đi tới xem).");
            row.AddChild(go);
            _gatherRows.AddChild(row);
        }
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
