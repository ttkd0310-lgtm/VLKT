using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Dựng cảnh cho chiêu cần Cương Thi hoặc xác trước khi /castall thử chiêu đó.</summary>
public partial class CoopNetworkManager
{
    private void PrepareTestPet(CombatEntity caster, SkillDefinition skill, double x, double z)
    {
        // Loại đòi ít Tà Linh nhất, để nhân vật thử nào cũng gọi dậy được.
        var type = CuongThiData.Types.Where(t => t.Tier > 0).MinBy(t => t.TaLinhRequired)!;
        if (skill.Effects.Any(e => e.Kind is SkillEffectKind.RaiseCorpse or SkillEffectKind.SealCorpse))
            Combat!.Corpses.Add(new Corpse
            {
                Id = "test_corpse", OwnerId = caster.Id, UnitId = type.UnitId, Name = type.Name, X = x, Z = z,
                Remaining = CuongThiRules.CorpseSeconds, FromPet = true,
            });
        if (skill.RequiresPet.Length == 0 && !skill.Effects.Any(e => e.ApplyToPet.Length > 0)) return;
        var pet = CuongThiRules.Build(type, caster, 1, "test_pet");
        pet.X += 1.5;
        Combat!.Register(pet);
        Combat.Summons.Add(pet);
    }

    /// <summary>Chiêu lên xác có hiệu lực khi gọi được thú dậy hoặc phong ấn xong, không gây sát thương.</summary>
    private static bool IsPetOutcome(string phase) => phase is "created" or "sealed";
}
