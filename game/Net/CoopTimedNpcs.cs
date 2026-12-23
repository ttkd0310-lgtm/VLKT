using System.Collections.Generic;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>NPC sự kiện theo giờ của map gốc: Hạ Vũ Tiên Tử (iHwcw) và Lý Nguyên Khánh (oQ6g8).</summary>
public partial class CoopNetworkManager
{
    private const string HaVuNpcId = "ha_vu_tien_tu", LongMonNpcId = "long_mon_yen";
    private const double TimedNpcTalkRange = 8;

    private readonly TimedNpcSchedule _haVu = new(HaVuTienTuRules.PeriodSeconds, HaVuTienTuRules.LifetimeSeconds);
    private readonly TimedNpcSchedule _longMonYen = new(LongMonYenRules.PeriodSeconds, LongMonYenRules.LifetimeSeconds);
    /// <summary>S2r: người đã nhận quà Tiết Hạ trong đợt hiện tại.</summary>
    private readonly HashSet<string> _haVuClaimed = new();

    public TimedNpcSchedule LongMonYenSchedule => _longMonYen;

    private void TickTimedNpcs(double delta)
    {
        switch (_haVu.Advance(delta))
        {
            case TimedNpcChange.Appeared:
                _haVuClaimed.Clear();
                var (x, y) = HaVuTienTuRules.Spots[_rng.Next(HaVuTienTuRules.Spots.Length)];
                ShowTimedNpc(HaVuNpcId, HaVuTienTuRules.UnitId, "Hạ Vũ Tiên Tử", x, y, HaVuTienTuRules.Announce);
                break;
            case TimedNpcChange.Left:
                RemoveEventNpc(HaVuNpcId);
                break;
        }

        switch (_longMonYen.Advance(delta))
        {
            case TimedNpcChange.Appeared:
                ShowTimedNpc(LongMonNpcId, LongMonYenRules.UnitId, "Lý Nguyên Khánh", LongMonYenRules.X, LongMonYenRules.Y, LongMonYenRules.Announce);
                break;
            case TimedNpcChange.Left:
                RemoveEventNpc(LongMonNpcId);
                break;
        }
        // pelr: vào đợt 7 thì RemoveUnit NPC, thủ lĩnh cùng tên xuất hiện thay.
        if (_longMonYen.Present && ActiveDungeon is { IsCompleted: false, IsFailed: false } dg
            && dg.Def.Id == LongMonYenRules.DungeonId && dg.CurrentStageIndex >= LongMonYenRules.BossStageIndex)
        {
            _longMonYen.Leave();
            RemoveEventNpc(LongMonNpcId);
        }
    }

    private void ShowTimedNpc(string id, string unitId, string name, double wx, double wy, string announce)
    {
        SetEventNpc(new EventNpc(id, unitId, name, (float)(wx / 64.0), (float)(-wy / 64.0)));
        Godot.GD.Print($"[TIMEDNPC] {name} tại {wx:F0},{wy:F0}");
        BroadcastChatAll("[Hệ thống]", announce);
    }

    /// <summary>Option 97 "Tiết Hạ" (z1h).</summary>
    private RepeatableResult ClaimTietHa(PlayerSession s, RepeatableQuestEnv env)
    {
        if (!_eventNpcs.TryGetValue(HaVuNpcId, out var npc))
        {
            env.Say("Hạ Vũ Tiên Tử không còn ở đây.");
            return env.Done(false);
        }
        if (double.Hypot(npc.X - s.Entity.X, npc.Z - s.Entity.Z) > TimedNpcTalkRange)
        {
            env.Say("Hãy đến gần Hạ Vũ Tiên Tử.");
            return env.Done(false);
        }
        return HaVuTienTuRules.Claim(env, _haVuClaimed, s.PlayerId);
    }
}
