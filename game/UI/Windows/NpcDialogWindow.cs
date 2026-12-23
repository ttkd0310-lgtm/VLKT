using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Giao diện đối thoại & cửa hàng NPC chuẩn bản gốc Võ Lâm Kỳ Truyền 2.396:
/// - Chế độ Menu (SHOP_TYPE_1): 1..6 lựa chọn dạng "- Tên chức năng:\nMô tả" (vàng/trắng).
/// - Chế độ Lưới 5×4 = 20 ô (SHOP_TYPE_2 hoặc khi chọn mục từ Menu): icon vật phẩm + tooltip đầy đủ
///   (yêu cầu vàng/tích lũy/nguyên liệu/trang bị cũ, chỉ số, thuộc tính bộ) + thanh chân Tích lũy / Vàng / Bạc.
/// - Chế độ Bán Trang Bị (Chủ Tiệm Tạp Hóa), Cường Hóa & Hạ Cấp (Thợ Rèn), Nhiệm Vụ (option 1).
/// </summary>
public partial class NpcDialogWindow : GameWindow
{
    private enum ViewMode { Menu, ShopGrid, Sell, Enhance, Quest, SuMon }

    private readonly MainController _main;
    private string _npcId = "";
    private string? _rawUnitId;
    private string? _displayNameOverride;
    private NpcDefinition? _npc;
    private NpcUnitBindingDef? _binding;

    private ViewMode _mode = ViewMode.Menu;
    private string _gridTitle = "";
    private List<int> _activeSlots = new();
    private string _activePointLabel = "";
    private string _activePointKey = "";
    private string _selectedEnhanceInstanceId = "";
    private readonly HashSet<string> _sellSelected = new();

    private VBoxContainer _content = null!;

    public NpcDialogWindow(MainController main)
    {
        _main = main;
        WindowId = "npc";
        WindowTitle = "Hội thoại";
        HelpText = "Bấm vào lựa chọn để mở cửa hàng, nâng cấp, bán đồ hoặc vào phụ bản. Trong cửa hàng 5×4: rê chuột xem chi tiết, bấm trái mua/chế tạo, giữ Shift + bấm để mua x10.";
        SetContentSize(new Vector2(390, 380));
    }

    public void SetNpc(string npcId, string? displayNameOverride = null, string? rawUnitId = null)
    {
        _npcId = npcId;
        _rawUnitId = string.IsNullOrWhiteSpace(rawUnitId) ? null : rawUnitId;
        _displayNameOverride = string.IsNullOrWhiteSpace(displayNameOverride) ? null : displayNameOverride;
        _sellSelected.Clear();
        _xaPhuTab = 0;
        _npc = _main.Content.Npcs.GetValueOrDefault(npcId)
            ?? _main.Content.Npcs.GetValueOrDefault("npc_giang_ho");

        _binding = _main.Content.NpcCatalog.FindNpc(_rawUnitId, _displayNameOverride ?? _npc?.Name);

        // Xác định chế độ mở đầu đúng bản gốc: SHOP_TYPE_2 mở thẳng lưới 5x4, SHOP_TYPE_1 mở Menu 1..6 dòng
        if (_binding != null && _binding.ShopType == 2 && _binding.DirectShopSlots.Any(x => x > 0))
        {
            _mode = ViewMode.ShopGrid;
            _gridTitle = _displayNameOverride ?? _binding.Name;
            _activeSlots = _binding.DirectShopSlots;
            _activePointLabel = _binding.PointLabel;
            _activePointKey = _binding.PointKey;
        }
        else
        {
            _mode = ViewMode.Menu;
            _gridTitle = "";
            _activeSlots = new List<int>();
            _activePointLabel = "";
            _activePointKey = "";
        }
        // Chuỗi Tân Thủ: NPC đúng bước hiện tại sẽ tự tiến nhiệm vụ khi mở hội thoại (JASS z_y)
        if (_rawUnitId != null) _main.Net.DoUiAction("npc_talk", _rawUnitId);
        Refresh();
    }

