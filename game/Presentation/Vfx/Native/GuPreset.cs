using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Màu một loài cổ trùng: vỏ, mảng phụ (ngực, chân), viền bắt sáng, cánh, độ nhám của vỏ.</summary>
public sealed record GuLook(Color Shell, Color Mark, Color Rim, Color Wing, float Gloss = 0.3f, float Flap = 34f)
{
    public static readonly GuLook Poison = new(new("141a0b"), new("4a5a1c"), new("a4b838"), new("585c36"));
    public static readonly GuLook Blood = new(new("2b0709"), new("7a1713"), new("c63a26"), new("8a4038"), 0.22f);
    public static readonly GuLook Moth = new(new("8d8450"), new("56602a"), new("c9d08a"), new("b3ad72"), 0.8f, 19f);
    public static readonly GuLook Centipede = new(new("131018"), new("8a5420"), new("6f5f96"), new("131018"), 0.18f);
    public static readonly GuLook Silkworm = new(new("e4e3cb"), new("b9c79c"), new("f2f6de"), new("e4e3cb"), 0.6f);
    public static readonly GuLook Jade = new(new("2f8a5e"), new("7fd6a6"), new("6fcf9e"), new("6db890"), 0.12f, 15f);
    public static readonly GuLook Matron = new(new("0a0d0d"), new("1b2421"), new("7d9a86"), new("0a0d0d"), 0.42f);
    public static readonly GuLook Shadow = new(new("0f1c12"), new("2c4a2c"), new("7fae6a"), new("0f1c12"), 0.25f);
}

/// <summary>Màu cánh hoa hay lông vũ: thân, màu xen kẽ, mũi, viền bắt sáng; Barbs = độ rõ của sợi lông.</summary>
public sealed record PlumeLook(Color Body, Color Alt, Color Tip, Color Rim, float Barbs = 0)
{
    public static readonly PlumeLook Peach = new(new("e3a3ad"), new("efc4c6"), new("f8e4e0"), new("fff3ee"));
    public static readonly PlumeLook Raven = new(new("171b22"), new("1f2630"), new("0d0f14"), new("8fa3b4"), 1);
    public static readonly PlumeLook WhiteDown = new(new("eceeea"), new("dfe6e4"), new("f8faf6"), new("ffffff"), 0.7f);
}

/// <summary>Màu khí kình: phần tối ở đuôi, thân, mép sắc.</summary>
public sealed record QiLook(Color Shadow, Color Mid, Color High)
{
    public static readonly QiLook Heaven = new(new("3f6d76"), new("a3c6c2"), new("fbfdf0"));
    public static readonly QiLook Moon = new(new("33425e"), new("9db3cd"), new("f6f9fd"));
    public static readonly QiLook Eclipse = new(new("0b0e18"), new("2a3348"), new("dfe8f4"));
    public static readonly QiLook Dew = new(new("3f6a70"), new("a4cbc8"), new("f1fbf7"));
    public static readonly QiLook Peach = new(new("8f5a66"), new("e0aab0"), new("fff4ef"));
    public static readonly QiLook Raven = new(new("07080d"), new("161b26"), new("7d8fa2"));
    public static readonly QiLook Scent = new(new("7fa59b"), new("e3bcc6"), new("fff3f0"));
    public static readonly QiLook Jade = new(new("4a7a6c"), new("a9cfbd"), new("f7fdf8"));
    public static readonly QiLook Tide = new(new("2c5862"), new("7fb0b8"), new("f0faf7"));
}

/// <summary>
/// Khung chung cho hiệu ứng cổ trùng: tạo các lô (trùng, tơ, kén, giọt độc, bong bóng), xoá và đẩy chúng mỗi khung,
/// và các phép đặt vật theo hướng đi. Lớp con chỉ viết <see cref="Draw"/>.
/// </summary>
public abstract class GuPreset : NativePreset
{
    private readonly List<SolidBatch> _solids = new();
    private readonly List<BillboardBatch> _boards = new();
    private readonly List<SparkBatch> _sparks = new();

    /// <summary>Điểm xuất phát (toạ độ thế giới) của hiệu ứng bay từ người thi triển; null khi không biết.</summary>
    protected Vector3? Origin { get; private set; }

    public override void SetSource(Vector3 world) => Origin = world;

    public sealed override void Tick(float t)
    {
        foreach (var s in _solids) { s.Clear(); s.Material.SetShaderParameter(Interned.Name("clock"), t + Seed % 53); }
        foreach (var b in _boards) { b.Clear(); b.Material.SetShaderParameter(Interned.Name("clock"), t + Seed % 53); }
        foreach (var k in _sparks) k.Clear();
        Draw(t);
        foreach (var s in _solids) s.Flush();
        foreach (var b in _boards) b.Flush();
        foreach (var k in _sparks) k.Flush();
    }

    protected abstract void Draw(float t);

    private SolidBatch Keep(SolidBatch s) { _solids.Add(s); return s; }
    private BillboardBatch Keep(BillboardBatch b) { _boards.Add(b); return b; }

