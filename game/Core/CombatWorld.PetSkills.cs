using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Chiêu tác động lên thú cưng của người thi triển (Cương Thi của Ngũ Độc Thi Hồn).</summary>
public sealed partial class CombatWorld
{
    private static readonly SkillDefinition PetAuraSkill = new() { Id = "pet_aura", Name = "pet_aura" };

    /// <summary>Gỡ thú khỏi bản đồ ngay (RemoveUnit), không để lại thi thể.</summary>
    public void RemovePet(CombatEntity pet)
    {
        if (!Summons.Remove(pet)) return;
        pet.CurrentHp = 0;
        pet.DeathCorpseTimer = 0;
        OnSummon?.Invoke(new SummonRecord(pet.Id, pet.OwnerId, "", pet.UnitTypeId, pet.X, pet.Z, 0), "expired");
    }

    /// <summary>tl467: mục tiêu là thú của mình và máu ≤ MaxHpPct% thì nổ; trả về hệ số nhân cho sát thương còn lại.</summary>
    private double TryDetonatePet(CombatEntity caster, SkillDefinition skill, PetDetonateDef def, int lv, CombatEntity? target,
        SkillCastResult res, List<PendingStrike> immediate)
    {
        if (target == null || PetOf(caster, def.PetKind) != target) return 1.0;
        double maxHp = target.GetEffectiveStats().MaxHp;
        if (maxHp <= 0 || target.CurrentHp / maxHp * 100 > def.MaxHpPct) return 1.0;
        var blast = new SkillEffectDef
        {
            Kind = SkillEffectKind.Damage, Shape = SkillShape.TargetCircle, TargetTeam = TargetTeam.Enemy,
            DamageKind = def.DamageKind, Element = def.Element, Radius = def.Radius, ScaleOnBaseAttack = true, IgnoreRage = true,
            StatScale = def.ScaleBase, StatScalePerLevel = def.ScalePerLevel
        };
        immediate.Add(new PendingStrike
        {
            CastId = res.CastId, StrikeIndex = NextStrikeIndex(res.CastId), EffectIndex = 0, Effect = blast,
            Skill = skill, Caster = caster, Level = lv, DueAt = Time,
            OriginX = target.X, OriginZ = target.Z, CenterX = target.X, CenterZ = target.Z, Blast = true
        });
        RemovePet(target);
        return def.ThenDamageMult;
    }

    private IEnumerable<CombatEntity> PetRecipients(CombatEntity caster, SkillEffectDef eff)
        => PetOf(caster, eff.ApplyToPet) is { } pet ? new[] { pet } : Array.Empty<CombatEntity>();

    /// <summary>Chỉ số buff lên thú tính theo chỉ số của chính con thú (zBe: R2I(V6E × công kích gốc)).</summary>
    private static BuffDefinition WithPetPctMods(CombatEntity caster, CombatEntity pet, SkillEffectDef eff, int lv, BuffDefinition def)
    {
        bool ownerAtk = eff.PetBuffOwnerAttackPct > 0 && !eff.PetBuffOwnerAttackExcludeUnits.Contains(pet.UnitTypeId);
        if (eff.PetBuffPctMods.Count == 0 && !ownerAtk) return def;
        var c = CloneBuff(def);
        if (ownerAtk)
            c.Modifiers.Add(new StatModifier(def.Id + ":owner", StatKey.NgoaiCong, Math.Floor(eff.PetBuffOwnerAttackPct * caster.GetEffectiveStats().NgoaiCong)));
        var cs = caster.GetEffectiveStats();
        var ps = pet.GetEffectiveStats();
        foreach (var m in eff.PetBuffPctMods)
        {
            double coef = m.ValueFor(lv, cs);
            c.PetAttackBonusPct += coef;
            c.Modifiers.Add(new StatModifier(def.Id + ":pet", m.Stat, Math.Floor(coef * ps.SourceValue(m.Stat))));
        }
        return c;
    }

