using Godot;

namespace VLKT.UI;

/// <summary>
/// Khung cửa sổ chuẩn: thanh tiêu đề dùng art gốc (có sẵn nút ? và X), kéo được, nhớ vị trí,
/// ESC đóng, hiệu ứng mở nhẹ. Lớp con chỉ việc dựng nội dung vào <see cref="Body"/> và override <see cref="Refresh"/>.
/// </summary>
public abstract partial class GameWindow : Control
{
    public enum WindowStyle { Jade, Parchment }

    private const int HeaderH = 34;
    public string WindowId { get; init; } = "";
    public WindowStyle ChromeStyle { get; set; } = WindowStyle.Jade;
    private string _windowTitle = "";
    /// <summary>Tiêu đề; đổi sau khi cửa sổ đã dựng (ví dụ tên NPC) sẽ cập nhật ngay.</summary>
    public string WindowTitle { get => _windowTitle; set { _windowTitle = value; if (_title != null) _title.Text = value; } }
    public string HelpText { get; set; } = "";
    public string HotkeyHint { get; set; } = "";
    public MarginContainer Body { get; private set; } = null!;

    private Label _title = null!;
    private bool _dragging;
    private Vector2 _dragOffset;
    private Vector2 _contentMin = new(420, 320);

    public static bool AnimateOpen { get; set; } = true;
    public WindowManager? Manager { get; set; }

    /// <summary>Chiều cao nội dung trên điện thoại: phần cuộn được tự thu lại, phần không cuộn được thì cửa sổ co theo màn hình.</summary>
    private const float TouchContentHeight = TouchMode.HudHeight - HeaderH - 12;

