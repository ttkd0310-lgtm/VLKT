using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace VLKT.Presentation;

public sealed class VfxSidecar
{
    public string Name { get; set; } = "";
    public List<VfxSequenceDef> Sequences { get; set; } = new();
    public List<VfxMaterialDef> Materials { get; set; } = new();
    public List<VfxGeosetDef> Geosets { get; set; } = new();
    public List<ParticleEmitter2Def> ParticleEmitters2 { get; set; } = new();
    public List<LightDef> Lights { get; set; } = new();
}

public sealed class VfxSequenceDef
{
    public string Name { get; set; } = "";
    public double StartMs { get; set; }
    public double EndMs { get; set; }
}

public sealed class VfxMaterialDef
{
    public int Index { get; set; }
    public List<VfxLayerDef> Layers { get; set; } = new();
}

public sealed class VfxLayerDef
{
    public int FilterMode { get; set; }
    public string? Texture { get; set; }
    public bool TwoSided { get; set; }
    public bool Unshaded { get; set; }
    public float Alpha { get; set; } = 1f;
    public VfxGeosetTracksDef? Tracks { get; set; }
}

public sealed class VfxGeosetDef
{
    public int Index { get; set; }
    public int MaterialId { get; set; }
    public float Alpha { get; set; } = 1f;
    public VfxGeosetTracksDef? Tracks { get; set; }
}

public sealed class VfxGeosetTracksDef
{
    public VfxScalarTrackDef? Alpha { get; set; }
}

public sealed class VfxScalarTrackDef
{
    public List<double> Frames { get; set; } = new();
    public List<JsonElement> Values { get; set; } = new();
}

public sealed class ParticleEmitter2Def
{
    public string Name { get; set; } = "";
    public float[] Pivot { get; set; } = { 0, 0, 0 };
    public float Speed { get; set; }
    public float Gravity { get; set; }
    public float Lifespan { get; set; } = 1.0f;
    public float EmissionRate { get; set; } = 10f;
    public float Width { get; set; } = 0.5f;
    public float Length { get; set; } = 0.5f;
    public JsonElement? SegmentColors { get; set; }
    public JsonElement? SegmentScaling { get; set; }
}

public sealed class LightDef
{
    public string Name { get; set; } = "";
    public float[] Pivot { get; set; } = { 0, 0, 0 };
    public float[] Color { get; set; } = { 1, 1, 1 };
    public float Intensity { get; set; } = 1f;
    public float AttenuationEnd { get; set; } = 6f;
}

