using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using VLKT.Core;

namespace VLKT.World;

public sealed class TerrainMeta
{
    public int Width { get; set; }
    public int Height { get; set; }
    public int CellsX { get; set; }
    public int CellsY { get; set; }
    public float TileSize { get; set; }
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public string[] GroundTiles { get; set; } = Array.Empty<string>();
    public string[] CliffTiles { get; set; } = Array.Empty<string>();
}

/// <summary>
/// Reads extracted data/raw/terrain.json + terrain.bin + shadow.bin and builds
/// 32x32 cell terrain chunks (including WC3 cliff steps, ramps, vertex tile weights, and water mesh).
/// Coordinate mapping: 1 WC3 tile (128 units) = 2.0 Godot meters (scale = 1/64).
/// </summary>
public sealed class TerrainData
{
    public const float Wc3ToGodotScale = 1.0f / 64.0f;
    public const float MetersPerTile = 2.0f;

    public TerrainMeta Meta { get; }
    public float[] GroundHeight { get; }
    public float[] WaterLevel { get; }
    public byte[] GroundTexture { get; }
    public byte[] GroundVariation { get; }
    public byte[] CliffTexture { get; }
    public byte[] LayerHeight { get; }
    public byte[] Flags { get; }
    public byte[]? ShadowMap { get; }

    private TerrainData(
        TerrainMeta meta,
        float[] groundHeight,
        float[] waterLevel,
        byte[] groundTexture,
        byte[] groundVariation,
        byte[] cliffTexture,
        byte[] layerHeight,
        byte[] flags,
        byte[]? shadowMap)
    {
        Meta = meta;
        GroundHeight = groundHeight;
        WaterLevel = waterLevel;
        GroundTexture = groundTexture;
        GroundVariation = groundVariation;
        CliffTexture = cliffTexture;
        LayerHeight = layerHeight;
        Flags = flags;
        ShadowMap = shadowMap;
    }

    private TerrainData(TerrainMeta meta, TerrainLayers t)
        : this(meta, t.GroundHeight, t.WaterLevel, t.GroundTexture, t.GroundVariation, t.CliffTexture, t.LayerHeight, t.Flags, t.ShadowMap)
        => Layers = t;

    /// <summary>Các lớp địa hình của bố cục liền mạch; null khi chạy map gốc.</summary>
    public TerrainLayers? Layers { get; }

    public static TerrainData LoadFromRaw(string rawDir)
    {
        var jsonPath = Path.Combine(rawDir, "terrain.json");
        var binPath = Path.Combine(rawDir, "terrain.bin");
        var shdPath = Path.Combine(rawDir, "shadow.bin");

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var meta = JsonSerializer.Deserialize<TerrainMeta>(File.ReadAllText(jsonPath), opts)
                   ?? throw new InvalidDataException("Failed to deserialize terrain.json");

        int total = meta.Width * meta.Height;
        byte[] raw = File.ReadAllBytes(binPath);
        int offset = 0;

        float[] gh = new float[total];
        Buffer.BlockCopy(raw, offset, gh, 0, total * 4);
        offset += total * 4;

        float[] wl = new float[total];
        Buffer.BlockCopy(raw, offset, wl, 0, total * 4);
        offset += total * 4;

        byte[] gt = new byte[total];
        Buffer.BlockCopy(raw, offset, gt, 0, total);
        offset += total;

        byte[] gv = new byte[total];
        Buffer.BlockCopy(raw, offset, gv, 0, total);
        offset += total;

        byte[] ct = new byte[total];
        Buffer.BlockCopy(raw, offset, ct, 0, total);
        offset += total;

        byte[] lh = new byte[total];
        Buffer.BlockCopy(raw, offset, lh, 0, total);
        offset += total;

        byte[] fl = new byte[total];
        Buffer.BlockCopy(raw, offset, fl, 0, total);

        byte[]? shd = File.Exists(shdPath) ? File.ReadAllBytes(shdPath) : null;
        if (WorldLayout.Active is { } layout)
        {
            var built = SeamlessTerrain.Build(new TerrainLayers
            {
                CellsX = meta.CellsX, CellsY = meta.CellsY, GroundHeight = gh, WaterLevel = wl, GroundTexture = gt,
                GroundVariation = gv, CliffTexture = ct, LayerHeight = lh, Flags = fl, ShadowMap = shd,
            }, layout, meta.GroundTiles);
            (meta.Width, meta.Height, meta.CellsX, meta.CellsY) = (built.Width, built.Height, built.CellsX, built.CellsY);
            return new TerrainData(meta, built);
        }
        return new TerrainData(meta, gh, wl, gt, gv, ct, lh, fl, shd);
    }

