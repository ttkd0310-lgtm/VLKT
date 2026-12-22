using System;

namespace VLKT.Core;

/// <summary>
/// Toán thuần cho hiệu ứng trận pháp đặt xuống đất (trận kỳ Minh Giáo): độ hiện theo thời gian, nhịp đợt sát thương,
/// và chỗ đặt các vật trang trí dọc mép vùng. Không phụ thuộc Godot; mọi giá trị tính lại từ thời gian nên tua/làm chậm vẫn đúng.
/// </summary>
public static class FormationTimeline
{
    /// <summary>Thời gian trận bùng lên từ lúc đặt (giây).</summary>
    public const float RiseSeconds = 0.6f;

    /// <summary>Thời gian trận tắt dần trước khi hết hạn (giây).</summary>
    public const float FadeSeconds = 0.8f;

    /// <summary>
    /// Độ hiện 0..1: bùng lên trong <see cref="RiseSeconds"/>, giữ, rồi tắt trong <see cref="FadeSeconds"/> cuối của
    /// <paramref name="duration"/>. Trận ngắn hơn tổng hai pha vẫn tắt đúng lúc hết hạn.
    /// </summary>
    public static float Envelope(float t, float duration)
    {
        if (t <= 0 || t >= duration) return 0;
        float rise = VfxEase.Smooth(t / RiseSeconds);
        float fade = VfxEase.Smooth((duration - t) / FadeSeconds);
        return Math.Min(rise, fade);
    }

    /// <summary>
    /// Đợt đang chạy ở thời điểm t với chu kỳ <paramref name="interval"/>: số thứ tự đợt (từ 0) và tuổi của đợt (giây).
    /// Đợt đầu bắt đầu ở t = 0, khớp nhịp đợt sát thương đầu tiên khi trận được đặt.
    /// </summary>
    public static (int Index, float Age) Wave(float t, float interval)
    {
        if (interval <= 0) throw new ArgumentOutOfRangeException(nameof(interval), "Chu kỳ đợt phải dương.");
        if (t < 0) return (-1, 0);
        int index = (int)MathF.Floor(t / interval);
        return (index, t - index * interval);
    }

    /// <summary>
    /// Vị trí vật thứ <paramref name="i"/> trong <paramref name="count"/> vật quanh mép vòng bán kính <paramref name="radius"/>:
    /// chia đều theo góc, lệch góc tối đa ±<paramref name="angleJitter"/> phần khoảng cách giữa hai vật và lệch bán kính
    /// tối đa ±<paramref name="radialJitter"/> mét, theo seed để mỗi trận khác nhau nhưng ổn định qua các khung.
    /// Trả về góc (radian) và bán kính.
    /// </summary>
    public static (float Angle, float Radius) Perimeter(int i, int count, float radius, uint seed, float angleJitter = 0.35f, float radialJitter = 0.25f)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count), "Số vật quanh mép phải dương.");
        var rng = new VfxStream(seed, 4000 + i);
        float step = MathF.Tau / count;
        float angle = i * step + (rng.Next() * 2 - 1) * angleJitter * step;
        float r = radius + (rng.Next() * 2 - 1) * radialJitter;
        return (angle, r);
    }
}
