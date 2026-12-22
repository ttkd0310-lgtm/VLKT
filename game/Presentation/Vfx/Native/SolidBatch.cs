using System;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Lô vật có khối, được đèn chiếu sáng (kiếm, gai đá, dây leo, lá, mắt xích): một MultiMesh, một lần vẽ.
/// Không trạng thái như <see cref="SparkBatch"/>: mỗi khung hiệu ứng tính lại mọi vật rồi <see cref="Emit"/>.
/// </summary>
public sealed class SolidBatch
{
    private const int Stride = 16; // 12 số transform + 4 số riêng
    private readonly MultiMesh _multi;
    private readonly float[] _buffer;
    private readonly int _capacity;
    private int _count;

    public MultiMeshInstance3D Node { get; }
    public ShaderMaterial Material { get; }

    public SolidBatch(int capacity, Mesh mesh, ShaderMaterial material, string name, bool shadows)
    {
        _capacity = Math.Max(1, capacity);
        _buffer = new float[_capacity * Stride];
        _multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = mesh, InstanceCount = _capacity, VisibleInstanceCount = 0,
        };
        Material = material;
        Node = new MultiMeshInstance3D
        {
            Name = name, Multimesh = _multi, MaterialOverride = material, ExtraCullMargin = 4f,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public void Clear() => _count = 0;

    /// <summary>Thêm một vật. custom: r = seed, g = độ phát sáng, b = phần đã mọc (0..1), a = biên độ đung đưa (mét ở ngọn).</summary>
    public void Emit(in Transform3D x, Color custom)
    {
        if (_count >= _capacity || x.Basis.X.LengthSquared() < 1e-8f) return;
        int o = _count++ * Stride;
        var b = x.Basis; var p = x.Origin;
        _buffer[o] = b.X.X; _buffer[o + 1] = b.Y.X; _buffer[o + 2] = b.Z.X; _buffer[o + 3] = p.X;
        _buffer[o + 4] = b.X.Y; _buffer[o + 5] = b.Y.Y; _buffer[o + 6] = b.Z.Y; _buffer[o + 7] = p.Y;
        _buffer[o + 8] = b.X.Z; _buffer[o + 9] = b.Y.Z; _buffer[o + 10] = b.Z.Z; _buffer[o + 11] = p.Z;
        _buffer[o + 12] = custom.R; _buffer[o + 13] = custom.G; _buffer[o + 14] = custom.B; _buffer[o + 15] = custom.A;
    }

    public void Flush()
    {
        Node.Visible = _count > 0;
        _multi.VisibleInstanceCount = _count;
        if (_count > 0) _multi.Buffer = _buffer;
    }
}
