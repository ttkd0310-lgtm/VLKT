using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

public enum SkillEffectKind { Damage, Heal, ApplyBuff, Projectile, AoE, Dash, Summon, Aura, Trap, ClearTraps, RaiseCorpse, SummonPet, SealCorpse }

/// <summary>Dạng vùng trúng của một effect.</summary>
public enum SkillShape { TargetCircle, SelfCircle, Cone, Line, Single }

public enum TargetTeam { Enemy, Ally, Self }

/// <summary>Nguồn gốc của một con số trong dữ liệu kỹ năng.</summary>
public enum SkillSourceKind { Jass, ObjectData, Description, Placeholder }

public sealed class AudioSpec
{
    /// <summary>Âm thanh khi thi triển kỹ năng (tương đối với data/raw/audio/, vd "skills/khuxaconsound.mp3").</summary>
    public string CastSound { get; set; } = "";
    /// <summary>Âm thanh pha 2 / trúng đích (vd "skills/vanloi2.mp3" cho kỹ năng có 2 pha như trong JASS gốc).</summary>
    public string ImpactSound { get; set; } = "";
    /// <summary>Đúng với 14 kỹ năng cầm khúc / vận công 2D trong JASS (CreateSound 2D, dừng khi ngắt chiêu).</summary>
    public bool IsChannel2D { get; set; }
    /// <summary>Hệ số âm lượng (1.0 = 127/127 như uX=$7F trong JASS gốc).</summary>
    public double Volume { get; set; } = 1.0;
}

public sealed class VfxAttachModel
{
    public string Model { get; set; } = "";
    public string Attach { get; set; } = "origin";
}

public sealed class VfxSpec
{
    public string Archetype { get; set; } = "";
    public string Element { get; set; } = "";
    /// <summary>Ngoại lệ màu theo tên chiêu (hex RRGGBB): thay tông nền / màu nhấn sáng của ngũ hành (vd. lửa xanh bích). Rỗng = theo <see cref="Element"/>.</summary>
    public string PaletteBase { get; set; } = "";
    public string PaletteHighlight { get; set; } = "";
    /// <summary>Hình dùng đủ năm màu ngũ hành (chiêu mang nghĩa ngũ hành), xem <see cref="BuffColorRule.FiveElementRing"/>.</summary>
    public bool FiveElements { get; set; }
    public string CastModel { get; set; } = "";
    public string MissileModel { get; set; } = "";
    public string ImpactModel { get; set; } = "";
    public string BuffModel { get; set; } = "";
    /// <summary>
    /// Hình trên kẻ địch trong hào quang âm (Buff.EnemyAuraBuff): AOae TargetArt + buff art (TYLN14 Rg4G: TYLN_buff4 overhead, B043 TYLN_buff5).
    /// Có danh sách này mà BuffModel trống thì người thi triển không mang hình (hào quang chỉ nhắm địch).
    /// </summary>
    public List<VfxAttachModel> EnemyAuraModels { get; set; } = new();
    /// <summary>Model đặt tại bẫy suốt thời gian bẫy tồn tại (AddSpecialEffect ở hàm tạo bẫy của map gốc).</summary>
    public string TrapModel { get; set; } = "";
    public string Attach { get; set; } = "origin"; // origin | chest | weapon | ground | overhead | hand
    public string Tint { get; set; } = "";
    public double Scale { get; set; } = 1.0;
    /// <summary>Thời gian gồng đứng trước khi chiêu phát (người thi triển giữ tư thế, model gắn ngực).</summary>
    public VfxChannel? Channel { get; set; }
    /// <summary>Chuỗi hiệu ứng theo đúng trình tự của map gốc; có thì thay cho cách dựng theo kiểu chiêu.</summary>
    public List<VfxStep> Steps { get; set; } = new();
}

/// <summary>Gồng đứng: giữ hoạt hoạ Spell và model gắn người thi triển trong <see cref="Seconds"/>, xong thì phát chiêu.</summary>
public sealed class VfxChannel
{
    public double Seconds { get; set; }
    public string Model { get; set; } = "";
    public string Attach { get; set; } = "chest";
    public string EndAnim { get; set; } = "";
}

/// <summary>
/// Một bước hiệu ứng. Kind: attach (gắn vào người thi triển, giữ Hold giây; Hold 0 = chỉ chạy pha Death), point (đặt tại điểm Anchor),
/// ring (Count điểm quanh Anchor bán kính Radius, góc StartDeg + StepDeg*k), scatter (điểm ngẫu nhiên trong Radius quanh Anchor),
/// sweep (model lao theo từng góc trong Angles với Speed m/s, đi Distance m; rẽ nhánh Branch khi dừng), hit (tại vị trí từng kẻ bị trúng).
/// Thời điểm = (hết gồng) + At, lặp Repeat lần cách nhau Every giây.
/// </summary>
public sealed class VfxStep
{
    public bool OnChannelPulse { get; set; }
    /// <summary>
    /// Hiện ngay khi bắt đầu gồng và huỷ lúc gồng xong / bị ngắt (map gốc AddSpecialEffect(Target) ở hàm bắt đầu kênh, DestroyEffect ở cuối kênh).
    /// Chỉ dùng cho attach (gắn người thi triển tại Anchor) và point (đặt tại Anchor). Hold &gt; 0 = huỷ sớm sau Hold giây.
    /// </summary>
    public bool DuringChannel { get; set; }
    public string Kind { get; set; } = "point";
    public string Model { get; set; } = "";
    public string Anchor { get; set; } = "target";   // chest | origin | overhead | target | caster
    public double At { get; set; }
    public double Hold { get; set; }
    /// <summary>ring: giữ thêm HoldPerLevel × cấp kỹ năng giây (vd. trụ Thiên La Địa Võng tồn tại 4 + cấp giây).</summary>
    public double HoldPerLevel { get; set; }
    /// <summary>Explicit DestroyEffect time from spawn, including the Birth sequence.</summary>
    public double? DestroyAfter { get; set; }
    public bool RepeatFromCast { get; set; }
    public int Repeat { get; set; } = 1;
    public double Every { get; set; }
    public int Count { get; set; } = 1;
    public double Radius { get; set; }
    public double StartDeg { get; set; }
    public double StepDeg { get; set; }
    public double RotationStepDeg { get; set; }
    public bool Centre { get; set; }
    public string CentreModel { get; set; } = "";
    public List<double> Angles { get; set; } = new();
    public bool AnglesRelative { get; set; }
    public double Speed { get; set; }
    public double Distance { get; set; }
    public double StopRadius { get; set; }
    public double Scale { get; set; } = 1.0;
    public string EndModel { get; set; } = "";
    /// <summary>sweep: các model đặt thêm tại điểm dừng cùng EndModel (map gốc zmo: TLTG_effect2 + effect1 + BuddhistRoar).</summary>
    public List<string> EndModels { get; set; } = new();
    public List<double> BranchAngles { get; set; } = new();
    public double BranchScale { get; set; } = 1.0;
    public double? BranchHeightOffset { get; set; }
    /// <summary>Tốc độ chạy hoạt hoạ của model khi lao (map gốc đặt 5 cho Bạo Lôi Phù).</summary>
    public double TimeScale { get; set; } = 1.0;
    public string From { get; set; } = "target";     // sweep xuất phát: target | caster
    /// <summary>sweep: nhân bản mỗi đạn ở các khoảng lệch vuông góc này (mét) so với hướng bay.</summary>
    public List<double> Offsets { get; set; } = new();
    /// <summary>point: xoay model theo hướng thi triển (map gốc BlzSetSpecialEffectYaw của model cảnh báo đường thẳng).</summary>
    public bool Face { get; set; }
    public double YawOffsetDeg { get; set; }
    /// <summary>point: lệch hướng đặt so với hướng thi triển (độ); WorldYScale nhân thành phần y WC3 của độ lệch
    /// (z_O: tượng tại boss + (200cos, 150sin) → ForwardOffset 200wc3, WorldYScale .75).</summary>
    public double DirOffsetDeg { get; set; }
    public double WorldYScale { get; set; } = 1.0;
    public bool Square { get; set; }
    public double ForwardOffset { get; set; }
    /// <summary>point: lần lặp thứ k đặt xa thêm k × StepForward mét theo hướng thi triển (hiệu ứng tạo-rồi-hủy mỗi nhịp quét).</summary>
    public double StepForward { get; set; }
    public double HeightOffset { get; set; }
    public double FallSeconds { get; set; }
    public int WaveStride { get; set; } = 1;
    public bool MatchesWave(int effectIndex, int wave) => Kind is "pulse" or "wave" &&
        EffectIndex == effectIndex && WaveStride > 0 && wave % WaveStride == 0;
    public int EffectIndex { get; set; }
}

public sealed class TrapDef
{
    public double Lifetime { get; set; } = 30;
    public double TriggerRadius { get; set; } = 2.0;
    /// <summary>&gt; 0: số bẫy cùng loại tối đa của một người (map gốc DHV: "Chỉ được đặt tối đa N Cạm Bẫy!"), đủ thì không thi triển được.</summary>
    public int MaxActive { get; set; }
    /// <summary>&gt; 0: bẫy đặt tại vị trí người thi triển lúc bắt đầu + chừng này mét theo hướng thi triển (map gốc +50wc3), thay vì điểm chọn.</summary>
    public double ForwardOffset { get; set; }
}

