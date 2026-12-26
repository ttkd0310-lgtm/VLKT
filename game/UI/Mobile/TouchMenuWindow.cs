using System;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Menu điện thoại: gom mọi cửa sổ mà bản PC mở bằng phím tắt hoặc thanh nút dưới.</summary>
public partial class TouchMenuWindow : GameWindow
{
    private readonly MainController _main;
    private readonly Action<string> _open;

    public TouchMenuWindow(MainController main, Action<string> open)
    {
        _main = main;
        _open = open;
        WindowId = "touch_menu"; WindowTitle = "Menu";
        SetContentSize(new Vector2(780, 400));
    }

    protected override void Build()
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        Body.AddChild(v);
        var big = Grid(v, 7);
        foreach (var (id, name, icon) in new[]
        {
            ("character", "Nhân Vật", "icons/shop/KX_cuonghoa_ao.png"), ("inventory", "Hành Trang", "icons/shop/BTNruonghoatbat1.png"),
            ("skills", "Kỹ Năng", "icons/shop/BTNButton_kythuat.png"), ("mattich", "Mật Tịch", "ui/items/mattich_1_1.png"),
            ("lifeskill", "K.N Sống", "icons/shop/BTNButtonIcon_cuonghoa.png"), ("quests", "Nhiệm Vụ", "icons/shop/BTNButton_baodanh.png"),
            ("kinhmach", "Kinh Mạch", "icons/shop/BTNthuongchuyensinh1.png"),
        }) big.AddChild(IconButton(id, name, icon));

        var rest = Grid(v, 5);
        foreach (var (id, name) in new[]
        {
            ("map", "Bản Đồ"), ("guild", "Bang Hội"), ("progression", "Tiến Cấp"), ("lichduyet", "Lịch Duyệt"), ("activity", "Hoạt Động"),
            ("hoatbat", "Hoạt Bát"), ("wiki", "Wiki"), ("autoplay", "Cấu hình Auto"), ("test_sect", "Đổi Phái"), ("settings", "Cài Đặt"),
        }) rest.AddChild(TextButton(name, () => Go(id)));
        rest.AddChild(TextButton("Về Biện Kinh", () => ConfirmDialog.Ask("Dịch chuyển về Biện Kinh?", () => Go("test_home"))));
        rest.AddChild(TextButton("Lưu", () => Go("test_save")));
        if (WorldLayout.Active != null) rest.AddChild(TextButton("Ngự kiếm", () => { Manager?.Close(WindowId); _main.Net.DoUiAction("ngu_kiem"); }));
        rest.AddChild(TextButton("Thoát", () => Go("pause")));
    }

    private void Go(string id) { Manager?.Close(WindowId); _open(id); }

    private static GridContainer Grid(Container parent, int columns)
    {
        var g = new GridContainer { Columns = columns, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 8);
        g.AddThemeConstantOverride("v_separation", 8);
        parent.AddChild(g);
        return g;
    }

    private static Button TextButton(string name, Action act)
    {
        var b = new Button { Text = name, CustomMinimumSize = new Vector2(0, 58), SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
        b.Pressed += act;
        return b;
    }

    private Button IconButton(string id, string name, string icon)
    {
        var b = TextButton("", () => Go(id));
        b.CustomMinimumSize = new Vector2(100, 96);
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        v.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        v.AddChild(new TextureRect
        {
            Texture = UiAssets.Load(icon), CustomMinimumSize = new Vector2(52, 52), SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
        });
        var l = ScreenKit.Text(name, VlktTheme.FontSmall, UiColors.GoldBright, true, HorizontalAlignment.Center);
        l.MouseFilter = MouseFilterEnum.Ignore;
        v.AddChild(l);
        b.AddChild(v);
        return b;
    }
}
