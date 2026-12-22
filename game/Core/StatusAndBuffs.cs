using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

[Flags]
public enum ControlStatus
{
    None = 0,
    Slow = 1 << 0,      // Làm chậm
    Stun = 1 << 1,      // Choáng
    Root = 1 << 2,      // Tê liệt
    Wounded = 1 << 3,   // Thọ thương (+30% dmg, interrupts on consecutive hits)
    Seal = 1 << 4,      // Điểm huyệt / Phong bế
    Confuse = 1 << 5,   // Hỗn loạn
    Knockback = 1 << 6, // Đẩy lùi / kéo tới
    Knockdown = 1 << 7  // Đánh ngã
}

/// <summary>Một khống chế trong bảng ngẫu nhiên (TickRandomControls): loại và số giây.</summary>
public sealed class RandomControlDef
{
    public ControlStatus Control { get; set; }
    public double Seconds { get; set; }
}

public sealed class VictimStatPctDef
{
    public StatKey Stat { get; set; }
    public double Pct { get; set; }
    /// <summary>true: cộng thêm floor(Pct × chỉ số) thay vì trừ (Lưu Thủy Quyết W9: né tránh +qd% của chính người nhận).</summary>
    public bool Add { get; set; }
    /// <summary>Gắn qua HitBuffs: Pct cộng PctPerLevel × cấp kỹ năng (Dương Quan Tam Điệp .06 + .03L).</summary>
    public double PctPerLevel { get; set; }
}

