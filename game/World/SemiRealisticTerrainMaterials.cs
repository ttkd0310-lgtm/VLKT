using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Godot;

namespace VLKT.World;

/// <summary>
/// Bộ vật liệu terrain semi-realistic cho <c>terrain_semi.gdshader</c>.
/// Texture do <c>tools/terrain/prepare-semi-realistic-terrain-textures.py</c> sinh ra trong <c>data/raw/textures/semi/</c>:
/// <c>layers.json</c> (thứ tự layer), mỗi layer có <c>&lt;tên&gt;_albedo.png</c> (RGB màu, A độ cao)
/// và <c>&lt;tên&gt;_nrm.png</c> (RGB normal, A roughness).
/// Tile WC3 được ánh xạ sang layer theo cặp (mã tile, biến thể), vì một số tile như Zsan là cả bộ sàn khác nhau.
/// </summary>
public static class SemiRealisticTerrainMaterials
{
    public const string CliffLayerName = "rock_cliff";

    /// <summary>Số biến thể WC3 có thể có ở một đỉnh (0–15 là ô biến thể, 16–17 là ô gốc).</summary>
    public const int VariationCount = 18;
    public const int MaxGroundTiles = 16;

    private const byte FlagManMade = 1;  // nền nhân tạo: ranh giới gọn, không loang như đất cỏ
    private const byte FlagRotate90 = 2; // xoay texture 90 độ (ván gỗ chạy dọc)
    private const byte FlagBorder = 4;   // vẽ dải viền hoa văn ở mép vùng tile này (như hình chuyển tiếp của WC3)

    private const byte FlagGrass = 8;    // cỏ: chỗ hai loại cỏ giáp nhau chuyển màu dần

    /// <summary>Tile WC3 có viền trang trí trong hình chuyển tiếp: mọi biến thể đều mang viền.</summary>
    private static readonly HashSet<string> BorderTiles = new(StringComparer.Ordinal) { "Zsan" };

    public const string BorderTextureName = "border_zsan";

    private readonly record struct TileStyle(string Layer, bool Rotate90 = false);

    /// <summary>Mã tile → layer, áp cho mọi biến thể. Mã không có ở đây thì giữ ảnh WC3.</summary>
    private static readonly Dictionary<string, TileStyle> TileStyles = new(StringComparer.Ordinal)
    {
        ["Lgrd"] = new("grass_green"),
        ["Lgrs"] = new("grass_green"),
        ["Adrg"] = new("grass_dark"),
        ["Zdrg"] = new("grass_light"),
        ["cVc2"] = new("dirt_dry_grass"),
        ["Fdrg"] = new("dirt_dry_grass"),
        ["Ldro"] = new("dirt_brown"),
        ["Ldrt"] = new("dirt_path"),
        ["cAc1"] = new("rocky_ground"),
        ["cIc1"] = new("snow"),
        ["Idki"] = new("snow"),
        ["Qstp"] = new("cobble_dark"),
        ["cBc2"] = new("brick_small"),
        ["cIc2"] = new("slate_blue"),
    };

    /// <summary>Tile có nhiều loại sàn: (mã, biến thể) → layer. Biến thể không có ở đây thì giữ ảnh WC3.</summary>
    private static readonly Dictionary<(string code, int variation), TileStyle> VariationStyles = new()
    {
        [("Zsan", 0)] = new("brick_gray_large"),
        [("Zsan", 3)] = new("cobble_color"),
        [("Zsan", 4)] = new("terracotta"),
        [("Zsan", 5)] = new("mosaic_green"),
        [("Zsan", 6)] = new("marble_white"),
        [("Zsan", 10)] = new("brick_red_mortar"),
        [("Zsan", 11)] = new("wood_red"),
        [("Zsan", 12)] = new("wood_gray"),
        [("Zsan", 14)] = new("wood_gray"),
        [("Zsan", 15)] = new("wood_gray", Rotate90: true),
        [("Zsan", 16)] = new("slab_beige"),
        [("Zsan", 17)] = new("slab_bluegray"),
    };

    private static readonly HashSet<string> ManMadeLayers = new(StringComparer.Ordinal)
    {
        "cobble_dark", "brick_small", "slate_blue", "brick_gray_large", "cobble_color", "terracotta",
        "mosaic_green", "marble_white", "brick_red_mortar", "wood_red", "wood_gray", "slab_beige", "slab_bluegray",
    };

    private static readonly HashSet<string> GrassLayers = new(StringComparer.Ordinal) { "grass_green", "grass_dark", "grass_light" };

