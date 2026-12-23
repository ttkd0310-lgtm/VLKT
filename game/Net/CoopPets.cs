using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

// Thú triệu hồi của người chơi (Cương Thi...): AI theo chủ / đánh quái, quái đánh lại được, hiện trên client.
public partial class CoopNetworkManager
{
    private readonly Dictionary<string, MobAiController> _petAi = new();
    private readonly Dictionary<string, double> _petFollowTimer = new();

    // xey1: mỗi 2s, xa chủ > 1500 wc3 thì dịch tới sau lưng chủ; > 500 đi về, > 200 vừa đi vừa đánh.
    private const double PetTeleportRange = 1500.0 / 64, PetMoveRange = 500.0 / 64, PetBehind = 100.0 / 64;

    private PlayerSession? SessionOfEntity(string entityId) => Sessions.Values.FirstOrDefault(s => s.Entity.Id == entityId);

    private IEnumerable<CombatEntity> PlayerPets() => Combat?.Summons.Where(p => p.IsAlive && p.PetKind != "") ?? Enumerable.Empty<CombatEntity>();

    private IEnumerable<CombatEntity> PetsInZone(string zoneId)
        => PlayerPets().Where(p => ZoneSpace.Same(SessionOfEntity(p.OwnerId)?.ZoneId, zoneId));

    private MobAiController PetAiFor(CombatEntity pet)
    {
        if (_petAi.TryGetValue(pet.Id, out var ai)) return ai;
        var t = CuongThiData.ByUnit(pet.UnitTypeId);
        ai = new MobAiController
        {
            AggroRange = t?.AcquireRange ?? 500.0 / 64, LeashRange = Math.Max(PetMoveRange, t?.AcquireRange ?? 0), AttackRange = t?.AttackRange ?? 1.8,
            ProvokedAggroRange = t?.AcquireRange ?? 500.0 / 64, HealOnReturnHome = false,
        };
        _petAi[pet.Id] = ai;
        return ai;
    }

    private void TickPets(double delta)
    {
        if (Combat == null) return;
        foreach (var id in _petAi.Keys.Where(id => !Combat.Summons.Any(p => p.Id == id && p.IsAlive)).ToList())
        { _petAi.Remove(id); _petFollowTimer.Remove(id); }
        foreach (var pet in PlayerPets().ToList())
        {
            var owner = SessionOfEntity(pet.OwnerId);
            if (owner == null) { pet.CurrentHp = 0; continue; }
            pet.Tick(delta);
            var ai = PetAiFor(pet);
            double fr = owner.Entity.FacingDeg * Math.PI / 180.0;
            double bx = owner.Entity.X - Math.Cos(fr) * PetBehind, bz = owner.Entity.Z + Math.Sin(fr) * PetBehind;
            double t = _petFollowTimer.GetValueOrDefault(pet.Id) - delta;
            if (t <= 0)
            {
                t = 2.0;
                if (double.Hypot(owner.Entity.X - pet.X, owner.Entity.Z - pet.Z) > PetTeleportRange)
                {
                    pet.X = bx; pet.Z = bz;
                    ai.ForcedTarget = null;
                    Combat.SetDanHonMark(owner.Entity, null);
                }
                pet.HomeX = bx; pet.HomeZ = bz;
            }
            _petFollowTimer[pet.Id] = t;
            if (ai.ForcedTarget is { IsAlive: false }) { ai.ForcedTarget = null; Combat.SetDanHonMark(owner.Entity, null); }
            var enemies = Mobs.Values.Where(m => m.entity.IsAlive && (m.zoneId == "world" || ZoneSpace.Same(m.zoneId, owner.ZoneId))
                && Math.Abs(m.entity.X - pet.X) < 20 && Math.Abs(m.entity.Z - pet.Z) < 20).Select(m => m.entity).ToList();
            if (ai.ForcedTarget != null && !enemies.Contains(ai.ForcedTarget)) enemies.Add(ai.ForcedTarget);
            ai.Update(pet, enemies, delta, _rng,
                onHit: (victim, dmg) =>
                {
                    EmitCombatVfx(CombatWorld.PetAttackSkillId, (float)victim.X, (float)victim.Z, (float)dmg.FinalDamage, dmg.IsCrit);
                    if (Mobs.TryGetValue(victim.Id, out var vm)) vm.ai.OnAttackedBy(pet);
                    if (!victim.IsAlive && victim.Team != pet.Team && Mobs.ContainsKey(victim.Id)) HandleMobKilled(owner, victim);
                },
                pathing: Pathing,
                onAttacked: (attacker, victim) => { Combat?.ReactToBasicAttack(attacker, victim); Combat?.OnPetAttack(attacker, victim); });
        }
    }

