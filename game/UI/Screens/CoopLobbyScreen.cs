using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>Sảnh chủ phòng: IP Radmin kèm nút Sao chép, danh sách người chơi đã vào (tối đa 4), nút Bắt đầu.</summary>
public partial class CoopLobbyScreen : UiScreen
{
    public CoopNetworkManager Net { get; set; } = null!;
    public ContentDatabase Content { get; set; } = null!;
    public Action? OnStart;

    private Label _ip = null!, _hint = null!;
    private VBoxContainer _players = null!;
    private double _accum;
    private string _address = "";

    /// <summary>IP của máy này: ưu tiên dải Radmin 26.x, nếu không có thì lấy IPv4 riêng đầu tiên.</summary>
    public static (string ip, bool isRadmin) DetectAddress()
    {
        var all = IP.GetLocalAddresses().Where(a => a.Count(c => c == '.') == 3 && !a.StartsWith("127.") && !a.StartsWith("169.254.")).ToList();
        var radmin = all.FirstOrDefault(a => a.StartsWith("26."));
        if (radmin != null) return (radmin, true);
        return (all.FirstOrDefault() ?? "127.0.0.1", false);
    }

    protected override void Build()
    {
        var card = ScreenKit.Card(new Vector2(640, 0), 22);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 12);
        v.AddChild(ScreenKit.Text("PHÒNG CO-OP CỦA BẠN", VlktTheme.FontTitle, UiColors.Accent, true));
        v.AddChild(ScreenKit.Dim("Bạn bè cùng Radmin VPN chọn “Vào phòng bạn bè”. Nếu chưa thấy phòng, hãy gửi địa chỉ bên dưới."));

        var ipRow = new HBoxContainer();
        ipRow.AddThemeConstantOverride("separation", 10);
        _ip = ScreenKit.Text("", 36, UiColors.JadeLight, true);
        _ip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ipRow.AddChild(_ip);
        ipRow.AddChild(ScreenKit.Small("Sao chép", () => { DisplayServer.ClipboardSet(_address); ToastService.Show("Đã sao chép IP.", ToastKind.Good, 1.5); }, 110));
        v.AddChild(ipRow);
        _hint = ScreenKit.Dim("");
        v.AddChild(_hint);
        if (WorldLayout.Active != null)
            v.AddChild(ScreenKit.Text("Mở rộng: đang bật. Bạn vào phòng sẽ tự chuyển theo.", VlktTheme.FontBody, UiColors.JadeLight));

        v.AddChild(ScreenKit.Text($"Người chơi (tối đa {CoopNetworkManager.MaxPlayers})", VlktTheme.FontBody, UiColors.TextDim));
        _players = new VBoxContainer();
        _players.AddThemeConstantOverride("separation", 4);
        v.AddChild(_players);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(ScreenKit.Small("Đóng phòng (Esc)", () => OnBack?.Invoke(), 170));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(ScreenKit.Big("Bắt đầu", () => OnStart?.Invoke(), 220, true));
        v.AddChild(row);
        card.AddChild(v);
        AddChild(ScreenKit.Centered(card));
        Refresh();
    }

    public void Refresh()
    {
        var (ip, radmin) = DetectAddress();
        _address = Net.RoomPort == CoopNetworkManager.DefaultPort ? ip : $"{ip}:{Net.RoomPort}";
        _ip.Text = _address;
        _hint.Text = radmin ? $"Cổng {Net.RoomPort}. Radmin VPN đang hoạt động."
                            : "Chưa thấy địa chỉ Radmin VPN (26.x.x.x). Hãy bật Radmin VPN để bạn bè ở xa vào được.";
        _hint.AddThemeColorOverride("font_color", radmin ? UiColors.TextDim : UiColors.Warn);
        foreach (var c in _players.GetChildren()) { _players.RemoveChild(c); c.QueueFree(); }
        int n = 0;
        foreach (var s in Net.Sessions.Values.OrderBy(s => s.PeerId))
        {
            n++;
            string who = s.PeerId == 1 ? " (chủ phòng)" : "";
            _players.AddChild(ScreenKit.Text($"{n}. {s.Entity.Name}{who}", VlktTheme.FontBody));
        }
        for (; n < CoopNetworkManager.MaxPlayers; n++)
            _players.AddChild(ScreenKit.Text($"{n + 1}. — chờ người chơi —", VlktTheme.FontBody, UiColors.TextDim));
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || Net == null) return;
        _accum += delta;
        if (_accum < 0.5) return;
        _accum = 0; Refresh();
    }

    protected override void OnConfirm() => OnStart?.Invoke();
}
