using System;
using System.Collections.Generic;

namespace VLKT.Core;

public enum ElementType
{
    VoHe = 0,
    Kim = 1,
    Moc = 2,
    Thuy = 3,
    Hoa = 4,
    Tho = 5,
    AmHe = 6,
    QuangHe = 7
}

public enum DamageKind
{
    Physical, // Ngoại công
    Internal, // Nội công
    Poison    // Độc sát
}

public enum StatKey
{
    MaxHp, MaxMp,
    NgoaiCong, NoiKich,
    NgoaiPhong, NoiPhong,
    TangStNgoaiPct, TangStNoiPct,
    GiamStNgoaiPct, GiamStNoiPct,
    PhaDichPct, VoCuPct, GiamStPhaiChiuPct, MienDichPct, HoaGiaiNguHanhPct,
    MpRegenPct, SlowDurationReducePct, RootDurationReducePct, TocChayPct, TocDanhPct,
    TocDanh, TocChay,
    TrietTieuNgoaiPct, TrietTieuNoiPct,
    BaoKich, PhongThuBaoKich, StBaoKichPct, GiamStBaoKichPct, BoQuaPhongThuBaoKichPct,
    NeTranh, ChinhXac, BoQuaNeTranhPct,
    DocSat, TiLeDocSatPct, KhangDocPct,
    HieuLucThuocPct, TocDoXuatChieuPct, TiLePhatDongPhuPct,
    MayMan,
    SucManh, NoiCong, ThanPhap, GanCot,
    MaxHpPct, MaxMpPct,
    ExpBonusPct, HpRegenPer5s, MpRegenPer5s,
    AttackBuffDurationPct, DefenseBuffDurationPct,
    WoundDurationReducePct, KnockbackResistPct,
    HpPerGanCotBonus, NgoaiDmgPer150SucManhPct, NoiDmgPer150NoiCongPct,
    // Phần % nhân lên chỉ số thô (map gốc: Oc, Od, On, Bj).
    NeTranhPct, ChinhXacPct, BaoKichPct, PhongThuBaoKichPct,
    // Giảm thời gian khống chế còn thiếu (EB, wE, wB) và giảm chung OH.
    StunDurationReducePct, SealDurationReducePct, ConfuseDurationReducePct, ControlDurationReducePct,
    // Giảm tỉ lệ khống chế từng loại (wl, wF, wc, wm, wd, wO) và chung Xz.
    WoundRateReducePct, SlowRateReducePct, RootRateReducePct, StunRateReducePct, SealRateReducePct, ConfuseRateReducePct,
    ControlRateReducePct,
    // Miễn khống chế thang 0–100: mọi loại fT, chậm MW, điểm huyệt aW, hỗn loạn WH.
    ControlImmunePct, SlowImmunePct, SealImmunePct, ConfuseImmunePct,
    // Giải mã thêm từ JASS: Oz (85), DtJ (93), Og (56), OF (57), TO (55), rX (54), DPZ (35), Dtc (30).
    HpRegenPct, ReflectDamagePct, TakeExtraNgoaiPct, TakeExtraNoiPct, ReduceNgoaiDmgOutPct, ReduceNoiDmgOutPct,
    CritCapBonus, DodgeCapBonus,
    DamageAmplificationPct, TrapSpeedPct,
    // zqd L105876 DIB/DIO: xác suất (0–100) giảm một phần sát thương nhận vào; L105919 chia sát thương nhận vào (Kim Cang Bất Hoại).
    BlockChancePct, BlockPct, DamageTakenDivPct,
    // zqi L105740 DsW: giảm sát thương độc nhận vào, ×(1 − DsW), trần 0,99.
    PoisonTakenReducePct,
    // Dsf (58): chịu thêm sát thương độc (phân số), zqi L105739.
    TakeExtraPoisonPct,
    // DI9 (yếu quyết TYVT ô 6): rút ngắn thời gian gây sát thương của vũ đạo, F9 × (1 − giá trị).
    DanceTimeReducePct,
    // GN (124): sát thương thuộc tính âm — hệ số đánh quái Âm hệ, zqi: max(GN, .5) với Ngũ Hành, max(GN, .1) với Vô hệ.
    AmDamagePct,
    /// <summary>JASS Xg: hiệu ứng đặc biệt bộ trang bị môn phái (Ca[B2]), 1 khi đang mặc.</summary>
    SectGearSpecial,
    /// <summary>JASS XF: lực tấn công chiêu môn phái riêng (Cr[B2]) tăng, .15 mỗi món.</summary>
    SectGearSkillBoost,
    /// <summary>JASS Xl: 15% đòn đánh ×(1 + giá trị).</summary>
    ProcDamageBonusPct,
    SongTimeReducePct,
    /// <summary>JASS U7 (Kinh Mạch Đới 3 Thiên Tông, .05/tầng): z8U có 10% nhân phần công kích ngoại công ×(1 + giá trị).</summary>
    NgoaiCongProcPct,
    /// <summary>JASS DZ0 (Kinh Mạch Xung 3 Thương Khúc, .05/tầng): z8y có 10% nhân phần công kích nội công ×(1 + giá trị).</summary>
    NoiCongProcPct
}

