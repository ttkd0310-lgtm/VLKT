using System;
using System.Collections.Generic;

namespace VLKT.Core;

/// <summary>
/// Nhiệm vụ Bang Hội (JASS z_Q, mục NPC 133): ba việc mỗi trận (DUX không lưu vào save):
/// 1. tìm 4 vật phẩm Dã Tẩu (GetRandomInt(12,73)), 2. tiêu diệt 100 quái Sư Môn S8T theo chuyển sinh,
/// 3. hoàn thành một phụ bản (1 Tàng Kiếm, 2 Tử Quang Các, 3 Sát Thủ Đường, 4 Thiên Môn Trận, 5 Thư Viện Thạch Cổ).
/// Xong cả ba: Sinh Thần Cang ($1AA), Kinh Mạch Kim Nhân ($18E), 5 Lệnh Bài, 1000 hiệp nghĩa...
/// </summary>
public static class GuildQuestRules
{
    public const int KillTarget = 100;
    public const int MinGuildLevel = 4;
    public const int SinhThanCang = 0x1AA, KinhMachKimNhan = 0x18E;
    public const long HiepNghiaCap = 180 * RepeatableQuestConst.Fh;   // Vsg: trần cH[...]

    public static readonly string[] DungeonNames = { "", "Tàng Kiếm Sơn Trang", "Tử Quang Các", "Sát Thủ Đường", "Thiên Môn Trận", "Thư Viện Thạch Cổ" };

    /// <summary>Vvi(lk, Fg): cùng chỗ thưởng ải trong JASS (zX5/zCc/zXr/zKJ/zC8).</summary>
    public static int DungeonIndex(string dungeonId, int stage) => (dungeonId, stage) switch
    {
        ("tang_kiem", 7) => 1,   // Cửu Tuyệt Kiếm Ma
        ("tu_quang_cac", 6) => 2,
        ("sat_thu_duong", 18) => 3,
        ("thien_mon_tran", 5) => 4,
        ("thu_vien_thach_co", 5) => 5,
        _ => 0,
    };

    private static void GiveHiepNghia(ProgressionState p, int n) =>
        p.HiepNghia = (int)Math.Min(HiepNghiaCap, (long)p.HiepNghia + n);

    private static void GiveTokens(RepeatableQuestEnv env, int n)
    {
        env.Prog.GuildTokens += n;
        env.Say($"Lệnh bài bang hội: {env.Prog.GuildTokens}");
    }

    private static void TaskReward(RepeatableQuestEnv env, bool itemTask)
    {
        const long DF = 100_000;
        env.GiveExp(DF);
        env.GiveBac((7 + 3L * env.Hero.ChuyenSinh) * RepeatableQuestConst.Fh);
        GiveHiepNghia(env.Prog, 0x12C);
        GiveTokens(env, 1);
        env.GiveItem(env.Rng.Next(0x191, 0x193), 1);
        if (itemTask) env.GiveItem(0x1C3, 1);
        env.GiveItem(0x18C, 1);
        env.Say("Hoàn thành nhiệm vụ bang hội nhận được phần thưởng!");
    }

