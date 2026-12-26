using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// HUD chính kiểu MMO hiện đại: các khối nhỏ neo ở 4 góc, giữa và đáy để thoáng cho chiến đấu.
/// Trên-trái: nhân vật + đồng đội · Trên-giữa: mục tiêu · Trên-phải: minimap, khu vực, nhiệm vụ ·
/// Dưới-trái: chat · Dưới-giữa: thanh thi triển, thanh hành động, EXP · Dưới-phải: lực chiến/tiền + menu.
/// </summary>
public partial class HudRoot : Control
{
    public const int Margin = 12;

    public PlayerFrame Player { get; } = new();
    public PartyFrames Party { get; } = new();
    public TargetFrame Target { get; } = new();
    public Minimap Map { get; } = new(TouchMode.Active ? 104 : 176);
    public ZoneInfoPanel Zone { get; } = new();
    public QuestTracker Quests { get; } = new();
    public ChatBox Chat { get; } = new();
    public CastBar Cast { get; } = new();
    public ActionBar Actions { get; } = new();
    public SectResourceBar Resources { get; } = new();
    public ExpBar Exp { get; } = new();
    public CurrencyPanel Currency { get; } = new();
    public HoatBatChest HoatBat { get; } = new();
    public MenuBar Menu { get; } = new();
    public DeathOverlay Death { get; } = new();

    public Action<string>? OnMenu
    {
        get => Menu.OnMenu;
        set { Menu.OnMenu = value; Currency.OnQuickMenu = value; }
    }

    /// <summary>HUD điện thoại; null trên PC.</summary>
    public TouchHud? Touch { get; private set; }

    private MainController _main = null!;
    private PlayerSession? _session;
    private string _hotbarPath = "";
    private int _lastLevel;
    private double _accum;

