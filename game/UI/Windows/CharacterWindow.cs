using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Nhân Vật (B): ô trang bị hai bên, model 3D ở giữa, tab Thuộc tính (chia nhóm, có tooltip) và tab Tiềm năng
/// (cộng vào điểm chờ, xem trước rồi mới Xác nhận hoặc Huỷ).
/// </summary>
public partial class CharacterWindow : GameWindow
{
    private static readonly EquipSlot[] LeftSlots = { EquipSlot.Helm, EquipSlot.Armor, EquipSlot.Pants, EquipSlot.Weapon, EquipSlot.Ring1, EquipSlot.Ring2 };
    private static readonly EquipSlot[] RightSlots = { EquipSlot.Book, EquipSlot.Mount, EquipSlot.KimXaCloak, EquipSlot.KimXaBoots, EquipSlot.KimXaBadge };
    private static readonly (string code, string name, string desc)[] Potentials =
    {
        ("-sm", "Sức mạnh", "Mỗi điểm: +2 ngoại công, +1 hồi sinh lực / 5 giây (một số phái khác)."),
        ("-nc", "Nội công", "Mỗi điểm: +2 nội công, +10 nội lực, +0,3 hồi nội lực / 5 giây (một số phái khác)."),
        ("-tp", "Thân pháp", "Mỗi điểm: +1 chính xác, +1 né tránh; tốc đánh tăng dần tới 400 (một số phái khác)."),
        ("-gc", "Gân cốt", "Mỗi điểm: +30 sinh lực; mỗi 24 điểm giảm 1% sát thương phải chịu (một số phái khác)."),
    };

