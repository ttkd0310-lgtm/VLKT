using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Thời Gian Hoạt Động (TAB) chuẩn VLKT 2.396:
/// bảng 4 cột (Phụ Bản · Boss Hoạt Động · Boss Hoàng Kim x2), dùng toàn bộ icon PNG gốc của game,
/// đồng hồ đếm ngược MM:SS đổi màu theo độ khẩn cấp, có bộ lọc nhanh và click để mở Bản Đồ / Phụ Bản.
/// </summary>
public partial class ActivityTimerWindow : GameWindow
{
    private sealed record ActivityEntry(string Name, int Column, int Slot, string Location, string IconPath)
    {
        public bool IsHoangKim => Slot >= 12;
    }

    private static readonly ActivityEntry[] Entries =
    {
        // Cột 0: Phụ Bản (100% icon cắt trực tiếp từ FrameUI_ThoiGianHoatDong3.png)
        new("Tàng Kiếm", 0, ActivityTable.TangKiem, "Sứ Giả Tàng Kiếm", "ui/exact/pb_tang_kiem.png"),
        new("Thái Hư", 0, ActivityTable.ThaiHu, "Thần Du Chân Nhân (Đại Lý)", "ui/exact/pb_thai_hu.png"),
        new("Sát Thủ Đường", 0, ActivityTable.SatThuDuong, "Nam Nhân Thần Bí (Trúc Ty Động)", "ui/exact/pb_sat_thu.png"),
        new("Lương Sơn Bạc", 0, ActivityTable.LuongSonBac, "Tống Giang (Lương Sơn Bạc)", "ui/exact/pb_luong_son.png"),
        new("Long Môn Yến", 0, ActivityTable.LongMonYen, "Long Môn Khách Điếm", "ui/exact/pb_long_mon.png"),
        new("Tài Nguyên", 0, ActivityTable.TaiNguyen, "Rương Tài Nguyên ở 4 khu ngẫu nhiên", "ui/exact/pb_tai_nguyen.png"),

        // Cột 1: Boss Hoạt Động
        new("Tần Lăng 2", 1, ActivityTable.TanLang, "Tần Lăng: Tượng Binh Mã Thủ Lĩnh", "ui/exact/boss_tan_lang_2.png"),
        new("Tần Lăng 1", 1, ActivityTable.TanLangLangChu, "Khu Tần Lăng: Thủ Lăng Cơ Quan Nhân, Quỷ Mẫu hoặc Trấn Mộ Thú", "ui/exact/boss_tan_lang_1.png"),
        new("Quỷ Môn", 1, ActivityTable.QuyMon, "Quỷ Môn Hồi Lang", "ui/exact/boss_quy_mon.png"),
        new("Cao Thủ Phái", 1, ActivityTable.CaoThu, "Đỉnh Môn Phái", "ui/exact/boss_cao_thu_phai.png"),

        // Cột 2: Boss Hoàng Kim (nhóm 1); khu vực lấy từ HoangKimBossDef.Location
        new("Nguyệt Lượng", 2, 12, "", "ui/exact/boss_nguyet_luong.png"),
        new("Độc Vĩ Hạt", 2, 13, "", "ui/exact/boss_doc_vi_hat.png"),
        new("Cá Sấu Chúa", 2, 14, "", "ui/exact/boss_ca_sau.png"),
        new("Hổ Vương", 2, 15, "", "ui/exact/boss_ho_vuong.png"),
        new("Mị Ảnh Hồ Ly", 2, 16, "", "ui/exact/boss_ho_ly.png"),
        new("Độc Giác Thú", 2, 17, "", "ui/exact/boss_doc_giac.png"),

        // Cột 3: Boss Hoàng Kim (nhóm 2)
        new("Như Hoa", 3, 18, "", "ui/exact/boss_nhu_hoa.png"),
        new("Lam Ngọc Châu", 3, 19, "", "ui/exact/boss_lam_ngoc.png"),
        new("Hỏa Kỳ Lân", 3, 20, "", "ui/exact/boss_hoa_ky_lan.png"),
        new("Địa Sát Thi", 3, 21, "", "ui/exact/boss_dia_sat_thi.png"),
        new("Phi Thường", 3, 22, "", "ui/exact/boss_phi_thuong.png"),
        new("Hoàng Long", 3, 23, "", "ui/exact/boss_hoang_long.png"),
    };