    /// <summary>Nhịp buff cần thế giới: rút máu thú (Hấp Hồn Khí) và hào quang độc quanh thú (Tà Độc Công).</summary>
    private void OnWorldBuffTick(CombatEntity bearer, BuffInstance buff)
    {
        var d = buff.Def;
        if (d.TickRandomControlRatePct > 0 && d.TickRandomControls.Count > 0)
        {
            int k = Rng.Next(1, Math.Max(1, d.TickRandomControlSlots) + 1);
            if (k <= d.TickRandomControls.Count && FindEntity(buff.SourceEntityId) is { } ctlSrc)
            {
                var rc = d.TickRandomControls[k - 1];
                GiveBuff(ctlSrc, bearer, CuongThiAttacks.ControlBuff(rc.Control, d.TickRandomControlRatePct, rc.Seconds), null);
            }
        }
        if (d.TickBearerMpLossPctIfPlayer > 0 || d.TickSourceHealPctMaxHp > 0 || d.TickSourceMpPctMaxMp > 0)
        {
            // gUtir: sau nhịp độc, anh hùng trúng mất 20% nội lực tối đa; người gắn hồi 15% nội lực và 15% sinh lực tối đa.
            if (d.TickBearerMpLossPctIfPlayer > 0 && bearer.IsPlayer)
                bearer.CurrentMp = Math.Max(0, bearer.CurrentMp - d.TickBearerMpLossPctIfPlayer * bearer.GetEffectiveStats().MaxMp);
            if (FindEntity(buff.SourceEntityId) is { IsAlive: true } src)
            {
                var ss = src.GetEffectiveStats();
                if (d.TickSourceMpPctMaxMp > 0) src.CurrentMp = Math.Min(ss.MaxMp, src.CurrentMp + d.TickSourceMpPctMaxMp * ss.MaxMp);
                if (d.TickSourceHealPctMaxHp > 0) src.CurrentHp = Math.Min(ss.MaxHp, src.CurrentHp + d.TickSourceHealPctMaxHp * ss.MaxHp);
            }
            return;
        }
        if (d.DrainPetPct > 0 && d.DrainPetRestoresMp)
        {
            var bs = bearer.GetEffectiveStats();
            bearer.CurrentMp = Math.Min(bs.MaxMp, bearer.CurrentMp + d.DrainPetPct * bs.MaxMp);
        }
        if (d.DrainPetPct > 0 && PetOf(bearer, d.DrainPetKind) is { } pet)
        {
            double pq = pet.GetEffectiveStats().MaxHp;
            if (pq > 0 && pet.CurrentHp / pq > d.DrainPetPct)
            {
                pet.CurrentHp -= d.DrainPetPct * pq;
                bearer.NoteBuffProc(buff, BuffProcKind.PetDrain, pet.Id);
                bearer.CurrentHp = Math.Min(bearer.GetEffectiveStats().MaxHp, bearer.CurrentHp + d.DrainPetPct * pq);
            }
        }
        if (d.AuraPoisonFlat > 0 && d.AuraRadius > 0 && FindEntity(buff.SourceEntityId) is { } owner)
        {
            var eff = new SkillEffectDef
            {
                Kind = SkillEffectKind.Damage, Shape = SkillShape.TargetCircle, TargetTeam = TargetTeam.Enemy,
                DamageKind = DamageKind.Poison, Radius = d.AuraRadius, MaxTargets = d.AuraMaxTargets,
                FlatBase = d.AuraPoisonFlat, StatScale = 0, IgnoreDodge = true
            };
            ExecuteStrike(new PendingStrike
            {
                CastId = 0, EffectIndex = 0, Effect = eff, Skill = PetAuraSkill, Caster = owner, Level = 1, DueAt = Time,
                OriginX = bearer.X, OriginZ = bearer.Z, CenterX = bearer.X, CenterZ = bearer.Z, VisualPet = bearer.IsSummon ? bearer : null
            });
        }
    }