    public Vector3 Wc3ToGodot(float wc3X, float wc3Y, float wc3Z = 0f)
    {
        return new Vector3(wc3X * Wc3ToGodotScale, wc3Z * Wc3ToGodotScale, -wc3Y * Wc3ToGodotScale);
    }

    public Vector3 CornerToGodot(int cx, int cy)
    {
        int idx = cy * Meta.Width + cx;
        float wx = Meta.OffsetX + cx * Meta.TileSize;
        float wy = Meta.OffsetY + cy * Meta.TileSize;
        float wz = GroundHeight[idx];
        return new Vector3(wx * Wc3ToGodotScale, wz * Wc3ToGodotScale, -wy * Wc3ToGodotScale);
    }

    public float SampleHeightAtWorld(float gx, float gz)
    {
        float wx = gx / Wc3ToGodotScale;
        float wy = -gz / Wc3ToGodotScale;
        float fx = (wx - Meta.OffsetX) / Meta.TileSize;
        float fy = (wy - Meta.OffsetY) / Meta.TileSize;
        int x0 = Math.Clamp((int)MathF.Floor(fx), 0, Meta.Width - 2);
        int y0 = Math.Clamp((int)MathF.Floor(fy), 0, Meta.Height - 2);
        float tx = Math.Clamp(fx - x0, 0f, 1f);
        float ty = Math.Clamp(fy - y0, 0f, 1f);

        float h00 = GroundHeight[y0 * Meta.Width + x0];
        float h10 = GroundHeight[y0 * Meta.Width + x0 + 1];
        float h01 = GroundHeight[(y0 + 1) * Meta.Width + x0];
        float h11 = GroundHeight[(y0 + 1) * Meta.Width + x0 + 1];
        float h0 = h00 + (h10 - h00) * tx;
        float h1 = h01 + (h11 - h01) * tx;
        float groundY = (h0 + (h1 - h0) * ty) * Wc3ToGodotScale;

        // Khi đi qua cầu/sàn bắc qua hồ nước, đáy hồ bên dưới thấp hơn mặt cầu (vd gh=-256, wl=-217.6, mặt cầu/đảo=-205).
        // Nhân vật chỉ đi được vào ô nước khi có cầu đi bộ, nên nâng độ cao tối thiểu lên mặt cầu (wl + 0.20m) để không bị chìm dưới cầu!
        int cellIdx = y0 * Meta.Width + x0;
        if ((Flags[cellIdx] & 4) != 0)
        {
            float waterY = WaterLevel[cellIdx] * Wc3ToGodotScale;
            if (waterY > groundY + 0.15f)
                return MathF.Max(groundY, waterY + 0.20f);
        }
        return groundY;
    }

    /// <summary>Kiểm tra ô địa hình tại tọa độ WC3 (wx, wy) có cờ biên đen (boundary/camera-bound) hay không.</summary>
    public bool IsBoundaryAtWc3(float wx, float wy)
    {
        int cx = Math.Clamp((int)MathF.Floor((wx - Meta.OffsetX) / Meta.TileSize), 0, Meta.Width - 1);
        int cy = Math.Clamp((int)MathF.Floor((wy - Meta.OffsetY) / Meta.TileSize), 0, Meta.Height - 1);
        return (Flags[cy * Meta.Width + cx] & 24) != 0;
    }
}

public static class TerrainChunkBuilder
{
    public const int ChunkCells = 32;

    private static readonly Color[] TilePalette =
    {
        new(0.47f, 0.40f, 0.29f), new(0.55f, 0.48f, 0.36f), new(0.37f, 0.46f, 0.27f), new(0.45f, 0.43f, 0.39f),
        new(0.30f, 0.48f, 0.21f), new(0.24f, 0.41f, 0.19f), new(0.76f, 0.80f, 0.84f), new(0.42f, 0.41f, 0.38f),
        new(0.51f, 0.49f, 0.45f), new(0.61f, 0.54f, 0.41f), new(0.69f, 0.63f, 0.45f), new(0.55f, 0.52f, 0.44f),
        new(0.38f, 0.43f, 0.29f), new(0.44f, 0.40f, 0.37f), new(0.63f, 0.67f, 0.71f), new(0.49f, 0.46f, 0.42f)
    };

