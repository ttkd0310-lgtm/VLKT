using Godot;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>Hộp thoại ngắn do host mở (cao nhân, người lạ trên đường): một đoạn lời và vài lựa chọn.</summary>
public partial class ChoiceWindow : GameWindow
{
    private readonly MainController _main;
    private readonly VBoxContainer _list = new();

    public ChoiceWindow(MainController main)
    {
        _main = main;
        WindowId = "choice"; WindowTitle = "Hội thoại";
        HelpText = "Chọn một câu trả lời, hoặc đóng cửa sổ để rời đi.";
        SetContentSize(new Vector2(440, 220));
    }

    protected override void Build()
    {
        _list.AddThemeConstantOverride("separation", 8);
        Body.AddChild(_list);
    }

    public void SetDialog(ChoiceDialog dialog)
    {
        WindowTitle = dialog.Title;
        foreach (var c in _list.GetChildren()) { _list.RemoveChild(c); c.QueueFree(); }
        var text = ScreenKit.Dim(dialog.Text, VlktTheme.FontBody);
        text.AddThemeColorOverride("font_color", UiColors.Text);
        text.CustomMinimumSize = new Vector2(410, 0);
        _list.AddChild(text);
        foreach (var o in dialog.Options)
        {
            var b = ScreenKit.Small(o.Label, () => { Manager?.Close(WindowId); _main.Net.DoUiAction(o.Kind, o.A, o.B, o.N); });
            b.FocusMode = FocusModeEnum.None;
            _list.AddChild(b);
        }
    }
}
