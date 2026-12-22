using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Một hiệu ứng dựng sẵn: dựng các lớp (sét, tia lửa, ấn, sóng, đèn) một lần rồi mỗi khung <see cref="Tick"/> tính lại
/// toàn bộ hình từ thời gian — như Eteru, không có trạng thái tích luỹ nên làm chậm/tua vẫn đúng hình.
/// Gốc toạ độ: điểm đặt hiệu ứng (mặt đất với hiệu ứng đặt tại chỗ, ngực/chân với hiệu ứng gắn người).
/// </summary>
public abstract class NativePreset
{
    public Node3D Root { get; } = new() { Name = "NativeVfx" };
    protected readonly VfxQualityBudget Budget = NativeVfxJuice.Budget;
    protected readonly uint Seed = GD.Randi();

    /// <summary>Thời gian sống tự nhiên (giây) khi không bị giữ.</summary>
    public abstract float Life { get; }

    /// <summary>Thời gian giữ do bước VFX yêu cầu (giây; 0 = không giữ, âm = tới khi Destroy). Gán trước Tick đầu tiên.</summary>
    public float Hold { get; set; }

    /// <summary>Vẽ khung ở thời điểm t (giây kể từ khi xuất hiện, đã nhân TimeScale).</summary>
    public abstract void Tick(float t);

    /// <summary>Một đợt sát thương vừa trúng các vị trí này (toạ độ thế giới, mặt đất dưới chân nạn nhân).</summary>
    public virtual void Strike(IReadOnlyList<Vector3> victims) { }

    /// <summary>Hiệu ứng bị huỷ trước hạn ở thời điểm t: rút <see cref="Life"/> lại để tắt dần.</summary>
    public virtual void EndEarly(float t) { }

    /// <summary>true: khi bị huỷ lúc đang giữ mãi (vật bay tới đích) thì chạy đoạn kết của <see cref="EndEarly"/> thay vì co nhỏ rồi mất.</summary>
    public virtual bool FadesItself => false;

    /// <summary>Nơi hiệu ứng xuất phát (tay người thi triển, toạ độ thế giới) cho đòn bay tới người trúng.</summary>
    public virtual void SetSource(Vector3 world) { }

    /// <summary>Buff vừa phát huy tác dụng hoặc nhịp độc vừa gây sát thương; other = vị trí người liên quan (nếu có).</summary>
    public virtual void Proc(Vector3? other) { }

    /// <summary>Bán kính thật (mét) của đòn do host báo, đã cộng mật tịch.</summary>
    public virtual void SetReach(float radius) { }

    /// <summary>Một nhịp của khúc đàn vừa ra; gọi ngay trước khi báo trúng đòn của nhịp đó.</summary>
    public virtual void Beat() { }

    /// <summary>Một làn đạn của nhịp vừa bay đi theo hướng này (toạ độ thế giới).</summary>
    public virtual void Shot(Vector3 direction) { }

    /// <summary>Khúc đàn đủ nhịp (không phải bị ngắt): cho phép chạy đoạn kết. Gọi ngay trước khi huỷ hiệu ứng.</summary>
    public virtual void Complete() { }

    protected DischargeMesh AddDischarge(NativePalette p, float intensity = 2.2f)
    {
        var m = new DischargeMesh(p, intensity);
        Root.AddChild(m.Node);
        return m;
    }

    protected SparkBatch AddSparks(int baseCount)
    {
        var s = new SparkBatch(Math.Max(8, Budget.Count(baseCount)));
        Root.AddChild(s.Node);
        return s;
    }

    /// <summary>Lô vật có khối; baseCount đã nhân ngân sách ở nơi gọi. Đổ bóng chỉ ở mức đồ hoạ đầy đủ.</summary>
    protected SolidBatch AddSolids(int capacity, Mesh mesh, SolidLook look, string name, bool shadows = true)
    {
        var s = new SolidBatch(capacity, mesh, look.Material(), name, shadows && Budget.Detail >= 1);
        Root.AddChild(s.Node);
        return s;
    }

    /// <summary>Lô vật dùng shader riêng (kiếm khí, nét mực) thay cho bề mặt đặc.</summary>
    protected SolidBatch AddShaded(int capacity, Mesh mesh, string shader, string name, int priority)
    {
        var s = new SolidBatch(capacity, mesh, new ShaderMaterial { Shader = NativeVfxShaders.Get(shader), RenderPriority = priority }, name, false);
        Root.AddChild(s.Node);
        return s;
    }

    protected BillboardBatch AddBillboards(int capacity, string shader, string name, int priority)
    {
        var b = new BillboardBatch(capacity, shader, name, priority);
        Root.AddChild(b.Node);
        return b;
    }

    /// <summary>Khói/bụi/sương trộn alpha với màu riêng (tint = thân, under = ánh hắt ở phần thấp).</summary>
    protected BillboardBatch AddSmoke(int capacity, Color tint, Color under)
    {
        var b = AddBillboards(capacity, ElementShaders.Smoke, "Smoke", 0);
        b.Material.SetShaderParameter("tint", tint);
        b.Material.SetShaderParameter("underglow", under);
        return b;
    }

    /// <summary>Lưới độ cao quanh gốc hiệu ứng; null khi không có địa hình (phòng thử). Gọi sau khi nút đã vào cây.</summary>
    protected HeightPatch? SampleGround(int cells, float extent)
    {
        var height = NativeVfxJuice.GroundHeight;
        if (height == null || !Root.IsInsideTree()) return null;
        var x = Root.GlobalTransform;
        float scale = Math.Max(0.01f, x.Basis.Scale.Y);
        return new HeightPatch(cells, extent, (lx, lz) =>
        {
            var w = x * new Vector3(lx, 0, lz);
            return (height(w.X, w.Z) - w.Y) / scale;
        });
    }

