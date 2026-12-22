using System.Collections.Generic;
using System;

namespace VLKT.Core;

/// <summary>Cách chọn mục tiêu khi bấm phím kỹ năng.</summary>
public static class SkillTargeting
{
    /// <summary>Điểm dưới chuột, kéo về bán kính <see cref="SkillCastSpec.PointRange"/> nếu xa hơn.</summary>
    public const string Point = "point";
    /// <summary>Chỉ lấy hướng từ nhân vật tới chuột (chiêu bắn thẳng).</summary>
    public const string Facing = "facing";
    /// <summary>Không cần mục tiêu: tác dụng lên bản thân.</summary>
    public const string Self = "self";
    /// <summary>Cần một kẻ địch (đang chọn hoặc gần chuột nhất).</summary>
    public const string Unit = "unit";
    /// <summary>Một anh hùng phe mình: đồng đội gần chuột / đang chọn, không có thì chính mình (ANcl targs "friend,self",
    /// JASS lọc IsUnitType HERO, vd. Linh Cổ mw38y).</summary>
    public const string Ally = "ally";
}

/// <summary>Một lần đổi động tác giữa chiêu (SetUnitAnimation / SetUnitTimeScale trong vòng lặp của map gốc).</summary>
public sealed class AnimStepDef
{
    /// <summary>Thời điểm lần phát đầu (s từ lúc thi triển; chiêu gồng chịu tốc xuất chiêu thì nhân theo hệ số gồng).</summary>
    public double At { get; set; }
    public string Anim { get; set; } = "";
    /// <summary>Tốc độ clip; 0 = bằng AnimSpeed của chiêu.</summary>
    public double Speed { get; set; }
    /// <summary>Phát lại mỗi chừng này giây; 0 = một lần.</summary>
    public double Every { get; set; }
    /// <summary>Số lần phát; 0 = tới khi hết gồng (chỉ chiêu gồng).</summary>
    public int Count { get; set; }
}

/// <summary>
/// Cách thi triển của một kỹ năng theo map gốc: kiểu mục tiêu, thời gian gồng (follow-through của ability Channel),
/// có phải chờ gồng xong mới ra đòn không, và animation nhân vật dùng khi gồng.
/// </summary>
public sealed class SkillCastSpec
{
    public bool RequiresMount { get; set; }
    /// <summary>Không thi triển được khi người thi triển đang mang một trong các buff này (vd. Dương Gia Cung trong Kỳ Môn Thuẫn KDRh).</summary>
    public List<string> BlockedByCasterBuffs { get; set; } = new();
    /// <summary>Ngắt gồng thì huỷ mọi đòn chưa tới của lần thi triển (map gốc: vòng lặp kiểm tra GetUnitCurrentOrder rồi dừng).</summary>
    public bool CancelStrikesOnInterrupt { get; set; }
    /// <summary>Cầm khúc (map gốc: vòng lặp đếm nhịp, mỗi nhịp kiểm tra GetUnitCurrentOrder): các đợt của Effects[PulseEffectIndex]
    /// chỉ ra khi còn đang gồng chính lần thi triển đó; -1 = không phải cầm khúc.</summary>
    public int PulseEffectIndex { get; set; } = -1;
    /// <summary>Lịch đổi động tác giữa chiêu; chiêu gồng bị ngắt thì các bước còn lại bỏ.</summary>
    public List<AnimStepDef> AnimSteps { get; set; } = new();
    /// <summary>Mỗi nhịp trừ chừng này nội lực; không đủ thì map gốc ra lệnh "stop" và khúc bị ngắt ngay nhịp đó.</summary>
    public double PulseManaCost { get; set; }
    /// <summary>Thời gian gồng = Delay + (số nhịp − 1) × WaveInterval của Effects[PulseEffectIndex] (đổi theo cấp ô kéo dài khúc).</summary>
    public bool HoldFromPulses { get; set; }
    /// <summary>Đang gồng chiêu này thì bấm lại chính nó không có tác dụng; chiêu khác vẫn ngắt để đổi.
    /// Cố ý khác map gốc: z8j khoá mọi ô 2..14 suốt cầm khúc.</summary>
    public bool BlocksRecast { get; set; }
    public bool ScaleSongInterval { get; set; }
    public double PulseTimerStep { get; set; }
    public string PulseAnim { get; set; } = "";
    public double PulseAnimAfterSeconds { get; set; }
    public double PulseAnimSpeed { get; set; } = 1;

    // JASS đặt lại F9 sau mỗi lần bộ đếm xuống <= 0, không giữ phần dư.
    public double PulsePeriod(double interval) => PulseTimerStep > 0
        ? Math.Ceiling(interval / PulseTimerStep - 1e-9) * PulseTimerStep : interval;