public sealed record StatModifier(string Source, StatKey Stat, double Value, bool IsPercent = false);

public sealed class PotentialStats
{
    public int SucManh { get; set; }
    public int NoiCong { get; set; }
    public int ThanPhap { get; set; }
    public int GanCot { get; set; }
    public int UnspentPoints { get; set; }

    /// <summary>Tổng điểm tiềm năng đã nhận (map gốc: qJ + S84 — cấp, chuyển sinh, Bánh Ít Bát Bảo, Hóa Cảnh).</summary>
    public int TotalEarned => UnspentPoints + SucManh + NoiCong + ThanPhap + GanCot;

    /// <summary>
    /// Trần điểm cộng vào mỗi thuộc tính (map gốc qt). Mọi nguồn trong JASS đều cộng trần bằng nửa số điểm cho
    /// (cấp +4/+2, chuyển sinh +240/+120, Bánh Ít +40/+20, Hóa Cảnh +130/+65; bắt đầu cấp 1 là 4/2),
    /// nên trần = nửa tổng điểm đã nhận. Chỉ giới hạn điểm tự cộng, không tính điểm sẵn / trang bị / buff.
    /// </summary>
    public int PerStatCap => TotalEarned / 2;

    /// <summary>Chuẩn hóa mã lệnh ("-sm", "SM"...) về "sm"/"nc"/"tp"/"gc"; null nếu không phải mã tiềm năng.</summary>
    public static string? NormalizeCode(string statCode)
    {
        string c = (statCode ?? "").Trim().TrimStart('-').ToLowerInvariant();
        return c is "sm" or "nc" or "tp" or "gc" ? c : null;
    }

    public int Allocated(string statCode) => NormalizeCode(statCode) switch
    {
        "sm" => SucManh, "nc" => NoiCong, "tp" => ThanPhap, "gc" => GanCot, _ => 0
    };

    /// <summary>Số điểm còn cộng được vào thuộc tính này trước khi chạm trần.</summary>
    public int RoomFor(string statCode) => Math.Max(0, PerStatCap - Allocated(statCode));

    private static string NameOf(string code) => code switch
    {
        "sm" => "Sức Mạnh", "nc" => "Nội Công", "tp" => "Thân Pháp", _ => "Gân Cốt"
    };

    /// <summary>
    /// Allocate points with VLKT chat command (-sm, -nc, -tp, -gc) or Character UI (B).
    /// Như map gốc zzX/zz1: cần đủ điểm chưa cộng; số cộng bị cắt ở trần mỗi thuộc tính (qt − đã cộng).
    /// </summary>
    public bool TryAllocate(string statCode, int amount, out string message)
    {
        string? code = NormalizeCode(statCode);
        if (code == null) { message = $"Mã tiềm năng không hợp lệ: {statCode}"; return false; }
        if (UnspentPoints <= 0) { message = "Không còn điểm tiềm năng."; return false; }
        if (amount <= 0) { message = "Số điểm phải lớn hơn 0."; return false; }
        if (amount > UnspentPoints) { message = $"Không đủ tiềm năng (còn {UnspentPoints})."; return false; }

        int cap = PerStatCap;
        int room = RoomFor(code);
        if (room <= 0)
        {
            message = $"{NameOf(code)} đã đạt giới hạn {cap} điểm (mỗi thuộc tính tối đa một nửa tổng điểm tiềm năng, mỗi cấp +2).";
            return false;
        }
        int applied = Math.Min(amount, room);
        switch (code)
        {
            case "sm": SucManh += applied; break;
            case "nc": NoiCong += applied; break;
            case "tp": ThanPhap += applied; break;
            default: GanCot += applied; break;
        }
        UnspentPoints -= applied;
        message = applied < amount
            ? $"Chỉ cộng được {applied} điểm vào {NameOf(code)} vì đã chạm giới hạn {cap} điểm (còn {UnspentPoints})."
            : $"Tiềm Năng: còn {UnspentPoints} (đã cộng {applied} vào {NameOf(code)}).";
        return true;
    }
}