    private readonly MainController _main;
    private readonly Dictionary<EquipSlot, ItemSlot> _equip = new();
    private readonly Dictionary<string, int> _pending = new();
    private readonly Label _name = ScreenKit.Text("", VlktTheme.FontHeader, UiColors.Accent, true, HorizontalAlignment.Center);
    private readonly Label _sub = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.TextDim, false, HorizontalAlignment.Center);
    private readonly Label _power = ScreenKit.Text("", VlktTheme.FontBody, UiColors.Text, true, HorizontalAlignment.Center);
    private readonly VBoxContainer _statsBox = new();
    private readonly VBoxContainer _potBox = new();
    private readonly Button _enhance = new() { Text = "Cường hoá ô đã chọn", FocusMode = Control.FocusModeEnum.None };
    private SectModelPreview _preview = null!;
    private string _previewSect = "";
    private EquipSlot _selected = EquipSlot.None;

    public CharacterWindow(MainController main)
    {
        _main = main;
        WindowId = "character"; WindowTitle = "Nhân Vật"; HotkeyHint = "B";
        HelpText = "Chuột phải vào trang bị để tháo. Bấm chọn một ô rồi bấm Cường hoá. Tab Tiềm năng: cộng điểm vào điểm chờ rồi bấm Xác nhận.";
        SetContentSize(TouchMode.Active ? new Vector2(740, 430) : new Vector2(560, 820));
    }

    protected override void Build()
    {
        // Điện thoại: màn hình ngang nên chỉ số nằm bên phải trang bị thay vì ở dưới.
        BoxContainer root = TouchMode.Active ? new HBoxContainer() : new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        Body.AddChild(root);

        var top = new HBoxContainer { CustomMinimumSize = new Vector2(0, 330) };
        top.AddThemeConstantOverride("separation", 8);
        top.AddChild(SlotColumn(LeftSlots));
        var mid = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        mid.AddChild(_name); mid.AddChild(_sub);
        _preview = new SectModelPreview(_main.World.RawDataDir) { SizeFlagsVertical = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(200, 200) };
        mid.AddChild(_preview);
        mid.AddChild(_power);
        top.AddChild(mid);
        top.AddChild(SlotColumn(RightSlots));
        root.AddChild(top);
        BoxContainer side = root;
        if (TouchMode.Active)
        {
            side = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            side.AddThemeConstantOverride("separation", 8);
            root.AddChild(side);
        }

        _enhance.Pressed += () => { if (_selected != EquipSlot.None) _main.Net.DoUiAction("enhance", _selected.ToString()); };
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        _enhance.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(_enhance);
        var titles = new Button { Text = "Danh Hiệu", FocusMode = Control.FocusModeEnum.None };
        titles.Pressed += () => _main.Ui.Windows.Open("titles");
        row.AddChild(titles);
        var rank = new Button { Text = "Lịch Duyệt", FocusMode = Control.FocusModeEnum.None };
        rank.Pressed += () => _main.Ui.Windows.Open("lichduyet");
        row.AddChild(rank);
        side.AddChild(row);

        var tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var statScroll = new ScrollContainer { Name = "Thuộc tính" };
        _statsBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        statScroll.AddChild(_statsBox);
        tabs.AddChild(statScroll);
        _potBox.Name = "Tiềm năng";
        tabs.AddChild(_potBox);
        side.AddChild(tabs);
    }

    private Control SlotColumn(EquipSlot[] slots)
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        foreach (var es in slots)
        {
            var box = new VBoxContainer();
            var slot = new ItemSlot(54);
            _equip[es] = slot;
            box.AddChild(slot);
            var l = ScreenKit.Text(UiTextFormatter.Slot(es), VlktTheme.FontTiny, UiColors.TextDim, false, HorizontalAlignment.Center);
            box.AddChild(l);
            v.AddChild(box);
        }
        return v;
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _statsBox == null) return;
        var e = s.Entity;
        var st = e.GetEffectiveStats();
        _name.Text = e.Name;
        _sub.Text = $"{UiTextFormatter.Sect(_main.Content, e.SectId)} · {UiTextFormatter.Branch(_main.Content, e.SectId, e.Branch)}\nCấp {e.Level} · Chuyển Sinh {s.Progression.ChuyenSinh}";
        _power.Text = $"Lực chiến {UiTextFormatter.Number(CombatPowerCalculator.Calculate(st, s.Progression))}";
        string sectKey = $"{e.SectId}:{e.Branch}";
        if (_previewSect != sectKey) { _previewSect = sectKey; _preview.ShowSect(sectKey); }
        RefreshEquipment(s);
        RefreshStats(e, st);
        RefreshPotentials(e);
    }

    private void RefreshEquipment(PlayerSession s)
    {
        foreach (var (es, slot) in _equip)
        {
            slot.LeftClicked = () => { _selected = es; Refresh(); };
            if (!s.Inventory.Equipped.TryGetValue(es, out var inst))
            {
                if (KimXaRule.PartOf(es) is >= 0 and var part && s.Progression.KimXa[part].Tier > 0) { ShowKimXa(slot, es, part, s.Progression); continue; }
                slot.SetEmpty(es == _selected ? UiColors.Accent : null);
                slot.RightClicked = null; slot.DragData = null;
                slot.TooltipProvider = () => $"[b]{UiTextFormatter.Slot(es)}[/b]\n[color=#9fb5b0]{(KimXaRule.PartOf(es) >= 0 ? "Chưa có. Chế tạo ở Mạc Tam tại Đại Lý, làm xong là mặc luôn." : "Trống. Chuột phải vật phẩm trong Hành Trang để mặc.")}[/color]";
                continue;
            }
            var def = _main.Content.Items.GetValueOrDefault(inst.ItemId);
            var icon = def == null || string.IsNullOrEmpty(def.IconPath) ? null : UiAssets.Load(def.IconPath);
            slot.SetContent(icon, (def?.Name ?? "?")[..1], es == _selected ? UiColors.Accent : UiColors.ForRarity(def?.Rarity ?? ItemRarity.Common), 0, inst.EnhanceLevel);
            slot.TooltipProvider = () => ItemTooltip.Build(inst, s, _main.Content) + "\n[color=#9fb5b0]Chuột phải: tháo[/color]";
            slot.RightClicked = () => _main.Net.DoUiAction("unequip", es.ToString());
        }
        bool has = _selected != EquipSlot.None && s.Inventory.Equipped.ContainsKey(_selected);
        int plus = has ? s.Inventory.Equipped[_selected].EnhanceLevel : 0;
        _enhance.Disabled = !has || plus >= 15;
        _enhance.Text = !has && KimXaRule.PartOf(_selected) >= 0 ? "Kim Xà: cường hoá ở Mạc Tam tại Đại Lý" : !has ? "Chọn một trang bị để cường hoá" : plus >= 15 ? "Đã đạt tối đa (+15)"
            : $"Cường hoá {UiTextFormatter.Slot(_selected)} (+{plus} → +{plus + 1})";
    }

    /// <summary>Kim Xà chế ở Mạc Tam không nằm trong hành trang mà gắn thẳng vào nhân vật, nên lấy từ tiến trình.</summary>
    private void ShowKimXa(ItemSlot slot, EquipSlot es, int part, ProgressionState p)
    {
        var piece = p.KimXa[part];
        var def = _main.Content.Items.GetValueOrDefault(KimXaRule.ItemId(part, piece.Tier));
        var color = UiColors.ForRarity(def?.Rarity ?? ItemRarity.Gold);
        string name = def?.Name ?? $"{UiTextFormatter.Slot(es)} Cấp {piece.Tier}";
        var icon = def == null || string.IsNullOrEmpty(def.IconPath) ? null : UiAssets.Load(def.IconPath);
        slot.SetContent(icon, name[..1], es == _selected ? UiColors.Accent : color, 0, piece.Enhance);
        slot.RightClicked = null; slot.DragData = null;
        slot.TooltipProvider = () =>
        {
            string plus = piece.Enhance > 0 ? $" +{piece.Enhance}" : "";
            string stats = string.Concat(KimXaRule.PieceModifiers(p.KimXa, part).Select(m => $"\n[color=#{UiColors.Hex(UiColors.Link)}]{StatLabels.Line(m)}[/color]"));
            string set = p.KimXaTier > 0
                ? $"\n\n[color=#ffd24a]Thuộc tính bộ cấp {p.KimXaTier}:[/color]" + string.Concat(KimXaRule.Modifiers(new KimXaPiece[] { new(), new(), new() }, p.KimXaTier).Select(m => $"\n[color=#{UiColors.Hex(UiColors.Good)}]{StatLabels.Line(m)}[/color]"))
                : "\n\n[color=#9fb5b0]Đủ ba món cùng hệ thì có thêm thuộc tính bộ.[/color]";
            return $"[b][color=#{UiColors.Hex(color)}]{name}{plus}[/color][/b]\nHệ: {piece.Label}{stats}{set}\n\n[color=#9fb5b0]Nâng cấp, đổi hệ và cường hoá ở Mạc Tam tại Đại Lý.[/color]";
        };
    }

    private void RefreshStats(CombatEntity e, CombatStats st)
    {
        foreach (var c in _statsBox.GetChildren()) { _statsBox.RemoveChild(c); c.QueueFree(); }
        Group("Cơ bản", new (string, string, string)[]
        {
            ("Sinh lực", $"{UiTextFormatter.Number((long)e.CurrentHp)} / {UiTextFormatter.Number((long)st.MaxHp)}", "Về 0 là bị hạ gục."),
            ("Nội lực", $"{UiTextFormatter.Number((long)e.CurrentMp)} / {UiTextFormatter.Number((long)st.MaxMp)}", "Tiêu hao khi dùng chiêu."),
            ("Hệ", UiTextFormatter.Element(st.Element), "Hệ ngũ hành của nhân vật, ảnh hưởng khắc chế."),
            ("Tốc chạy", $"{st.EffectiveMoveSpeed:F0}", "Tốc độ di chuyển."),
        });
        Group("Tấn công", new (string, string, string)[]
        {
            ("Ngoại công", UiTextFormatter.Number((long)st.NgoaiCong), "Sức mạnh đòn đánh vật lý."),
            ("Nội công", UiTextFormatter.Number((long)st.NoiKich), "Sức mạnh chiêu thức nội lực."),
            ("Phá địch", UiTextFormatter.Percent(st.PhaDichPct, 0), "Bỏ qua phần trăm phòng thủ của đối phương."),
            ("Chính xác", RawStat(st.ChinhXac, st.ChinhXacPct), "Trừ vào né tránh của mục tiêu."),
            ("Bạo kích", $"{RawStat(st.BaoKich, st.BaoKichPct)} ({JassCombatCurves.SelfCritPct(st):0}%)", "Tỉ lệ bạo kích khi mục tiêu không có phòng thủ bạo kích (5–40%)."),
            ("Sát thương bạo kích", UiTextFormatter.Percent(st.StBaoKichPct, 0), "Hệ số sát thương khi bạo kích (1,3–4 lần sau khi trừ giảm của mục tiêu)."),
            ("Tốc đánh", $"{st.TocDanh:F0} ({st.AttackCooldownSeconds:0.00} giây/đòn)", "Hồi chiêu đánh = (500 − tốc đánh) × 0,005 giây, tối đa 400."),
        });
        Group("Phòng thủ", new (string, string, string)[]
        {
            ("Ngoại phòng", UiTextFormatter.Number((long)st.NgoaiPhong), "Giảm sát thương vật lý nhận vào."),
            ("Nội phòng", UiTextFormatter.Number((long)st.NoiPhong), "Giảm sát thương nội lực nhận vào."),
            ("Vô cụ", UiTextFormatter.Percent(st.VoCuPct, 0), "Giảm sát thương phải chịu từ quái."),
            ("Né tránh", $"{RawStat(st.NeTranh, st.NeTranhPct)} ({JassCombatCurves.SelfDodgePct(st):0}%)", "Tỉ lệ né khi đối phương không có chính xác (5–40%)."),
            ("Phòng thủ bạo kích", RawStat(st.PhongThuBaoKich, st.PhongThuBaoKichPct), "Trừ vào bạo kích của đối phương."),
        });
    }

    /// <summary>Số thô như bảng gốc; kèm phần % nhân thêm nếu có.</summary>
    private static string RawStat(double raw, double pct)
        => pct > 0 ? $"{raw:0} (+{pct * 100:0}%)" : $"{raw:0}";

    private void Group(string title, (string name, string value, string tip)[] rows)
    {
        var h = ScreenKit.Text(title, VlktTheme.FontBody, UiColors.Accent, false);
        _statsBox.AddChild(h);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 24);
        foreach (var (n, v, tip) in rows)
        {
            var l = ScreenKit.Text(n, VlktTheme.FontSmall, UiColors.TextDim, false);
            l.MouseFilter = Control.MouseFilterEnum.Stop;
            TooltipService.Attach(l, $"[b]{n}[/b]\n{tip}");
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            grid.AddChild(l);
            grid.AddChild(ScreenKit.Text(v, VlktTheme.FontSmall, UiColors.Text, false, HorizontalAlignment.Right));
        }
        _statsBox.AddChild(grid);
    }

    private int PendingTotal => _pending.Values.Sum();

    private void RefreshPotentials(CombatEntity e)
    {
        foreach (var c in _potBox.GetChildren()) { _potBox.RemoveChild(c); c.QueueFree(); }
        int unspent = e.Potentials.UnspentPoints;
        int left = unspent - PendingTotal;
        _potBox.AddChild(ScreenKit.Text($"Điểm tiềm năng còn lại: {left}", VlktTheme.FontBody, left > 0 ? UiColors.Good : UiColors.TextDim, true));
        int cap = e.Potentials.PerStatCap;
        _potBox.AddChild(ScreenKit.Text($"Giới hạn cộng mỗi thuộc tính: {cap} (một nửa tổng điểm, mỗi cấp +2)", VlktTheme.FontTiny, UiColors.TextDim, false));
        foreach (var (code, name, desc) in Potentials)
        {
            int cur = (e.IsPlayer ? JassCombatCurves.StartingPotential : 0) + code switch { "-sm" => e.Potentials.SucManh, "-nc" => e.Potentials.NoiCong, "-tp" => e.Potentials.ThanPhap, _ => e.Potentials.GanCot };
            int add = _pending.GetValueOrDefault(code, 0);
            int room = e.Potentials.RoomFor(code) - add;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var lbl = ScreenKit.Text(name, VlktTheme.FontBody, UiColors.Text, false);
            lbl.CustomMinimumSize = new Vector2(100, 0); lbl.MouseFilter = Control.MouseFilterEnum.Stop;
            TooltipService.Attach(lbl, $"[b]{name}[/b]\n{desc}");
            row.AddChild(lbl);
            row.AddChild(ScreenKit.Text(add > 0 ? $"{cur} → {cur + add}" : $"{cur}", VlktTheme.FontBody, add > 0 ? UiColors.Good : UiColors.Text, false));
            var sp = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; row.AddChild(sp);
            foreach (int n in new[] { 1, 5, 10 })
            {
                var b = new Button { Text = $"+{n}", Disabled = left < n || room < n, FocusMode = Control.FocusModeEnum.None };
                string c = code; int amount = n;
                b.Pressed += () => { _pending[c] = _pending.GetValueOrDefault(c, 0) + amount; Refresh(); };
                row.AddChild(b);
            }
            _potBox.AddChild(row);
        }
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 8);
        var ok = new Button { Text = "Xác nhận", Disabled = PendingTotal == 0, FocusMode = Control.FocusModeEnum.None };
        ok.Pressed += () =>
        {
            foreach (var (c, n) in _pending.ToList()) if (n > 0) _main.Net.DoUiAction("potential", c, "", n);
            _pending.Clear();
        };
        var cancel = new Button { Text = "Huỷ", Disabled = PendingTotal == 0, FocusMode = Control.FocusModeEnum.None };
        cancel.Pressed += () => { _pending.Clear(); Refresh(); };
        actions.AddChild(ok); actions.AddChild(cancel);
        _potBox.AddChild(actions);
        _potBox.AddChild(ScreenKit.Text("Mẹo: có thể gõ -sm, -nc, -tp, -gc kèm số vào khung chat để cộng nhanh.", VlktTheme.FontTiny, UiColors.TextDim, false));
    }
}
