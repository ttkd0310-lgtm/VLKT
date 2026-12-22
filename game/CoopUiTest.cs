using System;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Net;

namespace VLKT;

/// <summary>
/// Kiểm thử co-op 2 instance có giao diện (chạy bằng <c>-- coop-ui host</c> và <c>-- coop-ui client</c> trên 127.0.0.1, cổng 7790).
/// Client thao tác qua đường hành động UI (mua, nhận nhiệm vụ, cộng tiềm năng, bấm phím mở cửa sổ), cuối cùng cả hai bên in trạng thái
/// của người chơi client để đối chiếu và chụp ảnh màn hình vào plans/.../after/.
/// </summary>
public partial class MainController
{
    private const int CoopTestPort = 7790;

    private void RunCoopUiTest(string[] args)
    {
        if (args.Contains("flow")) { RunFlowTest(); return; }
        if (args.Contains("death")) { RunDeathTest(); return; }
        if (args.Contains("wipe")) { RunWipeTest(); return; }
        if (args.Contains("inventory-sections"))
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-coop-bag-" + Guid.NewGuid().ToString("N"));
        if (args.Contains("look"))
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-coop-look-" + Guid.NewGuid().ToString("N"));
        bool host = args.Contains("host");
        int secs = int.TryParse(args.FirstOrDefault(a => a.StartsWith("secs="))?.Substring(5), out var sv) ? sv : 60;
        if (Ui.FrontEnd != null) Ui.FrontEnd.Visible = false;   // bỏ qua màn tiêu đề: vào thẳng phòng
        Hud.NewHud?.HideTutorial();
        VLKT.UI.UiSettings.TutorialDone = true;
        if (host) RunCoopHost(secs); else RunCoopClient(secs);
    }

