using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>Cách trang trí một thanh: màu phần đầy, vạch chia, khung viền màu (boss) và nhịp đập khi máu thấp.</summary>
public readonly record struct BarLook(Color Fill, int Ticks = 0, Color? Frame = null, bool LowPulse = false);

/// <summary>
/// Vẽ thanh máu/năng lượng dùng chung cho HUD và thanh trên đầu (vẽ 2D nên màu không bị tonemap/glow 3D làm lệch).
/// Phong cách "chất liệu" thay vì bóng nhựa: dải chuyển màu dọc mềm (trên sáng hơn ~14%, dưới tối hơn ~30%),
/// 1px sáng mờ ở mép trên, viền trong tối, mép đầu thanh tỏa sáng mềm vài px.
/// Màu vệt sát thương / bóng hồi suy ra từ chính màu phần đầy (pha về trắng ấm) để luôn hài hòa với từng loại thanh.
/// </summary>
public static class HealthBarPainter
{
    private static readonly Color BgTop = new(0.07f, 0.07f, 0.08f, 0.92f);
    private static readonly Color BgBottom = new(0.02f, 0.02f, 0.03f, 0.92f);
    private static readonly Color WarmWhite = new(1.0f, 0.95f, 0.86f);

    // Bảng màu chuẩn (độ bão hòa vừa phải, không neon)
    public static readonly Color EnemyRed = new(0.70f, 0.13f, 0.10f);
    public static readonly Color BossRed = new(0.66f, 0.09f, 0.09f);
    public static readonly Color BossFrame = new(0.80f, 0.62f, 0.28f);
    /// <summary>Khung thanh máu quái Tinh Anh (xanh lam như tên Tinh Anh của map gốc).</summary>
    public static readonly Color EliteFrame = new(0.26f, 0.58f, 0.98f);
    public static readonly Color FriendGreen = new(0.27f, 0.62f, 0.22f);
    public static readonly Color PlayerHp = new(0.74f, 0.12f, 0.10f);
    public static readonly Color PlayerMp = new(0.14f, 0.36f, 0.78f);

    private static readonly Color ChipAmber = new(1.0f, 0.76f, 0.36f);
    private static readonly Color ChipCool = new(0.80f, 0.90f, 1.0f);

    /// <summary>
    /// Màu vệt sát thương: thanh tông ấm (máu đỏ/xanh lục) pha về hổ phách — kiểu vệt vàng cam của các game
    /// hành động — thay vì pha trắng (ra màu hồng nhạt, trông rẻ); thanh tông lạnh (nội lực) pha về trắng xanh.
    /// </summary>
    public static Color ChipColor(Color fill) =>
        (fill.B > fill.R ? fill.Lerp(ChipCool, 0.6f) : fill.Lerp(ChipAmber, 0.68f)) with { A = 0.92f };
    /// <summary>Bóng hồi: cùng tông với phần đầy nhưng sáng hơn rõ — đọc ra ngay là "máu sắp lên tới đây".</summary>
    public static Color HealColor(Color fill) => fill.Lerp(WarmWhite, 0.32f);

    public static void Draw(CanvasItem ci, Rect2 r, HealthBarMotion m, in BarLook look, double time)
    {
        Color fill = look.Fill;
        if (look.Frame is Color frame) ci.DrawRect(r.Grow(1), frame, false, 1);
        // Máu thấp (<30%): viền ngoài đập đỏ như nhịp tim — không đổi màu phần đầy (đổi màu làm thanh trông giả)
        if (look.LowPulse && m.Target < 0.3 && m.Target > 0)
        {
            float beat = 0.5f + 0.5f * Mathf.Sin((float)time * 6f);
            ci.DrawRect(r.Grow(2), new Color(0.95f, 0.12f, 0.08f, 0.25f + 0.55f * beat), false, 2);
        }
        GradientRect(ci, r, BgTop, BgBottom);

        var inner = r.Grow(-1);
        float w = inner.Size.X;
        Rect2 Span(double from, double to) =>
            new(inner.Position.X + w * (float)from, inner.Position.Y, w * (float)(to - from), inner.Size.Y);

        if (m.HasChip)
        {
            Color chip = ChipColor(fill);
            GradientRect(ci, Span(m.Fill, m.Chip), chip.Lightened(0.08f), chip.Darkened(0.18f));
        }
        if (m.HasHealGhost)
        {
            Color heal = HealColor(fill);
            GradientRect(ci, Span(m.Fill, m.HealGhost), heal.Lightened(0.08f), heal.Darkened(0.25f));
        }
        if (m.Fill > 0)
        {
            var fr = Span(0, m.Fill);
            GradientRect(ci, fr, fill.Lightened(0.14f), fill.Darkened(0.30f));
            // 1px sáng mờ mép trên (không dùng dải bóng to — đó là thứ làm thanh trông như nhựa)
            ci.DrawRect(new Rect2(fr.Position, new Vector2(fr.Size.X, 1)), new Color(1, 1, 1, 0.16f));
            // Mép đầu tỏa sáng mềm 4px để mắt bám điểm đang rút
            if (m.Fill < 0.999 && fr.Size.X > 4)
            {
                var edge = new Rect2(fr.End.X - 4, fr.Position.Y, 4, fr.Size.Y);
                HGradientRect(ci, edge, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.22f));
            }
        }
        // Lóe khi trúng đòn: làm sáng phần đầy + vệt một chút thay vì phủ khối trắng
        double flash = m.FlashAmount;
        if (flash > 0)
            ci.DrawRect(Span(0, System.Math.Max(m.Chip, m.Fill)), new Color(1, 0.97f, 0.9f, 0.28f * (float)flash));

        if (look.Ticks > 1)
        {
            var tick = new Color(0, 0, 0, 0.38f);
            for (int i = 1; i < look.Ticks; i++)
            {
                float x = Mathf.Round(inner.Position.X + w * i / look.Ticks);
                ci.DrawLine(new Vector2(x, inner.Position.Y + 1), new Vector2(x, inner.End.Y), tick, 1);
            }
        }
        // Bóng trong ở mép trên tạo cảm giác thanh "lõm" vào khung
        ci.DrawRect(new Rect2(inner.Position, new Vector2(w, 1)), new Color(0, 0, 0, 0.35f));
        ci.DrawRect(r, new Color(0, 0, 0, 0.9f), false, 1);
    }

    /// <summary>Hình chữ nhật chuyển màu dọc (trên → dưới) bằng màu đỉnh.</summary>
    public static void GradientRect(CanvasItem ci, Rect2 r, Color top, Color bottom)
    {
        if (r.Size.X < 0.5f || r.Size.Y < 0.5f) return;   // đa giác suy biến làm Godot báo lỗi tam giác hóa
        ci.DrawPolygon(
            new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) },
            new[] { top, top, bottom, bottom });
    }

    private static void HGradientRect(CanvasItem ci, Rect2 r, Color left, Color right)
    {
        if (r.Size.X < 0.5f || r.Size.Y < 0.5f) return;
        ci.DrawPolygon(
            new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) },
            new[] { left, right, right, left });
    }
}
