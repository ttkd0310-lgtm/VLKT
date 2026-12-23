using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>
/// Dẫn Hồn Tà Chú (qy8qe): chỉ định một kẻ địch thì gắn dấu DkC (ATIF "Dẫn Hồn Chú") lên nó, Cương Thi đánh nó;
/// ra khoảng trống, Cương Thi dịch quá 1500wc3 hoặc mục tiêu chết thì gỡ dấu. zF3: mọi đòn Cương Thi (kể cả độc)
/// lên mục tiêu mang dấu ×(1 + .01 × qo ô 4) khi chủ có Cao Cấp ô 4 (uO).
/// </summary>
public sealed partial class CombatWorld
{
    public const string DanHonMarkBuffId = "dan_hon_chu";
    public const int DanHonSkillSlot = 4;
    private readonly Dictionary<string, string> _danHonMarks = new();

    private static readonly BuffDefinition DanHonMarkDef = new()
    {
        Id = DanHonMarkBuffId, Name = "Dẫn Hồn Chú", IsDebuff = true, Duration = 1e9, Dispellable = false,
    };

    /// <summary>Mục tiêu Dẫn Hồn hiện tại của chủ (DkK[lk]); null khi không có hoặc đã chết.</summary>
    public CombatEntity? DanHonTarget(CombatEntity owner)
        => _danHonMarks.TryGetValue(owner.Id, out var id) && FindEntity(id) is { IsAlive: true } t ? t : null;

    /// <summary>qy8qe: gỡ dấu cũ của chủ, gắn dấu mới (null = chỉ gỡ).</summary>
    public void SetDanHonMark(CombatEntity owner, CombatEntity? target)
    {
        if (_danHonMarks.Remove(owner.Id, out var oldId) && FindEntity(oldId) is { } old
            && !_danHonMarks.ContainsValue(oldId))
        {
            old.Buffs.Remove(DanHonMarkBuffId);
            RaiseBuff(new BuffRecord(old.Id, DanHonMarkBuffId, 0, false));
        }
        if (target == null || !target.IsAlive || target.Team == owner.Team) return;
        _danHonMarks[owner.Id] = target.Id;
        target.Buffs.Apply(DanHonMarkDef, owner.Id);
        RaiseBuff(new BuffRecord(target.Id, DanHonMarkBuffId, DanHonMarkDef.Duration, true));
    }

    /// <summary>zF3(lu, lk).</summary>
    public static double DanHonMult(CombatEntity owner, CombatEntity victim)
        => owner.MatTich.UO(DanHonSkillSlot) && victim.Buffs.ActiveBuffs.Any(b => b.Def.Id == DanHonMarkBuffId)
            ? 1 + 0.01 * owner.MatTich.Qo(DanHonSkillSlot) : 1.0;

    /// <summary>Nhịp độc do Cương Thi gây (zFU, độc đòn đánh) cũng qua zF3.</summary>
    public static bool IsPetDotBuff(string buffId)
        => buffId.StartsWith("dot_cuong_thi_", StringComparison.Ordinal) || buffId.StartsWith("dot_pet_attack_", StringComparison.Ordinal);
}
