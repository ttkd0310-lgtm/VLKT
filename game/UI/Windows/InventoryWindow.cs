using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

public partial class InventoryWindow : GameWindow
{
    private readonly MainController _main;
    private readonly List<InventorySectionView> _sections = new();
    private readonly List<Button> _tabs = new();
    private readonly LineEdit _search = new() { Name = "BagSearch", PlaceholderText = "Tìm vật phẩm…", ClearButtonEnabled = true, MaxLength = 100, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly OptionButton _rarity = new();
    private readonly CheckBox _usable = new() { Text = "Đủ cấp dùng" };
    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill, FollowFocus = true };
    private Label _silver = null!, _gold = null!, _count = null!;
    private Button _coMauBtn = null!, _linhDieuBtn = null!;
    private string _query = "";
    private readonly HashSet<string> _fresh = new();

    public InventoryWindow(MainController main)
    {
        _main = main;
        WindowId = "inventory"; WindowTitle = "Hành Trang"; HotkeyHint = "I";
        HelpText = "Chuột phải để dùng hoặc mặc. Shift + chuột trái để tách chồng. Kéo trong nhóm để đổi chỗ, kéo ra ngoài để vứt. Chấm vàng đánh dấu đồ mới, nền đỏ báo chưa đủ cấp hoặc chuyển sinh.";
        SetContentSize(TouchMode.Active ? new Vector2(610, 430) : new Vector2(668, 626));
    }

