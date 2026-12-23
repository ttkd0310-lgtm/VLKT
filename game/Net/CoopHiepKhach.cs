using System;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Hiệp Khách Hành (Core/HiepKhachHanh.cs): ghi nhận việc từ các nguồn JASS Vbd, nhận rương mốc, đổi Linh Phách Đơn.</summary>
public partial class CoopNetworkManager
{
    private object? _hkhStageRun;
    private int _hkhStageMark = -1;

    private void HkhRecord(PlayerSession s, int fg)
    {
        string? msg = HiepKhachHanhRules.Record(s.Progression.HiepKhach, fg);
        if (msg != null) SendSystemMsgToPeer(s.PeerId, msg);
    }

    /// <summary>Vbd trong hàm hạ quái: boss thế giới (zCw), boss triệu hồi (zXD), thủ lĩnh hoạt động.</summary>
    private void HkhOnKill(PlayerSession killer, CombatEntity mob)
    {
        if (HiepKhachHanhRules.TaskForKill(mob.UnitTypeId) is int fg) HkhRecord(killer, fg);
        if (HiepKhachHanhRules.SuMonCounts(killer.Progression.Repeatable)) HkhRecord(killer, 38);
    }

    /// <summary>Vượt ải phụ bản: cùng chỗ JASS gọi Vbd trong khối "if cS==N".</summary>
    private void HkhOnStage(PlayerSession member, string dungeonId, int stage)
    {
        StoryDungeonCleared(member, dungeonId, stage);
        if (dungeonId == "cuu_tang_yeu_thap")
        {
            NpcServiceRewards.RecordYeuThapFloor(member.Progression, stage);
            SendSystemMsgToPeer(member.PeerId, $"Đã thông quan Yêu Tháp tầng {stage}. Gặp Diệp Tử Thu để nhận thưởng!");
            if (HiepKhachHanhRules.YeuThapCounts(member.Progression.HiepKhach, stage)) HkhRecord(member, 10);
            return;
        }
        if (HiepKhachHanhRules.TaskForStage(dungeonId, stage) is int fg) HkhRecord(member, fg);
        // Vvi(lk, Fg) ở cùng chỗ: việc phụ bản của Nhiệm vụ Bang Hội
        if (GuildQuestRules.OnDungeon(member.Progression.Repeatable, GuildQuestRules.DungeonIndex(dungeonId, stage)) is { } gq)
            SendSystemMsgToPeer(member.PeerId, gq);
    }

    /// <summary>ui action "hkh": a = "claim" (n = mốc 1..7) hoặc "lpd" (đổi Linh Phách Đơn).</summary>
    internal string ActionHiepKhach(PlayerSession s, string a, int n)
    {
        var env = BuildRepeatableEnv(s);
        var st = s.Progression.HiepKhach;
        var res = a switch
        {
            "claim" => HiepKhachHanhRules.Claim(env, st, n, Math.Max(0, s.Inventory.MaxBagSlots - s.Inventory.Bag.Count)),
            "lpd" => HiepKhachHanhRules.ExchangeLinhPhachDon(env, st),
            _ => env.Done(false),
        };
        if (res.Ok) RefreshEntityModifiers(s);
        return res.Message;
    }
}
