using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Bảng Chiến Tích (multiboard cq của bản gốc, mở/thu bằng cách bấm dòng "Chiến Tích"):
/// mỗi người chơi một dòng Tên · Cấp · LC · TG · Hoạt bát, bên dưới là chỉ số tiến trình của mình.
/// </summary>
public partial class ChienTichBoard : PanelContainer
{
    private static readonly string[] Headers = { "Tên", "Cấp", "LC", "TG", "Hoạt bát" };
    private readonly GridContainer _grid = new() { Columns = 5, MouseFilter = MouseFilterEnum.Ignore };
    private readonly GridContainer _self = new() { Columns = 4, MouseFilter = MouseFilterEnum.Ignore };
    private string _lastKey = "";

    public override void _Ready()
    {
        ThemeTypeVariation = "HudPanel";
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(214, 0);
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);
        _grid.AddThemeConstantOverride("h_separation", 8);
        _grid.AddThemeConstantOverride("v_separation", 1);
        _self.AddThemeConstantOverride("h_separation", 6);
        _self.AddThemeConstantOverride("v_separation", 1);
        v.AddChild(_grid);
        v.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
        v.AddChild(_self);
        AddChild(v);
    }

    public void Refresh(IReadOnlyList<ChienTichRow> rows, PlayerSession self)
    {
        var p = self.Progression;
        var selfCells = new[]
        {
            "D.Vọng:", UiTextFormatter.Number(p.DanhVong), "C.Khí:", UiTextFormatter.Number(p.ChanKhi),
            "Sư Môn:", UiTextFormatter.Number(p.SuMonPoints), "C.Trạng:", UiTextFormatter.Number(p.CongTrang),
            "Chi Chứng:", UiTextFormatter.Number(p.HiepNghiaChiChung), "H.Chương:", UiTextFormatter.Number(p.HeroMedals),
        };
        string key = string.Join("|", rows) + "#" + string.Join("|", selfCells);
        if (key == _lastKey) return;
        _lastKey = key;

        Clear(_grid);
        foreach (var h in Headers)
            _grid.AddChild(Cell(h, h is "LC" or "TG" ? UiColors.Error : UiColors.GoldBright));
        if (rows.Count == 0)
            rows = new[] { ChienTichRow.Build(self.Entity, p, 0) };
        foreach (var r in rows)
        {
            bool me = r.Name == self.Entity.Name;
            var c = me ? UiColors.Good : UiColors.Text;
            _grid.AddChild(Cell(r.Name, c));
            _grid.AddChild(Cell(r.ChuyenSinh > 0 ? $"{r.Level} ({r.ChuyenSinh})" : r.Level.ToString(), c));
            _grid.AddChild(Cell(UiTextFormatter.Number(r.Power), c));
            _grid.AddChild(Cell(r.PlayTimeText, c));
            _grid.AddChild(Cell($"{r.HoatBat:N0}/{r.TotalHoatBat:N0}", c));
        }

        Clear(_self);
        for (int i = 0; i < selfCells.Length; i++)
            _self.AddChild(Cell(selfCells[i], i % 2 == 0 ? new Color(0.68f, 0.85f, 0.90f) : UiColors.Text));
    }

    private static Label Cell(string text, Color color)
    {
        var l = ScreenKit.Text(text, VlktTheme.FontTiny, color, true);
        l.MouseFilter = MouseFilterEnum.Ignore;
        return l;
    }

    private static void Clear(Node n)
    {
        foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); }
    }
}