    protected SurfacePart AddSeal(NativePalette p, int flavor)
    {
        var mat = NativeVfxShaders.Material(NativeVfxShaders.Seal, p);
        mat.SetShaderParameter("flavor", (float)flavor);
        return AddPlane(mat, 2f, "Seal", 0.03f);
    }

    protected SurfacePart AddWave(NativePalette p, bool tilted)
    {
        var mat = NativeVfxShaders.Material(NativeVfxShaders.Wave, p);
        mat.SetShaderParameter("tilted", tilted ? 1f : 0f);
        mat.SetShaderParameter("seed", (float)(Seed % 541) * 0.067f);
        // Lưới 2.4 như Eteru: mép sóng (r = 1 trong shader) nằm đúng ở bán kính = Scale của nút.
        return AddPlane(mat, 2.4f, "Wave", 0.045f);
    }

    private SurfacePart AddPlane(ShaderMaterial mat, float size, string name, float lift)
    {
        var mi = new MeshInstance3D
        {
            Name = name, Mesh = new PlaneMesh { Size = new Vector2(size, size) }, MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, lift, 0), Visible = false,
        };
        Root.AddChild(mi);
        return new SurfacePart(mi, mat);
    }

    protected SurfacePart AddFlare(NativePalette p, float size = 1f)
    {
        var mat = NativeVfxShaders.Material(NativeVfxShaders.Flare, p);
        var mi = new MeshInstance3D
        {
            Name = "Flare", Mesh = new QuadMesh { Size = new Vector2(size, size) }, MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        Root.AddChild(mi);
        return new SurfacePart(mi, mat);
    }

    protected SurfacePart AddOrb(NativePalette p, float radius)
    {
        var mat = NativeVfxShaders.Material(NativeVfxShaders.Orb, p);
        var mi = new MeshInstance3D
        {
            Name = "Orb", Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 24, Rings = 12 },
            MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false, // hiện khi Tick đầu tiên đã đặt cỡ, tránh một khung cầu to nguyên cỡ lưới
        };
        Root.AddChild(mi);
        return new SurfacePart(mi, mat);
    }

    /// <summary>Đèn chớp (theo ngân sách); null trên máy yếu.</summary>
    protected OmniLight3D? AddLight(Color color, float range) => NativeVfxJuice.TryLight(Root, color, range);

    protected static float Smooth(float x) => VfxEase.Smooth(x);
    protected static float Sat(float x) => VfxEase.Sat(x);
}

/// <summary>Một mặt phẳng shader (ấn, sóng, đốm loé, cầu): đặt cỡ và độ sáng mỗi khung.</summary>
public sealed class SurfacePart
{
    public MeshInstance3D Node { get; }
    public ShaderMaterial Material { get; }

    public SurfacePart(MeshInstance3D node, ShaderMaterial material) { Node = node; Material = material; }

    /// <summary>Hiện với bán kính và độ sáng; tắt hẳn khi gần như không thấy (đỡ tốn tô điểm ảnh).</summary>
    public void Show(float radius, float gain)
    {
        bool on = gain > 0.002f && radius > 0.001f;
        Node.Visible = on;
        if (!on) return;
        Node.Scale = new Vector3(radius, radius, radius);
        Set("gain", gain);
    }

    public void Set(string name, float value) => Material.SetShaderParameter(name, value);
}

/// <summary>Bề mặt của vật có khối: màu chính, màu phụ (theo COLOR.r của lưới), màu phát sáng, độ kim loại, độ nhám, cỡ vân, độ khác nhau giữa các vật.</summary>
public sealed record SolidLook(Color Tint, Color Alt, Color Glow, float Metal, float Rough, float Grain, float Vary = 0)
{
    public static readonly SolidLook GoldSword = new(new Color("d9d6cc"), new Color("d09428"), new Color("ffd75a"), 0.75f, 0.28f, 5f);
    public static readonly SolidLook GoldChain = new(new Color("d9a63a"), new Color("d9a63a"), new Color("ffc94a"), 0.8f, 0.32f, 3f);
    public static readonly SolidLook Stone = new(new Color("5c4a38"), new Color("967b58"), new Color("e9a04a"), 0f, 0.92f, 7f, 0.9f);
    public static readonly SolidLook VineBark = new(new Color("4b4428"), new Color("44702c"), new Color("8fd04a"), 0f, 0.75f, 9f, 0.45f);
    public static readonly SolidLook RootBark = new(new Color("4a3624"), new Color("8a7048"), new Color("9ad04a"), 0f, 0.85f, 11f, 0.4f);
    public static readonly SolidLook LeafGreen = new(new Color("345a22"), new Color("6a8f3a"), new Color("a0d860"), 0f, 0.65f, 4f, 0.45f);
    public static readonly SolidLook InkDrop = new(new Color("0c0a10"), new Color("0c0a10"), new Color("ffc04a"), 0.35f, 0.15f, 2f);
    public static readonly SolidLook WaterDrop = new(new Color("8fd0ea"), new Color("8fd0ea"), new Color("c8f0ff"), 0.7f, 0.08f, 2f);

    public ShaderMaterial Material()
    {
        var m = new ShaderMaterial { Shader = NativeVfxShaders.Get(ElementShaders.Solid) };
        m.SetShaderParameter("tint", Tint);
        m.SetShaderParameter("alt", Alt);
        m.SetShaderParameter("glow", Glow);
        m.SetShaderParameter("metal", Metal);
        m.SetShaderParameter("rough", Rough);
        m.SetShaderParameter("grain", Grain);
        m.SetShaderParameter("vary", Vary);
        return m;
    }
}