using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace VLKT.World;

public sealed class DoodadFile
{
    public List<DoodadEntry> Doodads { get; set; } = new();
}

public sealed class DoodadEntry
{
    public string Id { get; set; } = "";
    public int Variation { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Angle { get; set; }
    public float[] Scale { get; set; } = { 1, 1, 1 };
}

public sealed class DoodadTypeEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? File { get; set; }
    public bool? Walkable { get; set; }
}

public sealed class SpawnsFile
{
    public List<SpawnEntry> Spawns { get; set; } = new();
}

public sealed class WorldSpawnsFile
{
    public List<SpawnEntry> Npcs { get; set; } = new();
    public List<SpawnEntry> WorldCreeps { get; set; } = new();
    public List<SpawnEntry> WorldBosses { get; set; } = new();
}

public sealed class SpawnEntry
{
    public string UnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Model { get; set; }
    public string? GlbRel { get; set; }
    public float ModelScale { get; set; } = 1.0f;
    public int[]? Rgb { get; set; }
    public float Hp { get; set; }
    public int Level { get; set; }
    public bool IsHero { get; set; }
    public string Owner { get; set; } = "neutral_hostile";
    public float X { get; set; }
    public float Y { get; set; }
    public float FacingDeg { get; set; }
}

public sealed record ZoneDefinition(
    string Id,
    string DisplayName,
    int MinChunkX,
    int MinChunkY,
    int MaxChunkX,
    int MaxChunkY,
    Vector3 DefaultSpawnGodot,
    bool IsSafeZone,
    bool IsDungeon = false,
    float MinWc3X = float.MinValue,
    float MinWc3Y = float.MinValue,
    float MaxWc3X = float.MaxValue,
    float MaxWc3Y = float.MaxValue)
{
    public bool HasWc3Bounds => MinWc3X > float.MinValue / 2f;
    public bool ContainsWc3(float wx, float wy)
        => wx >= MinWc3X && wx <= MaxWc3X && wy >= MinWc3Y && wy <= MaxWc3Y;
}

/// <summary>
/// Manages the 480x480 WC3 map in Godot 4.7:
/// - Streams 32x32 cell terrain chunks (15x15 chunks total) by active zone
/// - Renders doodads via MultiMeshInstance3D grouped by doodad type
/// - Applies water shader and terrain PBR shader
/// - Places NPC / Mob spawns from data/raw/spawns.json
/// - Provides zone teleportation (Biện Kinh, Bãi Train, Phụ Bản Tàng Kiếm, Thái Hư...)
/// </summary>
public partial class WorldManager : Node3D
{
    [Export] public string RawDataDir { get; set; } = ProjectPaths.RawDataDir;
    [Export] public bool LoadFullMap { get; set; } = false;
    [Export] public int StreamingRadiusChunks { get; set; } = 3; // 7x7 = 49 chunks (~448m x 448m) around camera/player

    public TerrainData? Terrain { get; private set; }
    public ZoneDefinition CurrentZone { get; private set; } = Zones[0];

    /// <summary>Phát khi người chơi sang khu khác (zone, focusX, focusZ) — dùng để đổi không khí/âm nền theo khu.</summary>
    public event Action<ZoneDefinition, float, float>? ZoneEntered;

    public static readonly ZoneDefinition[] Zones =
    {
        new("bien_kinh", "Biện Kinh (Thành Chính)", 0, 0, 14, 14, new Vector3(-316f, 0f, 328f), true),
        new("ngoai_o_bien_kinh", "Ngoại Ô Biện Kinh (Bãi Train Lv1–30)", 0, 0, 14, 14, new Vector3(-260f, 0f, 330f), false),
        new("thieu_lam_son", "Núi Thiếu Lâm (Bãi Train Lv30–60)", 0, 0, 14, 14, new Vector3(-329.75f, 0f, 71.25f), false), // ngoài túi khối chặn đường, cùng vùng với quái bãi train
        new("toan_map", "Toàn Bản Đồ (480x480)", 0, 0, 14, 14, new Vector3(-316f, 0f, 328f), false),
        // Real WC3-extracted chunk & rect bounds for all 14 dungeon regions (from war3map.readable.j)
        new("mat_that_su_mon", "Mật Thất Sư Môn (Phụ Bản Lv30)", 8, 11, 9, 12, new Vector3(54.8f, 0f, -261.5f), false, true, 2784f, 15296f, 9152f, 21888f),
        new("tang_kiem_son_trang", "Tàng Kiếm Sơn Trang (Phụ Bản Lv50)", 10, 11, 14, 14, new Vector3(444.8f, 0f, -352.8f), false, true, 14176f, 14752f, 30688f, 30368f),
        new("thai_hu_huyen_canh", "Thái Hư Huyễn Cảnh (Phụ Bản Lv80)", 13, 9, 14, 10, new Vector3(423.2f, 0f, -182.0f), false, true, 24224f, 8800f, 30080f, 14208f),
        new("tu_quang_cac", "Tử Quang Các (Phụ Bản CS1)", 11, 9, 12, 10, new Vector3(296.0f, 0f, -160.0f), false, true, 16320f, 9152f, 21600f, 13568f),
        new("sat_thu_duong", "Sát Thủ Đường (Phụ Bản CS2)", 9, 13, 10, 14, new Vector3(185.0f, 0f, -431.0f), false, true, 9856f, 25728f, 13824f, 29696f),
        new("tan_lang", "Tần Lăng (Phụ Bản CS2–7)", 5, 8, 7, 10, new Vector3(-39.8f, 0f, -161.2f), false, true, -6912f, 2176f, 1664f, 13888f),
        new("yen_tiec_long_mon", "Yến Tiệc Long Môn (Phụ Bản CS2)", 6, 11, 8, 11, new Vector3(-18.0f, 0f, -239.8f), false, true, -2528f, 14784f, 2176f, 17216f),
        new("thien_mon_tran", "Thiên Môn Trận (Phụ Bản CS3)", 0, 9, 1, 13, new Vector3(-417.8f, 0f, -198.0f), false, true, -30304f, 9504f, -23104f, 24160f),
        new("thu_vien_thach_co", "Thư Viện Thạch Cổ (Phụ Bản CS4)", 7, 12, 9, 14, new Vector3(121.8f, 0f, -384.5f), false, true, 160f, 22496f, 9152f, 30016f),
        new("quy_mon_hoi_lang", "Quỷ Môn Hồi Lang (Phụ Bản CS4)", 3, 8, 5, 9, new Vector3(-225.8f, 0f, -132.5f), false, true, -16704f, 2240f, -8032f, 9920f),
        new("luong_son_bac", "Lương Sơn Bạc (Phụ Bản CS5)", 9, 12, 11, 13, new Vector3(157.0f, 0f, -323.0f), false, true, 9536f, 19776f, 14464f, 24608f),
        new("nhat_pham_duong", "Tây Hạ Nhất Phẩm Đường (Phụ Bản CS6)", 4, 10, 6, 12, new Vector3(-113.5f, 0f, -279.5f), false, true, -10592f, 14304f, -3232f, 21664f),
        new("quang_minh_dinh", "Quang Minh Đỉnh (Phụ Bản CS7–11)", 2, 11, 4, 12, new Vector3(-275.8f, 0f, -253.2f), false, true, -22240f, 14656f, -11104f, 22304f),
        new("cuu_tang_yeu_thap", "Cửu Tầng Yêu Tháp (Phụ Bản CS10–12)", 7, 11, 7, 12, new Vector3(-8.2f, 0f, -301.0f), false, true, -2016f, 18400f, 1024f, 21568f),
    };

    private Node3D _chunksRoot = null!;
    /// <summary>
    /// Doodad không vẽ. Trống: D069 (cổng dịch chuyển) và D018 (khói) từng bị ẩn vì lớp cộng sáng bị vẽ thành alpha thường;
    /// nay <see cref="DoodadSurfaceMaterials"/> đọc filterMode từ sidecar và vẽ đúng kiểu cộng sáng.
    /// </summary>
    private static readonly HashSet<string> HiddenDoodadIds = new();

    /// <summary>Vật liệu surface doodad: sửa lớp cộng sáng, ghép texture nâng cấp semi (bật/tắt cùng terrain semi).</summary>
    private DoodadSurfaceMaterials _doodadMaterials = new(null);

    private Node3D _doodadsRoot = null!;
    private Node3D _spawnsRoot = null!;
    private ShaderMaterial? _terrainMat;
    private ShaderMaterial? _terrainMatSemi;
    private ShaderMaterial? _waterMatSemi;
    private ShaderMaterial? _waterMat;
    private readonly Dictionary<(int, int), Node3D> _loadedChunks = new();
    private readonly Dictionary<(int, int), int> _chunkDoodadCounts = new();
    private readonly Dictionary<(int, int), int> _chunkNpcCounts = new();
    private readonly Dictionary<(int, int), List<DoodadEntry>> _doodadsByChunk = new();
    private readonly Dictionary<(int, int), List<SpawnEntry>> _npcsByChunk = new();
    private DoodadFile? _doodadData;
    private Dictionary<string, DoodadTypeEntry>? _doodadTypes;
    private readonly Dictionary<string, List<(Mesh mesh, Transform3D localXform)>?> _doodadMeshCache = new();
    private SpawnsFile? _spawnsData;
    private WorldSpawnsFile? _worldSpawnsData;
    /// <summary>NPC / quái / boss đặt sẵn trên bản đồ gốc (data/raw/world-spawns.json), null khi chưa nạp.</summary>
    public WorldSpawnsFile? WorldSpawns => _worldSpawnsData;
    private List<string> _npcModelPool = new();
    private readonly List<(string npcId, string name, Vector3 pos, Node3D node)> _interactiveNpcs = new();
    private readonly Dictionary<(int, int), List<(string npcId, string name, Vector3 pos, string rawUnitId)>> _chunkInteractiveNpcs = new();
    /// <summary>Node hiển thị của NPC bản đồ gốc theo chunk (rawUnitId → node), để gắn dấu nhiệm vụ.</summary>
    private readonly Dictionary<(int, int), List<(string rawUnitId, Node3D node)>> _chunkNpcNodes = new();
    private (int cx, int cy) _lastStreamCenter = (-999, -999);
    private bool _coreNpcsPlaced;
    private readonly CylinderMesh _fallbackTreeMesh = new() { TopRadius = 0.25f, BottomRadius = 0.7f, Height = 2.6f, RadialSegments = 6 };
    private readonly BoxMesh _fallbackPropMesh = new() { Size = new Vector3(1.1f, 1.4f, 1.1f) };

