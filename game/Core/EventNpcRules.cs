using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

// Port từ war3map.readable.j: các lựa chọn NPC sự kiện / đổi vật phẩm còn lại của pha 7c và vật phẩm sự kiện dùng được (z1U).
//  z1U  ($1C6 Dưa Hấu, $1C7 Diều Giấy, $1C8 Kỷ Yếu, $1C9 Lưu Bút)
//  z13  (lựa chọn 100) thưởng tích lũy 100 Diều Giấy; z1Z (101/102) ghép Kỷ Yếu / Lưu Bút; z1Y (103/104) thưởng tích lũy 100 lần
//  VNS → fQio4 (116/117) Huân Chương Anh Hùng đổi túi đá quý; Vpv → kkip (136/137) đổi Tiền Xu Cổ ↔ Xâu Tiền Cổ
//  zCC/zCA/zCq (54/80/122) nâng cấp trang bị Tử Quang; zC0 (108) Tuyệt Thế Thần Binh Phù; zg3 (37) Tỏa Yêu Chung; z19 (141) Dã Tẩu tại NPC.

public enum EvOp { None, Silver, Item, Stone, Tome, NganPhieu, Point, MountShard, ChanKhiCs }

/// <summary>Một khoảng của GetRandomInt(1, n): Lo..Hi rơi vào thì làm Op (A..B là khoảng ngẫu nhiên hoặc chỉ số/ số lượng).</summary>
public readonly record struct EvRoll(int Lo, int Hi, EvOp Op, int A = 0, int B = 0, int C = 0, string Key = "", string Text = "");

public static class EventItemRules
{
    public const int Fh = RepeatableQuestConst.Fh, FZ = RepeatableQuestConst.FZ;
    public const int DF = 100000;
    public const int DuaHau = 454, DieuGiay = 455, KyYeu = 456, LuuBut = 457;
    public const int SoTayTrong = 451, HoaPhuong = 452, ButMuc = 453;
    public const int MaxDieuGiayPerMatch = 10, MaxKyYeuLuuButPerMatch = 30;
    public const int MatTichFragment = 242; // $F2 Mảnh Mật Tịch

    // ---- Bảng thưởng (GetRandomInt(1, n)) ----
    public static readonly EvRoll[] DuaHauTable =
    {
        new(1, 1, EvOp.Silver, 6, 12, Text: "Nhận được kinh nghiệm và ngân lượng!"),
        new(2, 2, EvOp.Point, 100, 250, Key: "su_mon", Text: "Nhận được kinh nghiệm và điểm sư môn!"),
        new(3, 3, EvOp.Point, 500, 1000, Key: "cong_trang", Text: "Nhận được kinh nghiệm và công trạng!"),
        new(4, 4, EvOp.Point, 500, 1000, Key: "tu_quang", Text: "Nhận được kinh nghiệm và tích lũy Tử Quang Các!"),
        new(5, 5, EvOp.Point, 400, 800, Key: "tang_kiem", Text: "Nhận được kinh nghiệm và tích lũy Tàng Kiếm!"),
        new(6, 6, EvOp.ChanKhiCs, 3 * Fh, Text: "Nhận được kinh nghiệm và chân khí!"),
    };

    public static readonly EvRoll[] DieuGiayTable =
    {
        new(1, 3, EvOp.Item, 401, 1, Text: "Nhận được Túi Đá Quý cấp 1!"),
        new(4, 4, EvOp.Item, 402, 1, Text: "Nhận được Túi Đá Quý cấp 2!"),
        new(5, 5, EvOp.Item, 396, 1, Text: "Nhận được Kinh Mạch Đồng Nhân!"),
        new(6, 7, EvOp.Item, 136, 1, Text: "Nhận được Hạt Giống Tứ Linh!"),
        new(8, 10, EvOp.Stone, 1, 5, C: 15, Text: "Nhận được Mảnh Thiên Thạch!"),
        new(11, 12, EvOp.Stone, 2, 5, C: 10, Text: "Nhận được Thiên Thạch!"),
        new(13, 13, EvOp.Stone, 3, 1, C: 3, Text: "Nhận được Thiên Thạch Tinh Thạch!"),
        new(14, 14, EvOp.MountShard, 10, Text: "Nhận được 10 Mảnh Thú Cưỡi!"),
        new(15, 15, EvOp.Item, 359, 1, Text: "Nhận được Bánh Bột Vàng!"),
        new(16, 16, EvOp.Item, 360, 1, Text: "Nhận được Minh Nguyệt Dạ!"),
        new(17, 17, EvOp.Item, 361, 1, Text: "Nhận được Tây Bắc Vọng!"),
        new(18, 20, EvOp.Item, 151, 1, Text: "Nhận được Tiểu Nhân Sâm Quả!"),
        new(23, 24, EvOp.Silver, 20, 40, Text: "Nhận được ngân lượng!"),
        new(25, 25, EvOp.Item, 377, 1, Text: "Nhận được Phiếu Ưu Đãi Bang Hội (10%)!"),
    };