    protected SolidBatch Insects(int capacity, Mesh mesh, GuLook look, string name, bool ghost = false, bool shadows = false)
    {
        var mat = new ShaderMaterial { Shader = NativeVfxShaders.Get(ghost ? GuShaders.GhostInsect : GuShaders.Insect) };
        mat.SetShaderParameter("shell", look.Shell);
        mat.SetShaderParameter("mark", look.Mark);
        mat.SetShaderParameter("rim", look.Rim);
        mat.SetShaderParameter("wing", look.Wing);
        mat.SetShaderParameter("gloss", look.Gloss);
        mat.SetShaderParameter("flap", look.Flap);
        mat.SetShaderParameter("ghost", ghost ? 1f : 0f);
        var s = new SolidBatch(capacity, mesh, mat, name, shadows && Budget.Detail >= 1);
        Root.AddChild(s.Node);
        return Keep(s);
    }

    protected SolidBatch Threads(int capacity, Color tint, Color pulse, string name = "Threads")
    {
        var s = AddShaded(capacity, GuMeshes.Strand, GuShaders.Strand, name, 1);
        s.Material.SetShaderParameter("tint", tint);
        s.Material.SetShaderParameter(Interned.Name("pulse"), pulse);
        return Keep(s);
    }

    protected SolidBatch Silk(int capacity) => Threads(capacity, new("d9dfc9"), new("ffffef"), "Silk");

    protected SolidBatch Cocoons(int capacity, Color tint, Color inner, float body)
    {
        var s = AddShaded(capacity, GuMeshes.Shell, GuShaders.Cocoon, "Cocoon", 1);
        s.Material.SetShaderParameter("tint", tint);
        s.Material.SetShaderParameter("inner", inner);
        s.Material.SetShaderParameter("body", body);
        return Keep(s);
    }

    protected SolidBatch Solids(int capacity, Mesh mesh, SolidLook look, string name) => Keep(AddSolids(capacity, mesh, look, name, false));

    protected SolidBatch Shaded(int capacity, Mesh mesh, string shader, string name, int priority) => Keep(AddShaded(capacity, mesh, shader, name, priority));

    /// <summary>Lô cung khí. wide = bề dày so với bán kính; sweep: đầu sáng đuôi mờ như vệt kiếm; stand: dựng thành tường khí.</summary>
    protected SolidBatch Qi(int capacity, QiLook look, float wide, bool sweep = false, bool stand = false, string name = "Qi")
    {
        var s = Shaded(capacity, SongMeshes.Arc, SongShaders.Qi, name, 2);
        s.Material.SetShaderParameter("shadow", look.Shadow);
        s.Material.SetShaderParameter("mid", look.Mid);
        s.Material.SetShaderParameter("high", look.High);
        s.Material.SetShaderParameter("wide", wide);
        s.Material.SetShaderParameter("sweep", sweep ? 1f : 0f);
        s.Material.SetShaderParameter("stand", stand ? 1f : 0f);
        return s;
    }

    /// <summary>Một cung khí: tâm at, mặt phẳng nghiêng theo tilt, giữa cung ở góc angle, mép sắc cách tâm radius, cao height.</summary>
    protected static void Arc(SolidBatch batch, Vector3 at, Basis tilt, float angle, float span, float radius, float height, float opacity, float gone, float seed)
    {
        if (opacity < 0.01f || gone >= 1 || radius < 0.02f) return;
        batch.Emit(new Transform3D(tilt * new Basis(Vector3.Up, -angle) * Basis.FromScale(new Vector3(radius, Math.Max(0.01f, height), radius)), at), new Color(seed, opacity, gone, span));
    }

    /// <summary>Lô cánh hoa hay lông vũ.</summary>
    protected SolidBatch Plumes(int capacity, Mesh mesh, PlumeLook look, string name)
    {
        var s = Shaded(capacity, mesh, SongShaders.Plume, name, 0);
        s.Material.SetShaderParameter("body", look.Body);
        s.Material.SetShaderParameter("alt", look.Alt);
        s.Material.SetShaderParameter("tip", look.Tip);
        s.Material.SetShaderParameter("rim", look.Rim);
        s.Material.SetShaderParameter("barbs", look.Barbs);
        return s;
    }

    /// <summary>Vật nhẹ lộn vòng khi bay: hướng quay theo seed và thời gian.</summary>
    protected static Transform3D Tumble(Vector3 at, float size, float seed, float t, float spin = 2.4f) =>
        new(Basis.FromEuler(new Vector3(seed * 40 + t * spin, seed * 71 + t * spin * 0.7f, seed * 23 + t * spin * 0.5f)).Scaled(Vector3.One * size), at);