    public IReadOnlyList<(string npcId, string name, Vector3 pos, Node3D node)> InteractiveNpcs => _interactiveNpcs;

    public IEnumerable<(string rawUnitId, Node3D node)> ChunkNpcNodes => _chunkNpcNodes.Values.SelectMany(l => l);

    public int LoadedChunkCount => _loadedChunks.Count;
    public int LoadedDoodadCount { get; private set; }
    public int LoadedSpawnCount { get; private set; }

    public override void _Ready()
    {
        ApplyWorldLayout();
        _chunksRoot = new Node3D { Name = "TerrainChunks" };
        _doodadsRoot = new Node3D { Name = "Doodads" };
        _spawnsRoot = new Node3D { Name = "StaticSpawns" };
        AddChild(_chunksRoot);
        AddChild(_doodadsRoot);
        AddChild(_spawnsRoot);

        LoadRawData();
        InitMaterials();
        LoadZone(LoadFullMap ? "toan_map" : "bien_kinh");
        _booted = true;
    }

    /// <summary>Đã dựng xong cảnh đầu tiên lúc mở game (khi đó còn màn nạp nên dựng một lèo).</summary>
    private bool _booted;

    public override void _ExitTree()
    {
        VLKT.Presentation.BackgroundLoader.Drain();
        while (_doodadsLoaded.TryDequeue(out var item)) item.scene.Root?.Free();
    }

    private void InitMaterials()
    {
        var terrainShader = ResourceLoader.Load<Shader>("res://Presentation/Shaders/terrain_pbr.gdshader");
        if (terrainShader != null)
        {
            _terrainMat = new ShaderMaterial { Shader = terrainShader };
            if (Terrain != null)
            {
                _terrainMat.SetShaderParameter("offset_x", Terrain.Meta.OffsetX * TerrainData.Wc3ToGodotScale);
                _terrainMat.SetShaderParameter("offset_y", Terrain.Meta.OffsetY * TerrainData.Wc3ToGodotScale);
                _terrainMat.SetShaderParameter("cell_size", TerrainData.MetersPerTile);
                _terrainMat.SetShaderParameter("cells_x", Terrain.Meta.CellsX);
                _terrainMat.SetShaderParameter("cells_y", Terrain.Meta.CellsY);

                // 1. Build 16-layer normalized 512x256 (8x4) WC3 tile Texture2DArray
                var layers = new Godot.Collections.Array<Image>();
                int tileCount = Math.Min(16, Terrain.Meta.GroundTiles.Length);
                bool loadedAnyTile = false;
                for (int i = 0; i < 16; i++)
                {
                    Image? layerImg = null;
                    if (i < tileCount)
                    {
                        string code = Terrain.Meta.GroundTiles[i];
                        string p = Path.Combine(RawDataDir, "textures", $"tile_{code}.png");
                        if (File.Exists(p))
                        {
                            var rawImg = Image.LoadFromFile(p);
                            if (rawImg != null)
                            {
                                layerImg = NormalizeWc3TileSheet(rawImg);
                                loadedAnyTile = true;
                            }
                        }
                    }
                    if (layerImg == null)
                    {
                        layerImg = Image.CreateEmpty(512, 256, true, Image.Format.Rgba8);
                        layerImg.Fill(new Color(0.45f, 0.42f, 0.36f, 1.0f));
                        layerImg.GenerateMipmaps();
                    }
                    layers.Add(layerImg);
                }

                if (loadedAnyTile)
                {
                    var atlas = new Texture2DArray();
                    if (atlas.CreateFromImages(layers) == Error.Ok)
                    {
                        _terrainMat.SetShaderParameter("tile_atlas", atlas);
                        _terrainMat.SetShaderParameter("has_atlas", true);
                    }
                }

                // 2. Upload 481x481 RGBA8 tile_map (R=groundTex, G=variation, B=layerHeight, A=flags)
                int w = Terrain.Meta.Width;
                int h = Terrain.Meta.Height;
                int total = w * h;
                byte[] mapBytes = new byte[total * 4];
                for (int i = 0; i < total; i++)
                {
                    int o = i * 4;
                    mapBytes[o + 0] = Terrain.GroundTexture[i];
                    mapBytes[o + 1] = Terrain.GroundVariation[i];
                    mapBytes[o + 2] = Terrain.LayerHeight[i];
                    mapBytes[o + 3] = Terrain.Flags[i];
                }
                var tileMapImg = Image.CreateFromData(w, h, false, Image.Format.Rgba8, mapBytes);
                _terrainMat.SetShaderParameter("tile_map", ImageTexture.CreateFromImage(tileMapImg));

                // 3. Upload 1920x1920 R8 WC3 baked shadow map
                int shdW = Terrain.Meta.CellsX * 4;
                int shdH = Terrain.Meta.CellsY * 4;
                if (Terrain.ShadowMap != null && Terrain.ShadowMap.Length >= shdW * shdH)
                {
                    byte[] shdBytes = Terrain.ShadowMap.Length == shdW * shdH
                        ? Terrain.ShadowMap
                        : Terrain.ShadowMap[..(shdW * shdH)];
                    var shdImg = Image.CreateFromData(shdW, shdH, false, Image.Format.L8, shdBytes);
                    _terrainMat.SetShaderParameter("shadow_map", ImageTexture.CreateFromImage(shdImg));
                    _terrainMat.SetShaderParameter("has_shadow_map", true);
                }

                // 4. Load cliff texture
                string cliffPath = Path.Combine(RawDataDir, "textures", "cliff_CLdi.png");
                if (File.Exists(cliffPath))
                {
                    var cliffImg = Image.LoadFromFile(cliffPath);
                    if (cliffImg != null)
                    {
                        cliffImg.GenerateMipmaps();
                        _terrainMat.SetShaderParameter("cliff_tex", ImageTexture.CreateFromImage(cliffImg));
                        _terrainMat.SetShaderParameter("has_cliff_tex", true);
                    }
                }
            }
        }
        InitSemiRealisticTerrainMaterial();
        var waterShader = ResourceLoader.Load<Shader>("res://Presentation/Shaders/water.gdshader");
        if (waterShader != null)
        {
            _waterMat = new ShaderMaterial { Shader = waterShader };
            string waterPath = Path.Combine(RawDataDir, "textures", "water_00.png");
            if (File.Exists(waterPath))
            {
                var waterImg = Image.LoadFromFile(waterPath);
                if (waterImg != null)
                {
                    waterImg.GenerateMipmaps();
                    _waterMat.SetShaderParameter("water_tex", ImageTexture.CreateFromImage(waterImg));
                    _waterMat.SetShaderParameter("has_water_tex", true);
                }
            }
        }
    }

    /// <summary>
    /// Tạo vật liệu terrain semi-realistic, dùng chung tile_map, bóng nướng và atlas WC3 với vật liệu WC3.
    /// Bật mặc định khi đủ texture; chạy với tham số người dùng "wc3-terrain" để giữ terrain WC3.
    /// </summary>
    private void InitSemiRealisticTerrainMaterial()
    {
        if (_terrainMat == null || Terrain == null)
            return;
        var shader = ResourceLoader.Load<Shader>("res://Presentation/Shaders/terrain_semi.gdshader");
        var set = SemiRealisticTerrainMaterials.TryLoad(Path.Combine(RawDataDir, "textures", "semi"));
        if (shader == null || set == null)
            return;

        _terrainMatSemi = new ShaderMaterial { Shader = shader };
        foreach (string p in new[] { "offset_x", "offset_y", "cell_size", "cells_x", "cells_y",
                                     "tile_atlas", "has_atlas", "tile_map", "shadow_map", "has_shadow_map" })
        {
            _terrainMatSemi.SetShaderParameter(p, _terrainMat.GetShaderParameter(p));
        }
        _terrainMatSemi.SetShaderParameter("albedo_layers", set.Albedo);
        _terrainMatSemi.SetShaderParameter("normal_layers", set.Normal);
        _terrainMatSemi.SetShaderParameter("cliff_layer", set.CliffLayer);
        if (VLKT.Core.WorldLayout.Active is { } layout
            && SemiRealisticTerrainMaterials.BuildCanopyMap(Path.Combine(RawDataDir, "textures", "semi"), layout) is { } canopy)
        {
            _terrainMatSemi.SetShaderParameter("canopy_map", ImageTexture.CreateFromImage(canopy));
            _terrainMatSemi.SetShaderParameter("has_canopy_map", true);
        }
        if (set.BorderAlbedo != null && set.BorderNormal != null)
        {
            _terrainMatSemi.SetShaderParameter("border_albedo", set.BorderAlbedo);
            _terrainMatSemi.SetShaderParameter("border_normal", set.BorderNormal);
            _terrainMatSemi.SetShaderParameter("has_border", true);
        }
        var lookup = SemiRealisticTerrainMaterials.BuildTileLookup(Terrain.Meta.GroundTiles, set.LayerNames);
        _terrainMatSemi.SetShaderParameter("tile_lut", ImageTexture.CreateFromImage(lookup));
        if (ResourceLoader.Load<Shader>("res://Presentation/Shaders/water_semi.gdshader") is { } waterShader)
            _waterMatSemi = new ShaderMaterial { Shader = waterShader };
        UseSemiRealisticTerrain = Array.IndexOf(OS.GetCmdlineUserArgs(), "wc3-terrain") < 0;
        _doodadMaterials.SetSemiEnabled(UseSemiRealisticTerrain);
    }