public sealed class SummonDef
{
    public string UnitId { get; set; } = "";
    public int Count { get; set; } = 1;
    public double Lifetime { get; set; } = 30;
}

/// <summary>Hiệu ứng kích hoạt theo xác suất (vd "Tinh Không Tịch Lịch: 8% phát động").</summary>
public sealed class ProcDef
{
    public string Name { get; set; } = "";
    /// <summary>JASS V5y: khi phát động, hiện tên chiêu (chữ vàng nổi 1 giây) tại người thi triển. false khi map gốc im lặng.</summary>
    public bool ShowText { get; set; } = true;
    public double ChanceBase { get; set; }
    public double ChancePerLevel { get; set; }
    public double ChanceCap { get; set; } = 100;
    /// <summary>Bỏ trần 80% của tỉ lệ phát động (vd. TLVT Đại Tu Di Chưởng khi có yếu quyết Cao Cấp: không kẹp ysdc).</summary>
    public bool NoCap { get; set; }
    public double DamageMultiplier { get; set; } = 1.0;
    public double BonusHealPctMaxHp { get; set; }
    public double StunSeconds { get; set; }
    public int ExtraWaves { get; set; }
    /// <summary>Đợt đạn phóng (ProcPerWave + LaunchFacingJitterDeg) phát động thì thay bằng các đạn lệch các góc này so với hướng nhân vật (Tùy Ý Khúc ±10/30/50).</summary>
    public List<double> FanAnglesDeg { get; set; } = new();
    public double ExtraDuration { get; set; }
    /// <summary>Phụ hiệu của buff: chỉ số OwnStat của buff được cộng thêm OwnStatPct × chỉ số đó hiện có của người thi triển.</summary>
    public StatKey? OwnStat { get; set; }
    public double OwnStatPct { get; set; }
    /// <summary>Phụ hiệu của buff: cộng thêm giá trị cố định vào chỉ số FlatStat (vd. Viêm Minh Gia Thân +30 Ngoại Phòng).</summary>
    public StatKey? FlatStat { get; set; }
    public double FlatStatValue { get; set; }
    /// <summary>Phụ hiệu hồi thêm ô Nộ Khí (vd. Liệt Diệm Thôn Nhật +1, Khoa Phụ Trục Nhật +1, Liệt Hỏa Ngưng Bích +3).</summary>
    public int NoKhiGain { get; set; }
    /// <summary>Phụ hiệu nâng xác suất đẩy lùi lên 100% (vd. Chước Diệm Huyền Mang).</summary>
    public bool KnockbackGuaranteed { get; set; }
    /// <summary>Phụ hiệu trừ nội lực mục tiêu là người chơi: tỉ lệ (0..1) của nội lực tối đa, trừ cả khi né
    /// (map gốc: IsUnitType(lu, UNIT_TYPE_HERO), SetUnitState đứng ngoài VrK).</summary>
    public double PlayerManaLossOfMaxPct { get; set; }
    /// <summary>Phụ hiệu gắn thêm buff này lên mọi mục tiêu trúng đòn của lần thi triển.</summary>
    public BuffDefinition? TargetBuff { get; set; }
    /// <summary>
    /// TargetBuff là độc theo nhịp: sát thương mỗi nhịp = TargetDotNoiCongScale × Nội công (tiềm năng) + Độc sát của người thi triển
    /// (vd. NDTH Âm Phong Bát Diện: 50×GetHeroInt + Ot).
    /// </summary>
    public double TargetDotNoiCongScale { get; set; }
    /// <summary>Sát thương độc ở trên nhân hệ số tag của kỹ năng (vd. NDCS zFZ: DjM × zVS).</summary>
    public bool TargetDotUsesTagMult { get; set; }
    /// <summary>TargetBuff chỉ gắn lên mục tiêu đầu tiên trúng đòn của lần phát động (vd. NDCS vasq3: Djv tắt sau lần zFY đầu).</summary>
    public bool TargetBuffFirstVictimOnly { get; set; }
    /// <summary>TargetBuff.CastHpLoss = hệ số × tổng 4 tiềm năng của người thi triển lúc ra chiêu (zdH SWj = 80 × (Str+Agi+Int+BH)).</summary>
    public double TargetCastHpLossPotentialScale { get; set; }
    /// <summary>Phụ hiệu gắn thêm buff tự thân lên người thi triển (vd. VDK Kiếm Ảnh Phi Sương).</summary>
    public BuffDefinition? SelfBuff { get; set; }
    /// <summary>Khi phụ hiệu nổ: gắn buff này lên mọi kẻ địch trong AreaBuffRadius (m) quanh người thi triển (CBQ Túy Điệp Cuồng Vũ zOU choáng 3s).</summary>
    public BuffDefinition? AreaBuff { get; set; }
    public double AreaBuffRadius { get; set; }
    /// <summary>Phụ hiệu buff tự thân cộng thêm hồi nội lực % theo nhịp (vd. TLTT Vô Niệm Vô Trần: 0.05).</summary>
    public double TickMpPctMaxMp { get; set; }
    /// <summary>Xác suất tính theo cấp của kỹ năng khác (vd. TLVT Phi Long Đằng Vân dùng cấp ô 3), rỗng = cấp của kỹ năng đang phát.</summary>
    public string ChanceLevelSkillId { get; set; } = "";
    public double Chance(int level) => Math.Min(ChanceCap, ChanceBase + ChancePerLevel * level);

    /// <summary>
    /// Phụ hiệu nhân sát thương theo chỉ số (vd. Thiên Hạ Vô Cẩu, zc1): ×(1 + floor(DamageStat / DamageStatStep) × 0.01),
    /// trần DamageStatMultCap (0 = không trần), rồi nhân DamageMultiplier.
    /// </summary>
    public StatKey? DamageStat { get; set; }
    public double DamageStatStep { get; set; }
    public double DamageStatMultCap { get; set; }

    public double DamageMultFor(CombatEntity caster)
    {
        if (DamageStat is not { } key || DamageStatStep <= 0) return DamageMultiplier;
        double m = 1.0 + Math.Floor(caster.GetEffectiveStats().SourceValue(key) / DamageStatStep) * 0.01;
        if (DamageStatMultCap > 0) m = Math.Min(m, DamageStatMultCap);
        return DamageMultiplier * m;
    }
}

/// <summary>Chỉ số cộng thêm của kỹ năng bị động: Value = Base + PerLevel*cấp.</summary>
public sealed class PassiveModDef
{
    public StatKey Stat { get; set; }
    public double Base { get; set; }
    public double PerLevel { get; set; }
    public double At(int level) => Base + PerLevel * level;

    /// <summary>
    /// Phần cộng theo chỉ số (map gốc: znK "mỗi 12 Gân cốt +1 Ngoại phòng", zde "+Thân pháp Né tránh"):
    /// floor(PerStat / (StepBase + StepPerLevel×L)) × PerStep, tối đa CapBase + CapPerLevel×L (0 = không trần), cộng vào At(L).
    /// </summary>
    public StatKey? PerStat { get; set; }
    public double StepBase { get; set; }
    public double StepPerLevel { get; set; }
    public double PerStep { get; set; } = 1;
    public double CapBase { get; set; }
    public double CapPerLevel { get; set; }
    /// <summary>Trần cộng thêm × Xg (SectGearSpecial) của người được tính (zqd B00J: 9+3L+12×Xg).</summary>
    public double CapPerSectGear { get; set; }
    /// <summary>Giá trị = floor(At(L) × chỉ số Stat hiện có), vd. zBa "+floor((.1+.01L) × công kích gốc)" Ngoại công.</summary>
    public bool PctOfStat { get; set; }
    /// <summary>PctOfStat theo chỉ số khác Stat (zPy4 W9: Gân cốt + R2I(qd% × Sức mạnh)).</summary>
    public StatKey? PctOfStatKey { get; set; }

    public double ValueFor(int level, CombatStats? stats)
    {
        if (PctOfStat) return stats == null ? 0 : Math.Floor(At(level) * stats.SourceValue(PctOfStatKey ?? Stat));
        double v = At(level);
        if (PerStat is not { } key || stats == null) return v;
        double step = StepBase + StepPerLevel * level;
        if (step <= 0) return v;
        double extra = Math.Floor(stats.SourceValue(key) / step) * PerStep;
        double cap = CapBase + CapPerLevel * level + CapPerSectGear * stats.SectGearSpecial;
        if (cap > 0) extra = Math.Min(extra, cap);
        return v + extra;
    }
}

/// <summary>Bị động tăng sát thương kỹ năng mang tag (vd Lôi Tế -> "loi").</summary>
public sealed class TagDamageBonusDef
{
    public string Tag { get; set; } = "";
    public double Base { get; set; }
    public double PerLevel { get; set; }
    public double At(int level) => Base + PerLevel * level;

