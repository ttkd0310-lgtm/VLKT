using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;
using VLKT.Presentation;

namespace VLKT.UI;

/// <summary>
/// Ngoại Hình: thú cưỡi, hình đồng hành, ngoại trang, vòng sáng và vũ khí. Bên trái là nhân vật xem trước,
/// bấm vào một dòng để thử món đó; nút bên phải để dùng, tháo hoặc đổi bằng huân chương.
/// </summary>
public partial class NgoaiHinhWindow : GameWindow
{
    private static readonly (string Title, NgoaiHinhKind[] Kinds)[] Pages =
    {
        ("Thú cưỡi", new[] { NgoaiHinhKind.ThuCuoi }), ("Đồng hành", new[] { NgoaiHinhKind.DongHanh }),
        ("Ngoại trang", new[] { NgoaiHinhKind.NgoaiTrang }), ("Vòng sáng", new[] { NgoaiHinhKind.VongSang }),
        ("Vũ khí", new[] { NgoaiHinhKind.VuKhi, NgoaiHinhKind.HieuUngVuKhi }),
    };

    private readonly MainController _main;
    private readonly List<(NgoaiHinhItem Item, PanelContainer Card, Label State, Button Use)> _rows = new();
    private Label _summary = null!, _trying = null!;
    private Button _clear = null!;
    private TabContainer _tabs = null!;
    private LookPreview _preview = null!;
    private NgoaiHinhItem? _trial;
    private double _tick;

    public NgoaiHinhWindow(MainController main)
    {
        _main = main;
        WindowId = "ngoaihinh"; WindowTitle = "Ngoại Hình";
        HelpText = "Mở dần theo cấp Lịch Duyệt, vài món đổi bằng Huân Chương Anh Hùng. Chỉ thú cưỡi tăng tốc chạy, các món khác chỉ đổi hình.";
        SetContentSize(new Vector2(860, 580));
    }

    protected override void Build()
    {
        var root = new HBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        Body.AddChild(root);

        var left = new VBoxContainer { CustomMinimumSize = new Vector2(320, 0) };
        left.AddThemeConstantOverride("separation", 6);
        _preview = new LookPreview { CustomMinimumSize = new Vector2(320, 440), SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddChild(_preview);
        _trying = Wrapped("", UiColors.TextDim);
        left.AddChild(_trying);
        _clear = ScreenKit.Small("Tháo hết ngoại trang", () => { _trial = null; _main.Net.DoUiAction("ngoai_hinh", "clear"); }, 200);
        left.AddChild(_clear);
        root.AddChild(left);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 6);
        _summary = Wrapped("", UiColors.GoldBright);
        right.AddChild(_summary);
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        right.AddChild(_tabs);
        root.AddChild(right);
        foreach (var (title, kinds) in Pages) BuildPage(title, kinds);
        _tabs.TabChanged += _ => { _trial = null; Refresh(); };
    }

    private static Label Wrapped(string text, Color color)
    {
        var l = ScreenKit.Text(text, VlktTheme.FontSmall, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return l;
    }

    private void BuildPage(string title, NgoaiHinhKind[] kinds)
    {
        var scroll = new ScrollContainer { Name = title, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(list);
        _tabs.AddChild(scroll);
        // Món mở theo cấp xếp từ thấp lên cao, món đổi huân chương để cuối.
        foreach (var item in NgoaiHinhRules.All.Where(i => kinds.Contains(i.Kind)).OrderBy(i => i.Medals > 0).ThenBy(i => i.Level).ThenBy(i => i.Medals))
            _rows.Add(BuildRow(list, item));
    }

    private (NgoaiHinhItem, PanelContainer, Label, Button) BuildRow(VBoxContainer list, NgoaiHinhItem item)
    {
        var card = ScreenKit.Card(null, 6);
        card.MouseFilter = MouseFilterEnum.Stop;
        card.MouseDefaultCursorShape = CursorShape.PointingHand;
        card.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            _trial = _trial == item ? null : item;
            Refresh();
        };
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(new TextureRect
        {
            Texture = UiAssets.Load(IconOf(item)), CustomMinimumSize = new Vector2(44, 44), MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        });
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        text.AddThemeConstantOverride("separation", 1);
        text.AddChild(ScreenKit.Text(item.Name, VlktTheme.FontSmall, UiColors.GoldBright));
        var state = Wrapped("", UiColors.Text);
        text.AddChild(state);
        row.AddChild(text);
        var use = ScreenKit.Small("Dùng", () => Press(item), 104);
        use.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(use);
        card.AddChild(row);
        list.AddChild(card);
        return (item, card, state, use);
    }

    private static string IconOf(NgoaiHinhItem i) => "icons/cosmetics/" + i.Kind switch
    {
        NgoaiHinhKind.ThuCuoi => $"BTNicon_thucuoi{i.Id}", NgoaiHinhKind.DongHanh => $"Pet_icon{i.Id}", NgoaiHinhKind.NgoaiTrang => $"ngoaitrang{i.Id}",
        NgoaiHinhKind.VongSang => $"vongsang_{i.Id}", NgoaiHinhKind.VuKhi => $"vukhiv{i.Id}", _ => "vukhiv4",
    } + ".png";

    private void Press(NgoaiHinhItem item)
    {
        var p = _main.Net.LocalSession?.Progression;
        if (p == null) return;
        if (NgoaiHinhRules.Unlocked(p, item))
        {
            _trial = null;
            _main.Net.DoUiAction("ngoai_hinh", "toggle", item.Kind.ToString(), item.Id);
        }
        else if (item.Medals > 0)
            ConfirmDialog.Ask($"Đổi {item.Name} với {item.Medals} Huân Chương Anh Hùng?",
                () => _main.Net.DoUiAction("ngoai_hinh", "buy", item.Kind.ToString(), item.Id), "Đổi");
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _summary == null) return;
        var p = s.Progression;
        int level = LichDuyetRules.Level(p);
        _summary.Text = $"Lịch Duyệt cấp {level}  ·  {UiTextFormatter.Number(p.HeroMedals)} Huân Chương Anh Hùng  ·  Ngoại trang {p.NgoaiHinh.Outfits.Count}/{NgoaiHinhRules.MaxOutfits}";
        _clear.Visible = _tabs.CurrentTab == 2;
        _clear.Disabled = p.NgoaiHinh.Outfits.Count == 0;
        string sectKey = $"{s.Entity.SectId}:{s.Entity.Branch}";
        foreach (var (item, card, state, use) in _rows)
        {
            bool open = item.Medals > 0 ? NgoaiHinhRules.Unlocked(p, item) : level >= item.Level, active = NgoaiHinhRules.IsActive(p, item);
            state.Text = Describe(item, s.Entity, open, sectKey);
            state.Modulate = open ? Colors.White : UiColors.TextDim;
            use.Text = open ? active ? "Tháo" : "Dùng" : item.Medals > 0 ? $"Đổi {item.Medals}" : $"Cấp {item.Level}";
            use.Disabled = !open && (item.Medals == 0 || p.HeroMedals < item.Medals);
            card.SelfModulate = active ? UiColors.GoldBright : item == _trial ? UiColors.Good : Colors.White;
        }
        RefreshPreview(s, sectKey);
    }

