using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>
/// Điểm neo thanh máu trên đầu actor. Bản thân nút 3D này không vẽ gì: <see cref="VLKT.UI.OverheadBarLayer"/>
/// chiếu vị trí của nó lên màn hình và vẽ thanh bằng 2D (như nameplate của các MMO), nhờ đó màu không bị
/// tonemap Filmic / glow / khói VFX làm bạc, kích thước luôn sắc nét theo pixel, và dùng chung cách vẽ với HUD.
/// Ẩn/hiện bằng Visible của chính nút này.
/// </summary>
public partial class OverheadHpBar : Node3D
{
    public const string NodeName = "HpBar";
    private static readonly HashSet<OverheadHpBar> _active = new();

    /// <summary>Các thanh đang nằm trong cây cảnh (lớp vẽ duyệt danh sách này mỗi khung hình).</summary>
    public static IReadOnlyCollection<OverheadHpBar> Active => _active;

    public HealthBarMotion Motion { get; } = new();
    public Color Fill { get; private set; } = Colors.Red;
    public Vector2 PixelSize { get; private set; } = new(64, 7);
    public bool IsBoss { get; private set; }
    /// <summary>Quái Tinh Anh: khung xanh lam.</summary>
    public bool IsElite { get; private set; }

    public static OverheadHpBar Create(bool isBoss, Color fill, Vector2 pixelSize, bool isElite = false)
        => new() { Name = NodeName, IsBoss = isBoss, IsElite = isElite, Fill = fill, PixelSize = pixelSize };

    /// <summary>Cập nhật tỉ lệ máu (0..1). snap = nhảy thẳng, không hiệu ứng (vừa hiện lại).</summary>
    public void SetRatio(double ratio, bool snap)
    {
        if (snap) Motion.Snap(ratio); else Motion.SetTarget(ratio);
    }

    public override void _EnterTree() => _active.Add(this);
    public override void _ExitTree() => _active.Remove(this);
}