    /// <summary>
    /// Thưởng theo chỉ số (map gốc: zVD, zVS, zxZ, zc1): mỗi (StepBase + StepPerLevel×L) điểm của PerStat
    /// cộng PctPerStep, tối đa CapBase + CapPerLevel×L (cả hai bằng 0 = không trần). Khi PerStat có giá trị,
    /// Base/PerLevel cộng thêm như bình thường (thường để 0).
    /// </summary>
    public StatKey? PerStat { get; set; }
    public double StepBase { get; set; }
    public double StepPerLevel { get; set; }
    public double PctPerStep { get; set; } = 0.01;
    public double CapBase { get; set; }
    public double CapPerLevel { get; set; }
    /// <summary>Trần cộng thêm × Xg (SectGearSpecial) của người được tính (zqd B00J +12×Xg, zxZ +.05×Xg).</summary>
    public double CapPerSectGear { get; set; }
    /// <summary>Thưởng = tỉ lệ sinh lực đã mất (1 − máu/máu tối đa), trần CapBase + CapPerLevel×L (map gốc zV6, Túy Điệp).</summary>
    public bool PerMissingHp { get; set; }
    /// <summary>PerMissingHp: cộng thêm giá trị này khi sinh lực còn ≤ 50% (zV6: CBQ yếu quyết Túy Điệp W9 +qd%).</summary>
    public double LowHpBonus { get; set; }

    public double ValueFor(int level, CombatStats? stats, double hpFraction)
    {
        if (!PerMissingHp) return ValueFor(level, stats);
        double missing = Math.Clamp(1 - hpFraction, 0, 1);
        double cap = CapBase + CapPerLevel * level + CapPerSectGear * (stats?.SectGearSpecial ?? 0);
        double low = LowHpBonus != 0 && hpFraction <= 0.5 ? LowHpBonus : 0;
        return At(level) + (cap > 0 ? Math.Min(missing, cap) : missing) + low;
    }

    public double ValueFor(int level, CombatStats? stats)
    {
        double v = At(level);
        if (PerStat is not { } key || stats == null) return v;
        double step = StepBase + StepPerLevel * level;
        if (step <= 0) return v;
        double bonus = Math.Floor(stats.SourceValue(key) / step) * PctPerStep;
        double cap = CapBase + CapPerLevel * level + CapPerSectGear * stats.SectGearSpecial;
        if (cap > 0) bonus = Math.Min(bonus, cap);
        return v + bonus;
    }
}

/// <summary>Buff tự thân phản ứng theo sự kiện; không làm mới khi buff còn hiệu lực (map gốc kiểm GetUnitAbilityLevel trước).</summary>
public sealed class ReactiveBuffDef
{
    /// <summary>false: chỉ chạy khi yếu quyết bật (MatTichModDef Op enable trên "ReactiveBuff.Enabled").</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Khóa hồi riêng trong SkillCooldowns (mặc định là Id kỹ năng): dùng khi kỹ năng chủ động mang ReactiveBuff của yếu quyết.</summary>
    public string CooldownKey { get; set; } = "";
    public bool OnAttacked { get; set; }
    /// <summary>Bật khi anh hùng nhận sát thương (bộ xử lý sát thương của map gốc), trước khi trừ máu.</summary>
    public bool OnDamaged { get; set; }
    public List<string> OnCastSkillIds { get; set; } = new();
    /// <summary>Chỉ bật khi sinh lực hiện tại ≤ HpPctAtMost% sinh lực tối đa (0 = không điều kiện).</summary>
    public double HpPctAtMost { get; set; }
    /// <summary>&gt; 0: chỉ bật khi yếu quyết ô này đang khảm (W9), xác suất GetRandomReal(0,100) ≤ qd (TLTT kLq1).</summary>
    public int YeuQuyetSlot { get; set; }
    /// <summary>Chỉ bật khi đang mang buff này (vd. A020 hào quang Kim Cang Bất Hoại).</summary>
    public string RequireBuffId { get; set; } = "";
    /// <summary>Cộng floor(Pct × chỉ số hiện có của chính mình) vào buff (znC: z8A(R2I(.3 × E2)) 10s).</summary>
    public List<VictimStatPctDef> OwnStatPctMods { get; set; } = new();
    /// <summary>Thời gian chờ sau khi bật: CooldownBase + CooldownPerLevel × cấp (giây), ghi vào SkillCooldowns của kỹ năng.</summary>
    public double CooldownBase { get; set; }
    public double CooldownPerLevel { get; set; }
    /// <summary>Thời lượng buff theo cấp: DurationBase + DurationPerLevel × cấp (giây); cả hai bằng 0 thì giữ Buff.Duration.</summary>
    public double DurationBase { get; set; }
    public double DurationPerLevel { get; set; }
    public BuffDefinition Buff { get; set; } = new();
    /// <summary>Chỉ số theo cấp kỹ năng chứa ReactiveBuff.</summary>
    public List<PassiveModDef> BuffMods { get; set; } = new();
    /// <summary>Hồi ngay tỉ lệ sinh lực tối đa khi bật (vd. Trận Liệu Thuật uO mCln: qo% sinh lực tối đa).</summary>
    public double HealPctMaxHp { get; set; }
}

/// <summary>
/// Phụ hiệu đánh thường của kỹ năng bị động: khi anh hùng vung đòn (OnHit = false, EVENT_PLAYER_UNIT_ATTACKED)
/// hoặc khi đòn đánh thường trúng (OnHit = true), lăn GetRandomReal(0,100) ≤ ChanceBase + ChancePerLevel × cấp
/// rồi phát Effects của kỹ năng ở cấp đã học vào mục tiêu.
/// </summary>
public sealed class BasicAttackProcDef
{
    public bool OnHit { get; set; }
    /// <summary>Bật khi chính anh hùng bị đánh thường (EVENT_PLAYER_UNIT_ATTACKED với anh hùng là GetTriggerUnit); Effects phát vào kẻ đánh.</summary>
    public bool WhenAttacked { get; set; }
    public double ChanceBase { get; set; }
    public double ChancePerLevel { get; set; }
    public double ChanceCap { get; set; } = 100;
    public double Chance(int level) => Math.Min(ChanceCap, ChanceBase + ChancePerLevel * level);
    /// <summary>Chỉ bật khi đang có buff này (vd. Long Trảo Thủ: ability D4n gắn trong thời gian buff).</summary>
    public string RequireBuffId { get; set; } = "";
    /// <summary>Chỉ phát các hiệu ứng có chỉ số trong danh sách (rỗng = mọi hiệu ứng).</summary>
    public List<int> EffectIndices { get; set; } = new();
    /// <summary>&gt; 0: chỉ bật khi yếu quyết Cao Cấp (uO) của ô này đang khảm (vd. Hàm Sa Xạ Ảnh nvyn).</summary>
    public int RequireUoSlot { get; set; }
}

/// <summary>Khi bị đánh thường: GetRandomReal(0,100) ≤ ChanceBase + ChancePerLevel × cấp thì cộng Gain Nộ Khí (không vượt tối đa).</summary>
public sealed class AttackedNoKhiDef
{
    public double ChanceBase { get; set; }
    public double ChancePerLevel { get; set; }
    public int Gain { get; set; } = 1;
    /// <summary>Chỉ hồi khi đang có ít nhất 1 ô (map gốc Sne[lk] > 0).</summary>
    public bool RequireNonZero { get; set; }
}

/// <summary>Cứ mỗi IntervalBase + IntervalPerLevel × cấp giây, hồi HealPctMaxHp × sinh lực tối đa (khi còn sống).</summary>
public sealed class PeriodicSelfHealDef
{
    public double IntervalBase { get; set; }
    public double IntervalPerLevel { get; set; }
    public double HealPctMaxHp { get; set; }
    /// <summary>Khi Linh Điêu của người thi triển mang ngũ hành này thì hồi LinhDieuHealPctMaxHp thay cho HealPctMaxHp (uQwhi: Thủy 5%).</summary>
    public ElementType? LinhDieuElement { get; set; }
    public double LinhDieuHealPctMaxHp { get; set; }
    /// <summary>Mỗi lần hồi cũng hồi tỉ lệ nội lực tối đa này (TYLN uQwhi uO: z80(qo12%)).</summary>
    public double MpPctMaxMp { get; set; }
    public double IntervalAt(int level) => IntervalBase + IntervalPerLevel * level;
}

/// <summary>
/// Điệu múa: các nhịp là các đợt (Waves) của Effects[PulseEffectIndex]. Mỗi nhịp trừ ManaPerPulse nội lực nếu đủ
/// (không đủ thì map gốc chỉ ra lệnh "stop", điệu múa vẫn tiếp tục), hồi PulseHealPctMaxHp; khi kết thúc
/// (hết nhịp hoặc bị ngắt) hồi EndHealPctMaxHp. Bị choáng / phong bế hoặc thi triển kỹ năng EndsDance thì ngưng.
/// </summary>
public sealed class DanceDef
{
    public double ManaPerPulse { get; set; }
    public double PulseHealPctMaxHp { get; set; }
    public double EndHealPctMaxHp { get; set; }
    public int PulseEffectIndex { get; set; }
}

/// <summary>Tác dụng lên đồng minh mỗi đợt của một vùng (trận pháp), tâm là tâm đợt.</summary>
public sealed class AllyPulseDef
{
    public bool Enabled { get; set; } = true;
    public double Radius { get; set; }
    public bool HeroesOnly { get; set; } = true;
    public int EveryNthWave { get; set; } = 1;
    /// <summary>Buff gắn lại (làm mới) mỗi đợt; NoRefresh: bỏ qua người đang có buff này (JASS "if not has marker").</summary>
    public BuffDefinition? Buff { get; set; }
    public bool NoRefresh { get; set; }
    public double HealPctMaxHp { get; set; }
    public double CleanseChancePct { get; set; }
    public ControlStatus CleanseControls { get; set; } = ControlStatus.None;
}

