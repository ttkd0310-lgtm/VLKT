using System.Collections.Generic;
using System.Linq;
using Godot;

namespace VLKT.UI;

/// <summary>
/// Cách hiện cửa sổ trên điện thoại: nền tối chặn chạm xuyên xuống thế giới, cửa sổ co cho vừa màn hình,
/// một nút Đóng lớn ở góc và bảng thông tin món đồ bên phải.
/// </summary>
public partial class TouchWindowLayer : ColorRect
{
    /// <summary>Cửa sổ có ô đồ / ô chiêu: đặt sát trái để chừa chỗ cho bảng thông tin.</summary>
    private static readonly HashSet<string> WithSlots = new()
        { "inventory", "character", "skills", "npc", "socket", "mattich", "comau", "linhdieu", "jianghu", "progression", "kytrancac", "lifeskill" };

    private readonly WindowManager _manager;
    private readonly Button _close = new() { Text = "Đóng", CustomMinimumSize = new Vector2(84, 48), FocusMode = FocusModeEnum.None, TopLevel = true };
    private readonly TouchItemPanel _item = new();

    public TouchWindowLayer(WindowManager manager)
    {
        _manager = manager;
        Color = new Color(0.02f, 0.05f, 0.06f, 0.72f);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _close.AddThemeStyleboxOverride("normal", VlktTheme.Flat(UiColors.CrimsonDark, UiColors.Crimson, 6, 2));
        _close.Pressed += () => _manager.CloseTop();
        _close.ZIndex = 5;
        AddChild(_close);
        AddChild(_item);
        _manager.WindowsChanged += () =>
        {
            Visible = _manager.IsAnyOpen;
            _item.Clear();
            // Nền luôn nằm dưới mọi cửa sổ.
            _manager.MoveChild(this, 0);
        };
        Resized += () => { foreach (var id in _manager.OpenIds.ToList()) if (_manager.Get(id) is { } w) Fit(w); };
    }

    public void Fit(GameWindow w)
    {
        var vp = GetViewportRect().Size;
        var safe = TouchMode.SafeMargins(GetViewport());
        float left = safe.X, top = Mathf.Min(safe.Y, 6), closeW = 84 + 8;
        var room = new Vector2(vp.X - left - safe.Z - closeW, vp.Y - top - 6);
        float k = Mathf.Min(1f, Mathf.Min(room.X / w.Size.X, room.Y / w.Size.Y));
        w.PivotOffset = Vector2.Zero;
        w.Scale = new Vector2(k, k);
        var size = w.Size * k;
        float x = WithSlots.Contains(w.WindowId) ? left : left + (room.X - size.X) / 2;
        w.Position = new Vector2(x, top + (room.Y - size.Y) / 2);
        _close.Position = new Vector2(vp.X - safe.Z - 84, top);
        _item.Place(vp, safe, left + size.X + 8, top + 48 + 8);
    }
}
