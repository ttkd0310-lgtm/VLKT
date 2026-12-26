using System;
using Godot;

namespace VLKT.UI;

/// <summary>Dữ liệu kéo-thả giữa các ô (túi đồ, trang bị, thanh hành động).</summary>
public sealed class SlotDragData
{
    public string Source { get; init; } = "";   // "bag" | "equip" | "hotbar" | "skill"
    public string Key { get; init; } = "";      // instanceId, tên ô trang bị, id kỹ năng...
    public Texture2D? Icon { get; init; }
}

/// <summary>
/// Ô vuông dùng chung: icon, viền màu phẩm chất, số lượng góc dưới phải, "+N" cường hoá góc trên trái,
/// quét hồi chiêu, khoá, tooltip, chuột trái/phải, kéo-thả.
/// </summary>
public partial class ItemSlot : Control
{
    private readonly TextureRect _icon = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _glyph = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _count = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, MouseFilter = MouseFilterEnum.Ignore, ThemeTypeVariation = "OutlinedLabel" };
    private readonly Label _plus = new() { MouseFilter = MouseFilterEnum.Ignore, ThemeTypeVariation = "OutlinedLabel" };
    private readonly Label _hotkey = new() { MouseFilter = MouseFilterEnum.Ignore, ThemeTypeVariation = "OutlinedLabel" };
    private readonly ColorRect _dim = new() { Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly Label _cdText = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, ThemeTypeVariation = "OutlinedLabel" };
    private readonly CooldownSweep _sweep = new();
    private readonly Label _lock = new() { Text = "🔒", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private StyleBoxFlat _frame = VlktTheme.Flat(UiColors.SlotBg, UiColors.JadeDark, 3, 2, 0, 0);
    private bool _hover;
    private bool _selected;
    private bool _hasContent;
    private static Texture2D? _emptySlotTex;
    private static bool _emptySlotChecked;

    public Action? MarkSeen { get; set; }
    private bool _rare;
    private ColorRect? _restricted;
    private Label? _newMark;

    public void SetBagCues(bool rare, bool restricted, bool fresh)
    {
        _rare = rare;
        if (restricted && _restricted == null)
        {
            _restricted = new ColorRect { Color = new Color(1, 0.08f, 0.06f, 0.32f), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(_restricted);
            _restricted.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MoveChild(_restricted, _count.GetIndex());
        }
        if (_restricted != null) _restricted.Visible = restricted;
        if (fresh && _newMark == null)
        {
            _newMark = new Label { Text = "●", ThemeTypeVariation = "OutlinedLabel", MouseFilter = MouseFilterEnum.Ignore };
            _newMark.AddThemeColorOverride("font_color", UiColors.GoldBright);
            AddChild(_newMark);
            _newMark.Position = new Vector2(CustomMinimumSize.X - 16, -3);
        }
        if (_newMark != null) _newMark.Visible = fresh;
        QueueRedraw();
    }

    public SlotDragData? DragData { get; set; }
    public Func<string>? TooltipProvider { get; set; }
    /// <summary>Độ rộng chữ tooltip; 0 = mặc định.</summary>
    public float TooltipWidth { get; set; }
    public Func<SlotDragData, bool>? CanDrop { get; set; }
    public Action<SlotDragData>? Dropped { get; set; }
    public Action? LeftClicked { get; set; }
    public Action? RightClicked { get; set; }
    public Action? ShiftLeftClicked { get; set; }
    public Action<Vector2>? DraggedOutside { get; set; }
    /// <summary>Tên nút của <see cref="LeftClicked"/> trong bảng thông tin trên điện thoại.</summary>
    public string TouchLeftLabel { get; set; } = "Chọn";
    private Vector2? _touchPress;

    public ItemSlot(float size = 48)
    {
        CustomMinimumSize = new Vector2(size, size);
        // Cảm ứng: để ngón tay vuốt trên ô vẫn cuộn được danh sách chứa nó.
        MouseFilter = TouchMode.Active ? MouseFilterEnum.Pass : MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
    }

    public override void _Ready()
    {
        foreach (var c in new Control[] { _icon, _glyph, _dim, _sweep, _cdText, _lock, _count, _plus, _hotkey })
        {
            c.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(c);
        }
        _icon.OffsetLeft = _icon.OffsetTop = 3; _icon.OffsetRight = _icon.OffsetBottom = -3;
        _glyph.AddThemeFontSizeOverride("font_size", VlktTheme.FontHeader);
        _count.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        _count.OffsetRight = -3; _count.OffsetBottom = -1;
        _plus.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        _plus.AddThemeColorOverride("font_color", UiColors.Accent);
        _plus.OffsetLeft = 3; _plus.OffsetTop = 0;
        _hotkey.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        _hotkey.AddThemeColorOverride("font_color", UiColors.Accent);
        _hotkey.OffsetLeft = 3; _hotkey.OffsetTop = 0;
        _cdText.AddThemeFontSizeOverride("font_size", VlktTheme.FontHeader);
        _lock.AddThemeFontSizeOverride("font_size", VlktTheme.FontHeader);
        TooltipService.Attach(this, () => TooltipProvider?.Invoke() ?? "", () => TooltipWidth);
        MouseEntered += () => { _hover = true; if (_newMark != null) _newMark.Visible = false; MarkSeen?.Invoke(); QueueRedraw(); };
        MouseExited += () => { _hover = false; QueueRedraw(); };
    }

    public override void _Draw()
    {
        if (!_emptySlotChecked)
        {
            _emptySlotChecked = true;
            _emptySlotTex = UiAssets.Ui("buttons/FrameButton_otrong.png");
        }
        _frame.BorderColor = _hover ? UiColors.GoldBright : _selected ? UiColors.Accent : _frameColor;
        _frame.BorderWidthLeft = _frame.BorderWidthRight = _frame.BorderWidthTop = _frame.BorderWidthBottom = _rare ? 3 : (_hover || _selected) ? 2 : 1;
        DrawStyleBox(_frame, new Rect2(Vector2.Zero, Size));

        // Họa tiết hoa sen / bát quái chìm trong ô trống (đặc trưng VLKT 2.396)
        if (!_hasContent)
        {
            var inner = new Rect2(2, 2, Size.X - 4, Size.Y - 4);
            if (_emptySlotTex != null)
            {
                DrawTextureRect(_emptySlotTex, inner, false, new Color(0.55f, 0.85f, 0.82f, 0.32f));
            }
            else
            {
                var c = Size / 2f;
                float r = Mathf.Min(Size.X, Size.Y) * 0.34f;
                var col = new Color(UiColors.Jade, 0.14f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.Pi / 4f;
                    DrawLine(c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, col, 1.2f, true);
                }
                DrawArc(c, r * 0.42f, 0, Mathf.Tau, 16, col, 1.2f, true);
            }
        }
        // Viền sáng nội nhẹ trên cạnh trên để tạo khối ngọc
        DrawLine(new Vector2(2, 2), new Vector2(Size.X - 2, 2), new Color(1, 1, 1, 0.08f), 1f);

        // Quét hồi chiêu vẽ ở lớp con CooldownSweep (nằm trên icon), không vẽ ở đây vì icon con sẽ che mất.
    }

    private Color _frameColor = UiColors.JadeDark;

    /// <summary>Đánh dấu ô đang được chọn (viền vàng kim).</summary>
    public void SetSelected(bool selected) { _selected = selected; QueueRedraw(); }

    /// <summary>Đặt nội dung ô. Truyền null/empty để làm trống.</summary>
    public void SetContent(Texture2D? icon, string glyph, Color frame, int count = 0, int plus = 0, bool dimmed = false)
    {
        _hasContent = icon != null || !string.IsNullOrEmpty(glyph);
        _icon.Texture = icon;
        _glyph.Text = icon == null ? glyph : "";
        _glyph.AddThemeColorOverride("font_color", frame);
        _frameColor = frame;
        _count.Text = count > 1 ? count.ToString() : "";
        _plus.Text = plus > 0 ? $"+{plus}" : "";
        _icon.Modulate = dimmed ? new Color(1, 1, 1, 0.4f) : Colors.White;
        QueueRedraw();
    }

    public void SetEmpty(Color? frame = null)
    {
        SetContent(null, "", frame ?? UiColors.JadeDark);
    }

    public void SetHotkey(string key) => _hotkey.Text = key;

    public void SetLocked(bool locked) { _lock.Visible = locked; _dim.Visible = locked; }

    public void SetDim(bool dim) => _dim.Visible = dim;

    /// <summary>Hồi chiêu: remaining/total giây. total ≤ 0 hoặc remaining ≤ 0 thì tắt.</summary>
    public void SetCooldown(double remaining, double total) => _sweep.Set(remaining, total, _cdText);

    public override void _GuiInput(InputEvent e)
    {
        if (TouchMode.Active)
        {
            // Chỉ tính là chạm khi nhả ra gần chỗ nhấn; kéo xa là đang vuốt danh sách.
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } t) return;
            if (t.Pressed) _touchPress = t.GlobalPosition;
            else if (_touchPress is { } from && from.DistanceTo(t.GlobalPosition) < 14f) { _touchPress = null; TouchItemPanel.Tap(this); }
            return;
        }
        if (e is InputEventMouseButton { Pressed: true } mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.ShiftPressed && ShiftLeftClicked != null) ShiftLeftClicked();
                else LeftClicked?.Invoke();
            }
            else if (mb.ButtonIndex == MouseButton.Right) RightClicked?.Invoke();
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (DragData == null || TouchMode.Active) return default;
        var preview = new TextureRect { Texture = DragData.Icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(44, 44), Modulate = new Color(1, 1, 1, 0.85f) };
        SetDragPreview(preview);
        _dragWrapper = new DragWrapper { Data = DragData };
        return _dragWrapper;
    }

    private DragWrapper? _dragWrapper;

    public override bool _CanDropData(Vector2 atPosition, Variant data)
        => data.AsGodotObject() is DragWrapper w && CanDrop != null && CanDrop(w.Data);

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (data.AsGodotObject() is DragWrapper w) Dropped?.Invoke(w.Data);
    }

    public override void _Notification(int what)
    {
        // Thả ra ngoài mọi ô hợp lệ: báo cho chủ ô (dùng để vứt đồ)
        if (what == NotificationDragEnd && _dragWrapper != null)
        {
            var vp = GetViewport();
            bool ok = vp.GuiIsDragSuccessful();
            if (!ok && DragData != null) DraggedOutside?.Invoke(GetGlobalMousePosition());
            _dragWrapper = null;
        }
    }

    private partial class DragWrapper : RefCounted
    {
        public SlotDragData Data { get; init; } = null!;
    }

    /// <summary>
    /// Quét hồi chiêu kiểu Warcraft III: phần còn hồi phủ tối, vùng sáng lan theo chiều kim đồng hồ từ 12 giờ,
    /// có vạch sáng ở mép quét; tự đếm lùi mượt giữa các nhịp cập nhật HUD; hồi xong thì ô lóe sáng một nhịp.
    /// </summary>
    private partial class CooldownSweep : Control
    {
        private double _remaining, _total, _flash;
        private Label? _text;

        public CooldownSweep() { MouseFilter = MouseFilterEnum.Ignore; }

        public void Set(double remaining, double total, Label text)
        {
            _text = text;
            bool wasCooling = _remaining > 0.05;
            if (remaining > 0.05 && total > 0)
            {
                // Giữ giá trị đếm lùi cục bộ nếu host chỉ lệch chút, tránh giật ngược
                if (Math.Abs(remaining - _remaining) > 0.15 || total != _total) _remaining = remaining;
                _total = total;
            }
            else
            {
                if (wasCooling) _flash = 0.35;
                _remaining = 0;
            }
            UpdateText();
            QueueRedraw();
        }

        private void UpdateText()
        {
            if (_text == null) return;
            _text.Text = _remaining > 0.05 ? (_remaining >= 10 ? $"{Math.Ceiling(_remaining):F0}" : $"{_remaining:F1}") : "";
        }

        public override void _Process(double delta)
        {
            if (_remaining > 0)
            {
                _remaining = Math.Max(0, _remaining - delta);
                if (_remaining <= 0.05) { _remaining = 0; _flash = 0.35; }
                UpdateText();
                QueueRedraw();
            }
            else if (_flash > 0) { _flash -= delta; QueueRedraw(); }
        }

        public override void _Draw()
        {
            var rect = new Rect2(2, 2, Size.X - 4, Size.Y - 4);
            if (_remaining > 0.05 && _total > 0)
            {
                float f = (float)Math.Clamp(_remaining / _total, 0, 1);
                var c = rect.GetCenter();
                float top = -Mathf.Pi / 2f, end = top + Mathf.Tau;
                float start = top + (1 - f) * Mathf.Tau;
                var angles = new System.Collections.Generic.List<float>();
                const int steps = 32;
                for (int i = 0; i <= steps; i++) angles.Add(start + (end - start) * i / steps);
                // Thêm 4 góc ô để vùng tối phủ kín góc vuông
                foreach (var corner in new[] { rect.Position, rect.Position + new Vector2(rect.Size.X, 0), rect.End, rect.Position + new Vector2(0, rect.Size.Y) })
                {
                    float a = (corner - c).Angle();
                    while (a < start) a += Mathf.Tau;
                    if (a < end) angles.Add(a);
                }
                angles.Sort();
                var pts = new System.Collections.Generic.List<Vector2> { c };
                foreach (float a in angles) pts.Add(Edge(c, rect, a));
                DrawColoredPolygon(pts.ToArray(), new Color(0, 0, 0, 0.62f));
                // Vạch sáng ở mép quét
                DrawLine(c, Edge(c, rect, start), new Color(1f, 0.92f, 0.6f, 0.85f), 1.5f, true);
            }
            if (_flash > 0)
            {
                float a = (float)(_flash / 0.35);
                DrawRect(rect, new Color(1f, 0.95f, 0.7f, 0.45f * a));
                DrawRect(rect, new Color(1f, 0.9f, 0.5f, a), false, 2f);
            }
        }

        /// <summary>Giao điểm tia từ tâm theo góc a với cạnh hình chữ nhật.</summary>
        private static Vector2 Edge(Vector2 c, Rect2 r, float a)
        {
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float hx = r.Size.X / 2f, hy = r.Size.Y / 2f;
            float tx = Mathf.Abs(d.X) < 1e-5f ? float.MaxValue : hx / Mathf.Abs(d.X);
            float ty = Mathf.Abs(d.Y) < 1e-5f ? float.MaxValue : hy / Mathf.Abs(d.Y);
            return c + d * Mathf.Min(tx, ty);
        }
    }
}
