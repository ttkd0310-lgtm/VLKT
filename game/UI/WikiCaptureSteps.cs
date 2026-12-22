using System;
using System.IO;
using System.Linq;
using Godot;

namespace VLKT.UI;

/// <summary>Các bước "ui-capture after wiki": mở bằng phím F5 thật, xem các loại trang, tìm không dấu và quay lại.</summary>
public partial class UiCapture
{
    private void BuildWikiSteps()
    {
        _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-wiki-" + Guid.NewGuid().ToString("N"));
        _steps.Add(("", () => _main.StartHostGame("wiki_ui", "HiepKhach", "thieu_lam", "tuc_gia", false), 5));
        _steps.Add(("hud", () => { _main.Hud.NewHud?.HideTutorial(); }, 1));
        _steps.Add(("home", () =>
        {
            PressWikiKey();
            GD.Print($"[WIKI] hud={UiSettings.RequiredHudWidth} F5 opened={_main.Ui.Windows.IsOpen("wiki")}");
        }, 1));
        WikiWindow Win() => (WikiWindow)_main.Ui.Windows.Open("wiki")!;
        foreach (string id in new[] { "sect", "sect/thieu_lam/tuc_gia", "mech/element", "mech/exp", "grow/rebirth", "grow/kinhmach", "boss/schedule", "boss/n08B", "boss/n0C7",
                     "dungeon", "dungeon/tang_kiem", "act/datau", "quest/1", "npc/shop", "area/leveling", "start/keys" })
            _steps.Add((id.Replace('/', '-'), () => { Win().Go(id); }, 0.7));
        _steps.Add(("search-item", () => Win().Search("linh uan phu"), 1.6));
        _steps.Add(("search-boss", () => Win().Search("hoa ky lan"), 1.6));
        _steps.Add(("search-none", () => Win().Search("khongcogi"), 0.7));
        _steps.Add(("closed", () =>
        {
            PressWikiKey();
            GD.Print($"[WIKI] F5 again opened={_main.Ui.Windows.IsOpen("wiki")}");
        }, 0.7));
    }

    private void PressWikiKey()
    {
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventKey { Keycode = Godot.Key.F5, PhysicalKeycode = Godot.Key.F5, Pressed = down });
    }
}
