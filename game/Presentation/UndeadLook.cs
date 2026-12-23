using System;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Native;

namespace VLKT.Presentation;

/// <summary>
/// Dáng xác sống của Cương Thi, dùng chung cho game và phòng thử: da ngả xám lạnh, cỡ theo tỉ lệ model của map,
/// đốm lửa ma ở mắt, thi khí khi sắp nổ được, xác nằm mục dần rồi lún xuống đất.
/// </summary>
public static class UndeadLook
{
    public const string HeightMeta = "vfx_height";
    private const string NodeName = "UndeadLook", SealName = "SealMark";
    /// <summary>Hồn triệu hồi (không phải xác): khói ở chân đậm bao nhiêu và mắt đỏ hay không.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, (float Hem, bool RedEyes)> Spirits = new() { ["n003"] = (0.3f, false), ["n08Y"] = (1f, true) };
    /// <summary>Phần màu bị rút khỏi da.</summary>
    private const float Pallor = 0.68f;
    /// <summary>Số giây cuối xác mục dần, và số giây sau cùng chìm hẳn.</summary>
    private const float RotSeconds = 10f, SinkSeconds = 2.2f;

    /// <summary>Hệ số phóng model Cương Thi; null khi mã đơn vị không phải Cương Thi hoặc không đo được chiều cao.</summary>
    public static float? Scale(string unitId, float modelHeight) =>
        modelHeight > 0.1f && CuongThiData.ByUnit(unitId) is { } type
            ? (float)(ActorVisualSize.PetHeight(modelHeight, type.ModelScale) / modelHeight) : null;

    /// <summary>Khoác dáng xác sống lên thú vừa dựng; xác thì chỉ có đốm lửa trên ngực.</summary>
    public static void Dress(Node3D root, Node3D model, string unitId, bool corpse, float height)
    {
        if (CuongThiData.ByUnit(unitId) is not { } type) return;
        root.SetMeta(HeightMeta, height);
        // Oán Hồn và Quỷ Vương (bậc 0) là hồn, không phải xác: giữ nguyên màu.
        if (type.Tier > 0) PaleSkin.Apply(model, Pallor);
        var look = new UndeadLookPreset(spirit: type.Tier == 0, corpse) { BodyHeight = height };
        if (Spirits.TryGetValue(unitId, out var spirit)) { look.Hem = spirit.Hem; if (spirit.RedEyes) look.RedEyes(); }
        root.AddChild(NativeVfxPresets.Wrap(look, NodeName));
    }

    private static UndeadLookPreset? Of(Node3D root) => (root.GetNodeOrNull(NodeName) as Vfx.Mdx.MdxEffect)?.Preset as UndeadLookPreset;

    /// <summary>Phần máu còn lại của thú đang sống (0..1).</summary>
    public static void SetHealth(Node3D root, float ratio)
    {
        if (Of(root) is { } look) look.Health = ratio;
    }

    /// <summary>Xác của Cương Thi: remaining = số giây còn nằm lại, mine = xác của chính người đang chơi (gọi dậy được).</summary>
    public static void SetCorpse(Node3D root, float remaining, bool mine)
    {
        if (Of(root) is { } look) { look.CorpseRemaining = remaining; look.Callable = mine; }
        Decay(root, remaining);
    }

    /// <summary>Mục dần trong mười giây cuối rồi chìm vào đất.</summary>
    public static void Decay(Node3D root, float remaining)
    {
        if (root.GetNodeOrNull<Node3D>("ModelRoot") is not { } body) return;
        PaleSkin.SetRot(body, 1 - Math.Clamp(remaining / RotSeconds, 0, 1));
        float sink = 1 - Math.Clamp(remaining / SinkSeconds, 0, 1);
        body.Position = new Vector3(body.Position.X, -1.1f * sink * sink, body.Position.Z);
    }

    /// <summary>Dấu lá bùa mờ trên xác boss, chỉ người phong ấn được mới thấy.</summary>
    public static void SetSealMark(Node3D root, bool on, float height)
    {
        var mark = root.GetNodeOrNull<Vfx.Mdx.MdxEffect>(SealName);
        if (on == (mark != null)) return;
        if (mark != null) { mark.Name = SealName + "Off"; mark.Cancel(); return; }
        root.AddChild(NativeVfxPresets.Wrap(new SealMarkPreset { BodyHeight = height }, SealName));
    }
}
