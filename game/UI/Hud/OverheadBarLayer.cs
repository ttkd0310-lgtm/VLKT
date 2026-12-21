using System.Collections.Generic;
using Godot;
using VLKT.Presentation;

namespace VLKT.UI;

/// <summary>
/// Lớp 2D toàn màn hình (nằm dưới mọi khung HUD) vẽ thanh máu và tên trên đầu tất cả actor/NPC.
/// Mỗi khung hình: chạy chuyển động từng thanh, chiếu điểm neo 3D ra màn hình rồi vẽ bằng <see cref="HealthBarPainter"/>;
/// tên (<see cref="OverheadName"/>) vẽ ngay trên điểm neo, cỡ chữ theo pixel giao diện nên không co khi zoom xa.
/// </summary>
public partial class OverheadBarLayer : Control
{
    /// <summary>Số tên tối đa vẽ mỗi khung (ưu tiên tên được chọn, boss, rồi gần camera) để bãi quái đông không thành mảng chữ.</summary>
    private const int MaxNames = 80;
    /// <summary>Tên chồng lên tên ưu tiên hơn thì mờ đi còn tỉ lệ này.</summary>
    private const float OverlapAlpha = 0.35f;
    private static readonly Color OutlineColor = new(0, 0, 0, 0.92f);

    private double _time;
    private readonly List<(OverheadName name, Vector2 anchor, float depth)> _names = new();
    private readonly List<Rect2> _placed = new();

    public override void _Ready()
    {
        Name = "OverheadBars";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var bar in OverheadHpBar.Active) bar.Motion.Tick(delta);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null) return;
        var screen = GetViewportRect().Size;
        foreach (var bar in OverheadHpBar.Active)
        {
            if (!bar.IsVisibleInTree()) continue;
            var world = bar.GlobalPosition;
            if (cam.IsPositionBehind(world)) continue;
            Vector2 p = cam.UnprojectPosition(world);
            var size = bar.PixelSize;
            if (p.X < -size.X || p.Y < -size.Y || p.X > screen.X + size.X || p.Y > screen.Y + size.Y) continue;
            // Treo thanh ngay dưới điểm neo để chừa chỗ cho tên (nameplate 3D nằm phía trên)
            var r = new Rect2(new Vector2(p.X - size.X / 2, p.Y).Round(), size);
            // Bóng đổ mờ dưới thanh để tách khỏi nền cỏ/khói
            DrawRect(r.Grow(2), new Color(0, 0, 0, 0.28f));
            var look = new BarLook(bar.Fill, bar.IsBoss ? 4 : bar.IsElite ? 2 : 0,
                bar.IsBoss ? HealthBarPainter.BossFrame : bar.IsElite ? HealthBarPainter.EliteFrame : null);
            HealthBarPainter.Draw(this, r, bar.Motion, look, _time);
        }
        DrawNames(cam, screen);
    }

    private void DrawNames(Camera3D cam, Vector2 screen)
    {
        _names.Clear();
        Vector3 camPos = cam.GlobalPosition;
        foreach (var n in OverheadName.Active)
        {
            if (n.Text.Length == 0 || !n.IsVisibleInTree()) continue;
            var world = n.GlobalPosition;
            if (cam.IsPositionBehind(world)) continue;
            Vector2 p = cam.UnprojectPosition(world);
            if (p.X < -200 || p.Y < -40 || p.X > screen.X + 200 || p.Y > screen.Y + 40) continue;
            _names.Add((n, p, camPos.DistanceSquaredTo(world)));
        }
        // Ưu tiên: đang chọn/rê chuột → boss → Tinh Anh → gần camera
        _names.Sort((a, b) =>
        {
            int c = b.name.Highlighted.CompareTo(a.name.Highlighted);
            if (c != 0) return c;
            c = b.name.IsBoss.CompareTo(a.name.IsBoss);
            if (c != 0) return c;
            c = b.name.IsElite.CompareTo(a.name.IsElite);
            return c != 0 ? c : a.depth.CompareTo(b.depth);
        });

        var font = GetThemeDefaultFont();
        _placed.Clear();
        int count = Mathf.Min(_names.Count, MaxNames);
        // Đặt chỗ theo thứ tự ưu tiên, nhưng vẽ ngược lại để tên ưu tiên nằm trên cùng
        var rects = new Rect2[count];
        var dimmed = new bool[count];
        for (int i = 0; i < count; i++)
        {
            var (n, p, _) = _names[i];
            int fs = n.FontSize;
            Vector2 sz = font.GetStringSize(n.Text, HorizontalAlignment.Left, -1, fs);
            // Chân chữ cách điểm neo 3 px để chừa thanh máu treo ngay bên dưới
            var r = new Rect2(new Vector2(p.X - sz.X / 2, p.Y - 3 - sz.Y).Round(), sz);
            bool overlap = false;
            foreach (var q in _placed) if (q.Intersects(r)) { overlap = true; break; }
            if (!overlap) _placed.Add(r);
            rects[i] = r;
            dimmed[i] = overlap;
        }
        for (int i = count - 1; i >= 0; i--)
        {
            var n = _names[i].name;
            int fs = n.FontSize;
            float alpha = dimmed[i] ? OverlapAlpha : 1f;
            var pos = new Vector2(rects[i].Position.X, rects[i].End.Y - font.GetDescent(fs));
            int outline = n.IsBoss || n.IsElite ? 6 : 5;
            DrawStringOutline(font, pos, n.Text, HorizontalAlignment.Left, -1, fs, outline, new Color(OutlineColor, OutlineColor.A * alpha));
            DrawString(font, pos, n.Text, HorizontalAlignment.Left, -1, fs, new Color(n.Color, n.Color.A * alpha));
        }
    }
}
