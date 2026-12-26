using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace VLKT.UI;

/// <summary>
/// Chạy với tham số người dùng "ui-capture &lt;baseline|after&gt;": tự mở lần lượt các màn, chụp PNG vào thư mục plan, rồi thoát.
/// Ví dụ: Godot --path game --resolution 1920x1080 -- ui-capture after
/// </summary>
public partial class UiCapture : Node
{
    public static bool LegacyLook { get; set; }

    private MainController _main = null!;
    private string _mode = "after";
    private string _outDir = "";
    private readonly List<(string name, Action setup, double wait)> _steps = new();

    public void Begin(MainController main, string mode)
    {
        _main = main;
        _mode = mode;
        var args = OS.GetCmdlineUserArgs();
        foreach (var a in args)
        {
            // Ví dụ: size=3840x2160 — thử ép cửa sổ vượt màn hình thật để chụp độ phân giải cao
            if (!a.StartsWith("size=")) continue;
            var wh = a[5..].Split('x');
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
            DisplayServer.WindowSetPosition(new Vector2I(0, 0));
            DisplayServer.WindowSetSize(new Vector2I(int.Parse(wh[0]), int.Parse(wh[1])));
        }
        var size = DisplayServer.WindowGetSize();
        string root = ProjectSettings.GlobalizePath("res://").Replace('\\', '/');
        _outDir = args.Contains("autoplay") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "auto-combo"))
            : args.Contains("room-smoke") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "room-discovery"))
            : args.Contains("mobile") ? Path.GetFullPath(Path.Combine(root, "..", "_tmp", "mobile-ui"))
            : args.Contains("wiki") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "wiki"))
            : args.Contains("hoatbat") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "hoatbat"))
            : args.Contains("lichduyet") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "lichduyet"))
            : args.Contains("ngoaihinh") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "ngoaihinh"))
            : args.Contains("sumon") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "sumon"))
            : args.Contains("lifeskill") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "lifeskill"))
            : args.Contains("mattich") ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "mattich")) : args.Contains("inventory-sections")
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "inventory-sections"))
            : args.Contains("ui-text")
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261221-1153-readability-scale-and-nameplates", "ui-text"))
            : args.Contains("dungeon-loot")
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "dungeon-loot"))
            : args.Contains("gear-tooltip")
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "gear-tooltip"))
            : args.Contains("sandbox-shop")
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "sandbox-ui"))
            : mode == "atmosphere"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261218-1706-thieu-lam-atmosphere", "captures"))
            : mode == "terrain"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261218-2013-semi-realistic-terrain", "captures"))
            : mode == "seamless"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "the-gioi-lien-mach"))
            : mode == "weapons"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261218-2128-hero-weapons", "captures"))
            : mode == "hpbars"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261218-1647-hp-bar-polish", "captures"))
            : mode == "tanthu-ui"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "reports", "tanthu-skill-tooltip"))
            : mode == "readability"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261221-1153-readability-scale-and-nameplates", "captures"))
            : mode == "lighting"
            ? Path.GetFullPath(Path.Combine(root, "..", "plans", "261218-2145-graphics-lighting-materials", "captures"))
            : Path.GetFullPath(Path.Combine(root, "..", "plans", "261217-1550-ui-ux-overhaul", mode));
        Directory.CreateDirectory(_outDir);
        GD.Print($"[UI_CAPTURE] mode={mode} window={size.X}x{size.Y} out={_outDir}");
        // Ảnh chụp cần đủ cảnh ngay; riêng chuyến đi bộ qua vùng liền mạch thử đúng cách nạp dần của người chơi.
        _main.World.StreamImmediately = mode != "seamless";
        BuildSteps();
        _ = RunAsync();
    }

    private void Key(Key k)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false });
    }

    private void BuildSteps()
    {
        if (OS.GetCmdlineUserArgs().Contains("autoplay"))
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-auto-" + Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("auto_ui", "VoTong", "thieu_lam", "vo_tong", false), 4));
            AutoPlayWindow window = null!;
            TabContainer tabs = null!;
            void Click(string name) => window.FindChildren("*", "Button", true, false).OfType<Button>()
                .First(b => b.Text == name).EmitSignal(BaseButton.SignalName.Pressed);
            _steps.Add(("basic", () =>
            {
                _main.Hud.NewHud?.HideTutorial();
                var hero = _main.Net.LocalSession!.Entity;
                foreach (var id in _main.Content.Sects["thieu_lam"].Branches.First(b => b.Id == "vo_tong").SkillIds)
                    hero.SkillLevels[id] = 1;
                window = (AutoPlayWindow)_main.Ui.Windows.Open("autoplay")!;
                tabs = window.FindChildren("*", "TabContainer", true, false).OfType<TabContainer>().First();
            }, 0.6));
            _steps.Add(("skills", () => { tabs.CurrentTab = 1; Click("Đánh Boss"); }, 0.5));
            foreach (string id in new[] { "thieu_lam_vt_03", "thieu_lam_vt_07", "thieu_lam_vt_11" })
            {
                _steps.Add((id, () =>
                {
                    var select = window.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>()
                        .First(b => b.IsVisibleInTree());
                    select.Selected = Enumerable.Range(0, select.ItemCount).First(i => select.GetItemText(i) == _main.Content.Skills[id].Name);
                    Click("+ Thêm chiêu");
                }, 0.45));
            }
            _steps.Add(("stats", () =>
            {
                var cfg = _main.Net.LocalSession!.AutoPlay;
                var ids = new[] { "thieu_lam_vt_03", "thieu_lam_vt_07", "thieu_lam_vt_11" };
                if (!cfg.Boss.Combo.SequenceEqual(ids) || cfg.Combo.Count != 0 || tabs.GetTabCount() != 3)
                    GD.PushError("[AutoUI] Sai bộ kỹ năng, chuỗi chiêu hoặc số thẻ.");
                tabs.CurrentTab = 2;
                GD.Print($"[AutoUI] steps={cfg.Boss.Combo.Count}");
            }, 0.5));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("lifeskill"))
        {
            // Đứng cạnh điểm thu thập cấp 1 của từng nghề để xem model điểm thu thập.
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-lifeskill-" + Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("kns_ui", "HiepKhach", "nga_my", "phat_gia", false), 4));
            _steps.Add(("", () => { }, 2));
            foreach (var skill in VLKT.Core.GatherNodes.Skills)
            {
                _steps.Add((skill.Key, () =>
                {
                    _main.Hud.NewHud?.HideTutorial();
                    var node = VLKT.Core.GatherNodes.Layout(_main.Net.Pathing == null ? null : (x, z) => _main.Net.Pathing.IsWalkable(x, z))
                        .First(n => n.Region.Skill.Key == skill.Key && n.Region.Tier == 1);
                    var hero = _main.Net.LocalSession!.Entity;
                    hero.X = node.X + 1.5; hero.Z = node.Z + 1.5;
                }, 2.5));
            }
            // Chế tạo vũ khí, nón, áo, quần cấp 1 rồi mở Hành Trang để xem icon đồ chế tạo.
            _steps.Add(("crafted", () =>
            {
                var p = _main.Net.LocalSession!.Progression;
                foreach (var key in new[] { "Eitn:1", "KW7k:1", "Hz6S:1", "D2NK:1" }) p.CraftResources[key] = 30;
                for (int category = 1; category <= 4; category++) _main.Net.DoUiAction("craft_gear", category.ToString(), "", 1);
                _main.Ui.Windows.Open("inventory");
            }, 1.0));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("mobile"))
        {
            BuildMobileSteps();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("wiki"))
        {
            BuildWikiSteps();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("hoatbat"))
        {
            BuildHoatBatSteps();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("lichduyet"))
        {
            BuildLichDuyetSteps();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("ngoaihinh"))
        {
            BuildNgoaiHinhSteps();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("sumon"))
        {
            BuildSuMonSteps();
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("mattich"))
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-mattich-" + Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("book_ui", "HiepKhach", "con_lon", "thien_su", false), 4));
            MatTichWindow window = null!;
            _steps.Add(("initial", () =>
            {
                _main.Hud.NewHud?.HideTutorial();
                window = (MatTichWindow)_main.Ui.Windows.Open("mattich")!;
            }, 0.6));
            _steps.Add(("training", () =>
            {
                var s = _main.Net.LocalSession!;
                s.Inventory.Gold = 1000;
                _main.Net.DoUiAction("mattich_claim");
                s.Progression.MatTichLevel = 91;
                window.Refresh();
            }, 0.5));
            _steps.Add(("advanced", () =>
            {
                var s = _main.Net.LocalSession!;
                var p = s.Progression;
                window.FindChildren("*", "Button", true, false).OfType<Button>()
                    .First(b => b.Text.Contains("+9 cấp") && b.Text.Contains("45 vàng")).EmitSignal(BaseButton.SignalName.Pressed);
                if (p.MatTichLevel != 100 || s.Inventory.Gold != 955) GetTree().Quit(3);
                p.MatTichTier = 2;
                for (int i = 1; i <= 12; i++)
                {
                    p.Repeatable.YeuQuyet.Add(i);
                    p.YeuQuyetCaoCap.Add(i);
                    if (i <= 3 && !_main.Net.DoUiAction("yeuquyet_toggle", "", "", i).Ok) GetTree().Quit(3);
                }
                window.Refresh();
            }, 4));
            _steps.Add(("", () =>
            {
                var icons = window.FindChildren("*", "Control", true, false).OfType<ItemSlot>().ToArray();
                var p = _main.Net.LocalSession!.Progression;
                if (!p.YeuQuyetSlots.SequenceEqual(new[] { 1, 2, 3, 0, 0 }) ||
                    !_main.Net.DoUiAction("yeuquyet_toggle", "", "", 2).Ok || p.YeuQuyetSlots[1] != 0)
                    GetTree().Quit(3);
                GD.Print($"[MatTich] size={window.Size} icons={icons.Length} slots={string.Join(",", _main.Net.LocalSession!.Progression.YeuQuyetSlots)}");
                if (icons.Length != 19 || icons.Any(i => i.Size.X != i.Size.Y) || window.Size.Y > GetViewport().GetVisibleRect().Size.Y)
                    GetTree().Quit(3);
            }, 0.2));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("dungeon-loot"))
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-loot-" + Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("loot_ui", "HiepKhach", "thieu_lam", "tuc_gia"), 4));
            if (OS.GetCmdlineUserArgs().Contains("dungeon-reward-smoke"))
            {
                _steps.Add(("", () => {
                    var net = _main.Net;
                    GD.Print("[LootTest] " + net.ActionStartDungeon(1, "sat_thu_duong", startStageIndex: 17));
                    net.HandleLocalChat(1, "/dgclear");
                    if (!net.Mobs.Values.Any(m => m.entity.UnitTypeId == "n090" && m.entity.IsAlive))
                    {
                        GD.PushError("Missing reward chest after stage cleanup");
                        GetTree().Quit(9);
                        return;
                    }
                    net.HandleLocalChat(1, "/dgclear");
                    if (!net.GroundLoots.Values.Any(l => l.ItemId == "dg_82_tay_tam_thach_cap_4"))
                    {
                        GD.PushError("Missing guaranteed chest reward");
                        GetTree().Quit(10);
                        return;
                    }
                    GD.Print("[LootTest] chest survived cleanup and dropped guaranteed reward");
                }, 0.2));
                return;
            }
            _steps.Add(("", () => {
                _main.Hud.NewHud?.HideTutorial();
                GD.Print("[LootTest] " + _main.Net.ActionStartDungeon(1, "tang_kiem", startStageIndex: 6));
            }, 1.5));
            _steps.Add(("result", () => {
                _main.Net.HandleLocalChat(1, "/dgclear");
                var hero = _main.Net.LocalSession!.Entity;
                GD.Print($"[LootTest] hero={hero.X},{hero.Z} complete={_main.Net.ActiveDungeon?.IsCompleted}");
                foreach (var loot in _main.Net.GroundLoots.Values)
                    GD.Print($"[LootTest] {loot.ItemId} at {loot.X},{loot.Z} zone={loot.ZoneId}");
            }, 1));
            _steps.Add(("ground", () => {
                var button = _main.Ui.Windows.Open("dungeon_result")!.FindChildren("*", "Button", true, false)
                    .OfType<Button>().Single(x => x.Text == "Đi tới chỗ rơi");
                button.EmitSignal(Button.SignalName.Pressed);
            }, 5));
            _steps.Add(("", () => {
                var s = _main.Net.LocalSession!;
                var drop = _main.Net.GroundLoots.Values.First(l => l.DungeonInstanceId != null);
                int count = s.Inventory.CountOf(drop.ItemId);
                _main.Net.SendPickupLoot(drop.LootId);
                if (s.Inventory.CountOf(drop.ItemId) != count + drop.Quantity)
                {
                    GD.PushError("Dungeon loot pickup failed");
                    GetTree().Quit(2);
                    return;
                }
                GD.Print("[LootTest] picked up " + drop.ItemId);
                s.Inventory.AddItem("scroll_bien_kinh");
                var scroll = s.Inventory.Bag.First(i => i.ItemId == "scroll_bien_kinh");
                GD.Print("[LootTest] " + _main.Net.ActionUseOrEquipItem(1, scroll.InstanceId));
            }, 8.5));
            _steps.Add(("", () => {
                var s = _main.Net.LocalSession!;
                GD.Print($"[LootTest] return={s.ZoneId} pos={s.Entity.X},{s.Entity.Z}");
                if (s.ZoneId != "bien_kinh" || _main.Net.ActiveDungeon != null) GetTree().Quit(3);
            }, 0.1));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("inventory-sections"))
        {
            InventoryCaptureSteps.Append(_steps, _main);
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("gear-tooltip"))
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-gear-" + Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("gear_ui", "HiepKhach", "thieu_lam", "tuc_gia"), 4));
            _steps.Add(("", () => {
                _main.Hud.NewHud?.HideTutorial();
                var inv = _main.Net.LocalSession!.Inventory;
                inv.Bag.Insert(0, new Core.ItemInstance { ItemId = "eq_1336_diet_yen_dao", EnhanceLevel = 10, SocketedGems = ["gem_hong_1"] });
                inv.Bag.Add(new Core.ItemInstance { ItemId = "map_equip_6701", EnhanceLevel = 7 });
                _main.Ui.Windows.Open("inventory")!.Refresh();
            }, 0.6));
            _steps.Add(("inventory", () => HoverGear("inventory", "Diệt Yên Đao"), 0.7));
            _steps.Add(("", () => {
                _main.Ui.Windows.Close("inventory");
                _main.Hud.OpenNpcDialog("npc_giang_ho", "Bạch Tiên Sinh", "n0CT");
            }, 0.6));
            _steps.Add(("", () => {
                var title = _main.Content.NpcCatalog.GetMenuOption(87)!.Title;
                var button = _main.Ui.Windows.Open("npc")!.FindChildren("*", "RichTextLabel", true, false)
                    .OfType<RichTextLabel>().First(t => t.Text.Contains(title) && t.GetParent() is Button);
                button.GetParent().EmitSignal(Button.SignalName.Pressed);
            }, 0.6));
            _steps.Add(("upgrade", () => HoverGear("npc", "Cửu Châu"), 0.7));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("song"))
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-song-" + Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("song", "Tester", "nga_my", "tuc_gia"), 2));
            _steps.Add(("", () =>
            {
                _main.Hud.NewHud?.HideTutorial();
                var hero = _main.Net.LocalSession!.Entity;
                _main.Net.SendMoveOrder((float)hero.X + 8, (float)hero.Z);
            }, 0.3));
            _steps.Add(("song-start", () =>
            {
                _main.CastHotkeySkill("W");
                var actor = _main.LocalActor!;
                var cam = new Camera3D { Fov = 40 };
                AddChild(cam);
                cam.GlobalPosition = actor.GlobalPosition + new Vector3(3, 2, 4);
                cam.LookAt(actor.GlobalPosition + Vector3.Up * 0.6f);
                cam.MakeCurrent();
            }, 0.5));
            _steps.Add(("song-playing", () => { }, 0.9));
            _steps.Add(("song-repeat", () =>
            {
                var actor = _main.LocalActor!;
                var ap = Presentation.ActorAnimator.FindAnimationPlayer(actor);
                GD.Print($"[SONG] clip={ap?.AssignedAnimation} speed={ap?.SpeedScale} state={_main.Net.LocalSession!.Entity.AnimState}");
            }, 1.1));
            _steps.Add(("song-interrupted", () =>
            {
                var hero = _main.Net.LocalSession!.Entity;
                var channel = _main.Net.Combat!.ChannelOf(hero);
                bool playing = channel?.Skill.Id == "nga_my_tg_04" && !channel.MovedDuringSong &&
                    _main.Hud.NewHud!.Cast.IsVisibleInTree();
                _main.Net.SendMoveOrder((float)hero.X - 5, (float)hero.Z);
                bool stopped = !hero.IsChanneling && !_main.Hud.NewHud!.Cast.Visible;
                GD.Print($"[SONG] playing={playing} duration={channel?.Hold} stopped={stopped}");
                if (!playing || !stopped) GetTree().Quit(1);
            }, 0.5));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("sandbox-shop"))
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-ui-"+Guid.NewGuid().ToString("N"));
            _steps.Add(("", () => _main.StartHostGame("sandbox_ui", "HiepKhach", "thieu_lam", "tuc_gia"), 7));
            int beforeBrew = 0;
            _steps.Add(("brewing", () => {
                var session = _main.Net.LocalSession!;
                var state = session.Progression;
                var rng = new Random(53);
                for (int i=0; i<100 && (state.MilitarySupplies.GetValueOrDefault(3)<8 || state.CraftResources.GetValueOrDefault("Eitn:1")<3 || state.CraftResources.GetValueOrDefault("KW7k:1")<3); i++)
                    VLKT.Core.ResourceChests.TryReward(state,rng,out _);
                for (int i=0; i<8; i++)
                    if (!_main.Net.DoUiAction("shop_slot", (684+i%2).ToString(), "", 1).Ok)
                    { GD.PushError("Cannot exchange herbs"); GetTree().Quit(4); return; }
                beforeBrew = session.Inventory.Bag.Where(x=>x.ItemId=="pot_hp_1").Sum(x=>x.Quantity);
                _main.Hud.NewHud?.HideTutorial();
                var window=_main.Ui.Windows.Open("progression")!;
                window.FindChildren("*","TabContainer",true,false).OfType<TabContainer>().First().CurrentTab=4;
            }, 1.0));
            _steps.Add(("brewed", () => {
                var window = _main.Ui.Windows.Open("progression")!;
                var button = window.FindChildren("*","Button",true,false).OfType<Button>()
                    .FirstOrDefault(x=>x.Text=="Kim Sáng Tán" && x.IsVisibleInTree() && !x.Disabled);
                if (button==null) { GD.PushError("Missing active brew button"); GetTree().Quit(5); return; }
                var session = _main.Net.LocalSession!;
                var stock = session.Progression.CraftResources;
                int a = stock["KjFc:1"], b = stock["KjFc:2"];
                button.EmitSignal(Button.SignalName.Pressed);
                int delta = session.Inventory.Bag.Where(x=>x.ItemId=="pot_hp_1").Sum(x=>x.Quantity)-beforeBrew;
                GD.Print($"[BrewSmoke] hp={delta} herbs={a-stock["KjFc:1"]},{b-stock["KjFc:2"]}");
                if (delta!=20 || a-stock["KjFc:1"]!=4 || b-stock["KjFc:2"]!=4) GetTree().Quit(6);
            }, 0.8));
            _steps.Add(("forge", () => {
                var window=_main.Ui.Windows.Open("progression")!;
                window.FindChildren("*","TabContainer",true,false).OfType<TabContainer>().First().CurrentTab=5;
            },0.8));
            _steps.Add(("forged", () => {
                var window=_main.Ui.Windows.Open("progression")!;
                var session=_main.Net.LocalSession!;
                var stock=session.Progression.CraftResources;
                int ore=stock.GetValueOrDefault("Eitn:1"), wood=stock.GetValueOrDefault("KW7k:1");
                var button=window.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault(x=>x.Text=="Vũ khí" && x.IsVisibleInTree());
                if (button==null || button.Disabled) { GD.PushError("Weapon crafting unavailable"); GetTree().Quit(7); return; }
                button.EmitSignal(Button.SignalName.Pressed);
                string id=session.Inventory.Bag.Last().ItemId;
                GD.Print($"[GearSmoke] {id} ore={ore-stock["Eitn:1"]} wood={wood-stock["KW7k:1"]}");
                if (id is not ("map_equip_3010" or "map_equip_3011" or "map_equip_3012") || ore-stock["Eitn:1"]!=3 || wood-stock["KW7k:1"]!=3) GetTree().Quit(8);
            },0.8));
            _steps.Add(("", () => _main.Ui.Windows.Close("progression"), 0.3));
            foreach (var (unit,option,label) in new[]{("n03M",139,"herbs"),("n0CU",91,"pills")})
            {
                _steps.Add(("", () => {
                    _main.Hud.NewHud?.HideTutorial();
                    var binding=_main.Content.NpcCatalog.FindNpc(unit,"")!;
                    _main.Hud.OpenNpcDialog("npc_giang_ho",binding.Name,unit);
                }, 0.6));
                _steps.Add((label+"-menu", () => { }, 0.2));
                _steps.Add(("", () => {
                    var win=_main.Ui.Windows.Open("npc")!;
                    string title=_main.Content.NpcCatalog.GetMenuOption(option)!.Title;
                    var button=win.FindChildren("*","RichTextLabel",true,false).OfType<RichTextLabel>()
                        .FirstOrDefault(text=>text.Text.Contains(title) && text.GetParent() is Button)?.GetParent() as Button;
                    if (button==null) { GD.PushError("Missing shop option: "+title); GetTree().Quit(2); return; }
                    button.EmitSignal(Button.SignalName.Pressed);
                }, 0.5));
                _steps.Add((label, () => {
                    var slot=_main.Ui.Windows.Open("npc")!.FindChildren("*","Control",true,false).OfType<ItemSlot>()
                        .FirstOrDefault(x=>x.TooltipProvider!=null);
                    if (slot==null) { GD.PushError("Missing shop slots: "+label); GetTree().Quit(3); return; }
                    GD.Print("[Shop] "+slot.TooltipProvider!());
                    slot.EmitSignal(Control.SignalName.MouseEntered);
                }, 1.0));
                _steps.Add(("", () => _main.Ui.Windows.Close("npc"), 0.3));
            }
            return;
        }
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "frontend") >= 0)
        {
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "flow") >= 0)
            {
                _steps.Add(("", () => Key(Godot.Key.Enter), 1.0));      // Tiêu đề → chọn nhân vật (Chơi đơn)
                _steps.Add(("flow-select", () => { }, 0.5));
                _steps.Add(("", () => Key(Godot.Key.Enter), 1.0));      // Vào game
                _steps.Add(("flow-loading", () => { }, 0.0));
                _steps.Add(("flow-game", () => { }, 8.0));
                return;
            }
            if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "joinfail") >= 0)
            {
                _steps.Add(("", () => _main.Ui.FrontEnd!.DebugShow("connecting"), 2.0));
                _steps.Add(("fe-connecting", () => { }, 10.5));
                _steps.Add(("fe-connect-timeout", () => { }, 0.2));
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("room-smoke"))
            {
                _steps.Add(("rooms", () => _main.Ui.FrontEnd!.DebugShow("join"), 3.5));
                _steps.Add(("name", () => _main.Ui.FrontEnd!.DebugShow("create"), 2.0));
                return;
            }
            foreach (var n in new[] { "title", "join", "select", "create", "lobby", "error", "loading" })
            {
                string name = n;
                _steps.Add(($"fe-{name}", () => _main.Ui.FrontEnd!.DebugShow(name), name == "create" ? 3.0 : name == "loading" ? 0.3 : 1.0));
            }
            return;
        }
        if (_mode == "hpbars")
        {
            HpBarCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "tanthu-ui")
        {
            _main.Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-tanthu-" + Guid.NewGuid().ToString("N"));
            TanThuCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "readability")
        {
            ReadabilityCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "atmosphere")
        {
            AtmosphereCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "weapons")
        {
            WeaponCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "lighting")
        {
            LightingMaterialsCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "seamless")
        {
            SeamlessWorldCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "terrain")
        {
            TerrainCaptureSteps.Append(_steps, _main);
            return;
        }
        if (_mode == "render-check")
        {
            _steps.Add(("render-plaza", () => _main.StartHostGame("capture", "HiepKhach", "con_lon", "thien_su"), 6.0));
            _steps.Add(("render-taphoa", () =>
            {
                _main.World.UpdateStreamingAround(-324f, 370f);
                _main.Wc3Cam.PanTo(-324f, 370f);
            }, 2.0));
            _steps.Add(("render-southgate", () =>
            {
                _main.World.UpdateStreamingAround(-334f, 396f);
                _main.Wc3Cam.PanTo(-334f, 396f);
            }, 2.0));
            return;
        }
        _steps.Add(("02-hud", () => _main.StartHostGame("capture", "HiepKhach", "thieu_lam", "tuc_gia"), 7));
        if (_mode == "baseline")
        {
            foreach (var (n, k) in new[] { ("03-char-B", Godot.Key.B), ("04-skills-K", Godot.Key.K), ("05-inventory-I", Godot.Key.I), ("06-progression-U", Godot.Key.U), ("07-map-M", Godot.Key.M) })
            {
                var key = k;
                _steps.Add((n, () => Key(key), 0.6));
                _steps.Add(("", () => Key(Godot.Key.Escape), 0.3));
            }
            _steps.Add(("08-npc", () => _main.Hud.OpenNpcDialog("npc_tiem_duoc"), 0.6));
        }
        else
        {
            CaptureSteps.AppendAfter(_steps, _main, Key);
        }
    }

    private void HoverGear(string window, string title)
    {
        var slot = _main.Ui.Windows.Open(window)!.FindChildren("*", "Control", true, false)
            .OfType<ItemSlot>().First(x => x.TooltipProvider?.Invoke().Contains(title) == true);
        GD.Print("[GearTooltip] " + slot.TooltipProvider!());
        slot.EmitSignal(Control.SignalName.MouseEntered);
    }

    private async System.Threading.Tasks.Task RunAsync()
    {
        foreach (var (name, setup, wait) in _steps)
        {
            setup();
            await ToSignal(GetTree().CreateTimer(wait), SceneTreeTimer.SignalName.Timeout);
            if (string.IsNullOrEmpty(name)) continue;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var img = GetViewport().GetTexture().GetImage();
            string res = $"{img.GetWidth()}x{img.GetHeight()}";
            string file = Path.Combine(_outDir, $"{res}_{name}.png");
            img.SavePng(file);
            GD.Print($"[UI_CAPTURE] {file}");
        }
        GD.Print("[UI_CAPTURE_DONE]");
        GetTree().Quit(0);
    }
}

