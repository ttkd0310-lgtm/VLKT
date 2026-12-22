using System;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Các bước "ui-capture after ngoaihinh": chụp cửa sổ Ngoại Hình, Kỳ Trân Các và nhân vật ngoài thế giới
/// với từng thú cưỡi, ngoại trang, vòng sáng, vũ khí và hình đồng hành.
/// </summary>
public partial class UiCapture
{
    private void BuildNgoaiHinhSteps()
    {
        _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-ngoaihinh-" + Guid.NewGuid().ToString("N"));
        var args = OS.GetCmdlineUserArgs();
        string sect = args.FirstOrDefault(a => a.StartsWith("sect="))?[5..] ?? "thieu_lam:tuc_gia";
        var parts = sect.Split(':');
        _steps.Add(("", () => _main.StartHostGame("look_ui", "HiepKhach", parts[0], parts[1], false), 5));
        _steps.Add(("", () =>
        {
            _main.Hud.NewHud?.HideTutorial();
            var s = _main.Net.LocalSession!;
            var p = s.Progression;
            p.ChuyenSinh = s.Entity.ChuyenSinh = 12;
            p.DungeonClears = 200; p.TotalHoatBat = 40000; p.Repeatable.SuMonPoints = 300; p.Repeatable.DaTauMilestone = 12;
            s.Entity.Level = 100;
            p.HeroMedals = 1000;
        }, 1));
        void Do(string op, NgoaiHinhKind kind, int id)
        {
            var r = _main.Net.DoUiAction("ngoai_hinh", op, kind.ToString(), id);
            if (!r.Ok) GD.Print($"[NGOAIHINH] FAIL {op} {kind} {id}: {r.Message}");
        }
        string tag = parts[1];
        if (args.Contains("ride"))
        {
            // Bấm phím thật để kiểm tra lên thú, xuống thú và nút trên thanh kỹ năng.
            void Report(string step)
            {
                var e = _main.Net.LocalSession!.Entity;
                var st = e.GetEffectiveStats();
                GD.Print($"[RIDE] {step}: mounted={st.IsMounted} speed={st.TocChay:0} look={NgoaiHinhRules.LookOf(_main.Net.LocalSession!.Progression, e, null).Mount}");
            }
            _steps.Add(("ride-hint", () => Report("start"), .5));
            _steps.Add(("ride-on", () => { Do("toggle", NgoaiHinhKind.ThuCuoi, 7); Report("chosen"); }, 1.5));
            _steps.Add(("ride-off", () => { Key(Keybinds.KeyFor("ride")); }, 1.5));
            _steps.Add(("", () => { Report("after key 1"); Key(Keybinds.KeyFor("ride")); }, 1.5));
            _steps.Add(("ride-window", () => { Report("after key 2"); (_main.Ui.Windows.Open("ngoaihinh") as NgoaiHinhWindow)?.Try(0, NgoaiHinhKind.ThuCuoi, 7); }, 1));
            return;
        }
        if (!args.Contains("world-only"))
        {
            NgoaiHinhWindow? Win() => _main.Ui.Windows.Open("ngoaihinh") as NgoaiHinhWindow;
            _steps.Add(("win-mounts", () => Win()?.Try(0, NgoaiHinhKind.ThuCuoi, 20), 1));
            _steps.Add(("win-pets", () => Win()?.Try(1, NgoaiHinhKind.DongHanh, 24), 1));
            _steps.Add(("win-outfits", () => Win()?.Try(2, NgoaiHinhKind.NgoaiTrang, 8), 1));
            _steps.Add(("win-auras", () => Win()?.Try(3, NgoaiHinhKind.VongSang, 1), 1));
            _steps.Add(("win-weapons", () => Win()?.Try(4, NgoaiHinhKind.VuKhi, 3), 1));
            _steps.Add(("win-shop", () => { _main.Ui.Windows.Close("ngoaihinh"); _main.Ui.Windows.Open("kytrancac"); }, 1));
            _steps.Add(("", () =>
            {
                long gold = _main.Net.LocalSession!.Inventory.Gold;
                var r = _main.Net.DoUiAction("ky_tran_cac", "", "", 1);
                GD.Print($"[NGOAIHINH] shop ok={r.Ok && _main.Net.LocalSession!.Inventory.Gold == gold + 10} msg={r.Message}");
                _main.Ui.Windows.Close("kytrancac");
            }, .5));
        }
        if (args.Contains("sheet")) { BuildLookSheets(sect, args.Contains("sheet-b")); return; }
        _steps.Add(("", () => { _main.Wc3Cam.MinDistance = 12; _main.Wc3Cam.SetZoom(12); Do("buy", NgoaiHinhKind.ThuCuoi, 14); }, 1));
        _steps.Add((tag + "-plain", () => { }, 4));
        _steps.Add((tag + "-pet", () =>
        {
            Do("toggle", NgoaiHinhKind.DongHanh, 26);
            GD.Print($"[NGOAIHINH] companion: {_main.Net.DoUiAction("companion", "", "", 0).Message}");
        }, 3));
        _steps.Add((tag + "-mount7", () => Do("toggle", NgoaiHinhKind.ThuCuoi, 7), 1));
        _steps.Add((tag + "-mount7-run", () => { var e = _main.Net.LocalSession!.Entity; _main.Net.SendMoveOrder((float)e.X + 14, (float)e.Z); }, .7));
        _steps.Add((tag + "-mount14-full", () =>
        {
            Do("toggle", NgoaiHinhKind.ThuCuoi, 14);
            Do("toggle", NgoaiHinhKind.VongSang, 6);
            Do("toggle", NgoaiHinhKind.VuKhi, 3);
            Do("toggle", NgoaiHinhKind.HieuUngVuKhi, 1);
            foreach (int id in new[] { 8, 14, 32, 36 }) Do("toggle", NgoaiHinhKind.NgoaiTrang, id);
        }, 4));
        _steps.Add(("", () => GD.Print($"[NGOAIHINH] done speed={_main.Net.LocalSession!.Entity.GetEffectiveStats().TocChay:0} fps={Engine.GetFramesPerSecond()}"), .1));
    }

