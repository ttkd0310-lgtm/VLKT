using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace VLKT.UI;

/// <summary>
/// Mở/đóng/toggle cửa sổ: mỗi id một instance, ngăn xếp ESC (đóng cửa sổ trên cùng), nhớ vị trí kéo,
/// cửa sổ mới xếp cạnh nhau thay vì đè lên nhau.
/// </summary>
public partial class WindowManager : Control
{
    private TouchWindowLayer? _touch;
    private readonly Dictionary<string, Func<GameWindow>> _factories = new();
    private readonly Dictionary<string, GameWindow> _windows = new();
    private readonly List<string> _openOrder = new();
    private readonly Dictionary<string, Vector2> _savedPositions = new();

    public event Action? WindowsChanged;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (TouchMode.Active) { _touch = new TouchWindowLayer(this); AddChild(_touch); }
    }

    /// <summary>Điện thoại: co và đặt cửa sổ vừa màn hình. Không làm gì trên PC.</summary>
    public void FitTouch(GameWindow w) => _touch?.Fit(w);

    public void Register(string id, Func<GameWindow> factory) => _factories[id] = factory;

    public bool IsOpen(string id) => _windows.TryGetValue(id, out var w) && w.Visible;
    public bool IsAnyOpen => _windows.Values.Any(w => w.Visible);
    public GameWindow? Get(string id) => _windows.GetValueOrDefault(id);
    public IEnumerable<string> OpenIds => _openOrder.Where(IsOpen);

    /// <summary>Âm thanh mở/đóng cửa sổ (gán bởi UiRoot → AudioManager.PlayCue).</summary>
    public System.Action<string>? Sound;

    public GameWindow? Open(string id)
    {
        if (!_factories.TryGetValue(id, out var factory)) return null;
        if (!_windows.TryGetValue(id, out var w) || !IsInstanceValid(w))
        {
            w = factory();
            w.Manager = this;
            w.Visible = false;
            AddChild(w);
            _windows[id] = w;
        }
        bool wasOpen = w.Visible;
        w.Visible = true;
        _openOrder.Remove(id);
        _openOrder.Add(id);
        if (!wasOpen)
        {
            Sound?.Invoke("click");
            w.Position = _savedPositions.TryGetValue(id, out var p) ? w.ClampToScreen(p) : FindFreePosition(w);
            w.OnOpened();
            FitTouch(w);
            w.PlayOpenAnimation();
        }
        MoveChild(w, GetChildCount() - 1);
        WindowsChanged?.Invoke();
        return w;
    }

    public void Close(string id)
    {
        if (_windows.TryGetValue(id, out var w) && w.Visible)
        {
            w.Visible = false;
            Sound?.Invoke("click");
            _openOrder.Remove(id);
            WindowsChanged?.Invoke();
        }
    }

    public void Toggle(string id)
    {
        if (IsOpen(id)) Close(id); else Open(id);
    }

    public void CloseAll()
    {
        foreach (var id in _openOrder.ToList()) Close(id);
    }

    /// <summary>ESC: đóng cửa sổ trên cùng. Trả true nếu có cửa sổ vừa đóng.</summary>
    public bool CloseTop()
    {
        for (int i = _openOrder.Count - 1; i >= 0; i--)
        {
            if (IsOpen(_openOrder[i])) { Close(_openOrder[i]); return true; }
        }
        return false;
    }

    public void BringToFront(GameWindow w)
    {
        _openOrder.Remove(w.WindowId);
        _openOrder.Add(w.WindowId);
        MoveChild(w, GetChildCount() - 1);
    }

    public void RememberPosition(string id, Vector2 pos) => _savedPositions[id] = pos;

    /// <summary>Gọi khi dữ liệu người chơi đổi: chỉ làm tươi các cửa sổ đang mở.</summary>
    public void RefreshOpen()
    {
        foreach (var w in _windows.Values) if (w.Visible) w.Refresh();
    }

    /// <summary>Xếp cạnh các cửa sổ đang mở: thử vị trí từ trái sang phải, không đè lên cửa sổ nào.</summary>
    private Vector2 FindFreePosition(GameWindow w)
    {
        var vp = GetViewportRect().Size;
        var size = w.Size;
        float y = Mathf.Max(40, (vp.Y - size.Y) / 3);
        float x = 120;
        var others = _windows.Values.Where(o => o != w && o.Visible).Select(o => new Rect2(o.Position, o.Size)).OrderBy(r => r.Position.X).ToList();
        foreach (var r in others)
        {
            var candidate = new Rect2(new Vector2(x, y), size);
            if (!candidate.Intersects(r)) continue;
            x = r.End.X + 12;
        }
        if (x + size.X > vp.X - 20) x = Mathf.Max(10, vp.X - size.X - 20);
        return new Vector2(x, y);
    }
}
