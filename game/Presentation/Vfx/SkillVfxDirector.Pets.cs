using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Mdx;
using VLKT.Presentation.Vfx.Native;

namespace VLKT.Presentation.Vfx;

/// <summary>
/// Hình của thú triệu hồi và các sự kiện ngoài bước chiêu: thú ra đòn, thú xuất hiện / hết giờ, phong ấn xác, chiêu hụt, nổ thú.
/// Preset lấy ở mục events của overrides.json, không gắn cứng mã chiêu hay mã thú trong code.
/// </summary>
public partial class SkillVfxDirector
{
    /// <summary>Số đòn đã vẽ của từng thú: để các nhát liên tiếp đổi hướng, đổi bên.</summary>
    private readonly Dictionary<string, int> _petTurns = new(StringComparer.Ordinal);

    /// <summary>Thú (mã thực thể) vừa đánh trúng những người này.</summary>
    public event Action<string, IReadOnlyList<string>>? PetStruck;

    private static float ChestOf(Node3D? actor) => actor == null ? 1.15f : BuffFeedback.HeightOf(actor) * 0.55f;

    private List<Vector3> VictimsOf(HitEventDto h) => h.Hits.Select(v => Ground(v.Vx, v.Vz)).ToList();

    private VfxOverrideEntry? EventArt(string key) =>
        _lib is { UseOverrides: true, Overrides: { } set } && set.Events.TryGetValue(key, out var art) ? art : null;

    /// <summary>Dựng hình của một sự kiện; false khi sự kiện không có hình riêng.</summary>
    private bool PlayEvent(string key, Vector3 at, string casterId, IReadOnlyList<Vector3>? victims = null)
    {
        if (EventArt(key) is not { } art) return false;
        if (NativeVfxPresets.Effect(art, (float)art.Hold) is not { } fx) return true;
        if (FindActorForEntity(casterId) is { } caster && IsInstanceValid(caster)) fx.Preset?.SetSource(SkillVfxPlayer.HandOf(caster));
        AddChild(fx);
        fx.GlobalPosition = at;
        if (victims is { Count: > 0 }) fx.Strike(victims);
        SpawnedTotal++;
        return true;
    }

    private void OnPetHit(HitEventDto h)
    {
        var pet = FindActorForEntity(h.PetId);
        string key = h.SkillId == CombatWorld.PetAttackSkillId ? h.PetUnit + ":attack" : h.SkillId + ":hit";
        if (h.SkillId == CombatWorld.PetAttackSkillId) PetStruck?.Invoke(h.PetId, h.Hits.Select(v => v.VictimId).ToList());
        if (EventArt(key) is not { } art || NativeVfxPresets.Effect(art, 0) is not { } fx) return;
        var centre = Ground(h.X, h.Z);
        var petAt = pet != null && IsInstanceValid(pet) ? pet.GlobalPosition : centre;
        var facing = new Vector3((float)h.DirX, 0, (float)h.DirZ);
        if (facing.LengthSquared() < 1e-4f) facing = centre - petAt;
        facing.Y = 0;
        int turn = _petTurns[h.PetId] = _petTurns.GetValueOrDefault(h.PetId) + 1;
        if (_petTurns.Count > 128) _petTurns.Clear();
        if (fx.Preset is PetStrikePreset strike)
            strike.Blow = new PetBlow(petAt, ChestOf(pet) / 0.55f, facing.LengthSquared() > 1e-4f ? facing.Normalized() : Vector3.Right, turn, h.Wave,
                h.Hits.Select(v => new PetVictim(Ground(v.Vx, v.Vz), ChestOf(FindActorForEntity(v.VictimId)))).ToList());
        AddChild(fx);
        fx.GlobalPosition = centre;
        SpawnedTotal++;
    }

    private bool OnPetEvent(SummonEventDto s)
    {
        string id = s.Phase == "expired" ? s.UnitId : s.SkillId;
        if (id == "") return false;
        return PlayEvent(id + ":" + s.Phase, Ground(s.X, s.Z), s.OwnerId);
    }
}