/// <summary>Các bước chụp sau khi làm lại UI (mở bằng WindowManager mới). Bổ sung dần theo từng phase.</summary>
public static class CaptureSteps
{
    public static void AppendAfter(List<(string name, Action setup, double wait)> steps, MainController main, Action<Key> press)
    {
        steps.Add(("03-hud-clean", () => { }, 0.5));
        foreach (var (n, k) in new[] { ("04-inventory-I", Key.I), ("05-character-B", Key.B), ("06-skills-K", Key.K), ("09-map-M", Key.M), ("10-progression-U", Key.U), ("12-test-sect-F8", Key.F8) })
        {
            var key = k;
            steps.Add((n, () => press(key), 1.2));
            steps.Add(("", () => press(Key.Escape), 0.4));
        }
        steps.Add(("13-pause-esc", () => press(Key.Escape), 0.8));
        steps.Add(("", () => { main.Ui.Windows.Close("pause"); main.Ui.Windows.Open("settings"); }, 0.8));
        steps.Add(("14-settings", () => { }, 0.3));
        steps.Add(("", () => press(Key.Escape), 0.4));
        steps.Add(("", () => main.Ui.Windows.Open("keybinds"), 0.6));
        steps.Add(("15-keybinds", () => { }, 0.3));
        steps.Add(("", () => main.Ui.Windows.Close("keybinds"), 0.3));
        steps.Add(("", () => { if (main.Ui.Windows.Open("dungeon_result") is DungeonResultWindow w) w.SetResult("Tàng Kiếm Sơn Trang", true, 912, 3, 50, 500); }, 0.6));
        steps.Add(("16-dungeon-result", () => { }, 0.3));
        steps.Add(("", () => main.Ui.Windows.Close("dungeon_result"), 0.3));
        steps.Add(("", () => main.Hud.NewHud?.ShowTutorial(), 0.6));
        steps.Add(("17-tutorial", () => { }, 0.3));
        steps.Add(("", () => { UiSettings.TutorialDone = true; main.Hud.NewHud?.HideTutorial(); }, 0.1));
        steps.Add(("", () => { var q = main.Content.Quests.Keys.First(); main.Net.DoUiAction("accept", q); }, 0.6));
        steps.Add(("11-quests-J", () => press(Key.J), 1.0));
        steps.Add(("", () => press(Key.Escape), 0.3));
        steps.Add(("07-npc-shop", () => main.Hud.OpenNpcDialog("npc_tiem_duoc"), 1.0));
        steps.Add(("", () => press(Key.Escape), 0.3));
        steps.Add(("08-npc-quest", () => main.Hud.OpenNpcDialog(main.Content.Npcs.Values.First(n => n.QuestIds.Count > 0).Id), 1.0));
    }
}
