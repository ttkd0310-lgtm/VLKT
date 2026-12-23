using System.Collections.Generic;
using System.IO;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>
/// Game không có hình dự phòng: thiếu hình thì chỉ hiện số sát thương. Các test này gọi tên mọi chiêu chủ động, thú và boss chưa có hình riêng.
/// Bị động không cần hình.
/// </summary>
public class VfxCoverageTests
{
    private static readonly ContentDatabase Content = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
    private static readonly VfxOverrideSet Art = VfxOverrideSet.Load(Path.Combine(TestPaths.RepoRoot, "vfx-custom"));

    /// <summary>18 boss có hình đòn đánh thường riêng.</summary>
    private static readonly string[] Bosses =
    {
        "n082", "n083", "n03X", "n084", "n085", "n086", "n087", "n089", "n03A", "n08B", "n054", "n08D", "n08F", "n0C4", "n0B4", "n0B5", "n0C5", "n0C6",
    };

    private static IEnumerable<SkillDefinition> ActiveSkills => Content.Skills.Values
        .Where(s => s.Vfx.Archetype is not ("" or "NoVisual") && !s.Id.EndsWith("_c"));

    private static bool HasEntry(IEnumerable<string> keys, string skillId) => keys.Any(k => k.StartsWith(skillId + "#"));

    private static bool HasBuffArt(BuffDefinition? buff) => buff != null
        && (Art.Buffs.ContainsKey(buff.Id) || buff.EnemyAuraBuff is { } aura && Art.Buffs.ContainsKey(aura.Id));

    private static bool HasArt(SkillDefinition s) =>
        s.Vfx.Steps.Count > 0 || s.Vfx.Channel != null
        || new[] { s.Vfx.CastModel, s.Vfx.ImpactModel, s.Vfx.BuffModel, s.Vfx.TrapModel, s.Vfx.MissileModel }.Any(m => m != "")
        || HasEntry(Art.Adds.Keys, s.Id) || Art.Events.Keys.Any(k => k.StartsWith(s.Id + ":"))
        || s.Effects.Any(e => HasBuffArt(e.Buff));

    /// <summary>Đòn gây sát thương của chiêu có gì vẽ ở chỗ trúng (bước hiệu ứng, model trúng, bước thêm) hay không.</summary>
    private static bool ShowsHits(SkillDefinition s) =>
        s.Vfx.Steps.Count > 0 || s.Vfx.Channel != null || s.Vfx.ImpactModel != "" || HasEntry(Art.Adds.Keys, s.Id);

    private static bool DealsDamage(SkillDefinition s) => s.Effects.Any(e => e.Enabled && (e.StatScale > 0 || e.FlatBase > 0)
        && (e.Kind is SkillEffectKind.Damage or SkillEffectKind.AoE or SkillEffectKind.Projectile || e.Kind == SkillEffectKind.Dash && e.DashDamages));

    private static void AssertNone(IEnumerable<string> missing, string what)
    {
        var list = missing.ToList();
        Assert.True(list.Count == 0, $"{list.Count} {what}: {string.Join(", ", list)}");
    }

    [Fact]
    public void Every_active_skill_has_its_own_visual()
    {
        Assert.True(ActiveSkills.Count() > 150);
        AssertNone(ActiveSkills.Where(s => !HasArt(s)).Select(s => $"{s.Id} {s.Name}"), "chiêu chủ động chưa có hình");
    }

    [Fact]
    public void Every_active_skill_that_deals_damage_shows_its_hits() =>
        AssertNone(ActiveSkills.Where(s => DealsDamage(s) && !ShowsHits(s)).Select(s => $"{s.Id} {s.Name}"), "chiêu gây sát thương không có hình chỗ trúng");

    [Fact]
    public void Every_pet_and_boss_has_its_own_basic_attack_visual() =>
        AssertNone(CuongThiAttacks.ByUnit.Keys.Concat(Bosses).Where(u => !Art.Events.ContainsKey(u + ":attack")), "thú / boss chưa có hình đòn đánh");

    [Fact]
    public void Every_summoning_skill_shows_the_arrival() =>
        AssertNone(ActiveSkills.Where(s => s.Effects.Any(e => e.Kind is SkillEffectKind.Summon or SkillEffectKind.SummonPet or SkillEffectKind.RaiseCorpse) && !Art.Events.ContainsKey(s.Id + ":created")).Select(s => $"{s.Id} {s.Name}"),
            "chiêu triệu hồi không có hình lúc thú hiện ra");

    /// <summary>Đòn đánh thường của quái (đã vẽ theo loại quái) là thứ duy nhất được đánh dấu không vẽ.</summary>
    [Fact]
    public void Only_monster_basic_attacks_are_marked_as_having_no_visual() =>
        AssertNone(Content.Skills.Values.Where(s => s.Vfx.Archetype == "NoVisual" && !(s.Id.StartsWith("boss_") && s.Id.EndsWith("_attack"))).Select(s => $"{s.Id} {s.Name}"),
            "chiêu bị đánh dấu không vẽ");

    [Fact]
    public void Every_branch_weapon_has_a_basic_attack_hit() =>
        AssertNone(Content.Sects.Values.SelectMany(s => s.Branches.Where(b => HeroStrikes.For(Content, s.Id, b.Id) == null).Select(b => $"{s.Id}:{b.Id} ({b.WeaponType})")),
            "nhánh chưa có vết trúng đòn đánh thường");

    /// <summary>Mã trong overrides.json phải trỏ tới chiêu có thật, gõ sai mã là hình không bao giờ hiện.</summary>
    [Fact]
    public void Override_keys_point_at_existing_skills() =>
        AssertNone(Art.Steps.Keys.Concat(Art.Adds.Keys).Where(k => !Content.Skills.ContainsKey(k.Split('#')[0])), "khoá overrides không khớp chiêu nào");
}