    public static readonly EvRoll[] KyYeuTable =
    {
        new(1, 2, EvOp.Silver, 10, 20, Text: "ngân lượng"),
        new(3, 3, EvOp.Tome, 1, 5, Text: "Mật Tịch Giang Hồ Sơ Cấp"),
        new(4, 5, EvOp.Stone, 1, 10, C: 20, Text: "Mảnh Thiên Thạch"),
        new(6, 6, EvOp.Stone, 2, 5, C: 10, Text: "Thiên Thạch"),
        new(7, 7, EvOp.Item, 192, 1, Text: "Nông Tang Phổ"),
        new(8, 8, EvOp.Item, 191, 1, Text: "Linh Lực Hoàn"),
        new(9, 10, EvOp.NganPhieu, 1, Text: "Ngân Phiếu 5000 Lượng"),
        new(11, 11, EvOp.NganPhieu, 2, Text: "Ngân Phiếu 1 Vạn Lượng"),
        new(12, 13, EvOp.Item, 355, 1, Text: "Túi Thảo Dược (Tiểu)"),
        new(14, 14, EvOp.Item, 356, 1, Text: "Túi Thảo Dược (Trung)"),
        new(15, 15, EvOp.Item, 377, 1, Text: "Phiếu Ưu Đãi Bang Hội 10%"),
        new(16, 16, EvOp.Tome, 6, 10, Text: "Mật Tịch Giang Hồ Trung Cấp"),
        new(17, 18, EvOp.Item, 401, 1, Text: "Túi Đá Quý cấp 1"),
        new(19, 19, EvOp.Item, 402, 1, Text: "Túi Đá Quý cấp 2"),
    };

    public static readonly EvRoll[] LuuButTable =
    {
        new(1, 3, EvOp.Silver, 30, 40, Text: "ngân lượng"),
        new(4, 7, EvOp.Tome, 1, 5, Text: "Mật Tịch Giang Hồ Sơ Cấp"),
        new(8, 9, EvOp.Tome, 6, 10, Text: "Mật Tịch Giang Hồ Trung Cấp"),
        new(10, 10, EvOp.Tome, 11, 15, Text: "Mật Tịch Giang Hồ Cao Cấp"),
        new(11, 14, EvOp.Stone, 2, 15, C: 20, Text: "Thiên Thạch"),
        new(15, 16, EvOp.Stone, 3, 3, C: 8, Text: "Thiên Thạch Tinh Thạch"),
        new(17, 19, EvOp.Item, 192, 1, Text: "Nông Tang Phổ"),
        new(20, 21, EvOp.Item, 191, 1, Text: "Linh Lực Hoàn"),
        new(22, 24, EvOp.NganPhieu, 2, Text: "Ngân Phiếu 1 Vạn Lượng"),
        new(25, 26, EvOp.NganPhieu, 4, Text: "Ngân Phiếu 2 Vạn Lượng"),
        new(27, 29, EvOp.Item, 356, 1, Text: "Túi Thảo Dược (Trung)"),
        new(30, 30, EvOp.Item, 357, 1, Text: "Túi Thảo Dược (Đại)"),
        new(31, 31, EvOp.Item, 358, 1, Text: "Bánh Ít Bát Bảo"),
        new(32, 32, EvOp.Item, 378, 1, Text: "Phiếu Ưu Đãi Bang Hội 15%"),
        new(33, 34, EvOp.Item, 402, 1, Text: "Túi Đá Quý cấp 2"),
        new(35, 35, EvOp.Item, 403, 1, Text: "Túi Đá Quý cấp 3"),
    };

