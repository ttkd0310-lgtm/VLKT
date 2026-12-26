using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// Cầu nối giữa MainController và giao diện trong game: tạo <see cref="HudRoot"/>, đăng ký các cửa sổ,
/// xử lý phím tắt cửa sổ và chuyển tin nhắn/kết quả hành động vào khung chat và toast.
/// Toàn bộ HUD cũ dựng bằng code đã được thay bằng <see cref="HudRoot"/> và các cửa sổ trong UI/Windows.
/// </summary>
public partial class GameHud : CanvasLayer
{
    private MainController _main = null!;
    internal readonly System.Collections.Generic.HashSet<string> SeenBagItems = new();
    private PlayerSession? _currentSession;
    private string _lastWindowSignature = "";

    public HudRoot? NewHud { get; private set; }

    /// <summary>Còn ở màn tiêu đề / chọn nhân vật / sảnh (chưa vào thế giới): chặn phím tắt trong game.</summary>
    public bool IsLobbyVisible => (_main.Ui?.FrontEnd?.Active ?? false) || (_main.UseFrontEnd && _main.Ui?.FrontEnd == null);
    public bool IsChatFocused => NewHud?.Chat.InputFocused == true || GetViewport().GuiGetFocusOwner() is LineEdit;
    public bool IsModalOpen => false;

    public void Initialize(MainController main)
    {
        _main = main;
        NewHud = new HudRoot();
        _main.Ui.Root.AddChild(NewHud);
        _main.Ui.Root.MoveChild(NewHud, 0);
        NewHud.Initialize(_main, UsePotion);
        NewHud.OnMenu = OnMenu;
        RegisterWindows();

        _main.Net.OnSystemMessage += msg =>
        {
            PushLog($"[color=yellow]{msg}[/color]");
            if (IsLobbyVisible) ToastService.Show(msg, ToastKind.Warn, 5);   // ở sảnh thì khung chat chưa hiện nên phải báo bằng toast
        };
        _main.Net.OnChatMessage += (who, msg) => NewHud.Chat.Add(ChatChannel.Player, $"[b][color=#9fe8e0]{who}:[/color][/b] {msg}");
        _main.Net.OnUiActionResult += OnActionResult;
        _main.Net.OnChoiceDialog += dialog => { if (_main.Ui.Windows.Open("choice") is ChoiceWindow w) w.SetDialog(dialog); };
        _main.Net.OnDungeonResult += (name, ok, sec, stages, gold, ck, reason) =>
        {
            if (_main.Ui.Windows.Open("dungeon_result") is DungeonResultWindow w) w.SetResult(name, ok, sec, stages, gold, ck, reason);
        };
        _main.Net.OnPlayerStateChanged += () => CallDeferred(nameof(RefreshLocalStatsDeferred));
    }

    private void RefreshLocalStatsDeferred()
    {
        var ls = _main?.Net?.LocalSession;
        if (ls != null && !IsLobbyVisible) RefreshStats(ls);
    }

    private void RegisterWindows()
    {
        var w = _main.Ui.Windows;
        w.Register("inventory", () => new InventoryWindow(_main));
        w.Register("character", () => new CharacterWindow(_main));
        w.Register("skills", () => new SkillsWindow(_main));
        w.Register("mattich", () => new MatTichWindow(_main));
        w.Register("comau", () => new CoMauWindow(_main));
        w.Register("jianghu", () => new JianghuWindow(_main));
        w.Register("titles", () => new TitleWindow(_main));
        w.Register("lichduyet", () => new LichDuyetWindow(_main));
        w.Register("hoatbat", () => new HoatBatWindow(_main));
        w.Register("ngoaihinh", () => new NgoaiHinhWindow(_main));
        w.Register("kytrancac", () => new KyTranCacWindow(_main));
        w.Register("linhdieu", () => new LinhDieuWindow(_main));
        w.Register("lifeskill", () => new LifeSkillWindow(_main));
        w.Register("activity", () => new ActivityTimerWindow(_main));
        w.Register("guild", () => new GuildWindow(_main));
        w.Register("quests", () => new QuestLogWindow(_main));
        w.Register("choice", () => new ChoiceWindow(_main));
        w.Register("map", () => new MapWindow(_main));
        w.Register("kinhmach", () => new KinhMachWindow(_main));
        w.Register("progression", () => new ProgressionWindow(_main));
        w.Register("npc", () => new NpcDialogWindow(_main));
        w.Register("pause", () => new PauseMenu(_main));
        w.Register("dungeon_result", () => new DungeonResultWindow(_main));
        w.Register("socket", () => new SocketWindow(_main));
        w.Register("keybinds", () => new KeybindsWindow());
        w.Register("settings", () => new SettingsWindow(_main));
        w.Register("autoplay", () => new AutoPlayWindow(_main));
        w.Register("wiki", () => new WikiWindow(_main));
        w.Register("touch_menu", () => new TouchMenuWindow(_main, OnMenu));
        w.Register("test_sect", () => new DebugSectWindow(_main));
    }

