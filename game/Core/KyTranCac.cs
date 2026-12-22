using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Một món của Kỳ Trân Các. Id giữ thứ tự gốc (ability GdfG), Xu = giá gốc.</summary>
public sealed record KyTranItem(int Id, string Name, int Xu, string Effect, int MaxBuys = 0)
{
    /// <summary>10 xu = 1 Huân Chương Anh Hùng, làm tròn lên.</summary>
    public int Medals => (Xu + 9) / 10;
}

/// <summary>Số lần mua, thời gian Tu Luyện Đơn còn lại và hiệu lực trong trận.</summary>
public sealed class KyTranState
{
    public Dictionary<int, int> Bought { get; set; } = new();
    public int TuLuyenSeconds { get; set; }
    /// <summary>% thêm nguyên liệu của Thần Nông Đơn (Sz8 = 20) hoặc Cường Hiệu Thần Nông Đơn (Sz7 = 30) trong trận này.</summary>
    public int ThanNong { get; set; }
    public bool CuocThanNong { get; set; }
    public bool LenhKy { get; set; }

    public void EnterMatch()
    {
        ThanNong = 0;
        CuocThanNong = LenhKy = false;
    }
}

/// <summary>
/// Kỳ Trân Các (JASS pcuc, ability GdfG/XKsV): bỏ xu nạp tiền, trả bằng Huân Chương Anh Hùng.
/// Hiệu ứng và số lượng theo JASS; Dịch Cân Tẩy Tủy Đan (món 5) đã bị map gốc gỡ nên không bán.
/// </summary>
public static class KyTranCacRules
{
    public const int RequiredLevel = 1;
    public const int TuLuyenStep = 900, TuLuyenTick = 30;
    public const double TuLuyenFactor = 1.3;
    public const int LenhKyBonus = 5, CuocBonus = 20;
    public const double CuocCut = .5;

    public static readonly IReadOnlyList<KyTranItem> Items = new KyTranItem[]
    {
        new(1, "Bàn Long Bích", 20, "Nhận 10 vàng"),
        new(12, "Hoàng Kim Đại Ngân Phiếu", 1800, "Nhận 1.000 vàng"),
        new(2, "Bồi Nguyên Đơn", 100, "Nhận 29.000 chân khí"),
        new(9, "Tu Luyện Đơn", 15, "15 phút kinh nghiệm hạ quái +30%, dùng nhiều lần cộng dồn thời gian"),
        new(4, "Sư Môn Lệnh Thư", 50, "Mang theo khi trả nhiệm vụ sư môn: 20% nhận gấp đôi cống hiến (chỉ mất khi có tác dụng)"),
        new(3, "Thần Nông Đơn", 120, "Trong trận này: 20% nhận thêm 1 nguyên liệu khi thu thập"),
        new(22, "Cường Hiệu Thần Nông Đơn", 220, "Trong trận này: 30% nhận thêm 1 nguyên liệu khi thu thập"),
        new(23, "Cuốc Thần Nông", 150, "Trong trận này: thêm 20% nhận nguyên liệu và thu thập nhanh hơn 0,5 giây"),
        new(6, "Bao Mảnh Thiên Thạch", 490, "Nhận 33 Mảnh Thiên Thạch", 1),
        new(7, "Bao Thiên Thạch", 990, "Nhận 33 Thiên Thạch", 1),
        new(8, "Bao Thiên Thạch Tinh Thạch", 1990, "Nhận 33 Thiên Thạch Tinh Thạch", 1),
        new(24, "Rương Thiên Thạch Tinh Thạch", 4990, "Nhận 66 Thiên Thạch Tinh Thạch", 2),
        new(10, "Lệnh Kỳ Bang Hội", 120, "Trong trận này: thêm 5% cơ hội nhận cống hiến bang khi hạ Cao Thủ Môn Phái"),
        new(11, "Thiên Đao Tửu", 50, "Dùng khi bày Yến Tiệc Bang Hội: kinh nghiệm, cống hiến và chân khí +30%"),
        new(17, "Phiếu Ưu Đãi Bang Hội (10%)", 120, "Giảm 10% cho một lần mua ở Cửa Hàng Bang Hội"),
        new(18, "Phiếu Ưu Đãi Bang Hội (15%)", 300, "Giảm 15% cho một lần mua ở Cửa Hàng Bang Hội"),
        new(19, "Phiếu Ưu Đãi Bang Hội (20%)", 520, "Giảm 20% cho một lần mua ở Cửa Hàng Bang Hội"),
        new(20, "Tàng Kiếm Mật Tín", 250, "30 phút nhận gấp đôi tích lũy Tàng Kiếm Sơn Trang"),
        new(21, "Tử Quang Mật Tín", 350, "30 phút nhận gấp đôi tích lũy Tử Quang Các"),
        new(13, "Đồng Hành Tẩy Tủy Đơn (Sức mạnh)", 250, "Đổi căn cốt đồng hành đang xuất chiến thành sức mạnh"),
        new(14, "Đồng Hành Tẩy Tủy Đơn (Gân cốt)", 250, "Đổi căn cốt đồng hành đang xuất chiến thành gân cốt"),
        new(15, "Đồng Hành Tẩy Tủy Đơn (Nội công)", 250, "Đổi căn cốt đồng hành đang xuất chiến thành nội công"),
        new(16, "Đồng Hành Tẩy Tủy Đơn (Thân pháp)", 250, "Đổi căn cốt đồng hành đang xuất chiến thành thân pháp"),
    };