public sealed class CombatStats
{
    public double MaxHp { get; set; } = 500;
    public double MaxMp { get; set; } = 200;
    public double NgoaiCong { get; set; } = 50;
    public double NoiKich { get; set; } = 50;
    public double NgoaiPhong { get; set; } = 10;
    public double NoiPhong { get; set; } = 10;

    public double TangStNgoaiPct { get; set; }
    public double TangStNoiPct { get; set; }
    public double GiamStNgoaiPct { get; set; }
    public double GiamStNoiPct { get; set; }

    public double TrapSpeedPct { get; set; }
    public double DamageAmplificationPct { get; set; }
    public double BlockChancePct { get; set; }
    public double BlockPct { get; set; }
    public double DamageTakenDivPct { get; set; }
    public double PoisonTakenReducePct { get; set; }
    /// <summary>Dsf (58): độc sát nhận vào ×(1 + giá trị).</summary>
    public double TakeExtraPoisonPct { get; set; }
    /// <summary>DI9: thời gian gây sát thương của vũ đạo × (1 − giá trị).</summary>
    public double DanceTimeReducePct { get; set; }
    public double SongTimeReducePct { get; set; }
    public double PhaDichPct { get; set; }
    public double VoCuPct { get; set; }
    public double GiamStPhaiChiuPct { get; set; }
    /// <summary>Miễn dịch sát thương (chỉ số Ab của map gốc): sát thương nhận × (1 − min(giá trị, 0,999)).</summary>
    public double MienDichPct { get; set; }
    /// <summary>Hóa giải sát thương ngũ hành: sát thương có hệ nhận × (1 − giá trị); sát thương Quang không bị ảnh hưởng.</summary>
    public double HoaGiaiNguHanhPct { get; set; }
    /// <summary>Tỉ lệ hồi nội lực cộng thêm: lượng hồi × (1 + giá trị).</summary>
    public double MpRegenPct { get; set; }
    /// <summary>Tỉ lệ hồi sinh lực cộng thêm (Oz): lượng hồi × (1 + giá trị).</summary>
    public double HpRegenPct { get; set; }
    /// <summary>Phản đòn sát thương kỹ năng (DtJ = 93): phản lại kẻ đánh × giá trị.</summary>
    public double ReflectDamagePct { get; set; }
    /// <summary>Chịu thêm sát thương ngoại / nội % (Og = 56, OF = 57).</summary>
    public double TakeExtraNgoaiPct { get; set; }
    public double TakeExtraNoiPct { get; set; }
    /// <summary>Giảm % lực tấn công ngoại / nội gây ra (TO = 55, rX = 54).</summary>
    public double ReduceNgoaiDmgOutPct { get; set; }
    public double ReduceNoiDmgOutPct { get; set; }
    /// <summary>Giảm thời gian bị làm chậm: thời gian ÷ (1 + giá trị).</summary>
    public double SlowDurationReducePct { get; set; }
    /// <summary>Giảm thời gian bị tê liệt (bất động): thời gian ÷ (1 + giá trị).</summary>
    public double RootDurationReducePct { get; set; }

    /// <summary>Tốc đánh Bf của anh hùng (map gốc z8X): hồi chiêu đánh = R2I(500 − Bf) × 0,005 giây, Bf ≤ 400.</summary>
    public double TocDanh { get; set; }
    /// <summary>Hồi chiêu đánh gốc của quái (theo unit-type); 0 = anh hùng, dùng Bf.</summary>
    public double BaseAttackCooldown { get; set; }
    /// <summary>Tổng tăng tốc đánh % (vd. Cuồng Bạo boss) đã áp.</summary>
    public double AttackSpeedPct { get; set; }
    // Max 522 unmounted, 840 mounted (640 for Duong Mon without Ky Thuat)
    public double TocChay { get; set; } = 320;
    public bool IsMounted { get; set; }
    public bool IsDuongMonMountedWithoutKyThuat { get; set; }

    public double TrietTieuNgoaiPct { get; set; } // capped at 0.40
    public double TrietTieuNoiPct { get; set; }   // capped at 0.40

    // Bạo / né / chính xác ở thang thô của map gốc (ES, E8, ED, E6); tỉ lệ ra % qua JassCombatCurves.
    public double BaoKich { get; set; }
    public double BaoKichPct { get; set; }
    public double PhongThuBaoKich { get; set; }
    public double PhongThuBaoKichPct { get; set; }
    public double StBaoKichPct { get; set; } = 1.50;
    public double GiamStBaoKichPct { get; set; }
    public double BoQuaPhongThuBaoKichPct { get; set; }
    /// <summary>Nâng trần bạo DPZ (thang 0–100).</summary>
    public double CritCapBonus { get; set; }