    protected override void Build()
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        Body.AddChild(v);
        var top = new HBoxContainer();
        v.AddChild(top);
        top.AddChild(_search);
        var timer = new Timer { OneShot = true, WaitTime = 0.15 };
        AddChild(timer);
        _search.TextChanged += _ => timer.Start();
        timer.Timeout += () => { _query = _search.Text.Trim(); Refresh(); };
        _search.TextSubmitted += _ => _search.ReleaseFocus();
        foreach (var label in new[] { "Mọi độ hiếm", "Lục trở lên", "Lam trở lên", "Tím trở lên", "Hoàng Kim +", "Bạch Kim" })
            _rarity.AddItem(label);
        _rarity.ItemSelected += _ => Refresh();
        _usable.Toggled += _ => Refresh();
        top.AddChild(_rarity);
        top.AddChild(_usable);
        top.AddChild(ScreenKit.Small("Sắp xếp", () => _main.Net.DoUiAction("sort"), 100));

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        v.AddChild(body);
        var tabs = new VBoxContainer { CustomMinimumSize = new Vector2(TouchMode.Active ? 128 : 155, 0) };
        body.AddChild(tabs);
        foreach (string label in new[] { "Tất cả", "Trang bị", "Tiêu hao", "Nguyên liệu & Đá", "Đặc biệt" })
        {
            int index = _tabs.Count;
            var tab = new Button { Text = label, ToggleMode = true, CustomMinimumSize = new Vector2(0, 38) };
            tab.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
            tab.Pressed += () =>
            {
                UiSettings.InventoryTab = index;
                if (index > 0) UiSettings.InventoryCollapsed &= ~(1 << (index - 1));
                UiSettings.Save();
                _scroll.ScrollVertical = 0;
                Refresh();
            };
            _tabs.Add(tab);
            tabs.AddChild(tab);
        }
        var card = new PanelContainer { ThemeTypeVariation = "InsetPanel", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(card);
        card.AddChild(_scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 10);
        _scroll.AddChild(list);
        foreach (var category in System.Enum.GetValues<ItemCategory>())
            _sections.Add(new InventorySectionView(category, list, Refresh));

        // Thanh tiền tệ dùng icon PNG gốc
        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", 8);
        var silverIcon = new TextureRect { Texture = UiAssets.Load(UiAssets.SilverIconPath), CustomMinimumSize = new Vector2(20, 20), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        _silver = ScreenKit.Text("", VlktTheme.FontBody, new Color(0.88f, 0.91f, 0.95f), true);
        var goldIcon = new TextureRect { Texture = UiAssets.Load(UiAssets.GoldIconPath), CustomMinimumSize = new Vector2(20, 20), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        _gold = ScreenKit.Text("", VlktTheme.FontBody, UiColors.GoldBright, true);
        _count = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.TextDim, false, HorizontalAlignment.Right);
        _count.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foot.AddChild(silverIcon); foot.AddChild(_silver);
        foot.AddChild(new Control { CustomMinimumSize = new Vector2(8, 0) });
        foot.AddChild(goldIcon); foot.AddChild(_gold);
        foot.AddChild(_count);
        v.AddChild(foot);

        // Các nút tiện ích ở đáy hành trang
        var tools = new HBoxContainer();
        tools.AddThemeConstantOverride("separation", 6);
        var gem = ScreenKit.Small("Khảm Đá", () => _main.Ui.Windows.Open("socket"), 102);
        TooltipService.Attach(gem, "Mở cửa sổ khảm đá vào trang bị.");
        var mt = ScreenKit.Small("Mật Tịch", () => _main.Ui.Windows.Open("mattich"), 102);
        TooltipService.Attach(mt, "Mở cửa sổ Mật Tịch & Yếu Quyết (Y).");
        var ch = ScreenKit.Small("Nhân Vật", () => _main.Ui.Windows.Open("character"), 102);
        TooltipService.Attach(ch, "Mở cửa sổ trang bị Nhân Vật (B).");
        tools.AddChild(gem); tools.AddChild(mt); tools.AddChild(ch);
        _coMauBtn = ScreenKit.Small("Cổ Mẫu", () => _main.Ui.Windows.Open("comau"), 102);
        TooltipService.Attach(_coMauBtn, "Xem Cổ Mẫu và cho Cổ Mẫu ăn (Ngũ Độc Cổ Sư).");
        _coMauBtn.Visible = false;
        tools.AddChild(_coMauBtn);
        _linhDieuBtn = ScreenKit.Small("Linh Điêu", () => _main.Ui.Windows.Open("linhdieu"), 102);
        TooltipService.Attach(_linhDieuBtn, "Xem Linh Điêu và cho Linh Điêu dùng Mật Quả (Thúy Yên Linh Nữ).");
        _linhDieuBtn.Visible = false;
        tools.AddChild(_linhDieuBtn);
        v.AddChild(tools);
    }

    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree() || e is not InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false }
            || (!_search.HasFocus() && (_search.Text.Length == 0 || Manager?.OpenIds.LastOrDefault() != WindowId))) return;
        _search.Clear();
        _query = "";
        _search.ReleaseFocus();
        Refresh();
        GetViewport().SetInputAsHandled();
    }

    public override void OnOpened()
    {
        _fresh.Clear();
        Refresh();
        _tabs[UiSettings.InventoryTab].GrabFocus();
        GD.Print($"[Inventory] open tab={UiSettings.InventoryTab} count={_main.Net.LocalSession?.Inventory.Bag.Count}");
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _sections.Count == 0 || !Visible) return;
        var inv = s.Inventory;
        _coMauBtn.Visible = CoMauRules.HasCoMau(s.Entity, _main.Content.Skills);
        _linhDieuBtn.Visible = LinhDieuRules.HasLinhDieu(s.Entity, _main.Content.Skills);
        _silver.Text = $"Bạc {UiTextFormatter.Number(inv.Silver)}";
        _gold.Text = $"Vàng {UiTextFormatter.Number(inv.Gold)}";
        _count.Text = $"{inv.Bag.Count} món";
        for (int i = 0; i < _tabs.Count; i++)
        {
            bool active = UiSettings.InventoryTab == i;
            _tabs[i].SetPressedNoSignal(active);
            _tabs[i].AddThemeColorOverride("font_color", active ? UiColors.GoldBright : UiColors.TextDim);
        }
        var seen = _main.Hud.SeenBagItems;
        foreach (var equipped in inv.Equipped.Values) seen.Add(equipped.InstanceId);
        if (seen.Count > inv.Bag.Count + inv.Equipped.Count + 128)
        {
            seen.IntersectWith(inv.Bag.Concat(inv.Equipped.Values).Select(item => item.InstanceId));
            _fresh.IntersectWith(seen);
        }
        foreach (var section in _sections) section.Items.Clear();
        foreach (var item in inv.Bag)
        {
            if (seen.Add(item.InstanceId)) _fresh.Add(item.InstanceId);
            _sections[(int)Category(item)].Items.Add(item);
        }
        bool filtering = _query.Length > 0 || _rarity.Selected > 0 || _usable.ButtonPressed;
        foreach (var section in _sections)
            section.Render(filtering, (slot, item, target) => Bind(slot, item, target, section.Category, s));
    }
}
