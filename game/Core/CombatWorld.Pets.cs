using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Thi thể và Cương Thi (Ngũ Độc Thi Hồn).</summary>
public sealed partial class CombatWorld
{
    public List<Corpse> Corpses { get; } = new();
    /// <summary>Thông báo cho người chơi (vd. "Cương thi đang được triệu hồi!").</summary>
    public event Action<CombatEntity, string>? OnNotice;

    public void Notify(CombatEntity who, string msg) => OnNotice?.Invoke(who, msg);

    /// <summary>Thi Phù (zpD loại 3): tạo thi thể của bản thân tại chỗ.</summary>
    public Corpse AddCorpse(CombatEntity owner, CuongThiType t, double x, double z)
    {
        var c = new Corpse { Id = NewSpawnId("corpse"), OwnerId = owner.Id, UnitId = t.UnitId, Name = t.Name, X = x, Z = z, FacingDeg = owner.FacingDeg, Remaining = CuongThiRules.CorpseSeconds };
        Corpses.Add(c);
        return c;
    }

    private void TickCorpses(double dt)
    {
        for (int i = Corpses.Count - 1; i >= 0; i--)
        {
            Corpses[i].Remaining -= dt;
            if (Corpses[i].Remaining <= 0) Corpses.RemoveAt(i);
        }
    }

    public CombatEntity? PetOf(CombatEntity owner, string kind)
        => Summons.FirstOrDefault(s => s.IsAlive && s.OwnerId == owner.Id && s.PetKind == kind);

    public event Action<CombatEntity>? OnPetCreated;

    /// <summary>Ngự Thi Thuật kết thúc gồng: tìm thi thể của mình quanh điểm, đủ Tà Linh thì hồi sinh (zmO/zmm/zmB).</summary>
    private void RaiseCorpseAt(CombatEntity caster, SkillEffectDef eff, int lv, SkillCastResult res)
    {
        var def = eff.RaiseCorpse ?? new RaiseCorpseDef();
        Notify(caster, $"Trị Tà Linh hiện tại: {CuongThiRules.TaLinh(caster)}");
        var corpse = Corpses.Where(c => c.OwnerId == caster.Id && double.Hypot(c.X - res.TargetX, c.Z - res.TargetZ) <= def.Radius)
            .OrderBy(c => double.Hypot(c.X - res.TargetX, c.Z - res.TargetZ)).FirstOrDefault();
        if (corpse == null || CuongThiData.ByUnit(corpse.UnitId) is not { } type) { Fizzle(caster, res); return; }
        if (PetOf(caster, def.PetKind) != null) { Notify(caster, "Cương thi đang được triệu hồi!"); Fizzle(caster, res); return; }
        if (CuongThiRules.TaLinh(caster) < type.TaLinhRequired) { Fizzle(caster, res); return; }
        var pet = CuongThiRules.Build(type, caster, lv, NewSpawnId("pet"), def);
        pet.X = corpse.X; pet.Z = corpse.Z; pet.FacingDeg = corpse.FacingDeg;
        Corpses.Remove(corpse);
        Register(pet);
        CuongThiRules.ApplyOwnerPetMods(pet, caster);
        pet.CurrentHp = pet.GetEffectiveStats().MaxHp;
        Summons.Add(pet);
        var rec = new SummonRecord(pet.Id, caster.Id, res.SkillId, pet.UnitTypeId, pet.X, pet.Z, 0);
        res.Summons.Add(rec);
        OnSummon?.Invoke(rec, "created");
        OnPetCreated?.Invoke(pet);
    }
}