    public sealed record LoadedSet(
        Texture2DArray Albedo,
        Texture2DArray Normal,
        IReadOnlyList<string> LayerNames,
        Texture2D? BorderAlbedo,
        Texture2D? BorderNormal)
    {
        public int CliffLayer => Math.Max(0, IndexOf(LayerNames, CliffLayerName));
    }

    /// <summary>
    /// Ảnh tra cứu 18×16 (cột = biến thể, hàng = chỉ số tile của bản đồ), RG8:
    /// R = layer + 1 (0 = giữ ảnh WC3), G = cờ (1 nhân tạo, 2 xoay 90 độ, 4 có viền, 8 cỏ).
    /// </summary>
    public static Image BuildTileLookup(IReadOnlyList<string> groundTiles, IReadOnlyList<string> layerNames)
    {
        var bytes = new byte[VariationCount * MaxGroundTiles * 2];
        for (int tile = 0; tile < MaxGroundTiles && tile < groundTiles.Count; tile++)
        {
            string code = groundTiles[tile];
            byte borderFlag = BorderTiles.Contains(code) ? FlagBorder : (byte)0;
            for (int v = 0; v < VariationCount; v++)
            {
                int o = (tile * VariationCount + v) * 2;
                bytes[o + 1] = borderFlag;
                if (!VariationStyles.TryGetValue((code, v), out var style) && !TileStyles.TryGetValue(code, out style))
                    continue;
                int layer = IndexOf(layerNames, style.Layer);
                if (layer < 0)
                {
                    GD.PushWarning($"[Terrain] Layer '{style.Layer}' (tile {code}) không có trong layers.json, giữ ảnh WC3.");
                    continue;
                }
                bytes[o] = (byte)(layer + 1);
                bytes[o + 1] |= (byte)((ManMadeLayers.Contains(style.Layer) ? FlagManMade : 0) | (style.Rotate90 ? FlagRotate90 : 0)
                    | (GrassLayers.Contains(style.Layer) ? FlagGrass : 0));
            }
        }
        return Image.CreateFromData(VariationCount, MaxGroundTiles, false, Image.Format.Rg8, bytes);
    }

    /// <summary>
    /// Nạp hai Texture2DArray (albedo, normal) theo layers.json, nén S3TC để giảm bộ nhớ GPU.
    /// Trả về null nếu thiếu file, để WorldManager quay về shader WC3.
    /// </summary>
    public static LoadedSet? TryLoad(string semiTextureDir)
    {
        var layerNames = ReadLayerNames(Path.Combine(semiTextureDir, "layers.json"));
        if (layerNames == null || layerNames.Count == 0)
            return null;

        var timer = Stopwatch.StartNew();
        var albedoLayers = new Godot.Collections.Array<Image>();
        var normalLayers = new Godot.Collections.Array<Image>();
        foreach (string name in layerNames)
        {
            var albedo = LoadLayer(Path.Combine(semiTextureDir, $"{name}_albedo.png"));
            var normal = LoadLayer(Path.Combine(semiTextureDir, $"{name}_nrm.png"));
            if (albedo == null || normal == null)
                return null;
            albedoLayers.Add(albedo);
            normalLayers.Add(normal);
        }

        var albedoArray = new Texture2DArray();
        var normalArray = new Texture2DArray();
        if (albedoArray.CreateFromImages(albedoLayers) != Error.Ok || normalArray.CreateFromImages(normalLayers) != Error.Ok)
        {
            GD.PushWarning("[Terrain] Không tạo được Texture2DArray semi-realistic (các ảnh phải cùng kích thước).");
            return null;
        }
        // Dải viền không bắt buộc: thiếu thì shader bỏ qua viền.
        Texture2D? borderAlbedo = null;
        Texture2D? borderNormal = null;
        string borderAlbedoPath = Path.Combine(semiTextureDir, $"{BorderTextureName}_albedo.png");
        string borderNormalPath = Path.Combine(semiTextureDir, $"{BorderTextureName}_nrm.png");
        if (File.Exists(borderAlbedoPath) && File.Exists(borderNormalPath))
        {
            var ba = LoadLayer(borderAlbedoPath);
            var bn = LoadLayer(borderNormalPath);
            if (ba != null && bn != null)
            {
                borderAlbedo = ImageTexture.CreateFromImage(ba);
                borderNormal = ImageTexture.CreateFromImage(bn);
            }
        }
        GD.Print($"[Terrain] Nạp {layerNames.Count} layer semi-realistic trong {timer.ElapsedMilliseconds} ms (viền: {(borderAlbedo != null ? "có" : "không")})");
        return new LoadedSet(albedoArray, normalArray, layerNames, borderAlbedo, borderNormal);
    }