public sealed class DanceHitHealDef
{
    public double ChanceBase { get; set; }
    public double ChancePerLevel { get; set; }
    public double HealPctMaxHp { get; set; }
}

/// <summary>Hào quang gắn Buff lên đồng minh trong Radius mét quanh người đã học kỹ năng (kể cả bản thân).</summary>
public sealed class SkillAuraDef
{
    public double Radius { get; set; }
    /// <summary>Chỉ áp lên anh hùng (người chơi), như các buff chỉ có tác dụng với UNIT_TYPE_HERO.</summary>
    public bool HeroesOnly { get; set; } = true;
    public BuffDefinition Buff { get; set; } = new();
}

/// <summary>Thưởng tầng Mật Tịch Cao Cấp (map gốc qL == 2, rl[lk] = 1..10) của kỹ năng ô 14.</summary>
public sealed class CaoCapBonusDef
{
    /// <summary>Hệ số nhân sát thương và độc theo rl: DamageMultBase + DamageMultPerRl × rl (vd. DGC/NMK: 1.1 + 0.03×rl).</summary>
    public double DamageMultBase { get; set; }
    public double DamageMultPerRl { get; set; }
    /// <summary>Tăng dồn sát thương mỗi đợt (vd. VDK: +15% mỗi đợt, 1.15^wave).</summary>
    public double WaveEscalationPct { get; set; }
    /// <summary>Miễn khống chế (fT +100) cho bản thân trong bấy nhiêu giây khi thi triển (vd. VDK: 2s).</summary>
    public double SelfControlImmuneSeconds { get; set; }
    /// <summary>Hồi % sinh lực tối đa mỗi lần đánh trúng (vd. CBQ: 0.06 + 0.01×rl).</summary>
    public double HitHealPctMaxHpBase { get; set; }
    public double HitHealPctMaxHpPerRl { get; set; }
    /// <summary>Kéo dài thời gian hiệu lực buff/debuff thêm mỗi tầng rl (vd. TYLN: +1s/rl).</summary>
    public double ExtraDurationPerRl { get; set; }
    /// <summary>Chỉ số cộng thêm cho bản thân theo rl (vd. CLTS wg 8×rl, TLTT 4 tiềm năng 30+30×rl, TLTG Gân cốt 50×rl, MGTC ES 40×rl + DPZ 20).</summary>
    public List<PassiveModDef> SelfBuffMods { get; set; } = new();
    /// <summary>Thời gian buff tự thân riêng khi effect không phải ApplyBuff (vd. TLTG 8s, DMAK 4+L s).</summary>
    public double SelfBuffDuration { get; set; }
    /// <summary>Chỉ số tự thân cộng theo % chỉ số hiện có × rl (vd. MGTB NoiKich 2%×rl).</summary>
    public List<PassiveModDef> SelfOwnStatMods { get; set; } = new();
    /// <summary>Cộng Nội công bằng min(Thân pháp, capBase + capPerRl×rl) (NDCS Linh Cổ).</summary>
    public double ThanPhapToNoiCongCapBase { get; set; }
    public double ThanPhapToNoiCongCapPerRl { get; set; }
    /// <summary>Debuff gắn thêm lên mục tiêu trúng đòn theo rl (vd. NMD TakeExtraNoiPct 0.08+0.02×rl 5s; TYVT NeTranhPct/ChinhXacPct -0.04×rl 10s).</summary>
    public List<PassiveModDef> TargetDebuffMods { get; set; } = new();
    public double TargetDebuffDuration { get; set; }
    /// <summary>Đánh ngã (zLD) mục tiêu trúng đòn theo rl (vd. CBB: tỉ lệ 20+5×rl %, 3s).</summary>
    public double TargetKnockdownChanceBase { get; set; }
    public double TargetKnockdownChancePerRl { get; set; }
    public double TargetKnockdownSeconds { get; set; }
}

public sealed partial class SkillEffectDef
{
    /// <summary>false: hiệu ứng chỉ chạy khi một yếu quyết bật nó (MatTichModDef Op enable).</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Đòn chắc chắn bạo kích (map gốc ac → Dh0, vd. TLVT Đại Tu Di Chưởng yếu quyết).</summary>
    public bool ForceCrit { get; set; }
    /// <summary>Mỗi nạn nhân lăn (0–100) &lt; tỉ lệ này thì chắc chắn bạo kích (Vô Thượng Kiếm Quyết W9: ac theo qd).</summary>
    public double ForceCritChancePct { get; set; }
    /// <summary>Bạo kích cộng thêm (0–100) vào tỉ lệ bạo của đòn (map gốc vw05 → Dhp: GetRandomReal(0,100) &lt; Dsu + Dhp).</summary>
    public double CritChanceBonusPct { get; set; }
    /// <summary>Mỗi nạn nhân ×(1 + giá trị × (1 − máu hiện tại / máu tối đa)) (MGTC zEr W9: .5).</summary>
    public double MissingHpBonusMult { get; set; }
    /// <summary>Người thi triển hồi tỉ lệ này của sát thương thực gây ra (map gốc yNpl → Dhf, z89(DhM, Dhf × Dh9)).</summary>
    public double LifeStealPct { get; set; }
    /// <summary>Các đợt sau đợt đầu (Wave ≥ 1) nhân LaterWavesMult × (1 + WaveGrowthPct)^Wave (Võ Đang Kiếm Pháp: uO sau nhát đầu, W9 dồn mỗi nhát).</summary>
    public double LaterWavesMult { get; set; } = 1;
    /// <summary>Nhân thẳng sát thương đòn đánh và DoT của hiệu ứng (đặt bởi yếu quyết / Gate: XF trang bị môn phái, Nx Kinh Mạch).</summary>
    public double PowerMult { get; set; } = 1;
    /// <summary>Sau đợt cuối lăn RepeatWaveChancePct (%) để thêm 1 đợt, mỗi lần thành công giảm RepeatWaveChanceDecay, tối đa RepeatWaveMax đợt (TYLN zF6 Nx30: 15×Nx, −10, 6).</summary>
    public double RepeatWaveChancePct { get; set; }
    public double RepeatWaveChanceDecay { get; set; }
    public int RepeatWaveMax { get; set; }
    public double WaveGrowthPct { get; set; }
    /// <summary>Đợt thứ k (k ≥ 1) nhân 1 + WaveLinearGrowthPct × k (TYLN hR1f5 uO: Q3 += qo% sau mỗi đợt).</summary>
    public double WaveLinearGrowthPct { get; set; }
    public List<AllyPulseDef> AllyPulses { get; set; } = new();
    /// <summary>Mỗi đạn / đợt chọn ngẫu nhiên một hệ trong danh sách (Vô Thượng Thái Cực zn1 GetRandomInt(1,5)).</summary>
    public List<ElementType> RandomElements { get; set; } = new();
    /// <summary>Khi gồng bị ngắt (CancelStrikesOnInterrupt): hiệu ứng này phát ngay tại chỗ (vd. Như Lai Thần Chưởng yếu quyết Cao Cấp).</summary>
    public bool FireOnInterrupt { get; set; }
    public SkillEffectKind Kind { get; set; }
    public DamageKind DamageKind { get; set; } = DamageKind.Physical;
    public SkillShape Shape { get; set; } = SkillShape.TargetCircle;
    public TargetTeam TargetTeam { get; set; } = TargetTeam.Enemy;
    public double FlatBase { get; set; }
    public double FlatPerLevel { get; set; }
    /// <summary>Hệ số theo chỉ số tấn công; cấp L: StatScale + StatScalePerLevel*L (1.0 = 100%).</summary>
    public double StatScale { get; set; } = 1.0;
    public double StatScalePerLevel { get; set; }
    public double Radius { get; set; } = 3.0;
    public double ConeAngleDeg { get; set; } = 120;
    public double LineWidth { get; set; } = 2.0;
    public double Length { get; set; } = 8.0;
    /// <summary>Số đòn (cùng thời điểm, mỗi đòn một lần tính sát thương).</summary>
    public int Hits { get; set; } = 1;
    public int Waves { get; set; } = 1;
    public int WavesPerLevel { get; set; }
    /// <summary>
    /// Số đợt theo thời gian duy trì (map gốc: cầm khúc Nga My, R2I(SN6 / F9)): khi &gt; 0, số đợt gốc =
    /// floor((DurationWavesSeconds + DurationBonusPerLevel × cấp kỹ năng DurationBonusSkillId) / WaveInterval), thay cho Waves.
    /// </summary>
    public double DurationWavesSeconds { get; set; }
    public string DurationBonusSkillId { get; set; } = "";
    public double DurationBonusPerLevel { get; set; }

    /// <summary>DurationWavesSeconds + DurationBonusPerLevel × cấp DurationBonusSkillId (NMD SN6).</summary>
    public double DurationSecondsFor(CombatEntity caster)
    {
        int bonusLv = DurationBonusSkillId.Length > 0 ? caster.SkillLevels.GetValueOrDefault(DurationBonusSkillId, 0) : 0;
        return DurationWavesSeconds + DurationBonusPerLevel * bonusLv;
    }