    public double PulseSpeed(int pulse, double interval)
    {
        int first = (int)(PulseAnimAfterSeconds / interval);
        if (pulse < first) return 0;
        return first == 0 ? AnimSpeed : PulseAnimSpeed;
    }
    /// <summary>Bị ngắt giữa chừng: lăn (0–100) ≤ tỉ lệ này thì hồi InterruptHealPctMaxHp sinh lực tối đa (NMD zcM).</summary>
    public double InterruptHealChancePct { get; set; }
    public double InterruptHealPctMaxHp { get; set; }
    /// <summary>Hết khúc hoặc bị ngắt: hồi tỉ lệ sinh lực tối đa này (NMD Thiên Âm 100%, Ô Dạ Đề uO qo%).</summary>
    public double EndHealPctMaxHp { get; set; }
    public string Targeting { get; set; } = SkillTargeting.Point;
    /// <summary>Bán kính tối đa của điểm chuột (m); 0 = không giới hạn.</summary>
    public double PointRange { get; set; }
    /// <summary>Thời gian nhân vật phải đứng gồng (s); 0 = không gồng.</summary>
    public double ChannelSeconds { get; set; }
    /// <summary>Đúng: hiệu ứng chỉ ra sau <see cref="GateSeconds"/> nếu không bị huỷ; sai: ra ngay, gồng chỉ giữ tư thế.</summary>
    public bool Gated { get; set; }
    /// <summary>Buff tự thân của chiêu chỉ tồn tại khi còn gồng: hết gồng hoặc bị ngắt (đi, ra lệnh khác) thì gỡ (CBB Khất Thiên Thảo Địa ukh9).</summary>
    public bool BuffEndsWithChannel { get; set; }
    /// <summary>Thời điểm chiêu bùng phát khi <see cref="Gated"/> (s); 0 = bằng <see cref="ChannelSeconds"/>.</summary>
    public double GateSeconds { get; set; }
    /// <summary>Tên clip animation của nhân vật khi thi triển, ví dụ "Spell Six".</summary>
    public string Anim { get; set; } = "";
    /// <summary>Tốc độ phát clip (SetUnitTimeScale của map gốc).</summary>
    public double AnimSpeed { get; set; } = 1.0;
    /// <summary>Clip phát khi gồng xong (SetUnitAnimation cuối kênh), rỗng nếu không có.</summary>
    public string EndAnim { get; set; } = "";
    /// <summary>Hiện thanh gồng với tên này (VaE của map gốc); rỗng = không hiện.</summary>
    public string BarLabel { get; set; } = "";
    /// <summary>Độ dài thanh (s); 0 = bằng thời gian gồng. Vô Cực Phong Lôi hiện 10 s dù chỉ gồng 1 s.</summary>
    public double BarSeconds { get; set; }
    /// <summary>Thanh dài bằng thời lượng khúc của Effects[PulseEffectIndex] (NMD VaE(SN6)), không phải số nhịp × F9.</summary>
    public bool BarFromPulses { get; set; }
    /// <summary>Gồng tích Nộ Khí (TLVT Thất Bảo gyvv): mỗi nhịp này (s, chia 1 + tốc xuất chiêu) +1 ô; đầy ô thì dừng gồng.</summary>
    public double NoKhiTickSeconds { get; set; }
    /// <summary>Chu kỳ tối thiểu của nhịp Nộ Khí (map gốc .1875).</summary>
    public double NoKhiTickMinSeconds { get; set; }

    /// <summary>Thời gian trạng thái biến thân sau khi thi triển (s); 0 = không có. Vô Cực Phong Lôi: 10 s.</summary>
    public double FormSeconds { get; set; }
    /// <summary>Độ cao bay khi biến thân (m), từ SetUnitFlyHeight của map gốc.</summary>
    public double FlyHeight { get; set; }
    /// <summary>Clip đứng/chạy khi biến thân (AddUnitAnimationProperties "Alternate").</summary>
    public string FormAnim { get; set; } = "";
    /// <summary>Tốc chạy cộng thêm khi biến thân (đơn vị WC3).</summary>
    public double FormMoveSpeed { get; set; }
    /// <summary>Khoá mọi kỹ năng khác trong lúc biến thân.</summary>
    public bool FormLocksSkills { get; set; }
    /// <summary>Miễn dịch sát thương cộng thêm khi biến thân (1 = 100%, trần chung 99,9%).</summary>
    public double FormDamageImmunity { get; set; }
    /// <summary>Thời gian gồng (và cổng) chia cho (1 + tốc độ xuất chiêu) của người thi triển, như map gốc si40 = t/(1+Bu).</summary>
    public bool HasteScaled { get; set; }
    /// <summary>Tốc độ diễn hoạt × (1 + tốc xuất chiêu × AnimHasteFactor); map gốc SetUnitTimeScale(1.5*(1+Bu/2)) → 0.5.</summary>
    public double AnimHasteFactor { get; set; }
    /// <summary>Tốc độ diễn hoạt tính cả tốc độ đặt bẫy (DMAK: SetUnitTimeScale(.5*(1+(os+Bu)/2))).</summary>
    public bool AnimHasteTrapSpeed { get; set; }
    /// <summary>Khi tốc xuất chiêu ≥ 2: diễn hoạt × thêm (1 + tốc xuất chiêu × AnimHasteHighFactor) (Bạo Lôi Phù: 1/8).</summary>
    public double AnimHasteHighFactor { get; set; }

    /// <summary>Tốc độ diễn hoạt thực tế theo tốc độ xuất chiêu của người thi triển.</summary>
    public double AnimSpeedFor(double haste)
    {
        double s = AnimSpeed * (1.0 + Math.Max(0.0, haste) * AnimHasteFactor);
        if (AnimHasteHighFactor > 0 && haste >= 2.0) s *= 1.0 + haste * AnimHasteHighFactor;
        return s;
    }

    public double EffectiveGate => Gated ? (GateSeconds > 0 ? GateSeconds : ChannelSeconds) : 0;
    public double HoldSeconds => Math.Max(ChannelSeconds, EffectiveGate);

    /// <summary>Chuỗi AnimState gửi cho client để phát đúng clip: "Clip:&lt;tên&gt;*&lt;tốc độ&gt;".</summary>
    public static string ClipState(string clip, double speed) =>
        FormattableString.Invariant($"Clip:{clip}*{speed:0.###}");

    /// <summary>Như <see cref="ClipState"/> nhưng client phát lại clip mỗi khi hết (dấu "+" sau tên), tới khi host đổi trạng thái.</summary>
    public static string RepeatClipState(string clip, double speed) => ClipState(clip + "+", speed);
}