public sealed class BuffDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Icon riêng (tương đối data/raw); trống thì HUD tra theo chiêu / vật phẩm gây ra (BuffIcons).</summary>
    public string IconPath { get; set; } = "";
    public bool IsDebuff { get; set; }
    public bool Dispellable { get; set; } = true;
    public double Duration { get; set; } = 5.0;
    public int MaxStacks { get; set; } = 1;
    /// <summary>Gắn thêm tầng không làm mới thời gian: mọi tầng cùng hết khi tầng đầu hết giờ
    /// (map gốc: mỗi lần gắn cộng chỉ số riêng, bộ đếm đầu tiên hết thì gỡ dấu chung nên các bộ đếm khác dừng theo).</summary>
    public bool StacksShareFirstExpiry { get; set; }
    public double TickInterval { get; set; } = 0.0;
    public double TickDamage { get; set; }
    public DamageKind TickDamageKind { get; set; } = DamageKind.Poison;
    public double TickHeal { get; set; }
    public ControlStatus Control { get; set; } = ControlStatus.None;
    public List<StatModifier> Modifiers { get; set; } = new();
    /// <summary>Khi người mang buff bị đánh thường: xác suất (0..1) làm choáng kẻ đánh trong AttackerStunSeconds giây.</summary>
    public double AttackerStunChance { get; set; }
    public double AttackerStunSeconds { get; set; }
    /// <summary>Tỉ lệ khống chế gốc (thang 0–100, tham số m6 của zz?); bị chia bởi giảm tỉ lệ của mục tiêu.</summary>
    public double ControlRatePct { get; set; } = 100;
    /// <summary>Khi bị đánh thường: xác suất (0..1) hồi AttackedNoKhiGain ô Nộ Khí (vd. Kim Lô Hộ Thể 30% +1).</summary>
    public double AttackedNoKhiChance { get; set; }
    public int AttackedNoKhiGain { get; set; }
    /// <summary>Xác suất (0–100) hóa giải toàn bộ sát thương nhận vào (vd. Ngưng Bích Hỏa: 2 + 2×L %).</summary>
    public double DamageNegateChancePct { get; set; }
    /// <summary>Mỗi lần gắn là một phiên bản độc lập (map gốc tạo bộ đếm riêng cho mỗi lần trúng, vd. độc đánh thường NDTH zml).</summary>
    public bool IndependentInstances { get; set; }
    /// <summary>Mỗi nhịp TickInterval hồi đầy 100% sinh lực (vd. Càn Khôn Đại Na Di: mỗi 0.5s).</summary>
    public bool FullHealOnTick { get; set; }
    /// <summary>Ghi đè thời gian gồng chiêu chịu tốc độ xuất chiêu về giá trị này (vd. Quang Minh Ngũ Hành Trận: 0.125s).</summary>
    public double FastChannelSeconds { get; set; }
    /// <summary>Tăng giới hạn số vùng trận pháp đồng thời của người mang buff (vd. Quang Minh Ngũ Hành Trận: +3 → 5 trận).</summary>
    public int ExtraZoneCap { get; set; }
    /// <summary>Miễn mọi khống chế trong lúc đang gồng chiêu (map gốc: Côn Lôn SBP, Thiếu Lâm Võ Tông VSv).</summary>
    public bool ControlImmuneWhileChanneling { get; set; }
    /// <summary>Mỗi nhịp TickInterval hồi tỉ lệ này của sinh lực tối đa (vd. TLTT 2+L%, MGTC 5+L%).</summary>
    public double TickHealPctMaxHp { get; set; }
    /// <summary>Mỗi nhịp TickInterval hồi tỉ lệ này của nội lực tối đa (vd. TLTT Vô Niệm Vô Trần: 5%).</summary>
    public double TickMpPctMaxMp { get; set; }
    /// <summary>Mỗi nhịp TickInterval hồi thêm bấy nhiêu ô Nộ Khí (vd. MGTC Hồi Phong Trảm Nhật Công: +1/s).</summary>
    public int TickNoKhiGain { get; set; }
    /// <summary>sU4u: buff mất khi ô Tụ Khí (Sne) về 0 (Thất Bảo Quyền Pháp OdaB), không theo thời gian.</summary>
    public bool EndsWhenNoKhiZero { get; set; }
    /// <summary>Nhịp sát thương chỉ gây khi người gắn còn sống (z0B dừng bộ đếm khi kẻ đánh chết).</summary>
    public bool TickNeedsLivingSource { get; set; }
    /// <summary>Miễn dịch chính xác các loại khống chế trong mask này (vd. TLTT Vô Trần: Choáng|Hỗn loạn|Tê liệt|Phong bế).</summary>
    public ControlStatus ImmuneControls { get; set; } = ControlStatus.None;
    /// <summary>Mỗi nhịp TickInterval lăn CleanseChancePct (%) để gỡ các khống chế này khỏi người mang (CBB Nê Thu Công pF57).</summary>
    public ControlStatus CleanseControls { get; set; } = ControlStatus.None;
    public double CleanseChancePct { get; set; }
    /// <summary>Mỗi nhịp trừ nội lực này; không đủ (≤ chi phí) thì buff tự tắt (TLTG Kim Chung Tráo yid0p: 4L/s).</summary>
    public double TickMpCost { get; set; }
    /// <summary>Mỗi nhịp trả được TickMpCost thì cộng thêm TickPaidStatGain vào modifier TickPaidStat của buff (Lăng Ba Vi Bộ bibgn: +10 tốc chạy). Def phải là bản riêng của lần gắn.</summary>
    public StatKey? TickPaidStat { get; set; }
    public double TickPaidStatGain { get; set; }
    /// <summary>Ẩn thân kiểu Wind Walk: sau StealthFadeSeconds thì quái không chọn làm mục tiêu; đánh thường hoặc ra chiêu thì mất buff.</summary>
    public bool Stealth { get; set; }
    /// <summary>Thủ Lĩnh mang buff này không dùng được chiêu Boss Instant/Line/Point (MGTB Phong Binh Lệnh zmu ẩn 3 chiêu).</summary>
    public bool LocksBossSkills { get; set; }
    /// <summary>Người mang mất ngần này máu mỗi lần thi triển kỹ năng, không xuống dưới 1 (MGTB Minh Kính Không Huyền tSfhj).</summary>
    public double CastHpLoss { get; set; }
    /// <summary>Gắn qua HitBuffs của kỹ năng: thời lượng cộng thêm DurationPerLevel × cấp kỹ năng.</summary>
    public double DurationPerLevel { get; set; }
    /// <summary>Gắn qua HitBuffs: tỉ lệ khống chế cộng ControlRatePctPerLevel × cấp kỹ năng.</summary>
    public double ControlRatePctPerLevel { get; set; }
    /// <summary>Gắn qua HitBuffs: mỗi modifier tăng độ lớn thêm ModifierPerLevel × cấp kỹ năng (cùng dấu).</summary>
    public double ModifierPerLevel { get; set; }
    public bool ScalesWithLevel => DurationPerLevel != 0 || ControlRatePctPerLevel != 0 || ModifierPerLevel != 0
        || VictimStatPctMods.Exists(m => m.PctPerLevel != 0);
    public double StealthFadeSeconds { get; set; }
    /// <summary>Bị đánh thường trong AttackedReflectRange (m): phản lại kẻ đánh hệ số × Gân cốt (TLTG Kim Chung Tráo mdsy).</summary>
    public double AttackedReflectGanCotScale { get; set; }
    public double AttackedReflectRange { get; set; }
    /// <summary>Xác suất (0–100) giảm một nửa sát thương nhận vào (map gốc NDCS Linh Cổ S6V = 5 + L).</summary>
    public double DamageHalveChancePct { get; set; }
    /// <summary>Chỉ số tính theo chỉ số của chính người mang buff (vd. B00J: min(floor(Nội công/15), 9+3L)%),
    /// với L là cấp kỹ năng ScaledModsLevelSkillId của người mang (0 nếu chưa học).</summary>
    public List<PassiveModDef> ScaledMods { get; set; } = new();
    public string ScaledModsLevelSkillId { get; set; } = "";
    /// <summary>Cấp dùng cho ScaledMods khi không có ScaledModsLevelSkillId: cấp kỹ năng của người thi triển, gán lúc thi triển.</summary>
    public int ScaledModsLevel { get; set; }
    /// <summary>Thưởng sát thương theo tag khi đang mang buff (vd. Túy Điệp EltO → zV6), cấp = ScaledModsLevel.</summary>
    public TagDamageBonusDef? TagDamageBonus { get; set; }
    /// <summary>
    /// Hộ thân bằng nội lực (B017 Vô Ngã Tâm Pháp, zqd L105952): hút (AbsorbBase + AbsorbPerLevel×L) sát thương,
    /// tốn 1 nội lực cho mỗi (RatioBase + RatioPerLevel×L) sát thương hút; chỉ khi nội lực &gt; 30%. L là cấp ManaShieldLevelSkillId của người mang.
    /// </summary>
    public double ManaShieldAbsorbBase { get; set; }
    public double ManaShieldAbsorbPerLevel { get; set; }
    public double ManaShieldRatioBase { get; set; }
    public double ManaShieldRatioPerLevel { get; set; }
    public string ManaShieldLevelSkillId { get; set; } = "";
    /// <summary>Ghi đè hệ ngũ hành của người mang buff (vd. MGTB Phụ Kỳ Lệnh chuyển theo Trận Kỳ gần nhất).</summary>
    public ElementType? OverrideElement { get; set; }
    /// <summary>Mỗi nhịp: rút DrainPetPct × máu tối đa của thú cưng loại DrainPetKind sang người mang (zlj/mhwjl Âm Tà Hấp Hồn Khí), chỉ khi % máu thú &gt; DrainPetPct.</summary>
    public double DrainPetPct { get; set; }
    public string DrainPetKind { get; set; } = "";
    /// <summary>mhwjl uO ô 8: mỗi nhịp người mang còn hồi DrainPetPct × nội lực tối đa của chính mình.</summary>
    public bool DrainPetRestoresMp { get; set; }
    /// <summary>mdsy (Kim Chung Tráo uO): bị đánh thường bởi kẻ trong AttackedReflectRange thì lăn (0–100) &lt; tỉ lệ này để hồi AttackedHealPctMaxHp máu tối đa.</summary>
    public double AttackedHealChancePct { get; set; }
    public double AttackedHealPctMaxHp { get; set; }
    /// <summary>pq7yh (Thi Cổ uO): mỗi nhịp lăn 1..TickRandomControlSlots; số k ≤ số mục thì người gắn buff gây khống chế thứ k
    /// lên người mang với tỉ lệ TickRandomControlRatePct (0 = tắt).</summary>
    public List<RandomControlDef> TickRandomControls { get; set; } = new();
    public int TickRandomControlSlots { get; set; } = 8;
    public double TickRandomControlRatePct { get; set; }
    /// <summary>Mỗi nhịp: độc sát AuraPoisonFlat lên tối đa AuraMaxTargets kẻ địch trong AuraRadius quanh người mang, tính cho người thi triển (zme/gt8ib Tà Độc Công).</summary>
    public double AuraPoisonFlat { get; set; }
    public double AuraRadius { get; set; }
    public int AuraMaxTargets { get; set; }
    /// <summary>Hệ số cộng thêm cho đòn của thú không dùng công kích gốc (zBe SKX của Oán Hồn).</summary>
    public double PetAttackBonusPct { get; set; }
    /// <summary>Loại khống chế gắn lên kẻ đánh khi AttackerStunChance trúng (mặc định choáng; Hương Cổ zz5 tê liệt).</summary>
    public ControlStatus AttackerControlKind { get; set; } = ControlStatus.Stun;
    /// <summary>Tỉ lệ của lệnh khống chế ngược đó (tham số m6 của zz?, mặc định 100; Hương Cổ zz5(…, 15, 2)).</summary>
    public double AttackerControlRatePct { get; set; } = 100;
    /// <summary>Số lần triệt tiêu khống chế (Yêu Cổ fj/zzU): mỗi lần khống chế sắp vào thì trừ một lần thay vì dính; hết thì gỡ buff.</summary>
    public int ControlCharges { get; set; }
    /// <summary>Mỗi lần người mang gây sát thương lên ai thì tự nhận chừng này sát thương phản (S6H của Thi Cổ, ×eKg3 khi bên bị đánh là nhân vật).</summary>
    public double DealtDamageReflectFlat { get; set; }
    /// <summary>
    /// Hào quang AOae của map gốc: các chỉ số AllyAuraStats trong Modifiers cũng áp cho đồng minh trong AllyAuraRadius quanh người mang
    /// (vd. Thi Liệt Ma Công trên Cương Thi: +50% tốc chạy, +40% tốc đánh cho đồng đội trong 900wc3).
    /// </summary>
    public double AllyAuraRadius { get; set; }
    public List<StatKey> AllyAuraStats { get; set; } = new();
    /// <summary>
    /// Hào quang AOae âm của map gốc: kẻ địch trong EnemyAuraRadius quanh người mang liên tục nhận EnemyAuraBuff
    /// (vd. Phong Hoa Thiên Diệp zmI: Rg4G −30% tốc chạy/tốc đánh, buff B043), ra khỏi vùng là mất ngay sau đó.
    /// </summary>
    public double EnemyAuraRadius { get; set; }
    public BuffDefinition? EnemyAuraBuff { get; set; }
    /// <summary>
    /// Giảm chỉ số của chính người trúng theo % giá trị hiện có lúc trúng: −floor(Pct × chỉ số) (map gốc zdp: z8A(−R2I(mH × E2)) 5s).
    /// Người trúng đang mang buff này thì không gắn lại; mọi Pct = 0 thì bỏ qua.
    /// </summary>
    public List<VictimStatPctDef> VictimStatPctMods { get; set; } = new();
    /// <summary>Mọi Modifiers đều bằng 0 (yếu quyết chưa khảm, map gốc "if mH&gt;0") và không khống chế / sát thương nhịp: không gắn.</summary>
    public bool SkipWhenZero { get; set; }
    /// <summary>Người trúng đang mang buff này thì không gắn lại, không làm mới (map gốc: not GetUnitAbilityLevel(u, mốc) &gt; 0).</summary>
    public bool NoRefresh { get; set; }
    /// <summary>Gỡ khi điệu múa của người mang kết thúc (TYVT: Ab/YeC2 gỡ khi hết vũ đạo).</summary>
    public bool EndsWithDance { get; set; }
    /// <summary>Mỗi khống chế thuộc NegateControls lăn riêng (0–100) ≤ NegateControlsChancePct thì hóa giải (TYVT zwb: choáng, phong bế khi nhảy múa).</summary>
    public ControlStatus NegateControls { get; set; } = ControlStatus.None;
    public double NegateControlsChancePct { get; set; }
    /// <summary>Lăn riêng (0–100) ≤ giá trị này thì hóa giải đẩy lùi / kéo lại (TYVT zwN).</summary>
    public double NegateKnockbackChancePct { get; set; }
    /// <summary>Sát thương mỗi nhịp ×hệ số này lên mục tiêu không phải anh hùng/Thủ Lĩnh (map gốc zz3: ×1.5).</summary>
    public double NonBossTickMult { get; set; } = 1.0;
    /// <summary>Mỗi nhịp người mang (nếu là người chơi) mất tỉ lệ này nội lực tối đa (DMAK Hấp Tinh gUtir: 20%).</summary>
    public double TickBearerMpLossPctIfPlayer { get; set; }
    /// <summary>Mỗi nhịp người gắn buff hồi tỉ lệ này sinh lực / nội lực tối đa của chính họ (DMAK Hấp Tinh gUtir: 15%).</summary>
    public double TickSourceHealPctMaxHp { get; set; }
    public double TickSourceMpPctMaxMp { get; set; }
    /// <summary>Người mang đang có buff này thì sát thương nhịp ×TickBonusMult, với TickBonusMult = TickBonusBase + TickBonusPerLevel ×
    /// cấp TickBonusLevelSkillId của người gắn lúc gắn (DMAK Xuyên Tâm nGe5: B01H → ×(1.12 + .03 × cấp Đoạt Phách Phiên)).</summary>
    public string TickBonusIfBearerBuff { get; set; } = "";
    public double TickBonusBase { get; set; }
    public double TickBonusPerLevel { get; set; }
    public string TickBonusLevelSkillId { get; set; } = "";
    public double TickBonusMult { get; set; } = 1.0;

    public BuffDefinition CloneDefinition() => new()
    {
        NonBossTickMult = NonBossTickMult, TickBearerMpLossPctIfPlayer = TickBearerMpLossPctIfPlayer,
        TickSourceHealPctMaxHp = TickSourceHealPctMaxHp, TickSourceMpPctMaxMp = TickSourceMpPctMaxMp,
        TickBonusIfBearerBuff = TickBonusIfBearerBuff, TickBonusBase = TickBonusBase, TickBonusPerLevel = TickBonusPerLevel,
        TickBonusLevelSkillId = TickBonusLevelSkillId, TickBonusMult = TickBonusMult,
        Id = Id, Name = Name, IsDebuff = IsDebuff, Dispellable = Dispellable, MaxStacks = MaxStacks, StacksShareFirstExpiry = StacksShareFirstExpiry,
        TickInterval = TickInterval, TickDamage = TickDamage, TickDamageKind = TickDamageKind,
        TickHeal = TickHeal, Control = Control, Duration = Duration,
        AttackerStunChance = AttackerStunChance, AttackerStunSeconds = AttackerStunSeconds,
        ControlRatePct = ControlRatePct,
        AttackedNoKhiChance = AttackedNoKhiChance, AttackedNoKhiGain = AttackedNoKhiGain,
        DamageNegateChancePct = DamageNegateChancePct, IndependentInstances = IndependentInstances, FullHealOnTick = FullHealOnTick,
        FastChannelSeconds = FastChannelSeconds, ExtraZoneCap = ExtraZoneCap,
        ControlImmuneWhileChanneling = ControlImmuneWhileChanneling,
        TickHealPctMaxHp = TickHealPctMaxHp, TickMpPctMaxMp = TickMpPctMaxMp, TickNoKhiGain = TickNoKhiGain, EndsWhenNoKhiZero = EndsWhenNoKhiZero, TickNeedsLivingSource = TickNeedsLivingSource,
        ImmuneControls = ImmuneControls, CleanseControls = CleanseControls, CleanseChancePct = CleanseChancePct, TickMpCost = TickMpCost, TickPaidStat = TickPaidStat, TickPaidStatGain = TickPaidStatGain, Stealth = Stealth, StealthFadeSeconds = StealthFadeSeconds, LocksBossSkills = LocksBossSkills, CastHpLoss = CastHpLoss, DurationPerLevel = DurationPerLevel, ControlRatePctPerLevel = ControlRatePctPerLevel, ModifierPerLevel = ModifierPerLevel,
        AttackedReflectGanCotScale = AttackedReflectGanCotScale, AttackedReflectRange = AttackedReflectRange, DamageHalveChancePct = DamageHalveChancePct, OverrideElement = OverrideElement,
        DrainPetPct = DrainPetPct, DrainPetKind = DrainPetKind, DrainPetRestoresMp = DrainPetRestoresMp, AttackedHealChancePct = AttackedHealChancePct, AttackedHealPctMaxHp = AttackedHealPctMaxHp, TickRandomControls = new List<RandomControlDef>(TickRandomControls), TickRandomControlSlots = TickRandomControlSlots, TickRandomControlRatePct = TickRandomControlRatePct, AuraPoisonFlat = AuraPoisonFlat, AuraRadius = AuraRadius, AuraMaxTargets = AuraMaxTargets, PetAttackBonusPct = PetAttackBonusPct,
        AttackerControlKind = AttackerControlKind, AttackerControlRatePct = AttackerControlRatePct, ControlCharges = ControlCharges, DealtDamageReflectFlat = DealtDamageReflectFlat,
        AllyAuraRadius = AllyAuraRadius, AllyAuraStats = new List<StatKey>(AllyAuraStats),
        EnemyAuraRadius = EnemyAuraRadius, EnemyAuraBuff = EnemyAuraBuff?.CloneDefinition(),
        VictimStatPctMods = new List<VictimStatPctDef>(VictimStatPctMods), SkipWhenZero = SkipWhenZero, NoRefresh = NoRefresh,
        EndsWithDance = EndsWithDance, NegateControls = NegateControls, NegateControlsChancePct = NegateControlsChancePct, NegateKnockbackChancePct = NegateKnockbackChancePct,
        ScaledMods = new List<PassiveModDef>(ScaledMods), ScaledModsLevelSkillId = ScaledModsLevelSkillId, ScaledModsLevel = ScaledModsLevel, TagDamageBonus = TagDamageBonus,
        ManaShieldAbsorbBase = ManaShieldAbsorbBase, ManaShieldAbsorbPerLevel = ManaShieldAbsorbPerLevel,
        ManaShieldRatioBase = ManaShieldRatioBase, ManaShieldRatioPerLevel = ManaShieldRatioPerLevel, ManaShieldLevelSkillId = ManaShieldLevelSkillId,
        Modifiers = new List<StatModifier>(Modifiers)
    };
}

