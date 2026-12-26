using Godot;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>
/// CanvasLayer gốc của toàn bộ UI: giữ Theme, WindowManager, Toast, Tooltip, ConfirmDialog.
/// HUD, màn hình ngoài game và cửa sổ đều là con của lớp này.
/// </summary>
public partial class UiRoot : CanvasLayer
{
    public Control Root { get; private set; } = null!;
    public WindowManager Windows { get; private set; } = null!;
    public ToastService Toasts { get; private set; } = null!;
    public MainController Main { get; private set; } = null!;
    public ZoneTransition Zones { get; private set; } = null!;
    public FrontEnd? FrontEnd { get; private set; }

    private double _syncAccum;
    private SceneTree.NodeAddedEventHandler? _nodeAdded;

    public override void _ExitTree()
    {
        // SceneTree và biến static sống lâu hơn cảnh: gỡ móc để lần nạp lại cảnh (thoát ra menu chính) không gọi vào đối tượng đã huỷ
        if (_nodeAdded != null) GetTree().NodeAdded -= _nodeAdded;
        ToastService.OnShown = null;
    }

    public void Initialize(MainController main)
    {
        Main = main;
        UiSettings.Load();
        TouchMode.Init();
        TouchMode.LeaveGame(GetWindow());
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "ui-capture") < 0) UiSettings.Apply(GetWindow());
        else UiSettings.TutorialDone = true;   // ảnh chụp không bị che bởi hướng dẫn (có bước riêng)
        // Giữ chữ không co nhỏ khi cửa sổ nhỏ hơn 1080p, kể cả khi người chơi kéo đổi kích thước cửa sổ
        var window = GetWindow();
        UiSettings.ApplyUiScale(window);
        window.SizeChanged += () => UiSettings.ApplyUiScale(window);
        Layer = 10;
        UiAssets.Init(main.World.RawDataDir);
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "export-theme") >= 0)
        {
            var err = ResourceSaver.Save(VlktTheme.Build(), "res://UI/Theme/vlkt_theme.tres");
            GD.Print($"[UI_THEME_EXPORT] {err}");
        }

        Root = new Control { Name = "UiRootControl", MouseFilter = Control.MouseFilterEnum.Ignore, Theme = VlktTheme.Shared };
        Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(Root);

        Windows = new WindowManager { Name = "Windows" };
        Root.AddChild(Windows);
        Toasts = new ToastService { Name = "Toasts" };
        Root.AddChild(Toasts);
        Zones = new ZoneTransition { Name = "ZoneTransition" };
        Root.AddChild(Zones);
        Root.AddChild(new ConfirmDialog { Name = "Confirm" });
        Root.AddChild(new TooltipService { Name = "Tooltip" });

        // Âm thanh giao diện: mở/đóng cửa sổ, bấm nút, thông báo (dùng âm thanh gốc audio/ui/*.wav)
        Windows.Sound = cue => main.Audio?.PlayCue(cue);
        ToastService.OnShown = kind =>
        {
            if (kind != ToastKind.Info) main.Audio?.PlayCue(kind == ToastKind.Good ? "hint" : "error");
        };
        _nodeAdded = n =>
        {
            if (n is BaseButton b && IsInstanceValid(Root) && Root.IsAncestorOf(n)) b.Pressed += () => main.Audio?.PlayCue("button");
        };
        GetTree().NodeAdded += _nodeAdded;
    }

    /// <summary>Hiện luồng tiêu đề → chọn nhân vật → vào game, đặt dưới toast/confirm.</summary>
    public void StartFrontEnd()
    {
        FrontEnd = new FrontEnd();
        Root.AddChild(FrontEnd);
        Root.MoveChild(FrontEnd, 0);
        FrontEnd.Initialize(Main);
    }

    public override void _Process(double delta)
    {
        if (Main?.Net == null) return;
        // Thay đổi thật đã được CoopClientSync đẩy ngay; đây chỉ là bản đủ dự phòng. Đẩy dày (trước là 2 lần/giây) bắt
        // máy khách dựng lại cả nhân vật và mọi cửa sổ liên tục, gây khựng.
        _syncAccum += delta;
        if (_syncAccum >= CoopNetworkManager.FullStateRefreshSeconds)
        {
            _syncAccum = 0;
            Main.Net.PushAllPlayerStates();
        }
    }
}