    private void CoopShot(string name)
    {
        if (OS.GetCmdlineUserArgs().Contains("inventory-sections")) return;
        string dir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "plans", "261217-1550-ui-ux-overhaul", "after"));
        Directory.CreateDirectory(dir);
        var size = DisplayServer.WindowGetSize();
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir, $"{size.X}x{size.Y}_{name}.png"));
    }

    private void CoopReport(string who)
    {
        foreach (var s in Net.Sessions.Values)
        {
            int pots = s.Inventory.Bag.Where(i => i.ItemId == "pot_hp_1").Sum(i => i.Quantity);
            GD.Print($"[COOP_UI] {who} sees peer={s.PeerId} name={s.Entity.Name} silver={s.Inventory.Silver} pot_hp_1={pots} quests={s.Quests.Count} level={s.Entity.Level}");
        }
        var ls = Net.LocalSession;
        if (!Net.IsHost && ls != null)
        {
            int pots = ls.Inventory.Bag.Where(i => i.ItemId == "pot_hp_1").Sum(i => i.Quantity);
            GD.Print($"[COOP_UI] client-local name={ls.Entity.Name} silver={ls.Inventory.Silver} pot_hp_1={pots} quests={ls.Quests.Count}");
            var kinds = ActorInfos.All.Values.GroupBy(a => a.Kind).Select(g => $"{g.Key}={g.Count()}");
            GD.Print($"[COOP_UI] client-snapshot actors {string.Join(" ", kinds)}");
        }
    }

    private void RunCoopHost(int secs)
    {
        Net.HostRoom(CoopTestPort);
        var session = Net.CreateOrLoadLocalHostPlayer("coop_host", "ChuPhong", "thieu_lam", "tuc_gia", true);
        _localPeerKey = "P_1";
        LoadWorldFor(session);
        EnterWorld(session);
        if (OS.GetCmdlineUserArgs().Contains("inventory-sections"))
        {
            string last = "";
            var watch = new Godot.Timer { WaitTime = 0.25 };
            watch.Timeout += () =>
            {
                var player = Net.Sessions.Values.FirstOrDefault(p => p.PeerId != 1);
                if (player == null) return;
                string order = BagOrder(player);
                if (order != last) PrintBagOrder("host", player);
                last = order;
            };
            AddChild(watch);
            watch.Start();
        }
        else GetTree().CreateTimer(secs - 8).Timeout += () => { CoopShot("coop-host"); CoopReport("host"); };
        if (OS.GetCmdlineUserArgs().Contains("die")) CoopDeathScript(true, session);
        if (OS.GetCmdlineUserArgs().Contains("look")) { CoopLookScript(true); return; }
        GetTree().CreateTimer(secs).Timeout += () => GetTree().Quit(0);
    }

    private static void PrintBagOrder(string who, PlayerSession player) =>
        GD.Print($"[BagOrder] {who} " + BagOrder(player));

    private static string BagOrder(PlayerSession player) =>
        string.Join(",", player.Inventory.Bag.Select(i => $"{i.InstanceId}x{i.Quantity}"));

    private void RunCoopClient(int secs)
    {
        JoinPort = CoopTestPort;
        BeginJoin("127.0.0.1", "coop_client", "KhachCoop", "con_lon", Content.Sects["con_lon"].Branches[0].Id, true, 45,
            ls =>
            {
                LoadWorldFor(ls);
                EnterWorld(ls);
                GD.Print($"[COOP_UI] client joined as {ls.Entity.Name}");
                var t = GetTree();
                if (OS.GetCmdlineUserArgs().Contains("inventory-sections"))
                {
                    t.CreateTimer(2).Timeout += () => Net.DoUiAction("sort");
                    t.CreateTimer(4).Timeout += () =>
                    {
                        var current = Net.LocalSession!;
                        PrintBagOrder("sorted", current);
                        var stack = current.Inventory.Bag.First(i => i.Quantity > 1);
                        Net.DoUiAction("split", stack.InstanceId, "", 1);
                    };
                    t.CreateTimer(6).Timeout += () =>
                    {
                        var current = Net.LocalSession!;
                        PrintBagOrder("split", current);
                        var group = current.Inventory.Bag.GroupBy(i => Content.Items[i.ItemId].Category).First(g => g.Count() > 1);
                        Net.DoUiAction("move", group.First().InstanceId, group.Last().InstanceId);
                    };
                    t.CreateTimer(8).Timeout += () => PrintBagOrder("client", Net.LocalSession!);
                    return;
                }
                if (OS.GetCmdlineUserArgs().Contains("look")) { CoopLookScript(false); return; }
                var q = Content.Quests.Keys.First();
                t.CreateTimer(4).Timeout += () => { Net.DoUiAction("buy", "pot_hp_1", "", 3); Net.DoUiAction("accept", q); Ui.Windows.Open("inventory"); };
                t.CreateTimer(8).Timeout += () => { Ui.Windows.Open("quests"); CoopShot("coop-client"); };
                t.CreateTimer(secs - 6).Timeout += () => CoopReport("client");
                if (OS.GetCmdlineUserArgs().Contains("die")) CoopDeathScript(false, ls);
            },
            msg => { GD.Print($"[COOP_UI] client join FAILED: {msg}"); GetTree().Quit(2); });
        GetTree().CreateTimer(secs).Timeout += () => GetTree().Quit(0);
    }

    private string PartyHp() => string.Join(", ", ActorInfos.All.Values.Where(a => a.Kind == "P").Select(a => $"{a.Name}:{a.Hp:F0}"));

    /// <summary>
    /// Kịch bản chết trong co-op (thêm tham số <c>die</c>): client tự chết rồi chọn Về thành; host tự chết sau đó. Mỗi bên in trạng thái nhìn thấy
    /// (khung đồng đội = máu trong snapshot) để kiểm tra đồng bộ cả hai chiều.
    /// </summary>
    private void CoopDeathScript(bool host, PlayerSession me)
    {
        string who = host ? "host" : "client";
        var t = GetTree();
        Net.OnDeathStateChanged += (dead, cd, killer, _) => GD.Print($"[COOP_DEATH] {who} nhận trạng thái của chính mình: dead={dead} đếm ngược={cd:F1} kẻ hạ gục='{killer}'");
        if (!host) t.CreateTimer(14).Timeout += () => { Net.SendChatOrCommand("/die"); GD.Print("[COOP_DEATH] client tự /die"); };
        if (!host) t.CreateTimer(17).Timeout += () => { GD.Print($"[COOP_DEATH] client thấy: {PartyHp()}"); CoopShot("coop-death-client-self"); };
        if (!host) t.CreateTimer(20).Timeout += () => { var r = Net.DoUiAction("respawn_town"); GD.Print($"[COOP_DEATH] client chọn về thành ok={r.Ok} msg={r.Message}"); };
        if (host)
        {
            var wait = new Timer { WaitTime = 0.25, Autostart = true };
            AddChild(wait);
            wait.Timeout += () =>
            {
                if (Net.Sessions.Count < 2) return;
                wait.QueueFree();
                t.CreateTimer(16).Timeout += () => { GD.Print($"[COOP_DEATH] host thấy đồng đội chết: {PartyHp()} | clientDead={Net.Sessions.Values.Any(x => x.PeerId != 1 && x.Death.IsDead)}"); CoopShot("coop-death-host-sees-client"); };
                t.CreateTimer(24).Timeout += () => { Net.SendChatOrCommand("/die"); GD.Print("[COOP_DEATH] host tự /die"); };
                t.CreateTimer(28).Timeout += () => GD.Print($"[COOP_DEATH] host: {PartyHp()} dead={me.Death.IsDead}");
                t.CreateTimer(40).Timeout += () => GD.Print($"[COOP_DEATH] host sau đếm ngược tự về thành: dead={me.Death.IsDead} hp={me.Entity.CurrentHp:F0} zone={me.ZoneId}");
            };
        }
        if (!host) t.CreateTimer(28).Timeout += () => { GD.Print($"[COOP_DEATH] client thấy host chết: {PartyHp()}"); CoopShot("coop-death-client-sees-host"); };
        if (!host) t.CreateTimer(42).Timeout += () => GD.Print($"[COOP_DEATH] client thấy: {PartyHp()}");
    }

    private static bool _flowReloaded;

    /// <summary>
    /// Kiểm thử luồng một người (<c>-- coop-ui flow</c>): thao tác túi (sắp xếp, tách, đổi chỗ), khảm đá, vào phụ bản Tàng Kiếm bằng Test Nhanh
    /// và hạ quái bằng /dgclear tới khi hiện bảng kết quả thật, rồi bấm "Thoát ra menu chính" và kiểm tra màn tiêu đề hiện lại.
    /// </summary>
    private void RunFlowTest()
    {
        if (_flowReloaded)
        {
            GetTree().CreateTimer(2).Timeout += () =>
            {
                GD.Print($"[FLOW] sau khi thoát ra menu chính: frontEndActive={Ui.FrontEnd?.Active} lobbyVisible={Hud.IsLobbyVisible}");
                CoopShot("flow-title-again");
                GetTree().Quit(0);
            };
            return;
        }
        if (Ui.FrontEnd != null) Ui.FrontEnd.Visible = false;
        VLKT.UI.UiSettings.TutorialDone = true;
        var session = PrepareHost("flow", "ThuNghiem", "thieu_lam", "tuc_gia", true);
        if (session == null) { GD.Print("[FLOW] không mở được phòng"); GetTree().Quit(2); return; }
        _localPeerKey = "P_1";
        LoadWorldFor(session);
        EnterWorld(session);
        var t = GetTree();
        string Order() => string.Join(",", session.Inventory.Bag.Take(6).Select(i => $"{i.ItemId}x{i.Quantity}"));

        t.CreateTimer(4).Timeout += () =>
        {
            Ui.Windows.Open("inventory");
            GD.Print($"[FLOW] túi trước: {Order()}");
            var r = Net.DoUiAction("sort"); GD.Print($"[FLOW] sort ok={r.Ok} -> {Order()}");
            var stack = session.Inventory.Bag.FirstOrDefault(i => i.Quantity > 3);
            if (stack != null)
            {
                int before = session.Inventory.Bag.Count;
                r = Net.DoUiAction("split", stack.InstanceId, "", 2);
                GD.Print($"[FLOW] split ok={r.Ok} msg={r.Message} ô {before}->{session.Inventory.Bag.Count}");
            }
            var first = session.Inventory.Bag[0];
            var target = session.Inventory.Bag.Last(i => Content.Items[i.ItemId].Category == Content.Items[first.ItemId].Category);
            r = Net.DoUiAction("move", first.InstanceId, target.InstanceId);
            GD.Print($"[FLOW] move ok={r.Ok} vị trí mới={session.Inventory.Bag.FindIndex(i => i.InstanceId == first.InstanceId)}");
        };
        t.CreateTimer(6).Timeout += () => { CoopShot("flow-inventory"); Ui.Windows.Close("inventory"); Ui.Windows.Open("socket"); };
        t.CreateTimer(8).Timeout += () =>
        {
            var gear = session.Inventory.Equipped.Values.Concat(session.Inventory.Bag).FirstOrDefault(i => Content.Items.TryGetValue(i.ItemId, out var d) && d.MaxSockets > 0);
            var gem = session.Inventory.Bag.FirstOrDefault(i => Content.Items.TryGetValue(i.ItemId, out var d) && d.IsGem);
            if (gear != null && gem != null)
            {
                int before = gear.SocketedGems.Count;
                var r = Net.DoUiAction("socket", gear.InstanceId, gem.ItemId);
                GD.Print($"[FLOW] socket ok={r.Ok} msg={r.Message} lỗ {before}->{gear.SocketedGems.Count}");
            }
            else GD.Print($"[FLOW] socket: không có trang bị có lỗ ({gear != null}) hoặc đá ({gem != null}) để thử");
            CoopShot("flow-socket");
            Ui.Windows.Close("socket");
        };
        bool gotResult = false;
        Net.OnDungeonResult += (name, ok, sec, stages, gold, ck, reason) =>
        {
            gotResult = true;
            GD.Print($"[FLOW] kết quả phụ bản: {name} thắng={ok} thời gian={sec}s ải={stages} thưởng={gold}/{ck}");
            GetTree().CreateTimer(1.5).Timeout += () => { CoopShot("flow-dungeon-result"); StartExitFlow(); };
        };
        t.CreateTimer(10).Timeout += () =>
        {
            var r = Net.DoUiAction("dungeon", "tang_kiem", "normal");
            GD.Print($"[FLOW] vào phụ bản ok={r.Ok} msg={r.Message}");
            var tick = new Timer { WaitTime = 1.5, Autostart = true };
            AddChild(tick);
            int n = 0;
            tick.Timeout += () =>
            {
                if (gotResult || ++n > 60) { tick.QueueFree(); if (!gotResult) { GD.Print("[FLOW] hết thời gian chờ kết quả phụ bản"); GetTree().Quit(3); } return; }
                Net.SendChatOrCommand("/dgclear");
            };
        };
    }

    private void StartExitFlow()
    {
        Ui.Windows.CloseAll();
        Ui.Windows.Open("pause");
        GetTree().CreateTimer(1).Timeout += () =>
        {
            CoopShot("flow-pause");
            var pause = Ui.Windows.Get("pause");
            var btn = pause?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Thoát ra menu chính");
            GD.Print($"[FLOW] nút thoát ra menu chính tìm thấy={btn != null}");
            if (btn == null) { GetTree().Quit(4); return; }
            _flowReloaded = true;
            btn.EmitSignal(BaseButton.SignalName.Pressed);
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, Pressed = true });
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, Pressed = false });
            };
        };
    }

    /// <summary>
    /// <c>-- coop-ui death</c>: nhân vật cấp thấp (không Test Nhanh) đứng cạnh quái cho tới khi bị đánh chết, thử cả hai cách hồi sinh
    /// (về thành sau thời gian chờ, và tại chỗ bằng Hồi Sinh Đan), chụp màn trọng thương.
    /// </summary>
    private void RunDeathTest()
    {
        if (Ui.FrontEnd != null) Ui.FrontEnd.Visible = false;
        VLKT.UI.UiSettings.TutorialDone = true;
        var session = PrepareHost("death", "ThuChet", "thieu_lam", "tuc_gia", false);
        if (session == null) { GD.Print("[DEATH] không mở được phòng"); GetTree().Quit(2); return; }
        _localPeerKey = "P_1";
        LoadWorldFor(session);
        EnterWorld(session);
        var t = GetTree();
        void PlaceNextToMob()
        {
            var mob = Net.Mobs.Values.Where(m => m.entity.IsAlive && !m.entity.IsBoss && !m.entity.IsStaticDummy && m.zoneId == "world")
                .OrderByDescending(m => m.entity.BaseStats.NgoaiCong + m.entity.BaseStats.NoiKich).First().entity;
            session.Entity.X = mob.X + 1.2; session.Entity.Z = mob.Z;
            GD.Print($"[DEATH] đặt nhân vật cạnh {mob.Name} Lv{mob.Level} (công {mob.BaseStats.NgoaiCong + mob.BaseStats.NoiKich:F0}) tại ({mob.X:F1},{mob.Z:F1}) hp={session.Entity.CurrentHp:F0}");
        }
        session.Inventory.AddItem("hoi_sinh_dan", 1);
        t.CreateTimer(3).Timeout += PlaceNextToMob;
        var poll = new Timer { WaitTime = 0.5, Autostart = true };
        AddChild(poll);
        int stage = 0; double since = 0; double px = 0, pz = 0;
        poll.Timeout += () =>
        {
            since += 0.5;
            switch (stage)
            {
                case 0:   // chờ chết lần 1
                    if (session.Death.IsDead)
                    {
                        GD.Print($"[DEATH] chết lần 1 bởi '{session.Death.KillerName}', đếm ngược {session.Death.Countdown:F1}s, hp={session.Entity.CurrentHp:F0}");
                        var r = Net.DoUiAction("respawn_town");
                        GD.Print($"[DEATH] về thành quá sớm vẫn được host chấp nhận (nút UI bị khoá 3 giây): ok={r.Ok}");
                        stage = 1; since = 0;
                    }
                    else if (since > 90) { GD.Print("[DEATH] quá hạn: quái không đánh chết được nhân vật"); GetTree().Quit(3); }
                    break;
                case 1:
                    if (since >= 1.0)
                    {
                        GD.Print($"[DEATH] sau về thành: dead={session.Death.IsDead} hp={session.Entity.CurrentHp:F0}/{session.Entity.GetEffectiveStats().MaxHp:F0} vị trí=({session.Entity.X:F1},{session.Entity.Z:F1}) zone={session.ZoneId}");
                        PlaceNextToMob(); stage = 2; since = 0;
                    }
                    break;
                case 2:   // chờ chết lần 2, chụp màn trọng thương, hồi sinh tại chỗ
                    if (session.Death.IsDead && since > 0)
                    {
                        px = session.Entity.X; pz = session.Entity.Z;
                        GD.Print($"[DEATH] chết lần 2 bởi '{session.Death.KillerName}'");
                        stage = 3; since = 0;
                        t.CreateTimer(1.5).Timeout += () => CoopShot("death-screen");
                    }
                    else if (since > 90) { GD.Print("[DEATH] quá hạn lần 2"); GetTree().Quit(3); }
                    break;
                case 3:
                    if (since >= 3.0)
                    {
                        var r = Net.DoUiAction("respawn_here");
                        GD.Print($"[DEATH] hồi sinh tại chỗ ok={r.Ok} msg={r.Message} dead={session.Death.IsDead} hp={session.Entity.CurrentHp:F0} giữ vị trí={Math.Abs(session.Entity.X - px) < 0.5 && Math.Abs(session.Entity.Z - pz) < 0.5} đan còn={session.Inventory.Bag.Count(i => i.ItemId == "hoi_sinh_dan")}");
                        var r2 = Net.DoUiAction("respawn_here");
                        GD.Print($"[DEATH] hồi sinh lần nữa khi đang sống ok={r2.Ok} msg={r2.Message}");
                        stage = 4; since = 0;
                    }
                    break;
                case 4:
                    if (since >= 2.0) { CoopShot("death-after-revive"); GetTree().Quit(0); }
                    break;
            }
        };
    }

    /// <summary>
    /// <c>-- coop-ui wipe</c>: Test Nhanh, vào phụ bản Tàng Kiếm, thử /god (quái không làm chết), rồi /die: cả đội trọng thương thì phụ bản thất bại và hiện bảng kết quả thất bại.
    /// </summary>
    private void RunWipeTest()
    {
        if (Ui.FrontEnd != null) Ui.FrontEnd.Visible = false;
        VLKT.UI.UiSettings.TutorialDone = true;
        var session = PrepareHost("wipe", "ThuDiet", "thieu_lam", "tuc_gia", true);
        if (session == null) { GD.Print("[WIPE] không mở được phòng"); GetTree().Quit(2); return; }
        _localPeerKey = "P_1";
        LoadWorldFor(session);
        EnterWorld(session);
        var t = GetTree();
        Net.OnDungeonResult += (name, ok, sec, stages, gold, ck, reason) =>
        {
            GD.Print($"[WIPE] kết quả: {name} thắng={ok} thời gian={sec}s ải={stages} dead={session.Death.IsDead} zone={session.ZoneId} hp={session.Entity.CurrentHp:F0}");
            t.CreateTimer(1.5).Timeout += () => { GD.Print($"[WIPE] 1,5 giây sau: dead={session.Death.IsDead} zone={session.ZoneId} hp={session.Entity.CurrentHp:F0}"); CoopShot("wipe-result"); GetTree().Quit(0); };
        };
        t.CreateTimer(4).Timeout += () => { var r = Net.DoUiAction("dungeon", "tang_kiem", "normal"); GD.Print($"[WIPE] vào phụ bản ok={r.Ok}"); };
        t.CreateTimer(8).Timeout += () => { Net.SendChatOrCommand("/god"); GD.Print($"[WIPE] god={session.Entity.Invulnerable}"); };
        t.CreateTimer(16).Timeout += () => { GD.Print($"[WIPE] sau 8 giây bên quái với /god: hp={session.Entity.CurrentHp:F0} dead={session.Death.IsDead}"); Net.SendChatOrCommand("/god"); Net.SendChatOrCommand("/die"); };
        t.CreateTimer(40).Timeout += () => { GD.Print("[WIPE] quá hạn không có kết quả"); GetTree().Quit(3); };
    }
}
