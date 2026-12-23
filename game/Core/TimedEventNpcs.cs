using System;
using System.Collections.Generic;

namespace VLKT.Core;

public enum TimedNpcChange { None, Appeared, Left }

/// <summary>Một NPC trung lập hiện theo chu kỳ (Vvf: lần đầu ở đúng một chu kỳ) và ở lại tối đa LifetimeSeconds.</summary>
public sealed class TimedNpcSchedule
{
    private readonly double _period, _lifetime;
    private double _nextAt, _leaveAt;

    public double Time { get; private set; }
    public bool Present { get; private set; }

    public TimedNpcSchedule(double periodSeconds, double lifetimeSeconds)
    {
        _period = _nextAt = periodSeconds;
        _lifetime = lifetimeSeconds;
    }

    public TimedNpcChange Advance(double dt)
    {
        Time += dt;
        if (Present && Time >= _leaveAt) { Present = false; return TimedNpcChange.Left; }
        if (Time < _nextAt) return TimedNpcChange.None;
        _leaveAt = _nextAt + _lifetime;
        _nextAt += _period;
        Present = true;
        return TimedNpcChange.Appeared;
    }

    /// <summary>NPC rời đi trước giờ; lần xuất hiện sau giữ nguyên lịch.</summary>
    public void Leave() => Present = false;

    /// <summary>Giây còn lại: đang có mặt thì tới lúc rời đi, không thì tới lần xuất hiện sau.</summary>
    public double Remaining => (Present ? _leaveAt : _nextAt) - Time;
}

/// <summary>Hạ Vũ Tiên Tử (JASS iHwcw / z1h / z1y): hiện ở một bản đồ môn phái ngẫu nhiên, mỗi người nhận quà Tiết Hạ một lần mỗi đợt.</summary>
public static class HaVuTienTuRules
{
    public const string UnitId = "n0CV", BuffId = "tiet_ha";
    public const double PeriodSeconds = 1200;   // Vvf($4B0, iHwcw)
    public const double LifetimeSeconds = 900;  // $384
    public const double BuffSeconds = 600;      // $258
    public const int TuiDaQuy1 = 401;           // $191
    public const string Announce = "Dưới cơn mưa giữa mùa hạ, cái nóng oi ả dần tan biến, Hạ Vũ Tiên Tử xuất hiện tại bản đồ môn phái ngẫu nhiên";

    /// <summary>VBE[1..7]: tâm rect gốc (toạ độ WC3).</summary>
    public static readonly (double X, double Y)[] Spots =
    {
        (-3920, -19296), (10784, -24608), (18832, -23216), (26320, -28336), (15232, -13856), (176, -11568), (-4096, 28384),
    };

    /// <summary>z1y: trạng thái thứ kind (1..9), đơn vị thô của JASS trùng với CombatStats.</summary>
    public static (string Text, StatModifier[] Mods) Blessing(int kind)
    {
        static StatModifier M(StatKey k, double v) => new(BuffId, k, v);
        return kind switch
        {
            1 => ("tăng 15% sinh nội lực", new[] { M(StatKey.MaxHpPct, .15), M(StatKey.MaxMpPct, .15) }),
            2 => ("tăng 15 nội ngoại phòng", new[] { M(StatKey.NgoaiPhong, 15), M(StatKey.NoiPhong, 15) }),
            3 => ("tăng 300 né tránh", new[] { M(StatKey.NeTranh, 300) }),
            4 => ("tăng 300 chính xác", new[] { M(StatKey.ChinhXac, 300) }),
            5 => ("tăng 40 bạo kích", new[] { M(StatKey.BaoKich, 40) }),
            6 => ("tăng 40 phòng ngự bạo kích", new[] { M(StatKey.PhongThuBaoKich, 40) }),
            7 => ("tăng 15% sát thương nội ngoại công", new[] { M(StatKey.TangStNgoaiPct, .15), M(StatKey.TangStNoiPct, .15) }),
            8 => ("giảm 15% thời gian trạng thái xấu", new[] { M(StatKey.ControlDurationReducePct, .15) }),
            9 => ("tăng 15% sát thương bạo kích", new[] { M(StatKey.StBaoKichPct, .15) }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>z1h (option 97). claimed = S2r: người đã nhận trong đợt này.</summary>
    public static RepeatableResult Claim(RepeatableQuestEnv env, ISet<string> claimed, string playerId)
    {
        if (!claimed.Add(playerId)) { env.Say("Bạn đã nhận thưởng lần này rồi!"); return env.Done(false); }
        const int fh = RepeatableQuestConst.Fh;
        int cs = env.Hero.ChuyenSinh;
        env.Prog.EventPoints += 2;
        env.GiveHoatBat(4);
        int gold = (cs + 6) * 2;
        env.GiveBac(gold * (long)fh);
        env.Say($"Nhận được {gold} vàng!");
        if (cs > 0)
        {
            env.GiveItem(TuiDaQuy1);
            env.Say("Nhận được Túi Đá Quý cấp 1!");
            long chanKhi = cs * (long)fh * 4;
            EventItemRules.GiveChanKhi(env.Prog, chanKhi);
            env.Say($"Nhận được {chanKhi:N0} chân khí!");
        }
        EventItemRules.GiveStone(env, 2, 2 + cs);
        env.Say($"Nhận được {2 + cs} Thiên Thạch!");

        var (text, mods) = Blessing(env.Rng.Next(1, 10));
        env.Hero.Buffs.Replace(new BuffDefinition
        {
            Id = BuffId, Name = "Tiết Hạ", Duration = BuffSeconds, Dispellable = false, Modifiers = new List<StatModifier>(mods),
        }, env.Hero.Id);
        env.Say($"Nhận được trạng thái {text}");
        return env.Done();
    }
}

/// <summary>Lý Nguyên Khánh (JASS oQ6g8 / tqxuf / pelr): mở yến tiệc ở Long Môn Khách Điếm, vào đợt 7 thì NPC rời đi thành thủ lĩnh.</summary>
public static class LongMonYenRules
{
    public const string UnitId = "n0CQ", DungeonId = "yen_tiec_long_mon";
    public const double PeriodSeconds = 1860;   // Vvf($744, oQ6g8)
    public const double LifetimeSeconds = 1080; // $438
    public const int BossStageIndex = 6;        // S2B == 7
    public const double X = -1136, Y = 16672;   // tâm rect iK
    public const string Announce = "[ Hoạt Động ] Lý Nguyên Khánh thiết yến tại Long Môn Khách Điếm, mời tất cả nhân sĩ võ lâm tới tham gia !";
}

public static class TimedEventNpcs
{
    /// <summary>NPC trung lập (PLAYER_NEUTRAL_PASSIVE) hiện theo giờ: không được nạp như quái / boss đặt sẵn.</summary>
    public static bool IsTimedNpc(string unitId) => unitId is HaVuTienTuRules.UnitId or LongMonYenRules.UnitId;
}