public sealed class BuffInstance
{
    public BuffDefinition Def { get; }
    public string SourceEntityId { get; }
    public double Remaining { get; set; }
    public int Stacks { get; set; } = 1;
    public double TickTimer { get; set; }
    /// <summary>Số lần triệt tiêu khống chế còn lại (BuffDefinition.ControlCharges).</summary>
    public int Charges { get; set; }

    public BuffInstance(BuffDefinition def, string sourceEntityId)
    {
        Def = def;
        Charges = def.ControlCharges;
        SourceEntityId = sourceEntityId;
        Remaining = def.Duration;
        TickTimer = def.TickInterval;
    }
}

public sealed class BuffManager
{
    private readonly List<BuffInstance> _buffs = new();
    public IReadOnlyList<BuffInstance> ActiveBuffs => _buffs;

    public void Apply(BuffDefinition def, string sourceEntityId)
    {
        var existing = def.IndependentInstances ? null : _buffs.FirstOrDefault(b => b.Def.Id == def.Id);
        if (existing != null)
        {
            if (!def.StacksShareFirstExpiry) existing.Remaining = Math.Max(existing.Remaining, def.Duration);
            existing.Stacks = Math.Min(def.MaxStacks, existing.Stacks + 1);
            if (def.ControlCharges > 0) existing.Charges = def.ControlCharges;
            return;
        }
        _buffs.Add(new BuffInstance(def, sourceEntityId));
    }

