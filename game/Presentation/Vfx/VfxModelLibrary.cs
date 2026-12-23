using System.Collections.Generic;
using System.IO;
using Godot;

namespace VLKT.Presentation.Vfx;

/// <summary>Nạp model VFX gốc của map (data/raw/vfx/*.glb) một lần rồi nhân bản; thiếu file thì trả null, không vẽ gì thay thế, và ghi tên vào nhật ký.</summary>
public sealed class VfxModelLibrary
{
    private readonly string _vfxDir;
    private readonly Dictionary<string, Node3D?> _templates = new();
    public int LoadedCount { get; private set; }
    public int MissingCount { get; private set; }
    public HashSet<string> MissingNames { get; } = new();

    /// <summary>Ghi một lần mỗi tên: model không có trong gói, hoặc chiêu chưa có hình.</summary>
    public void ReportMissing(string name)
    {
        MissingCount++;
        if (MissingNames.Add(name)) GD.PushWarning($"[VFX] thiếu hình: {name}");
    }

    private readonly string _modelsDir;

    /// <summary>VFX thay thế từ file ngoài (data/vfx-custom/overrides.json); null = không dùng.</summary>
    public VLKT.Core.VfxOverrideSet? Overrides { get; set; }
    public string OverridesDir { get; set; } = "";
    /// <summary>false = luôn dựng model gốc (để so sánh trong phòng thử).</summary>
    public bool UseOverrides { get; set; } = true;

    /// <summary>Thư mục VFX thay thế mặc định: &lt;repo&gt;/vfx-custom (data/raw là &lt;repo&gt;/data/raw; data/ bị gitignore nên để ngoài).</summary>
    public static string DefaultOverridesDir(string rawDataDir) =>
        Path.GetFullPath(Path.Combine(rawDataDir, "..", "..", "vfx-custom"));

    /// <summary>Nạp overrides.json rồi áp các bước thay thế vào dữ liệu chiêu; trả số mục.</summary>
    public int LoadOverrides(IEnumerable<VLKT.Core.SkillDefinition> skills, string? dir = null)
    {
        OverridesDir = dir ?? OverridesDir;
        try { Overrides = VLKT.Core.VfxOverrideSet.Load(OverridesDir); }
        catch (System.Exception ex) { GD.PushWarning($"[VFX] overrides.json lỗi: {ex.Message}"); Overrides = null; return 0; }
        Overrides.ApplyTo(skills);
        return Overrides.Models.Count + Overrides.Steps.Count;
    }

    public VfxModelLibrary(string rawDataDir)
    {
        _vfxDir = Path.Combine(rawDataDir, "vfx");
        _modelsDir = Path.Combine(rawDataDir, "models");
        OverridesDir = DefaultOverridesDir(rawDataDir);
        Mdx.MdxMaterials.TextureDir = Path.Combine(_vfxDir, "tex");
    }

    /// <summary>Dựng model gốc với đúng particle, ribbon, vật liệu và chuỗi hoạt hoạ của MDX. holdSeconds âm = giữ tới khi gọi Destroy().</summary>
    public Mdx.MdxEffect? SpawnEffect(string modelName, float holdSeconds)
    {
        if (string.IsNullOrEmpty(modelName)) return null;
        if (Overrides != null)
        {
            var entry = Overrides.Resolve(modelName, UseOverrides, out string original);
            if (entry != null && CustomVfxFactory.Create(entry, OverridesDir, holdSeconds) is { } custom) { LoadedCount++; return custom; }
            modelName = original;
            if (string.IsNullOrEmpty(modelName)) return null;
        }
        string file = FileFor(modelName);
        var fx = Mdx.MdxEffect.Create(file, holdSeconds);
        if (fx != null) LoadedCount++; else ReportMissing(modelName);
        return fx;
    }

    /// <summary>data/raw/vfx/&lt;tên&gt;.glb; model WC3 có thư mục mà chưa trích sang vfx thì dùng bản ở data/raw/models/&lt;đường dẫn&gt;.glb.</summary>
    private string FileFor(string modelName)
    {
        string file = Path.Combine(_vfxDir, Path.GetFileNameWithoutExtension(modelName) + ".glb");
        if (File.Exists(file) || !modelName.Contains('\\')) return file;
        string rel = Path.ChangeExtension(modelName.Replace('\\', '/'), ".glb");
        string alt = Path.Combine(_modelsDir, rel);
        return File.Exists(alt) ? alt : file;
    }

    public static Color TintFor(string element) => element switch
    {
        "Loi" => new Color(0.68f, 0.55f, 1.0f),
        "Phong" => new Color(0.65f, 0.95f, 1.0f),
        "Kim" => new Color(1.0f, 0.82f, 0.36f),
        "Moc" => new Color(0.35f, 0.95f, 0.45f),
        "Doc" => new Color(0.6f, 0.9f, 0.3f),
        "Thuy" => new Color(0.3f, 0.78f, 1.0f),
        "Hoa" => new Color(1.0f, 0.4f, 0.12f),
        "Tho" => new Color(0.9f, 0.72f, 0.35f),
        _ => new Color(1.0f, 0.85f, 0.4f)
    };

    /// <summary>Tên model trong dữ liệu (CLTS_vanloi.mdl) → file glb.</summary>
    public Node3D? Spawn(string modelName, Color tint)
    {
        if (string.IsNullOrEmpty(modelName)) return null;
        if (Overrides != null)
        {
            var entry = Overrides.Resolve(modelName, UseOverrides, out string original);
            // Người gọi Spawn (buff, đạn, bẫy) tự giải phóng nút: preset duy trì thì giữ tới lúc đó thay vì tự tắt.
            float hold = entry?.Kind == "preset" ? -1 : 0;
            if (entry != null && CustomVfxFactory.Create(entry, OverridesDir, hold) is { } custom) return custom;
            modelName = original;
            if (string.IsNullOrEmpty(modelName)) return null;
        }
        string key = $"{modelName}|{tint.ToHtml()}";
        if (!_templates.TryGetValue(key, out var tmpl) || (tmpl != null && !GodotObject.IsInstanceValid(tmpl)))
        {
            string file = FileFor(modelName);
            tmpl = VfxSidecarLoader.LoadModelWithVfx(file, isVfxEffect: true, vfxTint: tint);
            _templates[key] = tmpl;
            if (tmpl != null) LoadedCount++; else ReportMissing(modelName);
        }
        return tmpl?.Duplicate() as Node3D;
    }

    // Only duplicates enter the scene tree. The library owns the detached originals.
    internal void ClearTemplates()
    {
        foreach (var template in _templates.Values)
            if (template != null && GodotObject.IsInstanceValid(template)) template.Free();
        _templates.Clear();
    }

    public static void PlayFirstAnimation(Node3D n)
    {
        var ap = ActorAnimator.FindAnimationPlayer(n);
        if (ap != null && ap.GetAnimationList().Length > 0) ap.Play(ap.GetAnimationList()[0]);
    }
}
