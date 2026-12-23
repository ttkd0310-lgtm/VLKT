using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Vẽ icon ngũ hành bằng hình khối nên sắc nét ở mọi cỡ: đĩa tối, viền màu của hệ và một biểu tượng riêng.
/// Hệ phân biệt được bằng cả hình lẫn màu: Kim thỏi vàng, Mộc chiếc lá, Thủy giọt nước, Hỏa ngọn lửa, Thổ ngọn núi,
/// Âm trăng khuyết, Quang ngôi sao. Vô hệ không có icon. Tông màu theo tiền tố tên quái của map gốc (DMU).
/// </summary>
public static class ElementIconPainter
{
    private static readonly Color Disc = new(0.06f, 0.06f, 0.08f, 0.94f);

    // Toạ độ biểu tượng tính theo bán kính icon, gốc ở tâm, y hướng xuống.
    private static readonly Vector2[] Ingot = { new(-0.38f, -0.32f), new(0.38f, -0.32f), new(0.64f, 0.34f), new(-0.64f, 0.34f) };
    private static readonly Vector2[] Leaf =
        { new(0.5f, -0.58f), new(0.5f, -0.05f), new(0.28f, 0.36f), new(-0.1f, 0.5f), new(-0.42f, 0.42f), new(-0.5f, 0.1f), new(-0.36f, -0.28f), new(0.05f, -0.5f) };
    private static readonly Vector2[] Drop =
        { new(0, -0.68f), new(0.26f, -0.22f), new(0.44f, 0.12f), new(0.4f, 0.4f), new(0.2f, 0.58f), new(-0.2f, 0.58f), new(-0.4f, 0.4f), new(-0.44f, 0.12f), new(-0.26f, -0.22f) };
    private static readonly Vector2[] Flame =
        { new(0.06f, -0.72f), new(0.2f, -0.3f), new(0.36f, -0.42f), new(0.52f, 0.12f), new(0.36f, 0.5f), new(0, 0.64f), new(-0.36f, 0.5f), new(-0.52f, 0.12f), new(-0.34f, -0.22f), new(-0.16f, -0.08f) };
    private static readonly Vector2[] Mountain = { new(-0.68f, 0.42f), new(-0.2f, -0.5f), new(0.08f, -0.04f), new(0.28f, -0.28f), new(0.68f, 0.42f) };
    private static readonly Vector2[] Star =
        { new(0, -0.68f), new(0.17f, -0.17f), new(0.68f, 0), new(0.17f, 0.17f), new(0, 0.68f), new(-0.17f, 0.17f), new(-0.68f, 0), new(-0.17f, -0.17f) };

    public static Color ColorOf(ElementType element) => element switch
    {
        ElementType.Kim => new Color("ffe93b"),
        ElementType.Moc => new Color("6fe83a"),
        ElementType.Thuy => new Color("4cb8ff"),
        ElementType.Hoa => new Color("ff4a2e"),
        ElementType.Tho => new Color("d08a3e"),
        ElementType.AmHe => new Color("b48cf5"),
        ElementType.QuangHe => new Color("fff6d6"),
        _ => Colors.White,
    };

    public static void Draw(CanvasItem canvas, Vector2 center, float radius, ElementType element, float alpha = 1f)
    {
        if (element == ElementType.VoHe) return;
        var color = new Color(ColorOf(element), alpha);
        var disc = new Color(Disc, Disc.A * alpha);
        canvas.DrawCircle(center, radius + 1f, new Color(0, 0, 0, 0.85f * alpha), antialiased: true);
        canvas.DrawCircle(center, radius, color, antialiased: true);
        canvas.DrawCircle(center, radius * 0.84f, disc, antialiased: true);
        switch (element)
        {
            case ElementType.Kim: Shape(canvas, Ingot, center, radius, color); break;
            case ElementType.Moc:
                Shape(canvas, Leaf, center, radius, color);
                canvas.DrawLine(center + new Vector2(-0.56f, 0.56f) * radius, center + new Vector2(0.24f, -0.28f) * radius, disc, radius * 0.14f, true);
                break;
            case ElementType.Thuy: Shape(canvas, Drop, center, radius, color); break;
            case ElementType.Hoa: Shape(canvas, Flame, center, radius, color); break;
            case ElementType.Tho: Shape(canvas, Mountain, center, radius, color); break;
            case ElementType.QuangHe: Shape(canvas, Star, center, radius, color); break;
            case ElementType.AmHe:
                canvas.DrawCircle(center, radius * 0.6f, color, antialiased: true);
                canvas.DrawCircle(center + new Vector2(0.28f, -0.14f) * radius, radius * 0.5f, new Color(Disc, alpha), antialiased: true);
                break;
        }
    }

    private static void Shape(CanvasItem canvas, Vector2[] unit, Vector2 center, float radius, Color color)
    {
        var points = new Vector2[unit.Length];
        for (int i = 0; i < unit.Length; i++) points[i] = center + unit[i] * radius;
        canvas.DrawColoredPolygon(points, color);
    }
}
