using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Lưới dựng bằng code cho vật có khối của ngũ hành (dùng với <see cref="SolidBatch"/> và <see cref="ElementShaders.Solid"/>).
/// Quy ước: cao 1 m, gốc ở đáy; UV.y = vị trí dọc thân 0..1; UV.x = khoảng cách tới đường tâm khi muốn thân "mọc" dần
/// (shader rút NORMAL·UV.x), 0 = khối cứng; COLOR.r = trọng số màu phụ. Mỗi lưới dựng một lần rồi dùng chung.
/// </summary>
public static class ElementMeshes
{
    private static ArrayMesh? _sword, _spike, _rock, _vine, _leaf, _grass, _link, _root, _arch, _crescent, _stroke, _drop, _tube, _crater;

    /// <summary>Kiếm cắm mũi xuống: lưỡi tiết diện thoi, chắn tay, cán, chuôi.</summary>
    public static ArrayMesh Sword => _sword ??= BuildSword();
    /// <summary>Gai đá sáu mặt gồ ghề, nhọn đầu.</summary>
    public static ArrayMesh Spike => _spike ??= BuildFaceted(17, 6, (0f, 0.24f), (0.3f, 0.2f), (0.68f, 0.11f), (1f, 0f));
    /// <summary>Hòn đá nhỏ (tâm ở gốc).</summary>
    public static ArrayMesh Rock => _rock ??= BuildFaceted(29, 6, (-0.5f, 0f), (-0.28f, 0.42f), (0.2f, 0.46f), (0.5f, 0f));
    /// <summary>Dây leo cong móc ở ngọn, có lá mọc dọc thân; mọc dần theo INSTANCE_CUSTOM.b.</summary>
    public static ArrayMesh Vine => _vine ??= BuildStem(HookLine(22), 0.075f, thorns: false, 37);
    /// <summary>Một chiếc lá gập nhẹ ở gân giữa (tâm ở gốc, dài 1 m).</summary>
    public static ArrayMesh Leaf => _leaf ??= BuildLeaf();
    /// <summary>Bụi cỏ năm ngọn.</summary>
    public static ArrayMesh Grass => _grass ??= BuildGrass();
    /// <summary>Mắt xích bầu dục, dài 2 m theo trục Z (tâm ở gốc).</summary>
    public static ArrayMesh Link => _link ??= BuildLink();

    /// <summary>Rễ gai to, cong móc như <see cref="Vine"/> nhưng không lá.</summary>
    public static ArrayMesh Root => _root ??= BuildStem(HookLine(22), 0.105f, thorns: true, 41);
    /// <summary>Cành leo uốn vòm, hai đầu cắm đất tại x = ±1, cao 0.75 m, có lá.</summary>
    public static ArrayMesh Arch => _arch ??= BuildStem(ArchLine(24), 0.06f, thorns: false, 43);
    /// <summary>Lưỡi liềm nằm trong mặt XZ, mũi tiến là +X tại gốc, sải 1.8 m; UV.x dọc cung, UV.y = 1 ở mép trước.</summary>
    public static ArrayMesh Crescent => _crescent ??= BuildCrescent();
    /// <summary>Hai tấm bắt chéo dọc +X (x từ -1 đến 0, rộng 1 m) cho nét bút; UV.x = 1 ở đầu nét.</summary>
    public static ArrayMesh Stroke => _stroke ??= BuildStroke();
    /// <summary>Giọt nước tròn đường kính 1 m.</summary>
    public static ArrayMesh Drop => _drop ??= BuildDrop();

    /// <summary>Ống hở hai đầu bán kính 1, cao 1; UV.x quanh trục, UV.y dọc trục. Shader tự nắn thành cột lửa hay vương miện nước.</summary>
    public static ArrayMesh Tube => _tube ??= BuildTube();
    /// <summary>Hố lõm bán kính miệng 1 m, miệng gồ cao 0.3 m, chân ngoài chìm dưới đất; lòng nằm sát mặt đất vì không khoét được địa hình.</summary>
    public static ArrayMesh Crater => _crater ??= BuildCrater();

