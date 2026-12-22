using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Lưới cổ trùng, tơ và vết cào dựng bằng code, dùng với <see cref="SolidBatch"/> và <see cref="GuShaders"/>.
/// Côn trùng dài khoảng 1 m, đầu hướng +X, lưng +Y, chân chạm y = 0. COLOR: r = màu phụ, g = bộ phận (0 thân, 0.5 chân, 1 cánh),
/// b = bên (0 trái, 1 phải), a = pha bước chân. Mỗi lưới dựng một lần rồi dùng chung.
/// </summary>
public static class GuMeshes
{
    private static ArrayMesh? _beetle, _fly, _moth, _joint, _grub, _strand, _shell, _claw, _matron, _talon;

    /// <summary>Bọ cánh cứng: bụng, ngực, đầu, hai càng, sáu chân.</summary>
    public static ArrayMesh Beetle => _beetle ??= BuildBeetle();
    /// <summary>Ma Cổ: thân nhện bụng gai, tám chân dài gập cao, cặp nanh cong; dài chừng 1,3, sải chân chừng 2, chân chạm y = 0.</summary>
    public static ArrayMesh Matron => _matron ??= BuildMatron();
    /// <summary>Móng nhện cong: gốc ở y = 0, mũi ở y = 1, khum về phía +X.</summary>
    public static ArrayMesh Talon => _talon ??= BuildTalon();
    /// <summary>Cổ trùng bay: thân thuôn, hai cánh màng.</summary>
    public static ArrayMesh Fly => _fly ??= BuildFly();
    /// <summary>Bướm đêm: thân nhỏ, hai đôi cánh rộng.</summary>
    public static ArrayMesh Moth => _moth ??= BuildMoth();
    /// <summary>Một đốt rết kèm đôi chân; ghép nhiều đốt thành con rết.</summary>
    public static ArrayMesh Joint => _joint ??= BuildJoint();
    /// <summary>Một đốt tằm tròn mềm, không chân.</summary>
    public static ArrayMesh Grub => _grub ??= BuildGrub();
    /// <summary>Sợi tơ / mạch máu: ống bán kính 1 dọc Y từ 0 đến 1.</summary>
    public static ArrayMesh Strand => _strand ??= BuildStrand();
    /// <summary>Vỏ kén bán kính 1 (tâm ở gốc); UV.x = góc quanh trục, UV.y = 0 ở đáy, 1 ở đỉnh.</summary>
    public static ArrayMesh Shell => _shell ??= BuildShell();
    /// <summary>Một vệt cào có khối: cong, dài 1 m dọc Y (tâm ở gốc), dày giữa nhọn hai đầu; UV.y dọc vệt.</summary>
    public static ArrayMesh Claw => _claw ??= BuildClaw();

    private sealed class Sketch
    {
        private readonly List<Vector3> _v = new(), _n = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<Color> _c = new();
        private readonly List<int> _i = new();

        public int Vertex(Vector3 p, Vector3 n, Vector2 uv, Color c)
        {
            _v.Add(p); _n.Add(n); _uv.Add(uv); _c.Add(c);
            return _v.Count - 1;
        }

        public void Tri(int a, int b, int c) { _i.Add(a); _i.Add(b); _i.Add(c); }

        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        public void Ball(Vector3 at, Vector3 r, Color c, int seg = 9, int rings = 6)
        {
            int start = _v.Count;
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= seg; i++)
                {
                    float th = MathF.PI * j / rings, ph = MathF.Tau * i / seg;
                    var d = new Vector3(MathF.Cos(th), MathF.Sin(th) * MathF.Cos(ph), MathF.Sin(th) * MathF.Sin(ph));
                    Vertex(at + d * r, (d / r).Normalized(), new Vector2(i / (float)seg, j / (float)rings), c);
                }
            Grid(start, seg, rings);
        }