    /// <summary>Bỏ buff cùng Id (nếu có) rồi gắn bản mới: thi triển lại buff tự thân tính lại chỉ số như map gốc.</summary>
    public void Replace(BuffDefinition def, string sourceEntityId)
    {
        _buffs.RemoveAll(b => b.Def.Id == def.Id);
        _buffs.Add(new BuffInstance(def, sourceEntityId));
    }

    public bool Remove(string buffId) => _buffs.RemoveAll(b => b.Def.Id == buffId) > 0;
    /// <summary>Bỏ mọi buff (client dựng lại danh sách từ trạng thái host gửi về).</summary>
    public void Clear() => _buffs.Clear();

    /// <summary>Đang ẩn thân: có buff Stealth đã qua thời gian mờ dần.</summary>
    public bool IsStealthed => _buffs.Any(b => b.Def.Stealth && b.Def.Duration - b.Remaining >= b.Def.StealthFadeSeconds - 1e-9);

    /// <summary>WC3 Wind Walk: tấn công hoặc thi triển kỹ năng thì mất trạng thái (cả buff đi kèm).</summary>
    public bool BreakStealth() => _buffs.RemoveAll(b => b.Def.Stealth) > 0;

    public int Dispel(bool debuffsOnly = true)
    {
        return _buffs.RemoveAll(b => b.Def.Dispellable && (!debuffsOnly || b.Def.IsDebuff));
    }