    /// <summary>Xếp nhiều khung xem trước lên một màn hình: mọi nhánh khi cưỡi, mọi thú, mọi ngoại trang và vòng sáng.</summary>
    private void BuildLookSheets(string sect, bool second)
    {
        var looks = new System.Collections.Generic.List<(string Name, (string Label, string Sect, NgoaiHinhLook Look, int Pet)[] Cells)>();
        var none = NgoaiHinhLook.None;
        string[] sects = _main.Net.Content.Sects.Values.SelectMany(s => s.Branches.Select(b => $"{s.Id}:{b.Id}"))
            .OrderBy(k => KinhMachCatalog.ResolveWc3SectIndex(k.Split(':')[0], k.Split(':')[1])).ToArray();
        if (!second)
        {
            looks.Add(("sheet-ride", sects.Select(k => (k, k, none with { Mount = 7 }, 0)).ToArray()));
            looks.Add(("sheet-mounts", NgoaiHinhRules.Mounts.Select(m => ($"{m.Id} {m.Name}", sect, none with { Mount = m.Id }, 0)).ToArray()));
            looks.Add(("sheet-weapon", sects.Select(k => (k, k, none with { Weapon = 3, Glow = true }, 0)).ToArray()));
            looks.Add(("sheet-pets", NgoaiHinhRules.All.Where(i => i.Kind == NgoaiHinhKind.DongHanh).Select(i => ($"{i.Id} {i.Name}", sect, none, i.Id)).ToArray()));
        }
        else
        {
            var outfits = NgoaiHinhRules.All.Where(i => i.Kind == NgoaiHinhKind.NgoaiTrang).Select(i => ($"{i.Id} {i.Name}", sect, none with { Outfits = new[] { i.Id } }, 0)).ToArray();
            looks.Add(("sheet-outfits1", outfits[..21]));
            looks.Add(("sheet-outfits2", outfits[21..]));
            looks.Add(("sheet-auras", NgoaiHinhRules.All.Where(i => i.Kind == NgoaiHinhKind.VongSang).Select(i => ($"{i.Id} {i.Name}", sect, none with { Aura = i.Id }, 0)).ToArray()));
            looks.Add(("sheet-hats", sects.Select(k => (k, k, none with { Outfits = new[] { 32, 8, 36 }, Mount = 0 }, 0)).ToArray()));
        }
        CanvasLayer? layer = null;
        foreach (var (name, cells) in looks)
            _steps.Add((name, () =>
            {
                layer?.QueueFree();
                layer = new CanvasLayer { Layer = 120 };
                _main.AddChild(layer);
                var back = new ColorRect { Color = new Color(.12f, .16f, .17f) };
                back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                layer.AddChild(back);
                var grid = new GridContainer { Columns = 7 };
                layer.AddChild(grid);
                foreach (var (label, key, look, pet) in cells)
                {
                    var cell = new LookPreview { CustomMinimumSize = new Vector2(270, 345), Spin = false };
                    grid.AddChild(cell);
                    var text = ScreenKit.Text(label, VlktTheme.FontSmall, UiColors.GoldBright);
                    layer.AddChild(text);
                    text.Position = new Vector2(8 + 274 * (cell.GetIndex() % 7), 4 + 349 * (cell.GetIndex() / 7));
                    if (pet > 0) cell.ShowPet(pet, UiAssets.RawDir); else cell.ShowHero(key, look, UiAssets.RawDir);
                }
            }, 2.5));
    }
}