    internal IEnumerable<(Transform3D transform, bool tall)> LampPosts()
    {
        if (_doodadData == null || Terrain == null) yield break;
        foreach (var d in _doodadData.Doodads)
            if (d.Id is "D01R" or "D01S")
                yield return (DoodadInstanceTransform(d),d.Id == "D01S");
    }

    // Dùng chung cho mọi chunk, kể cả phần bản đồ nạp sau khi đổi thời tiết.
    internal void SetSurfaceWeather(float wetness, float rain, float clouds)
    {
        _terrainMatSemi?.SetShaderParameter(VLKT.Presentation.Interned.Name("wetness"), wetness);
        _terrainMatSemi?.SetShaderParameter(VLKT.Presentation.Interned.Name("rain_rate"), rain);
        _terrainMatSemi?.SetShaderParameter(VLKT.Presentation.Interned.Name("cloud_cover"), clouds);
        _waterMatSemi?.SetShaderParameter(VLKT.Presentation.Interned.Name("rain_rate"), rain);
    }

    private Material ActiveWaterMaterial =>
        (UseSemiRealisticTerrain ? _waterMatSemi : null) ?? (Material?)_waterMat ?? CreateFallbackWaterMat();

    /// <summary>True khi đang vẽ terrain semi-realistic (chỉ bật được nếu đã nạp đủ texture).</summary>
    public bool UseSemiRealisticTerrain { get; private set; }

    private Material? ActiveTerrainMaterial =>
        UseSemiRealisticTerrain && _terrainMatSemi != null ? _terrainMatSemi : _terrainMat;

    /// <summary>Chuyển qua lại giữa WC3 và semi-realistic (terrain, nước, vật liệu model), áp ngay cho phần đang tải.</summary>
    public void SetSemiRealisticTerrain(bool enabled)
    {
        UseSemiRealisticTerrain = enabled && _terrainMatSemi != null;
        _doodadMaterials.SetSemiEnabled(UseSemiRealisticTerrain);
        var mat = ActiveTerrainMaterial;
        if (mat == null)
            return;
        var waterMat = ActiveWaterMaterial;
        foreach (var chunk in _loadedChunks.Values)
        {
            if (chunk.GetNodeOrNull<MeshInstance3D>("Ground") is { } ground)
                ground.MaterialOverride = mat;
            if (chunk.GetNodeOrNull<MeshInstance3D>("Water") is { } water)
                water.MaterialOverride = waterMat;
        }
    }

