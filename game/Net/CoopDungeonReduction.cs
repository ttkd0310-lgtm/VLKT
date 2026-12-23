using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Lệnh "giảm cấp phụ bản" ở NPC: xoay 0 → 1 → 2 → 0 bậc, áp cho lần mở kế tiếp rồi về 0.</summary>
public partial class CoopNetworkManager
{
    private readonly Dictionary<string, int> _dgReduction = new();

    public string ActionReduceDungeon(long peerId, string dungeonId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!Content.Dungeons.TryGetValue(dungeonId, out var def)) return "Không tìm thấy phụ bản.";
        if (s.Entity.ChuyenSinh < def.ReqChuyenSinh) return $"Cần Chuyển Sinh {def.ReqChuyenSinh}.";
        if (ActiveDungeon is { IsCompleted: false, IsFailed: false } run && run.Def.Id == dungeonId) return "Phụ bản đang diễn ra.";
        int reduction = (_dgReduction.GetValueOrDefault(dungeonId) + 1) % 3;
        _dgReduction[dungeonId] = reduction;
        int partyCs = DungeonRewards.PartyCs(Sessions.Values.Select(p => p.Entity.ChuyenSinh), def.ReqChuyenSinh);
        int cs = DungeonRewards.ReducedCs(partyCs, def.ReqChuyenSinh, reduction);
        BroadcastChatAll("[Phụ Bản]", $"{def.Name} đã được điều chỉnh đến cấp chuyển sinh {cs}.");
        return $"{def.Name}: lần mở kế tiếp ở cấp chuyển sinh {cs}.";
    }
}