    private static readonly string[] ColumnHeaders = { "Phụ Bản", "Boss\nHoạt Động", "Boss\nHoàng Kim", "Boss\nHoàng Kim" };

    private readonly MainController _main;
    private readonly List<(ActivityEntry entry, Label timer, PanelContainer card)> _cells = new();
    private readonly Dictionary<int, Button> _filterButtons = new();
    private int _filterCol = -1;
    private double _accum;

    public ActivityTimerWindow(MainController main)
    {
        _main = main;
        WindowId = "activity"; WindowTitle = "Thời Gian Hoạt Động"; HotkeyHint = "TAB";
        HelpText = "Theo dõi thời gian mở Phụ Bản và xuất hiện Boss Hoàng Kim. Xanh lá: sắp mở (< 2 phút) hoặc đang mở; Vàng: sắp tới (< 5 phút). Bấm vào ô để mở Bản Đồ.";
        SetContentSize(new Vector2(624, 496));
    }

    protected override void Build()
    {
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        Body.AddChild(root);

        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", 6);
        AddFilter(filterRow, -1, "Tất cả (22)");
        AddFilter(filterRow, 0, "Phụ Bản");
        AddFilter(filterRow, 1, "Boss Hoạt Động");
        AddFilter(filterRow, 2, "Boss Hoàng Kim");
        root.AddChild(filterRow);

        var board = new PanelContainer { ThemeTypeVariation = "InsetPanel", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var cols = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 6);

        for (int c = 0; c < 4; c++)
        {
            var colBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            colBox.AddThemeConstantOverride("separation", 4);

            var head = new PanelContainer { CustomMinimumSize = new Vector2(0, 38) };
            head.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.JadeDark, UiColors.Jade, 3, 1, 4, 2));
            head.AddChild(ScreenKit.Text(ColumnHeaders[c], VlktTheme.FontTiny + 1, UiColors.GoldBright, true, HorizontalAlignment.Center));
            colBox.AddChild(head);

            foreach (var entry in Entries.Where(e => e.Column == c))
                colBox.AddChild(MakeCell(entry));