    public static EvRoll? Pick(EvRoll[] table, int roll) =>
        table.Where(r => roll >= r.Lo && roll <= r.Hi).Select(r => (EvRoll?)r).FirstOrDefault();

    public static string StoneItemId(int slot) => slot switch
    {
        1 => EquipmentEnhanceLogic.StoneManhId,
        2 => EquipmentEnhanceLogic.StoneThienThachId,
        _ => EquipmentEnhanceLogic.StoneTinhThachId,
    };

    public static void GiveStone(RepeatableQuestEnv env, int slot, int n)
    {
        if (n <= 0) return;
        string id = StoneItemId(slot);
        if (!env.Inv.AddItem(id, n, true))
            env.Inv.PendingStageRewards[id] = env.Inv.PendingStageRewards.GetValueOrDefault(id) + n;
    }

    public static int CountStone(Inventory inv, int slot) =>
        inv.Bag.Where(i => i.ItemId == StoneItemId(slot)).Sum(i => i.Quantity);

    /// <summary>VsL: chân khí, trần 8×qp.</summary>
    public static void GiveChanKhi(ProgressionState p, long n) => p.ChanKhi = n <= 0 ? p.ChanKhi : p.ChanKhi > long.MaxValue - n ? long.MaxValue : p.ChanKhi + n; // không còn trần 8 triệu

    /// <summary>Vs2: điểm sư môn, trần 35×FZ.</summary>
    public static void GiveSuMon(ProgressionState p, int n) => p.SuMonPoints = (int)Math.Min(int.MaxValue, (long)p.SuMonPoints + Math.Max(0, n)); // không còn trần 35×FZ

    /// <summary>VfZ → sXgtv: mật tịch giang hồ c8; đã có thì nhận z0V(c8) Mảnh Mật Tịch.</summary>
    public static void GiveTome(RepeatableQuestEnv env, int c8)
    {
        int lu = JianghuTomeRules.Learn(env.Prog, c8, out string msg);
        if (lu > 0) env.GiveItem(MatTichFragment, lu);
        env.Say(msg);
    }

    /// <summary>Thực hiện một dòng bảng thưởng.</summary>
    public static void Apply(RepeatableQuestEnv env, EvRoll r)
    {
        switch (r.Op)
        {
            case EvOp.Silver: env.GiveBac((long)env.Rng.Next(r.A, r.B + 1) * Fh); break;
            case EvOp.Item: env.GiveItem(r.A, Math.Max(1, r.B)); break;
            case EvOp.Stone: GiveStone(env, r.A, env.Rng.Next(r.B, r.C + 1)); break;
            case EvOp.Tome: GiveTome(env, env.Rng.Next(r.A, r.B + 1)); break;
            // Vbq → FU: cộng ngân quỹ 5000 × n (như Dã Tẩu).
            case EvOp.NganPhieu: env.Prog.AddPoint("ngan_quy", r.A * 5 * Fh); break;
            case EvOp.Point:
            {
                int v = env.Rng.Next(r.A, r.B + 1);
                if (r.Key == "su_mon") GiveSuMon(env.Prog, v * SuMonRules.EarnRate); else env.Prog.AddPoint(r.Key, v);
                break;
            }
            case EvOp.MountShard: env.State.MountShards += r.A; break;
            case EvOp.ChanKhiCs: GiveChanKhi(env.Prog, (long)r.A * (env.Hero.ChuyenSinh + 1)); break;
        }
    }

