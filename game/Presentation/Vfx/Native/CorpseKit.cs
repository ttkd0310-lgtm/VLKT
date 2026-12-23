using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Màu và vật liệu dùng chung của phái luyện thi: thi khí, lửa ma, huyết sát, âm khí, đất mộ, đá đen.</summary>
public static class CorpseLooks
{
    public static readonly Color MiasmaTint = new("3f4637"), MiasmaUnder = new("7d8566");
    public static readonly Color VoidTint = new("0f1013"), VoidUnder = new("3b3f47");
    public static readonly Color BloodTint = new("2a0b0b"), BloodUnder = new("8c2419");
    public static readonly Color DustTint = new("5a5044"), DustUnder = new("85796a");
    public static readonly Color GhostCore = new("c9f5e4"), GhostBody = new("3a8f86"), GhostTip = new("0c3036");
    public static readonly Color GhostLight = new("7fd8c4"), BloodLight = new("c8261a");

    public static readonly SolidLook GraveSoil = new(new("2f2619"), new("4d3f2a"), new("8a9a5a"), 0f, 0.92f, 7f, 0.85f);
    public static readonly SolidLook BlackStone = new(new("17171b"), new("2c2a30"), new("c22a1a"), 0.15f, 0.42f, 6f, 0.6f);
    public static readonly SolidLook Venom = new(new("4a5a12"), new("4a5a12"), new("b4c84a"), 0.05f, 0.08f, 2f);
    public static readonly SolidLook BlackSteel = new(new("14171a"), new("3a4342"), new("a9b8a4"), 0.85f, 0.24f, 3f);
}