    /// <summary>
    /// Water quad only when water flag is set AND water is genuinely deeper than shallow/raised stone docks
    /// (trong WC3, sàn đá Liên Hoàn Sào có gh=-224, wl=-217.6 -> chênh 0.10m không phải mặt hồ; mặt hồ thật gh=-256 -> chênh 0.60m)
    /// </summary>
    private static bool IsDeepWater(TerrainData data, int cx, int cy)
    {
        if (cx < 0 || cy < 0 || cx >= data.Meta.CellsX || cy >= data.Meta.CellsY) return false;
        int i = cy * data.Meta.Width + cx, up = i + data.Meta.Width;
        if (((data.Flags[i] | data.Flags[i + 1] | data.Flags[up] | data.Flags[up + 1]) & 4) == 0) return false;
        float depth = data.WaterLevel[i] - data.GroundHeight[i] + (data.WaterLevel[i + 1] - data.GroundHeight[i + 1])
            + (data.WaterLevel[up] - data.GroundHeight[up]) + (data.WaterLevel[up + 1] - data.GroundHeight[up + 1]);
        return depth * 0.25f * TerrainData.Wc3ToGodotScale > 0.22f;
    }

    /// <summary>
    /// Mặt nước kéo thêm một ô vào bờ dốc, để đường mép nước là chỗ mặt đất cắt mặt nước chứ không phải cạnh ô vuông.
    /// Null nếu ô không phải bờ (sàn đá phẳng ngập nông vẫn không có nước).
    /// </summary>
    private static float? BankWaterLevel(TerrainData data, int cx, int cy)
    {
        int i = cy * data.Meta.Width + cx, up = i + data.Meta.Width;
        float a = data.GroundHeight[i], b = data.GroundHeight[i + 1], c = data.GroundHeight[up], d = data.GroundHeight[up + 1];
        float low = MathF.Min(MathF.Min(a, b), MathF.Min(c, d)), high = MathF.Max(MathF.Max(a, b), MathF.Max(c, d));
        if (high - low < 2f) return null;
        for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (IsDeepWater(data, x, y))
                {
                    float level = data.WaterLevel[y * data.Meta.Width + x];
                    if (low < level) return level * TerrainData.Wc3ToGodotScale;
                }
        return null;
    }

