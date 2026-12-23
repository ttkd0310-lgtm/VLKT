using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;
using VLKT.World;

namespace VLKT.UI;

/// <summary>
/// Điều phối luồng ngoài game: tiêu đề → (IP) → chọn/tạo nhân vật → (sảnh co-op | kết nối) → màn tải → vào game.
/// Mỗi màn là một UiScreen; chỉ một màn hiện tại một lúc.
/// </summary>
public partial class FrontEnd : Control
{
    public const double JoinTimeoutSeconds = 10;

    private MainController _main = null!;
    private TitleScreen _title = null!;
    private JoinRoomScreen _joinRoom = null!;
    private CharacterSelectScreen _select = null!;
    private CharacterCreateScreen _create = null!;
    private CoopLobbyScreen _lobby = null!;
    private LoadingScreen _loading = null!;
    private ConnectingOverlay _overlay = null!;

    private FrontEndMode _mode;
    private string _ip = "";
    private bool _testQuick;
    private PlayerSession? _hostSession;
    private Action? _cancelJoin;

    /// <summary>Việc đang dở khi phải nạp lại cảnh để đổi công tắc "Mở rộng"; cảnh mới làm tiếp từ đây.</summary>
    private sealed record Resume(FrontEndMode Mode, string Ip, int Port, CharacterChoice Choice, bool TestQuick);
    private static Resume? _resume;

    public bool Active => Visible;

    public void Initialize(MainController main)
    {
        _main = main;
        Name = "FrontEnd";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var content = main.Content;
        string saves = main.Net.SaveRootDir;

        _title = new TitleScreen { OnSettings = () => _main.Ui.Windows.Open("settings"), OnSolo = () => StartFlow(FrontEndMode.Solo), OnHost = () => StartFlow(FrontEndMode.Host), OnJoin = () => { _mode = FrontEndMode.Join; Show(_joinRoom); } };
        _joinRoom = new JoinRoomScreen { OnBack = () => Show(_title), OnNext = (ip, port) => { _ip = ip; _main.JoinPort = port; GoSelect(); } };
        _select = new CharacterSelectScreen { Content = content, SaveRoot = saves, OnBack = BackFromSelect, OnCreate = GoCreate, OnPlay = Proceed };
        _create = new CharacterCreateScreen { Content = content, SaveRoot = saves, RawDir = main.World.RawDataDir, OnBack = () => Show(_select), OnCreated = Proceed };
        _lobby = new CoopLobbyScreen { Net = main.Net, Content = content, OnBack = CloseRoom, OnStart = EnterFromLobby };
        _loading = new LoadingScreen();
        _overlay = new ConnectingOverlay { Name = "Connecting" };

        foreach (var s in new UiScreen[] { _title, _joinRoom, _select, _create, _lobby, _loading })
        { s.Visible = false; AddChild(s); }
        AddChild(_overlay);

        _select.Expansion = SeamlessWorldSwitch.Enabled;
        Show(_title);
        if (_resume is not { } resume) return;
        _resume = null;
        (_mode, _ip, _testQuick) = (resume.Mode, resume.Ip, resume.TestQuick);
        _main.JoinPort = resume.Port;
        GoSelect();
        Callable.From(() => Proceed(resume.Choice, resume.TestQuick)).CallDeferred();
    }

    /// <summary>Nạp lại cảnh chính với công tắc "Mở rộng" mới rồi vào tiếp bằng nhân vật đã chọn.</summary>
    private async void SwitchExpansion(bool on, CharacterChoice choice)
    {
        _resume = new Resume(_mode, _ip, _main.JoinPort, choice, _testQuick);
        SeamlessWorldSwitch.Enabled = on;
        Show(_loading);
        _loading.Preview(on ? "Mở rộng" : "Bản đồ gốc", 0.3, "Nạp lại bản đồ…");
        // Nhường hai khung hình để màn tải kịp hiện trước khi nạp.
        for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetTree().ReloadCurrentScene();
    }

    private void Show(Control screen)
    {
        Visible = true;
        foreach (var c in GetChildren())
            if (c is UiScreen s) s.Visible = s == screen;
        _overlay.Close();
    }

    private void StartFlow(FrontEndMode mode) { _mode = mode; GoSelect(); }

    private void GoSelect()
    {
        _select.Mode = _mode;
        _select.TestQuick = _testQuick;
        if (_select.IsInsideTree()) _select.Reload();
        Show(_select);
    }

    private void GoCreate()
    {
        _testQuick = _select.TestQuick;
        _create.TestQuick = _testQuick;
        _create.ConfirmText = _mode switch { FrontEndMode.Host => "Tạo nhân vật và mở phòng", FrontEndMode.Join => "Tạo nhân vật và kết nối", _ => "Tạo nhân vật và vào game" };
        Show(_create);
    }

    private void BackFromSelect() => Show(_mode == FrontEndMode.Join ? _joinRoom : _title);