    protected override void Build()
    {
        _content = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 8);
        Body.AddChild(_content);
    }

    private void ScheduleRefresh() => CallDeferred(nameof(Refresh));

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _content == null) return;

        foreach (var c in _content.GetChildren()) { _content.RemoveChild(c); c.QueueFree(); }

        string baseName = _displayNameOverride ?? _binding?.Name ?? _npc?.Name ?? "NPC";
        WindowTitle = string.IsNullOrEmpty(_gridTitle) || _mode == ViewMode.Menu ? baseName : _gridTitle;

        switch (_mode)
        {
            case ViewMode.Menu:
                BuildMenuView(s);
                break;
            case ViewMode.ShopGrid:
                BuildShopGridView(s);
                break;
            case ViewMode.Sell:
                BuildSellView(s);
                break;
            case ViewMode.Enhance:
                BuildEnhanceView(s);
                break;
            case ViewMode.Quest:
                BuildQuestView(s);
                break;
            case ViewMode.SuMon:
                BuildSuMonView(s);
                break;
        }
    }

    // ---- 1. CHẾ ĐỘ MENU ĐỐI THOẠI (SHOP_TYPE_1 — 1..6 dòng vàng/trắng) ----

    private void BuildMenuView(PlayerSession s)
    {
        var options = new List<(int id, string title, string desc)>();
        if (_binding != null && _binding.MenuOptionIds.Count > 0)
        {
            foreach (int optId in _binding.MenuOptionIds)
            {
                var def = _main.Content.NpcCatalog.GetMenuOption(optId);
                if (def != null) options.Add((def.Id, def.Title, def.Description));
            }
        }

        // Cây Tứ Linh (n08W): kỹ năng YndM Nuôi Dưỡng
        if (options.Count == 0 && _rawUnitId == "n08W" && _main.Content.NpcCatalog.GetMenuOption(90) is { } nuoi)
        {
            options.Add((nuoi.Id, nuoi.Title, nuoi.Description));
            // Thiết lập ô 8 (Ah): mỗi 15s cây tự Nuôi Dưỡng (hồi 60s), tốn 1 Tiên Lộ.
            options.Add((-90, "Tự Động Nuôi Dưỡng", "Bật/tắt tự động nuôi dưỡng Cây Tứ Linh bằng Tiên Lộ trong hành trang"));
        }

        // Fallback cho các NPC không có trong bảng VeJ gốc
        if (options.Count == 0 && _npc != null)
        {
            if (_npc.QuestIds.Count > 0) options.Add((1, "Nhiệm Vụ", "Đối thoại và nhận/trả nhiệm vụ với NPC"));
            if (_npc.ShopItemIds.Count > 0) options.Add((9, "Cửa Hàng", "Mua các vật phẩm do NPC cung cấp"));
            if (_npc.CanHealFull) options.Add((-100, "Trị Thương", "Hồi đầy Sinh Lực và Nội Lực (Miễn phí)"));
            if (_npc.CanSaveGame) options.Add((148, "Bảo Lưu Trò Chơi", "Lưu tiến trình nhân vật hiện tại"));
            if (!string.IsNullOrEmpty(_npc.DungeonId))
            {
                string dgName = UiTextFormatter.Dungeon(_main.Content, _npc.DungeonId);
                options.Add((-200, dgName, $"Khiêu chiến phụ bản {dgName}"));
            }
            if (!string.IsNullOrEmpty(_npc.TeleportZoneId) || _npc.TeleportZones.Count > 0)
                options.Add((-300, "Di Chuyển", "Dịch chuyển tới các thành thị và khu vực luyện công"));
        }

        // Tự động co giãn chiều cao theo số lựa chọn (giống FrameUI_NPCMenu1/2/3 bản gốc)
        int targetH = options.Count <= 2 ? 210 : (options.Count <= 4 ? 320 : 420);
        SetContentSize(new Vector2(400, targetH));

        var list = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        _content.AddChild(list);

        foreach (var (optId, title, desc) in options)
        {
            var btn = CreateMenuOptionButton(title, desc);
            int capturedId = optId;
            string capturedTitle = title;
            btn.Pressed += () => HandleMenuOption(capturedId, capturedTitle, s);
            list.AddChild(btn);
        }

        // Nếu là Chủ Dược Điếm có hồi máu nhanh, thêm 1 dòng tiện ích
        if (_npc?.CanHealFull == true && !options.Any(o => o.id == -100))
        {
            var healBtn = CreateMenuOptionButton("Trị Thương", "Hồi phục đầy đủ Sinh Lực và Nội Lực miễn phí");
            healBtn.Pressed += () => _main.Net.DoUiAction("heal");
            list.AddChild(healBtn);
        }
    }

    private static Button CreateMenuOptionButton(string title, string desc)
    {
        var btn = new Button
        {
            FocusMode = Control.FocusModeEnum.None,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(360, string.IsNullOrWhiteSpace(desc) ? 38 : 54),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.14f, 0.16f, 0.55f),
            BorderColor = new Color(0.24f, 0.45f, 0.46f, 0.5f),
            BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
            CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6
        };
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(0.11f, 0.28f, 0.30f, 0.85f);
        hover.BorderColor = new Color(0.85f, 0.72f, 0.32f, 0.9f);
        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", hover);

        var rtb = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AnchorRight = 1,
            AnchorBottom = 1,
            OffsetLeft = 10,
            OffsetRight = -10,
            OffsetTop = 5,
            OffsetBottom = -5,
        };
        rtb.AddThemeFontSizeOverride("normal_font_size", 14);
        string text = string.IsNullOrWhiteSpace(desc)
            ? $"[color=#ffd24a]- {title}:[/color]"
            : $"[color=#ffd24a]- {title}:[/color]\n[color=#e8efe9]{desc}[/color]";
        rtb.Text = text;
        btn.AddChild(rtb);
        return btn;
    }

    private void HandleMenuOption(int optId, string title, PlayerSession s)
    {
        if (optId == SuMonMenuOption) { OpenSuMon(s); return; }

        // 1. Kiểm tra nếu option mở lưới 5×4 (theo đúng bJoo trong war3map.readable.j)
        var grid = _main.Content.NpcCatalog.GetOptionGrid(optId, _binding?.UnitId ?? _rawUnitId);
        if (grid != null && grid.Slots.Any(x => x > 0))
        {
            _mode = ViewMode.ShopGrid;
            _gridTitle = title;
            _activeSlots = grid.Slots;
            _activePointLabel = grid.PointLabel;
            _activePointKey = grid.PointKey;
            ScheduleRefresh();
            return;
        }

        // 2. Các option chức năng đặc biệt đúng bản gốc
        switch (optId)
        {
            case 1: // Nhiệm Vụ
                _mode = ViewMode.Quest;
                _gridTitle = $"{WindowTitle} — Nhiệm Vụ";
                ScheduleRefresh();
                break;
            case 10: // Mở Thủ Khố
                _main.Ui.Windows.Open("inventory");
                Manager?.Close(WindowId);
                break;
            case 12: // Bán Trang Bị (Chủ Tiệm Tạp Hóa)
                _mode = ViewMode.Sell;
                _gridTitle = "Bán Trang Bị";
                ScheduleRefresh();
                break;
            case 13: // Cường Hóa và Hạ Cấp (Thợ Rèn)
                _mode = ViewMode.Enhance;
                _gridTitle = "Cường Hóa và Hạ Cấp";
                ScheduleRefresh();
                break;
            case 14: // Ghép 5 Mảnh Thiên Thạch -> Thiên Thạch (1 vàng)
                _main.Net.DoUiAction("combine_stone", "", "", 1);
                ScheduleRefresh();
                break;
            case 15: // Ghép 5 Thiên Thạch -> Thiên Thạch Tinh Thạch (4 vàng)
                _main.Net.DoUiAction("combine_stone", "", "", 2);
                ScheduleRefresh();
                break;
            case 115: // Khảm Đá Quý
                _main.Ui.Windows.Open("socket");
                Manager?.Close(WindowId);
                break;
            case 32: // Đối Thoại (Sứ Giả Tàng Kiếm bên trong phó bản)
            case 42: // Bắt Đầu Vượt Ải (Tử Quang Các Sứ Giả)
            case 130: // Khiêu Chiến Yêu Tháp
                _main.Net.DoUiAction("dungeon_next_stage");
                Manager?.Close(WindowId);
                break;
            case 33: // Rời Khỏi Tàng Kiếm Sơn Trang
            case 131: // Rời Yêu Tháp
                _main.Net.DoUiAction("leave_dungeon");
                Manager?.Close(WindowId);
                break;
            case 43: // Nhận Đồng Hành
                if (s.Companion == null && s.Progression.CompanionEssences.Count > 0)
                {
                    foreach (var child in _content.GetChildren()) { _content.RemoveChild(child); child.QueueFree(); }
                    SetContentSize(new Vector2(400, 320));
                    for (int i = 0; i < s.Progression.CompanionEssences.Count; i++)
                    {
                        int slot = i;
                        var core = s.Progression.CompanionEssences[i];
                        var btn = CreateMenuOptionButton($"Chân Nguyên {i+1} · Tư chất {core.Aptitude}/120", "Chọn để xuất chiến");
                        btn.Pressed += () => { _main.Net.DoUiAction("companion", "", "", slot); Manager?.Close(WindowId); };
                        _content.AddChild(btn);
                    }
                    break;
                }
                if (s.Companion == null) _main.Net.DoUiAction("companion");
                Manager?.Close(WindowId);
                break;
            case 44: // Tiến Cấp Đồng Hành
                _main.Net.DoUiAction("companion_advance");
                Manager?.Close(WindowId);
                break;
            case 48: // Thu Hồi Đồng Hành
                if (s.Companion != null) _main.Net.DoUiAction("companion");
                Manager?.Close(WindowId);
                break;
            case 46: // Tẩy Điểm Kỹ Năng (Võ Sư)
                ConfirmDialog.Ask("Tẩy toàn bộ điểm kỹ năng đã nâng?", () => _main.Net.DoUiAction("reset_skills"), "Tẩy điểm");
                break;
            case 138: // Tẩy Điểm Kinh Mạch (Võ Sư)
                ConfirmDialog.Ask("Tẩy toàn bộ điểm Kinh Mạch đã đả thông?", () => _main.Net.DoUiAction("kinhmach_reset"), "Tẩy điểm");
                break;
            case 140: // Tẩy Tiềm Năng (Võ Sư)
                ConfirmDialog.Ask("Tẩy toàn bộ điểm Tiềm Năng đã phân bổ?", () => _main.Net.DoUiAction("reset_potentials"), "Tẩy điểm");
                break;
            case 51: // Mật Thất Sư Môn
                _main.Net.DoUiAction("dungeon", "mat_that_su_mon");
                Manager?.Close(WindowId);
                break;
            case 74: // Thiết Lập Yến Tiệc Bang Hội (z1O)
                _main.Net.DoUiAction("yen_tiec", "setup");
                break;
            case 75: // Đổi Sách Kỹ Năng Đồng Hành - Sơ (z1o 1)
            case 76: // Đổi Sách Kỹ Năng Đồng Hành - Cao (z1o 2)
            case 77: // Đổi Tu Chân Yếu Quyết (z1o 3)
                _main.Net.DoUiAction("yen_tiec", "exchange", "", optId - 74);
                break;
            case 78: // Dâng Món Ăn (z1n)
                _main.Net.DoUiAction("yen_tiec", "offer");
                break;
            case 37: // Tỏa Yêu Chung (zg3)
            case 54: // Nâng Cấp Trang Bị Tử Quang Viêm Đế (zCC)
            case 80: // Nâng Cấp Trang Bị Long Đằng (zCA)
            case 122: // Nâng Cấp Trang Bị Phụng Vũ (zCq)
            case 83: // Vũ Khí Chiến Cuồng (cs8e2)
            case 119: // Vũ Khí Sát Tinh (bJ32)
            case 120: // Chiến Khí Sát Thần (ywvj)
            case 125: // Vô Cực Giới Chỉ (zXw 1)
            case 126: // Minh Tinh Giới Chỉ (zXw 2)
            case 67: // Triệu Hồi Sát Lục Quỷ Đế (lajys)
            case 68: // Cắm Du Long Kiếm (zK8)
            case 69: // Trận Pháp Thạch Cổ (xnhq)
            case 52: // Thú Cưỡi Đằng Vụ (zLl)
            case 53: // Đổi Quân Công Bài (zKh)
            case 106: // Phúc Lợi Bang Hội (z_s)
            case 112: // Vũ Khí Tinh Khắc (du9s)
            case 132: // Thưởng Cửu Tầng Yêu Tháp (zXi)
            case 97: // Tiết Hạ (z1h)
            case 100: // Thưởng Tích Lũy Diều Giấy (z13)
            case 101: // Ghép Kỷ Yếu (z1Z 1)
            case 102: // Ghép Lưu Bút (z1Z 2)
            case 103: // Tích Lũy Sử Dụng Kỷ Yếu (z1Y 1)
            case 104: // Tích Lũy Sử Dụng Lưu Bút (z1Y 2)
            case 108: // Tuyệt Thế Thần Binh Phù (zC0)
            case 116: // Đổi Túi Đá Quý Thường (VNS 1)
            case 117: // Đổi Túi Đá Quý May Mắn (VNS 2)
            case 136: // Đổi Xâu Tiền Cổ (Vpv)
            case 137: // Đổi Tiền Xu Cổ (Vpv)
            case 141: // Nhiệm Vụ Dã Tẩu tại NPC (z19)
                _main.Net.DoUiAction("event_npc", optId.ToString(), _binding?.UnitId ?? _rawUnitId ?? "");
                break;
            case 133: // Nhiệm Vụ Bang Hội (z_Q)
                _main.Net.DoUiAction("guild_quest");
                break;
            case 146: // Ngọn Lửa Ngũ Sắc (z1J)
                _main.Net.DoUiAction("thanh_hoa");
                break;
            case 90: // Nuôi Dưỡng Cây Tứ Linh (cnbo)
                _main.Net.DoUiAction("tu_linh", "nourish");
                break;
            case -90: // Tự động trồng cây Tứ Linh (Ah)
                _main.Net.DoUiAction("tu_linh", "auto");
                break;
            case 21: // Đổi Tiên Linh Quả (z1z)
                _main.Net.DoUiAction("tu_linh", "exchange");
                break;
            case 70: // Khiêu Chiến Cao Thủ Môn Phái (zXz)
                _main.Net.DoUiAction("cao_thu", _binding?.UnitId ?? _rawUnitId ?? "", "challenge");
                Manager?.Close(WindowId);
                break;
            case 71: // Giảm Cấp Độ Cao Thủ (zX2)
                _main.Net.DoUiAction("cao_thu", _binding?.UnitId ?? _rawUnitId ?? "", "reduce");
                break;
            case 72: // Lý Nguyên Khánh: Khiêu Chiến Nhất Phẩm Đường (pelr gọi các đợt của Yến Tiệc Long Môn)
            case 73: // Yến Tiệc Long Môn
                _main.Net.DoUiAction("dungeon", "yen_tiec_long_mon");
                Manager?.Close(WindowId);
                break;
            case 129: // Vào Yêu Tháp
                _main.Net.DoUiAction("dungeon", "cuu_tang_yeu_thap");
                Manager?.Close(WindowId);
                break;
            case 145: // Thánh Chiến Quang Minh Đỉnh
                _main.Net.DoUiAction("dungeon", "quang_minh_dinh");
                Manager?.Close(WindowId);
                break;
            case 148: // Lưu Điểm Hồi Sinh
                _main.Net.DoUiAction("save");
                break;
            case -100: // Fallback Trị Thương
                _main.Net.DoUiAction("heal");
                break;
            case -200: // Fallback Dungeon
                if (!string.IsNullOrEmpty(_npc?.DungeonId))
                {
                    _main.Net.DoUiAction("dungeon", _npc.DungeonId);
                    Manager?.Close(WindowId);
                }
                break;
            case -300: // Fallback Teleport
                _main.Ui.Windows.Open("map");
                Manager?.Close(WindowId);
                break;
            default:
                _main.Net.DoUiAction("direct_upgrade", "", "", optId);
                ScheduleRefresh();
                break;
        }
    }

    // ---- 2. CHẾ ĐỘ LƯỚI CỬA HÀNG 5×4 (20 Ô — Ảnh 1, 3, 4) ----

    private void BuildShopGridView(PlayerSession s)
    {
        SetContentSize(new Vector2(395, IsXaPhu ? 415 : 375));
        if (IsXaPhu)
        {
            BuildXaPhuTabs();
            if (_xaPhuTab == 1) { BuildXaPhuIndirect(s); return; }
            BuildXaPhuDirect(s);
            return;
        }

        var gridPanel = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        gridPanel.AddChild(grid);
        _content.AddChild(gridPanel);

        for (int i = 0; i < 20; i++)
        {
            var slotControl = new ItemSlot(56);
            int sid = i < _activeSlots.Count ? _activeSlots[i] : 0;
            var shopSlot = sid > 0 ? _main.Content.NpcCatalog.GetShopSlot(sid) : null;
            if (shopSlot != null)
            {
                var icon = string.IsNullOrEmpty(shopSlot.IconPath) ? null : UiAssets.Load(shopSlot.IconPath);
                slotControl.SetContent(icon, shopSlot.Title[..1], UiColors.ForRarity(ShopGear(shopSlot, s)?.Rarity ?? shopSlot.Rarity));
                var captured = shopSlot;
                slotControl.TooltipProvider = () => BuildShopSlotTooltip(captured, s);
                slotControl.LeftClicked = () => ClickShopSlot(captured, 1);
                slotControl.RightClicked = () => ClickShopSlot(captured, 1);
                slotControl.ShiftLeftClicked = () => ClickShopSlot(captured, 10);
            }
            else
            {
                slotControl.SetEmpty();
            }
            grid.AddChild(slotControl);
        }

        // Thanh chân cửa sổ chuẩn bản gốc: Tích lũy / Điểm phụ (trái) + Vàng + Bạc (phải)
        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 12);
        if (!string.IsNullOrEmpty(_activePointLabel) && !string.IsNullOrEmpty(_activePointKey))
        {
            int pts = s.Progression.GetPoint(_activePointKey);
            var ptLbl = ScreenKit.Text($"{_activePointLabel}: {UiTextFormatter.Number(pts)}", VlktTheme.FontSmall, new Color(0.92f, 0.95f, 0.92f), true);
            ptLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            foot.AddChild(ptLbl);
        }
        else
        {
            var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            foot.AddChild(spacer);
        }

        foot.AddChild(CurrencyFootItem(UiAssets.GoldIconPath, $"Vàng: {UiTextFormatter.Number(s.Inventory.Gold)}", new Color(1f, 0.84f, 0.25f)));
        foot.AddChild(CurrencyFootItem(UiAssets.SilverIconPath, $"Bạc: {UiTextFormatter.Number(s.Inventory.Silver)}", new Color(0.86f, 0.90f, 0.94f)));
        _content.AddChild(foot);

        // Thanh nút điều hướng nhỏ ở đáy (Quay lại menu nếu mở từ SHOP_TYPE_1, Trị thương nếu là Dược Điếm)
        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 8);
        if (_binding != null && _binding.ShopType == 1 && _binding.MenuOptionIds.Count > 0)
        {
            nav.AddChild(ScreenKit.Small("← Quay lại", () => { _mode = ViewMode.Menu; _gridTitle = ""; ScheduleRefresh(); }, 105));
        }
        if (_npc?.CanHealFull == true)
        {
            var hBtn = ScreenKit.Small("Trị thương", () => _main.Net.DoUiAction("heal"), 105);
            nav.AddChild(hBtn);
        }
        if (nav.GetChildCount() > 0) _content.AddChild(nav);
    }

    private static Control CurrencyFootItem(string iconPath, string text, Color color)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 4);
        row.AddChild(new TextureRect
        {
            Texture = UiAssets.Load(iconPath),
            CustomMinimumSize = new Vector2(18, 18),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        row.AddChild(ScreenKit.Text(text, VlktTheme.FontSmall, color, true));
        return row;
    }

    private void ClickShopSlot(NpcShopSlotDef slot, int qty)
    {
        bool isSpecialDirectSlot = slot.Id is 395 or 396 or 397 or 398
            or 90 or 91 or 92 or 93 or 94 or 95 or 105 or 106 or 638 or 639 or 737 or 738
            or 51 or 52 or 53 or 54 or 55 or 56 or 419 or 420 or 640 or 641 or 739 or 740
            or (>= 115 and <= 125) or 538 or 539
            or 30 or 31 or 32 or 36 or 37 or 38
            or (>= 76 and <= 82) or 107;
        if (slot.KimXa != null || (!isSpecialDirectSlot && slot.ActionKind == "craft_upgrade" && (slot.PriceGold >= 20 || !string.IsNullOrEmpty(slot.ReqEquipmentName))))
        {
            ConfirmDialog.Ask($"Xác nhận chế tạo / nâng cấp {slot.Title}?", () =>
            {
                _main.Net.DoUiAction("shop_slot", slot.Id.ToString(), "", 1);
                ScheduleRefresh();
            }, "Đồng ý");
            return;
        }
        _main.Net.DoUiAction("shop_slot", slot.Id.ToString(), "", qty);
        if (slot.Id == XaPhuTeleport.OwnSectSlot || slot.ActionKind is "teleport" or "dungeon_challenge" or "dungeon_enter" or "dungeon_reduce")
            Manager?.Close(WindowId);
        else
            ScheduleRefresh();
    }

    private ItemDefinition? ShopGear(NpcShopSlotDef slot, PlayerSession s)
    {
        string id = NpcShopLogic.OutputForBranch(slot, s.Entity);
        if (slot.UpgradeTargets.Count > 0)
        {
            var input = NpcShopLogic.FindPrerequisite(s.Inventory, slot, _main.Content.Items);
            if (input != null && slot.UpgradeTargets.TryGetValue(input.ItemId, out var target)) id = target;
        }
        return _main.Content.Items.TryGetValue(id, out var gear) && gear.Rank != null ? gear : null;
    }

    private string BuildShopSlotTooltip(NpcShopSlotDef slot, PlayerSession s)
    {
        var sb = new StringBuilder();
        var gear = ShopGear(slot, s);
        string titleCol = UiColors.Hex(UiColors.ForRarity(gear?.Rarity ?? slot.Rarity));
        sb.Append($"[b][color=#{titleCol}]{slot.Title}[/color][/b]\n\n");
        if (slot.KimXa is { } rule)
        {
            var piece = s.Progression.KimXa[rule.Part];
            sb.AppendLine($"{piece.Label} · Cấp {piece.Tier}/9 · +{piece.Enhance}/15");
            if (rule.Quote(s.Progression) is not { } cost) return sb + "Chưa đủ cấp hoặc đã đạt giới hạn.";
            sb.AppendLine($"Vàng: {s.Inventory.Gold:N0}/{cost.Gold:N0}");
            foreach (var (id, count) in cost.Materials)
                sb.AppendLine($"{_main.Content.Items[id].Name}: {s.Inventory.Bag.Where(x => x.ItemId == id).Sum(x => x.Quantity)}/{count}");
            return sb.ToString();
        }
        if (!string.IsNullOrWhiteSpace(slot.TooltipBbcode))
            sb.Append(slot.TooltipBbcode);
        if (gear?.Rank is { } rank)
        {
            var input = NpcShopLogic.FindPrerequisite(s.Inventory, slot, _main.Content.Items);
            var preview = new ItemInstance { ItemId = gear.Id, EnhanceLevel = input?.EnhanceLevel ?? 0 };
            if (input != null) preview.SocketedGems.AddRange(input.SocketedGems);
            string plus = preview.EnhanceLevel > 0 ? $" +{preview.EnhanceLevel}" : "";
            sb.Append($"\n\n{gear.Name}{plus}\nCấp trang bị: {rank.Level} · Lực chiến: {rank.Power(preview.EnhanceLevel)}");
            // Original shop text already lists affixes for fixed offers.
            var stats = GearStats.Modifiers(gear, preview, _main.Content.Items);
            bool fixedOffer = slot.OutputItemId == gear.Id;
            if (fixedOffer && !string.IsNullOrWhiteSpace(slot.TooltipBbcode))
                stats = stats.Take(gear.BaseModifiers.TakeWhile(m => m.Source is "armor-base" or "weapon-base").Count());
            foreach (var m in stats) sb.Append($"\n{StatLabels.Line(m)}");
            if (fixedOffer)
                foreach (var id in preview.SocketedGems)
                    if (_main.Content.Items.TryGetValue(id, out var gem)) sb.Append($"\n• {gem.Name}");
        }

        // Hiển thị nhanh tình trạng đáp ứng điều kiện của nhân vật
        var checks = new List<string>();
        if (slot.CraftMinRebirth > 0)
        {
            bool ok = s.Progression.ChuyenSinh >= slot.CraftMinRebirth;
            checks.Add($"[color=#{UiColors.Hex(ok ? UiColors.Good : UiColors.Error)}]Chuyển sinh: {s.Progression.ChuyenSinh}/{slot.CraftMinRebirth}[/color]");
        }
        if (slot.ResourceOutput.Length > 0)
            checks.Add($"Trong kho: {NpcShopLogic.ResourceCount(s.Progression, slot.ResourceOutput):N0} {slot.Title}");
        if (slot.PriceGold > 0)
        {
            bool ok = s.Inventory.Gold >= slot.PriceGold;
            checks.Add($"[color=#{UiColors.Hex(ok ? UiColors.Good : UiColors.Error)}]Vàng: {s.Inventory.Gold:N0}/{slot.PriceGold:N0}[/color]");
        }
        if (slot.PriceSilver > 0)
        {
            bool ok = s.Inventory.CanAffordSilver(slot.PriceSilver, reserveGold: Math.Max(0, slot.PriceGold));
            string bu = ok && s.Inventory.Silver < slot.PriceSilver ? " (dùng vàng bù)" : "";
            checks.Add($"[color=#{UiColors.Hex(ok ? UiColors.Good : UiColors.Error)}]Bạc: {s.Inventory.Silver:N0}/{slot.PriceSilver:N0}{bu}[/color]");
        }
        if (slot.PointCost > 0 && !string.IsNullOrEmpty(slot.PointType))
        {
            int cur = s.Progression.GetPoint(slot.PointType);
            bool ok = cur >= slot.PointCost;
            checks.Add($"[color=#{UiColors.Hex(ok ? UiColors.Good : UiColors.Error)}]{NpcShopLogic.PointDisplayName(slot.PointType)}: {cur:N0}/{slot.PointCost:N0}[/color]");
        }
        if (slot.RequiredBranch.Length > 0)
        {
            bool branchOk = s.Entity.SectId == slot.RequiredSect && s.Entity.Branch == slot.RequiredBranch;
            checks.Add($"[color=#{UiColors.Hex(branchOk ? UiColors.Good : UiColors.Error)}]{slot.BranchLabel}[/color]");
        }
        foreach (var mat in slot.ReqMaterials)
        {
            int have = mat.ResourceKey.Length > 0 ? NpcShopLogic.ResourceCount(s.Progression, mat.ResourceKey) : NpcShopLogic.CountMatchingMaterial(s.Inventory, mat, _main.Content.Items);
            if (slot.UsesThaiHuRings)
                have = (int)Math.Min(int.MaxValue,(long)have + NpcShopLogic.ResourceCount(s.Progression,"bat-quai:"+mat.ItemId));
            bool ok = have >= mat.Qty;
            checks.Add($"[color=#{UiColors.Hex(ok ? UiColors.Good : UiColors.Error)}]{mat.Name}: {have}/{mat.Qty}[/color]");
        }
        if (!string.IsNullOrWhiteSpace(slot.ReqEquipmentName))
        {
            var required = NpcShopLogic.FindPrerequisite(s.Inventory, slot, _main.Content.Items);
            if (required != null && _main.Content.Items.TryGetValue(required.ItemId, out var current))
                checks.Add($"[color=#{UiColors.Hex(UiColors.Good)}]Đã có: {current.Name}[/color]");
            else
                checks.Add($"[color=#{UiColors.Hex(UiColors.Error)}]Chưa có trong túi: {slot.ReqEquipmentName}[/color]");
        }
        if (checks.Count > 0)
        {
            sb.Append("\n\n[color=#9fb5b0]Hiện có:[/color]\n").Append(string.Join("\n", checks));
        }
        sb.Append(slot.ActionKind == "craft_upgrade"
            ? "\n[color=#9fb5b0]Bấm chuột: thực hiện một lần[/color]"
            : "\n[color=#9fb5b0]Bấm chuột: thực hiện · Shift+Bấm: mua x10[/color]");
        return sb.ToString();
    }

    // ---- 3. CHẾ ĐỘ BÁN TRANG BỊ (Chủ Tiệm Tạp Hóa — Option 12) ----

    private void BuildSellView(PlayerSession s)
    {
        SetContentSize(new Vector2(420, 460));
        _content.AddChild(ScreenKit.Text("Bấm để chọn nhiều vật phẩm rồi bấm \"Bán đã chọn\". Chuột phải: bán ngay một món.", VlktTheme.FontSmall, UiColors.TextDim, false));

        var sc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var grid = new GridContainer { Columns = 6 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        sc.AddChild(grid);
        _content.AddChild(sc);

        var sellable = s.Inventory.Bag.Where(i => _main.Content.Items.GetValueOrDefault(i.ItemId)?.SellPriceSilver > 0).ToList();
        // Bỏ những món đã chọn nhưng không còn trong túi (đã bán / đã dùng)
        _sellSelected.IntersectWith(sellable.Select(i => i.InstanceId));

        if (sellable.Count == 0)
        {
            _content.AddChild(ScreenKit.Text("Không có trang bị/vật phẩm nào có thể bán.", VlktTheme.FontSmall, UiColors.TextDim, false));
        }
        else
        {
            foreach (var inst in sellable)
            {
                var def = _main.Content.Items[inst.ItemId];
                var slot = new ItemSlot(56);
                var icon = string.IsNullOrEmpty(def.IconPath) ? null : UiAssets.Load(def.IconPath);
                string id = inst.InstanceId;
                int qty = inst.Quantity;
                bool sel = _sellSelected.Contains(id);
                slot.SetContent(icon, def.Name[..1], sel ? new Color(1f, 0.85f, 0.2f) : UiColors.ForRarity(def.Rarity), inst.Quantity, inst.EnhanceLevel);
                slot.SetSelected(sel);
                slot.TooltipProvider = () => ItemTooltip.Build(inst, s, _main.Content)
                    + $"\n[color=#ffd24a]Giá bán: {UiTextFormatter.Number((long)def.SellPriceSilver * qty)} bạc[/color]"
                    + "\n[color=#9fb5b0]Bấm: chọn/bỏ chọn · Chuột phải: bán ngay[/color]";
                slot.LeftClicked = () =>
                {
                    if (!_sellSelected.Remove(id)) _sellSelected.Add(id);
                    ScheduleRefresh();
                };
                slot.RightClicked = () => ConfirmDialog.Ask($"Bán {def.Name}{(qty > 1 ? $" x{qty}" : "")} lấy {UiTextFormatter.Number((long)def.SellPriceSilver * qty)} bạc?", () =>
                {
                    _sellSelected.Remove(id);
                    _main.Net.DoUiAction("sell", id, "", qty);
                    ScheduleRefresh();
                }, "Bán");
                grid.AddChild(slot);
            }
        }

        var chosen = sellable.Where(i => _sellSelected.Contains(i.InstanceId)).ToList();
        long total = chosen.Sum(i => (long)_main.Content.Items[i.ItemId].SellPriceSilver * i.Quantity);

        var pick = new HBoxContainer();
        pick.AddThemeConstantOverride("separation", 6);
        pick.AddChild(ScreenKit.Small("Chọn tất cả", () =>
        {
            foreach (var i in sellable) _sellSelected.Add(i.InstanceId);
            ScheduleRefresh();
        }, 95));
        pick.AddChild(ScreenKit.Small("Bỏ chọn", () => { _sellSelected.Clear(); ScheduleRefresh(); }, 80));
        var sellBtn = ScreenKit.Small(chosen.Count > 0 ? $"Bán đã chọn ({chosen.Count})" : "Bán đã chọn", () =>
        {
            var ids = chosen.Select(i => i.InstanceId).ToList();
            if (ids.Count == 0) return;
            ConfirmDialog.Ask($"Bán {ids.Count} món đã chọn lấy {UiTextFormatter.Number(total)} bạc?", () =>
            {
                _sellSelected.Clear();
                _main.Net.DoUiAction("sell_many", string.Join("|", ids));
                ScheduleRefresh();
            }, "Bán");
        }, 130);
        sellBtn.Disabled = chosen.Count == 0;
        sellBtn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        pick.AddChild(sellBtn);
        _content.AddChild(pick);
        if (chosen.Count > 0)
            _content.AddChild(ScreenKit.Text($"Đã chọn {chosen.Count} món · Tổng: {UiTextFormatter.Number(total)} bạc", VlktTheme.FontSmall, new Color(1f, 0.84f, 0.25f), false));

        var foot = new HBoxContainer();
        foot.AddChild(ScreenKit.Small("← Quay lại", () => { _mode = ViewMode.Menu; _gridTitle = ""; _sellSelected.Clear(); ScheduleRefresh(); }, 105));
        var money = ScreenKit.Text($"Vàng: {UiTextFormatter.Number(s.Inventory.Gold)}   Bạc: {UiTextFormatter.Number(s.Inventory.Silver)}", VlktTheme.FontSmall, new Color(1f, 0.84f, 0.25f), true, HorizontalAlignment.Right);
        money.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foot.AddChild(money);
        _content.AddChild(foot);
    }

    // ---- 4. CHẾ ĐỘ CƯỜNG HÓA & HẠ CẤP (Thợ Rèn Mãnh Nham / Lưu — Option 13) ----

    private void BuildEnhanceView(PlayerSession s)
    {
        SetContentSize(new Vector2(460, 440));
        var equips = s.Inventory.Equipped.Values.Concat(s.Inventory.Bag)
            .Where(i => _main.Content.Items.GetValueOrDefault(i.ItemId)?.Slot != EquipSlot.None)
            .ToList();

        if (equips.Count > 0 && !equips.Any(e => e.InstanceId == _selectedEnhanceInstanceId))
            _selectedEnhanceInstanceId = equips[0].InstanceId;

        _content.AddChild(ScreenKit.Text("Chọn trang bị (đang mặc hoặc trong túi) để Cường Hóa / Hạ Cấp:", VlktTheme.FontSmall, UiColors.TextDim, false));

        var sc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 150) };
        var grid = new GridContainer { Columns = 7 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        sc.AddChild(grid);
        _content.AddChild(sc);

        foreach (var inst in equips)
        {
            var def = _main.Content.Items[inst.ItemId];
            var slot = new ItemSlot(52);
            var icon = string.IsNullOrEmpty(def.IconPath) ? null : UiAssets.Load(def.IconPath);
            bool sel = inst.InstanceId == _selectedEnhanceInstanceId;
            slot.SetContent(icon, def.Name[..1], sel ? new Color(1f, 0.85f, 0.2f) : UiColors.ForRarity(def.Rarity), 1, inst.EnhanceLevel);
            slot.TooltipProvider = () => ItemTooltip.Build(inst, s, _main.Content);
            string id = inst.InstanceId;
            slot.LeftClicked = () => { _selectedEnhanceInstanceId = id; ScheduleRefresh(); };
            grid.AddChild(slot);
        }

        var selected = equips.FirstOrDefault(e => e.InstanceId == _selectedEnhanceInstanceId);
        if (selected != null && _main.Content.Items.TryGetValue(selected.ItemId, out var selDef))
        {
            var (goldCost, stoneId, stoneName, stoneQty) = EquipmentEnhanceLogic.GetEnhanceCost(selected.EnhanceLevel);
            int haveStone = s.Inventory.Bag.Where(i => i.ItemId == stoneId).Sum(i => i.Quantity);
            var card = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
            var cv = new VBoxContainer();
            cv.AddThemeConstantOverride("separation", 4);
            cv.AddChild(ScreenKit.Text($"{selDef.Name} (+{selected.EnhanceLevel})", VlktTheme.FontBody, UiColors.ForRarity(selDef.Rarity), true));
            string costText = selected.EnhanceLevel >= 15 ? "Đã đạt tối đa (+15)" :
                $"Yêu cầu lên +{selected.EnhanceLevel + 1}: {goldCost} Vàng (có {s.Inventory.Gold}) + {stoneQty} {stoneName} (có {haveStone})";
            cv.AddChild(ScreenKit.Text(costText, VlktTheme.FontSmall, UiColors.Text, false));
            var btnRow = new HBoxContainer();
            btnRow.AddThemeConstantOverride("separation", 8);
            var enhBtn = ScreenKit.Big("Cường Hóa", () => { _main.Net.DoUiAction("enhance_stone", selected.InstanceId); ScheduleRefresh(); }, 140, true);
            enhBtn.Disabled = selected.EnhanceLevel >= 15;
            var downBtn = ScreenKit.Small("Hạ Cấp (-1)", () => { _main.Net.DoUiAction("downgrade_equip", selected.InstanceId); ScheduleRefresh(); }, 110);
            downBtn.Disabled = selected.EnhanceLevel <= 0;
            btnRow.AddChild(enhBtn);
            btnRow.AddChild(downBtn);
            cv.AddChild(btnRow);
            card.AddChild(cv);
            _content.AddChild(card);
        }
        else
        {
            _content.AddChild(ScreenKit.Text("Chưa có trang bị nào để cường hóa.", VlktTheme.FontSmall, UiColors.TextDim, false));
        }

        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 8);
        foot.AddChild(ScreenKit.Small("← Quay lại", () => { _mode = ViewMode.Menu; _gridTitle = ""; ScheduleRefresh(); }, 105));
        foot.AddChild(ScreenKit.Small("Ghép Mảnh (5→1)", () => { _main.Net.DoUiAction("combine_stone", "", "", 1); ScheduleRefresh(); }, 135));
        foot.AddChild(ScreenKit.Small("Ghép Thiên Thạch", () => { _main.Net.DoUiAction("combine_stone", "", "", 2); ScheduleRefresh(); }, 135));
        _content.AddChild(foot);
    }

    // ---- 5. CHẾ ĐỘ NHIỆM VỤ (Option 1) ----

    private void BuildQuestView(PlayerSession s)
    {
        SetContentSize(new Vector2(480, 420));
        var sc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        sc.AddChild(list);
        _content.AddChild(sc);

        var qids = _npc?.QuestIds ?? new List<string>();
        if (qids.Count == 0)
        {
            list.AddChild(ScreenKit.Text("Hiện tại ta chưa có nhiệm vụ nào giao cho hiệp khách.", VlktTheme.FontSmall, UiColors.TextDim, false));
        }
        else
        {
            foreach (var qid in qids)
            {
                if (!_main.Content.Quests.TryGetValue(qid, out var q)) continue;
                var prog = s.Quests.FirstOrDefault(x => x.QuestId == qid);
                var card = new PanelContainer { ThemeTypeVariation = "InsetPanel" };
                var v = new VBoxContainer();
                v.AddChild(ScreenKit.Text(q.Title, VlktTheme.FontBody, UiColors.Accent, true));
                var d = ScreenKit.Text(q.Description, VlktTheme.FontSmall, UiColors.Text, false);
                d.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                d.CustomMinimumSize = new Vector2(410, 0);
                v.AddChild(d);
                v.AddChild(ScreenKit.Text(QuestLogWindow.RewardText(q, _main.Content), VlktTheme.FontSmall, UiColors.Good, false));
                bool lvOk = s.Entity.Level >= q.ReqLevel && s.Progression.ChuyenSinh >= q.ReqChuyenSinh;
                var btn = new Button { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
                string id = qid;
                if (prog == null) { btn.Text = "Nhận nhiệm vụ"; btn.Disabled = !lvOk; btn.Pressed += () => { _main.Net.DoUiAction("accept", id); ScheduleRefresh(); }; }
                else if (prog.Completed && !prog.TurnedIn) { btn.Text = "Trả nhiệm vụ"; btn.Pressed += () => { _main.Net.DoUiAction("turnin", id); ScheduleRefresh(); }; }
                else { btn.Text = prog.TurnedIn ? "Đã hoàn thành" : "Đang làm"; btn.Disabled = true; }
                v.AddChild(btn);
                card.AddChild(v);
                list.AddChild(card);
            }
        }

        _content.AddChild(ScreenKit.Small("← Quay lại", () => { _mode = ViewMode.Menu; _gridTitle = ""; ScheduleRefresh(); }, 105));
    }
}