    public double NeTranh { get; set; }
    public double NeTranhPct { get; set; }
    public double ChinhXac { get; set; }
    public double ChinhXacPct { get; set; }
    /// <summary>wg của map gốc (thang 0–100), đọc ở bên bị đánh: trúng thì đòn đó không bị né.</summary>
    public double BoQuaNeTranhPct { get; set; }
    internal bool IsStaticDummy { get; set; }

    /// <summary>Tiềm năng hiệu lực (điểm cộng + trang bị/buff + điểm khởi đầu), map gốc: khóa `BI`/`BO`/`BH`/`BN` qua z8o.</summary>
    public double SucManhTotal { get; set; }
    public double NoiCongTotal { get; set; }
    public double ThanPhapTotal { get; set; }
    public double GanCotTotal { get; set; }

    /// <summary>Giá trị của một chỉ số dùng làm nguồn cho luật "mỗi N điểm" (tiềm năng hoặc sinh lực/nội lực tối đa).</summary>
    public double SourceValue(StatKey key) => key switch
    {
        StatKey.SucManh => SucManhTotal, StatKey.NoiCong => NoiCongTotal,
        StatKey.ThanPhap => ThanPhapTotal, StatKey.GanCot => GanCotTotal,
        StatKey.MaxHp => MaxHp, StatKey.MaxMp => MaxMp,
        StatKey.NgoaiCong => NgoaiCong, StatKey.NoiKich => NoiKich,
        _ => 0
    };
    /// <summary>Nâng trần né Dtc (thang 0–100).</summary>
    public double DodgeCapBonus { get; set; }

    public double EffectiveNoiCong { get; private set; }
    public double DocSat { get; set; }
    public double TiLeDocSatPct { get; set; }
    public double KhangDocPct { get; set; }

    public double HieuLucThuocPct { get; set; }
    public double TocDoXuatChieuPct { get; set; }
    public double TiLePhatDongPhuPct { get; set; } // capped at 0.80
    public double MayMan { get; set; }
    public double ExpBonusPct { get; set; }
    public double AmDamagePct { get; set; }
    public double SectGearSpecial { get; set; }
    public double SectGearSkillBoost { get; set; }
    public double ProcDamageBonusPct { get; set; }
    public double NgoaiCongProcPct { get; set; }
    public double NoiCongProcPct { get; set; }
    public double HpRegenPer5s { get; set; }
    public double MpRegenPer5s { get; set; }
    public double AttackBuffDurationPct { get; set; }
    public double DefenseBuffDurationPct { get; set; }
    public double WoundDurationReducePct { get; set; }
    public double KnockbackResistPct { get; set; }

    // Kháng khống chế (zzQ/zzj/zz5/zzT/zzh/zzs). Giảm thời gian/tỉ lệ dạng phân số: chia cho (1 + tổng).
    public double StunDurationReducePct { get; set; }
    public double SealDurationReducePct { get; set; }
    public double ConfuseDurationReducePct { get; set; }
    public double ControlDurationReducePct { get; set; }
    public double WoundRateReducePct { get; set; }
    public double SlowRateReducePct { get; set; }
    public double RootRateReducePct { get; set; }
    public double StunRateReducePct { get; set; }
    public double SealRateReducePct { get; set; }
    public double ConfuseRateReducePct { get; set; }
    public double ControlRateReducePct { get; set; }
    public double ControlImmunePct { get; set; }
    public double SlowImmunePct { get; set; }
    public double SealImmunePct { get; set; }
    public double ConfuseImmunePct { get; set; }

    public ElementType Element { get; set; } = ElementType.VoHe;

    public CombatStats Clone() => (CombatStats)MemberwiseClone();

    /// <summary>Giây giữa hai đòn đánh thường: quái theo hồi chiêu gốc ÷ (1 + tăng tốc), anh hùng theo Bf (z8X).</summary>
    public double AttackCooldownSeconds => BaseAttackCooldown > 0
        ? BaseAttackCooldown / Math.Max(0.1, 1.0 + AttackSpeedPct)
        : JassCombatCurves.HeroAttackCooldown(TocDanh);

    public double EffectiveAttacksPerSecond => 1.0 / AttackCooldownSeconds;

    public double EffectiveMoveSpeed
    {
        get
        {
            double cap = !IsMounted ? 522.0 : (IsDuongMonMountedWithoutKyThuat ? 640.0 : 840.0);
            return Math.Clamp(TocChay, 50.0, cap);
        }
    }

