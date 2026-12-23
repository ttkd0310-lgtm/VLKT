using System.Collections.Generic;
using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Điểm neo tên trên đầu actor/NPC. Nút 3D này không vẽ gì: <see cref="VLKT.UI.OverheadBarLayer"/> chiếu vị trí lên màn hình
/// rồi vẽ chữ 2D ngay trên thanh máu. Nhờ vậy cỡ chữ tính theo pixel màn hình (không co khi zoom xa),
/// theo thang UI của người chơi, và luôn thẳng hàng với thanh máu. Ẩn/hiện bằng Visible của chính nút này.
/// </summary>
public partial class OverheadName : Node3D
{
    public const string NodeName = "Nameplate";
    /// <summary>Cỡ chữ (pixel giao diện, trước khi nhân thang UI) của tên thường và tên boss.</summary>
    public const int NormalFontSize = 15, EliteFontSize = 17, BossFontSize = 18;

    private static readonly HashSet<OverheadName> _active = new();

    /// <summary>Các tên đang nằm trong cây cảnh (lớp vẽ duyệt danh sách này mỗi khung hình).</summary>
    public static IReadOnlyCollection<OverheadName> Active => _active;

    public string Text { get; set; } = "";
    public Color Color { get; set; } = Colors.White;
    public bool IsBoss { get; set; }
    /// <summary>Quái Tinh Anh: chữ to hơn quái thường, xếp ưu tiên sau boss.</summary>
    public bool IsElite { get; set; }
    /// <summary>Đang được chọn hoặc rê chuột: vẽ đè lên tên khác khi chồng nhau.</summary>
    public bool Highlighted { get; set; }

    /// <summary>Hệ ngũ hành vẽ thành icon trước tên; null = không có icon (Vô hệ, người chơi, đồng hành, NPC).</summary>
    public VLKT.Core.ElementType? Element { get; set; }

    public int FontSize => IsBoss ? BossFontSize : IsElite ? EliteFontSize : NormalFontSize;

    public static OverheadName Create(string text, Color color, bool isBoss, Vector3 position, bool isElite = false)
        => new() { Name = NodeName, Text = text, Color = color, IsBoss = isBoss, IsElite = isElite, Position = position };

    public override void _EnterTree() => _active.Add(this);
    public override void _ExitTree() => _active.Remove(this);
}
