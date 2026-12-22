using System;

namespace VLKT.Core;

/// <summary>
/// Mảnh độ cao vuông quanh tâm một hiệu ứng: lấy mẫu mặt đất một lần thành lưới rồi nội suy song tuyến, để hàng trăm vật
/// trang trí bám địa hình mỗi khung mà không hỏi lại địa hình. Toạ độ và độ cao đều tính so với tâm hiệu ứng (mét).
/// </summary>
public sealed class HeightPatch
{
    /// <summary>Chênh cao tối đa so với tâm: mép vực hay mặt cầu không kéo hiệu ứng thành vách.</summary>
    public const float MaxOffset = 1.5f;

    private readonly float[] _h;
    private readonly int _n;
    private readonly float _extent;

    /// <param name="cells">Số ô mỗi cạnh.</param>
    /// <param name="extent">Nửa cạnh của mảnh (mét).</param>
    /// <param name="sample">Độ cao tại (x, z) so với tâm.</param>
    public HeightPatch(int cells, float extent, Func<float, float, float> sample)
    {
        if (cells < 1) throw new ArgumentOutOfRangeException(nameof(cells), "Cần ít nhất một ô.");
        if (extent <= 0) throw new ArgumentOutOfRangeException(nameof(extent), "Nửa cạnh phải dương.");
        _n = cells + 1;
        _extent = extent;
        _h = new float[_n * _n];
        for (int j = 0; j < _n; j++)
            for (int i = 0; i < _n; i++)
                _h[j * _n + i] = Math.Clamp(sample(-extent + 2 * extent * i / cells, -extent + 2 * extent * j / cells), -MaxOffset, MaxOffset);
    }

    /// <summary>Độ cao nội suy tại (x, z); ngoài mảnh thì lấy ở mép gần nhất.</summary>
    public float At(float x, float z)
    {
        float fx = Math.Clamp((x + _extent) / (2 * _extent), 0f, 1f) * (_n - 1);
        float fz = Math.Clamp((z + _extent) / (2 * _extent), 0f, 1f) * (_n - 1);
        int i = Math.Min((int)fx, _n - 2), j = Math.Min((int)fz, _n - 2);
        float tx = fx - i, tz = fz - j;
        float a = _h[j * _n + i] * (1 - tx) + _h[j * _n + i + 1] * tx;
        float b = _h[(j + 1) * _n + i] * (1 - tx) + _h[(j + 1) * _n + i + 1] * tx;
        return a * (1 - tz) + b * tz;
    }
}
