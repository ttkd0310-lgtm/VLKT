using System;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Các bước "ui-capture after hoatbat": rương HUD theo vòng, nhận 9 rương thật để sang vòng 2, rồi vào lại game.</summary>
public partial class UiCapture
{
    private void BuildHoatBatSteps()
    {
        _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-hoatbat-" + Guid.NewGuid().ToString("N"));
        _steps.Add(("", () => _main.StartHostGame("activity_ui", "HiepKhach", "thieu_lam", "tuc_gia", false), 5));
        _steps.Add(("", () =>
        {
            _main.Hud.NewHud?.HideTutorial();
            HoatBatRules.Gain(_main.Net.LocalSession!.Progression, 1540);
        }, 1));
        _steps.Add(("cycle-1", () => { }, 0.4));
        HoatBatWindow? Win() => _main.Ui.Windows.Open("hoatbat") as HoatBatWindow;
        _steps.Add(("window-guide", () =>
        {
            // Nhấp chuột thật vào ô để kiểm tra đường mở cửa sổ của người chơi.
            var at = _main.Hud.NewHud!.HoatBat.GetGlobalTransformWithCanvas() * (_main.Hud.NewHud.HoatBat.Size * new Vector2(.7f, .5f));
            foreach (bool down in new[] { true, false })
                GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }, true);
            GD.Print($"[HOATBAT] click opened={_main.Ui.Windows.IsOpen("hoatbat")}");
        }, 1));
        _steps.Add(("window-chests", () => { _main.Net.DoUiAction("hoat_bat_chest"); Win()?.SelectTab(1); }, 1));
        _steps.Add(("window-sources", () => { _main.Net.LocalSession!.Progression.ChuyenSinh = 4; Win()?.SelectTab(2); }, 1.2));
        _steps.Add(("", () => { _main.Net.LocalSession!.Progression.ChuyenSinh = 0; _main.Ui.Windows.Toggle("hoatbat"); }, .5));
        _steps.Add(("cycle-2", () =>
        {
            string last = "";
            for (int i = 0; i < 8; i++) last = _main.Net.DoUiAction("hoat_bat_chest").Message;
            var p = _main.Net.LocalSession!.Progression;
            var early = _main.Net.DoUiAction("hoat_bat_chest");
            var medals = p.ClaimHeroMedal();
            bool ok = p.HoatBatCycles == 1 && p.HoatBat == 40 && p.HeroMedals == 15 && !p.ClaimedRewards.Any(k => k.StartsWith("hoatbat_"));
            GD.Print($"[HOATBAT] cycle ok={ok} points={p.HoatBat} last={last} early={early.Message} medals={medals}");
        }, 1.2));
        _steps.Add(("rejoined", () =>
        {
            var p = _main.Net.LocalSession!.Progression;
            p.EnterActivityMatch(Guid.NewGuid());
            GD.Print($"[HOATBAT] rejoin ok={p.HoatBatCycles == 1 && p.HoatBat == 40}");
        }, 1));
    }
}