    /// <summary>z1U: dùng vật phẩm sự kiện. null nếu không phải vật phẩm của hàm này; Ok=false thì không tiêu hao.</summary>
    public static RepeatableResult? Use(RepeatableQuestEnv env, int jassItem)
    {
        var st = env.State;
        switch (jassItem)
        {
            case DuaHau:
            {
                env.Prog.AddPoint("su_kien", 1);
                if (env.Rng.NextDouble() * 100 <= 10) env.GiveItem(401);
                env.GiveExp((long)env.Rng.Next(50, 101) * Fh);
                var r = Pick(DuaHauTable, env.Rng.Next(1, 7))!.Value;
                Apply(env, r);
                env.Say(r.Text);
                return env.Done();
            }
            case DieuGiay:
            {
                if (st.DieuGiayUsed >= MaxDieuGiayPerMatch)
                {
                    env.Say("Mỗi trận chỉ có thể sử dụng tối đa 10 Diều Giấy!");
                    return env.Done(false);
                }
                st.DieuGiayUsed++;
                env.GiveExp(DF);
                env.GiveBac(8 * Fh);
                env.Prog.AddPoint("su_kien", 4);
                st.DieuGiayTotal++;
                env.Say($"Sử dụng Diều Giấy lần {st.DieuGiayUsed} nhận được phần thưởng");
                env.Say($"Tích lũy Diều Giấy: {st.DieuGiayTotal}");
                if (Pick(DieuGiayTable, env.Rng.Next(1, 26)) is { } r) { Apply(env, r); env.Say(r.Text); }
                return env.Done();
            }
            case KyYeu:
            case LuuBut:
            {
                bool ky = jassItem == KyYeu;
                if (st.KyYeuLuuButUsed >= MaxKyYeuLuuButPerMatch)
                {
                    env.Say("Mỗi trận chỉ có thể sử dụng tối đa 30 Kỷ Yếu và Lưu Bút!");
                    return env.Done(false);
                }
                st.KyYeuLuuButUsed++;
                env.GiveExp(ky ? DF : 4L * DF);
                env.GiveBac((ky ? 10 : 30) * Fh);
                env.Prog.AddPoint("su_kien", ky ? 3 : 5);
                if (ky) st.KyYeuTotal++; else st.LuuButTotal++;
                string name = ky ? "Kỷ Yếu" : "Lưu Bút";
                var r = Pick(ky ? KyYeuTable : LuuButTable, env.Rng.Next(1, ky ? 20 : 36))!.Value;
                env.Say($"Sử dụng {name} {st.KyYeuLuuButUsed}/30 nhận được {r.Text}!");
                Apply(env, r);
                env.Say($"Đã sử dụng {(ky ? st.KyYeuTotal : st.LuuButTotal)} {name}!");
                return env.Done();
            }
        }
        return null;
    }

    /// <summary>z13 (lựa chọn 100): thưởng tích lũy 100 Diều Giấy, một lần.</summary>
    public static RepeatableResult ClaimDieuGiay(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (st.DieuGiayClaimed) { env.Say("Bạn đã nhận phần thưởng này rồi!"); return env.Done(false); }
        if (st.DieuGiayTotal < 100) { env.Say($"Đã sử dụng Diều Giấy: {st.DieuGiayTotal}/100!"); return env.Done(false); }
        st.DieuGiayClaimed = true;
        env.GiveBac(200L * Fh);
        GiveStone(env, 3, 40);
        env.Prog.AddPoint("su_kien", 40);
        st.MountShards += 50;
        env.Prog.AddPoint("ngan_quy", 20 * 5 * Fh);
        env.Say("Nhận thưởng sử dụng Diều Giấy 200 vàng, 40 Thiên Thạch Tinh Thạch, 5 Ngân Phiếu 2 Vạn Lượng, 50 Mảnh Thú Cưỡi, 40 điểm sự kiện!");
        return env.Done();
    }

    /// <summary>z1Z (101/102): 5 vàng + Bút Mực + Sổ Tay Trống → Kỷ Yếu; 10 vàng + Kỷ Yếu + Hoa Phượng Đỏ → Lưu Bút.</summary>
    public static RepeatableResult Craft(RepeatableQuestEnv env, int kind)
    {
        bool ky = kind == 1;
        long cost = (ky ? 5 : 10) * (long)Fh;
        if (env.Inv.Gold * Fh + env.Inv.Silver < cost) { env.Say("Không đủ ngân lượng!"); return env.Done(false); }
        int a = ky ? ButMuc : KyYeu, b = ky ? SoTayTrong : HoaPhuong;
        if (env.CountItem(a) < 1 || env.CountItem(b) < 1) { env.Say("Không đủ vật phẩm chế tạo!"); return env.Done(false); }
        env.TakeItem(a); env.TakeItem(b);
        env.SpendBac(cost);
        env.GiveItem(ky ? KyYeu : LuuBut);
        env.Say(ky ? "Nhận được 1 Kỷ Yếu!" : "Nhận được 1 Lưu Bút!");
        return env.Done();
    }