        public void Grid(int start, int seg, int rings)
        {
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = start + j * (seg + 1) + i;
                    Quad(a, a + 1, a + seg + 2, a + seg + 1);
                }
        }

        /// <summary>Ống ba cạnh thon dần (chân, râu, càng).</summary>
        public void Limb(Vector3 a, Vector3 b, float ra, float rb, Color c)
        {
            var d = (b - a).Normalized();
            var x = d.Cross(Mathf.Abs(d.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
            var y = x.Cross(d);
            int start = _v.Count;
            for (int k = 0; k <= 3; k++)
            {
                float w = MathF.Tau * k / 3;
                var n = x * MathF.Cos(w) + y * MathF.Sin(w);
                Vertex(a + n * ra, n, Vector2.Zero, c);
                Vertex(b + n * rb, n, Vector2.One, c);
            }
            for (int k = 0; k < 3; k++) Quad(start + k * 2, start + k * 2 + 1, start + k * 2 + 3, start + k * 2 + 2);
        }

        /// <summary>Cánh phẳng xoè từ gốc cánh; UV.x = khoảng cách từ gốc, UV.y = vị trí ngang cánh.</summary>
        public void Wing(Vector3 root, Vector2[] outline, int side, float alt)
        {
            var c = new Color(alt, 1, side > 0 ? 1 : 0, 0);
            float reach = 0;
            foreach (var o in outline) reach = Math.Max(reach, o.Length());
            int hub = Vertex(root, Vector3.Up, new Vector2(0, 0.5f), c), prev = -1;
            for (int i = 0; i < outline.Length; i++)
            {
                var o = outline[i];
                int v = Vertex(root + new Vector3(o.X, 0, o.Y * side), Vector3.Up, new Vector2(o.Length() / reach, i / (outline.Length - 1f)), c);
                if (prev >= 0) Tri(hub, prev, v);
                prev = v;
            }
        }

        public ArrayMesh Build()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
            var m = new ArrayMesh();
            m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return m;
        }
    }

    private static readonly Color Body = new(0, 0, 0, 0), Marked = new(1, 0, 0, 0);

    private static Color LegColor(int side, float phase) => new(0.35f, 0.5f, side > 0 ? 1 : 0, phase);

    private static ArrayMesh BuildBeetle()
    {
        var b = new Sketch();
        b.Ball(new(-0.14f, 0.2f, 0), new(0.34f, 0.17f, 0.26f), Body, 12, 7);
        b.Ball(new(0.23f, 0.2f, 0), new(0.14f, 0.13f, 0.19f), Marked);
        b.Ball(new(0.4f, 0.17f, 0), new(0.1f, 0.08f, 0.11f), Body, 7, 4);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Limb(new(0.46f, 0.16f, side * 0.06f), new(0.62f, 0.13f, side * 0.05f), 0.022f, 0.006f, Marked);
            for (int k = 0; k < 3; k++)
            {
                float x = 0.24f - k * 0.2f, fan = 0.12f - k * 0.13f;
                var c = LegColor(side, (k + (side > 0 ? 1 : 0)) % 2 * 0.5f);
                var knee = new Vector3(x + fan * 0.6f, 0.27f, side * 0.4f);
                b.Limb(new(x, 0.14f, side * 0.15f), knee, 0.026f, 0.02f, c);
                b.Limb(knee, new(x + fan * 1.5f, 0, side * 0.58f), 0.02f, 0.006f, c);
            }
        }
        return b.Build();
    }

    private static ArrayMesh BuildMatron()
    {
        var b = new Sketch();
        b.Ball(new(-0.42f, 0.42f, 0), new(0.42f, 0.28f, 0.33f), Body, 18, 12);
        b.Ball(new(0.12f, 0.32f, 0), new(0.25f, 0.15f, 0.2f), Marked, 14, 8);
        b.Ball(new(0.42f, 0.31f, 0), new(0.15f, 0.12f, 0.13f), Body, 12, 7);
        // Gai lưng dọc bụng.
        for (int row = 0; row < 5; row++)
            for (int side = -1; side <= 1; side++)
            {
                float x = -0.12f - row * 0.15f, z = side * 0.15f, h = 0.68f - 0.055f * MathF.Abs(row - 1.5f) - 0.07f * MathF.Abs(side);
                b.Limb(new(x, h - 0.06f, z), new(x - 0.1f, h + 0.13f, z * 1.5f), 0.032f, 0.003f, Marked);
            }
        for (int side = -1; side <= 1; side += 2)
        {
            b.Limb(new(0.5f, 0.27f, side * 0.07f), new(0.64f, 0.2f, side * 0.11f), 0.045f, 0.034f, Marked);
            b.Limb(new(0.64f, 0.2f, side * 0.11f), new(0.66f, 0.02f, side * 0.04f), 0.034f, 0.003f, Body);
            for (int k = 0; k < 4; k++)
            {
                float fan = 0.62f - k * 0.42f, x = 0.26f - k * 0.1f;
                var c = LegColor(side, (k + (side > 0 ? 1 : 0)) % 2 * 0.5f);
                var knee = new Vector3(x + fan * 0.5f, 0.78f, side * 0.55f);
                var shin = new Vector3(x + fan * 0.95f, 0.4f, side * 0.88f);
                b.Limb(new(x, 0.32f, side * 0.13f), knee, 0.05f, 0.036f, c);
                b.Limb(knee, shin, 0.036f, 0.026f, c);
                b.Limb(shin, new(x + fan * 1.15f, 0, side * 1.02f), 0.026f, 0.004f, c);
            }
        }
        return b.Build();
    }

    private static ArrayMesh BuildTalon()
    {
        const int steps = 7;
        var b = new Sketch();
        Vector3 At(float k) => new(0.42f * k * k - 0.16f * MathF.Sin(k * MathF.PI), k, 0);
        for (int i = 0; i < steps; i++)
        {
            float k = i / (float)steps, e = (i + 1f) / steps;
            b.Limb(At(k), At(e), 0.12f * (1 - k) + 0.004f, 0.12f * (1 - e) + 0.004f, i % 3 == 0 ? Marked : Body);
        }
        return b.Build();
    }

    private static ArrayMesh BuildFly()
    {
        var b = new Sketch();
        b.Ball(new(-0.22f, 0.02f, 0), new(0.3f, 0.12f, 0.13f), Body);
        b.Ball(new(0.14f, 0.05f, 0), new(0.15f, 0.13f, 0.14f), Marked, 8, 5);
        b.Ball(new(0.33f, 0.03f, 0), new(0.09f, 0.08f, 0.1f), Body, 6, 4);
        b.Limb(new(-0.48f, 0.01f, 0), new(-0.66f, -0.05f, 0), 0.03f, 0.003f, Marked);
        var wing = new Vector2[] { new(0.06f, 0.08f), new(0.08f, 0.5f), new(-0.02f, 0.72f), new(-0.2f, 0.74f), new(-0.32f, 0.5f), new(-0.2f, 0.12f) };
        b.Wing(new(0.12f, 0.14f, 0), wing, 1, 0.6f);
        b.Wing(new(0.12f, 0.14f, 0), wing, -1, 0.6f);
        return b.Build();
    }

    private static ArrayMesh BuildMoth()
    {
        var b = new Sketch();
        b.Ball(new(-0.12f, 0, 0), new(0.28f, 0.07f, 0.08f), Body, 7, 5);
        b.Ball(new(0.17f, 0.01f, 0), new(0.11f, 0.09f, 0.1f), Marked, 7, 4);
        var fore = new Vector2[] { new(0.1f, 0.04f), new(0.34f, 0.42f), new(0.42f, 0.8f), new(0.28f, 0.9f), new(0.06f, 0.74f), new(-0.08f, 0.44f), new(-0.04f, 0.05f) };
        var hind = new Vector2[] { new(0.02f, 0.05f), new(-0.02f, 0.46f), new(-0.16f, 0.64f), new(-0.38f, 0.6f), new(-0.5f, 0.36f), new(-0.34f, 0.06f) };
        for (int side = -1; side <= 1; side += 2)
        {
            b.Wing(new(0.08f, 0.05f, 0), fore, side, 0);
            b.Wing(new(-0.02f, 0.03f, 0), hind, side, 0.5f);
            b.Limb(new(0.26f, 0.03f, side * 0.03f), new(0.46f, 0.1f, side * 0.17f), 0.012f, 0.004f, Marked);
        }
        return b.Build();
    }

    private static ArrayMesh BuildJoint()
    {
        var b = new Sketch();
        b.Ball(new(0, 0.2f, 0), new(0.56f, 0.2f, 0.36f), Body, 8, 5);
        for (int side = -1; side <= 1; side += 2)
        {
            var c = LegColor(side, side > 0 ? 0.5f : 0) with { R = 1 };
            var knee = new Vector3(-0.06f, 0.3f, side * 0.66f);
            b.Limb(new(0, 0.16f, side * 0.26f), knee, 0.07f, 0.05f, c);
            b.Limb(knee, new(-0.22f, 0, side * 0.98f), 0.05f, 0.012f, c);
        }
        return b.Build();
    }

    private static ArrayMesh BuildGrub()
    {
        var b = new Sketch();
        b.Ball(new(0, 0.42f, 0), new(0.55f, 0.42f, 0.46f), Body, 9, 6);
        return b.Build();
    }

    private static ArrayMesh BuildStrand()
    {
        const int rows = 10, seg = 5;
        var b = new Sketch();
        for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= seg; i++)
            {
                float w = MathF.Tau * i / seg;
                var n = new Vector3(MathF.Cos(w), 0, MathF.Sin(w));
                b.Vertex(n + Vector3.Up * (j / (float)rows), n, new Vector2(i / (float)seg, j / (float)rows), Body);
            }
        b.Grid(0, seg, rows);
        return b.Build();
    }

    private static ArrayMesh BuildShell()
    {
        const int rows = 18, seg = 28;
        var b = new Sketch();
        for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= seg; i++)
            {
                float th = MathF.PI * j / rows, ph = MathF.Tau * i / seg;
                var d = new Vector3(MathF.Sin(th) * MathF.Cos(ph), -MathF.Cos(th), MathF.Sin(th) * MathF.Sin(ph));
                b.Vertex(d, d, new Vector2(i / (float)seg, j / (float)rows), Body);
            }
        b.Grid(0, seg, rows);
        return b.Build();
    }

    private static ArrayMesh BuildClaw()
    {
        const int rows = 16;
        var b = new Sketch();
        for (int j = 0; j <= rows; j++)
        {
            float u = j / (float)rows, body = MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(u, 0.001f, 0.999f)), 0.75f);
            var at = new Vector3(0.17f * MathF.Sin(MathF.PI * u), u - 0.5f, 0);
            for (int k = 0; k <= 4; k++)
            {
                float w = MathF.Tau * k / 4;
                var n = new Vector3(MathF.Cos(w), 0, MathF.Sin(w));
                b.Vertex(at + new Vector3(n.X * 0.05f, 0, n.Z * 0.03f) * body, n, new Vector2(k / 4f, u), Body);
            }
        }
        b.Grid(0, 4, rows);
        return b.Build();
    }
}
