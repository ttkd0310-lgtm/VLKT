using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Icon ngũ hành đặt trong bố cục HUD, tên hệ hiện khi rê chuột.</summary>
public partial class ElementIcon : Control
{
    private ElementType _element;
    private int _size;

    public ElementIcon()
    {
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public void Show(ElementType element, int size)
    {
        if (_element == element && _size == size) return;
        _element = element;
        _size = size;
        CustomMinimumSize = new Vector2(size + 4, size + 4);
        TooltipText = $"Hệ {UiTextFormatter.Element(element)}";
        QueueRedraw();
    }

    public override void _Draw() => ElementIconPainter.Draw(this, Size / 2, _size / 2f, _element);
}