    /// <summary>
    /// Normalizes any WC3 ground tileset sheet (4x4 basic 256x256/512x512 or 8x4 extended 512x256)
    /// into a 512x256 RGBA8 image with mipmaps: left 4x4 = bitmask transitions, right 4x4 = solid variations.
    /// </summary>
    private static Image NormalizeWc3TileSheet(Image src)
    {
        if (src.GetFormat() != Image.Format.Rgba8)
            src.Convert(Image.Format.Rgba8);

        Image dst;
        if (src.GetWidth() >= src.GetHeight() * 2)
        {
            dst = (Image)src.Duplicate();
            if (dst.GetWidth() != 512 || dst.GetHeight() != 256)
                dst.Resize(512, 256, Image.Interpolation.Lanczos);
        }
        else
        {
            var left = (Image)src.Duplicate();
            if (left.GetWidth() != 256 || left.GetHeight() != 256)
                left.Resize(256, 256, Image.Interpolation.Lanczos);

            dst = Image.CreateEmpty(512, 256, false, Image.Format.Rgba8);
            dst.BlitRect(left, new Rect2I(0, 0, 256, 256), new Vector2I(0, 0));
            // Fill right 4x4 variation slots with solid subtile (0, 0)
            var solidRect = new Rect2I(0, 0, 64, 64);
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    dst.BlitRect(left, solidRect, new Vector2I(256 + c * 64, r * 64));
                }
            }
        }
        dst.GenerateMipmaps();
        return dst;
    }

    private void LoadRawData()
    {
        if (!Directory.Exists(RawDataDir))
        {
            GD.PushWarning($"[WorldManager] RawDataDir not found: {RawDataDir}");
            return;
        }
        Terrain = TerrainData.LoadFromRaw(RawDataDir);

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var dooPath = Path.Combine(RawDataDir, "doodads.json");
        if (File.Exists(dooPath))
            _doodadData = JsonSerializer.Deserialize<DoodadFile>(File.ReadAllText(dooPath), opts);

        var dtPath = Path.Combine(RawDataDir, "doodad-types.json");
        if (File.Exists(dtPath))
            _doodadTypes = JsonSerializer.Deserialize<Dictionary<string, DoodadTypeEntry>>(File.ReadAllText(dtPath), opts);

        var wsPath = Path.Combine(RawDataDir, "world-spawns.json");
        if (File.Exists(wsPath))
            _worldSpawnsData = JsonSerializer.Deserialize<WorldSpawnsFile>(File.ReadAllText(wsPath), opts);

        var spPath = Path.Combine(RawDataDir, "spawns.json");
        if (File.Exists(spPath))
            _spawnsData = JsonSerializer.Deserialize<SpawnsFile>(File.ReadAllText(spPath), opts);

        var npcPoolPath = Path.Combine(RawDataDir, "npc-models.json");
        if (File.Exists(npcPoolPath))
            _npcModelPool = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(npcPoolPath), opts) ?? new();

        // Chạy với "wc3-terrain" thì không nạp texture nâng cấp, khỏi tốn bộ nhớ cho thứ không hiển thị.
        bool wantSemi = Array.IndexOf(OS.GetCmdlineUserArgs(), "wc3-terrain") < 0;
        _doodadMaterials = new DoodadSurfaceMaterials(
            wantSemi ? ModelTextureUpgrades.TryLoad(Path.Combine(RawDataDir, "textures", "models-semi")) : null);
        MoveAssetsToLayout();
        IndexWorldAssetsByChunk();
        BuildWalkableSurfaces();
    }

    /// <summary>Thống kê vật liệu model để log khi đo hiệu năng.</summary>
    public string DoodadMaterialStats =>
        $"upgradesAvailable={_doodadMaterials.Upgrades?.AvailableCount ?? 0} texturesLoaded={_doodadMaterials.Upgrades?.LoadedCount ?? 0} " +
        $"pending={_doodadMaterials.Upgrades?.PendingCount ?? 0} decodeMsBackground={_doodadMaterials.Upgrades?.DecodeMilliseconds ?? 0:F0} " +
        $"uploadMsMain={_doodadMaterials.Upgrades?.UploadMilliseconds ?? 0:F0} maxUploadMsPerFrame={_doodadMaterials.Upgrades?.MaxUploadMillisecondsPerFrame ?? 0:F1} " +
        $"semiSurfaces={_doodadMaterials.SwitchableSurfaceCount} " +
        $"additiveSurfaces={_doodadMaterials.AdditiveSurfaceCount} glbLoadMs={_doodadGlbLoadTimer.Elapsed.TotalMilliseconds:F0}";

    private readonly System.Diagnostics.Stopwatch _doodadGlbLoadTimer = new();

    public override void _Process(double delta)
    {
        // Texture model nâng cấp được luồng nền giải xong thì đẩy lên GPU dần, vài cái mỗi khung hình.
        _doodadMaterials.Upgrades?.ApplyLoaded();
        ContinueChunkBuilds();
    }

    /// <summary>Mặt cầu đi được (doodad cầu) để nhân vật đứng trên ván cầu chứ không chìm xuống đáy sông.</summary>
    public WalkableSurfaceMap WalkableSurfaces { get; } = new();

    private static readonly System.Text.RegularExpressions.Regex BridgeFileRe =
        new(@"DD_cau|bridge|brigde", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private void BuildWalkableSurfaces()
    {
        if (_doodadData == null || _doodadTypes == null || Terrain == null) return;
        int instances = 0;
        foreach (var d in _doodadData.Doodads)
        {
            if (!_doodadTypes.TryGetValue(d.Id, out var dt)) continue;
            if (dt.Walkable != true && !BridgeFileRe.IsMatch(dt.File ?? "")) continue;
            var parts = TryLoadDoodadGlbMeshes(d.Id);
            if (parts == null) continue;
            var instXform = DoodadInstanceTransform(d);
            foreach (var (mesh, localXform) in parts)
                WalkableSurfaces.AddMesh(mesh, instXform * localXform, Terrain.SampleHeightAtWorld);
            instances++;
        }
        WalkableSurfaces.Finish();
        GD.Print($"[VLKT] Walkable bridge surfaces: {instances} doodads, {WalkableSurfaces.CellCount} cells");
    }

    /// <summary>Transform thế giới của một doodad có mesh — dùng chung cho vẽ và cho lớp mặt cầu.</summary>
    private Transform3D DoodadInstanceTransform(DoodadEntry d)
    {
        Vector3 pos = Terrain!.Wc3ToGodot(d.X, d.Y, d.Z);
        var basis = Basis.FromEuler(new Vector3(0f, d.Angle, 0f))
            .ScaledLocal(new Vector3(
                Mathf.Clamp(d.Scale.Length > 0 ? d.Scale[0] : 1f, 0.05f, 100.0f),
                Mathf.Clamp(d.Scale.Length > 2 ? d.Scale[2] : 1f, 0.05f, 100.0f),
                Mathf.Clamp(d.Scale.Length > 1 ? d.Scale[1] : 1f, 0.05f, 100.0f)));
        return new Transform3D(basis, pos);
    }

    /// <summary>Độ cao đặt nhân vật/quái/hiệu ứng: địa hình, hoặc mặt cầu nếu đang đứng trên cầu.</summary>
    public float SampleActorHeight(float x, float z)
    {
        if (Terrain == null) return 0f;
        float ground = Terrain.SampleHeightAtWorld(x, z);
        float? deck = WalkableSurfaces.SampleDeck(x, z);
        if (deck.HasValue) ground = MathF.Max(ground, deck.Value);
        return Ledges?.Sample(x, z) is { } ledge ? MathF.Max(ground, ledge) : ground;
    }

    private (int cx, int cy) Wc3ToChunk(float wx, float wy)
    {
        if (Terrain == null) return (0, 0);
        float chunkWorldSize = TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        int maxCx = (Terrain.Meta.CellsX + TerrainChunkBuilder.ChunkCells - 1) / TerrainChunkBuilder.ChunkCells - 1;
        int maxCy = (Terrain.Meta.CellsY + TerrainChunkBuilder.ChunkCells - 1) / TerrainChunkBuilder.ChunkCells - 1;
        int cx = Math.Clamp((int)MathF.Floor((wx - Terrain.Meta.OffsetX) / chunkWorldSize), 0, maxCx);
        int cy = Math.Clamp((int)MathF.Floor((wy - Terrain.Meta.OffsetY) / chunkWorldSize), 0, maxCy);
        return (cx, cy);
    }

    private void IndexWorldAssetsByChunk()
    {
        _doodadsByChunk.Clear();
        _npcsByChunk.Clear();
        if (Terrain == null) return;

        if (_doodadData != null)
        {
            foreach (var d in _doodadData.Doodads)
            {
                // Bỏ qua vật thể nằm trên ô biên đen WC3 để cảnh của map/phụ bản kế bên không đè vào vùng chơi
                if (Terrain.IsBoundaryAtWc3(d.X, d.Y)) continue;
                if (HiddenDoodadIds.Contains(d.Id)) continue;
                var key = Wc3ToChunk(d.X, d.Y);
                if (!_doodadsByChunk.TryGetValue(key, out var list))
                {
                    list = new List<DoodadEntry>();
                    _doodadsByChunk[key] = list;
                }
                list.Add(d);
            }
        }

        IEnumerable<SpawnEntry>? npcSource = _worldSpawnsData?.Npcs;
        if (npcSource == null && _spawnsData != null)
            npcSource = System.Linq.Enumerable.Where(_spawnsData.Spawns, s => s.Owner == "neutral_passive");
        if (npcSource != null)
        {
            foreach (var sp in npcSource)
            {
                var key = Wc3ToChunk(sp.X, sp.Y);
                if (!_npcsByChunk.TryGetValue(key, out var list))
                {
                    list = new List<SpawnEntry>();
                    _npcsByChunk[key] = list;
                }
                list.Add(sp);
            }
        }
    }

    public ZoneDefinition LoadZone(string zoneId)
    {
        var zone = Array.Find(Zones, z => z.Id == zoneId) ?? Zones[0];
        return LoadZoneAt(zoneId, zone.DefaultSpawnGodot.X, zone.DefaultSpawnGodot.Z);
    }

    public ZoneDefinition LoadZoneAt(string zoneId, float focusX, float focusZ)
    {
        var prevZone = CurrentZone;
        var zone = Array.Find(Zones, z => z.Id == zoneId) ?? Zones[0];
        CurrentZone = zone;
        if (Terrain == null) return zone;

        // Khi đổi khu vực (đặc biệt vào/ra phụ bản có biên WC3 riêng), dựng lại chunk để không dính vật thể map kế bên
        if (prevZone.Id != zone.Id && (prevZone.HasWc3Bounds || zone.HasWc3Bounds))
        {
            SetDungeonStageNpc(false, 0, 0, "");
            foreach (var node in _loadedChunks.Values) node.QueueFree();
            _loadedChunks.Clear();
            _builds.Clear();
            _chunkDoodadCounts.Clear();
            _chunkNpcCounts.Clear();
            _chunkInteractiveNpcs.Clear();
            _chunkNpcNodes.Clear();
        }

        EnsureCoreNpcsPlaced();
        // Bố cục liền mạch có thêm đất phía bắc và rộng hơn 15 × 15 chunk: luôn nạp dần quanh người chơi.
        if (VLKT.Core.WorldLayout.Active == null && (LoadFullMap || zoneId == "toan_map"))
        {
            StreamChunkRect(0, 0, 14, 14, (7, 7), complete: true);
        }
        else
        {
            _lastStreamCenter = (-999, -999);
            UpdateStreamingAround(focusX, focusZ);
        }
        if (prevZone.Id != zone.Id) ZoneEntered?.Invoke(zone, focusX, focusZ);
        return zone;
    }

    /// <summary>
    /// Seamlessly streams 7x7 terrain+doodad+NPC chunks across the ENTIRE 15x15 (480x480) original map
    /// around the given Godot world position (player or camera), clamped to dungeon bounds when inside a dungeon.
    /// </summary>
    public void UpdateStreamingAround(float godotX, float godotZ)
    {
        if (Terrain == null || (LoadFullMap && VLKT.Core.WorldLayout.Active == null)) return;
        float wx = godotX / TerrainData.Wc3ToGodotScale;
        float wy = -godotZ / TerrainData.Wc3ToGodotScale;
        var center = Wc3ToChunk(wx, wy);
        if (center == _lastStreamCenter) return;
        _lastStreamCenter = center;

        int maxCx = (Terrain.Meta.CellsX + TerrainChunkBuilder.ChunkCells - 1) / TerrainChunkBuilder.ChunkCells - 1;
        int maxCy = (Terrain.Meta.CellsY + TerrainChunkBuilder.ChunkCells - 1) / TerrainChunkBuilder.ChunkCells - 1;
        int minX = Math.Max(0, center.cx - StreamingRadiusChunks);
        int maxX = Math.Min(maxCx, center.cx + StreamingRadiusChunks);
        int minY = Math.Max(0, center.cy - StreamingRadiusChunks);
        int maxY = Math.Min(maxCy, center.cy + StreamingRadiusChunks);
        if (CurrentZone.IsDungeon && CurrentZone.HasWc3Bounds)
        {
            minX = Math.Max(minX, CurrentZone.MinChunkX);
            maxX = Math.Min(maxX, CurrentZone.MaxChunkX);
            minY = Math.Max(minY, CurrentZone.MinChunkY);
            maxY = Math.Min(maxY, CurrentZone.MaxChunkY);
        }
        StreamChunkRect(minX, minY, maxX, maxY, center, complete: StreamImmediately || !_booted);
    }

    /// <summary>
    /// Bỏ chunk ra khỏi tầm và mở chunk mới trong khung. <paramref name="complete"/> dựng xong hết ngay (màn nạp, chụp ảnh);
    /// không thì chỉ dựng ngay mặt đất quanh <paramref name="center"/>, phần còn lại <see cref="ContinueChunkBuilds"/> làm dần.
    /// </summary>
    private void StreamChunkRect(int minX, int minY, int maxX, int maxY, (int cx, int cy) center, bool complete)
    {
        if (Terrain == null) return;
        int maxCx = (Terrain.Meta.CellsX + TerrainChunkBuilder.ChunkCells - 1) / TerrainChunkBuilder.ChunkCells - 1;
        int maxCy = (Terrain.Meta.CellsY + TerrainChunkBuilder.ChunkCells - 1) / TerrainChunkBuilder.ChunkCells - 1;

        // Hysteresis of 1 chunk on unload to avoid thrashing at borders
        var toRemove = new List<(int, int)>();
        foreach (var kv in _loadedChunks)
        {
            if (kv.Key.Item1 < minX - 1 || kv.Key.Item1 > maxX + 1 ||
                kv.Key.Item2 < minY - 1 || kv.Key.Item2 > maxY + 1)
            {
                kv.Value.QueueFree();
                toRemove.Add(kv.Key);
            }
        }
        foreach (var k in toRemove)
        {
            _loadedChunks.Remove(k);
            _builds.RemoveAll(b => (b.X, b.Y) == k);
            if (_chunkDoodadCounts.Remove(k, out int dc)) LoadedDoodadCount -= dc;
            if (_chunkNpcCounts.Remove(k, out int nc)) LoadedSpawnCount -= nc;
            _chunkInteractiveNpcs.Remove(k);
            _chunkNpcNodes.Remove(k);
        }

        for (int cy = Math.Max(0, minY); cy <= Math.Min(maxCy, maxY); cy++)
        {
            for (int cx = Math.Max(0, minX); cx <= Math.Min(maxCx, maxX); cx++)
            {
                if (_loadedChunks.ContainsKey((cx, cy))) continue;
                var chunkNode = new Node3D { Name = $"Chunk_{cx}_{cy}" };
                _chunksRoot.AddChild(chunkNode);
                _loadedChunks[(cx, cy)] = chunkNode;
                _builds.Add(new ChunkBuild(this, chunkNode, cx, cy));
            }
        }

        foreach (var build in _builds)
            build.Distance = Math.Max(Math.Abs(build.X - center.cx), Math.Abs(build.Y - center.cy));
        _builds.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        if (complete)
        {
            foreach (var build in _builds) build.Finish();
            _builds.Clear();
            return;
        }
        foreach (var build in _builds)
            if (build.Distance <= NearChunks) build.FinishGround();
    }

    /// <summary>Chunk cách người chơi chừng này ô thì đang hiện trên màn hình: dựng mặt đất ngay và dành nhiều thời gian hơn cho cảnh.</summary>
    private const int NearChunks = 1;
    private const double NearBuildBudgetMs = 10, FarBuildBudgetMs = 3;

    /// <summary>Dựng trọn chunk ngay khi vào tầm thay vì rải ra nhiều khung hình; dùng khi chụp ảnh tự động.</summary>
    public bool StreamImmediately { get; set; }

    /// <summary>Số chunk trong tầm chưa dựng xong.</summary>
    public int PendingChunkCount => _builds.Count;

    private readonly List<ChunkBuild> _builds = new();

    private enum BuildStep { Worked, Waiting }

    /// <summary>Một chunk đang dựng dở. Các bước nằm trong <see cref="ChunkBuildSteps"/>; mỗi bước là một phần việc nhỏ.</summary>
    private sealed class ChunkBuild
    {
        private readonly IEnumerator<BuildStep> _steps;

        public ChunkBuild(WorldManager world, Node3D root, int x, int y)
        {
            (Root, X, Y) = (root, x, y);
            _steps = world.ChunkBuildSteps(this).GetEnumerator();
        }

        public Node3D Root { get; }
        public int X { get; }
        public int Y { get; }
        /// <summary>Khoảng cách tới chunk của người chơi, tính theo số chunk.</summary>
        public int Distance { get; set; }
        /// <summary>Đang phải xong ngay: bước nào cần dữ liệu nền thì tự nạp tại chỗ thay vì chờ.</summary>
        public bool Immediate { get; private set; }
        public bool HasGround { get; set; }

        /// <summary>Làm một bước; null khi chunk đã xong.</summary>
        public BuildStep? Next() => _steps.MoveNext() ? _steps.Current : null;

        public void Finish()
        {
            Immediate = true;
            while (Next() != null) { }
        }

        public void FinishGround()
        {
            Immediate = true;
            while (!HasGround && Next() != null) { }
            Immediate = false;
        }
    }

    /// <summary>Dựng tiếp các chunk dở, gần trước xa sau, trong thời gian cho phép của một khung hình.</summary>
    private void ContinueChunkBuilds()
    {
        if (_builds.Count == 0) return;
        double budgetMs = _builds[0].Distance <= NearChunks ? NearBuildBudgetMs : FarBuildBudgetMs;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        for (int i = 0; i < _builds.Count;)
        {
            var step = _builds[i].Next();
            if (step == null) _builds.RemoveAt(i);
            else if (step == BuildStep.Waiting) i++;
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= budgetMs) return;
        }
    }

    private IEnumerable<BuildStep> ChunkBuildSteps(ChunkBuild build)
    {
        foreach (var step in BuildChunkGround(build)) yield return step;
        foreach (var step in BuildChunkDoodads(build)) yield return step;
        foreach (var step in BuildChunkNpcs(build)) yield return step;
    }

    private void EnsureCoreNpcsPlaced()
    {
        if (_coreNpcsPlaced || Terrain == null) return;
        _coreNpcsPlaced = true;
        var coreNpcs = new (string id, string name, float x, float z, string glb)[]
        {
            ("npc_su_gia_tan_thu", "Sứ Giả Tân Thủ [Nhiệm Vụ]", -322f, 326f, "war3mapImported/NPC_18.glb"),
            ("npc_tiem_duoc", "Chủ Tiệm Dược Phẩm [Cửa Hàng]", -310f, 326f, "war3mapImported/NPC_65.glb"),
            ("npc_su_gia_tang_kiem", "Sứ Giả Tàng Kiếm [Phụ Bản]", -322f, 334f, "war3mapImported/NPC_51.glb"),
            ("npc_quan_ly_bang", "Quản Lý Bang Hội [Bang / Kim Xà]", -310f, 334f, "war3mapImported/NPC_54.glb"),
            ("npc_chuyen_sinh", "Bắc Đẩu Lão Nhân [Chuyển Sinh]", -316f, 320f, "war3mapImported/NPC_thanduchannhan.glb")
        };
        for (int i = 0; i < coreNpcs.Length; i++)
        {
            var (id, name, nx, nz, glb) = coreNpcs[i];
            (nx, nz) = MapPoint(nx, nz);
            float ny = Terrain.SampleHeightAtWorld(nx, nz);
            Vector3 pos = new(nx, ny, nz);
            var npcNode = CreateSpawnVisual($"NPC_{id}", name, glb, isFriendlyNpc: true, pos);
            _spawnsRoot.AddChild(npcNode);
            _interactiveNpcs.Add((id, name, pos, npcNode));
            LoadedSpawnCount++;
        }
    }

    private IEnumerable<BuildStep> BuildChunkGround(ChunkBuild build)
    {
        var terrain = Terrain!;
        int cellX = build.X * TerrainChunkBuilder.ChunkCells, cellY = build.Y * TerrainChunkBuilder.ChunkCells;
        var arrays = Task.Run(() => TerrainChunkBuilder.BuildChunkArrays(terrain, cellX, cellY));
        while (!arrays.IsCompleted && !build.Immediate) yield return BuildStep.Waiting;

        var (ground, water) = arrays.GetAwaiter().GetResult();
        build.Root.AddChild(new MeshInstance3D
        {
            Name = "Ground",
            Mesh = TerrainChunkBuilder.ToMesh(ground),
            MaterialOverride = ActiveTerrainMaterial ?? CreateFallbackTerrainMat()
        });
        if (water != null)
        {
            build.Root.AddChild(new MeshInstance3D
            {
                Name = "Water",
                Mesh = TerrainChunkBuilder.ToMesh(water),
                MaterialOverride = ActiveWaterMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
        build.HasGround = true;
        yield return BuildStep.Worked;
    }

    private IEnumerable<BuildStep> BuildChunkDoodads(ChunkBuild build)
    {
        var (chunkRoot, key) = (build.Root, (build.X, build.Y));
        if (Terrain == null || !_doodadsByChunk.TryGetValue(key, out var chunkDoodads) || chunkDoodads.Count == 0)
            yield break;

        var byType = new Dictionary<string, List<DoodadEntry>>();
        foreach (var d in chunkDoodads)
        {
            // Khi ở trong phụ bản, chỉ dựng doodad nằm trong đúng rect WC3 của phụ bản đó (chặn tuyệt đối nhà/tường map kế bên đè sang!)
            if (CurrentZone.HasWc3Bounds && !CurrentZone.ContainsWc3(d.X, d.Y)) continue;
            if (!byType.TryGetValue(d.Id, out var list))
            {
                list = new List<DoodadEntry>();
                byType[d.Id] = list;
            }
            list.Add(d);
        }
        // Gọi trước mọi model chunk này cần để luồng nền nạp nối nhau.
        if (!build.Immediate)
            foreach (string id in byType.Keys) DoodadMeshesReady(id);

        foreach (var (doodId, list) in byType)
        {
            while (!build.Immediate && !DoodadMeshesReady(doodId)) yield return BuildStep.Waiting;
            var parts = TryLoadDoodadGlbMeshes(doodId);
            bool isTree = doodId.StartsWith("LT") || doodId.StartsWith("AT") || doodId.StartsWith("WT") || doodId.StartsWith("VT");

            if (parts != null && parts.Count > 0)
            {
                for (int p = 0; p < parts.Count; p++)
                {
                    var (mesh, localXform) = parts[p];
                    var mm = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                        Mesh = mesh,
                        InstanceCount = list.Count
                    };
                    for (int i = 0; i < list.Count; i++)
                    {
                        var d = list[i];
                        mm.SetInstanceTransform(i, DoodadInstanceTransform(d) * localXform);
                    }
                    chunkRoot.AddChild(new MultiMeshInstance3D
                    {
                        Name = $"Doodad_{doodId}_p{p}_{list.Count}",
                        Multimesh = mm
                    });
                }
            }
            else if (isTree)
            {
                var mm = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    Mesh = _fallbackTreeMesh,
                    InstanceCount = list.Count
                };
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i];
                    Vector3 pos = Terrain.Wc3ToGodot(d.X, d.Y, d.Z);
                    pos.Y = Terrain.SampleHeightAtWorld(pos.X, pos.Z) + 1.3f;
                    var basis = Basis.FromEuler(new Vector3(0f, d.Angle, 0f))
                        .Scaled(new Vector3(
                            Mathf.Clamp(d.Scale.Length > 0 ? d.Scale[0] : 1f, 0.3f, 3.0f),
                            Mathf.Clamp(d.Scale.Length > 2 ? d.Scale[2] : 1f, 0.3f, 3.0f),
                            Mathf.Clamp(d.Scale.Length > 1 ? d.Scale[1] : 1f, 0.3f, 3.0f)));
                    mm.SetInstanceTransform(i, new Transform3D(basis, pos));
                }
                chunkRoot.AddChild(new MultiMeshInstance3D
                {
                    Name = $"Doodad_{doodId}_{list.Count}",
                    Multimesh = mm,
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(0.18f, 0.42f, 0.16f),
                        Roughness = 0.85f
                    }
                });
            }
            // Non-tree doodads without visible geometry (e.g. WC3 invisible pathing/sound/VFX helpers) are cleanly skipped instead of drawing brown boxes.
            _chunkDoodadCounts[key] = _chunkDoodadCounts.GetValueOrDefault(key) + list.Count;
            LoadedDoodadCount += list.Count;
            yield return BuildStep.Worked;
        }
    }

    private IEnumerable<BuildStep> BuildChunkNpcs(ChunkBuild build)
    {
        var key = (build.X, build.Y);
        if (Terrain == null || !_npcsByChunk.TryGetValue(key, out var npcs) || npcs.Count == 0)
            yield break;

        int count = 0;
        foreach (var sp in npcs)
        {
            Vector3 pos = Terrain.Wc3ToGodot(sp.X, sp.Y, 0);
            pos.Y = Terrain.SampleHeightAtWorld(pos.X, pos.Z);

            string? relModel = sp.GlbRel;
            if (string.IsNullOrWhiteSpace(relModel) && !string.IsNullOrWhiteSpace(sp.Model))
            {
                relModel = sp.Model.Replace('\\', '/').TrimStart('/');
                if (relModel.EndsWith(".mdx", StringComparison.OrdinalIgnoreCase) || relModel.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
                    relModel = relModel[..^4] + ".glb";
                else if (!relModel.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                    relModel += ".glb";
            }

            float scale = sp.ModelScale > 0.05f ? Mathf.Clamp(sp.ModelScale, 0.35f, 3.5f) : 1.0f;
            while (!build.Immediate && !string.IsNullOrWhiteSpace(relModel)
                   && !VLKT.Presentation.VfxSidecarLoader.TemplateReady(Path.Combine(RawDataDir, "models", relModel)))
                yield return BuildStep.Waiting;
            var marker = CreateSpawnVisual($"NPC_{sp.UnitId}_{count}", sp.Name, relModel, isFriendlyNpc: true, pos, scale);
            marker.Rotation = new Vector3(0, Mathf.DegToRad(sp.FacingDeg), 0);
            build.Root.AddChild(marker);
            string mappedNpcId = ResolveInteractiveNpcId(sp.Name);
            if (!_chunkInteractiveNpcs.TryGetValue(key, out var interList))
            {
                interList = new List<(string, string, Vector3, string)>();
                _chunkInteractiveNpcs[key] = interList;
            }
            interList.Add((mappedNpcId, sp.Name, pos, sp.UnitId ?? ""));
            if (!_chunkNpcNodes.TryGetValue(key, out var nodeList))
                _chunkNpcNodes[key] = nodeList = new List<(string, Node3D)>();
            nodeList.Add((sp.UnitId ?? "", marker));
            count++;
            _chunkNpcCounts[key] = count;
            LoadedSpawnCount++;
            yield return BuildStep.Worked;
        }
    }

    private void RebuildZoneDoodads(ZoneDefinition zone)
    {
        foreach (Node c in _doodadsRoot.GetChildren()) c.QueueFree();
        LoadedDoodadCount = 0;
        if (_doodadData == null || Terrain == null) return;

        // Compute world bounds of active chunks
        float minWx = Terrain.Meta.OffsetX + zone.MinChunkX * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        float maxWx = Terrain.Meta.OffsetX + (zone.MaxChunkX + 1) * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        float minWy = Terrain.Meta.OffsetY + zone.MinChunkY * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        float maxWy = Terrain.Meta.OffsetY + (zone.MaxChunkY + 1) * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;

        var byType = new Dictionary<string, List<DoodadEntry>>();
        foreach (var d in _doodadData.Doodads)
        {
            if (d.X < minWx || d.X > maxWx || d.Y < minWy || d.Y > maxWy) continue;
            if (HiddenDoodadIds.Contains(d.Id)) continue;
            if (!byType.TryGetValue(d.Id, out var list))
            {
                list = new List<DoodadEntry>();
                byType[d.Id] = list;
            }
            list.Add(d);
        }

        // Render each doodad type with MultiMeshInstance3D using ALL mesh parts of its extracted GLB
        var treeMesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.7f, Height = 2.6f, RadialSegments = 6 };
        var propMesh = new BoxMesh { Size = new Vector3(1.1f, 1.4f, 1.1f) };

        foreach (var (doodId, list) in byType)
        {
            var parts = TryLoadDoodadGlbMeshes(doodId);
            bool isTree = doodId.StartsWith("LT") || doodId.StartsWith("AT") || doodId.StartsWith("WT") || doodId.StartsWith("VT");

            if (parts != null && parts.Count > 0)
            {
                for (int p = 0; p < parts.Count; p++)
                {
                    var (mesh, localXform) = parts[p];
                    var mm = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                        Mesh = mesh,
                        InstanceCount = list.Count
                    };
                    for (int i = 0; i < list.Count; i++)
                    {
                        var d = list[i];
                        mm.SetInstanceTransform(i, DoodadInstanceTransform(d) * localXform);
                    }
                    var mmi = new MultiMeshInstance3D
                    {
                        Name = $"Doodad_{doodId}_p{p}_{list.Count}",
                        Multimesh = mm
                    };
                    _doodadsRoot.AddChild(mmi);
                }
            }
            else
            {
                var mm = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    Mesh = isTree ? treeMesh : propMesh,
                    InstanceCount = list.Count
                };
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i];
                    Vector3 pos = Terrain.Wc3ToGodot(d.X, d.Y, d.Z);
                    pos.Y = Terrain.SampleHeightAtWorld(pos.X, pos.Z) + (isTree ? 1.3f : 0.7f);
                    var basis = Basis.FromEuler(new Vector3(0f, d.Angle, 0f))
                        .Scaled(new Vector3(
                            Mathf.Clamp(d.Scale.Length > 0 ? d.Scale[0] : 1f, 0.3f, 3.0f),
                            Mathf.Clamp(d.Scale.Length > 2 ? d.Scale[2] : 1f, 0.3f, 3.0f),
                            Mathf.Clamp(d.Scale.Length > 1 ? d.Scale[1] : 1f, 0.3f, 3.0f)));
                    mm.SetInstanceTransform(i, new Transform3D(basis, pos));
                }
                var mmi = new MultiMeshInstance3D
                {
                    Name = $"Doodad_{doodId}_{list.Count}",
                    Multimesh = mm,
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = isTree ? new Color(0.18f, 0.42f, 0.16f) : new Color(0.55f, 0.49f, 0.42f),
                        Roughness = 0.85f
                    }
                };
                _doodadsRoot.AddChild(mmi);
            }
            LoadedDoodadCount += list.Count;
        }
    }

    /// <summary>File GLB của một loại doodad; null nếu loại này không có model trên đĩa.</summary>
    private string? DoodadGlbPath(string doodId)
    {
        if (_doodadTypes == null || !_doodadTypes.TryGetValue(doodId, out var dt) || string.IsNullOrWhiteSpace(dt.File)) return null;
        string rel = dt.File.Replace('\\', '/').TrimStart('/');
        if (rel.EndsWith(".mdx", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
            rel = rel[..^4];
        string glbPath = Path.Combine(RawDataDir, "models", rel + ".glb");
        return File.Exists(glbPath) ? glbPath : null;
    }

    /// <summary>File GLB đã đọc và dựng cảnh, còn chờ luồng chính lấy mesh ra; Root null khi file hỏng.</summary>
    private readonly record struct DoodadScene(Node? Root, DoodadSurfaceMaterials.GlbContext? Context);

    // _doodadsLoading chỉ dùng trên luồng chính; _doodadsLoaded là chỗ luồng nền trả kết quả.
    private readonly HashSet<string> _doodadsLoading = new();
    private readonly ConcurrentQueue<(string doodId, DoodadScene scene)> _doodadsLoaded = new();

    /// <summary>True khi <see cref="TryLoadDoodadGlbMeshes"/> trả lời được mà không phải đọc đĩa; chưa thì xếp cho luồng nền nạp.</summary>
    private bool DoodadMeshesReady(string doodId)
    {
        while (_doodadsLoaded.TryDequeue(out var item))
        {
            _doodadsLoading.Remove(item.doodId);
            if (_doodadMeshCache.ContainsKey(item.doodId)) item.scene.Root?.Free();
            else TakeDoodadMeshes(item.doodId, item.scene);
        }
        if (_doodadMeshCache.ContainsKey(doodId) || !VLKT.Presentation.BackgroundLoader.CanLoadModels) return true;
        if (_doodadsLoading.Contains(doodId)) return false;
        if (DoodadGlbPath(doodId) is not { } glbPath) return true;

        _doodadsLoading.Add(doodId);
        VLKT.Presentation.BackgroundLoader.Run(() =>
        {
            var scene = default(DoodadScene);
            try
            {
                scene = ReadDoodadScene(glbPath);
            }
            finally
            {
                _doodadsLoaded.Enqueue((doodId, scene));
            }
        });
        return false;
    }

    private List<(Mesh mesh, Transform3D localXform)>? TryLoadDoodadGlbMeshes(string doodId)
    {
        if (_doodadMeshCache.TryGetValue(doodId, out var cached)) return cached;
        if (DoodadGlbPath(doodId) is not { } glbPath)
        {
            _doodadMeshCache[doodId] = null;
            return null;
        }

        _doodadGlbLoadTimer.Start();
        try
        {
            return TakeDoodadMeshes(doodId, ReadDoodadScene(glbPath));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldManager] Không nạp được model doodad {doodId} ({glbPath}): {ex.Message}");
            _doodadMeshCache[doodId] = null;
            return null;
        }
        finally
        {
            _doodadGlbLoadTimer.Stop();
        }
    }

    /// <summary>Đọc GLB và dựng cảnh chưa gắn vào cây; gọi được từ luồng nền.</summary>
    private DoodadScene ReadDoodadScene(string glbPath)
    {
        var doc = new GltfDocument();
        var state = new GltfState();
        return doc.AppendFromFile(glbPath, state) == Error.Ok
            ? new DoodadScene(doc.GenerateScene(state), _doodadMaterials.ReadContext(glbPath, state))
            : default;
    }

    private List<(Mesh mesh, Transform3D localXform)>? TakeDoodadMeshes(string doodId, DoodadScene scene)
    {
        var list = new List<(Mesh, Transform3D)>();
        if (scene.Context != null) CollectMeshInstances(scene.Root, Transform3D.Identity, list, scene.Context);
        scene.Root?.Free();
        return _doodadMeshCache[doodId] = list.Count > 0 ? list : null;
    }

    private void CollectMeshInstances(Node? node, Transform3D parentXform, List<(Mesh, Transform3D)> outList,
                                      DoodadSurfaceMaterials.GlbContext ctx)
    {
        if (node == null) return;
        Transform3D xform = node is Node3D n3 ? parentXform * n3.Transform : parentXform;
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            int surfCount = mi.Mesh.GetSurfaceCount();
            bool surfaceIsGeoset = ctx.Sidecar != null && ctx.Sidecar.Geosets.Count == surfCount;
            bool hasAnyValidSurface = false;
            for (int s = 0; s < surfCount; s++)
            {
                Material? mat = mi.GetActiveMaterial(s);
                bool isWhitePlaceholder = mat is StandardMaterial3D sm
                    && sm.AlbedoTexture == null
                    && sm.AlbedoColor.R > 0.9f && sm.AlbedoColor.G > 0.9f && sm.AlbedoColor.B > 0.9f;
                if (!isWhitePlaceholder)
                {
                    hasAnyValidSurface = true;
                    // Gán vật liệu lên chính Mesh (MultiMesh không giữ override của MeshInstance3D):
                    // vật liệu đã sửa cộng sáng, hoặc gốc/semi tuỳ công tắc.
                    if (mat is StandardMaterial3D textured)
                        _doodadMaterials.Apply(mi.Mesh, s, textured, ctx, surfaceIsGeoset);
                    else if (mi.GetSurfaceOverrideMaterial(s) is { } ov)
                        mi.Mesh.SurfaceSetMaterial(s, ov);
                }
                else if (surfCount > 1)
                {
                    // Make stray untextured white placeholder surfaces invisible instead of dropping the whole multi-surface building
                    mi.Mesh.SurfaceSetMaterial(s, new StandardMaterial3D
                    {
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        AlbedoColor = new Color(1f, 1f, 1f, 0f)
                    });
                }
            }
            if (hasAnyValidSurface)
            {
                outList.Add((mi.Mesh, xform));
            }
        }
        foreach (Node c in node.GetChildren())
            CollectMeshInstances(c, xform, outList, ctx);
    }

    private void RebuildZoneSpawns(ZoneDefinition zone)
    {
        foreach (Node c in _spawnsRoot.GetChildren()) c.QueueFree();
        _interactiveNpcs.Clear();
        LoadedSpawnCount = 0;
        if (Terrain == null) return;

        // 1. Place the 5 core interactive Biện Kinh NPCs right around the Kỳ Lân plaza
        if (zone.Id == "bien_kinh" || zone.Id == "toan_map")
        {
            var coreNpcs = new (string id, string name, float x, float z, string glb)[]
            {
                ("npc_su_gia_tan_thu", "Sứ Giả Tân Thủ [Nhiệm Vụ]", -322f, 326f, "war3mapImported/NPC_18.glb"),
                ("npc_tiem_duoc", "Chủ Tiệm Dược Phẩm [Cửa Hàng]", -310f, 326f, "war3mapImported/NPC_65.glb"),
                ("npc_su_gia_tang_kiem", "Sứ Giả Tàng Kiếm [Phụ Bản]", -322f, 334f, "war3mapImported/NPC_51.glb"),
                ("npc_quan_ly_bang", "Quản Lý Bang Hội [Bang / Kim Xà]", -310f, 334f, "war3mapImported/NPC_54.glb"),
                ("npc_chuyen_sinh", "Bắc Đẩu Lão Nhân [Chuyển Sinh]", -316f, 320f, "war3mapImported/NPC_thanduchannhan.glb")
            };
            for (int i = 0; i < coreNpcs.Length; i++)
            {
                var (id, name, nx, nz, glb) = coreNpcs[i];
                (nx, nz) = MapPoint(nx, nz);
                float ny = Terrain.SampleHeightAtWorld(nx, nz);
                Vector3 pos = new(nx, ny, nz);
                var npcNode = CreateSpawnVisual($"NPC_{id}", name, glb, isFriendlyNpc: true, pos);
                _spawnsRoot.AddChild(npcNode);
                _interactiveNpcs.Add((id, name, pos, npcNode));
                LoadedSpawnCount++;
            }
        }

        // 2. Place ONLY friendly map NPCs from world-spawns.json (nY3fg + nfni, neutral_passive).
        // Hostile creeps (dfvn/zqo) and world bosses (iroz) are managed by CoopNetworkManager & rendered in MainController
        // so there are ZERO duplicate static markers and every hostile mob/boss is combat-active with its real model.
        IEnumerable<SpawnEntry>? npcSource = _worldSpawnsData?.Npcs;
        if (npcSource == null && _spawnsData != null)
            npcSource = System.Linq.Enumerable.Where(_spawnsData.Spawns, s => s.Owner == "neutral_passive");
        if (npcSource == null) return;

        float minWx = Terrain.Meta.OffsetX + zone.MinChunkX * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        float maxWx = Terrain.Meta.OffsetX + (zone.MaxChunkX + 1) * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        float minWy = Terrain.Meta.OffsetY + zone.MinChunkY * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;
        float maxWy = Terrain.Meta.OffsetY + (zone.MaxChunkY + 1) * TerrainChunkBuilder.ChunkCells * Terrain.Meta.TileSize;

        foreach (var sp in npcSource)
        {
            if (sp.X < minWx || sp.X > maxWx || sp.Y < minWy || sp.Y > maxWy) continue;
            Vector3 pos = Terrain.Wc3ToGodot(sp.X, sp.Y, 0);
            pos.Y = Terrain.SampleHeightAtWorld(pos.X, pos.Z);

            string? relModel = sp.GlbRel;
            if (string.IsNullOrWhiteSpace(relModel) && !string.IsNullOrWhiteSpace(sp.Model))
            {
                relModel = sp.Model.Replace('\\', '/').TrimStart('/');
                if (relModel.EndsWith(".mdx", StringComparison.OrdinalIgnoreCase) || relModel.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
                    relModel = relModel[..^4] + ".glb";
                else if (!relModel.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                    relModel += ".glb";
            }

            float scale = sp.ModelScale > 0.05f ? Mathf.Clamp(sp.ModelScale, 0.35f, 3.5f) : 1.0f;
            var marker = CreateSpawnVisual($"NPC_{sp.UnitId}_{LoadedSpawnCount}", sp.Name, relModel, isFriendlyNpc: true, pos, scale);
            marker.Rotation = new Vector3(0, Mathf.DegToRad(sp.FacingDeg), 0);
            _spawnsRoot.AddChild(marker);
            LoadedSpawnCount++;
        }
    }

    private Node3D CreateSpawnVisual(string nodeName, string labelText, string? relGlbPath, bool isFriendlyNpc, Vector3 pos, float modelScale = 1.0f)
    {
        var marker = new Node3D { Name = nodeName, Position = pos };
        Node3D? modelNode = null;
        if (!string.IsNullOrWhiteSpace(relGlbPath))
        {
            string fullGlb = Path.Combine(RawDataDir, "models", relGlbPath);
            modelNode = VLKT.Presentation.VfxSidecarLoader.LoadModelWithVfx(fullGlb);
        }

        float labelHeight = 2.15f;
        if (modelNode != null)
        {
            float rawH = VLKT.Presentation.ModelBounds.MeasureInStandPose(modelNode, this, out _, out _);
            float effectiveScale = modelScale;
            if (isFriendlyNpc && rawH > 0.1f)
            {
                float renderedH = rawH * modelScale;
                // NPC thân thiện giữ trong khoảng chiều cao người (cùng hệ số phóng chung với nhân vật)
                float clampedH = Mathf.Clamp(renderedH, (float)VLKT.Core.ActorVisualSize.Height(VLKT.Core.ActorVisualSize.NpcMinHeight), (float)VLKT.Core.ActorVisualSize.Height(VLKT.Core.ActorVisualSize.NpcMaxHeight));
                effectiveScale = Mathf.Clamp(clampedH / rawH, 0.12f, 6.0f);
            }
            modelNode.Scale = new Vector3(effectiveScale, effectiveScale, effectiveScale);
            if (rawH > 0.1f) labelHeight = Mathf.Clamp(rawH * effectiveScale + 0.35f, 1.85f, 3.4f);
            marker.AddChild(modelNode);
            _ = new VLKT.Presentation.ActorAnimator(modelNode);
        }
        else
        {
            var mesh = new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.35f, Height = 1.35f },
                Position = new Vector3(0, 0.72f, 0),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = isFriendlyNpc ? new Color(0.22f, 0.72f, 0.92f) : new Color(0.85f, 0.28f, 0.22f)
                }
            };
            marker.AddChild(mesh);
        }

        if (isFriendlyNpc)
        {
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.44f, OuterRadius = 0.50f },
                Position = new Vector3(0, 0.05f, 0),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.35f, 0.82f, 0.92f, 0.52f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    EmissionEnabled = true,
                    Emission = new Color(0.25f, 0.75f, 0.90f),
                    EmissionEnergyMultiplier = 0.65f
                }
            };
            marker.AddChild(ring);
        }

        // Tên vẽ 2D theo pixel (OverheadBarLayer) để đọc được ở mọi mức zoom
        marker.AddChild(VLKT.Presentation.OverheadName.Create(labelText, isFriendlyNpc ? Colors.Gold : Colors.White, isBoss: false, new Vector3(0, labelHeight, 0)));
        return marker;
    }

    private static void PlayStandAnim(Node node)
    {
        if (node is AnimationPlayer ap)
        {
            foreach (string a in ap.GetAnimationList())
            {
                if (a.Contains("Stand", StringComparison.OrdinalIgnoreCase)) { ap.Play(a); return; }
            }
        }
        foreach (Node c in node.GetChildren()) PlayStandAnim(c);
    }

    private static string ResolveInteractiveNpcId(string? npcName)
    {
        if (string.IsNullOrWhiteSpace(npcName)) return "npc_giang_ho";

        static bool Has(string s, string kw) => s.Contains(kw, StringComparison.OrdinalIgnoreCase);

        // 1. Shops & Core Services (authentic VLKT v2.396 roles)
        if (Has(npcName, "Dược Điếm") || Has(npcName, "Tiệm Dược") || Has(npcName, "Đại Phu") || Has(npcName, "Bách Thảo")) return "npc_tiem_duoc";
        if (Has(npcName, "Trang Phục")) return "npc_tiem_trang_phuc";
        if (Has(npcName, "Thợ Rèn")) return "npc_tho_ren";
        if (Has(npcName, "Tạp Hóa") || Has(npcName, "Tửu Lầu") || Has(npcName, "Thương Nhân")) return "npc_tap_hoa";
        if (Has(npcName, "Mã Phu")) return "npc_ma_phu";
        if (Has(npcName, "Thủ Khố")) return "npc_thu_kho";
        if (Has(npcName, "Xa Phu") || Has(npcName, "Thần Hành Thái Bảo")) return "npc_xa_phu";
        if (Has(npcName, "Võ Sư")) return "npc_vo_su";
        if (Has(npcName, "Bang Hội")) return "npc_quan_ly_bang";
        if (Has(npcName, "Bắc Đẩu") || Has(npcName, "Chuyển Sinh")) return "npc_chuyen_sinh";

        // 2. Sect Masters (10 Chưởng Môn -> Mật Thất Sư Môn + Kỹ năng + Trang bị)
        if (Has(npcName, "Chưởng Môn")) return "npc_chuong_mon";

        // 3. All 15 Dungeon Envoys matching dungeons.json
        if (Has(npcName, "Tàng Kiếm")) return "npc_su_gia_tang_kiem";
        if (Has(npcName, "Thần Du Chân Nhân") || Has(npcName, "Vân Du Chân Nhân") || Has(npcName, "Thái Hư")) return "npc_dg_thai_hu";
        if (Has(npcName, "Tử Quang Các")) return "npc_dg_tu_quang_cac";
        if (Has(npcName, "Sát Thủ Oa Oa") || Has(npcName, "Sát Thủ Đường")) return "npc_dg_sat_thu_duong";
        if (Has(npcName, "Tượng Thần Bí") || Has(npcName, "Tần Bất Trí") || Has(npcName, "Huyết Hồn Thạch")) return "npc_dg_tan_lang";
        if (Has(npcName, "Long Môn") || Has(npcName, "Tiểu Nhị")) return "npc_dg_yen_tiec_long_mon";
        if (Has(npcName, "Nhạn Môn Quan") || Has(npcName, "Quách Quân Bằng") || Has(npcName, "Phiêu Kỵ") || Has(npcName, "Dương Nghiệp") || Has(npcName, "Dương Tôn Bảo") || Has(npcName, "Mộc Quế Anh") || Has(npcName, "Tổng Binh")) return "npc_dg_thien_mon_tran";
        if (Has(npcName, "Thạch Cổ") || Has(npcName, "Thư Đồng") || Has(npcName, "Tô Tinh Hà")) return "npc_dg_thu_vien_thach_co";
        if (Has(npcName, "Huyền Diệt") || Has(npcName, "Cổ Dương Thú")) return "npc_dg_quy_mon_hoi_lang";
        if (Has(npcName, "Tống Giang") || Has(npcName, "Lương Sơn")) return "npc_dg_luong_son_bac";
        if (Has(npcName, "Tế Đàn") || Has(npcName, "Đài Kim Kiếm") || Has(npcName, "Đài Mộc Kiếm") || Has(npcName, "Đài Thủy Kiếm") || Has(npcName, "Đài Hỏa Kiếm") || Has(npcName, "Đài Thổ Kiếm")) return "npc_dg_trieu_hoi_boss";
        if (Has(npcName, "Nam Nhân Thần Bí") || Has(npcName, "Đoàn Tố Thuận") || Has(npcName, "Thác Bạc") || Has(npcName, "Nhất Phẩm Đường")) return "npc_dg_nhat_pham_duong";
        if (Has(npcName, "Tập Nguyên") || Has(npcName, "Vô Danh Tăng") || Has(npcName, "Quang Minh")) return "npc_dg_quang_minh_dinh";
        if (Has(npcName, "Thế Ngoại Cao Nhân") || Has(npcName, "Bạch Tiên Sinh") || Has(npcName, "Yêu Tháp")) return "npc_dg_cuu_tang_yeu_thap";

        // 4. Quest givers & Event Envoys
        if (Has(npcName, "Dã Tẩu") || Has(npcName, "Bảng Cáo Thị") || Has(npcName, "Bách Hiểu Sinh") || Has(npcName, "Khấu Chuẩn") || Has(npcName, "Thái Thú") || Has(npcName, "Bổ Đầu")) return "npc_da_tau";
        if (Has(npcName, "Đặc Sứ") || Has(npcName, "Tân Thủ") || Has(npcName, "Sứ Giả Sự Kiện")) return "npc_su_gia_tan_thu";

        // 5. All other friendly NPCs remain interactive with their real map name, sell tab & map access
        return "npc_giang_ho";
    }

    private Node3D? _dungeonStageNpcNode;

    /// <summary>Triệu hồi hoặc xóa NPC chuyển ải động trong phụ bản (cho người chơi nhặt đồ xong mới bấm chuyển ải).</summary>
    public void SetDungeonStageNpc(bool active, float x, float z, string npcName)
    {
        if (_dungeonStageNpcNode != null && GodotObject.IsInstanceValid(_dungeonStageNpcNode))
            _dungeonStageNpcNode.QueueFree();
        _dungeonStageNpcNode = null;
        _interactiveNpcs.RemoveAll(n => n.npcId == "npc_dungeon_next_stage");

        if (!active || Terrain == null) return;
        float y = Terrain.SampleHeightAtWorld(x, z);
        Vector3 pos = new(x, y, z);
        string? relModel = _npcModelPool.Count > 0 ? _npcModelPool[0] : null;
        string label = string.IsNullOrWhiteSpace(npcName) ? "Sứ Giả Chuyển Ải [Qua Ải]" : npcName;
        var npcNode = CreateSpawnVisual("NPC_dungeon_next_stage", label, relModel, isFriendlyNpc: true, pos);
        _spawnsRoot.AddChild(npcNode);
        _dungeonStageNpcNode = npcNode;
        _interactiveNpcs.Add(("npc_dungeon_next_stage", label, pos, npcNode));
    }

    private readonly List<(string npcId, string name, Vector3 pos, string rawUnitId, Node3D node)> _eventNpcs = new();

    /// <summary>NPC do host tạo theo hoạt động (Cao Thủ Môn Phái...): thay toàn bộ danh sách.</summary>
    public void SetEventNpcs(IEnumerable<(string id, string rawUnitId, string name, float x, float z, string? glbRel, float scale)> npcs)
    {
        foreach (var e in _eventNpcs)
            if (GodotObject.IsInstanceValid(e.node)) e.node.QueueFree();
        _eventNpcs.Clear();
        if (Terrain == null) return;
        foreach (var n in npcs)
        {
            Vector3 pos = new(n.x, Terrain.SampleHeightAtWorld(n.x, n.z), n.z);
            string? model = n.glbRel ?? (_npcModelPool.Count > 0 ? _npcModelPool[0] : null);
            var node = CreateSpawnVisual($"NPC_event_{n.id}", n.name, model, isFriendlyNpc: true, pos, n.scale);
            _spawnsRoot.AddChild(node);
            _eventNpcs.Add((n.id, n.name, pos, n.rawUnitId, node));
        }
    }

    public (string npcId, string name, Vector3 pos, string rawUnitId)? FindNearestNpc(Vector3 worldPos, float maxDist = 3.2f)
    {
        (string, string, Vector3, string)? best = null;
        float bestD = maxDist;
        foreach (var (id, name, pos, raw, _) in _eventNpcs)
        {
            float d = new Vector2(pos.X - worldPos.X, pos.Z - worldPos.Z).Length();
            if (d < bestD) { bestD = d; best = (id, name, pos, raw); }
        }
        foreach (var (id, name, pos, _) in _interactiveNpcs)
        {
            float d = new Vector2(pos.X - worldPos.X, pos.Z - worldPos.Z).Length();
            if (d < bestD) { bestD = d; best = (id, name, pos, ""); }
        }
        foreach (var list in _chunkInteractiveNpcs.Values)
        {
            foreach (var (id, name, pos, rawUnitId) in list)
            {
                float d = new Vector2(pos.X - worldPos.X, pos.Z - worldPos.Z).Length();
                if (d < bestD) { bestD = d; best = (id, name, pos, rawUnitId); }
            }
        }
        return best;
    }

    private static StandardMaterial3D CreateFallbackTerrainMat() => new()
    {
        VertexColorUseAsAlbedo = true,
        Roughness = 0.92f,
        Metallic = 0.0f
    };

    private static StandardMaterial3D CreateFallbackWaterMat() => new()
    {
        AlbedoColor = new Color(0.12f, 0.42f, 0.62f, 0.78f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.12f,
        Metallic = 0.15f
    };
}