            cols.AddChild(colBox);
        }

        board.AddChild(cols);
        root.AddChild(board);

        var legend = ScreenKit.Text("Xanh lá: Sắp mở / Đang ra   ·   Vàng: Dưới 5 phút   ·   Bấm vào mục để mở Bản Đồ & Phụ Bản", VlktTheme.FontTiny, UiColors.TextDim, false, HorizontalAlignment.Center);
        root.AddChild(legend);
        UpdateFilterVisuals();
        UpdateTimers();
    }

    private void AddFilter(HBoxContainer row, int key, string label)
    {
        var b = new Button { Text = label, CustomMinimumSize = new Vector2(118, 28), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        b.Pressed += () => { _filterCol = key; UpdateFilterVisuals(); };
        _filterButtons[key] = b;
        row.AddChild(b);
    }

    private void UpdateFilterVisuals()
    {
        foreach (var (k, b) in _filterButtons)
            b.AddThemeColorOverride("font_color", k == _filterCol ? UiColors.GoldBright : UiColors.TextDim);

        foreach (var (entry, _, card) in _cells)
        {
            bool match = _filterCol == -1 || (_filterCol == 2 ? entry.Column >= 2 : entry.Column == _filterCol);
            card.Modulate = match ? Colors.White : new Color(1, 1, 1, 0.28f);
        }
    }

    private Control MakeCell(ActivityEntry entry)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(0, 56), MouseFilter = MouseFilterEnum.Stop };
        card.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.SlotBg, UiColors.JadeDark, 3, 1, 5, 4));

        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 2);

        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", 6);

        var iconFrame = new PanelContainer { CustomMinimumSize = new Vector2(30, 30), MouseFilter = MouseFilterEnum.Ignore };
        iconFrame.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.JadeDeep, UiColors.Jade, 2, 1, 1, 1));
        var iconRect = new TextureRect
        {
            Texture = UiAssets.Load(entry.IconPath),
            CustomMinimumSize = new Vector2(28, 28),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        iconFrame.AddChild(iconRect);
        top.AddChild(iconFrame);

        var timer = ScreenKit.Text("00:00", VlktTheme.FontBody, Colors.White, true);
        timer.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        timer.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(timer);

        v.AddChild(top);
        var name = ScreenKit.Text(entry.Name, VlktTheme.FontTiny, UiColors.GoldBright, true, HorizontalAlignment.Center);
        name.ClipText = true;
        v.AddChild(name);
        card.AddChild(v);

        var hkDef = entry.IsHoangKim ? _main.Content?.WorldBosses?.HoangKim.Find(h => h.Slot == entry.Slot) : null;
        string location = hkDef?.Location ?? entry.Location;
        string cycle = hkDef != null
            ? $"Chu kỳ: {hkDef.PeriodSeconds / 60:0.#} phút, tồn tại {hkDef.LifetimeSeconds / 60:0.#} phút"
            : $"Chu kỳ: {ActivityTable.Rows[entry.Slot].Period / 60.0:0.#} phút, mở {ActivityTable.Rows[entry.Slot].Active / 60.0:0.#} phút";
        TooltipService.Attach(card, $"[b]{hkDef?.Name ?? entry.Name}[/b]\nKhu vực: [color=#73eb85]{location}[/color]\n{cycle}\n[color=#9fb5b0]Bấm để mở Bản Đồ & Phụ Bản.[/color]");
        card.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                _main.Ui.Windows.Open("map");
                ToastService.Show($"{entry.Name} — {location}", ToastKind.Info, 3.5);
            }
        };

        _cells.Add((entry, timer, card));
        return card;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _accum += delta;
        if (_accum >= 0.5)
        {
            _accum = 0;
            UpdateTimers();
        }
    }

    private void UpdateTimers()
    {
        long now = (long)(Time.GetTicksMsec() / 1000);
        var sched = _main.Net?.WorldBossSchedule;
        foreach (var (entry, timer, _) in _cells)
        {
            var r = entry.IsHoangKim ? HoangKimRemaining(entry.Slot, sched, now)
                : _main.Net?.ActivityRemaining(entry.Slot) is { } a ? ((long)Math.Ceiling(a.Seconds), a.Alive) : null;
            if (r is { } t) SetTimer(timer, t.Item1, t.Item2);
            else timer.Text = "--:--";   // chưa nhận lịch từ máy chủ
        }
    }

    /// <summary>
    /// Ô Hoàng Kim theo zfv của map gốc: hiện Fr − Fv (đang sống: thời gian còn lại tới khi biến mất; không: tới lần xuất hiện sau).
    /// Host có lịch thật; client chưa nhận lịch thì ước theo chu kỳ JASS từ lúc mở game.
    /// </summary>
    private (long rem, bool alive)? HoangKimRemaining(int slot, WorldBossScheduler? sched, long now)
    {
        if (sched != null)
        {
            foreach (var t in sched.Timers())
            {
                if (t.Slot != slot) continue;
                if (t.DespawnAt is double d) return ((long)Math.Ceiling(d - sched.Time), true);
                return ((long)Math.Ceiling(t.NextSpawnAt - sched.Time), false);
            }
        }
        if (_main.Net?.ClientHoangKimRemaining(slot) is { } synced) return synced;
        var def = _main.Content?.WorldBosses?.HoangKim.Find(h => h.Slot == slot);
        if (def == null || def.PeriodSeconds <= 0) return null;
        long p = (long)def.PeriodSeconds;
        long into = now % p;
        long sinceSpawn = now >= p ? into : long.MaxValue;
        if (sinceSpawn < def.LifetimeSeconds) return ((long)def.LifetimeSeconds - sinceSpawn, true);
        return (p - into, false);
    }

    private static void SetTimer(Label timer, long rem, bool alive)
    {
        rem = Math.Max(0, rem);
        timer.Text = $"{rem / 60:D2}:{rem % 60:D2}";
        timer.AddThemeColorOverride("font_color", alive ? UiColors.Good : rem <= 120 ? UiColors.Good : rem <= 300 ? UiColors.GoldBright : UiColors.Text);
    }
}