/// <summary>
/// Loads extracted .glb models + .vfx.json sidecars at runtime, fixes WC3 additive/alpha materials,
/// strips untextured white placeholder quads, and reconstructs soft-textured GPUParticles3D.
/// </summary>
public static class VfxSidecarLoader
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    private static readonly Dictionary<string, Node3D> _templateCache = new();
    // Model đang nạp ở luồng nền. _loading và _failed chỉ dùng trên luồng chính; _loaded là chỗ luồng nền trả kết quả.
    private static readonly HashSet<string> _loading = new();
    private static readonly HashSet<string> _failed = new();
    private static readonly ConcurrentQueue<(string key, Node3D? template)> _loaded = new();
    private static GradientTexture2D? _softGlowTex;

    /// <summary>Đọc sidecar .vfx.json nằm cạnh file GLB; null nếu không có hoặc lỗi.</summary>
    public static VfxSidecar? TryReadSidecarForGlb(string glbAbsolutePath)
    {
        string sidecarPath = Path.ChangeExtension(glbAbsolutePath, ".vfx.json");
        if (!File.Exists(sidecarPath)) return null;
        try
        {
            return JsonSerializer.Deserialize<VfxSidecar>(File.ReadAllText(sidecarPath), JsonOpts);
        }
        catch (System.Exception ex) when (ex is JsonException or IOException)
        {
            GD.PushWarning($"[VLKT] Sidecar lỗi {sidecarPath}: {ex.Message}");
            return null;
        }
    }

    public static void ClearCache()
    {
        BackgroundLoader.Drain();
        TakeLoaded();
        _loading.Clear();
        _failed.Clear();
        foreach (var node in _templateCache.Values)
            if (GodotObject.IsInstanceValid(node)) node.Free();
        GD.Print($"[VLKT] Released {_templateCache.Count} model templates.");
        _templateCache.Clear();
    }

    public static Texture2D GetSoftGlowTexture()
    {
        if (_softGlowTex != null) return _softGlowTex;
        var grad = new Gradient();
        grad.Colors = new[] { new Color(1f, 1f, 1f, 1f), new Color(1f, 0.92f, 0.65f, 0.55f), new Color(1f, 0.7f, 0.2f, 0f) };
        grad.Offsets = new[] { 0.0f, 0.42f, 1.0f };
        _softGlowTex = new GradientTexture2D
        {
            Gradient = grad,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
            Width = 64,
            Height = 64
        };
        return _softGlowTex;
    }

    /// <summary>
    /// True khi lấy model này ra dùng được ngay mà không phải đọc đĩa. Chưa có thì xếp cho luồng nền nạp và trả về false: nơi gọi thử
    /// lại sau. File thiếu hoặc hỏng, và khi không nạp nền được, cũng là true để nơi gọi đi tiếp đường nạp thường.
    /// </summary>
    public static bool TemplateReady(string glbAbsolutePath, bool mdxEmitters = false)
    {
        TakeLoaded();
        string key = mdxEmitters ? glbAbsolutePath + MdxKeySuffix : glbAbsolutePath;
        if (_templateCache.TryGetValue(key, out var tmpl) && GodotObject.IsInstanceValid(tmpl)) return true;
        if (!BackgroundLoader.CanLoadModels || _failed.Contains(key)) return true;
        if (_loading.Contains(key)) return false;
        if (!File.Exists(glbAbsolutePath)) return true;

        _loading.Add(key);
        GetSoftGlowTexture(); // tạo sẵn trên luồng chính, luồng nền chỉ dùng lại
        BackgroundLoader.Run(() =>
        {
            Node3D? loaded = null;
            try
            {
                loaded = LoadModelFromDisk(glbAbsolutePath, false, null, emitters: !mdxEmitters);
            }
            finally
            {
                _loaded.Enqueue((key, loaded));
            }
        });
        return false;
    }

    /// <summary>Nhận các model luồng nền đã nạp xong; model đã được nạp thường trong lúc chờ thì bỏ bản nền.</summary>
    private static void TakeLoaded()
    {
        while (_loaded.TryDequeue(out var item))
        {
            _loading.Remove(item.key);
            if (item.template == null) _failed.Add(item.key);
            else if (_templateCache.TryGetValue(item.key, out var have) && GodotObject.IsInstanceValid(have)) item.template.Free();
            else _templateCache[item.key] = item.template;
        }
    }

    private const string MdxKeySuffix = "|mdx";

    /// <summary>Model kèm bộ phát hạt đúng theo dữ liệu MDX, dùng cho ngoại hình.</summary>
    public static Node3D? LoadModelWithMdxEmitters(string glbAbsolutePath)
    {
        if (!File.Exists(glbAbsolutePath)) return null;
        string key = glbAbsolutePath + MdxKeySuffix;
        if (!_templateCache.TryGetValue(key, out var tmpl) || !GodotObject.IsInstanceValid(tmpl))
        {
            tmpl = LoadModelFromDisk(glbAbsolutePath, false, null, emitters: false);
            if (tmpl == null) return null;
            _templateCache[key] = tmpl;
        }
        if (tmpl.Duplicate() is not Node3D model) return null;
        Vfx.Mdx.MdxEmitterHost.AttachTo(model, glbAbsolutePath);
        return model;
    }

    public static Node3D? LoadModelWithVfx(string glbAbsolutePath, bool isVfxEffect = false, Color? vfxTint = null)
    {
        if (!File.Exists(glbAbsolutePath)) return null;

        // Reuse parsed GLB template for non-tinted models (mobs, NPCs, heroes) for instant instancing
        if (!isVfxEffect && vfxTint == null)
        {
            if (!_templateCache.TryGetValue(glbAbsolutePath, out var tmpl) || !GodotObject.IsInstanceValid(tmpl))
            {
                tmpl = LoadModelFromDisk(glbAbsolutePath, false, null);
                if (tmpl == null) return null;
                _templateCache[glbAbsolutePath] = tmpl;
            }
            return tmpl.Duplicate() as Node3D;
        }

        return LoadModelFromDisk(glbAbsolutePath, isVfxEffect, vfxTint);
    }

    private static Node3D? LoadModelFromDisk(string glbAbsolutePath, bool isVfxEffect, Color? vfxTint, bool emitters = true)
    {
        var doc = new GltfDocument();
        var state = new GltfState();
        var err = doc.AppendFromFile(glbAbsolutePath, state);
        if (err != Error.Ok) return null;

        var scene = doc.GenerateScene(state) as Node3D;
        if (scene == null) return null;

        VfxSidecar? vfx = null;
        string sidecarPath = Path.ChangeExtension(glbAbsolutePath, ".vfx.json");
        if (File.Exists(sidecarPath))
        {
            try
            {
                vfx = JsonSerializer.Deserialize<VfxSidecar>(File.ReadAllText(sidecarPath), JsonOpts);
            }
            catch
            {
                vfx = null;
            }
        }

        CleanWc3Materials(scene, isVfxEffect, vfxTint ?? Colors.Gold, vfx, state);

        if (!isVfxEffect)
        {
            var ap = ActorAnimator.FindAnimationPlayer(scene);
            if (ap != null) ActorAnimator.ConfigureLoopModes(ap);
        }

        if (vfx != null && emitters)
        {
            AttachVfxFromSidecar(scene, vfx, vfxTint);
        }
        return scene;
    }

    /// <summary>Mọi lớp của vật liệu có đường khoá độ mờ toàn số 0: map gốc không bao giờ vẽ mặt này.</summary>
    private static bool LayersNeverShow(VfxSidecar vfx, int materialId)
    {
        if (materialId < 0 || materialId >= vfx.Materials.Count || vfx.Materials[materialId].Layers.Count == 0) return false;
        foreach (var layer in vfx.Materials[materialId].Layers)
        {
            if (layer.Tracks?.Alpha is not { Values.Count: > 0 } track) return false;
            foreach (var v in track.Values)
                if (v.ValueKind != JsonValueKind.Number || v.GetSingle() > 0.01f) return false;
        }
        return true;
    }

    internal static HashSet<int> ComputeHiddenStandSurfaces(VfxSidecar? vfx, int surfCount)
    {
        var hidden = new HashSet<int>();
        if (vfx == null || vfx.Geosets.Count == 0 || surfCount <= 0) return hidden;

        VfxSequenceDef? stand = null;
        foreach (var s in vfx.Sequences)
        {
            string n = (s.Name ?? "").Trim();
            if (n.Equals("stand", System.StringComparison.OrdinalIgnoreCase)) { stand = s; break; }
        }
        if (stand == null)
        {
            foreach (var s in vfx.Sequences)
            {
                string n = (s.Name ?? "").Trim();
                if (n.StartsWith("stand", System.StringComparison.OrdinalIgnoreCase)
                    && !n.Contains("death", System.StringComparison.OrdinalIgnoreCase)
                    && !n.Contains("hit", System.StringComparison.OrdinalIgnoreCase)
                    && !n.Contains("alternate", System.StringComparison.OrdinalIgnoreCase)
                    && !n.Contains("work", System.StringComparison.OrdinalIgnoreCase)
                    && !n.Contains("upgrade", System.StringComparison.OrdinalIgnoreCase))
                {
                    stand = s;
                    break;
                }
            }
        }
        if (stand == null)
        {
            foreach (var s in vfx.Sequences)
            {
                string n = (s.Name ?? "").Trim();
                if (n.StartsWith("stand", System.StringComparison.OrdinalIgnoreCase)) { stand = s; break; }
            }
        }

        int count = System.Math.Min(surfCount, vfx.Geosets.Count);
        for (int s = 0; s < count; s++)
        {
            var g = vfx.Geosets[s];
            float alpha = g.Alpha;
            var track = g.Tracks?.Alpha;
            if (stand != null && track != null && track.Frames.Count > 0 && track.Values.Count > 0)
            {
                int nKeys = System.Math.Min(track.Frames.Count, track.Values.Count);
                for (int k = 0; k < nKeys; k++)
                {
                    if (track.Frames[k] <= stand.StartMs)
                    {
                        var valEl = track.Values[k];
                        if (valEl.ValueKind == JsonValueKind.Number)
                            alpha = valEl.GetSingle();
                        else if (valEl.ValueKind == JsonValueKind.Array && valEl.GetArrayLength() > 0)
                            alpha = valEl[0].GetSingle();
                    }
                    else
                    {
                        break;
                    }
                }
            }
            if (alpha < 0.05f || LayersNeverShow(vfx, g.MaterialId)) hidden.Add(s);
        }

        // Safety guard: never hide all surfaces of a model (e.g. WatchTower where Stand keys live in another clip)
        if (hidden.Count >= surfCount) hidden.Clear();
        return hidden;
    }

    internal static int ResolveSurfaceFilterMode(VfxSidecar? vfx, int surfaceIdx) =>
        ResolveSurfaceLayer(vfx, surfaceIdx)?.FilterMode ?? -1;

    /// <summary>
    /// Lớp vật liệu MDX mà GLB đã chọn làm texture chính cho surface (geoset) này: lớp có texture với filterMode thấp nhất,
    /// giống cách mdx2glb chọn. Surface thứ i của mesh doodad/unit ứng với geoset thứ i trong sidecar.
    /// </summary>
    internal static VfxLayerDef? ResolveSurfaceLayer(VfxSidecar? vfx, int surfaceIdx)
    {
        if (vfx == null || surfaceIdx < 0 || surfaceIdx >= vfx.Geosets.Count) return null;
        int matId = vfx.Geosets[surfaceIdx].MaterialId;
        if (matId < 0 || matId >= vfx.Materials.Count) return null;
        var layers = vfx.Materials[matId].Layers;
        if (layers == null || layers.Count == 0) return null;

        VfxLayerDef? best = null;
        foreach (var l in layers)
        {
            if (!string.IsNullOrEmpty(l.Texture) && (best == null || l.FilterMode < best.FilterMode))
                best = l;
        }
        return best ?? layers[0];
    }

    /// <summary>
    /// Removes untextured white WC3 ground/shadow/aura quads and Stand-hidden geosets (KGAO=0) on characters/NPCs,
    /// applies exact WC3 filterMode (Additive/AddAlpha/Modulate/Blend),
    /// and converts VFX effect materials to unshaded additive blending so black backgrounds are transparent.
    /// </summary>
    private static void CleanWc3Materials(Node node, bool isVfxEffect, Color vfxTint, VfxSidecar? vfx, GltfState state)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            int surfCount = mi.Mesh.GetSurfaceCount();
            var hiddenStandSurfaces = !isVfxEffect ? ComputeHiddenStandSurfaces(vfx, surfCount) : new HashSet<int>();
            var allHiddenSurfaces = new List<int>();
            bool allHidden = surfCount > 0;
            for (int s = 0; s < surfCount; s++)
            {
                if (!isVfxEffect && hiddenStandSurfaces.Contains(s))
                {
                    var invisible = new StandardMaterial3D
                    {
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        AlbedoColor = new Color(0, 0, 0, 0)
                    };
                    mi.SetSurfaceOverrideMaterial(s, invisible);
                    allHiddenSurfaces.Add(s);
                    continue;
                }

                var mat = mi.GetActiveMaterial(s);
                if (mat is StandardMaterial3D sm)
                {
                    if (sm.AlbedoTexture == null)
                    {
                        if (isVfxEffect)
                        {
                            var fxMat = new StandardMaterial3D
                            {
                                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                                AlbedoTexture = GetSoftGlowTexture(),
                                AlbedoColor = new Color(vfxTint.R, vfxTint.G, vfxTint.B, 0.85f),
                                EmissionEnabled = true,
                                Emission = vfxTint,
                                EmissionEnergyMultiplier = 2.4f
                            };
                            mi.SetSurfaceOverrideMaterial(s, fxMat);
                            allHidden = false;
                        }
                        else
                        {
                            // Hide pure-white untextured ground/shadow/particle quad on NPCs & heroes
                            var invisible = new StandardMaterial3D
                            {
                                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                                AlbedoColor = new Color(0, 0, 0, 0)
                            };
                            mi.SetSurfaceOverrideMaterial(s, invisible);
                            allHiddenSurfaces.Add(s);
                        }
                    }
                    else
                    {
                        allHidden = false;
                        if (isVfxEffect)
                        {
                            var fxMat = (StandardMaterial3D)sm.Duplicate();
                            fxMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                            fxMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                            fxMat.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
                            fxMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                            fxMat.AlbedoColor = new Color(vfxTint.R, vfxTint.G, vfxTint.B, 0.9f);
                            fxMat.EmissionEnabled = true;
                            fxMat.Emission = vfxTint;
                            fxMat.EmissionEnergyMultiplier = 1.8f;
                            mi.SetSurfaceOverrideMaterial(s, fxMat);
                        }
                        else
                        {
                            // WC3 robes, capes, sleeves, and hair are double-sided; prevent backface holes
                            // and apply exact WC3 filterMode (Additive/AddAlpha/Modulate) from .vfx.json sidecar
                            var charMat = (StandardMaterial3D)sm.Duplicate();
                            charMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                            int wc3Fm = ResolveSurfaceFilterMode(vfx, s);
                            if (wc3Fm == 3 || wc3Fm == 4)
                            {
                                charMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                                charMat.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
                                charMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                                charMat.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
                            }
                            else if (wc3Fm == 5)
                            {
                                charMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                                charMat.BlendMode = BaseMaterial3D.BlendModeEnum.Mul;
                                charMat.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
                            }
                            else if (charMat.Transparency == BaseMaterial3D.TransparencyEnum.Alpha)
                            {
                                if (IsBlackBackgroundAdditiveTexture(charMat.AlbedoTexture, state))
                                {
                                    charMat.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
                                    charMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                                    charMat.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
                                }
                                else
                                {
                                    charMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass;
                                }
                            }
                            mi.SetSurfaceOverrideMaterial(s, charMat);
                        }
                    }
                }
                else
                {
                    allHidden = false;
                }
            }
            if (allHiddenSurfaces.Count > 0)
                mi.SetMeta("hidden_surfaces", allHiddenSurfaces.ToArray());
            if (allHidden) mi.Visible = false;
        }

        foreach (Node c in node.GetChildren())
            CleanWc3Materials(c, isVfxEffect, vfxTint, vfx, state);
    }

    /// <summary>
    /// Kiểm tra 4 góc texture của vật liệu alphaMode=BLEND trên unit WC3:
    /// nếu >= 3 góc đen kịt và alpha đục (A > 0.85) thì đây là lớp hiệu ứng Additive (vệt kiếm, hào quang, dải lụa),
    /// cần chuyển sang BlendMode=Add để không hiện thành hình chữ nhật đen!
    /// </summary>
    private static bool IsBlackBackgroundAdditiveTexture(Texture2D? tex, GltfState state)
    {
        if (tex == null) return false;
        // Đọc lại texture từ card đồ hoạ làm khung hình phải chờ, nên giải ảnh PNG gốc nằm trong GLB.
        Image? img = ReadEmbeddedPng(tex, state) ?? tex.GetImage();
        if (img == null || img.IsEmpty()) return false;
        int w = img.GetWidth(), h = img.GetHeight();
        if (w < 4 || h < 4) return false;
        if (img.IsCompressed()) img.Decompress();

        (int x, int y)[] corners = { (1, 1), (w - 2, 1), (1, h - 2), (w - 2, h - 2) };
        int darkOpaque = 0;
        foreach (var (x, y) in corners)
        {
            Color c = img.GetPixel(x, y);
            if (c.A > 0.85f && c.R < 0.08f && c.G < 0.08f && c.B < 0.08f)
                darkOpaque++;
        }
        return darkOpaque >= 3;
    }

    /// <summary>Ảnh PNG nhúng trong GLB đã tạo ra <paramref name="tex"/>; null nếu ảnh nằm ngoài file hoặc không phải PNG.</summary>
    private static Image? ReadEmbeddedPng(Texture2D tex, GltfState state)
    {
        ulong id = tex.GetInstanceId();
        var images = state.GetImages();
        int index = 0;
        while (index < images.Count && images[index]?.GetInstanceId() != id) index++;
        if (index == images.Count || !state.Json.TryGetValue("images", out var list)) return null;
        var entries = list.AsGodotArray();
        if (index >= entries.Count || !entries[index].AsGodotDictionary().TryGetValue("bufferView", out var viewIndex)) return null;
        var view = state.GetBufferViews()[viewIndex.AsInt32()];
        byte[] data = state.GlbData;
        if (view.Buffer != 0 || view.ByteOffset + view.ByteLength > data.Length) return null;
        var png = data.AsSpan((int)view.ByteOffset, (int)view.ByteLength);
        if (png.Length < 8 || png[0] != 0x89 || png[1] != (byte)'P') return null;
        var img = new Image();
        return img.LoadPngFromBuffer(png.ToArray()) == Error.Ok ? img : null;
    }

    public static void AttachVfxFromSidecar(Node3D target, string sidecarPath, Color? tintOverride = null)
    {
        VfxSidecar? vfx;
        try
        {
            vfx = JsonSerializer.Deserialize<VfxSidecar>(File.ReadAllText(sidecarPath), JsonOpts);
        }
        catch
        {
            return;
        }
        if (vfx != null) AttachVfxFromSidecar(target, vfx, tintOverride);
    }

    public static void AttachVfxFromSidecar(Node3D target, VfxSidecar vfx, Color? tintOverride = null)
    {

        Color pCol = tintOverride ?? new Color(1f, 0.85f, 0.45f, 0.75f);
        foreach (var pe in vfx.ParticleEmitters2)
        {
            var mat = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = Mathf.Clamp(Mathf.Max(pe.Width, pe.Length) * 0.35f, 0.08f, 0.6f),
                InitialVelocityMin = Mathf.Clamp(pe.Speed * 0.5f, 0.1f, 3.0f),
                InitialVelocityMax = Mathf.Clamp(pe.Speed * 1.0f, 0.3f, 5.0f),
                Gravity = new Vector3(0f, -Mathf.Clamp(pe.Gravity, -2f, 4f), 0f),
                ScaleMin = 0.12f,
                ScaleMax = 0.28f,
                Color = pCol
            };

            var quad = new QuadMesh { Size = new Vector2(0.32f, 0.32f) };
            quad.Material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoTexture = GetSoftGlowTexture(),
                AlbedoColor = pCol,
                VertexColorUseAsAlbedo = true
            };

            var gpu = new GpuParticles3D
            {
                Name = $"VFX_{pe.Name}",
                Amount = Mathf.Clamp((int)Mathf.Max(4, pe.EmissionRate * Mathf.Max(0.3f, pe.Lifespan)), 4, 48),
                Lifetime = Mathf.Clamp(pe.Lifespan, 0.25f, 2.5f),
                ProcessMaterial = mat,
                DrawPass1 = quad,
                Position = pe.Pivot.Length >= 3 ? new Vector3(pe.Pivot[0], pe.Pivot[1], pe.Pivot[2]) : Vector3.Zero
            };
            target.AddChild(gpu);
        }

        foreach (var l in vfx.Lights)
        {
            var light = new OmniLight3D
            {
                Name = $"Light_{l.Name}",
                Position = l.Pivot.Length >= 3 ? new Vector3(l.Pivot[0], l.Pivot[1], l.Pivot[2]) : Vector3.Zero,
                LightColor = l.Color.Length >= 3 ? new Color(l.Color[0], l.Color[1], l.Color[2]) : Colors.White,
                LightEnergy = Mathf.Clamp(l.Intensity, 0.2f, 3.0f),
                OmniRange = Mathf.Clamp(l.AttenuationEnd, 2.0f, 12.0f)
            };
            target.AddChild(light);
        }
    }
}
