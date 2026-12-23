using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Trả thưởng sau mỗi ải cho từng người đang ở trong phụ bản: danh vọng, kinh nghiệm, bạc, điểm, hoạt bát và vật phẩm mốc.</summary>
public partial class CoopNetworkManager
{
    private void GrantDungeonStageRewards(DungeonInstance run, DungeonStageDef stage, IEnumerable<PlayerSession> members)
    {
        if (stage.Rewards == null && stage.HiepNghiaRolls == null) return;
        foreach (var member in members)
        {
            // Szz: Lệnh Kỳ của Kỳ Trân Các cộng thêm tỉ lệ nhận hiệp nghĩa.
            double bonus = member.Progression.KyTran.LenhKy ? KyTranCacRules.LenhKyBonus : 0;
            string text = DungeonStageRewards.Grant(BuildRepeatableEnv(member), stage, run.EffectiveChuyenSinh, bonus, DateTimeOffset.UtcNow);
            if (text.Length == 0) continue;
            SendSystemMsgToPeer(member.PeerId, $"Vượt ải {run.Def.Name} nhận được {text}.");
            GD.Print($"[StageReward] dungeon={run.Def.Id} stage={stage.StageIndex} peer={member.PeerId} {text}");
        }
    }

    /// <summary>Toàn bộ phần thưởng của ải hiện tại; Quỷ Môn Hồi Lang (khu mở) cũng trả qua đây khi hạ một thủ lĩnh.</summary>
    private void GrantStageClear(DungeonInstance run, IReadOnlyList<PlayerSession> members, PlayerSession killer, string killedUnitId)
    {
        if (!ReferenceEquals(_hkhStageRun, run) || _hkhStageMark != run.CurrentStageIndex)
        {
            _hkhStageRun = run;
            _hkhStageMark = run.CurrentStageIndex;
            foreach (var member in members) HkhOnStage(member, run.Def.Id, run.CurrentStageIndex + 1);
        }
        if (run.CurrentStage is not { } stage) return;
        GrantDungeonStageRewards(run, stage, members);
        int activity = run.TakeStageActivity();
        // zoy/Vpm trong map gốc tung riêng cho từng người.
        foreach (var member in members)
            foreach (var group in Content.Sandbox?.RollPersonalRewards(run, _rng).GroupBy(id => id).ToList() ?? [])
            {
                DungeonRewards.Give(member.Inventory, group.Key, group.Count());
                SendSystemMsgToPeer(member.PeerId, $"Thưởng phụ bản: {Content.Items[group.Key].Name} x{group.Count()}.");
                GD.Print($"[StageLoot] peer={member.PeerId} item={group.Key} qty={group.Count()}");
            }
        if (activity <= 0) return;
        foreach (var member in members)
        {
            var hoatBatLines = HoatBatRules.Gain(member.Progression, activity);
            // Tử Quang Các / Yến Tiệc Long Môn đã rơi Hỏa Diệm qua RollPersonalRewards.
            if (Content.Sandbox is { } rewards && run.Def.Id is not ("tu_quang_cac" or "yen_tiec_long_mon"))
                foreach (var id in rewards.RollCheckpointRewards(run.Def.Id, run.CurrentStageIndex + 1, _rng))
                    DropCheckpointReward(run, member, killer, id);
            if (run.Def.Id == "thai_hu" && Content.Sandbox is { } sandbox)
            {
                string reward = sandbox.AwardThaiHuRing(member.Progression, run.CurrentStageIndex + 1, killedUnitId, _rng);
                SendSystemMsgToPeer(member.PeerId, reward);
                GD.Print($"[ThaiHu] stage={run.CurrentStageIndex + 1} unit={killedUnitId} {reward}");
            }
            SendSystemMsgToPeer(member.PeerId, $"{stage.Name}: +{activity} Hoạt Bát.");
            foreach (var line in hoatBatLines.Skip(1)) SendSystemMsgToPeer(member.PeerId, line);
        }
        GD.Print($"[Dungeon] {run.Def.Id} stage={run.CurrentStageIndex + 1} activity={activity}");
    }

    private void DropCheckpointReward(DungeonInstance run, PlayerSession member, PlayerSession killer, string id)
    {
        var itemDef = Content.Items[id];
        var loot = new GroundLoot
        {
            OwnerPeerId = member.PeerId, ZoneId = killer.ZoneId, ItemId = id, Quantity = 1,
            DisplayName = itemDef.Name, Rarity = itemDef.Rarity,
            X = killer.Entity.X, Z = killer.Entity.Z, DespawnTimer = 180
        };
        GroundLoots[loot.LootId] = loot;
        SendSystemMsgToPeer(member.PeerId, $"Rơi trên mặt đất: {itemDef.Name}. Hãy nhặt phần thưởng.");
        GD.Print($"[StageLoot] dungeon={run.Def.Id} stage={run.CurrentStageIndex + 1} peer={member.PeerId} item={id} loot={loot.LootId}");
    }
}