    /// <summary>Kiểm tra hành trang còn chỗ (dP &lt; 40) và trao Thi Phù bậc tier; Net gắn.</summary>
    public Func<CombatEntity, bool>? HasBagSpace { get; set; }
    public Action<CombatEntity, int>? GrantThiPhu { get; set; }
    /// <summary>Mã đơn vị gốc của quái (n082…); mặc định UnitTypeId.</summary>
    public Func<CombatEntity, string>? RawUnitIdOf { get; set; }
    /// <summary>Host trao vật phẩm theo chỉ số JASS vào hành trang người chơi; trả tên vật phẩm, null nếu không trao được.</summary>
    public Func<CombatEntity, int, string?>? GiveJassItem { get; set; }

    /// <summary>z1H: quái khu luyện công có vật phẩm thu thập → xác suất chancePct trộm 1 cái.</summary>
    private void TrySteal(CombatEntity caster, CombatEntity victim, double chancePct)
    {
        if (!caster.IsPlayer || GiveJassItem == null) return;
        string raw = RawUnitIdOf?.Invoke(victim) ?? victim.UnitTypeId;
        if (!StealData.ItemByUnit.TryGetValue(raw, out int item)) return;
        if (Rng.NextDouble() * 100 > chancePct) return;
        if (GiveJassItem(caster, item) is { } name) Notify(caster, $"Từ trên người {victim.Name} trộm được {name}");
    }

    /// <summary>zB7/zBS (Oán Hồn), znB (Địa Ngục Thi Vương).</summary>
    private void SummonPetAt(CombatEntity caster, SkillEffectDef eff, int lv, SkillCastResult res)
    {
        if (eff.SummonPet is not { } def || CuongThiData.ByUnit(def.UnitId) is not { } type) return;
        if (def.Unique && PetOf(caster, def.PetKind) != null) { Notify(caster, "Cương thi đang được triệu hồi!"); return; }
        double fr = caster.FacingDeg * Math.PI / 180.0, d = def.ForwardWc3 / 64.0;
        double hp = Math.Floor((def.HpFlat + def.HpPerLevel * lv) * def.HpMult), armor = def.DefBase + def.DefPerLevel * lv;
        var pet = new CombatEntity
        {
            Id = NewSpawnId("pet"), Name = type.Name, UnitTypeId = type.UnitId, Team = caster.Team, OwnerId = caster.Id, IsSummon = true,
            PetKind = def.PetKind, LifetimeRemaining = def.Lifetime > 0 ? def.Lifetime : double.PositiveInfinity, Level = caster.Level,
            CollisionRadius = type.CollisionRadius, Invulnerable = def.Invulnerable, DiesWithOwner = def.DiesWithOwner,
            PetAttackMult = def.AttackMult,
            PetAttackPoisonScale = def.AttackPoisonScale, PetAttackPoisonTicks = def.AttackPoisonTicks, PetAttackPoisonCooldown = def.AttackPoisonCooldown,
            X = caster.X + Math.Cos(fr) * d, Z = caster.Z - Math.Sin(fr) * d, FacingDeg = caster.FacingDeg,
            BaseStats = new CombatStats
            {
                MaxHp = hp, NgoaiCong = type.Damage, NgoaiPhong = armor, NoiPhong = armor, BaseAttackCooldown = type.AttackCooldown,
                TocChay = type.MoveSpeed, ControlImmunePct = def.ControlImmune ? 100 : 0,
            },
        };
        Register(pet);
        if (def.Unique) CuongThiRules.ApplyOwnerPetMods(pet, caster);
        pet.CurrentHp = pet.GetEffectiveStats().MaxHp;
        Summons.Add(pet);
        var rec = new SummonRecord(pet.Id, caster.Id, res.SkillId, pet.UnitTypeId, pet.X, pet.Z, def.Lifetime);
        res.Summons.Add(rec);
        OnSummon?.Invoke(rec, "created");
        OnPetCreated?.Invoke(pet);
    }