    /// <summary>z1Y (103/104): thưởng tích lũy dùng 100 Kỷ Yếu / Lưu Bút, một lần.</summary>
    public static RepeatableResult ClaimKyYeuLuuBut(RepeatableQuestEnv env, int kind)
    {
        var st = env.State;
        bool ky = kind == 1;
        if (ky ? st.KyYeuClaimed : st.LuuButClaimed) { env.Say("Bạn đã nhận phần thưởng này rồi!"); return env.Done(false); }
        int used = ky ? st.KyYeuTotal : st.LuuButTotal;
        if (used < 100) { env.Say($"Đã sử dụng {used}/100 {(ky ? "Kỷ Yếu" : "Lưu Bút")}!"); return env.Done(false); }
        if (ky)
        {
            st.KyYeuClaimed = true;
            env.GiveBac(4L * DF);
            GiveChanKhi(env.Prog, 3L * DF);
            env.Prog.AddPoint("tu_quang", 8 * FZ);
            env.Prog.AddPoint("tang_kiem", 3 * FZ);
            GiveStone(env, 3, 40);
            env.Prog.AddPoint("su_kien", 100);
            env.GiveItem(362);
            env.Say("Nhận thưởng sử dụng Kỷ Yếu 400 vàng, Bảo Rương Thần Nông, 40 Thiên Thạch Tinh Thạch, 300k Chân Khí, 30000 Điểm Tàng Kiếm, 80000 Điểm Tử Quang Các, Vòng sáng và danh hiệu, 100 điểm sự kiện!");
        }
        else
        {
            st.LuuButClaimed = true;
            env.GiveBac(5L * DF);
            GiveChanKhi(env.Prog, 4L * DF);
            env.Prog.AddPoint("tu_quang", 15 * FZ);
            env.Prog.AddPoint("tang_kiem", 5 * FZ);
            GiveStone(env, 3, 50);
            env.Prog.AddPoint("su_kien", 200);
            env.GiveItem(362, 2);
            env.GiveItem(359, 20);
            env.GiveItem(360, 20);
            env.GiveItem(361, 20);
            env.Say("Nhận thưởng sử dụng Lưu Bút 500 vàng, 2 Bảo Rương Thần Nông, 50 Thiên Thạch Tinh Thạch, 400k Chân Khí, 50000 Điểm Tàng Kiếm, 150000 Điểm Tử Quang Các, 20 Bánh Bột Vàng, 20 Minh Nguyệt Dạ, 20 Tây Bắc Vọng, Thú cưỡi, 200 điểm sự kiện!");
        }
        return env.Done();
    }
}

public static class EventNpcRules
{
    public const int Fh = RepeatableQuestConst.Fh, FZ = RepeatableQuestConst.FZ, DF = EventItemRules.DF;
    public static readonly string[] GemTypeNames = { "Huyết Trích Thạch", "Nguyệt Bạch Thạch", "Hổ Phách Thạch", "Hắc Diệu Thạch" };
    public const int GemStockCap = 80;

    /// <summary>kkip (136/137): tiêu hao lu cái bi → nhận c8 cái Op.</summary>
    public static RepeatableResult Exchange(RepeatableQuestEnv env, int takeItem, int takeQty, int giveItem, int giveQty)
    {
        if (env.CountItem(takeItem) < takeQty) { env.Say("Không đủ vật phẩm!"); return env.Done(false); }
        env.TakeItem(takeItem, takeQty);
        env.GiveItem(giveItem, giveQty);
        env.Say("Đổi thành công!");
        return env.Done();
    }

    /// <summary>vlip/VN8: cộng đá quý loại lu (1..4) cấp Fg vào kho, trần 80 mỗi loại-cấp. Trả số thực nhận.</summary>
    public static int AddGem(ProgressionState p, int type, int grade, int qty)
    {
        int key = (type - 1) * 8 + grade;
        int cur = p.GemStock.GetValueOrDefault(key);
        int add = Math.Max(0, Math.Min(qty, GemStockCap - cur));
        p.GemStock[key] = cur + add;
        return add;
    }