    private sealed class Builder
    {
        private readonly List<Vector3> _v = new(), _n = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<Color> _c = new();

        public void Vertex(Vector3 p, Vector3 n, float along, float tube = 0, float alt = 0)
        {
            _v.Add(p); _n.Add(n); _uv.Add(new Vector2(tube, along)); _c.Add(new Color(alt, 0, 0));
        }

        /// <summary>Tam giác phẳng (mỗi đỉnh một pháp tuyến chung) hướng ra xa điểm trong khối.</summary>
        public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, float alongA, float alongB, float alongC, float alt = 0)
        {
            var n = (b - a).Cross(c - a);
            if (n.LengthSquared() < 1e-12f) return;
            n = n.Normalized();
            if (n.Dot((a + b + c) / 3 - inside) < 0) n = -n;
            Vertex(a, n, alongA, 0, alt); Vertex(b, n, alongB, 0, alt); Vertex(c, n, alongC, 0, alt);
        }

        public ArrayMesh Build()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
            var m = new ArrayMesh();
            m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return m;
        }
    }

    private static ArrayMesh BuildSword()
    {
        // (cao, nửa rộng, nửa dày, màu phụ của đoạn phía trên)
        var s = new (float Y, float W, float T, float Alt)[]
        {
            (0, 0, 0, 0), (0.11f, 0.05f, 0.012f, 0), (0.7f, 0.06f, 0.017f, 1), (0.71f, 0.16f, 0.035f, 1), (0.75f, 0.15f, 0.035f, 1),
            (0.76f, 0.022f, 0.022f, 1), (0.92f, 0.02f, 0.02f, 1), (0.93f, 0.042f, 0.042f, 1), (0.98f, 0.034f, 0.034f, 1), (1f, 0, 0, 1),
        };
        var b = new Builder();
        for (int i = 0; i + 1 < s.Length; i++)
        {
            var (lo, hi) = (s[i], s[i + 1]);
            var inside = new Vector3(0, (lo.Y + hi.Y) / 2, 0);
            for (int k = 0; k < 4; k++)
            {
                Vector3 P((float Y, float W, float T, float Alt) q, int c) => (c % 4) switch
                {
                    0 => new Vector3(q.W, q.Y, 0), 1 => new Vector3(0, q.Y, q.T), 2 => new Vector3(-q.W, q.Y, 0), _ => new Vector3(0, q.Y, -q.T),
                };
                b.Flat(P(lo, k), P(lo, k + 1), P(hi, k), inside, lo.Y, lo.Y, hi.Y, lo.Alt);
                b.Flat(P(lo, k + 1), P(hi, k + 1), P(hi, k), inside, lo.Y, hi.Y, hi.Y, lo.Alt);
            }
        }
        return b.Build();
    }

    /// <summary>Khối nhiều mặt từ các vòng (cao, bán kính), mỗi đỉnh lệch ngẫu nhiên tới 30% bán kính.</summary>
    private static ArrayMesh BuildFaceted(uint seed, int sides, params (float Y, float R)[] rings)
    {
        var rng = new VfxStream(seed, 1);
        var p = new Vector3[rings.Length, sides];
        for (int i = 0; i < rings.Length; i++)
        {
            float cx = (rng.Next() - 0.5f) * 0.12f, cz = (rng.Next() - 0.5f) * 0.12f;
            for (int k = 0; k < sides; k++)
            {
                float a = (k + (rng.Next() - 0.5f) * 0.5f) * MathF.Tau / sides, r = rings[i].R * (0.7f + 0.6f * rng.Next());
                float dy = rings[i].R > 0 && i > 0 ? (rng.Next() - 0.5f) * 0.12f : 0;
                p[i, k] = new Vector3(cx + MathF.Cos(a) * r, rings[i].Y + dy, cz + MathF.Sin(a) * r);
            }
        }
        var b = new Builder();
        for (int i = 0; i + 1 < rings.Length; i++)
            for (int k = 0; k < sides; k++)
            {
                int q = (k + 1) % sides;
                var inside = new Vector3(0, (rings[i].Y + rings[i + 1].Y) / 2, 0);
                float alt = rng.Next();
                b.Flat(p[i, k], p[i, q], p[i + 1, k], inside, rings[i].Y, rings[i].Y, rings[i + 1].Y, alt);
                b.Flat(p[i, q], p[i + 1, q], p[i + 1, k], inside, rings[i].Y, rings[i + 1].Y, rings[i + 1].Y, alt);
            }
        return b.Build();
    }

    /// <summary>Đường tâm đi lên rồi cuộn móc về phía +X ở ngọn; hơi lượn theo Z cho đỡ phẳng.</summary>
    private static Vector3[] HookLine(int segments)
    {
        const float length = 1.55f;
        var centre = new Vector3[segments + 1];
        for (int i = 0; i < segments; i++)
        {
            float s = i / (float)segments, heading = MathF.PI * (0.56f - 1.5f * MathF.Pow(s, 2.4f));
            centre[i + 1] = centre[i] + new Vector3(MathF.Cos(heading), MathF.Sin(heading), 0.35f * MathF.Cos(s * 9)).Normalized() * (length / segments);
        }
        return centre;
    }

    private static Vector3[] ArchLine(int segments)
    {
        var centre = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float s = i / (float)segments, a = MathF.PI * (1 - s);
            centre[i] = new Vector3(MathF.Cos(a), 0.75f * MathF.Sin(a) + 0.07f * MathF.Sin(s * 14), 0.16f * MathF.Sin(s * 8));
        }
        return centre;
    }

    /// <summary>Thân ống thuôn dần theo đường tâm, mọc dần theo INSTANCE_CUSTOM.b, có lá hoặc gai dọc thân.</summary>
    private static ArrayMesh BuildStem(Vector3[] centre, float thick, bool thorns, uint seed)
    {
        const int sides = 7;
        int segments = centre.Length - 1;
        var rng = new VfxStream(seed, 1);
        var knots = new float[segments + 1];
        for (int i = 0; i <= segments; i++) knots[i] = 0.82f + 0.4f * rng.Next();
        Vector3 Axis(int i) => (i < segments ? centre[i + 1] - centre[i] : centre[i] - centre[i - 1]).Normalized();
        Vector3 Dir(int i, float a)
        {
            var axis = Axis(i);
            var side = new Vector3(-axis.Y, axis.X, 0).Normalized();
            return side * MathF.Cos(a) + axis.Cross(side) * MathF.Sin(a);
        }
        float R(int i) => thick * knots[i] * (1 - 0.88f * MathF.Pow(i / (float)segments, 1.3f));
        var b = new Builder();
        void V(int i, int k) { var n = Dir(i, k * MathF.Tau / sides); b.Vertex(centre[i] + n * R(i), n, i / (float)segments, R(i), thorns ? 0.4f * (k % 2) : 0); }
        for (int i = 0; i < segments; i++)
            for (int k = 0; k < sides; k++)
            {
                V(i, k); V(i, k + 1); V(i + 1, k);
                V(i, k + 1); V(i + 1, k + 1); V(i + 1, k);
            }
        // Lá / gai theo góc vàng dọc thân; co về thân khi chưa mọc tới (UV.x = khoảng cách tới gốc cuống).
        for (int i = 2; i < segments; i++)
        {
            float s = i / (float)segments, size = (thorns ? 0.17f : 0.27f) * (1 - 0.4f * s) * (0.75f + 0.5f * rng.Next());
            var axis = Axis(i);
            var o = Dir(i, i * 2.39996f);
            var across = axis.Cross(o).Normalized() * size * (thorns ? 0.13f : 0.32f);
            var root = centre[i];
            void L(Vector3 p) { var n = p - root; float l = n.Length(); b.Vertex(p, l > 1e-5f ? n / l : o, s, l, 1); }
            if (thorns)
            {
                var spike = root + o * size + axis * size * 0.4f;
                foreach (var w in new[] { across, axis * size * 0.13f }) { L(root + w); L(spike); L(root - w); }
                continue;
            }
            var mid = root + o * size * 0.5f + axis * size * 0.22f;
            var tip = root + o * size;
            L(root); L(mid + across); L(tip);
            L(root); L(tip); L(mid - across);
        }
        return b.Build();
    }

    private static ArrayMesh BuildCrescent()
    {
        const int segments = 32;
        var b = new Builder();
        void V(int i, bool front)
        {
            float s = i / (float)segments, a = (s - 0.5f) * 2.7f, horn = MathF.Pow(MathF.Max(0, MathF.Sin(s * MathF.PI)), 0.6f);
            float r = front ? 1 : 1 - 0.42f * horn;
            // Mép sau trũng xuống nên lưỡi có bề dày, nhìn ngang không thành một đường chỉ.
            b.Vertex(new Vector3(MathF.Cos(a) * r - 1, front ? 0 : -0.16f * horn, MathF.Sin(a) * r), Vector3.Up, front ? 1 : 0, s);
        }
        for (int i = 0; i < segments; i++)
        {
            V(i, false); V(i, true); V(i + 1, false);
            V(i, true); V(i + 1, true); V(i + 1, false);
        }
        return b.Build();
    }

    private static ArrayMesh BuildTube()
    {
        const int sides = 40, rings = 10;
        var b = new Builder();
        void V(int k, int i)
        {
            float u = k / (float)sides, a = u * MathF.Tau, h = i / (float)rings;
            var n = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            b.Vertex(n + Vector3.Up * h, n, h, u);
        }
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < sides; k++)
            {
                V(k, i); V(k + 1, i); V(k, i + 1);
                V(k + 1, i); V(k + 1, i + 1); V(k, i + 1);
            }
        return b.Build();
    }

    /// <summary>Các vòng bán kính và độ cao theo craterSurface.js của Eteru (Apache-2.0), nâng đáy lên ngang mặt đất.</summary>
    private static ArrayMesh BuildCrater()
    {
        const int sections = 30;
        float[] radii = { 0, 0.21f, 0.43f, 0.61f, 0.754f, 0.97f, 1.09f, 1.29f };
        float[] heights = { 0.07f, 0.075f, 0.085f, 0.11f, 0.17f, 0.30f, 0.17f, -0.12f };
        float[] rough = { 0, 0.01f, 0.03f, 0.06f, 0.07f, 0.17f, 0.09f, 0.05f };
        var rng = new VLKT.Core.VfxStream(53, 38);
        var ring = new Vector3[radii.Length, sections];
        var contour = new float[sections];
        var bank = new float[sections]; // miệng hố chỗ cao chỗ sụt, không thành vành đều
        for (int i = 0; i < sections; i++)
        {
            float a = i * MathF.Tau / sections;
            bank[i] = 0.5f + 0.5f * MathF.Sin(2 * a + 0.6f) * MathF.Cos(3 * a);
            contour[i] = 1 + 0.11f * MathF.Sin(3 * a) + 0.08f * MathF.Cos(5 * a + 1) + (rng.Next() - 0.5f) * 0.2f;
        }
        for (int j = 0; j < radii.Length; j++)
            for (int i = 0; i < sections; i++)
            {
                float a = MathF.Tau * (i + (rng.Next() - 0.5f) * 0.49f) / sections, r = radii[j] * contour[i];
                ring[j, i] = new Vector3(MathF.Cos(a) * r, heights[j] * (j is < 4 or 7 ? 1 : 0.35f + 0.95f * bank[i]) + (rng.Next() - 0.5f) * rough[j], MathF.Sin(a) * r);
            }
        var b = new Builder();
        var below = new Vector3(0, -20, 0);
        for (int j = 1; j < radii.Length; j++)
            for (int i = 0; i < sections; i++)
            {
                int k = (i + 1) % sections;
                b.Flat(ring[j - 1, i], ring[j - 1, k], ring[j, i], below, 0, 0, 0);
                b.Flat(ring[j, i], ring[j - 1, k], ring[j, k], below, 0, 0, 0);
            }
        return b.Build();
    }
    private static ArrayMesh BuildStroke()
    {
        var b = new Builder();
        foreach (var w in new[] { new Vector3(0, 0.5f, 0), new Vector3(0, 0, 0.5f) })
        {
            var n = w.Cross(Vector3.Right).Normalized();
            void V(float x, float side) => b.Vertex(Vector3.Right * (x - 1) + w * side, n, 0.5f + 0.5f * side, x);
            V(0, -1); V(1, -1); V(1, 1);
            V(0, -1); V(1, 1); V(0, 1);
        }
        return b.Build();
    }

    private static ArrayMesh BuildDrop()
    {
        const int rings = 5, sides = 8;
        var b = new Builder();
        void V(int i, int k)
        {
            float p = i * MathF.PI / rings, a = k * MathF.Tau / sides;
            var n = new Vector3(MathF.Sin(p) * MathF.Cos(a), MathF.Cos(p), MathF.Sin(p) * MathF.Sin(a));
            b.Vertex(n * 0.5f, n, 0.5f);
        }
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < sides; k++)
            {
                V(i, k); V(i, k + 1); V(i + 1, k);
                V(i, k + 1); V(i + 1, k + 1); V(i + 1, k);
            }
        return b.Build();
    }
    private static ArrayMesh BuildLeaf()
    {
        var b = new Builder();
        Vector3 back = new(-0.5f, 0, 0), tip = new(0.5f, 0, 0), rib = new(0.02f, -0.07f, 0);
        foreach (int s in new[] { 1, -1 })
        {
            Vector3 e1 = new(-0.18f, 0.04f, 0.2f * s), e2 = new(0.2f, 0.03f, 0.15f * s);
            var n = new Vector3(0, 1, -0.45f * s).Normalized();
            foreach (var p in new[] { back, e1, rib, rib, e1, e2, rib, e2, tip }) b.Vertex(p, n, p.X + 0.5f, 0, p.Z == 0 ? 0 : 1);
        }
        return b.Build();
    }

    private static ArrayMesh BuildGrass()
    {
        var b = new Builder();
        var rng = new VfxStream(41, 1);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 2.39996f, h = 0.6f + 0.4f * rng.Next(), lean = 0.18f + 0.3f * rng.Next();
            var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            var w = new Vector3(-o.Z, 0, o.X) * 0.045f;
            var root = o * 0.07f;
            var mid = root + o * lean * 0.35f + Vector3.Up * h * 0.6f;
            var tip = root + o * lean + Vector3.Up * h;
            var n = (o * 0.4f + Vector3.Up).Normalized();
            void G(Vector3 p, float alt) => b.Vertex(p, n, p.Y, 0, alt);
            G(root - w, 0); G(root + w, 0); G(mid + w * 0.7f, 0.5f);
            G(root - w, 0); G(mid + w * 0.7f, 0.5f); G(mid - w * 0.7f, 0.5f);
            G(mid - w * 0.7f, 0.5f); G(mid + w * 0.7f, 0.5f); G(tip, 1);
        }
        return b.Build();
    }

    private static ArrayMesh BuildLink()
    {
        const int ring = 18, sides = 6;
        const float wire = 0.17f;
        var b = new Builder();
        void V(int i, int k)
        {
            float a = i * MathF.Tau / ring, c = k * MathF.Tau / sides;
            var centre = new Vector3(MathF.Cos(a) * 0.45f, 0, MathF.Sin(a) * 0.83f);
            var o = new Vector3(MathF.Cos(a) * 0.83f, 0, MathF.Sin(a) * 0.45f).Normalized();
            var n = o * MathF.Cos(c) + Vector3.Up * MathF.Sin(c);
            b.Vertex(centre + n * wire, n, 0.5f);
        }
        for (int i = 0; i < ring; i++)
            for (int k = 0; k < sides; k++)
            {
                V(i, k); V(i, k + 1); V(i + 1, k);
                V(i, k + 1); V(i + 1, k + 1); V(i + 1, k);
            }
        return b.Build();
    }
}