    /// <summary>
    /// Mảng đỉnh của một chunk địa hình 32x32 ô (mặt đất, vách, dốc) và của mặt nước nếu có. Chỉ tính toán, chưa đụng tới trình vẽ,
    /// nên gọi được từ luồng khác.
    /// </summary>
    public static (Godot.Collections.Array terrain, Godot.Collections.Array? water) BuildChunkArrays(
        TerrainData data,
        int startCellX,
        int startCellY,
        int cellsX = ChunkCells,
        int cellsY = ChunkCells)
    {
        int endX = Math.Min(startCellX + cellsX, data.Meta.CellsX);
        int endY = Math.Min(startCellY + cellsY, data.Meta.CellsY);

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var waterSt = new SurfaceTool();
        waterSt.Begin(Mesh.PrimitiveType.Triangles);
        bool hasWater = false;

        int w = data.Meta.Width;
        int shdW = data.Meta.CellsX * 4;

        for (int cy = startCellY; cy < endY; cy++)
        {
            for (int cx = startCellX; cx < endX; cx++)
            {
                int i00 = cy * w + cx;
                int i10 = cy * w + (cx + 1);
                int i01 = (cy + 1) * w + cx;
                int i11 = (cy + 1) * w + (cx + 1);

                Vector3 p00 = data.CornerToGodot(cx, cy);
                Vector3 p10 = data.CornerToGodot(cx + 1, cy);
                Vector3 p01 = data.CornerToGodot(cx, cy + 1);
                Vector3 p11 = data.CornerToGodot(cx + 1, cy + 1);

                bool isCliff = data.LayerHeight[i00] != data.LayerHeight[i10]
                            || data.LayerHeight[i00] != data.LayerHeight[i01]
                            || data.LayerHeight[i00] != data.LayerHeight[i11];
                bool isRamp = ((data.Flags[i00] | data.Flags[i10] | data.Flags[i01] | data.Flags[i11]) & 1) != 0;

                float shdMul = 1.0f;
                if (data.ShadowMap != null)
                {
                    int sx = Math.Clamp(cx * 4 + 2, 0, shdW - 1);
                    int sy = Math.Clamp(cy * 4 + 2, 0, data.Meta.CellsY * 4 - 1);
                    int sIdx = sy * shdW + sx;
                    if (sIdx < data.ShadowMap.Length && data.ShadowMap[sIdx] > 128)
                        shdMul = 0.72f;
                }

                Color c00 = ComputeCornerColor(data, i00, isCliff && !isRamp, shdMul);
                Color c10 = ComputeCornerColor(data, i10, isCliff && !isRamp, shdMul);
                Color c01 = ComputeCornerColor(data, i01, isCliff && !isRamp, shdMul);
                Color c11 = ComputeCornerColor(data, i11, isCliff && !isRamp, shdMul);

                Vector2 uv00 = new(cx * 0.25f, cy * 0.25f);
                Vector2 uv10 = new((cx + 1) * 0.25f, cy * 0.25f);
                Vector2 uv01 = new(cx * 0.25f, (cy + 1) * 0.25f);
                Vector2 uv11 = new((cx + 1) * 0.25f, (cy + 1) * 0.25f);

                // Encode material blend weights in UV2: x = stone/cobble weight, y = grass weight
                Vector2 tw00 = ComputeTileWeights(data, i00);
                Vector2 tw10 = ComputeTileWeights(data, i10);
                Vector2 tw01 = ComputeTileWeights(data, i01);
                Vector2 tw11 = ComputeTileWeights(data, i11);

                // Triangle 1: p00, p01, p10 (CW = front-facing +Y UP in Godot 4)
                AddVertex(st, p00, c00, uv00, tw00);
                AddVertex(st, p01, c01, uv01, tw01);
                AddVertex(st, p10, c10, uv10, tw10);

                // Triangle 2: p10, p01, p11
                AddVertex(st, p10, c10, uv10, tw10);
                AddVertex(st, p01, c01, uv01, tw01);
                AddVertex(st, p11, c11, uv11, tw11);

                bool deep = IsDeepWater(data, cx, cy);
                float? bankLevel = deep ? null : BankWaterLevel(data, cx, cy);
                if (deep || bankLevel.HasValue)
                {
                    float wy00 = bankLevel ?? data.WaterLevel[i00] * TerrainData.Wc3ToGodotScale;
                    float wy10 = bankLevel ?? data.WaterLevel[i10] * TerrainData.Wc3ToGodotScale;
                    float wy01 = bankLevel ?? data.WaterLevel[i01] * TerrainData.Wc3ToGodotScale;
                    float wy11 = bankLevel ?? data.WaterLevel[i11] * TerrainData.Wc3ToGodotScale;
                    hasWater = true;
                    Vector3 w00 = new(p00.X, wy00, p00.Z);
                    Vector3 w10 = new(p10.X, wy10, p10.Z);
                    Vector3 w01 = new(p01.X, wy01, p01.Z);
                    Vector3 w11 = new(p11.X, wy11, p11.Z);
                    Color wc = new(0.15f, 0.45f, 0.65f, 0.72f);

                    // CW = front-facing +Y UP in Godot 4 (matching ground triangles)
                    AddVertex(waterSt, w00, wc, uv00);
                    AddVertex(waterSt, w01, wc, uv01);
                    AddVertex(waterSt, w10, wc, uv10);

                    AddVertex(waterSt, w10, wc, uv10);
                    AddVertex(waterSt, w01, wc, uv01);
                    AddVertex(waterSt, w11, wc, uv11);
                }
            }
        }

        st.GenerateNormals();
        st.GenerateTangents();
        var terrain = st.CommitToArrays();

        Godot.Collections.Array? water = null;
        if (hasWater)
        {
            waterSt.GenerateNormals();
            water = waterSt.CommitToArrays();
        }
        return (terrain, water);
    }

    public static ArrayMesh ToMesh(Godot.Collections.Array arrays)
    {
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static Color ComputeCornerColor(TerrainData data, int idx, bool isCliff, float shdMul)
    {
        if ((data.Flags[idx] & 24) != 0) // boundary
            return new Color(0.08f, 0.08f, 0.10f);
        if (isCliff)
            return new Color(0.36f * shdMul, 0.34f * shdMul, 0.31f * shdMul);
        Color baseCol = TilePalette[data.GroundTexture[idx] % TilePalette.Length];
        return new Color(baseCol.R * shdMul, baseCol.G * shdMul, baseCol.B * shdMul);
    }

    private static Vector2 ComputeTileWeights(TerrainData data, int idx)
    {
        int gt = data.GroundTexture[idx];
        string code = gt < data.Meta.GroundTiles.Length ? data.Meta.GroundTiles[gt] : "";
        bool isStone = code is "Qstp" or "Lrok" or "Wrok" or "cBc2" or "cAc1" or "cVc2" or "cIc1" or "cIc2";
        bool isGrass = code is "Lgrs" or "Lgrd" or "Adrg" or "Fdrg" or "Zdrg";
        return new Vector2(isStone ? 1f : 0f, isGrass ? 1f : 0f);
    }

    private static void AddVertex(SurfaceTool st, Vector3 pos, Color col, Vector2 uv, Vector2? uv2 = null)
    {
        st.SetColor(col);
        st.SetUV(uv);
        if (uv2.HasValue) st.SetUV2(uv2.Value);
        st.AddVertex(pos);
    }
}