    protected void SetContentSize(Vector2 size)
    {
        if (TouchMode.Active) size.Y = Mathf.Min(size.Y, TouchContentHeight);
        _contentMin = size;
        CustomMinimumSize = new Vector2(size.X, size.Y + HeaderH);
        Size = CustomMinimumSize;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(_contentMin.X, _contentMin.Y + HeaderH);
        Size = CustomMinimumSize;
        PivotOffset = Size / 2;

        var bodyPanel = new Panel { Position = new Vector2(0, HeaderH - 2), MouseFilter = MouseFilterEnum.Pass };
        bodyPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bodyPanel.OffsetTop = HeaderH - 2;
        bool isParchment = ChromeStyle == WindowStyle.Parchment;
        var bodyStyle = isParchment
            ? VlktTheme.Flat(UiColors.Parchment, UiColors.WoodBorder, 4, 3, 0, 0)
            : VlktTheme.Flat(UiColors.PanelBody, UiColors.Jade, 4, 2, 0, 0);
        bodyStyle.BorderWidthTop = 0;
        bodyStyle.ShadowColor = new Color(0, 0, 0, 0.45f);
        bodyStyle.ShadowSize = 8;
        bodyPanel.AddThemeStyleboxOverride("panel", bodyStyle);
        AddChild(bodyPanel);

        var header = new Panel { CustomMinimumSize = new Vector2(0, HeaderH), MouseFilter = MouseFilterEnum.Stop };
        header.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        header.OffsetBottom = HeaderH;
        StyleBox? headerStyle = isParchment
            ? VlktTheme.Flat(UiColors.WoodHeader, UiColors.WoodBorder, 4, 2, 0, 0)
            : (StyleBox?)UiAssets.NinePatch("ui/chrome/window-header.png", 36, 8, 60, 8)
              ?? VlktTheme.Flat(UiColors.JadeDark, UiColors.Jade, 4, 2, 0, 0);
        header.AddThemeStyleboxOverride("panel", headerStyle);
        header.GuiInput += OnHeaderInput;
        AddChild(header);

        _title = new Label
        {
            Text = WindowTitle,
            MouseFilter = MouseFilterEnum.Ignore,
            ThemeTypeVariation = "OutlinedLabel",
            HorizontalAlignment = isParchment ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        _title.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _title.OffsetLeft = isParchment ? 24 : 38;
        _title.OffsetRight = isParchment ? -24 : -64;
        _title.AddThemeFontSizeOverride("font_size", VlktTheme.FontBody + 2);
        _title.AddThemeColorOverride("font_color", isParchment ? UiColors.GoldBright : Colors.White);
        header.AddChild(_title);

        // Nút ? và X nằm đè lên hai nút đã vẽ sẵn trong art (cách mép phải 55px và 34px)
        header.AddChild(MakeHit(new Vector2(-55, 6), "Hướng dẫn", () => ToggleHelp(), isParchment ? "?" : ""));
        header.AddChild(MakeHit(new Vector2(-34, 6), $"Đóng (ESC){(string.IsNullOrEmpty(HotkeyHint) ? "" : $" • phím {HotkeyHint}")}", () => Manager?.Close(WindowId), isParchment ? "✕" : ""));

        Body = new MarginContainer { MouseFilter = MouseFilterEnum.Pass };
        Body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Body.OffsetTop = HeaderH + 4; Body.OffsetLeft = 10; Body.OffsetRight = -10; Body.OffsetBottom = -10;
        AddChild(Body);

        Build();
        // Khung cố định (SetContentSize) nhỏ hơn nội dung thật thì nội dung tràn ra ngoài và đè lên cửa sổ khác:
        // nới khung theo kích thước tối thiểu của nội dung, cả khi nội dung đổi sau này.
        Body.MinimumSizeChanged += FitToContent;
        FitToContent();
    }

    private const float BodyPadX = 20, BodyPadY = HeaderH + 4 + 10;

    private void FitToContent()
    {
        if (Body == null || !IsInstanceValid(Body)) return;
        var need = Body.GetCombinedMinimumSize() + new Vector2(BodyPadX, BodyPadY);
        // Điện thoại: tính lại từ khung gốc để cửa sổ thu về khi nhãn xuống dòng đã có đúng bề rộng (lúc mới dựng nhãn báo rất cao).
        var cur = TouchMode.Active ? new Vector2(_contentMin.X, _contentMin.Y + HeaderH) : CustomMinimumSize;
        var grow = new Vector2(Mathf.Max(cur.X, Mathf.Ceil(need.X)), Mathf.Max(cur.Y, Mathf.Ceil(need.Y)));
        if (grow == CustomMinimumSize) return;
        CustomMinimumSize = grow;
        Size = TouchMode.Active ? grow : new Vector2(Mathf.Max(Size.X, grow.X), Mathf.Max(Size.Y, grow.Y));
        PivotOffset = Size / 2;
        Manager?.FitTouch(this);
    }

    private Button MakeHit(Vector2 offsetFromRight, string tip, System.Action onClick, string glyph = "")
    {
        var b = new Button { Text = glyph, Flat = true, CustomMinimumSize = new Vector2(22, 22), Size = new Vector2(22, 22), FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", VlktTheme.FontTiny);
        b.AddThemeColorOverride("font_color", UiColors.GoldBright);
        b.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        b.AddThemeStyleboxOverride("hover", VlktTheme.Flat(new Color(1, 1, 1, 0.15f), UiColors.Accent, 3, 1, 0, 0));
        b.AddThemeStyleboxOverride("pressed", VlktTheme.Flat(new Color(0, 0, 0, 0.25f), UiColors.Accent, 3, 1, 0, 0));
        b.SetAnchorsPreset(LayoutPreset.TopRight);
        b.OffsetLeft = offsetFromRight.X; b.OffsetRight = offsetFromRight.X + 22;
        b.OffsetTop = offsetFromRight.Y; b.OffsetBottom = offsetFromRight.Y + 22;
        TooltipService.Attach(b, tip);
        b.Pressed += () => onClick();
        return b;
    }

    private void ToggleHelp()
    {
        ToastService.Show(string.IsNullOrEmpty(HelpText) ? $"{WindowTitle}: chưa có hướng dẫn." : HelpText, ToastKind.Info, 6);
    }

    private void OnHeaderInput(InputEvent e)
    {
        if (TouchMode.Active) return;   // điện thoại: cửa sổ luôn ở vị trí cố định
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            _dragging = mb.Pressed;
            _dragOffset = GetGlobalMousePosition() - GlobalPosition;
            if (mb.Pressed) Manager?.BringToFront(this);
        }
        else if (e is InputEventMouseMotion && _dragging)
        {
            Position = ClampToScreen(GetGlobalMousePosition() - _dragOffset);
            Manager?.RememberPosition(WindowId, Position);
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true }) Manager?.BringToFront(this);
    }

    public Vector2 ClampToScreen(Vector2 p)
    {
        var vp = GetViewportRect().Size;
        return new Vector2(Mathf.Clamp(p.X, -Size.X + 80, vp.X - 80), Mathf.Clamp(p.Y, 0, vp.Y - HeaderH));
    }

    public void PlayOpenAnimation()
    {
        if (!AnimateOpen || TouchMode.Active) return;
        PivotOffset = Size / 2;
        Scale = new Vector2(0.95f, 0.95f);
        Modulate = new Color(1, 1, 1, 0);
        var tw = CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(this, "scale", Vector2.One, 0.12);
        tw.TweenProperty(this, "modulate:a", 1.0f, 0.12);
    }

    /// <summary>Dựng nội dung một lần (gọi trong _Ready).</summary>
    protected abstract void Build();

    /// <summary>Cập nhật tại chỗ khi dữ liệu đổi: chỉ đổi giá trị, không dựng lại cả cây.</summary>
    public virtual void Refresh() { }

    /// <summary>Mỗi lần cửa sổ được mở.</summary>
    public virtual void OnOpened() => Refresh();
}
