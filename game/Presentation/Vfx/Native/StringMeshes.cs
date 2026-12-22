using System;
using System.Collections.Generic;
using Godot;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Lưới cho nhóm tiếng đàn hoá nước, dựng một lần rồi dùng chung.</summary>
public static class StringMeshes
{
    private static ArrayMesh? _blade, _breaker;

    /// <summary>Lưỡi liềm rộng đúng 1 m theo Z, mũi tại gốc hướng +X; có sống lưng cao 1 (nhân với tỉ lệ Y).</summary>
    public static ArrayMesh Blade => _blade ??= Grid(34, 7, BladeAt);
    /// <summary>Đoạn sóng rộng 1 m theo Z, cao 1, mép cuộn về +X; UV.y = 1 ở mép cuộn.</summary>
    public static ArrayMesh Breaker => _breaker ??= Grid(20, 12, BreakerAt);

    private static Vector3 BladeAt(float s, float v)
    {
        float z = s - 0.5f, k = 2 * z, horn = MathF.Pow(MathF.Max(0, MathF.Sin(s * MathF.PI)), 0.8f);
        float lead = 1 - MathF.Sqrt(MathF.Max(0, 1 - 0.92f * k * k)), chord = 0.62f * horn;
        return new Vector3(-lead - chord * (1 - v), horn * MathF.Sin(MathF.PI * MathF.Pow(v, 1.6f)), z);
    }

    private static Vector3 BreakerAt(float s, float v)
    {
        float horn = MathF.Pow(MathF.Max(0, MathF.Sin(s * MathF.PI)), 0.5f), a = v * 3.5f;
        // Lưng thoải, ngọn cuộn về trước.
        float x = v < 0.55f ? -0.75f + 1.05f * v : -0.17f + 0.42f * MathF.Sin((v - 0.55f) * 3.4f), y = MathF.Sin(MathF.Min(a, 2.55f));
        return new Vector3(x * (0.6f + 0.4f * horn), y * horn, s - 0.5f);
    }

    private static ArrayMesh Grid(int across, int along, Func<float, float, Vector3> at)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        AddGrid(st, across, along, at, Colors.White);
        st.GenerateNormals();
        return st.Commit();
    }

    private static void AddGrid(SurfaceTool st, int nu, int nv, Func<float, float, Vector3> at, Color color)
    {
        void V(int i, int j)
        {
            float u = i / (float)nu, v = j / (float)nv;
            st.SetColor(color); st.SetUV(new Vector2(u, v)); st.AddVertex(at(u, v));
        }
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                V(i, j); V(i + 1, j); V(i, j + 1);
                V(i + 1, j); V(i + 1, j + 1); V(i, j + 1);
            }
    }
}