    public int BaseWavesFor(CombatEntity caster, int level)
    {
        if (WavesFromCasterBuff is { } wb && caster.Buffs.ActiveBuffs.FirstOrDefault(b => b.Def.Id == wb.BuffId) is { } held)
            return 1 + Math.Min(wb.Cap, wb.Base + held.Stacks / Math.Max(1, wb.StacksDiv));
        if (DurationWavesSeconds <= 0 || WaveInterval <= 0) return Waves + WavesPerLevel * level;
        return (int)Math.Floor(DurationSecondsFor(caster) / WaveInterval + 1e-9);
    }
    public double WaveInterval { get; set; }
    /// <summary>Vùng nổ tiến một bước trước mỗi nhịp, tính từ điểm xuất chiêu cố định.</summary>
    public double WaveLateralStep { get; set; }
    public double WaveAdvance { get; set; }
    public double WaveAngleDeg { get; set; }
    /// <summary>Nonzero: rotate successive wave centers in world space, from WaveAngleDeg.</summary>
    public double AbsoluteWaveStepDeg { get; set; }
    /// <summary>Mỗi đợt lấy lại vị trí hiện tại của người thi triển làm tâm (vùng quanh thân đi theo nhân vật).</summary>
    public bool FollowCaster { get; set; }
    public bool StopWhenTargetDies { get; set; }
    /// <summary>Số kẻ trúng tối đa mỗi đợt, chọn ngẫu nhiên trong vùng; 0 = không giới hạn.</summary>
    public int MaxTargets { get; set; }
    public bool FirstPlayerOnly { get; set; }
    /// <summary>Không mở lượt quét tiếp theo khi đã trúng đủ số mục tiêu này (jZuf8).</summary>
    public int MissileScanLimit { get; set; }
    /// <summary>Sát thương thuộc tính Quang: không chịu tương khắc ngũ hành, không bị hóa giải ngũ hành.</summary>
    public bool Quang { get; set; }
    /// <summary>Hệ số sát thương lên kẻ địch không phải Thủ Lĩnh (1 = không đổi).</summary>
    public double NonBossDamageMult { get; set; } = 1.0;
    /// <summary>Đạo phù dò đường: bay theo hướng thi triển tối đa ProbeRange, dừng ở kẻ địch đầu tiên cách đường bay
    /// ≤ ProbeRadius; từ điểm dừng phóng các nhánh Line theo BranchAnglesDeg (độ, lệch so với hướng bay).</summary>
    public List<double> BranchAnglesDeg { get; set; } = new();
    public bool AbsoluteBranchAngles { get; set; }
    public double ProbeRange { get; set; }
    public double ProbeRadius { get; set; }
    public double ProbeSpeed { get; set; }
    /// <summary>Đạo song song: mỗi nhánh nhân bản ở các khoảng lệch vuông góc này (mét, ±) so với đường bay.</summary>
    public List<double> LateralOffsets { get; set; } = new();
    /// <summary>Hệ số nhân trên công kích gốc của người thi triển (map gốc BlzGetUnitBaseDamage: ngoại công, hoặc nội kích
    /// với quái đánh nội), độc lập với loại phòng thủ DamageKind. Dùng cho kỹ năng boss.</summary>
    public bool ScaleOnBaseAttack { get; set; }
    /// <summary>Không nhân hệ số Cuồng Bạo dù ScaleOnBaseAttack (map gốc tUknf: đòn đánh của boss giữ OV = 1).</summary>
    public bool IgnoreRage { get; set; }
    /// <summary>Các buff gắn thêm lên mỗi mục tiêu trúng đòn, mỗi đợt một lần (map gốc gọi nhiều zz?(nguồn, đích, tỉ lệ %, giây)
    /// liền nhau; tỉ lệ ghi ở BuffDefinition.ControlRatePct để chịu kháng như mọi khống chế).</summary>
    public List<BuffDefinition> HitBuffs { get; set; } = new();
    /// <summary>Applied once per victim before resolving the damage roll, including dodges.</summary>
    public List<BuffDefinition> PreDamageDebuffs { get; set; } = new();
    /// <summary>Đạn chia đều 360° từ điểm đích (map gốc: A5×(360/n)+lệch, A5 = 1..n): n = Waves (+ExtraWaves của phụ hiệu),
    /// góc WC3 tuyệt đối, shape Line.</summary>
    public bool SpreadEven { get; set; }
    public double SpreadOffsetDeg { get; set; }
    /// <summary>Đạn bay dần (m/s): đường Line được quét từ gốc tới cuối theo thời gian, mỗi đạn trúng mỗi mục tiêu một lần.</summary>
    public double TravelSpeed { get; set; }
    /// <summary>JASS GroupEnumUnitsInRange tại đầu đạn sau mỗi bước flaj, kể cả ngoài hai đầu đoạn.</summary>
    public bool SampleMissileDisc { get; set; }
    public double LaunchFacingJitterDeg { get; set; }
    /// <summary>&gt;0: độ lệch ngẫu nhiên là bội số nguyên của bước này trong ±LaunchFacingJitterDeg (map gốc GetRandomInt(-3,3)×15).</summary>
    public double LaunchFacingJitterStepDeg { get; set; }
    /// <summary>Mỗi đợt chốt lại hướng hiện tại của caster rồi phóng các nhánh theo WaveAngleDeg.</summary>
    public bool LiveFacingVolley { get; set; }
    public bool LiveFacingAbsolute { get; set; }
    public double RandomBranchRotationMaxDeg { get; set; }
    public double VolleyRotationMaxDeg { get; set; }
    public List<double> VolleyRotationsDeg { get; set; } = new();
    public bool ReverseFlight { get; set; }
    public double MissileInterval { get; set; } = CombatWorld.MissileStep;
    public bool UsePreviousFacing { get; set; }
    public double TurnPerStepDeg { get; set; }
    /// <summary>Đạn bay dần xuất phát cách gốc chừng này mét theo hướng bay (map gốc: x + 50·cos(cS)); Length tính từ gốc, gồm cả đoạn này.</summary>
    public double MissileStartOffset { get; set; }
    /// <summary>Mục tiêu trúng đòn mất tỉ lệ này của nội lực hiện có (map gốc SetUnitState(mana, mana × (1 − x))).</summary>
    public double TargetManaLossPct { get; set; }
    /// <summary>Mục tiêu trúng đòn mất tỉ lệ này của sinh lực hiện có, không qua phòng thủ và không làm chết
    /// (map gốc SetUnitState(life, life × (1 − x))).</summary>
    public double TargetHpLossPct { get; set; }
    /// <summary>SetUnitState precedes VrK and is independent of the damage roll.</summary>
    public bool ApplyHpLossBeforeRoll { get; set; }
    /// <summary>zib: tính phần trăm trên sinh lực còn lại sau VrK.</summary>
    public double PostDamageHpLossPct { get; set; }
    /// <summary>Hệ ngũ hành cố định của đòn (map gốc VrK(…, fa/fv/fM/f4/ft) = Kim/Mộc/Thủy/Hỏa/Thổ theo z8E);
    /// null = hệ của người thi triển (z8c).</summary>
    public ElementType? Element { get; set; }
    /// <summary>Đạo hội tụ: mỗi đợt (Waves, WaveInterval) xuất phát từ điểm trên vòng tròn bán kính RingRadius quanh điểm đích,
    /// góc RingStartDeg + RingStepDeg × đợt, bay thẳng về tâm (shape Line).</summary>
    public double RingRadius { get; set; }
    public double RingStartDeg { get; set; }
    public double RingStepDeg { get; set; }
    public double Delay { get; set; }
    /// <summary>Mỗi đợt rơi ngẫu nhiên quanh điểm đích trong bán kính này (0 = đúng điểm đích).</summary>
    public double ScatterRadius { get; set; }
    /// <summary>Mỗi đợt rơi ngẫu nhiên trong hình vuông cạnh 2 × giá trị này quanh điểm đích
    /// (map gốc GetRandomReal(x − h, x + h), GetRandomReal(y − h, y + h)).</summary>
    public double ScatterSquareHalf { get; set; }
    /// <summary>Khoảng từ lúc chốt điểm rơi quanh người thi triển đến khi nổ.</summary>
    public double ScatterImpactDelay { get; set; }
    public double Duration { get; set; }
    public double ProjectileSpeed { get; set; } = 16.0;
    public double DashDistance { get; set; } = 6.0;
    public bool DashDamages { get; set; }
    public double IgnoreDefensePct { get; set; }
    public double ArmorCompensationCap { get; set; }
    /// <summary>Hệ số TX của zqH: bù (1 + TX × ngoại phòng / 100), trần ArmorCompensationCap.</summary>
    public double ArmorCompensationFactor { get; set; } = 1.0;
    /// <summary>&gt; 0: chỉ bù ngoại phòng khi GetRandomReal(0,100) ≤ giá trị này, lăn riêng từng mục tiêu (DMAK Bạo Vũ uO).</summary>
    public double ArmorCompensationChancePct { get; set; }
    public double SnapshotEnemyRadius { get; set; }
    public BuffDefinition? SnapshotDebuff { get; set; }
    public bool IgnoreDodge { get; set; }
    public double StunSeconds { get; set; }
    /// <summary>Heal: hồi thêm % sinh lực tối đa của người nhận.</summary>
    public double HealPctMaxHp { get; set; }
    public double HealPctMaxHpPerLevel { get; set; }
    public bool CleansesPoison { get; set; }
    public bool CleansablePoison { get; set; }
    /// <summary>Heal theo Nội Kích (vd. NMK Như Ý Kim Đỉnh Công: 15% × (7+3L) × Nội Kích).</summary>
    public double HealScaleBase { get; set; }
    public double HealScalePerLevel { get; set; }
    public string? SkillTag { get; set; }
    public BuffDefinition? Buff { get; set; }
    /// <summary>Chỉ số buff tăng theo cấp kỹ năng (Base + PerLevel × cấp), ghi đè Buff.Modifiers khi thi triển.</summary>
    public List<PassiveModDef> BuffMods { get; set; } = new();
    /// <summary>Chỉ số buff cộng thêm theo tỉ lệ (Base + PerLevel × cấp) của chỉ số hiện có trên người thi triển (vd. TLVT ES, TLTT/DGT giáp).</summary>
    public List<PassiveModDef> BuffOwnStatMods { get; set; } = new();
    /// <summary>Lăn (0–100) &lt; tỉ lệ này thì mỗi giá trị BuffOwnStatMods = floor(giá trị × BuffOwnStatModsBonusMult) (zEQ W9: qd% ×1.2).</summary>
    public double BuffOwnStatModsBonusChancePct { get; set; }
    public double BuffOwnStatModsBonusMult { get; set; } = 1;
    /// <summary>Tỉ lệ hồi máu mỗi nhịp theo cấp của buff (Base + PerLevel × cấp; vd. TLTT 0.02+0.01L, MGTC 0.05+0.01L).</summary>
    public double BuffTickHealPctBase { get; set; }
    public double BuffTickHealPctPerLevel { get; set; }
    /// <summary>Xác suất (%) gỡ khống chế mỗi nhịp của buff theo cấp: Base + PerLevel × cấp (CBB Nê Thu Công 25+5L).</summary>
    public double BuffCleanseChanceBase { get; set; }
    public double BuffCleanseChancePerLevel { get; set; }
    /// <summary>Buff đổi ngũ hành người mang theo cấp: Kim, Mộc, Thủy, Hỏa, Thổ lặp lại mỗi 5 cấp (TLTT Ngũ Chuyển Chỉ GH[L hoặc L−5]).</summary>
    public bool BuffElementByLevel { get; set; }
    /// <summary>Thời lượng buff theo bảng cấp (phần tử cấp−1, quá bảng lấy phần tử cuối).</summary>
    public List<double> BuffDurationByLevel { get; set; } = new();
    /// <summary>Thi triển lên mục tiêu đã mang buff đổi ngũ hành: đổi sang hệ kế tiếp trong vòng này, giữ thời gian còn lại (zmi).</summary>
    public List<ElementType> BuffElementCycle { get; set; } = new();
    /// <summary>Nội lực trừ mỗi nhịp buff theo cấp: Base + PerLevel × cấp (TLTG Kim Chung Tráo 4L).</summary>
    public double BuffTickMpCostBase { get; set; }
    public double BuffTickMpCostPerLevel { get; set; }
    /// <summary>Phản đòn khi bị đánh thường: (Base + PerLevel × cấp) × Factor × Gân cốt (mdsy: (30+12L) × eKg3 .6).</summary>
    public double BuffAttackedReflectBase { get; set; }
    public double BuffAttackedReflectPerLevel { get; set; }
    public double BuffAttackedReflectFactor { get; set; } = 1.0;
    /// <summary>Xoá hồi chiêu các kỹ năng này khi thi triển (vd. DGT Trấn Quân Phi Long Thương).</summary>
    public List<string> ResetCooldownSkillIds { get; set; } = new();
    /// <summary>Hệ số tăng sát thương tối đa theo ngoại phòng mục tiêu (vd. CBB Quỳ Thiên Du Long Côn: trần 3.0).</summary>
    public double ArmorBonusDamageCap { get; set; }
    /// <summary>Hệ số nhân tỉ lệ giáp a/(a+1) trong 1 + tỉ lệ × hệ số (CBB 4; TLVT Đại Tu Di Chưởng Sqo=2, trần 2.5).</summary>
    public double ArmorBonusDamageRatioMult { get; set; } = 4.0;
    /// <summary>Độc DoT tính theo tiềm năng thay vì công kích: "NoiCong" (NMK) hoặc "SmTp" (DGC Sức Mạnh + Thân Pháp).</summary>
    public string? DotPotentialKind { get; set; }
    /// <summary>Xác suất giảm một nửa sát thương nhận vào theo cấp (NDCS S6V: 5 + L %).</summary>
    public double DamageHalveBase { get; set; }
    public double DamageHalvePerLevel { get; set; }
    /// <summary>Hệ số cộng thêm theo tổng 4 tiềm năng: min(Cap, (SM+GC+NC+TP)/Divisor * 0.01) (vd. CBQ: Divisor=15, Cap=2.5).</summary>
    public double AllPotentialBonusDivisor { get; set; }
    public double AllPotentialBonusCap { get; set; }
    /// <summary>Kéo địch không phải Thủ Lĩnh về tâm điểm đích (vd. DMAK Thiên La Liên Châu Võng).</summary>
    public bool PullToCenter { get; set; }
    /// <summary>Ghi đè hệ ngũ hành buff tự thân theo Trận Kỳ đặt gần nhất (vd. MGTB Phụ Kỳ Lệnh).</summary>
    public bool MatchLastZoneElement { get; set; }
    /// <summary>Thưởng tầng Mật Tịch Cao Cấp (rl[lk] = 1..10) của effect này.</summary>
    public CaoCapBonusDef? CaoCap { get; set; }
    /// <summary>Thời gian buff theo cấp (0 = dùng Buff.Duration).</summary>
    public double BuffDurationBase { get; set; }
    public double BuffDurationPerLevel { get; set; }
    /// <summary>Trần thời gian buff sau khi nhân kéo dài buff (0 = không kẹp; vd. Ngưng Bích Hỏa tối đa 30s).</summary>
    public double BuffDurationCap { get; set; }
    /// <summary>Xác suất hóa giải sát thương theo cấp của buff (Base + PerLevel × cấp, thang 0–100; vd. Ngưng Bích Hỏa 2 + 2L).</summary>
    public double DamageNegateBase { get; set; }
    public double DamageNegatePerLevel { get; set; }
    /// <summary>Hệ số nội kích cộng thêm vào sát thương ngoại công (vd. Dương Viêm Bạo: 0.8 × hệ số × Nội Kích).</summary>
    public double BonusInternalScale { get; set; }
    /// <summary>Mục tiêu không phải Thủ Lĩnh mất tỉ lệ này của sinh lực hiện có nếu còn > tỉ lệ đó (vd. Nghiệp Hỏa Trận: 0.03).</summary>
    public double NonBossTargetHpLossPct { get; set; }
    public double NonBossTargetHpLossPerLevel { get; set; }
    /// <summary>Mỗi kẻ địch trong đòn: lăn (0–100) &lt; tỉ lệ này thì người thi triển hồi CasterHealPerHitPctMaxHp sinh lực tối đa (Mê Tâm W9).</summary>
    public double CasterHealPerHitChancePct { get; set; }
    public double CasterHealPerHitPctMaxHp { get; set; }
    /// <summary>Mỗi kẻ địch trong đòn: lăn (0–100) &lt; tỉ lệ thì người thi triển nhận CasterBuffPerHit, trừ khi đang có buff đó (TYVT wDie → zOH).</summary>
    public double CasterBuffPerHitChancePct { get; set; }
    public BuffDefinition? CasterBuffPerHit { get; set; }
    /// <summary>Nhóm vùng trận pháp (vd. "tran_ky"): giới hạn tối đa ZoneMaxActive vùng đồng thời; đặt thêm sẽ huỷ vùng cũ nhất.</summary>
    public string? ZoneGroup { get; set; }
    public int ZoneMaxActive { get; set; }
    /// <summary>Tung phụ hiệu riêng cho mỗi đợt thay vì một lần lúc thi triển (vd. Huyền Thủy Trận, Bàn Mộc Trận, Thổ Lao Trận).</summary>
    public bool ProcPerWave { get; set; }
    /// <summary>Đổi vị trí với mục tiêu không phải Thủ Lĩnh, hoặc dịch chuyển tới điểm đích (vd. Càn Khôn Nghịch Chuyển).</summary>
    public bool SwapWithTarget { get; set; }
    /// <summary>Sát thương mỗi nhịp của DoT = (DotScaleBase + DotScalePerLevel × cấp) × chỉ số tấn công của người thi triển.</summary>
    public double DotScaleBase { get; set; }
    public double DotScalePerLevel { get; set; }
    /// <summary>Cộng thêm chỉ số Độc sát (Ot) của người thi triển vào sát thương mỗi nhịp (vd. NDTH zml: (4+L)×Nội công + Ot).</summary>
    public bool DotPlusDocSat { get; set; }
    /// <summary>Tâm vùng đặt cố định CenterForward mét trước người thi triển theo hướng thi triển (vd. La Hán Quyền zdu: 80wc3).</summary>
    public double CenterForward { get; set; }
    /// <summary>Chiêu có cổng gồng: hiệu lực này vẫn phát ngay lúc bắt đầu gồng thay vì lúc bùng phát
    /// (vd. Thiên Hỏa Diễm Hương: Vũ Đạo bảo hộ trong lúc múa, buff đội ngũ ở cuối 2 s).</summary>
    public bool FireAtCastStart { get; set; }
    public TrapDef? Trap { get; set; }
    public SummonDef? Summon { get; set; }
    public RaiseCorpseDef? RaiseCorpse { get; set; }
    public SummonPetDef? SummonPet { get; set; }
    public SealCorpseDef? SealCorpse { get; set; }
    /// <summary>Buff gắn lên thú cưng loại này của người thi triển thay cho người thi triển (Dkm[lk]); không có thú thì không gì xảy ra.</summary>
    public string ApplyToPet { get; set; } = "";
    /// <summary>Mục tiêu trúng đòn mất tỉ lệ này của nội lực tối đa (bXh7a z8x(-.1 × max mana)).</summary>
    public double TargetManaLossOfMaxPct { get; set; }
    /// <summary>tsla/ybb9: sát thương × OS·.01/(OS·.01+1) với OS = chỉ số phòng này của mục tiêu × .5 (khi OS &gt; 0).</summary>
    public StatKey? ArmorRatioDamageStat { get; set; }
    /// <summary>Đòn của thú: thú hồi tỉ lệ máu tối đa của nó mỗi kẻ trúng (zcF), hoặc tỉ lệ của sát thương danh nghĩa FlatBase (shxo).</summary>
    public double SourcePetHealPctMaxHp { get; set; }
    public double SourcePetHealPctOfFlat { get; set; }
    /// <summary>Chỉ số của buff lên thú = floor(ValueFor(L, chỉ số người thi triển) × chỉ số Stat của thú), vd. zBe Thôi Thi (.13+.02L+1%/65 Thân pháp) × công kích gốc.</summary>
    public List<PassiveModDef> PetBuffPctMods { get; set; } = new();
    /// <summary>zO6 (W9 Thôi Thi ô 9): thú nhận buff hồi ngay tỉ lệ này của máu tối đa của nó.</summary>
    public double PetHealPctMaxHpOnApply { get; set; }
    /// <summary>zB5 (uO Thi Liệt ô 12): buff lên thú cộng R2I(tỉ lệ × ngoại công của chủ) vào công kích gốc của thú, trừ các loại thú trong danh sách loại trừ.</summary>
    public double PetBuffOwnerAttackPct { get; set; }
    public List<string> PetBuffOwnerAttackExcludeUnits { get; set; } = new();
    /// <summary>Thi Bộc Thuật (tl467): chỉ định thú của mình còn ít máu thì nổ, rồi nhân sát thương các effect khác.</summary>
    public PetDetonateDef? PetDetonate { get; set; }
    /// <summary>Buff.DrainPetPct = Base + PerLevel × L.</summary>
    public double BuffDrainPetPctBase { get; set; }
    public double BuffDrainPetPctPerLevel { get; set; }
    /// <summary>Buff.AuraPoisonFlat = (Base + PerLevel × L) × Nội công (GetHeroInt) của người thi triển; Độc sát cộng khi tính sát thương.</summary>
    public double BuffAuraPoisonNoiCongBase { get; set; }
    public double BuffAuraPoisonNoiCongPerLevel { get; set; }
    public string? SummonUnitId { get; set; }
    public List<ProcDef> Procs { get; set; } = new();
    public Dictionary<string, string> Sources { get; set; } = new();

