using System;
using System.IO;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Các bước "ui-capture after lichduyet": mở bằng phím N, chụp ba thẻ, rồi thử nhận quà và hồi thành thật.</summary>
public partial class UiCapture
{
    private void BuildLichDuyetSteps()
    {
        _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-lichduyet-" + Guid.NewGuid().ToString("N"));
        _steps.Add(("", () => _main.StartHostGame("rank_ui", "HiepKhach", "thieu_lam", "tuc_gia", false), 5));
        LichDuyetWindow? Win() => _main.Ui.Windows.Open("lichduyet") as LichDuyetWindow;
        _steps.Add(("", () => { _main.Hud.NewHud?.HideTutorial(); Key(Keybinds.KeyFor("lichduyet")); }, 0.8));
        _steps.Add(("new-character", () => { }, 0.4));
        _steps.Add(("", () =>
        {
            var s = _main.Net.LocalSession!;
            s.Progression.ChuyenSinh = 3;
            s.Progression.DungeonClears = 40;
            s.Entity.Level = 60;
        }, 1.2));
        _steps.Add(("sources", () => Win()?.SelectTab(0), 0.6));
        _steps.Add(("perks", () => Win()?.SelectTab(1), 0.6));
        _steps.Add(("gifts", () => Win()?.SelectTab(2), 0.6));
        _steps.Add(("claimed", () =>
        {
            var s = _main.Net.LocalSession!;
            var wrongOrder = _main.Net.DoUiAction("phuc_loi", "", "", 2);
            long gold = s.Inventory.Gold;
            var first = _main.Net.DoUiAction("phuc_loi", "", "", 1);
            var again = _main.Net.DoUiAction("phuc_loi", "", "", 1);
            bool ok = !wrongOrder.Ok && first.Ok && !again.Ok && s.Inventory.Gold == gold + 20;
            GD.Print($"[LICHDUYET] claim ok={ok} level={LichDuyetRules.Level(s.Progression)} msg={first.Message}");
            Win()?.SelectTab(2);
        }, 0.8));
        double startX = 0;
        _steps.Add(("", () =>
        {
            var s = _main.Net.LocalSession!;
            s.Entity.X += 60; startX = s.Entity.X;
            var r = _main.Net.DoUiAction("lich_duyet_recall");
            GD.Print($"[LICHDUYET] recall started={r.Ok} msg={r.Message}");
        }, 8));
        _steps.Add(("recalled", () =>
            GD.Print($"[LICHDUYET] recall arrived={Math.Abs(_main.Net.LocalSession!.Entity.X - startX) > 1} zone={_main.Net.LocalSession!.ZoneId}"), 0.5));
    }
}