    public void Initialize(MainController main, Action<bool> usePotion)
    {
        _main = main;
        Name = "HudRoot";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;

        // Toàn bộ HUD đặt trong 1 MarginContainer FullRect (0..1) để cạnh đáy KHÔNG BAO GIỜ bị cắt khỏi màn hình
        var hudFrame = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        hudFrame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Thanh máu trên đầu actor nằm dưới cùng, mọi khung HUD đè lên trên
        AddChild(new OverheadBarLayer());
        foreach (var m in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
            hudFrame.AddThemeConstantOverride(m, Margin);
        AddChild(hudFrame);

        var hudStack = new Control { MouseFilter = MouseFilterEnum.Ignore };
        hudStack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        hudFrame.AddChild(hudStack);

        // === HÀNG TRÊN (Trên-trái · Trên-giữa · Trên-phải) ===
        var topRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        topRow.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        topRow.AddThemeConstantOverride("separation", 8);

        var tlBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        tlBox.AddThemeConstantOverride("separation", 6);
        tlBox.AddChild(Player); tlBox.AddChild(Party);
        topRow.AddChild(tlBox);

        topRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        var tcBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        tcBox.AddThemeConstantOverride("separation", 6);
        Currency.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Target.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var currencyRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        currencyRow.AddThemeConstantOverride("separation", 12);
        currencyRow.AddChild(Currency); currencyRow.AddChild(HoatBat);
        tcBox.AddChild(currencyRow); tcBox.AddChild(Target);
        topRow.AddChild(tcBox);

        topRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        var trBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        trBox.AddThemeConstantOverride("separation", 6);
        foreach (Control c in new Control[] { Zone, Quests }) { c.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; trBox.AddChild(c); }
        topRow.AddChild(trBox);
        hudStack.AddChild(topRow);

        // === HÀNG DƯỚI (Dưới-trái · Dưới-giữa · Dưới-phải) — neo cứng vào cạnh đáy FullRect ===
        var bottomDock = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        bottomDock.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var bottomRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        bottomRow.AddThemeConstantOverride("separation", 10);

        // Dưới-trái: Chat nằm trên Minimap khung ngọc bích
        var blBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        blBox.AddThemeConstantOverride("separation", 4);
        Chat.CustomMinimumSize = new Vector2(360, 185);
        blBox.AddChild(Chat);
        blBox.AddChild(WrapMinimap(Map));
        bottomRow.AddChild(blBox);

        bottomRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        // Dưới-giữa: Thanh thi triển + Console hành động viền ngọc + EXP
        var bcBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        bcBox.AddThemeConstantOverride("separation", 4);
        Cast.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var actionFrame = new PanelContainer { ThemeTypeVariation = "HudPanel", MouseFilter = MouseFilterEnum.Ignore };
        actionFrame.AddChild(Actions);
        bcBox.AddChild(Cast); bcBox.AddChild(Resources); bcBox.AddChild(actionFrame); bcBox.AddChild(Exp);
        bottomRow.AddChild(bcBox);

        bottomRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        // Dưới-phải: Báo danh hoạt động + Thanh menu nút có icon gốc
        Menu.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        Menu.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        bottomRow.AddChild(Menu);

        bottomDock.AddChild(bottomRow);
        hudStack.AddChild(bottomDock);
        // Hàng đáy tràn khỏi cạnh phải khi tổng bề rộng tối thiểu vượt chiều rộng logic của cửa sổ:
        // báo bề rộng thực tế cho UiSettings để thang giao diện co lại vừa màn hình.
        bottomRow.MinimumSizeChanged += () => SyncRequiredHudWidth(bottomRow);
        Callable.From(() => SyncRequiredHudWidth(bottomRow)).CallDeferred();

        if (TouchMode.Active)
        {
            // Điện thoại: giữ nguyên các khối của HUD PC (dữ liệu nối như cũ) nhưng xếp lại trong TouchHud, khung PC ẩn đi.
            hudFrame.Visible = false;
            Touch = new TouchHud();
            AddChild(Touch);
            Touch.Initialize(_main, this);
        }

        // Nối dữ liệu và hành động
        Map.Terrain = () => _main.World.Terrain;
        Map.Actors = () => _main.ActorInfos;
        Map.LocalKey = () => _main.LocalPeerKey;
        Map.Content = () => _main.Content;
        Map.Session = () => _main.Net.LocalSession;
        Map.Npcs = () => _main.World.InteractiveNpcs.Select(n => (n.npcId, n.name, n.pos)).ToList();
        Map.PanCamera = (x, z) => _main.Wc3Cam.PanTo(x, z);
        Chat.Submit = txt => _main.Net.SendChatOrCommand(txt);
        Actions.CastKey = key => _main.CastHotkeySkill(key);
        Actions.UsePotion = usePotion;
        Actions.ToggleRide = () => _main.Net.DoUiAction("ngoai_hinh", "ride");
        Actions.ToggleCompanion = () => _main.Net.DoUiAction("companion");
        Actions.ToggleAutoCast = skillId => _main.Net.DoUiAction("autocast", skillId);
        Actions.ToggleAutoSkill = skillId => _main.AutoPlay.ToggleSkillDisabled(skillId);
        Actions.CycleAutoTier = () => _main.AutoPlay.CycleTier();
        Actions.OpenAutoWindow = () => _main.Ui.Windows.Toggle("autoplay");
        Actions.LayoutChanged = () => Actions.Layout.Save(_hotbarPath);
        Quests.SuMonTravel = to => _main.Net.DoUiAction("su_mon_go", to);
        Quests.OnClicked = () => OnMenu?.Invoke("quests");
        HoatBat.Open = () => OnMenu?.Invoke("hoatbat");
        Zone.Rows = () => _main.Net.ChienTich;
        Quests.PlayerPos = () => _main.ActorInfos.Get(_main.LocalPeerKey) is { } me ? new Vector2(me.X, me.Z) : null;
        Map.Exploration = () => _main.Net.Exploration;
        Map.RoadEvent = () => _main.Net.LocalRoadEvent;
        Map.Climate = () => _main.Net.WorldHours is { } hours ? WorldClock.Describe(hours) : "";
        Map.QuestTargets = () => Quests.TargetPoints;

        // Màn trọng thương nằm trên cùng, trạng thái do host quyết định
        Death.ReviveItemCount = () => _session?.Inventory.Bag.Where(i => i.ItemId == DeathRules.ReviveItemId).Sum(i => i.Quantity) ?? 0;
        Death.DoAction = k => _main.Net.DoUiAction(k);
        AddChild(Death);
        _main.Net.OnDeathStateChanged += (dead, cd, killer, offer) => Death.SetState(dead, cd, killer, offer);
    }

    /// <summary>Bọc minimap trong khung ngọc bích có thanh tiêu đề Võ Lâm Kỳ Truyền & AutoSave.</summary>
    /// <summary>Cập nhật bề rộng logic hàng đáy cần (cộng lề hai bên) và áp lại thang giao diện nếu thay đổi.</summary>
    private void SyncRequiredHudWidth(Control bottomRow)
    {
        if (!IsInstanceValid(bottomRow)) return;
        float required = Mathf.Max(1800f, bottomRow.GetCombinedMinimumSize().X + 2 * Margin);
        if (Mathf.IsEqualApprox(required, UiSettings.RequiredHudWidth)) return;
        UiSettings.RequiredHudWidth = required;
        UiSettings.ApplyUiScale(GetWindow());
    }

    private static Control WrapMinimap(Minimap map)
    {
        var wrap = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        wrap.AddThemeConstantOverride("separation", 2);
        var saveLbl = ScreenKit.Text("AutoSave · Đang kết nối", VlktTheme.FontTiny, UiColors.GoldBright, true);
        wrap.AddChild(saveLbl);

        var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        frame.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.JadeDeep, UiColors.JadeLight, 4, 2, 4, 4));
        var inner = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        inner.AddThemeConstantOverride("separation", 3);
        var titleBar = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        titleBar.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.JadeDark, UiColors.Jade, 2, 1, 6, 2));
        titleBar.AddChild(ScreenKit.Text("Võ Lâm Kỳ Truyền", VlktTheme.FontSmall, UiColors.GoldBright, true, HorizontalAlignment.Center));
        inner.AddChild(titleBar);
        inner.AddChild(map);
        frame.AddChild(inner);
        wrap.AddChild(frame);
        return wrap;
    }

    public void OnEnteredGame(PlayerSession s)
    {
        _session = s;
        _lastLevel = s.Entity.Level;
        _hotbarPath = $"user://hotbar/{string.Concat(s.PlayerId.Split(System.IO.Path.GetInvalidFileNameChars()))}.json";
        Actions.Layout = HotbarLayout.Load(_hotbarPath);
        Visible = true;
        if (Touch != null) TouchMode.EnterGame(GetWindow());
        Refresh(s, true);
        if (Touch != null) return;   // hướng dẫn hiện tại chỉ nói về chuột và phím
        if (_tutorial == null) { _tutorial = new TutorialHints(); AddChild(_tutorial); }
        _tutorial.Begin();
    }

    private TutorialHints? _tutorial;

    /// <summary>Hiện lại hướng dẫn từ đầu (dùng cho ảnh chụp và nút trong cài đặt).</summary>
    public void HideTutorial() { if (_tutorial != null) _tutorial.Visible = false; }

    public void ShowTutorial() { UiSettings.ShowTutorial = true; UiSettings.TutorialDone = false; _tutorial?.Begin(); }

    /// <summary>Cập nhật HUD từ phiên nhân vật; gọi ở nhịp snapshot (~20 lần/giây) nên giới hạn còn ~10 lần/giây trừ khi ép.</summary>
    public void Refresh(PlayerSession s, bool force = false)
    {
        _session = s;
        if (!Visible) return;
        if (!force && _accum < 0.09) return;
        _accum = 0;
        var actors = _main.ActorInfos;
        string local = _main.LocalPeerKey;
        Player.Refresh(s, _main.Content);
        Player.SetStamina(_main.LocalStamina);
        Party.Refresh(actors, local);
        Target.Refresh(actors, _main.SelectedEntityId);
        Zone.Refresh(s, _main.Net.LocalDungeonState);
        if (Quests.Guide == null && _main.World.WorldSpawns != null) Quests.Guide = new StoryQuestGuide(_main.Content, _main.World.WorldSpawns);
        Quests.Refresh(s, _main.Content);
        Actions.Refresh(s, _main.Content, actors, local, _main.SelectedEntityId, _main.AutoPlay.State.Sequence.BossActive);
        Touch?.Refresh(s);
        Resources.Refresh(s);
        Exp.Refresh(s);
        Currency.Refresh(s);
        HoatBat.Refresh(s, _main.Content);
        if (s.Entity.Level > _lastLevel)
            ToastService.Show($"Lên cấp {s.Entity.Level}!", ToastKind.Good, 3.5);
        _lastLevel = s.Entity.Level;
    }

    public void SetTarget(string key)
    {
        if (_session != null) Target.Refresh(_main.ActorInfos, key);
    }

    public override void _Process(double delta)
    {
        _accum += delta;
        if (Visible) Map.Tick();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || @event is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (_main.Hud.IsLobbyVisible || ConfirmDialog.IsOpen) return;
        if (k.Keycode is Key.Enter or Key.KpEnter && !Chat.InputFocused) { Chat.FocusInput(); GetViewport().SetInputAsHandled(); return; }
        if (Chat.InputFocused) return;
        if (k.Keycode == Key.Escape)
        {
            if (_main.Hud.IsModalOpen) return;
            if (_main.Ui.Windows.CloseTop()) { GetViewport().SetInputAsHandled(); return; }
            if (_main.SelectedEntityId.Length > 0) { _main.ClearSelection(); GetViewport().SetInputAsHandled(); return; }
            _main.Ui.Windows.Open("pause"); GetViewport().SetInputAsHandled();
        }
        else if (k.Keycode == Key.Key1) { Actions.UsePotion?.Invoke(true); }
        else if (k.Keycode == Key.Key2) { Actions.UsePotion?.Invoke(false); }
    }
}
