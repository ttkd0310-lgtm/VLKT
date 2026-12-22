using System;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Lưới cho khí kình của khúc đàn: dải cung khí, cùng cánh hoa và lông vũ bay kèm (+X = mũi, +Y = lưng).</summary>
public static class SongMeshes
{
    private static ArrayMesh? _petal, _feather, _arc, _dome;

    /// <summary>Cánh hoa dài 1 m, khum lòng máng, mũi hơi khuyết.</summary>
    public static ArrayMesh Petal => _petal ??= Build(st => Sheet(st, 6, 8, PetalAt, (_, v) => new Color(0, Smooth(v, 0.55f, 1), 0)));
    /// <summary>Lông vũ dài 1 m, cong nhẹ.</summary>
    public static ArrayMesh Feather => _feather ??= Build(st => Sheet(st, 6, 12, FeatherAt, (_, v) => new Color(0, Smooth(v, 0.6f, 1), 0)));
    /// <summary>Dải cung khí: UV.x dọc cung (1 = đầu quét), UV.y từ đuôi vào mép sắc; shader tự uốn theo góc cung.</summary>
    public static ArrayMesh Arc => _arc ??= Build(st => Sheet(st, 40, 5, (u, v) => new Vector3(u, v, 0), (_, _) => Colors.White));

    /// <summary>Nửa quả cầu bán kính 1, đáy ở mặt đất: UV.x quanh vòng, UV.y từ chân lên đỉnh.</summary>
    public static ArrayMesh Dome => _dome ??= Build(st => Sheet(st, 64, 14, DomeAt, (_, _) => Colors.White));

    private static Vector3 DomeAt(float u, float v)
    {
        float a = u * MathF.Tau, b = v * MathF.PI / 2;
        return new Vector3(MathF.Cos(a) * MathF.Cos(b), MathF.Sin(b), MathF.Sin(a) * MathF.Cos(b));
    }

    private static float Smooth(float x, float a, float b) { float k = Math.Clamp((x - a) / (b - a), 0, 1); return k * k * (3 - 2 * k); }

    private static Vector3 PetalAt(float u, float v)
    {
        float k = u * 2 - 1, half = 0.36f * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * MathF.Pow(v * 0.93f + 0.02f, 1.35f))), 0.75f);
        return new Vector3(v - 0.07f * (1 - k * k) * Smooth(v, 0.7f, 1), 0.34f * half * k * k + 0.16f * v * v, k * half);
    }

    private static Vector3 FeatherAt(float u, float v)
    {
        float k = u * 2 - 1, half = 0.115f * MathF.Pow(MathF.Max(0, MathF.Sin(MathF.PI * MathF.Pow(v * 0.97f + 0.02f, 0.8f))), 0.6f) * Smooth(v, 0.08f, 0.3f) + 0.006f;
        return new Vector3(v - 0.05f * MathF.Abs(k), 0.10f * MathF.Sin(v * MathF.PI) - 0.25f * half * k * k, k * half);
    }

    private static ArrayMesh Build(Action<SurfaceTool> fill)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        fill(st);
        st.GenerateNormals();
        return st.Commit();
    }

    private static void Sheet(SurfaceTool st, int nu, int nv, Func<float, float, Vector3> at, Func<float, float, Color> colour)
    {
        void V(int i, int j)
        {
            float u = i / (float)nu, v = j / (float)nv;
            st.SetColor(colour(u, v)); st.SetUV(new Vector2(u, v)); st.AddVertex(at(u, v));
        }
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                V(i, j); V(i + 1, j); V(i, j + 1);
                V(i + 1, j); V(i + 1, j + 1); V(i, j + 1);
            }
    }
}