    /// <summary>fQio4 (116/117): 1 huân chương → đá cấp 1/2/3 (80/15/5%), 5 huân chương → cấp 2/3/4.</summary>
    public static RepeatableResult HeroMedalGemBag(RepeatableQuestEnv env, int kind)
    {
        int cost = kind == 1 ? 1 : 5;
        int roll = env.Rng.Next(1, 101);
        if (env.Prog.HeroMedals < cost)
        {
            env.Say($"Huân Chương Anh Hùng hiện tại không đủ: {env.Prog.HeroMedals}/{cost} !");
            return env.Done(false);
        }
        env.Prog.HeroMedals -= cost;
        env.State.GemAccum += cost;
        env.Say($"Tích lũy đá quý: {env.State.GemAccum}");
        int baseGrade = kind == 1 ? 1 : 2;
        int grade = roll <= 80 ? baseGrade : roll <= 95 ? baseGrade + 1 : baseGrade + 2;
        int type = env.Rng.Next(1, 5);
        int got = AddGem(env.Prog, type, grade, 1);
        env.Say($"Nhận được {got} {GemTypeNames[type - 1]} (Cấp {grade})");
        return env.Done();
    }

    /// <summary>
    /// Một công thức đổi trang bị sang bậc kế: zCC/zCA/zCq (Tử Quang), cs8e2 (Chiến Cuồng), bJ32 (Sát Tinh), ywvj (Sát Thần), zXw (hai loại nhẫn).
    /// Ore/Wood = số Vân Mẫu và Đàn Mộc bậc 10.
    /// </summary>
    public sealed record GearUpgradeRecipe(string Title, int FromFirst, int FromLast, int FromBase, int ToBase,
        long Silver, int TuQuang, int TinhThach, (int item, int qty)[] Materials, string NeedGearText, string MoneyText, int OreWood = 0);

    public const string OreTier10 = "Eitn:10", WoodTier10 = "KW7k:10";

    public static readonly GearUpgradeRecipe TuQuangViemDe = new("Tử Quang Viêm Đế", 5401, 5431, 5400, 6300, 6L * DF, DF, 25,
        new[] { (169, 1), (179, 1) }, "Cần đặt trang bị Tử Quang Các trong hành trang!", "Yêu cầu 600 vàng và 100000 tích lũy Tử Quang Các!");
    public static readonly GearUpgradeRecipe LongDang = new("Long Đằng", 6301, 6331, 6300, 7100, 8L * DF, DF, 35,
        new[] { (169, 1), (307, 1), (308, 1) }, "Cần đặt trang bị Tử Quang Viêm Đế trong hành trang!", "Yêu cầu 800 vàng và 100000 tích lũy Tử Quang Các!");
    public static readonly GearUpgradeRecipe PhungVu = new("Phụng Vũ", 6301, 6331, 6300, 7800, 12L * DF, 15 * FZ, 40,
        new[] { (169, 1), (409, 1), (308, 2) }, "Cần đặt trang bị Tử Quang Viêm Đế trong hành trang!", "Yêu cầu 1200 vàng và 150000 tích lũy Tử Quang Các!");

    public static readonly GearUpgradeRecipe ChienCuong = new("Chiến Cuồng", 6201, 6218, 6200, 7500, 10L * DF, 0, 35,
        new[] { (169, 1), (311, 1), (312, 2) }, "Cần đặt vũ khí Phá Quân trong hành trang!", "Yêu cầu 1000 vàng!", OreWood: 30);
    public static readonly GearUpgradeRecipe SatTinh = new("Sát Tinh", 4901, 4918, 4900, 8100, 5L * DF, 0, 10,
        new[] { (169, 1), (410, 1) }, "Cần đặt vũ khí Sát Thủ trong hành trang!", "Yêu cầu 500 vàng!", OreWood: 5);
    public static readonly GearUpgradeRecipe SatThan = new("Sát Thần", 8101, 8118, 8100, 8200, 15L * DF, 0, 40,
        new[] { (169, 1), (411, 1), (312, 3) }, "Cần đặt vũ khí Sát Tinh trong hành trang!", "Yêu cầu 1500 vàng!", OreWood: 30);
    public static readonly GearUpgradeRecipe VoCuc = new("Vô Cực Giới Chỉ", 7201, 7203, 7200, 8400, 20L * DF, 0, 50,
        new[] { (169, 1), (414, 1), (316, 1000) }, "Cần đặt Thiên Địa Giới Chỉ trong hành trang!", "Yêu cầu 2000 vàng!");
    public static readonly GearUpgradeRecipe MinhTinh = new("Minh Tinh Giới Chỉ", 7204, 7206, 7200, 8400, 20L * DF, 0, 50,
        new[] { (169, 1), (415, 1), (316, 1000) }, "Cần đặt Nhật Nguyệt Giới Chỉ trong hành trang!", "Yêu cầu 2000 vàng!");