    private const string CanopyLayerName = "canopy";

    /// <summary>
    /// Bóng tán cây là một ảnh phủ cả map gốc. Bố cục "Mở rộng" dời các vùng đi nên phải xếp lại ảnh theo chỗ mới;
    /// ra khỏi vùng thì bóng nhạt dần trong vài ô. Null nếu bộ texture không có lớp này.
    /// </summary>
    public static Image? BuildCanopyMap(string semiTextureDir, VLKT.Core.WorldLayout layout)
    {
        string path = Path.Combine(semiTextureDir, $"{CanopyLayerName}_nrm.png");
        if (!File.Exists(path) || Image.LoadFromFile(path) is not { } source)
            return null;
        source.Convert(Image.Format.Rgb8);
        const int perTile = 2, fadeTiles = 4;
        byte[] from = source.GetData();
        int size = source.GetWidth(), width = layout.TilesX * perTile, height = layout.TilesY * perTile;
        double scale = size / (double)VLKT.Core.WorldLayout.SourceTiles;
        var to = new byte[width * height * 3];

        void Copy(double srcX, double srcY, double tilesX, double tilesY, int dstX, int dstY, int fade)
        {
            for (int y = Math.Max(0, (dstY - fade) * perTile); y < Math.Min(height, (dstY + tilesY + fade) * perTile); y++)
                for (int x = Math.Max(0, (dstX - fade) * perTile); x < Math.Min(width, (dstX + tilesX + fade) * perTile); x++)
                {
                    double tx = (x + .5) / perTile - dstX, ty = (y + .5) / perTile - dstY;
                    double inX = Math.Clamp(tx, 0, tilesX), inY = Math.Clamp(ty, 0, tilesY);
                    double keep = fade == 0 ? 1 : Math.Max(0, 1 - double.Hypot(tx - inX, ty - inY) / fade);
                    int sx = Math.Min(size - 1, (int)((srcX + inX) * scale)), sy = Math.Min(size - 1, (int)((srcY + inY) * scale));
                    int s = (sy * size + sx) * 3, d = (y * width + x) * 3;
                    for (int c = 0; c < 3; c++) to[d + c] = Math.Max(to[d + c], (byte)(from[s + c] * keep));
                }
        }

        Copy(0, 0, VLKT.Core.WorldLayout.SourceTiles, VLKT.Core.WorldLayout.SourceTiles, 0, 0, 0);
        foreach (var b in layout.Blocks) Copy(b.SrcX, b.SrcY, b.Width, b.Height, b.DstX, b.DstY, fadeTiles);
        return Image.CreateFromData(width, height, false, Image.Format.Rgb8, to);
    }

    private static List<string>? ReadLayerNames(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            GD.PushWarning($"[Terrain] Thiếu {manifestPath}. Chạy tools/terrain/prepare-semi-realistic-terrain-textures.py.");
            return null;
        }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var names = new List<string>();
            foreach (var item in doc.RootElement.GetProperty("layers").EnumerateArray())
                names.Add(item.GetString() ?? "");
            return names;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            GD.PushWarning($"[Terrain] layers.json không hợp lệ: {ex.Message}");
            return null;
        }
    }

    private static Image? LoadLayer(string path)
    {
        if (!File.Exists(path))
        {
            GD.PushWarning($"[Terrain] Thiếu texture semi-realistic: {path}. Chạy tools/terrain/prepare-semi-realistic-terrain-textures.py.");
            return null;
        }
        var img = Image.LoadFromFile(path);
        if (img == null)
        {
            GD.PushWarning($"[Terrain] Không đọc được {path}.");
            return null;
        }
        if (img.GetFormat() != Image.Format.Rgba8)
            img.Convert(Image.Format.Rgba8);
        img.GenerateMipmaps();
        // Bộ nén BC chỉ có trong bản editor; bản xuất (export template) giữ RGBA8 + mipmap.
        if (OS.HasFeature("editor"))
            img.Compress(Image.CompressMode.S3Tc, Image.CompressSource.Generic);
        return img;
    }

    private static int IndexOf(IReadOnlyList<string> names, string name)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (names[i] == name)
                return i;
        }
        return -1;
    }
}