    /// <summary>Dẫn Hồn Tà Chú (qy8qe): chỉ định mục tiêu cho Cương Thi, hoặc ra khoảng trống thì bỏ mục tiêu và đi tới điểm (trong 800).</summary>
    internal void CommandPet(PlayerSession s, string kind, CombatEntity? target, double tx, double tz)
    {
        var pet = Combat?.PetOf(s.Entity, kind);
        if (pet == null) return;
        var ai = PetAiFor(pet);
        Combat!.SetDanHonMark(s.Entity, null);
        if (target != null && target.Team != pet.Team) { ai.ForcedTarget = target; Combat.SetDanHonMark(s.Entity, target); return; }
        ai.ForcedTarget = null;
        if (double.Hypot(tx - s.Entity.X, tz - s.Entity.Z) < 800.0 / 64) { pet.HomeX = tx; pet.HomeZ = tz; _petFollowTimer[pet.Id] = 2.0; }
    }

    private void AppendPetSnapshot(List<string> parts, string zoneId)
    {
        foreach (var p in PetsInZone(zoneId))
            parts.Add(FormattableString.Invariant($"C|{p.Id}|{p.Name}|{p.Level}|{p.X:F2}|{p.Z:F2}|{p.CurrentHp:F0}|{p.GetEffectiveStats().MaxHp:F0}|{p.FacingDeg:F0}|{p.AnimState}|{p.ActionSeq}|{p.UnitTypeId}|{p.OwnerId}"));
        if (Combat == null) return;
        foreach (var c in Combat.Corpses)
        {
            if (!ZoneSpace.Same(SessionOfEntity(c.OwnerId)?.ZoneId, zoneId)) continue;
            parts.Add(FormattableString.Invariant($"M|{c.Id}|Thi thể {c.Name}|1|{c.X:F2}|{c.Z:F2}|0|1|0|{c.UnitId}|{c.FacingDeg:F0}|0|Death|0||{c.OwnerId}|{c.Remaining:F1}|{(c.FromPet ? 1 : 0)}"));
        }
    }

    private Dictionary<int, string>? _jassToRuntimeItem;

    /// <summary>z1d: trao 1 Thi Phù bậc tier (zoh) vào hành trang.</summary>
    private void GrantThiPhu(CombatEntity e, int tier)
    {
        if (SessionOfEntity(e.Id) is not { } s || CuongThiData.ByTier(tier) is not { } t) return;
        _jassToRuntimeItem ??= (Content.Sandbox?.Links ?? Array.Empty<MapItemLink>())
            .Where(l => l.RuntimeId != null).GroupBy(l => l.ItemId).ToDictionary(g => g.Key, g => g.First().RuntimeId!);
        if (!_jassToRuntimeItem.TryGetValue(t.ThiPhuItem, out var id)) return;
        s.Inventory.AddItem(id, 1);
        PushPlayerState(s.PeerId);
    }

    /// <summary>Trao 1 vật phẩm theo chỉ số JASS (vd. Diệu Thủ Quyết trộm đồ); trả tên vật phẩm.</summary>
    private string? GiveJassItem(CombatEntity e, int jassItem)
    {
        if (SessionOfEntity(e.Id) is not { } s) return null;
        _jassToRuntimeItem ??= (Content.Sandbox?.Links ?? Array.Empty<MapItemLink>())
            .Where(l => l.RuntimeId != null).GroupBy(l => l.ItemId).ToDictionary(g => g.Key, g => g.First().RuntimeId!);
        if (!_jassToRuntimeItem.TryGetValue(jassItem, out var id) || !Content.Items.TryGetValue(id, out var def)) return null;
        if (!s.Inventory.AddItem(id, 1, stackable: def.Slot == EquipSlot.None)) return null;
        PushPlayerState(s.PeerId);
        return def.Name;
    }

    /// <summary>Dùng Thi Phù (zpD loại 3): gọi thi thể đã phong ấn ra tại chỗ.</summary>
    private string? TryUseThiPhu(PlayerSession s, ItemDefinition def)
    {
        if (JassIndexOfItem(def.Id) is not { } j || CuongThiData.ByThiPhuItem(j) is not { } type) return null;
        EnsureCombatWorld();
        Combat!.AddCorpse(s.Entity, type, s.Entity.X, s.Entity.Z);
        s.Inventory.RemoveItem(def.Id, 1);
        return $"Đã gọi ra thi thể {type.Name}.";
    }
}