    /// <summary>Lựa chọn NPC → công thức.</summary>
    public static GearUpgradeRecipe? GearUpgradeFor(int option) => option switch
    {
        54 => TuQuangViemDe, 80 => LongDang, 122 => PhungVu, 83 => ChienCuong,
        119 => SatTinh, 120 => SatThan, 125 => VoCuc, 126 => MinhTinh,
        _ => null,
    };

    /// <summary>zCC/zCA/zCq…: đổi trang bị trong hành trang sang bậc mới, giữ cường hóa và khảm (KC/Cv/CP).</summary>
    public static RepeatableResult UpgradeGear(RepeatableQuestEnv env, GearUpgradeRecipe r, Func<string, bool> itemExists, Func<string, int?>? gearCode = null)
    {
        if (env.Inv.Gold * Fh + env.Inv.Silver < r.Silver || env.Prog.TuQuangPoints < r.TuQuang)
        { env.Say(r.MoneyText); return env.Done(false); }
        if (EventItemRules.CountStone(env.Inv, 3) < r.TinhThach)
        { env.Say($"Cần {r.TinhThach} Thiên Thạch Tinh Thạch!"); return env.Done(false); }
        ItemInstance? gear = null; int code = 0;
        foreach (var it in env.Inv.Bag)
        {
            if ((gearCode ?? ContentDatabase.MapEquipCode)(it.ItemId) is not int c || c < r.FromFirst || c > r.FromLast) continue;
            gear = it; code = c; break;
        }
        if (gear == null) { env.Say(r.NeedGearText); return env.Done(false); }
        string target = $"map_equip_{r.ToBase + code - r.FromBase}";
        if (!itemExists(target)) { env.Say($"Thiếu dữ liệu trang bị {target}."); return env.Done(false); }
        var stock = env.Prog.CraftResources;
        if (stock.GetValueOrDefault(OreTier10) < r.OreWood || stock.GetValueOrDefault(WoodTier10) < r.OreWood)
        { env.Say($"Cần {r.OreWood} Vân Mẫu và {r.OreWood} Đàn Mộc!"); return env.Done(false); }
        if (r.Materials.Any(m => env.CountItem(m.item) < m.qty)) { env.Say("Không đủ nguyên liệu chế tạo!"); return env.Done(false); }
        if (r.OreWood > 0)
        {
            stock[OreTier10] -= r.OreWood;
            stock[WoodTier10] -= r.OreWood;
        }
        foreach (var (item, qty) in r.Materials) env.TakeItem(item, qty);
        env.SpendBac(r.Silver);
        env.Prog.TuQuangPoints -= r.TuQuang;
        env.Inv.RemoveItem(EquipmentEnhanceLogic.StoneTinhThachId, r.TinhThach);
        gear.ItemId = target;
        env.Say($"Bạn đã nâng cấp trang bị {r.Title}!");
        return env.Done();
    }

    /// <summary>zC0 (108): Tuyệt Thế Thần Binh Phù — 1650 vàng, bấm lần nữa hoàn trả. Hiệu lực trong trận.</summary>
    public const long TuyetTheCost = 165L * FZ;

    public static RepeatableResult ToggleTuyetThe(RepeatableQuestEnv env)
    {
        var st = env.State;
        if (!st.TuyetTheCharm)
        {
            if (!env.SpendBac(TuyetTheCost)) { env.Say("Không đủ ngân lượng!"); return env.Done(false); }
            st.TuyetTheCharm = true;
            env.Say("Sử dụng Tuyệt Thế Thần Binh Phù, hiệu quả chỉ mất khi thoát khỏi trận hoặc đã rơi vũ khí Tuyệt Thế (có thể hoàn trả)!");
        }
        else
        {
            env.GiveBac(TuyetTheCost);
            st.TuyetTheCharm = false;
            env.Say("Hoàn trả Tuyệt Thế Thần Binh Phù nhận lại ngân lượng");
        }
        return env.Done();
    }

