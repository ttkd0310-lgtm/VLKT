using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace VLKT.Presentation;

/// <summary>Model của thú cưỡi hoặc hình đồng hành; Scale là tỷ lệ model của map gốc.</summary>
public sealed class LookUnitArt
{
    public string Model { get; set; } = "";
    public float Scale { get; set; } = 1;
}

/// <summary>
/// Bảng model ngoại hình <c>data/raw/cosmetics.json</c> do tools/extract/src/extract-cosmetic-models.mjs sinh ra.
/// Ngoại trang và vòng sáng có bản riêng theo nhánh (khoá B2 1..19), không có thì dùng bản chung.
/// </summary>
public sealed class NgoaiHinhCatalog
{
    public sealed class SectArt
    {
        public Dictionary<int, List<WeaponPart>> Outfits { get; set; } = new();
        public Dictionary<int, List<WeaponPart>> Auras { get; set; } = new();
    }

    public Dictionary<int, List<WeaponPart>> Outfits { get; set; } = new();
    public Dictionary<int, List<WeaponPart>> Auras { get; set; } = new();
    public Dictionary<int, SectArt> BySect { get; set; } = new();
    public Dictionary<int, LookUnitArt> Mounts { get; set; } = new();
    /// <summary>Tỷ lệ model của hero theo nhánh B2 trong map gốc, để giữ tương quan người và thú.</summary>
    public Dictionary<int, float> HeroScale { get; set; } = new();
    public Dictionary<int, LookUnitArt> Pets { get; set; } = new();

    private static NgoaiHinhCatalog? _loaded;

    public static NgoaiHinhCatalog Get(string rawDataDir)
    {
        if (_loaded != null) return _loaded;
        string file = Path.Combine(rawDataDir, "cosmetics.json");
        try
        {
            if (File.Exists(file))
                _loaded = JsonSerializer.Deserialize<NgoaiHinhCatalog>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            else GD.PushWarning($"[NgoaiHinh] Thiếu {file}; chạy extract-cosmetic-models.mjs để có thú cưỡi và ngoại trang.");
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            GD.PushError($"[NgoaiHinh] Đọc {file} lỗi: {e.Message}");
        }
        return _loaded ??= new NgoaiHinhCatalog();
    }

    public IReadOnlyList<WeaponPart> OutfitFor(int b2, int id) => Pick(BySect.GetValueOrDefault(b2)?.Outfits, Outfits, id);
    public IReadOnlyList<WeaponPart> AuraFor(int b2, int id) => Pick(BySect.GetValueOrDefault(b2)?.Auras, Auras, id);

    private static IReadOnlyList<WeaponPart> Pick(Dictionary<int, List<WeaponPart>>? own, Dictionary<int, List<WeaponPart>> shared, int id) =>
        own?.GetValueOrDefault(id) is { Count: > 0 } parts ? parts : shared.GetValueOrDefault(id) ?? (IReadOnlyList<WeaponPart>)Array.Empty<WeaponPart>();
}