    public double ComputeCastTime(double baseCastTimeSeconds)
    {
        return baseCastTimeSeconds / (1.0 + Math.Max(0.0, TocDoXuatChieuPct));
    }

    public double EffectiveSubSkillProcRate(double baseSkillProcRate)
    {
        return Math.Clamp(baseSkillProcRate + TiLePhatDongPhuPct, 0.0, 0.80);
    }

    public static CombatStats Compute(
        CombatStats baseStats,
        PotentialStats potentials,
        IEnumerable<StatModifier> modifiers,
        IReadOnlyList<PotentialRule>? potentialRules = null,
        int startingPotential = 0)
    {
        var modList = modifiers as IList<StatModifier> ?? new List<StatModifier>(modifiers);

        double bonusSm = 0, bonusNc = 0, bonusTp = 0, bonusGc = 0;
        foreach (var m in modList)
        {
            switch (m.Stat)
            {
                case StatKey.SucManh: bonusSm += m.Value; break;
                case StatKey.NoiCong: bonusNc += m.Value; break;
                case StatKey.ThanPhap: bonusTp += m.Value; break;
                case StatKey.GanCot: bonusGc += m.Value; break;
            }
        }

        // Anh hùng có sẵn startingPotential điểm mỗi tiềm năng (map gốc: 10 lúc tạo nhân vật).
        double effSm = potentials.SucManh + bonusSm + startingPotential;
        double effNc = potentials.NoiCong + bonusNc + startingPotential;
        double effTp = potentials.ThanPhap + bonusTp + startingPotential;
        double effGc = potentials.GanCot + bonusGc + startingPotential;

        var s = new CombatStats
        {
            // Dòng mặc định của z8t / z8k / z8Y / z8Z; chênh theo phái nằm trong potentialRules.
            MaxHp = baseStats.MaxHp + effGc * 30,
            MaxMp = baseStats.MaxMp + effNc * 10,
            NgoaiCong = baseStats.NgoaiCong + effSm * 2,
            NoiKich = baseStats.NoiKich + effNc * 2,
            NgoaiPhong = baseStats.NgoaiPhong,
            NoiPhong = baseStats.NoiPhong,
            TangStNgoaiPct = baseStats.TangStNgoaiPct,
            TangStNoiPct = baseStats.TangStNoiPct,
            GiamStNgoaiPct = baseStats.GiamStNgoaiPct,
            GiamStNoiPct = baseStats.GiamStNoiPct,
            TrapSpeedPct = baseStats.TrapSpeedPct,
            DamageAmplificationPct = baseStats.DamageAmplificationPct,
            BlockChancePct = baseStats.BlockChancePct, BlockPct = baseStats.BlockPct, DamageTakenDivPct = baseStats.DamageTakenDivPct,
            PoisonTakenReducePct = baseStats.PoisonTakenReducePct,
            SongTimeReducePct = baseStats.SongTimeReducePct,
            DanceTimeReducePct = baseStats.DanceTimeReducePct,
            PhaDichPct = baseStats.PhaDichPct,
            VoCuPct = baseStats.VoCuPct,
            GiamStPhaiChiuPct = baseStats.GiamStPhaiChiuPct + 0.01 * Math.Floor(effGc / 24),
            MienDichPct = baseStats.MienDichPct,
            HoaGiaiNguHanhPct = baseStats.HoaGiaiNguHanhPct,
            HpRegenPct = baseStats.HpRegenPct,
            MpRegenPct = baseStats.MpRegenPct,
            SlowDurationReducePct = baseStats.SlowDurationReducePct,
            RootDurationReducePct = baseStats.RootDurationReducePct,
            TocDanh = baseStats.TocDanh + JassCombatCurves.AttackSpeedFromThanPhap(effTp),
            BaseAttackCooldown = baseStats.BaseAttackCooldown,
            TocChay = baseStats.TocChay,
            IsMounted = baseStats.IsMounted,
            IsDuongMonMountedWithoutKyThuat = baseStats.IsDuongMonMountedWithoutKyThuat,
            TrietTieuNgoaiPct = baseStats.TrietTieuNgoaiPct,
            TrietTieuNoiPct = baseStats.TrietTieuNoiPct,
            BaoKich = baseStats.BaoKich,
            BaoKichPct = baseStats.BaoKichPct,
            PhongThuBaoKich = baseStats.PhongThuBaoKich,
            PhongThuBaoKichPct = baseStats.PhongThuBaoKichPct,
            StBaoKichPct = baseStats.StBaoKichPct,
            GiamStBaoKichPct = baseStats.GiamStBaoKichPct,
            BoQuaPhongThuBaoKichPct = baseStats.BoQuaPhongThuBaoKichPct,
            CritCapBonus = baseStats.CritCapBonus,
            NeTranh = baseStats.NeTranh + effTp,
            NeTranhPct = baseStats.NeTranhPct,
            ChinhXac = baseStats.ChinhXac + effTp,
            ChinhXacPct = baseStats.ChinhXacPct,
            BoQuaNeTranhPct = baseStats.BoQuaNeTranhPct,
            DodgeCapBonus = baseStats.DodgeCapBonus,
            EffectiveNoiCong = effNc,
            DocSat = baseStats.DocSat,
            TiLeDocSatPct = baseStats.TiLeDocSatPct,
            KhangDocPct = baseStats.KhangDocPct,
            HieuLucThuocPct = baseStats.HieuLucThuocPct,
            TocDoXuatChieuPct = baseStats.TocDoXuatChieuPct,
            TiLePhatDongPhuPct = baseStats.TiLePhatDongPhuPct,
            MayMan = baseStats.MayMan,
            ExpBonusPct = baseStats.ExpBonusPct,
            AmDamagePct = baseStats.AmDamagePct,
            SectGearSpecial = baseStats.SectGearSpecial,
            SectGearSkillBoost = baseStats.SectGearSkillBoost,
            ProcDamageBonusPct = baseStats.ProcDamageBonusPct,
            NgoaiCongProcPct = baseStats.NgoaiCongProcPct,
            NoiCongProcPct = baseStats.NoiCongProcPct,
            HpRegenPer5s = baseStats.HpRegenPer5s + effSm,
            MpRegenPer5s = baseStats.MpRegenPer5s + effNc * 0.3,
            AttackBuffDurationPct = baseStats.AttackBuffDurationPct,
            DefenseBuffDurationPct = baseStats.DefenseBuffDurationPct,
            WoundDurationReducePct = baseStats.WoundDurationReducePct,
            KnockbackResistPct = baseStats.KnockbackResistPct,
            StunDurationReducePct = baseStats.StunDurationReducePct,
            SealDurationReducePct = baseStats.SealDurationReducePct,
            ConfuseDurationReducePct = baseStats.ConfuseDurationReducePct,
            ControlDurationReducePct = baseStats.ControlDurationReducePct,
            WoundRateReducePct = baseStats.WoundRateReducePct,
            SlowRateReducePct = baseStats.SlowRateReducePct,
            RootRateReducePct = baseStats.RootRateReducePct,
            StunRateReducePct = baseStats.StunRateReducePct,
            SealRateReducePct = baseStats.SealRateReducePct,
            ConfuseRateReducePct = baseStats.ConfuseRateReducePct,
            ControlRateReducePct = baseStats.ControlRateReducePct,
            ControlImmunePct = baseStats.ControlImmunePct,
            SlowImmunePct = baseStats.SlowImmunePct,
            SealImmunePct = baseStats.SealImmunePct,
            ConfuseImmunePct = baseStats.ConfuseImmunePct,
            AttackSpeedPct = baseStats.AttackSpeedPct,
            Element = baseStats.Element
        };
        s.SucManhTotal = effSm; s.NoiCongTotal = effNc; s.ThanPhapTotal = effTp; s.GanCotTotal = effGc;

        double maxHpPct = 0, maxMpPct = 0;
        double hpPerGanCot = 0, ngoaiPer150Sm = 0, noiPer150Nc = 0, tocChayPct = 0, tocDanhPct = 0;

        if (potentialRules is { Count: > 0 })
        {
            // Luật tiềm năng của phái thành chỉ số cộng thêm, tính trên tiềm năng hiệu lực.
            var withRules = new List<StatModifier>(modList);
            foreach (var r in potentialRules)
            {
                double pts = r.Potential switch
                {
                    StatKey.SucManh => effSm, StatKey.NoiCong => effNc,
                    StatKey.ThanPhap => effTp, StatKey.GanCot => effGc, _ => 0
                };
                withRules.Add(new StatModifier("phai", r.Stat, r.ValueFor(pts)));
            }
            modList = withRules;
        }

        foreach (var m in modList)
        {
            switch (m.Stat)
            {
                case StatKey.MaxHp: s.MaxHp += m.Value; break;
                case StatKey.MaxMp: s.MaxMp += m.Value; break;
                case StatKey.NgoaiCong: s.NgoaiCong += m.Value; break;
                case StatKey.NoiKich: s.NoiKich += m.Value; break;
                case StatKey.NgoaiPhong: s.NgoaiPhong += m.Value; break;
                case StatKey.NoiPhong: s.NoiPhong += m.Value; break;
                case StatKey.TangStNgoaiPct: s.TangStNgoaiPct += m.Value; break;
                case StatKey.TangStNoiPct: s.TangStNoiPct += m.Value; break;
                case StatKey.GiamStNgoaiPct: s.GiamStNgoaiPct += m.Value; break;
                case StatKey.GiamStNoiPct: s.GiamStNoiPct += m.Value; break;
                case StatKey.TrapSpeedPct: s.TrapSpeedPct += m.Value; break;
                case StatKey.DamageAmplificationPct: s.DamageAmplificationPct += m.Value; break;
                case StatKey.BlockChancePct: s.BlockChancePct += m.Value; break;
                case StatKey.BlockPct: s.BlockPct += m.Value; break;
                case StatKey.DamageTakenDivPct: s.DamageTakenDivPct += m.Value; break;
                case StatKey.PoisonTakenReducePct: s.PoisonTakenReducePct += m.Value; break;
                case StatKey.TakeExtraPoisonPct: s.TakeExtraPoisonPct += m.Value; break;
                case StatKey.SongTimeReducePct: s.SongTimeReducePct += m.Value; break;
                case StatKey.DanceTimeReducePct: s.DanceTimeReducePct += m.Value; break;
                case StatKey.PhaDichPct: s.PhaDichPct += m.Value; break;
                case StatKey.VoCuPct: s.VoCuPct += m.Value; break;
                case StatKey.GiamStPhaiChiuPct: s.GiamStPhaiChiuPct += m.Value; break;
                case StatKey.MienDichPct: s.MienDichPct += m.Value; break;
                case StatKey.HoaGiaiNguHanhPct: s.HoaGiaiNguHanhPct += m.Value; break;
                case StatKey.MpRegenPct: s.MpRegenPct += m.Value; break;
                case StatKey.HpRegenPct: s.HpRegenPct += m.Value; break;
                case StatKey.ReflectDamagePct: s.ReflectDamagePct += m.Value; break;
                case StatKey.TakeExtraNgoaiPct: s.TakeExtraNgoaiPct += m.Value; break;
                case StatKey.TakeExtraNoiPct: s.TakeExtraNoiPct += m.Value; break;
                case StatKey.ReduceNgoaiDmgOutPct: s.ReduceNgoaiDmgOutPct += m.Value; break;
                case StatKey.ReduceNoiDmgOutPct: s.ReduceNoiDmgOutPct += m.Value; break;
                case StatKey.SlowDurationReducePct: s.SlowDurationReducePct += m.Value; break;
                case StatKey.RootDurationReducePct: s.RootDurationReducePct += m.Value; break;
                case StatKey.TocChayPct: tocChayPct += m.Value; break;
                case StatKey.TocDanhPct: tocDanhPct += m.Value; break;
                case StatKey.TocDanh: s.TocDanh += m.Value; break;
                case StatKey.TocChay: s.TocChay += m.Value; break;
                case StatKey.TrietTieuNgoaiPct: s.TrietTieuNgoaiPct += m.Value; break;
                case StatKey.TrietTieuNoiPct: s.TrietTieuNoiPct += m.Value; break;
                case StatKey.BaoKich: s.BaoKich += m.Value; break;
                case StatKey.PhongThuBaoKich: s.PhongThuBaoKich += m.Value; break;
                case StatKey.StBaoKichPct: s.StBaoKichPct += m.Value; break;
                case StatKey.GiamStBaoKichPct: s.GiamStBaoKichPct += m.Value; break;
                case StatKey.BoQuaPhongThuBaoKichPct: s.BoQuaPhongThuBaoKichPct += m.Value; break;
                case StatKey.NeTranh: s.NeTranh += m.Value; break;
                case StatKey.ChinhXac: s.ChinhXac += m.Value; break;
                case StatKey.BoQuaNeTranhPct: s.BoQuaNeTranhPct += m.Value; break;
                case StatKey.DocSat: s.DocSat += m.Value; break;
                case StatKey.TiLeDocSatPct: s.TiLeDocSatPct += m.Value; break;
                case StatKey.KhangDocPct: s.KhangDocPct += m.Value; break;
                case StatKey.HieuLucThuocPct: s.HieuLucThuocPct += m.Value; break;
                case StatKey.TocDoXuatChieuPct: s.TocDoXuatChieuPct += m.Value; break;
                case StatKey.TiLePhatDongPhuPct: s.TiLePhatDongPhuPct += m.Value; break;
                case StatKey.MayMan: s.MayMan += m.Value; break;
                case StatKey.MaxHpPct: maxHpPct += m.Value; break;
                case StatKey.MaxMpPct: maxMpPct += m.Value; break;
                case StatKey.ExpBonusPct: s.ExpBonusPct += m.Value; break;
                case StatKey.AmDamagePct: s.AmDamagePct += m.Value; break;
                case StatKey.SectGearSpecial: s.SectGearSpecial += m.Value; break;
                case StatKey.SectGearSkillBoost: s.SectGearSkillBoost += m.Value; break;
                case StatKey.ProcDamageBonusPct: s.ProcDamageBonusPct += m.Value; break;
                case StatKey.NgoaiCongProcPct: s.NgoaiCongProcPct += m.Value; break;
                case StatKey.NoiCongProcPct: s.NoiCongProcPct += m.Value; break;
                case StatKey.HpRegenPer5s: s.HpRegenPer5s += m.Value; break;
                case StatKey.MpRegenPer5s: s.MpRegenPer5s += m.Value; break;
                case StatKey.AttackBuffDurationPct: s.AttackBuffDurationPct += m.Value; break;
                case StatKey.DefenseBuffDurationPct: s.DefenseBuffDurationPct += m.Value; break;
                case StatKey.WoundDurationReducePct: s.WoundDurationReducePct += m.Value; break;
                case StatKey.KnockbackResistPct: s.KnockbackResistPct += m.Value; break;
                case StatKey.HpPerGanCotBonus: hpPerGanCot += m.Value; break;
                case StatKey.NgoaiDmgPer150SucManhPct: ngoaiPer150Sm += m.Value; break;
                case StatKey.NoiDmgPer150NoiCongPct: noiPer150Nc += m.Value; break;
                case StatKey.NeTranhPct: s.NeTranhPct += m.Value; break;
                case StatKey.ChinhXacPct: s.ChinhXacPct += m.Value; break;
                case StatKey.BaoKichPct: s.BaoKichPct += m.Value; break;
                case StatKey.PhongThuBaoKichPct: s.PhongThuBaoKichPct += m.Value; break;
                case StatKey.StunDurationReducePct: s.StunDurationReducePct += m.Value; break;
                case StatKey.SealDurationReducePct: s.SealDurationReducePct += m.Value; break;
                case StatKey.ConfuseDurationReducePct: s.ConfuseDurationReducePct += m.Value; break;
                case StatKey.ControlDurationReducePct: s.ControlDurationReducePct += m.Value; break;
                case StatKey.WoundRateReducePct: s.WoundRateReducePct += m.Value; break;
                case StatKey.SlowRateReducePct: s.SlowRateReducePct += m.Value; break;
                case StatKey.RootRateReducePct: s.RootRateReducePct += m.Value; break;
                case StatKey.StunRateReducePct: s.StunRateReducePct += m.Value; break;
                case StatKey.SealRateReducePct: s.SealRateReducePct += m.Value; break;
                case StatKey.ConfuseRateReducePct: s.ConfuseRateReducePct += m.Value; break;
                case StatKey.ControlRateReducePct: s.ControlRateReducePct += m.Value; break;
                case StatKey.ControlImmunePct: s.ControlImmunePct += m.Value; break;
                case StatKey.SlowImmunePct: s.SlowImmunePct += m.Value; break;
                case StatKey.SealImmunePct: s.SealImmunePct += m.Value; break;
                case StatKey.ConfuseImmunePct: s.ConfuseImmunePct += m.Value; break;
                case StatKey.CritCapBonus: s.CritCapBonus += m.Value; break;
                case StatKey.DodgeCapBonus: s.DodgeCapBonus += m.Value; break;
            }
        }

        if (hpPerGanCot > 0) s.MaxHp += effGc * hpPerGanCot;
        if (tocChayPct != 0) s.TocChay *= Math.Max(0.0, 1.0 + tocChayPct);
        if (tocDanhPct != 0)
        {
            s.AttackSpeedPct += tocDanhPct;
            if (s.BaseAttackCooldown <= 0) s.TocDanh *= Math.Max(0.0, 1.0 + tocDanhPct);
        }
        if (ngoaiPer150Sm > 0) s.TangStNgoaiPct += Math.Floor(effSm / 150.0) * ngoaiPer150Sm;
        if (noiPer150Nc > 0) s.TangStNoiPct += Math.Floor(effNc / 150.0) * noiPer150Nc;
        if (maxHpPct > 0) s.MaxHp *= 1.0 + maxHpPct;
        if (maxMpPct > 0) s.MaxMp *= 1.0 + maxMpPct;
        return s;
    }
}