    private void OnMenu(string id)
    {
        switch (id)
        {
            case "test_home": _main.TeleportLocalPlayerToZone("bien_kinh"); break;
            case "test_save": _main.Net.SendChatOrCommand("-save"); break;
            default: _main.Ui.Windows.Toggle(id); break;
        }
    }

    public void OpenNpcDialog(string npcId, string? displayNameOverride = null, string? rawUnitId = null)
    {
        if (npcId == "open_map")
        {
            _main.Ui.Windows.Open("map");
            return;
        }
        if (npcId == "npc_dungeon_next_stage")
        {
            _main.Net.RequestDungeonStageAdvanceVote();
            return;
        }
        if (_main.Ui.Windows.Open("npc") is NpcDialogWindow w) w.SetNpc(npcId, displayNameOverride, rawUnitId);
    }

    private void UsePotion(bool hp)
    {
        _main.AutoPlay?.NotifyManualInput();
        if (_currentSession is not { } s) return;
        var rule = PotionSlotRules.Pick(s.Entity, s.Inventory, _main.Content.Items, hp, NewHud.Actions.Layout.PotionId(hp));
        if (rule != null) _main.Net.DoUiAction("use", s.Inventory.Bag.First(i => i.ItemId == rule.Id && i.Quantity > 0).InstanceId);
        else if (PotionSlotRules.Owned(s.Inventory, _main.Content.Items, hp).Count > 0) ToastService.Show("Chưa đủ cấp để dùng loại bình đang có.", ToastKind.Warn);
        else ToastService.Show("Hết thuốc! Mua thêm ở Chủ Tiệm Dược Phẩm tại Biện Kinh.", ToastKind.Warn);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsLobbyVisible || IsChatFocused) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        string id = Keybinds.ActionFor(key.Keycode);
        if (id == "auto_toggle")
        {
            _main.AutoPlay.ToggleOnOff();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (id == "ngu_kiem" && WorldLayout.Active != null)
        {
            _main.Net.DoUiAction("ngu_kiem");
            GetViewport().SetInputAsHandled();
            return;
        }
        if (id == "ride")
        {
            _main.Net.DoUiAction("ngoai_hinh", "ride");
            GetViewport().SetInputAsHandled();
            return;
        }
        if (id is "character" or "inventory" or "skills" or "mattich" or "lifeskill" or "activity" or "guild" or "quests" or "kinhmach" or "progression" or "lichduyet" or "map" or "settings" or "test_sect" or "autoplay" or "wiki")
        {
            _main.Ui.Windows.Toggle(id);
            GetViewport().SetInputAsHandled();
        }
    }

    public void OnEnteredGame(PlayerSession session)
    {
        SeenBagItems.Clear();
        SeenBagItems.UnionWith(session.Inventory.Bag.Concat(session.Inventory.Equipped.Values).Select(i => i.InstanceId));
        _currentSession = session;
        _lichDuyetLevel = -1;   // nhân vật khác: lấy mốc lại, không báo lên cấp
        _rideHinted = false;
        NewHud?.OnEnteredGame(session);
        if (TouchMode.Active)
            PushLog("[color=#9fe8a0]Chào mừng tới Biện Kinh! Gạt bên trái để đi. Chạm chiêu để tự nhắm, giữ rồi kéo để ngắm. Chạm NPC để nói chuyện.[/color]");
        else PushLog("[color=#9fe8a0]Chào mừng tới Biện Kinh! Chuột phải: di chuyển hoặc tấn công. Click NPC để nói chuyện. Q W E R D F Z X C T: dùng chiêu. Gõ /help để xem lệnh.[/color]" +
                (Keybinds.Label("wiki") is { Length: > 0 } wikiKey ? $" [color=#ffd166]Bấm {wikiKey} để mở Wiki tra cứu.[/color]" : ""));
    }

    public void RefreshStats(PlayerSession session, bool forceWindows = false)
    {
        _currentSession = session;
        NewHud?.Refresh(session);
        NotifyLichDuyet(session);
        NotifyRide(session);
        // Chỉ dựng lại nội dung cửa sổ đang mở khi trạng thái liên quan thực sự đổi,
        // tránh hủy & tạo lại Button ở tần số 20Hz làm trượt click (ví dụ nút vào phụ bản).
        string sig = BuildWindowSignature(session);
        if (forceWindows || sig != _lastWindowSignature)
        {
            _lastWindowSignature = sig;
            _main.Ui.Windows.RefreshOpen();
        }
    }