    public static KyTranItem? Find(int id) => Items.FirstOrDefault(i => i.Id == id);

    /// <summary>Vật phẩm JASS được phát vào túi, null nếu món có tác dụng ngay.</summary>
    private static int? BagItem(int id) => id switch
    {
        4 => 200, 11 => YenTiecRules.ThienDaoTuu, >= 13 and <= 16 => 233 + id, >= 17 and <= 19 => 360 + id, _ => null,
    };

    private static (string Id, int Qty)? Stones(int id) => id switch
    {
        6 => (EquipmentEnhanceLogic.StoneManhId, 33),
        7 => (EquipmentEnhanceLogic.StoneThienThachId, 33),
        8 => (EquipmentEnhanceLogic.StoneTinhThachId, 33),
        24 => (EquipmentEnhanceLogic.StoneTinhThachId, 66),
        _ => null,
    };

    private static string BoostKey(int id) => id == 20 ? "tang_kiem" : "tu_quang";

    /// <summary>Lý do chưa mua được, rỗng nếu mua được.</summary>
    public static string Blocker(ProgressionState p, int id, DateTimeOffset now)
    {
        if (Find(id) is not { } item) return "Không có món này.";
        if (LichDuyetRules.Level(p) < RequiredLevel) return $"Cần Lịch Duyệt cấp {RequiredLevel}.";
        var s = p.KyTran;
        if (item.MaxBuys > 0 && s.Bought.GetValueOrDefault(id) >= item.MaxBuys) return $"Đã mua đủ {item.MaxBuys} lần.";
        bool active = id switch
        {
            3 => s.ThanNong >= 20, 22 => s.ThanNong >= 30, 23 => s.CuocThanNong, 10 => s.LenhKy,
            20 or 21 => p.GuildBoostUntil.GetValueOrDefault(BoostKey(id)) > now, _ => false,
        };
        if (active) return "Đang có hiệu lực.";
        return p.HeroMedals < item.Medals ? $"Cần {item.Medals} Huân Chương Anh Hùng, đang có {p.HeroMedals}." : "";
    }

    /// <summary>Trừ huân chương và phát hàng trong một bước; phát không được thì không trừ.</summary>
    public static RepeatableResult Buy(RepeatableQuestEnv env, int id, DateTimeOffset now)
    {
        var p = env.Prog;
        string why = Blocker(p, id, now);
        if (why.Length > 0) { env.Say(why); return env.Done(false); }
        var item = Find(id)!;
        if (!Deliver(env, id, now))
        {
            env.Say("Không thể nhận vật phẩm. Kiểm tra hành trang.");
            return env.Done(false);
        }
        p.HeroMedals -= item.Medals;
        if (item.MaxBuys > 0) p.KyTran.Bought[id] = p.KyTran.Bought.GetValueOrDefault(id) + 1;
        env.Say($"Đã đổi {item.Name} với {item.Medals} Huân Chương Anh Hùng. {item.Effect}.");
        return env.Done();
    }

    private static bool Deliver(RepeatableQuestEnv env, int id, DateTimeOffset now)
    {
        var p = env.Prog;
        if (BagItem(id) is { } bag) return env.GiveItem(bag);
        if (Stones(id) is { } stone) return env.Inv.AddItem(stone.Id, stone.Qty, true);
        switch (id)
        {
            case 1: env.GiveBac(10L * RepeatableQuestConst.Fh); break;
            case 12: env.GiveBac(1000L * RepeatableQuestConst.Fh); break;
            case 2: EventItemRules.GiveChanKhi(p, 29000); break;
            case 3: p.KyTran.ThanNong = 20; break;
            case 22: p.KyTran.ThanNong = 30; break;
            case 23: p.KyTran.CuocThanNong = true; break;
            case 10: p.KyTran.LenhKy = true; break;
            case 9: p.KyTran.TuLuyenSeconds += TuLuyenStep; break;
            case 20 or 21: p.GuildBoostUntil[BoostKey(id)] = now.AddMinutes(30); break;
            default: return false;
        }
        return true;
    }

    /// <summary>z_b: % nhận thêm 1 nguyên liệu khi thu thập.</summary>
    public static int GatherBonus(ProgressionState p) => p.KyTran.ThanNong + (p.KyTran.CuocThanNong ? CuocBonus : 0);

    /// <summary>S7o: kinh nghiệm hạ quái ×1,3 khi Tu Luyện Đơn còn thời gian.</summary>
    public static long KillExp(ProgressionState p, long gain) => p.KyTran.TuLuyenSeconds > 0 ? (long)(gain * TuLuyenFactor + 1e-6) : gain;

    /// <summary>Trừ thời gian chơi thật; máy chủ gọi mỗi <see cref="TuLuyenTick"/> giây để không phải gửi lại nhân vật từng giây.</summary>
    public static bool TickTuLuyen(ProgressionState p, int seconds)
    {
        if (p.KyTran.TuLuyenSeconds <= 0) return false;
        p.KyTran.TuLuyenSeconds = Math.Max(0, p.KyTran.TuLuyenSeconds - seconds);
        return p.KyTran.TuLuyenSeconds == 0;
    }
}