    /// <summary>DM8 theo B2 (zxB…): vũ khí Tuyệt Thế của nhánh; B2 15 dùng chung 6107 như JASS.</summary>
    public static int TuyetTheWeaponOf(int b2) => b2 switch
    {
        >= 1 and <= 14 => 6100 + b2,
        15 => 6107,
        >= 16 and <= 19 => 6099 + b2,
        _ => 0,
    };

    /// <summary>zCx: vũ khí Tuyệt Thế rơi từ boss thế giới — dùng phù thì là vũ khí của nhánh (và tắt phù), không thì ngẫu nhiên 6101..6118.</summary>
    public static int RollTuyetThe(RepeatableQuestState st, int b2, Random rng)
    {
        if (st.TuyetTheCharm && TuyetTheWeaponOf(b2) is > 0 and var w) { st.TuyetTheCharm = false; return w; }
        return rng.Next(6101, 6119);
    }

    /// <summary>zg3 (37): Tỏa Yêu Chung — 6 Hổ Vĩ, 20 phút GN +0.4; không dùng chung với hiệu ứng thuốc loại 5.</summary>
    public const int HoVi = 20, HoViCost = 6;
    public const double ToaYeuChungSeconds = 1200, ToaYeuChungAm = 0.4;
    public const string ToaYeuChungBuffId = "toa_yeu_chung";

    public static BuffDefinition ToaYeuChungBuff() => new()
    {
        Id = ToaYeuChungBuffId, Name = "Tỏa Yêu Chung", Duration = ToaYeuChungSeconds, Dispellable = false,
        Modifiers = { new StatModifier(ToaYeuChungBuffId, StatKey.AmDamagePct, ToaYeuChungAm) },
    };

    public static RepeatableResult UseToaYeuChung(RepeatableQuestEnv env)
    {
        if (env.Hero.Buffs.ActiveBuffs.Any(b => b.Def.Id == ToaYeuChungBuffId || b.Def.Id == ElixirRules.BuffId(5)))
        { env.Say("Trong cùng thời điểm chỉ có thể kích hoạt một hiệu ứng!"); return env.Done(false); }
        if (env.CountItem(HoVi) < HoViCost) { env.Say("Không đủ 6 Hổ Vĩ!"); return env.Done(false); }
        env.TakeItem(HoVi, HoViCost);
        env.Hero.Buffs.Apply(ToaYeuChungBuff(), env.Hero.Id);
        env.Say("Bạn nhận được trạng thái trong 20 phút tăng 40% lực tấn công lên quái vật hệ âm!");
        return env.Done();
    }

    /// <summary>
    /// z19 (141): nhiệm vụ Dã Tẩu loại "vật phẩm ở NPC" (Sil ≥ 460) — đúng NPC thì phát vật phẩm một lần mỗi nhiệm vụ.
    /// NPC khớp theo tên trong lời nhắc PaMJ (thay cho DUP của VeJ vì thiếu activated tooltip).
    /// </summary>
    public static RepeatableResult DaTauNpcItem(RepeatableQuestEnv env, string npcName)
    {
        var st = env.State;
        if (st.DaTauSelector < 74) { env.Say("Ta không có vật phẩm nào cho ngươi."); return env.Done(false); }
        if (!DaTauNpcMatches(DaTauRules.Hint(st.DaTauSelector), npcName)) { env.Say("Ta không có vật phẩm ngươi cần tìm."); return env.Done(false); }
        if (st.DaTauNpcItemGiven) { env.Say("Ngươi đã nhận vật phẩm này rồi!"); return env.Done(false); }
        env.GiveItem(DaTauRules.ItemIndex(st.DaTauSelector));
        st.DaTauNpcItemGiven = true;
        env.Say("Nhận được vật phẩm nhiệm vụ Dã Tẩu!");
        return env.Done();
    }

    public static bool DaTauNpcMatches(string hint, string npcName)
    {
        int at = hint.IndexOf(" ở ", StringComparison.Ordinal);
        if (at < 0) return false;
        string who = hint[(at + 3)..];
        int paren = who.IndexOf(" (", StringComparison.Ordinal);
        if (paren >= 0) who = who[..paren];
        return Norm(who) == Norm(npcName);
    }

    // "Gia Các Kỳ" trong lời nhắc = NPC "Gia Cát Kỳ".
    private static string Norm(string s) => s.Trim().Replace("Gia Các", "Gia Cát");
}