    private int _lichDuyetLevel = -1;

    /// <summary>Báo khi Lịch Duyệt lên cấp và chỉ chỗ xem quyền lợi.</summary>
    private void NotifyLichDuyet(PlayerSession session)
    {
        int level = LichDuyetRules.Level(session.Progression), before = _lichDuyetLevel;
        _lichDuyetLevel = level;
        if (before < 0 || level <= before) return;
        string msg = $"Lịch Duyệt lên cấp {level}! Nhấn {Keybinds.Label("lichduyet")} để xem quyền lợi và nhận Phúc Lợi.";
        PushLog($"[color=#ffd166]{msg}[/color]");
        ToastService.Show(msg, ToastKind.Good, 5);
    }

    private bool _rideHinted;

    /// <summary>Nhắc phím lên thú một lần mỗi lượt chơi, ngay khi nhân vật có thú cưỡi được mà chưa cưỡi.</summary>
    private void NotifyRide(PlayerSession session)
    {
        if (_rideHinted) return;
        bool wears = session.Inventory.Equipped.ContainsKey(EquipSlot.Mount);
        if (NgoaiHinhRules.MountToRide(session.Progression, session.Entity, wears) == null) return;
        _rideHinted = true;
        string key = TouchMode.Active ? "nút Thú" : Keybinds.Label("ride");
        string msg = NgoaiHinhRules.IsRiding(session.Progression, session.Entity, wears)
            ? $"Đang cưỡi thú. Nhấn {key} để xuống hoặc lên lại." : $"Bạn đã có thú cưỡi! Nhấn {key} để lên thú, nhấn lại để xuống.";
        PushLog($"[color=#ffd166]{msg}[/color]");
        ToastService.Show(msg, ToastKind.Good, 5);
    }

    private string BuildWindowSignature(PlayerSession s)
    {
        var inv = s.Inventory;
        var p = s.Progression;
        var e = s.Entity;
        var dg = _main.Net.LocalDungeonState;
        return string.Join('|',
            s.ZoneId, e.SectId, e.Branch, e.Level, e.SkillPoints,
            e.Potentials.UnspentPoints, e.Potentials.SucManh, e.Potentials.NoiCong, e.Potentials.ThanPhap, e.Potentials.GanCot,
            e.SkillLevels.Values.Sum(),
            string.Join(',', inv.Bag.Select(i => i.InstanceId)),
            inv.Silver, inv.Gold, inv.Bag.Count, inv.Bag.Sum(i => (long)i.Quantity), inv.Bag.Sum(i => i.EnhanceLevel + i.SocketedGems.Count),
            inv.Equipped.Count, inv.Equipped.Values.Sum(i => i.EnhanceLevel + i.SocketedGems.Count),
            s.Quests.Count, s.Quests.Sum(q => q.Counts.Values.Sum()), s.Quests.Count(q => q.Completed), s.Quests.Count(q => q.TurnedIn),
            s.Companion != null,
            p.ChuyenSinh, p.HoaCanhLevel, p.HoaCanhMeridian, p.KinhMachPoints, p.Acupoints.Values.Sum(), p.DanDienChanKhi, p.KhiHaiCap, p.DanDienRealm, p.ChanKhi, p.KimXaTier, p.KimXa[0], p.KimXa[1], p.KimXa[2],
            p.Repeatable.SuMonPoints, p.Repeatable.SuMonMob, p.Repeatable.SuMonBoss, p.Repeatable.SuMonRemaining, p.Repeatable.SuMonMilestone,
            string.Join(',', p.Repeatable.SuMonOffers.Select(o => o.UnitId)),
            p.MatTichTier, p.MatTichLevel, p.SuMonPoints, string.Join(',', p.YeuQuyetSlots),
            string.Join(',', p.Repeatable.YeuQuyet), string.Join(',', p.YeuQuyetCaoCap),
            dg?.Name ?? "", dg?.Stage ?? 0, dg?.Completed ?? false, dg?.Failed ?? false);
    }

    public void SetSelectedTarget(string key) => NewHud?.SetTarget(key);

    public void PushLog(string bbcode) => NewHud?.Chat.Add(ChatChannel.System, bbcode);

    private void OnActionResult(UiActionResult r)
    {
        if (string.IsNullOrEmpty(r.Message)) return;
        PushLog(r.Ok ? $"[color=#9fe8a0]{r.Message}[/color]" : $"[color=#ff9a8a]{r.Message}[/color]");
        ToastService.Show(r.Message, r.Ok ? ToastKind.Good : ToastKind.Error);
        if (r.Ok)
        {
            _lastWindowSignature = "";
            _main.Ui.Windows.RefreshOpen();
        }
    }
}
