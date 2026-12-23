using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace VLKT.Presentation;

/// <summary>Một model gắn vào một điểm gắn của hero ("hand right", "hand left", "weapon"...).</summary>
public sealed class WeaponPart
{
    public string Model { get; set; } = "";
    public string Attach { get; set; } = "hand right";
}

/// <summary>Cách dựng model gắn: món có hình khối (vũ khí, ngoại trang) hay thuần hiệu ứng (vòng sáng, quầng vũ khí).</summary>
public enum PartKind { Look, Effect }

/// <summary>Một ability vũ khí của bản gốc: có thể gồm nhiều model (vd. trảo tay trái + tay phải).</summary>
public sealed class WeaponArt
{
    public string Ability { get; set; } = "";
    public string Name { get; set; } = "";
    public List<WeaponPart> Parts { get; set; } = new();
}

/// <summary>Bộ vũ khí của một model hero: mặc định, 3 cấp nâng cấp, hiệu ứng phát sáng.</summary>
public sealed class HeroWeaponSet
{
    public WeaponArt? Default { get; set; }
    public List<WeaponArt?> Tiers { get; set; } = new();
    public WeaponArt? Glow { get; set; }
}

/// <summary>
/// Gắn model vũ khí rời vào điểm gắn của hero, như bản WC3 làm bằng TargetArt + Targetattach.
/// Bảng <c>data/raw/sect-weapons.json</c> do tools/extract/src/extract-weapon-models.mjs sinh ra,
/// khoá theo đường dẫn model hero. Điểm gắn là xương "&lt;Tên&gt; Ref" mà bộ chuyển MDX xuất ra.
/// </summary>
public static class HeroWeaponMounter
{
    private static Dictionary<string, HeroWeaponSet>? _table;

    /// <summary>
    /// Gắn vũ khí của <paramref name="heroGlbRel"/> lên <paramref name="heroModel"/>: dáng <paramref name="tier"/> 1..3
    /// thay vũ khí mặc định (0 hoặc phái không có dáng đó thì giữ mặc định), <paramref name="glow"/> thêm hiệu ứng.
    /// Node chứa vũ khí được thêm vào <paramref name="parent"/> SAU model hero, để các hàm tìm
    /// AnimationPlayer theo chiều sâu vẫn gặp AnimationPlayer của hero trước.
    /// </summary>
    public static List<Node3D> Mount(Node3D parent, Node3D heroModel, string heroGlbRel, string rawDataDir, int tier = 0, bool glow = false)
    {
        var nodes = new List<Node3D>();
        if (Lookup(heroGlbRel, rawDataDir) is not { } set) return nodes;
        foreach (var part in WeaponParts(heroGlbRel, rawDataDir, tier))
            if (Attach(parent, heroModel, part, rawDataDir, PartKind.Look) is { } node) nodes.Add(node);
        if (glow)
            foreach (var part in set.Glow?.Parts ?? new())
                if (Attach(parent, heroModel, part, rawDataDir, PartKind.Effect) is { } node) nodes.Add(node);
        return nodes;
    }

    /// <summary>Các model làm nên vũ khí ở dáng <paramref name="tier"/>, chưa kể hiệu ứng phát sáng.</summary>
    public static IReadOnlyList<WeaponPart> WeaponParts(string heroGlbRel, string rawDataDir, int tier) =>
        Lookup(heroGlbRel, rawDataDir) is { } set && (Tier(set, tier) ?? set.Default) is { } art ? art.Parts : Array.Empty<WeaponPart>();

    /// <summary>Phái của model này có dáng vũ khí <paramref name="tier"/> không (Võ Tông chỉ có dáng 2).</summary>
    public static bool HasTier(string heroGlbRel, int tier, string rawDataDir) =>
        Lookup(heroGlbRel, rawDataDir) is { } set && Tier(set, tier) != null;

    private static WeaponArt? Tier(HeroWeaponSet set, int tier) =>
        tier >= 1 && tier <= set.Tiers.Count && set.Tiers[tier - 1] is { Parts.Count: > 0 } art ? art : null;

    /// <summary>
    /// Gắn một model vào xương của <paramref name="body"/>. Không có điểm gắn thì đặt ở gốc model, như WC3.
    /// </summary>
    public static Node3D? Attach(Node3D parent, Node3D body, WeaponPart part, string rawDataDir, PartKind kind)
    {
        string file = Path.Combine(rawDataDir, "models", part.Model);
        var model = kind == PartKind.Effect
            ? Vfx.Mdx.MdxEffect.Create(file, -1f, followScale: true)
            : VfxSidecarLoader.LoadModelWithMdxEmitters(file);
        if (model == null) return null;
        var skeleton = FindSkeleton(body);
        if (skeleton == null || FindAttachBone(skeleton, part.Attach) is not { } bone)
        {
            if (part.Attach != "origin") GD.PushWarning($"[Weapon] Không thấy điểm gắn '{part.Attach}' trên {body.Name} cho {part.Model}");
            body.AddChild(model);
            return model;
        }

        var mount = new BoneAttachment3D { Name = "Weapon_" + Path.GetFileNameWithoutExtension(part.Model), BoneName = bone };
        // Skeleton ngoài: vũ khí nằm ngoài cây con của model hero nhưng vẫn bám theo xương.
        // Phải gán khi đã vào scene tree, nếu không BoneAttachment3D không bind và đứng yên ở tư thế bind.
        mount.Ready += () =>
        {
            mount.ExternalSkeleton = mount.GetPathTo(skeleton);
            mount.UseExternalSkeleton = true;
        };
        mount.AddChild(model);
        parent.AddChild(mount);
        return mount;
    }

    /// <summary>"hand right" -> xương "Hand Right Ref"; "weapon" thiếu thì lùi về tay phải.</summary>
    private static string? FindAttachBone(Skeleton3D sk, string attach)
    {
        // Vài hero (Cái Bang) đặt tên điểm gắn không có đuôi "Ref".
        string want = Normalize(attach);
        foreach (string name in new[] { want + "ref", want })
            for (int i = 0; i < sk.GetBoneCount(); i++)
                if (Normalize(sk.GetBoneName(i)) == name) return sk.GetBoneName(i);
        return attach == "weapon" ? FindAttachBone(sk, "hand right") : null;
    }

    private static string Normalize(string s) => s.Replace(" ", "").Replace(",", "").Replace("-", "").ToLowerInvariant();

    private static HeroWeaponSet? Lookup(string heroGlbRel, string rawDataDir)
    {
        _table ??= Load(Path.Combine(rawDataDir, "sect-weapons.json"));
        return _table.GetValueOrDefault(heroGlbRel.Replace('\\', '/'));
    }

    private static Dictionary<string, HeroWeaponSet> Load(string file)
    {
        if (!File.Exists(file)) return new();
        try
        {
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var raw = JsonSerializer.Deserialize<Dictionary<string, HeroWeaponSet>>(File.ReadAllText(file), opts) ?? new();
            return new Dictionary<string, HeroWeaponSet>(raw, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e)
        {
            GD.PushError($"[Weapon] Đọc {file} lỗi: {e.Message}");
            return new();
        }
    }

    private static Skeleton3D? FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren()) { var r = FindSkeleton(c); if (r != null) return r; }
        return null;
    }
}