    protected static readonly SolidLook ClearDrop = new(new("a9c9cc"), new("a9c9cc"), new("eefaf5"), 0.55f, 0.08f, 2f);
    protected static readonly SolidLook PoisonDrop = new(new("5d7a16"), new("5d7a16"), new("c3e04a"), 0.1f, 0.1f, 2f);
    protected static readonly SolidLook BloodDrop = new(new("6a0d0b"), new("6a0d0b"), new("d8402a"), 0.1f, 0.1f, 2f);
    protected static readonly SolidLook MilkDrop = new(new("cfd9ae"), new("cfd9ae"), new("f2ffd8"), 0f, 0.2f, 2f);
    protected static readonly SolidLook ShadowDrop = new(new("0f1a10"), new("0f1a10"), new("7fae6a"), 0.1f, 0.15f, 2f);
    protected static readonly SolidLook Soil = new(new("43351f"), new("6d5836"), new("6d5836"), 0f, 0.95f, 7f, 0.8f);

    protected BillboardBatch Bubbles(int capacity)
    {
        var b = AddBillboards(capacity, GuShaders.Bubble, "Bubbles", 2);
        return Keep(b);
    }

    protected BillboardBatch Boards(int capacity, string shader, string name, int priority) => Keep(AddBillboards(capacity, shader, name, priority));

    protected BillboardBatch Mist(int capacity, Color tint, Color under) => Keep(AddSmoke(capacity, tint, under));

    /// <summary>Tia nước bắn lên rồi vỡ thành bọt.</summary>
    protected BillboardBatch Splashes(int capacity, Color body, Color foam)
    {
        var b = Keep(AddBillboards(capacity, ElementShaders.Splash, "Splash", 2));
        b.Material.SetShaderParameter("body", body);
        b.Material.SetShaderParameter("foam", foam);
        return b;
    }

    protected SparkBatch Dust(int baseCount)
    {
        var s = AddSparks(baseCount);
        _sparks.Add(s);
        return s;
    }

    /// <summary>Đặt một con trùng: đầu theo forward, lưng theo up, dài size mét.</summary>
    protected static Transform3D Pose(Vector3 at, Vector3 forward, Vector3 up, float size)
    {
        var f = forward.LengthSquared() > 1e-8f ? forward.Normalized() : Vector3.Right;
        var side = f.Cross(up);
        side = side.LengthSquared() > 1e-6f ? side.Normalized() : f.Cross(Mathf.Abs(f.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        var y = side.Cross(f);
        return new Transform3D(new Basis(f * size, y * size, side * size), at);
    }

    /// <summary>Một sợi từ a tới b; sag = độ võng xuống (mét) ở giữa sợi.</summary>
    protected static void Thread(SolidBatch batch, Vector3 a, Vector3 b, float radius, float opacity, float seed, float beat = 0, float sag = 0)
    {
        if (opacity < 0.01f || radius < 1e-4f) return;
        var y = b - a;
        if (y.LengthSquared() < 1e-6f) return;
        var d = y.Normalized();
        var down = Vector3.Down - d * Vector3.Down.Dot(d);
        var z = down.LengthSquared() > 1e-4f ? down.Normalized() : Vector3.Right;
        var x = d.Cross(z);
        batch.Emit(new Transform3D(new Basis(x * radius, y, z * radius), a), new Color(seed, opacity, beat, sag / radius));
    }

    /// <summary>Giọt / mảnh văng theo đường ném từ from, tốc độ v, tới tuổi age; kéo dài theo hướng bay.</summary>
    protected static void Fling(SolidBatch batch, Vector3 from, Vector3 v, float age, float size, float floor, float glow, float seed)
    {
        var p = from + v * age + Vector3.Down * (4.6f * age * age);
        if (p.Y < floor) return;
        var d = v + Vector3.Down * (9.2f * age);
        float len = Math.Min(2.2f, 1 + d.Length() * 0.12f);
        var f = d.Normalized();
        var x = f.Cross(Mathf.Abs(f.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        batch.Emit(new Transform3D(new Basis(x * size, f * size * len, x.Cross(f) * size), p), new Color(seed, glow, 1, 0));
    }

    /// <summary>Giữ hiệu ứng đứng thẳng dù gắn vào xương đang xoay.</summary>
    protected void KeepUpright()
    {
        if (Root.IsInsideTree()) Root.GlobalBasis = Basis.Identity;
    }

    /// <summary>Lưới độ cao tính lại theo vị trí hiện tại (hiệu ứng tự di chuyển); phòng thử không có địa hình thì mặt đất là y = 0.</summary>
    protected Func<float, float, float> GroundNow(int cells, float extent)
    {
        var patch = SampleGround(cells, extent);
        if (patch != null) return patch.At;
        float flat = Root.IsInsideTree() ? -Root.GlobalPosition.Y : 0;
        return (_, _) => flat;
    }

    protected Vector3 LocalOrigin(Vector3 fallback) => Origin is { } o && Root.IsInsideTree() ? Root.ToLocal(o) : fallback;

    protected static Vector3 Radial(float angle, float height, float radius) => new(MathF.Cos(angle) * radius, height, MathF.Sin(angle) * radius);
}

/// <summary>Bước cố ý để trống: thay một model gốc đã được gộp vào hiệu ứng khác của cùng chiêu.</summary>
public sealed class EmptyPreset : NativePreset
{
    public override float Life => 0.05f;
    public override void Tick(float t) { }
}