    /// <summary>qCemb/z1d: xác đầu tiên có Tạo Thi Phù (boss) hoặc Cương Thi trong bán kính → Thi Phù.</summary>
    private void SealCorpseAt(CombatEntity caster, SkillEffectDef eff, SkillCastResult res)
    {
        var def = eff.SealCorpse ?? new SealCorpseDef();
        int wg14 = caster.SkillLevels.GetValueOrDefault(res.SkillId);
        int rl = caster.MatTichCaoCapLevel;
        double Away(double x, double z) => double.Hypot(x - res.TargetX, z - res.TargetZ);
        // Bản gốc lấy xác đầu tiên trong nhóm (không định thứ tự): bỏ qua xác chắc chắn không ra phù, rồi lấy xác gần điểm nhắm nhất.
        var petCorpse = Corpses.Where(c => c.FromPet && Away(c.X, c.Z) <= def.Radius)
            .OrderBy(c => Away(c.X, c.Z)).FirstOrDefault();
        bool CanSeal(string raw) => CuongThiData.SealTiers.First(s => s.Unit == raw) is var st
            && ((st.MinLevel > 0 && wg14 >= st.MinLevel) || (st.MinRl > 0 && rl >= st.MinRl));
        (CombatEntity? e, string raw) mob = AllEntities()
            .Where(e => !e.IsAlive && !e.IsPlayer && !e.CorpseSealed && e.DeathCorpseTimer > 0 && Away(e.X, e.Z) <= def.Radius)
            .Select(e => ((CombatEntity?)e, RawUnitIdOf?.Invoke(e) ?? e.UnitTypeId))
            .Where(t => CuongThiData.SealTiers.Any(s => s.Unit == t.Item2))
            .OrderByDescending(t => CanSeal(t.Item2)).ThenBy(t => Away(t.Item1!.X, t.Item1.Z)).FirstOrDefault();
        if (petCorpse != null && mob.e != null)
        {
            bool petOk = rl > 0, bossOk = CanSeal(mob.raw);
            bool takePet = petOk != bossOk ? petOk : Away(petCorpse.X, petCorpse.Z) <= Away(mob.e.X, mob.e.Z);
            if (takePet) mob = default; else petCorpse = null;
        }
        if (petCorpse == null && mob.e == null) { Fizzle(caster, res); return; }
        if (HasBagSpace != null && !HasBagSpace(caster)) { Notify(caster, "Hành trang không đủ chỗ trống."); Fizzle(caster, res); return; }
        int tier = 0;
        if (petCorpse != null)
        {
            if (CuongThiData.ByUnit(petCorpse.UnitId) is { Tier: > 0 } t && Rng.NextDouble() * 100 < 10 * rl) tier = t.Tier;
        }
        else
        {
            if (CanSeal(mob.raw)) tier = CuongThiData.SealTiers.First(s => s.Unit == mob.raw).Tier;
        }
        if (tier == 0) { Fizzle(caster, res); return; }
        var sealedAt = petCorpse != null
            ? new SummonRecord(petCorpse.Id, caster.Id, res.SkillId, petCorpse.UnitId, petCorpse.X, petCorpse.Z, 0)
            : new SummonRecord(mob.e!.Id, caster.Id, res.SkillId, mob.raw, mob.e.X, mob.e.Z, 0);
        GrantThiPhu?.Invoke(caster, tier);
        if (petCorpse != null) Corpses.Remove(petCorpse);
        else { mob.e!.CorpseSealed = true; mob.e.DeathCorpseTimer = 0; } // RemoveUnit(BL): xác biến mất ngay
        OnSummon?.Invoke(sealedAt, "sealed");
        Notify(caster, "Nhận được 1 Thi Phù!");
    }

    /// <summary>Chiêu lên thi thể không thành (không có xác, thiếu cấp, thiếu Tà Linh, đầy hành trang): báo để vẽ khói tắt tại điểm nhắm.</summary>
    private void Fizzle(CombatEntity caster, SkillCastResult res)
        => OnSummon?.Invoke(new SummonRecord("", caster.Id, res.SkillId, "", res.TargetX, res.TargetZ, 0), "fizzle");
}
