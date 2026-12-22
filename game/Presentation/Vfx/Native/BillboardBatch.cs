using System;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Lô billboard không trạng thái (cùng kiểu <see cref="SparkBatch"/>): mỗi khung hiệu ứng tính lại mọi tấm từ thời gian rồi
/// <see cref="Emit"/>; một MultiMesh quad 1×1, một lần vẽ. Shader (lửa, khói, …) tự quay tấm về phía camera và đọc
/// 4 số riêng của tấm qua INSTANCE_CUSTOM.
/// </summary>
public sealed class BillboardBatch
{
    private const int Stride = 16; // 12 số transform + 4 số riêng
    private readonly MultiMesh _multi;
    private readonly float[] _buffer;
    private readonly int _capacity;
    private int _count;

    public MultiMeshInstance3D Node { get; }
    public ShaderMaterial Material { get; }

    public BillboardBatch(int capacity, string shaderCode, string name, int renderPriority)
    {
        _capacity = Math.Max(1, capacity);
        _buffer = new float[_capacity * Stride];
        _multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = _capacity, VisibleInstanceCount = 0,
        };
        Material = new ShaderMaterial { Shader = NativeVfxShaders.Get(shaderCode), RenderPriority = renderPriority };
        Node = new MultiMeshInstance3D
        {
            Name = name, Multimesh = _multi, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = 10f, MaterialOverride = Material,
        };
    }

    public void Clear() => _count = 0;

    /// <summary>Thêm một tấm tại <paramref name="p"/> (đáy tấm với lửa, tâm tấm với khói), rộng × cao, kèm 4 số riêng.</summary>
    public void Emit(Vector3 p, float width, float height, Color custom)
    {
        if (_count >= _capacity || width < 1e-4f || height < 1e-4f) return;
        int o = _count++ * Stride;
        _buffer[o] = width; _buffer[o + 1] = 0; _buffer[o + 2] = 0; _buffer[o + 3] = p.X;
        _buffer[o + 4] = 0; _buffer[o + 5] = height; _buffer[o + 6] = 0; _buffer[o + 7] = p.Y;
        _buffer[o + 8] = 0; _buffer[o + 9] = 0; _buffer[o + 10] = 1; _buffer[o + 11] = p.Z;
        _buffer[o + 12] = custom.R; _buffer[o + 13] = custom.G; _buffer[o + 14] = custom.B; _buffer[o + 15] = custom.A;
    }

    public void Flush()
    {
        Node.Visible = _count > 0;
        _multi.VisibleInstanceCount = _count;
        if (_count > 0) _multi.Buffer = _buffer;
    }
}
