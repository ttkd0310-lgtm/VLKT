using VLKT.Core;

namespace VLKT.Net;

/// <summary>Danh hiệu: kích hoạt (bL4s → zqb) và chọn hiển thị (zq9).</summary>
public partial class CoopNetworkManager
{
    /// <summary>ui action "danh_hieu": a = "activate" | "display", n = chỉ số danh hiệu 1..48 (display 0 = tắt).</summary>
    private string ActionTitle(PlayerSession s, string a, int n)
    {
        switch (a)
        {
            case "activate":
            {
                if (!s.Entity.IsAlive) return "Không thể thao tác khi đang trọng thương !";
                bool had = TitleRules.Owns(s.Progression, n);
                string msg = TitleRules.Activate(s.Progression, n, s.Entity.Level);
                if (!had && TitleRules.Owns(s.Progression, n))
                {
                    RefreshEntityModifiers(s);
                    OnAudioEvent?.Invoke("levelup");
                }
                return msg;
            }
            case "display": return TitleRules.Display(s.Progression, n);
            default: return "Thao tác không hợp lệ.";
        }
    }
}
