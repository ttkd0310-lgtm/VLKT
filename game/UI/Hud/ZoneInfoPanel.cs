using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Góc trên-phải chuẩn VLKT 2.396:
/// Thanh Tiết Khí + đồng hồ phiên chơi (viền vàng), thanh Chiến Tích / Khu Vực và tiến độ Phụ Bản khi đang đi ải.
/// </summary>
public partial class ZoneInfoPanel : VBoxContainer
{
    private static readonly string[] SolarTerms =
    {
        "Lập Xuân", "Vũ Thủy", "Kinh Trập", "Xuân Phân", "Thanh Minh", "Cốc Vũ",
        "Lập Hạ", "Tiểu Mãn", "Mang Chủng", "Hạ Chí", "Tiểu Thử", "Đại Thử",
        "Lập Thu", "Xử Thử", "Bạch Lộ", "Thu Phân", "Hàn Lộ", "Sương Giáng",
        "Lập Đông", "Tiểu Tuyết", "Đại Tuyết", "Đông Chí", "Tiểu Hàn", "Đại Hàn"
    };

    private readonly Label _term = ScreenKit.Text("Mang Chủng 1", VlktTheme.FontSmall, UiColors.GoldBright, true);
    private readonly Label _clock = ScreenKit.Text("00:00:00", VlktTheme.FontSmall, UiColors.Text, true, HorizontalAlignment.Right);
    private readonly Label _rank = ScreenKit.Text("Chiến Tích (Tân Thủ)", VlktTheme.FontSmall, UiColors.Good, true, HorizontalAlignment.Center);
    private readonly Label _zone = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Accent, true, HorizontalAlignment.Center);
    private readonly PanelContainer _dungeonCard = new() { ThemeTypeVariation = "HudPanel", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _dungeon = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Warn, false, HorizontalAlignment.Center);
    private readonly ChienTichBoard _board = new() { Visible = false };
    private PlayerSession? _session;
    private double _elapsed;
    /// <summary>Các dòng bảng Chiến Tích do host gửi (CoopNetworkManager.ChienTich).</summary>
    public Func<IReadOnlyList<ChienTichRow>>? Rows;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);

        // Thẻ Tiết Khí & Đồng hồ viền vàng kim
        var timePill = new PanelContainer { ThemeTypeVariation = "GoldPillPanel", CustomMinimumSize = new Vector2(214, 0), MouseFilter = MouseFilterEnum.Ignore };
        var tRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        tRow.AddThemeConstantOverride("separation", 8);
        _term.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tRow.AddChild(_term);
        tRow.AddChild(_clock);
        timePill.AddChild(tRow);
        AddChild(timePill);

        // Thẻ Chiến Tích / Khu Vực
        var rankPill = new PanelContainer { ThemeTypeVariation = "GoldPillPanel", CustomMinimumSize = new Vector2(214, 0), MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand };
        var rv = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        rv.AddThemeConstantOverride("separation", 1);
        rv.AddChild(_rank);
        rv.AddChild(_zone);
        rankPill.AddChild(rv);
        AddChild(rankPill);
        // Bấm dòng Chiến Tích để mở/thu bảng như multiboard gốc
        rankPill.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            _board.Visible = !_board.Visible;
            if (_board.Visible && _session != null) _board.Refresh(Rows?.Invoke() ?? Array.Empty<ChienTichRow>(), _session);
            AcceptEvent();
        };
        TooltipService.Attach(rankPill, "[b]Chiến Tích[/b]\nBấm để mở/thu bảng Chiến Tích: cấp, lực chiến, thời gian chơi, hoạt bát của từng người.");
        AddChild(_board);

        // Thẻ thông tin Phụ bản (chỉ hiện khi vào ải)
        _dungeon.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _dungeon.CustomMinimumSize = new Vector2(194, 0);
        _dungeonCard.AddChild(_dungeon);
        AddChild(_dungeonCard);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _elapsed += delta;
        int totalSec = (int)_elapsed;
        int h = totalSec / 3600, m = (totalSec % 3600) / 60, sec = totalSec % 60;
        _clock.Text = $"{h:D2}:{m:D2}:{sec:D2}";
        int termIdx = (8 + (totalSec / 180)) % SolarTerms.Length;
        int day = ((totalSec / 45) % 4) + 1;
        _term.Text = $"{SolarTerms[termIdx]} {day}";
    }

    public void Refresh(PlayerSession s, DungeonStateDto? d)
    {
        string rankName = s.Progression.CongTrang >= 50000 ? "Đô Thống"
            : s.Progression.CongTrang >= 20000 ? "Tướng Quân"
            : s.Progression.CongTrang >= 5000 ? "Hiệu Úy"
            : s.Entity.Level >= 40 ? "Hiệp Khách"
            : "Tân Thủ";
        _rank.Text = $"Chiến Tích ({rankName})";
        _session = s;
        if (_board.Visible) _board.Refresh(Rows?.Invoke() ?? Array.Empty<ChienTichRow>(), s);
        _zone.Text = UiTextFormatter.Zone(s.ZoneId);

        if (d == null || d.Completed || d.Failed)
        {
            _dungeonCard.Visible = d != null;
            if (d != null) _dungeon.Text = d.Completed ? $"{d.Name}: hoàn thành!" : $"{d.Name}: thất bại";
            return;
        }
        _dungeonCard.Visible = true;
        int m = (int)(d.Remaining / 60), sec = (int)(d.Remaining % 60);
        string counter;
        if (d.WaitingForNextStage)
            counter = "Đã dọn xong ải • Chờ chuyển ải";
        else if (d.TotalMobs > 0 && d.RemainingMobs > 0 && d.BossSpawned && d.RemainingBosses > 0)
            counter = $"Quái: {d.RemainingMobs}/{d.TotalMobs} • Boss: {d.RemainingBosses}/{d.TotalBosses}";
        else if (d.BossSpawned && d.TotalBosses > 0)
            counter = d.TotalBosses > 1
                ? $"Boss còn lại: {d.RemainingBosses}/{d.TotalBosses}"
                : "Mục tiêu: Tiêu diệt Boss!";
        else if (d.TotalMobs == 0 && d.TotalBosses > 0)
            counter = "Boss chưa xuất hiện";
        else
            counter = $"Mục tiêu còn lại: {d.RemainingMobs}/{d.TotalMobs}";
        string objLine = !string.IsNullOrWhiteSpace(d.ObjectiveText) ? $"\n{d.ObjectiveText}" : "";
        _dungeon.Text = $"{d.Name}\nẢi {d.Stage}/{d.StageCount}: {d.StageName}\n{counter} • {m:D2}:{sec:D2}{objLine}";
    }
}
