using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một Cao Thủ Môn Phái: NPC khiêu chiến (n0CF..) và boss tương ứng (S2z[c8]), rect xuất hiện (tntq).</summary>
public sealed class CaoThuEntry
{
    /// <summary>c8 / S2L: 1 Thiếu Lâm, 2 Dương Môn, 3 Nga My, 4 Võ Đang, 5 Đường Môn, 6 Cái Bang, 7 Ngũ Độc, 8 Côn Lôn, 9 Thúy Yên, 10 Minh Giáo.</summary>
    public int Index { get; set; }
    public string NpcUnitId { get; set; } = "";
    public string Name { get; set; } = "";
    public string BossUnitId { get; set; } = "";
    public string Announce { get; set; } = "";
    public WorldBossPoint Spawn { get; set; } = new();
}

public sealed class CaoThuData
{
    public double PeriodSeconds { get; set; }
    public double NpcLifetimeSeconds { get; set; }
    public double FightLifetimeSeconds { get; set; }
    public List<CaoThuEntry> Entries { get; set; } = new();
    public string Source { get; set; } = "";
}

public enum CaoThuEventKind { NpcSpawned, NpcExpired, BossUnfrozen, BossExpired }

public readonly record struct CaoThuEvent(CaoThuEventKind Kind, CaoThuEntry Entry);

/// <summary>Phần thưởng zX8 cho một người chơi khi boss Cao Thủ bậc cS chết.</summary>
public readonly record struct CaoThuReward(int DanhVong, int SuMon, long Exp, bool HiepNghiaRoll, int HoatBat);

/// <summary>
/// Hoạt động Cao Thủ Môn Phái (JASS mBs7d/tntq/zXL/zXz/zXV/zX2/zXH/zX8). Mỗi 1063s một NPC cao thủ ngẫu nhiên đứng 600s ở
/// một trong 10 nơi; người chơi chuyển sinh ≥1 khiêu chiến (option 70) thì NPC thành boss cùng bậc chuyển sinh (trừ mức giảm
/// option 71), boss bất động và vô địch 2s, tồn tại 422s. Host gọi <see cref="Advance"/> mỗi khung.
/// </summary>
public sealed class CaoThuMonPhaiEvent
{
    public const int FrozenSeconds = 2; // S2E 422 → bỏ dừng ở 420
    private readonly CaoThuData _data;
    private readonly Random _rng;

    public double Time { get; private set; }
    public double NextSpawnAt { get; private set; }
    public CaoThuEntry? Npc { get; private set; }
    public double NpcExpireAt { get; private set; }
    public CaoThuEntry? Boss { get; private set; }
    public int BossChuyenSinh { get; private set; }
    public double BossExpireAt { get; private set; }
    public double BossUnfreezeAt { get; private set; }
    /// <summary>S2l: mức giảm bậc 0..2, đặt lại 0 sau mỗi lần khiêu chiến.</summary>
    public int Reduce { get; private set; }

    public CaoThuMonPhaiEvent(CaoThuData data, Random rng)
    {
        _data = data;
        _rng = rng;
        NextSpawnAt = data.PeriodSeconds;
    }

    public List<CaoThuEvent> Advance(double dt)
    {
        Time += dt;
        var ev = new List<CaoThuEvent>();
        if (Boss != null && BossUnfreezeAt > 0 && Time >= BossUnfreezeAt)
        {
            BossUnfreezeAt = 0;
            ev.Add(new(CaoThuEventKind.BossUnfrozen, Boss));
        }
        if (Boss != null && Time >= BossExpireAt)
        {
            ev.Add(new(CaoThuEventKind.BossExpired, Boss));
            Boss = null;
        }
        if (Npc != null && Time >= NpcExpireAt)
        {
            ev.Add(new(CaoThuEventKind.NpcExpired, Npc));
            Npc = null;
        }
        while (_data.PeriodSeconds > 0 && _data.Entries.Count > 0 && Time >= NextSpawnAt)
        {
            NextSpawnAt += _data.PeriodSeconds;
            if (Npc != null) ev.Add(new(CaoThuEventKind.NpcExpired, Npc));
            Npc = _data.Entries[_rng.Next(_data.Entries.Count)]; // GetRandomInt(1,10)
            NpcExpireAt = Time + _data.NpcLifetimeSeconds;
            ev.Add(new(CaoThuEventKind.NpcSpawned, Npc));
        }
        return ev;
    }

    /// <summary>zXz/zXV: khiêu chiến NPC đang đứng. Trả null nếu không có NPC hoặc người chơi chưa chuyển sinh (JASS bỏ qua).</summary>
    public (CaoThuEntry entry, int chuyenSinh)? Challenge(string npcUnitId, int playerChuyenSinh)
    {
        if (Npc == null || Npc.NpcUnitId != npcUnitId || playerChuyenSinh < 1) return null;
        int cs = playerChuyenSinh;
        if (cs - Reduce >= 1) cs -= Reduce;
        Reduce = 0;
        Boss = Npc;
        Npc = null;
        BossChuyenSinh = cs;
        BossExpireAt = Time + _data.FightLifetimeSeconds;
        BossUnfreezeAt = Time + FrozenSeconds;
        return (Boss, cs);
    }