    private static void FinishReward(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!(st.GuildItemDone && st.GuildMobDone && st.GuildDungeonDone)) return;
        env.GiveItem(SinhThanCang, 1);
        env.GiveItem(KinhMachKimNhan, 1);
        env.Say("Hoàn thành 3 nhiệm vụ bang hội nhận được Sinh Thần Cang, Kinh Mạch Kim Nhân và 5 Lệnh Bài Bang Hội!");
        GiveTokens(env, 5);
        GiveHiepNghia(env.Prog, RepeatableQuestConst.Fh);
        env.GiveExp(100_000);
        env.GiveBac(5L * RepeatableQuestConst.FZ);
        env.GiveItem(0x193, 1);
    }

    /// <summary>z_Q: nhận / giao cả ba việc trong một lần nói chuyện.</summary>
    public static RepeatableResult Talk(RepeatableQuestEnv env)
    {
        var st = env.State;
        int guildLevel = string.IsNullOrWhiteSpace(env.Prog.GuildName) ? 0 : env.Prog.GuildLevel;
        if (guildLevel < MinGuildLevel) { env.Say("Bang hội đạt cấp 4 mới có thể tiếp nhận nhiệm vụ!"); return env.Done(false); }
        if (!env.HasFreeSlot) { env.Say("Cần tối thiểu 1 ô trống trong hành trang!"); return env.Done(false); }
        int cs = env.Hero.ChuyenSinh;

        if (st.GuildItemSel == 0)
        {
            st.GuildItemSel = env.Rng.Next(12, 74);
            env.Say("Tiếp nhận nhiệm vụ bang hội: Tìm 4 vật phẩm " + DaTauRules.Hint(st.GuildItemSel));
        }
        else if (!st.GuildItemDone && env.CountItem(DaTauRules.ItemIndex(st.GuildItemSel)) >= 4)
        {
            env.TakeItem(DaTauRules.ItemIndex(st.GuildItemSel), 4);
            st.GuildItemDone = true;
            TaskReward(env, true);
            FinishReward(env);
        }

        if (st.GuildMobSel == 0)
        {
            st.GuildMobSel = cs <= 2 ? env.Rng.Next(26, 39) : cs <= 3 ? env.Rng.Next(33, 48) : cs <= 4 ? env.Rng.Next(40, 55) : env.Rng.Next(55, 65);
            st.GuildMobLeft = KillTarget;
            env.Say($"Tiếp nhận nhiệm vụ bang hội: Tiêu diệt {KillTarget} {env.UnitName(RepeatableQuestData.SuMonMobs[st.GuildMobSel])}");
        }
        else if (!st.GuildMobDone && st.GuildMobLeft <= 0)
        {
            st.GuildMobDone = true;
            TaskReward(env, false);
            FinishReward(env);
        }

        if (st.GuildDungeon == 0)
        {
            st.GuildDungeon = cs <= 2 ? env.Rng.Next(1, 3) : cs <= 3 ? env.Rng.Next(1, 4) : cs <= 4 ? env.Rng.Next(1, 5) : env.Rng.Next(1, 6);
            env.Say("Tiếp nhận nhiệm vụ bang hội: Hoàn thành phụ bản " + DungeonNames[st.GuildDungeon]);
        }
        else if (!st.GuildDungeonDone && st.GuildDungeonFlag)
        {
            st.GuildDungeonFlag = false;
            st.GuildDungeonDone = true;
            TaskReward(env, false);
            FinishReward(env);
        }
        return env.Done();
    }

    /// <summary>Vbu: hạ quái S8T của việc 2.</summary>
    public static string? OnKill(RepeatableQuestState st, string unitId)
    {
        if (st.GuildMobSel == 0 || st.GuildMobDone || st.GuildMobLeft <= 0) return null;
        if (RepeatableQuestData.SuMonMobs[st.GuildMobSel] != unitId) return null;
        st.GuildMobLeft--;
        return $"[ Nhiệm vụ Bang Hội ] số lượng kẻ địch còn lại: {st.GuildMobLeft}";
    }

    /// <summary>sNjm: phụ bản đúng loại được giao.</summary>
    public static string? OnDungeon(RepeatableQuestState st, int index)
    {
        if (index == 0 || st.GuildDungeon != index) return null;
        st.GuildDungeonFlag = true;
        return "[ Nhiệm vụ Bang Hội ] cập nhật nhiệm vụ phụ bản";
    }

    public static IEnumerable<(string Title, string Detail)> Tracker(RepeatableQuestState st, Func<string, string> unitName)
    {
        if (st.GuildItemSel != 0 && !st.GuildItemDone) yield return ("Nhiệm Vụ Bang Hội", "Tìm 4 vật phẩm " + DaTauRules.Hint(st.GuildItemSel));
        if (st.GuildMobSel != 0 && !st.GuildMobDone)
            yield return ("Nhiệm Vụ Bang Hội", st.GuildMobLeft <= 0 ? "[Hoàn thành] Về gặp Sứ Giả Bang Hội"
                : $"Tiêu diệt {unitName(RepeatableQuestData.SuMonMobs[st.GuildMobSel])}: còn {st.GuildMobLeft}");
        if (st.GuildDungeon != 0 && !st.GuildDungeonDone)
            yield return ("Nhiệm Vụ Bang Hội", (st.GuildDungeonFlag ? "[Hoàn thành] " : "") + "Hoàn thành phụ bản " + DungeonNames[st.GuildDungeon]);
    }
}
