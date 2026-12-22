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

    /// <summary>Thanh nội lực treo ngay dưới thanh máu; chỉ có ở nhân vật người chơi cục bộ (ShowMana).</summary>
    public HealthBarMotion ManaMotion { get; } = new();
    public bool ShowMana { get; private set; }

    /// <summary>Debuff đang dính, mỗi cái một thanh đếm ngược trên đầu (Remaining tự trừ mỗi khung giữa hai lần cập nhật).</summary>
    public IReadOnlyList<OverheadDebuff> Debuffs => _debuffs;
    private readonly List<OverheadDebuff> _debuffs = new();
    /// <summary>Thời lượng lớn nhất từng thấy của mỗi debuff (để tính tỉ lệ còn lại); tăng lên lại = vừa được làm mới.</summary>
    private readonly Dictionary<string, double> _debuffTotals = new();
    private readonly HashSet<string> _seenIds = new();

    public static OverheadHpBar Create(bool isBoss, Color fill, Vector2 pixelSize, bool isElite = false)
        => new() { Name = NodeName, IsBoss = isBoss, IsElite = isElite, Fill = fill, PixelSize = pixelSize };

    /// <summary>Cập nhật tỉ lệ máu (0..1). snap = nhảy thẳng, không hiệu ứng (vừa hiện lại).</summary>
    public void SetRatio(double ratio, bool snap)
    {
        if (snap) Motion.Snap(ratio); else Motion.SetTarget(ratio);
    }

    /// <summary>Bật thanh nội lực với tỉ lệ (0..1), hoặc null để ẩn.</summary>
    public void SetMana(double? ratio)
    {
        if (ratio is not { } r) { ShowMana = false; return; }
        if (!ShowMana) ManaMotion.Snap(r); else ManaMotion.SetTarget(r);
        ShowMana = true;
    }

    /// <summary>Đồng bộ danh sách debuff từ thực thể (bỏ debuff vĩnh viễn ≥ 1 giờ vì không có gì để đếm).</summary>
    public void SetDebuffs(IEnumerable<BuffInstance> buffs)
    {
        _debuffs.Clear();
        _seenIds.Clear();
        foreach (var b in buffs)
        {
            if (!b.Def.IsDebuff || b.Remaining <= 0 || b.Remaining >= 3600) continue;
            string id = b.Def.Id;
            if (!_seenIds.Add(id)) continue;
            double total = _debuffTotals.TryGetValue(id, out var t) && t >= b.Remaining ? t : b.Remaining;
            _debuffTotals[id] = total;
            _debuffs.Add(new OverheadDebuff(b.Def.Name, b.Remaining, total, DebuffOverheadColors.For(b.Def)));
        }
        foreach (var id in new List<string>(_debuffTotals.Keys))
            if (!_seenIds.Contains(id)) _debuffTotals.Remove(id);
    }

    /// <summary>Trừ thời gian còn lại theo khung hình để thanh chạy mượt giữa hai snapshot.</summary>
    public void TickDebuffs(double delta)
    {
        for (int i = 0; i < _debuffs.Count; i++)
            _debuffs[i] = _debuffs[i] with { Remaining = System.Math.Max(0, _debuffs[i].Remaining - delta) };
    }

    public override void _EnterTree() => _active.Add(this);
    public override void _ExitTree() => _active.Remove(this);
}

/// <summary>Một debuff hiển thị trên đầu: tên, giây còn lại, tổng thời lượng, màu theo loại hiệu ứng (<see cref="DebuffOverheadColors"/>).</summary>
public readonly record struct OverheadDebuff(string Name, double Remaining, double Total, Color Color)
{
    public double Ratio => Total > 0 ? System.Math.Clamp(Remaining / Total, 0, 1) : 0;
}