    public double ScaleAt(int level) => StatScale + StatScalePerLevel * level;
}

public sealed class SkillDefinition
{
    /// <summary>
    /// Người thi triển đang có buff này thì trong lúc chiêu chạy được miễn khống chế (fT +100; TLVT: Ea5F của Tiềm Long Túc Diệt Công
    /// làm La Hán Quyền, Ca Diệp Thối, Vi Đà Quyền, Văn Thù Xuất Vân Thối, Đại Tu Di Chưởng, Thất Bảo Thần Chiếu miễn khống chế).
    /// </summary>
    public string ControlImmuneIfCasterBuff { get; set; } = "";
    /// <summary>Miễn các khống chế này trong lúc thi triển (map gốc z8d(cờ, +1) lúc bắt đầu, −1 khi kết thúc / bị ngắt).</summary>
    public CastImmunityDef? CastImmunity { get; set; }
    /// <summary>Thời gian miễn khống chế cố định (0 = đến khi đòn cuối của lần thi triển xong).</summary>
    public double ControlImmuneSeconds { get; set; }

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string SectId { get; set; } = "";
    public string Branch { get; set; } = "";
    public string Hotkey { get; set; } = "";
    public int Slot { get; set; }
    public int MaxLevel { get; set; } = 10;
    public bool IsTranPhai { get; set; }
    /// <summary>Kỹ năng ô 14 (Mật Tịch Cao Cấp): mở khóa qua tu luyện Mật Tịch, không học bằng điểm kỹ năng.</summary>
    public bool IsMatTich { get; set; }
    /// <summary>Giãn cách khi đã đột phá Mật Tịch Cao Cấp (qL >= 2; vd. NMD giảm từ 10s xuống 7s).</summary>
    public double CaoCapCooldown { get; set; }
    /// <summary>Bị động VDB: cộng thêm Thân pháp / (18 - L) vào Bạo kích.</summary>
    public bool PassiveThanPhapCritDiv18MinusL { get; set; }
    /// <summary>Bị động bật OnSeconds trong mỗi PeriodSeconds (VDB Quân Tử Công zmT/zmh: $120/$140 nhịp = 9s/10s).</summary>
    public PassiveCycleDef? PassiveCycle { get; set; }
    /// <summary>Thi triển lại khi đang có buff của hiệu ứng ApplyBuff đầu tiên thì tắt buff đó (vd. Kim Chung Tráo).</summary>
    public bool ToggleBuff { get; set; }
    /// <summary>Vật phẩm tiêu hao mỗi lần thi triển (map gốc đếm br/bv/bP/bM).</summary>
    public ItemCostDef? ItemCost { get; set; }
    /// <summary>Cổ tiêu hao mỗi lần thi triển (Cổ Sư: DIZ, số lượng theo cấp chiêu).</summary>
    public CoCostDef? CoCost { get; set; }
    /// <summary>Bị động nuôi Cổ Mẫu: học rồi thì Cổ Mẫu sinh sản theo chu kỳ.</summary>
    public CoMauBreederDef? CoMauBreeder { get; set; }
    /// <summary>Bị động tạo Trị Tà Linh (Vạn Độc Tâm Pháp) để hồi sinh Cương Thi.</summary>
    public TaLinhDef? TaLinh { get; set; }
    /// <summary>Thi triển xong thì ra lệnh cho thú loại này (Dẫn Hồn Tà Chú: chỉ định mục tiêu / điểm đến cho Cương Thi).</summary>
    public string CommandsPet { get; set; } = "";
    /// <summary>Chỉ thi triển được khi đang có thú loại này (chiêu chỉ định Cương Thi của mình).</summary>
    public string RequiresPet { get; set; } = "";
    /// <summary>Chỉ số bị động cộng cho thú triệu hồi của bản thân.</summary>
    public List<PetModDef> PetMods { get; set; } = new();
    /// <summary>Điều kiện mục tiêu (ngũ hành, không mang buff) kèm thông báo khi không đạt.</summary>
    public List<TargetRequirementDef> TargetRequirements { get; set; } = new();
    /// <summary>Bị động VDB Cao Cấp (rl > 0): cộng (0.10 + 0.05×rl) × Thân pháp vào Ngoại công.</summary>
    public bool PassiveCaoCapThanPhapToNgoaiCong { get; set; }
    public bool IsPassive { get; set; }
    public string? PrereqSkillId { get; set; }
    public int PrereqLevel { get; set; } = 3;
    public int RequiredChuyenSinh { get; set; }
    /// <summary>Cấp nhân vật cần để học cấp kế tiếp = Base + Step * (cấp kỹ năng hiện có).</summary>
    public int RequiredLevelBase { get; set; }
    public int RequiredLevelStep { get; set; }
    /// <summary>Điểm kỹ năng mỗi cấp; 0 = dùng bậc mặc định cũ.</summary>
    public int SkillPointCost { get; set; }
    public double CastTime { get; set; }
    public double Cooldown { get; set; } = 4.0;
    /// <summary>Thể lực tiêu hao mỗi lần dùng (Khinh Công: 1).</summary>
    public int StaminaCost { get; set; }
    /// <summary>Nộ Khí tiêu hao để thi triển (Minh Giáo Thánh Chiến: 2, 3 hoặc 10 ô).</summary>
    public int NoKhiCost { get; set; }
    /// <summary>Tỉ lệ (%) không trừ NoKhiCost khi thi triển (Xg Thiếu Lâm Võ Tông: Xg×15).</summary>
    public double NoKhiFreeChancePct { get; set; }
    /// <summary>Cấp cộng thêm khi tính hiệu lực (không đổi nội lực tiêu hao): JASS zVz, c2 = Xg + WG.</summary>
    public int EffectLevelBonus { get; set; }
    /// <summary>Nộ Khí hồi thêm khi thi triển (vd. Thiên Kiếp Phần +1, Cuồng Diễm Bôn +1).</summary>
    public int NoKhiGain { get; set; }
    /// <summary>Bị động: mỗi đòn đánh thường hồi thêm bấy nhiêu ô Nộ Khí (vd. Thánh Hỏa Đao Pháp +1).</summary>
    public int BasicAttackNoKhiGain { get; set; }
    public double ManaCost { get; set; } = 20.0;
    public double ManaCostPerLevel { get; set; }
    public double Range { get; set; } = 5.0;
    public string Description { get; set; } = "";
    public string IconPath { get; set; } = "";
    public string VfxModelPath { get; set; } = "";
    public int BranchIndex { get; set; }
    public string? HookName { get; set; }
    public VfxSpec Vfx { get; set; } = new();
    /// <summary>Cách thi triển theo map gốc (mục tiêu, gồng, animation); null = chiêu tức thời kiểu cũ.</summary>
    public SkillCastSpec? Cast { get; set; }
    public AudioSpec Audio { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public List<PassiveModDef> PassiveMods { get; set; } = new();
    /// <summary>PassiveMods chỉ có hiệu lực khi đang gồng (NMD Đoạn Thủy Tâm Pháp: zcI cộng khi bắt đầu cầm khúc, trừ khi dứt).</summary>
    public bool PassiveOnlyWhileChanneling { get; set; }
    public TagDamageBonusDef? TagDamageBonus { get; set; }
    /// <summary>Hào quang của kỹ năng đã học (vd. A020/A021 Kim Cang Bất Hoại, Endurance Aura 900wc3).</summary>
    public SkillAuraDef? Aura { get; set; }
    /// <summary>Buff tự thân bật khi bị đánh thường hoặc khi thi triển kỹ năng trong OnCastSkillIds (vd. Khí Hóa Du Long, zdF).</summary>
    public ReactiveBuffDef? ReactiveBuff { get; set; }
    /// <summary>Bị động phát Effects của chính kỹ năng này vào mục tiêu đánh thường theo xác suất (vd. Thái Ất Tiêu Diêu Công zBd).</summary>
    public BasicAttackProcDef? BasicAttackProc { get; set; }
    /// <summary>Hiệu ứng chỉ phát qua BasicAttackProc.EffectIndices, không phát khi thi triển kỹ năng.</summary>
    public bool IsProcOnlyEffect(int index) => BasicAttackProc is { EffectIndices.Count: > 0 } bp && bp.EffectIndices.Contains(index);
    /// <summary>Bị động hồi Nộ Khí (Tụ Khí) khi anh hùng bị đánh thường (vd. TLVT ofq32).</summary>
    public AttackedNoKhiDef? AttackedNoKhi { get; set; }
    /// <summary>Bị động tự hồi sinh lực theo chu kỳ (vd. TYLN ô 12 uQwhi: mỗi (22−L)×0,5 giây hồi 3%).</summary>
    public PeriodicSelfHealDef? PeriodicSelfHeal { get; set; }
    /// <summary>Vũ đạo Thúy Yên (YeC2 NHAY MUA): đứng múa, mỗi nhịp tốn nội lực, kết thúc thì hồi máu.</summary>
    public DanceDef? Dance { get; set; }
    /// <summary>
    /// Mở cửa sổ chuỗi chiêu sau khi thi triển: bắt đầu sau ComboOpenDelay giây, kéo dài ComboOpenSeconds giây
    /// (vd. La Hán Quyền zdW→zdf: 3×flaj rồi 4 giây). Thi triển lại thì đóng cửa sổ cũ trước.
    /// </summary>
    public double ComboOpenSeconds { get; set; }
    public double ComboOpenDelay { get; set; }
    /// <summary>Chỉ thi triển được khi cửa sổ chuỗi chiêu của một trong các kỹ năng này đang mở (vd. Vi Đà Quyền cần SvK hoặc Sod).</summary>
    public List<string> RequiresComboFrom { get; set; } = new();
    public string RequiresComboMessage { get; set; } = "";
    /// <summary>Không thi triển được khi đang múa (map gốc VWC khóa các ô vũ đạo).</summary>
    public bool CastBlockedWhileDancing { get; set; }
    /// <summary>Thi triển kỹ năng này sẽ ngưng điệu múa đang diễn (vd. Đoạn Vân Quyết gỡ YeC2).</summary>
    public bool EndsDance { get; set; }
    /// <summary>Bị động: mỗi kẻ địch trúng nhịp vũ đạo có xác suất hồi % sinh lực (VWA/chory).</summary>
    public DanceHitHealDef? DanceHitHeal { get; set; }
    public List<SkillEffectDef> Effects { get; set; } = new();
    /// <summary>Hiệu lực yếu quyết đọc trong hàm của chiêu (áp lên bản sao kỹ năng lúc thi triển).</summary>
    public List<MatTichModDef> MatTich { get; set; } = new();
    public Dictionary<string, string> Sources { get; set; } = new();

    public double ManaAtLevel(int level) => ManaCost + ManaCostPerLevel * Math.Max(0, level - 1);
    /// <summary>Giãn cách tăng/giảm theo cấp: Cooldown + CooldownPerLevel × (cấp − 1) (VDB Tàn Ảnh Quyết 52−2L: 50 → 32 giây).</summary>
    public double CooldownPerLevel { get; set; }
    public double CooldownAtLevel(int level) => Math.Max(0, Cooldown + CooldownPerLevel * Math.Max(0, level - 1));
    public double CooldownFor(CombatEntity e) =>
        e.MatTich.CooldownOf(Slot) ?? ((CaoCapCooldown > 0 && e.MatTichTier >= 2) ? CaoCapCooldown
            : CooldownAtLevel(Math.Max(1, e.SkillLevels.GetValueOrDefault(Id, 1))));
}

public interface ISkillHook
{
    void OnCast(CombatEntity caster, CombatEntity? target, SkillDefinition skill, int level, double targetX, double targetZ);
}

public sealed class PassiveCycleDef
{
    public double OnSeconds { get; set; }
    public double PeriodSeconds { get; set; }
}

/// <summary>Miễn khống chế theo loại trong lúc thi triển (z8d: a8 tê liệt, f5 choáng, af phong bế, WL hỗn loạn, Wf đẩy lùi, vm chậm, vB thọ thương).</summary>
public sealed class CastImmunityDef
{
    public bool Enabled { get; set; } = true;
    public ControlStatus Controls { get; set; } = ControlStatus.None;
    public bool Knockback { get; set; }
    /// <summary>fT cộng thêm (0–100) suốt lần thi triển (VDK uO ô 12 VuO/Vun: z8m(fT, qo12)).</summary>
    public double ControlImmunePct { get; set; }
    /// <summary>Chỉ trong lúc lướt (zFt/zow: z8m(fT,+100) khi bắt đầu, −100 khi hết bước lướt).</summary>
    public bool DashOnly { get; set; }
}

public sealed class ItemCostDef
{
    public string ItemId { get; set; } = "";
    public int Count { get; set; } = 1;
    /// <summary>Số lượng khi mục tiêu là Thủ Lĩnh; 0 = như Count (TLTT Phá Ma Chú: 10).</summary>
    public int BossTargetCount { get; set; }
    public string Message { get; set; } = "";
    /// <summary>Chiêu gồng có cổng: chỉ trừ khi gồng xong (bị ngắt thì không mất), như DMAK tchi/mgje.</summary>
    public bool ConsumeOnRelease { get; set; }
    public int CountFor(CombatEntity? target) => target is { IsBoss: true } && BossTargetCount > 0 ? BossTargetCount : Count;
}

public sealed class TargetRequirementDef
{
    public ElementType? ElementIs { get; set; }
    public ElementType? ElementNot { get; set; }
    public string LacksBuffId { get; set; } = "";
    /// <summary>Mục tiêu cao hơn người thi triển từ chừng này cấp chuyển sinh trở lên thì không được (Thi Cổ: 2).</summary>
    public int ChuyenSinhAboveCasterBlocks { get; set; }
    /// <summary>Chỉ thi triển lên thú triệu hồi loại này của chính mình (vd. "cuong_thi").</summary>
    public string OwnPetKind { get; set; } = "";
    public string Message { get; set; } = "";

    public bool IsMet(CombatEntity target, CombatEntity? caster = null)
    {
        if (ChuyenSinhAboveCasterBlocks > 0 && caster != null && target.ChuyenSinh - caster.ChuyenSinh >= ChuyenSinhAboveCasterBlocks) return false;
        if (OwnPetKind.Length > 0 && (caster == null || target.OwnerId != caster.Id || target.PetKind != OwnPetKind)) return false;
        var el = target.GetEffectiveStats().Element;
        if (ElementIs is { } must && el != must) return false;
        if (ElementNot is { } not && el == not) return false;
        if (LacksBuffId.Length > 0 && target.Buffs.ActiveBuffs.Any(b => b.Def.Id == LacksBuffId)) return false;
        return true;
    }
}
