using VLKT.Core;

namespace VLKT.Net;

/// <summary>Lịch Duyệt: nhận Phúc Lợi và hồi thành không tốn phù. Máy chủ luôn tự tính lại cấp.</summary>
public partial class CoopNetworkManager
{
    private const int BienKinhScroll = 476;

    private string ActionPhucLoi(PlayerSession s, int tier)
    {
        if (!s.Entity.IsAlive) return "Không thể thao tác khi đang trọng thương !";
        var res = PhucLoiRules.Claim(BuildRepeatableEnv(s), tier);
        if (res.Ok)
        {
            RefreshEntityModifiers(s);
            OnAudioEvent?.Invoke("quest_complete");
        }
        return res.Message;
    }

    /// <summary>z9b: hồi thành về Biện Kinh, thời gian niệm giảm theo cấp Lịch Duyệt.</summary>
    private bool TryRecall(PlayerSession s, out string message)
    {
        int level = LichDuyetRules.Level(s.Progression);
        if (level < LichDuyetRules.RecallLevel)
            message = $"Cần Lịch Duyệt cấp {LichDuyetRules.RecallLevel} để hồi thành không tốn phù (hiện cấp {level}).";
        else if (s.ReturnScroll != null) message = "Đang hồi thành.";
        else if (!CanBeginReturn(s) || TownScroll.FromIndex(BienKinhScroll) is not { } town) message = "Không thể hồi thành lúc này.";
        else
        {
            message = BeginReturn(s, town, LichDuyetRules.RecallSeconds(level));
            return true;
        }
        return false;
    }

    private bool CanBeginReturn(PlayerSession s) =>
        !s.Death.IsDead && s.Entity.IsAlive && s.OpeningChest == null && !s.Entity.IsDancing &&
        !s.Entity.IsDisplaced && s.Entity.Buffs.CanCast && Combat?.IsChanneling(s.Entity) != true;

    private static string BeginReturn(PlayerSession s, TownScroll town, double seconds)
    {
        s.PendingMove = null;
        s.HasMoveOrder = false;
        s.AutoAttackTargetMobId = "";
        s.AttackSwing.Cancel();
        s.ReturnScroll = town;
        s.ReturnRunTo = null;
        s.ReturnSeconds = seconds;
        return $"Đang hồi thành về {town.Name} trong {seconds:0.#} giây.";
    }
}
