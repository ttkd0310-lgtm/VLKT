using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Ô 1..10 của bảng Thời Gian Hoạt Động: host lấy từ lịch đang chạy, client dùng số host gửi mỗi giây.</summary>
public partial class CoopNetworkManager
{
    public (double Seconds, bool Alive)? ActivityRemaining(int slot)
    {
        if (!IsHost) return ClientHoangKimRemaining(slot);
        switch (slot)
        {
            case ActivityTable.CaoThu:
                return CaoThuEvent?.Timer();
            case ActivityTable.LongMonYen:
                return (_longMonYen.Remaining, _longMonYen.Present);
            case ActivityTable.TaiNguyen:
                double open = GroundLoots.Values.Where(l => l.IsResourceChest).Select(l => l.DespawnTimer).DefaultIfEmpty(0).Max();
                return open > 0 ? (open, true) : (_nextChests, false);
            case ActivityTable.TanLangLangChu:
                return _tombBoss != null ? (TombBossSchedule.Lifetime - _tombSchedule.Elapsed, true) : (TombBossSchedule.Period - _tombSchedule.Elapsed, false);
            default:
                return ActivityTable.Remaining(slot, _wbSched?.Time ?? 0);
        }
    }

    private List<HoangKimRemaining> ActivityTimersForClients(WorldBossScheduler sched)
    {
        var list = sched.Remaining();
        for (int slot = ActivityTable.TangKiem; slot <= ActivityTable.TaiNguyen; slot++)
            if (ActivityRemaining(slot) is { } r) list.Add(new HoangKimRemaining(slot, r.Seconds, r.Alive));
        return list;
    }
}