    public ControlStatus GetActiveControl()
    {
        ControlStatus mask = ControlStatus.None;
        foreach (var b in _buffs) mask |= b.Def.Control;
        return mask;
    }

    public bool CanMove => (GetActiveControl() & (ControlStatus.Stun | ControlStatus.Root | ControlStatus.Knockdown | ControlStatus.Knockback)) == 0;
    public bool CanAttack => (GetActiveControl() & (ControlStatus.Stun | ControlStatus.Knockdown)) == 0;
    public bool CanCast => (GetActiveControl() & (ControlStatus.Stun | ControlStatus.Seal | ControlStatus.Knockdown)) == 0;
    // Hỗn loạn (zze) không cấm đánh/ra chiêu: chỉ ép lệnh "move" ngẫu nhiên mỗi 0,3s (xem ConfuseWander).
    public bool IsConfused => (GetActiveControl() & ControlStatus.Confuse) != 0;
    public bool IsWounded => (GetActiveControl() & ControlStatus.Wounded) != 0;

    public IEnumerable<StatModifier> GetModifiers()
    {
        foreach (var b in _buffs)
        {
            foreach (var m in b.Def.Modifiers)
                yield return m with { Value = m.Value * b.Stacks };
        }
    }

    public void Tick(double dt, Action<BuffInstance>? onTickEffect = null)
    {
        for (int i = _buffs.Count - 1; i >= 0; i--)
        {
            var b = _buffs[i];
            b.Remaining -= dt;
            if (b.Def.TickInterval > 0)
            {
                b.TickTimer -= dt;
                if (b.TickTimer <= 0)
                {
                    b.TickTimer += b.Def.TickInterval;
                    onTickEffect?.Invoke(b);
                }
            }
            if (b.Remaining <= 0) _buffs.RemoveAt(i);
        }
    }
}