    /// <summary>zX2: giảm độ khó 0 → 1 → 2 → 0.</summary>
    public string CycleReduce()
    {
        Reduce = Reduce switch { 0 => 1, 1 => 2, _ => 0 };
        return Reduce == 0
            ? "Độ khó của Cao Thủ Môn Phái trở lại bình thường!"
            : $"Độ khó của Cao Thủ Môn Phái đã giảm {Reduce} cấp (tối đa giảm đến cấp chuyển 1)!";
    }

    /// <summary>Boss đã chết: ô TAB quay về đếm tới lần sau (mJyo).</summary>
    public void NotifyBossKilled() => Boss = null;

    /// <summary>Ô TAB 8 (Fr[8] − Fv): còn lại bao lâu và đang có cao thủ hay không.</summary>
    public (double remaining, bool active) Timer()
    {
        if (Boss != null) return (BossExpireAt - Time, true);
        if (Npc != null) return (NpcExpireAt - Time, true);
        return (NextSpawnAt - Time, false);
    }

    // ---------------- Chỉ số và thưởng ----------------

    /// <summary>z8T: c5 (công), cj (giáp), cs (máu) theo bậc chuyển sinh 1..12.</summary>
    private static readonly double[] C5 = { 0, 6, 13, 23, 36, 60, 86, 115, 136, 170, 205, 235, 275 };      // × Fh
    private static readonly double[] Cj = { 0, 70, 80, 170, 220, 280, 370, 420, 450, 470, 480, 490, 500 };
    private static readonly double[] Cs = { 0, 7, 17, 38, 65, 100, 140, 200, 270, 390, 450, 575, 725 };     // × qp
    public const double Qp = 5 * 200000; // qp = 5 * VON

    /// <summary>z8T phần máu/giáp/công: cộng chênh lệch bảng khi bậc đích c3 lớn hơn bậc gốc ch của unit.</summary>
    public static (double hp, double armor, double damage) TierDelta(int baseCs, int targetCs)
    {
        if (targetCs <= baseCs) return (0, 0, 0);
        int c3 = Math.Clamp(targetCs, 0, 12), ch = Math.Clamp(baseCs, 0, 12);
        return ((Cs[c3] - Cs[ch]) * Qp, Cj[c3] - Cj[ch], (C5[c3] - C5[ch]) * RepeatableQuestConst.Fh);
    }

    /// <summary>zX8: người chơi chuyển sinh ≥ cS − 2 nhận thưởng.</summary>
    public static CaoThuReward? RewardFor(int playerChuyenSinh, int bossChuyenSinh, Random rng, bool hiepNghiaCapped, double hiepNghiaBonusPct = 0)
    {
        int cS = bossChuyenSinh;
        if (cS - playerChuyenSinh > 2) return null;
        int pts = 100 + 50 * cS;
        long exp = RepeatableQuestConst.DF + 5L * RepeatableQuestConst.FZ * cS;
        bool hn = rng.NextDouble() * 100 <= 15 + hiepNghiaBonusPct && !hiepNghiaCapped;
        return new CaoThuReward(pts, pts * SuMonRules.EarnRate, exp, hn, HoatBatRules.CaoThu(cS));
    }

    /// <summary>bq theo B2 (nhánh JASS 1..19).</summary>
    public static int SectIndexOfBranch(int b2) => b2 switch
    {
        1 or 2 or 14 => 1, 3 or 4 => 2, 5 or 6 => 3, 7 or 8 => 4, 9 => 5,
        10 or 11 => 6, 12 or 13 => 7, 15 => 8, 16 or 17 => 9, 18 or 19 => 10, _ => 0
    };

    /// <summary>SzB[B2]: sách trấn phái rơi khi người hạ cùng môn phái và cS ≥ 4.</summary>
    private static readonly int[] SzB = { 0, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 240, 417, 418, 479, 480 };
    public const int ThienTangQuyen = 241;

    /// <summary>zXH: chỉ số vật phẩm JASS rơi tại chỗ boss (trang bị 73xx theo zok, sách theo VN4).</summary>
    public static List<int> Drops(int bossIndex, int bossChuyenSinh, int killerBranch, Random rng)
    {
        var drops = new List<int>();
        double m6 = 30;
        if (SectIndexOfBranch(killerBranch) == bossIndex)
        {
            m6 = 100;
            if (bossChuyenSinh >= 4 && killerBranch is >= 1 and <= 19) drops.Add(SzB[killerBranch]);
        }
        if (bossChuyenSinh >= 1)
        {
            int R(int lo, int hi) => rng.Next(lo, hi + 1);
            int gear = bossIndex switch
            {
                1 => R(1, 3) == 1 ? 7301 : R(1, 3) == 2 ? 7303 : 7314,
                2 => R(7304, 7305),
                3 => R(7306, 7308),
                4 => R(1, 2) == 1 ? R(7306, 7307) : 7309,
                5 => 7310,
                6 => R(1, 2) == 1 ? 7302 : 7311,
                7 => R(7312, 7313),
                8 => R(7306, 7307),
                9 => R(7315, 7316),
                10 => R(1, 2) == 1 ? 7314 : 7317,
                _ => 0
            };
            if (gear != 0) drops.Add(gear);
        }
        if (bossChuyenSinh >= 3 && rng.NextDouble() * 100 <= m6) drops.Add(ThienTangQuyen);
        return drops;
    }
}
