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
        foreach (var bar in OverheadHpBar.Active)
        {
            bar.Motion.Tick(delta);
            if (bar.ShowMana) bar.ManaMotion.Tick(delta);
            bar.TickDebuffs(delta);
        }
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
            if (bar.ShowMana)
            {
                // Nội lực: thanh xanh dương mảnh treo sát dưới thanh máu
                var mr = new Rect2(r.Position.X, r.End.Y + 1, r.Size.X, ManaHeight);
                DrawRect(mr.Grow(2), new Color(0, 0, 0, 0.28f));
                HealthBarPainter.Draw(this, mr, bar.ManaMotion, new BarLook(HealthBarPainter.PlayerMp, 0, null), _time);
            }
            if (bar.Debuffs.Count > 0) DrawDebuffs(bar, p, r.Size.X);
        }
        DrawNames(cam, screen);
    }

    private const float ManaHeight = 5f;
    private const float DebuffBarHeight = 5f;
    private const int DebuffFontSize = 11;
    private const int MaxDebuffRows = 4;
    /// <summary>
    /// Mỗi debuff một hàng phía trên tên: tên + số giây bên trên, thanh rút ngắn dần từ phải sang trái tới khi hết.
    /// Màu theo loại hiệu ứng (độc xanh lục, băng xanh nhạt, choáng vàng...), xem DebuffOverheadColors.
    /// </summary>
    private void DrawDebuffs(OverheadHpBar bar, Vector2 anchor, float width)
    {
        var font = GetThemeDefaultFont();
        float lineH = DebuffFontSize + 1;
        // Bắt đầu trên đỉnh tên (tên cao ~ cỡ chữ + 3 px đệm)
        float y = anchor.Y - 3 - (bar.IsBoss ? OverheadName.BossFontSize : OverheadName.NormalFontSize) - 6;
        width = Mathf.Max(width, 72);
        int rows = Mathf.Min(bar.Debuffs.Count, MaxDebuffRows);
        for (int i = 0; i < rows; i++)
        {
            var d = bar.Debuffs[i];
            var col = d.Color;
            var br = new Rect2(new Vector2(anchor.X - width / 2, y - DebuffBarHeight).Round(), new Vector2(width, DebuffBarHeight));
            DrawRect(br.Grow(1), new Color(0, 0, 0, 0.75f));
            DrawRect(br, new Color(0.08f, 0.08f, 0.10f, 0.85f));
            float fill = (float)d.Ratio * width;
            DrawRect(new Rect2(br.Position, new Vector2(fill, DebuffBarHeight)), col);
            // Nháy nhẹ khi còn dưới 1 giây để báo sắp hết
            if (d.Remaining < 1.0 && (int)(_time * 8) % 2 == 0)
                DrawRect(new Rect2(br.Position, new Vector2(fill, DebuffBarHeight)), new Color(1, 1, 1, 0.35f));

            string label = $"{d.Name}  {d.Remaining:0.0}s";
            Vector2 sz = font.GetStringSize(label, HorizontalAlignment.Left, -1, DebuffFontSize);
            var pos = new Vector2(anchor.X - sz.X / 2, br.Position.Y - 2 - font.GetDescent(DebuffFontSize)).Round();
            DrawStringOutline(font, pos, label, HorizontalAlignment.Left, -1, DebuffFontSize, 4, OutlineColor);
            DrawString(font, pos, label, HorizontalAlignment.Left, -1, DebuffFontSize, col.Lerp(Colors.White, 0.55f));
            y = br.Position.Y - lineH - 4;
        }
    }

    private static float IconRadius(int fontSize) => fontSize * 0.58f;

    /// <summary>Bề ngang icon ngũ hành cộng khoảng cách tới chữ (0 khi tên không có icon).</summary>
    private static float IconAdvance(OverheadName n) => n.Element == null ? 0f : Mathf.Ceil(IconRadius(n.FontSize) * 2 + 4);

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
            sz.X += IconAdvance(n);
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
            var pos = new Vector2(rects[i].Position.X + IconAdvance(n), rects[i].End.Y - font.GetDescent(fs));
            if (n.Element is { } element)
            {
                float radius = IconRadius(fs);
                ElementIconPainter.Draw(this, new Vector2(rects[i].Position.X + radius, rects[i].GetCenter().Y), radius, element, alpha);
            }
            int outline = n.IsBoss || n.IsElite ? 6 : 5;
            DrawStringOutline(font, pos, n.Text, HorizontalAlignment.Left, -1, fs, outline, new Color(OutlineColor, OutlineColor.A * alpha));
            DrawString(font, pos, n.Text, HorizontalAlignment.Left, -1, fs, new Color(n.Color, n.Color.A * alpha));
        }
    }
}