/// <summary>Các phép dựng dùng chung cho hiệu ứng luyện thi.</summary>
public static class CorpseKit
{
    /// <summary>Đĩa bám địa hình, UV.x = khoảng cách tới tâm / bán kính.</summary>
    public static ArrayMesh GroundSheet(Func<float, float, float> ground, float radius, float lift, int rings = 18, int spokes = 44)
    {
        var v = new Vector3[(rings + 1) * (spokes + 1)];
        var n = new Vector3[v.Length];
        var uv = new Vector2[v.Length];
        var idx = new List<int>(rings * spokes * 6);
        for (int i = 0; i <= rings; i++)
            for (int k = 0; k <= spokes; k++)
            {
                float u = i / (float)rings, a = k * MathF.Tau / spokes, x = MathF.Cos(a) * u * radius, z = MathF.Sin(a) * u * radius;
                int at = i * (spokes + 1) + k;
                v[at] = new Vector3(x, ground(x, z) + lift, z);
                n[at] = Vector3.Up;
                uv[at] = new Vector2(u, k / (float)spokes);
                if (i == rings || k == spokes) continue;
                int d = at + spokes + 1;
                idx.Add(at); idx.Add(d); idx.Add(at + 1); idx.Add(at + 1); idx.Add(d); idx.Add(d + 1);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v;
        arrays[(int)Mesh.ArrayType.Normal] = n;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    /// <summary>Đặt màu cho lô lửa.</summary>
    public static BillboardBatch Tint(this BillboardBatch flame, Color core, Color body, Color tip, float intensity)
    {
        flame.Material.SetShaderParameter("core", core);
        flame.Material.SetShaderParameter("body", body);
        flame.Material.SetShaderParameter("tip", tip);
        flame.Material.SetShaderParameter("intensity", intensity);
        return flame;
    }

    public static BillboardBatch Ghostly(this BillboardBatch flame, float intensity = 1.5f) =>
        flame.Tint(CorpseLooks.GhostCore, CorpseLooks.GhostBody, CorpseLooks.GhostTip, intensity);

    private static QuadMesh? _wraith;
    /// <summary>Tấm của bóng hồn: x từ -1 (đuôi) tới 0 (đầu).</summary>
    public static QuadMesh WraithQuad => _wraith ??= new QuadMesh { Size = Vector2.One, CenterOffset = new Vector3(-0.5f, 0, 0) };
    private static PlaneMesh? _paper;
    /// <summary>Tấm giấy đứng, chia nhỏ để uốn được.</summary>
    public static PlaneMesh Paper => _paper ??= new PlaneMesh { Size = Vector2.One, SubdivideDepth = 8, Orientation = PlaneMesh.OrientationEnum.Z };

    /// <summary>Một bóng hồn: đầu ở at, bay theo dir, dài length, ngang wide.</summary>
    public static void Wraith(SolidBatch batch, Vector3 at, Vector3 dir, float length, float wide, float seed, float opacity, float gone, float gape = 0.5f)
    {
        if (opacity < 0.01f || gone >= 1 || dir.LengthSquared() < 1e-6f) return;
        var f = dir.Normalized();
        var up = Mathf.Abs(f.Y) > 0.95f ? Vector3.Right : Vector3.Up;
        var z = f.Cross(up).Normalized();
        batch.Emit(new Transform3D(new Basis(f * length, z.Cross(f) * wide, z), at), new Color(seed, opacity, gone, gape));
    }

    /// <summary>Màu của lưỡi khí có thân: thân, cạnh vát, mép trước.</summary>
    public static SolidBatch Steel(this SolidBatch blade, Color body, Color steel, Color edge)
    {
        blade.Material.SetShaderParameter("body", body);
        blade.Material.SetShaderParameter("steel", steel);
        blade.Material.SetShaderParameter("edge", edge);
        return blade;
    }

    /// <summary>Một lưỡi khí: mũi ở at, tiến theo forward, nghiêng roll quanh hướng bay, sải span mét.</summary>
    public static void Blade(SolidBatch batch, Vector3 at, Vector3 forward, float roll, float span, float seed, float opacity, float gone, float thick = 1.6f)
    {
        if (opacity < 0.01f || gone >= 1) return;
        var f = forward.Normalized();
        var side = f.Cross(Vector3.Up).Normalized().Rotated(f, roll);
        float s = span / 1.8f;
        batch.Emit(new Transform3D(new Basis(f * s, side.Cross(f) * s * thick, side * s), at), new Color(seed, opacity, gone, 0));
    }

    /// <summary>Một lá bùa đứng ở at, quay turn, cao height mét; burnt = phần đã cháy, ink = độ sáng của chữ.</summary>
    public static void Talisman(SolidBatch batch, Vector3 at, float turn, float height, float opacity, float burnt, float ink, float lean = 0)
    {
        if (opacity < 0.01f || burnt >= 1) return;
        var b = new Basis(Vector3.Up, turn) * new Basis(Vector3.Right, lean) * Basis.FromScale(new Vector3(height * 0.42f, height, height * 0.5f));
        batch.Emit(new Transform3D(b, at), new Color(0.37f, opacity, burnt, ink));
    }

    /// <summary>Tản đều theo xoắn vàng trong đĩa bán kính 1; i từ 0 tới n - 1.</summary>
    public static Vector2 Spread(int i, int n, float turn = 0)
    {
        float r = MathF.Sqrt((i + 0.5f) / n), a = i * 2.399963f + turn;
        return new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
    }
}

/// <summary>Điểm bám trên khung xương đang diễn hoạt cảnh, tìm theo tên xương hoặc nút gắn (mỗi model của map đặt tên một kiểu).</summary>
public sealed class BoneAnchor
{
    private static readonly Regex HeadName = new(@"head", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RightHand = new(@"hand.*right|\br hand|hand_r", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LeftHand = new(@"hand.*left|\bl hand|hand_l", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ChestName = new(@"chest", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly Skeleton3D? _bones;
    private readonly int _index;
    private readonly Node3D? _node;

    private BoneAnchor(Skeleton3D? bones, int index, Node3D? node) { _bones = bones; _index = index; _node = node; }

    public bool Alive => _bones != null ? GodotObject.IsInstanceValid(_bones) : GodotObject.IsInstanceValid(_node);
    public Vector3 World => _bones != null ? (_bones.GlobalTransform * _bones.GetBoneGlobalPose(_index)).Origin : _node!.GlobalPosition;

    public static BoneAnchor? Head(Node3D actor) => Find(actor, HeadName);
    public static BoneAnchor? Hand(Node3D actor, bool right) => Find(actor, right ? RightHand : LeftHand);
    public static BoneAnchor? Chest(Node3D actor) => Find(actor, ChestName);

    private static BoneAnchor? Find(Node3D actor, Regex name)
    {
        bool Fits(string n) => name.IsMatch(n) && !n.Contains("over", StringComparison.OrdinalIgnoreCase) && !n.Contains("nub", StringComparison.OrdinalIgnoreCase);
        foreach (var node in actor.FindChildren("*", "Skeleton3D", true, false))
            if (node is Skeleton3D bones)
                for (int i = 0; i < bones.GetBoneCount(); i++)
                    if (Fits(bones.GetBoneName(i))) return new BoneAnchor(bones, i, null);
        foreach (var node in actor.FindChildren("*", "Node3D", true, false))
            if (node is Node3D at and not MeshInstance3D && Fits(at.Name)) return new BoneAnchor(null, 0, at);
        return null;
    }
}

/// <summary>Đổi da của model sang màu xác sống: chỉ những mặt đặc thường, giữ nguyên lớp sáng và mặt trong suốt.</summary>
public static class PaleSkin
{
    private const string Mark = "pale_skin";

    public static void Apply(Node3D model, float pallor)
    {
        foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D { Mesh: not null } mi || mi.MaterialOverride != null) continue;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                if ((mi.GetSurfaceOverrideMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s)) is not StandardMaterial3D old || old.AlbedoTexture == null) continue;
                if (old.BlendMode != BaseMaterial3D.BlendModeEnum.Mix || old.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded) continue;
                bool prepass = old.Transparency == BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass;
                if (!prepass && old.Transparency is not (BaseMaterial3D.TransparencyEnum.Disabled or BaseMaterial3D.TransparencyEnum.AlphaScissor)) continue;
                var skin = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Pale(prepass)) };
                skin.SetShaderParameter("skin", old.AlbedoTexture);
                skin.SetShaderParameter("tone", old.AlbedoColor);
                skin.SetShaderParameter("cut", old.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? old.AlphaScissorThreshold : 0f);
                skin.SetShaderParameter("pallor", pallor);
                skin.SetMeta(Mark, true);
                mi.SetSurfaceOverrideMaterial(s, skin);
            }
        }
    }

    /// <summary>Phần thân đã mục (0..1); model chưa khoác da xác sống thì không đổi.</summary>
    public static void SetRot(Node3D model, float rot)
    {
        if (model.HasMeta(Mark) && Mathf.IsEqualApprox((float)model.GetMeta(Mark), rot)) return;
        model.SetMeta(Mark, rot);
        foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
            if (node is MeshInstance3D { Mesh: not null } mi)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    if (mi.GetSurfaceOverrideMaterial(s) is ShaderMaterial skin && skin.HasMeta(Mark)) skin.SetShaderParameter("rot", rot);
    }
}