    private static string Describe(NgoaiHinhItem item, CombatEntity hero, bool open, string sectKey)
    {
        string source = open ? "Đã mở" : item.Medals > 0 ? $"Đổi {item.Medals} Huân Chương Anh Hùng" : $"Mở ở Lịch Duyệt cấp {item.Level}";
        if (item.Kind == NgoaiHinhKind.ThuCuoi && NgoaiHinhRules.Mount(item.Id) is { } m)
            return $"Tốc chạy +{NgoaiHinhRules.RideSpeed(hero, m):0} · cần {NgoaiHinhRules.RideRequirement(m)} · {source}";
        if (item.Kind == NgoaiHinhKind.VuKhi && HeroModels.For(sectKey) is { } glb && !HeroWeaponMounter.HasTier(glb, item.Id, UiAssets.RawDir))
            return $"Nhánh của bạn không có dáng này · {source}";
        return source;
    }

    private void RefreshPreview(PlayerSession s, string sectKey)
    {
        string raw = UiAssets.RawDir;
        int pet = _trial?.Kind == NgoaiHinhKind.DongHanh ? _trial.Id : NgoaiHinhRules.PetOf(s.Progression);
        if (_tabs.CurrentTab == 1 && pet > 0) _preview.ShowPet(pet, raw);
        else _preview.ShowHero(sectKey, WithTrial(NgoaiHinhRules.LookOf(s.Progression, s.Entity,
            s.Inventory.Equipped.TryGetValue(EquipSlot.Mount, out var worn) ? worn.ItemId : null)), raw);
        _trying.Text = _trial != null ? $"Đang xem thử: {_trial.Name}"
            : _tabs.CurrentTab == 0 ? $"Nhấn {Keybinds.Label("ride")} để lên hoặc xuống thú. Bấm vào một con để xem thử." : "Bấm vào một món để xem thử trên nhân vật.";
    }

    private NgoaiHinhLook WithTrial(NgoaiHinhLook look) => _trial == null ? look : _trial.Kind switch
    {
        NgoaiHinhKind.ThuCuoi => look with { Mount = _trial.Id },
        NgoaiHinhKind.VongSang => look with { Aura = _trial.Id },
        NgoaiHinhKind.VuKhi => look with { Weapon = _trial.Id },
        NgoaiHinhKind.HieuUngVuKhi => look with { Glow = true },
        NgoaiHinhKind.NgoaiTrang when !look.Outfits.Contains(_trial.Id) => look with { Outfits = look.Outfits.Append(_trial.Id).ToArray() },
        _ => look,
    };

    /// <summary>Mở đúng thẻ và món để chụp ảnh kiểm tra.</summary>
    public void Try(int tab, NgoaiHinhKind kind, int id)
    {
        _tabs.CurrentTab = tab;
        _trial = NgoaiHinhRules.Find(kind, id);
        Refresh();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible || (_tick += delta) < .4) return;
        _tick = 0;
        Refresh();
    }
}