    private void Proceed(CharacterChoice c, bool testQuick)
    {
        _testQuick = testQuick;
        if (_mode != FrontEndMode.Join)
        {
            if (!OS.GetCmdlineUserArgs().Contains(WorldLayout.Argument)) UiSettings.SaveExpansion(_select.Expansion);
            if (_select.Expansion != SeamlessWorldSwitch.Enabled) { SwitchExpansion(_select.Expansion, c); return; }
        }
        switch (_mode)
        {
            case FrontEndMode.Solo:
                if (!PrepareHost(c)) return;
                RunLoading();
                break;
            case FrontEndMode.Host:
                if (!PrepareHost(c)) return;
                _lobby.Refresh();
                Show(_lobby);
                break;
            default:
                Connect(c);
                break;
        }
    }

    // ---- Chủ phòng / chơi đơn ----

    private bool PrepareHost(CharacterChoice c)
    {
        try
        {
            _hostSession = _main.PrepareHost(c.PlayerId, c.Name, c.SectId, c.Branch, _testQuick, solo: _mode == FrontEndMode.Solo);
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[Save] {ex.GetType().Name}");
            _main.Net.Disconnect();
            ToastService.Show("Không thể nạp nhân vật. Kiểm tra file lưu.", ToastKind.Error, 6);
            Show(_select);
            return false;
        }
        _main.Net.AdvertiseRoom = _hostSession != null && _mode == FrontEndMode.Host;
        if (_hostSession == null)
        {
            ToastService.Show("Không mở được cổng mạng 7777–7781. Có thể bạn đang chạy một bản game khác.", ToastKind.Error, 6);
            Show(_select);
            return false;
        }
        return true;
    }

    private void CloseRoom()
    {
        ConfirmDialog.Ask("Đóng phòng? Bạn bè đang trong phòng sẽ bị ngắt kết nối.", () =>
        {
            _main.Net.Disconnect();
            _hostSession = null;
            Show(_select);
        }, "Đóng phòng");
    }

    private void EnterFromLobby() => RunLoading();

    // ---- Vào phòng bạn bè ----

    private void Connect(CharacterChoice c)
    {
        _overlay.ShowConnecting(_ip, CancelJoin);
        _cancelJoin = _main.BeginJoin(_ip, c.PlayerId, c.Name, c.SectId, c.Branch, _testQuick, JoinTimeoutSeconds,
            session => { _overlay.Close(); _cancelJoin = null; RunLoading(session); },
            msg =>
            {
                _cancelJoin = null;
                if (WorldLayout.HostUsesLayout(msg) is { } on && on != SeamlessWorldSwitch.Enabled) SwitchExpansion(on, c);
                else _overlay.ShowError(msg, () => _overlay.Close());
            });
    }

    private void CancelJoin()
    {
        _cancelJoin?.Invoke();
        _cancelJoin = null;
        _overlay.Close();
    }

    /// <summary>Chỉ dùng khi chụp ảnh: nhảy thẳng tới một màn.</summary>
    public void DebugShow(string name)
    {
        switch (name)
        {
            case "title": Show(_title); break;
            case "join": _mode = FrontEndMode.Join; Show(_joinRoom); break;
            case "select": _mode = FrontEndMode.Solo; GoSelect(); break;
            case "create": _mode = FrontEndMode.Solo; GoCreate(); break;
            case "lobby":
                _mode = FrontEndMode.Host;
                _hostSession = _main.PrepareHost("fe_capture", "HiepKhach", "thieu_lam", "tuc_gia", true);
                _lobby.Refresh(); Show(_lobby); break;
            case "error": Show(_joinRoom); _overlay.ShowError($"Không tìm thấy phòng ở 26.1.2.3. Kiểm tra Radmin VPN và chắc chắn chủ phòng đã mở phòng.", () => { }); break;
            case "loading": Show(_loading); _loading.Preview("Biện Kinh", 0.6, "Nạp bản đồ Biện Kinh…"); break;
            case "connecting": _mode = FrontEndMode.Join; _ip = "26.1.2.3"; Show(_select); Connect(new CharacterChoice("fe_capture", "HiepKhach", "thieu_lam", "tuc_gia", true)); break;
        }
    }

    // ---- Màn tải ----

    private void RunLoading(PlayerSession? session = null)
    {
        session ??= _hostSession ?? _main.Net.LocalSession;
        if (session == null) return;
        string zoneName = UiTextFormatter.Zone(session.ZoneId);
        Show(_loading);
        var steps = new List<(string, Action)>
        {
            ("Nạp bản đồ " + zoneName, () => _main.LoadWorldFor(session)),
            ("Dựng giao diện", () => _main.EnterWorld(session)),
        };
        _loading.Run(zoneName, steps, () =>
        {
            Visible = false;
            _main.Ui.Zones.ShowBanner(zoneName);
        });
    }
}
