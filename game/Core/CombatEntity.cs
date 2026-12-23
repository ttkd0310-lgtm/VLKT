using System;
using System.Collections.Generic;

namespace VLKT.Core;

public sealed class CombatEntity
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string UnitTypeId { get; set; } = "";
    public string SectId { get; set; } = "";
    public string Branch { get; set; } = "";
    public bool IsPlayer { get; set; }
    public bool IsBoss { get; set; }
    /// <summary>Boss đang Cuồng Bạo (map gốc ability M2Ar), xem <see cref="BossRageRules"/>.</summary>
    public bool Enraged { get; set; }
    /// <summary>Quái Tinh Anh (map gốc zzl / ability Dl9M), xem <see cref="MobEliteRules"/>.</summary>
    public bool IsElite { get; set; }
    public bool IsStaticDummy { get; set; }
    /// <summary>Model riêng của quái sự kiện (nội dung "Mở rộng"); null = theo loại quái.</summary>
    public string? LookModel { get; set; }
    /// <summary>Số người chơi đang tính vào độ khó của quái này; đổi qua <see cref="CoopBalance.SetPartySize"/>.</summary>
    public int PartySize { get; internal set; } = 1;
    public bool IsInternalAttack { get; set; }
    public int Team { get; set; } // 0 = players/allies, 1 = hostile

    /// <summary>Chủ sở hữu (triệu hồi thú); sát thương/EXP quy về chủ.</summary>
    public string OwnerId { get; set; } = "";
    public bool IsSummon { get; set; }
    /// <summary>Loại thú triệu hồi của người chơi (vd. "cuong_thi"); rỗng nếu không phải.</summary>
    public string PetKind { get; set; } = "";
    /// <summary>Thời gian sống còn lại của triệu hồi thú (giây); &lt;=0 khi không phải triệu hồi.</summary>
    public double LifetimeRemaining { get; set; }

    public double X { get; set; }
    public double Z { get; set; }
    /// <summary>Bán kính va chạm (mét) = collision của unit WC3 / 64; anh hùng gốc 32 → 0,5. Dùng cho tầm đánh mép-tới-mép và tách quái.</summary>
    public double CollisionRadius { get; set; } = 0.5;
    public double HomeX { get; set; }
    public double HomeZ { get; set; }
    public double FacingDeg { get; set; } = 270.0;
    public double RespawnSeconds { get; set; } = 12.0;
    public string DropTableId { get; set; } = "drop_train_lv1";

    /// <summary>Thể lực dùng cho Khinh Công: tối đa StaminaMax, hồi 1 điểm mỗi StaminaRegenSeconds.</summary>
    public int Stamina { get; set; } = StaminaMax;
    /// <summary>Thời điểm (giờ combat) hồi điểm thể lực kế tiếp; chỉ có nghĩa khi Stamina &lt; StaminaMax.</summary>
    public double StaminaNextAt { get; set; }
    public const int StaminaMax = 3;
    public const double StaminaRegenSeconds = 3.0;
    /// <summary>Nộ Khí (Minh Giáo Thánh Chiến DyD, mặc định tối đa 10 ô).</summary>
    public int NoKhi { get; set; }
    private int _maxNoKhi = 10;
    /// <summary>Ô tụ khí tối đa: gốc 10 cộng yếu quyết (MatTich.NoKhiCapBonus).</summary>
    public int MaxNoKhi { get => _maxNoKhi + MatTich.NoKhiCapBonus; set => _maxNoKhi = value; }
    public void AddNoKhi(int delta) => NoKhi = Math.Clamp(NoKhi + delta, 0, MaxNoKhi);

    public int Level { get; set; } = 1;
    public long Exp { get; set; }
    public int ChuyenSinh { get; set; }
    public int SkillPoints { get; set; } = 1;

    public PotentialStats Potentials { get; set; } = new();
    public CombatStats BaseStats { get; set; } = new();
    public BuffManager Buffs { get; } = new();

    private List<BuffProcRecord>? _pendingBuffProcs;

    /// <summary>Ghi lại buff vừa phát huy tác dụng; CombatWorld phát thành sự kiện trình diễn ở cuối nhịp.</summary>
    public void NoteBuffProc(BuffInstance buff, BuffProcKind kind, string otherEntityId = "")
        => (_pendingBuffProcs ??= new()).Add(new BuffProcRecord(Id, buff.Def.Id, kind, otherEntityId, buff.Charges));

    /// <summary>Lấy và xoá các lần kích hoạt đang chờ; null nếu không có.</summary>
    public List<BuffProcRecord>? TakeBuffProcs()
    {
        var list = _pendingBuffProcs;
        _pendingBuffProcs = null;
        return list is { Count: > 0 } ? list : null;
    }
    public List<StatModifier> ExternalModifiers { get; } = new();
    public Dictionary<string, int> SkillLevels { get; set; } = new();
    public Dictionary<string, double> SkillCooldowns { get; } = new();

    /// <summary>Danh mục kỹ năng để tính bị động và thưởng tag; gán bởi CombatWorld.Register.</summary>
    public IReadOnlyDictionary<string, SkillDefinition>? SkillCatalog { get; set; }
    /// <summary>Cổng sát thương duy nhất cho độc/bẫy/đợt trễ; gán bởi CombatWorld.Register.</summary>
    public CombatDamageSink? DamageSink { get; set; }
    /// <summary>Đang gồng kỹ năng (đồng bộ bởi CombatWorld.Channel để xét miễn khống chế khi gồng).</summary>
    public bool IsChanneling { get; set; }
    /// <summary>Đang múa (YeC2): id kỹ năng và lần thi triển của điệu múa; rỗng / 0 khi không múa.</summary>
    public string DanceSkillId { get; set; } = "";
    public int DanceCastId { get; set; }
    public bool IsDancing => DanceCastId != 0;
    /// <summary>Cửa sổ chuỗi chiêu theo id kỹ năng mở cửa sổ: (mở từ, đến) theo đồng hồ CombatWorld.Time.</summary>
    public Dictionary<string, (double From, double Until)> ComboWindows { get; } = new();
    public bool IsDisplaced { get; internal set; }
    /// <summary>Bậc Mật Tịch (0/1/2 = qL) và tầng phụ Mật Tịch Cao Cấp (0..10 = rl[lk]).</summary>
    public int MatTichTier { get; set; }
    public int MatTichCaoCapLevel { get; set; }
    /// <summary>Yếu quyết đang khảm (W9/uO/qd/qo theo ô kỹ năng) do host đồng bộ từ tiến trình.</summary>
    public MatTichMods MatTich { get; set; } = MatTichMods.None;
    /// <summary>Hệ ngũ hành của Trận Kỳ đặt gần nhất (MGTB Phụ Kỳ Lệnh Dyz[DyL[lk]]).</summary>
    public ElementType? LastZoneElement { get; set; }
    /// <summary>Chế độ test: không tốn nội lực, không hồi chiêu.</summary>
    public bool FreeCasting { get; set; }

    public double CurrentHp { get; set; } = 500;
    public double CurrentMp { get; set; } = 200;
    public double AttackCooldownTimer { get; set; }
    public bool IsAlive => CurrentHp > 0;

    // Animation & action synchronization (host -> clients)
    public string AnimState { get; set; } = "Stand";
    public int ActionSeq { get; set; }
    public double ActionLockTimer { get; set; }
    public double DeathCorpseTimer { get; set; }
    /// <summary>Bất tử (SetUnitInvulnerable của map gốc, công cụ test /god): không nhận sát thương.</summary>
    public bool Invulnerable { get; set; }
    /// <summary>PauseUnit của map gốc: quái đứng yên tại chỗ, không đuổi, không đánh, không ra chiêu, không bị đẩy.</summary>
    public bool Paused { get; set; }
    /// <summary>Thú triệu hồi biến mất khi chủ chết (SummonPetDef.DiesWithOwner).</summary>
    public bool DiesWithOwner { get; set; }
    /// <summary>Mật tịch của chủ lúc triệu hồi (SummonPetDef): hệ số sát thương đòn, độc theo đòn và thời điểm độc sẵn sàng lại.</summary>
    public double PetAttackMult { get; set; } = 1;
    public double PetAttackPoisonScale { get; set; }
    public int PetAttackPoisonTicks { get; set; }
    public double PetAttackPoisonCooldown { get; set; }
    public double PetAttackPoisonReadyAt { get; set; }
    /// <summary>Xác đã bị Phong Ma Tà Chú phong ấn (RemoveUnit): không phong ấn lại cho tới khi hồi sinh.</summary>
    public bool CorpseSealed { get; set; }
    /// <summary>Khung bất tử khi né bằng Khinh Công (giây còn lại): đòn của quái/boss không trúng trong lúc đang nhảy.</summary>
    public double EvadeTimer { get; set; }
    public bool IsEvading => EvadeTimer > 0;
    /// <summary>1 hit hạ quái (công cụ test /god): mọi đòn đánh/kỹ năng trúng quái đều hạ gục ngay.</summary>
    public bool OneHitKill { get; set; }
    /// <summary>Tên kẻ đánh cuối cùng gây sát thương lên thực thể này (hiện ở màn trọng thương).</summary>
    public string LastAttackerName { get; set; } = "";
    /// <summary>Máu ở lần AI quái kiểm trước, để nhận ra quái vừa bị đánh.</summary>
    public double AiLastHp { get; set; } = double.MaxValue;
    /// <summary>Đồng hồ nhịp đi lung tung khi hỗn loạn; âm = không trong hỗn loạn (xem <see cref="ConfuseWander"/>).</summary>
    public double ConfuseWanderTimer { get; set; } = -1;

    public void TriggerAction(string animState, double lockDuration = 0.6)
    {
        AnimState = animState;
        ActionSeq++;
        ActionLockTimer = Math.Max(ActionLockTimer, lockDuration);
    }

    public void FaceTowards(double targetX, double targetZ)
    {
        double dx = targetX - X, dz = targetZ - Z;
        if (dx * dx + dz * dz > 1e-6)
        {
            // WC3 GLB models face +X; R_y(yaw)*(1,0,0) = (cos(yaw), 0, -sin(yaw)) -> yaw = atan2(-dz, dx)
            FacingDeg = Math.Atan2(-dz, dx) * (180.0 / Math.PI);
        }
    }

    public CombatStats GetEffectiveStats()
    {
        var allMods = new List<StatModifier>(ExternalModifiers);
        allMods.AddRange(Buffs.GetModifiers());
        allMods.AddRange(GetPassiveModifiers());
        var rules = SectPotentialRules.For(SectId, Branch);
        int startPot = IsPlayer ? JassCombatCurves.StartingPotential : 0;
        var stats = CombatStats.Compute(BaseStats, Potentials, allMods, rules, startPot);
        // Bị động "mỗi N điểm chỉ số" đọc chỉ số đã tính ở lượt đầu rồi tính lại (nguồn là tiềm năng hoặc sinh/nội lực tối đa).
        var scaled = GetStatScaledPassiveModifiers(stats);
        if (scaled.Count > 0)
        {
            allMods.AddRange(scaled);
            stats = CombatStats.Compute(BaseStats, Potentials, allMods, rules, startPot);
        }
        stats.IsStaticDummy = IsStaticDummy;
        if (PartySize > 1) CoopBalance.Apply(this, stats);
        foreach (var b in Buffs.ActiveBuffs)
            if (b.Def.OverrideElement is { } ovEl) stats.Element = ovEl;
        return stats;
    }

    private List<StatModifier> GetStatScaledPassiveModifiers(CombatStats stats)
    {
        var list = new List<StatModifier>();
        foreach (var (id, lv) in SkillLevels)
        {
            if (lv <= 0 || SkillCatalog == null || !SkillCatalog.TryGetValue(id, out var sk) || !IsPassiveCycleOn(id, sk) || sk.PassiveOnlyWhileChanneling && !IsChanneling) continue;
            foreach (var pm in sk.PassiveMods)
                if (pm.PerStat != null)
                    list.Add(new StatModifier("passive:" + id + ":per", pm.Stat, pm.ValueFor(lv, stats) - pm.At(lv)));
        }
        foreach (var b in Buffs.ActiveBuffs)
        {
            if (b.Def.ScaledMods.Count == 0) continue;
            int lv = b.Def.ScaledModsLevelSkillId.Length > 0 ? SkillLevels.GetValueOrDefault(b.Def.ScaledModsLevelSkillId, 0) : b.Def.ScaledModsLevel;
            foreach (var pm in b.Def.ScaledMods) list.Add(new StatModifier(b.Def.Id, pm.Stat, pm.ValueFor(lv, stats)));
        }
        return list;
    }

    /// <summary>Chỉ số cộng vĩnh viễn từ các kỹ năng bị động đã học, theo cấp.</summary>
    public IEnumerable<StatModifier> GetPassiveModifiers()
    {
        foreach (var m in MatTich.Stats) yield return m;
        // zBA/qZ4p (Minh Giáo Thánh Chiến): Nx[15] > 0 và Nộ Khí ≥ 3 thì E7 (sát thương bạo) +.06 × Nx[15]; dưới 3 thì gỡ.
        if (NoKhi >= 3 && SectId == "minh_giao" && Branch == "thanh_chien" && MatTich.Gate("Nx15") is > 0 and var nx15)
            yield return new StatModifier("km:nx15_no_khi", StatKey.StBaoKichPct, 0.06 * nx15);
        if (SkillCatalog == null) yield break;
        int basePot = IsPlayer ? JassCombatCurves.StartingPotential : 0;
        double effTp = Potentials.ThanPhap + basePot;
        foreach (var (id, lv) in SkillLevels)
        {
            if (lv <= 0 || !SkillCatalog.TryGetValue(id, out var sk) || !IsPassiveCycleOn(id, sk) || sk.PassiveOnlyWhileChanneling && !IsChanneling) continue;
            foreach (var pm in sk.PassiveMods) yield return new StatModifier("passive:" + id, pm.Stat, pm.At(lv));
            if (sk.PassiveThanPhapCritDiv18MinusL)
            {
                int div = Math.Max(1, 18 - lv);
                yield return new StatModifier("passive:" + id + ":tp_crit", StatKey.BaoKich, Math.Floor(effTp / div));
            }
            if (sk.PassiveCaoCapThanPhapToNgoaiCong && MatTichCaoCapLevel > 0)
            {
                double bonus = Math.Floor((0.10 + 0.05 * MatTichCaoCapLevel) * effTp);
                yield return new StatModifier("passive:" + id + ":rl_ngoai", StatKey.NgoaiCong, bonus);
            }
        }
    }

    /// <summary>Hệ số nhân sát thương cho kỹ năng mang tag (vd "loi" từ Lôi Tế).</summary>
    public double GetTagDamageMultiplier(IEnumerable<string> tags)
    {
        double mult = 1.0;
        if (SkillCatalog == null) return mult;
        var tagSet = new HashSet<string>(tags);
        CombatStats? stats = null;
        foreach (var (id, lv) in SkillLevels)
        {
            if (lv <= 0 || !SkillCatalog.TryGetValue(id, out var sk) || sk.TagDamageBonus == null) continue;
            // Bị động có yếu quyết (vd. Lôi Tế uO: +.01 × qo ô 2) dùng bản đã áp mật tịch.
            if (sk.MatTich.Count > 0) sk = MatTichSkillMods.Apply(sk, this, () => Random.Shared.NextDouble() * 100);
            if (!tagSet.Contains(sk.TagDamageBonus.Tag)) continue;
            if (sk.TagDamageBonus.PerStat != null || sk.TagDamageBonus.PerMissingHp) stats ??= GetEffectiveStats();
            double hpFrac = stats != null && stats.MaxHp > 0 ? CurrentHp / stats.MaxHp : 1;
            mult += sk.TagDamageBonus.ValueFor(lv, stats, hpFrac);
        }
        foreach (var b in Buffs.ActiveBuffs)
        {
            if (b.Def.TagDamageBonus is not { } tb || !tagSet.Contains(tb.Tag)) continue;
            stats ??= GetEffectiveStats();
            double hpFrac = stats.MaxHp > 0 ? CurrentHp / stats.MaxHp : 1;
            mult += tb.ValueFor(b.Def.ScaledModsLevel, stats, hpFrac);
        }
        return mult;
    }

    public int SkillPointCostFor(SkillDefinition skill) =>
        SkillPointRules.CostFrom(skill, SkillLevels.GetValueOrDefault(skill.Id, 0));

    public bool CanLearnSkill(SkillDefinition skill, out string reason)
    {
        if (skill.IsMatTich)
        {
            reason = "Kỹ năng Mật Tịch mở khóa qua tu luyện Mật Tịch (Y) đạt cấp 10 hoặc trang bị Mật Tịch.";
            return false;
        }
        int cur = SkillLevels.GetValueOrDefault(skill.Id, 0);
        if (cur >= skill.MaxLevel) { reason = "Kỹ năng đã đạt cấp tối đa."; return false; }
        int needCs = skill.RequiredChuyenSinh > 0 ? skill.RequiredChuyenSinh : (skill.IsTranPhai ? 4 : 0);
        if (ChuyenSinh < needCs)
        {
            reason = skill.IsTranPhai ? "Kỹ năng Trấn Phái yêu cầu Chuyển Sinh 4." : $"Cần Chuyển Sinh {needCs}.";
            return false;
        }
        if (skill.RequiredLevelBase > 0)
        {
            int needLv = skill.RequiredLevelBase + skill.RequiredLevelStep * cur;
            if (Level < needLv) { reason = $"Cần cấp nhân vật {needLv}."; return false; }
        }
        if (!string.IsNullOrEmpty(skill.PrereqSkillId))
        {
            int preLv = SkillLevels.GetValueOrDefault(skill.PrereqSkillId, 0);
            if (preLv < skill.PrereqLevel)
            {
                reason = $"Cần {skill.PrereqSkillId} đạt cấp {skill.PrereqLevel}.";
                return false;
            }
        }
        int cost = SkillPointCostFor(skill);
        if (SkillPoints < cost) { reason = $"Cần {cost} điểm kỹ năng (hiện có {SkillPoints})."; return false; }
        reason = "OK";
        return true;
    }

    public bool TryLearnSkill(SkillDefinition skill, out string reason)
    {
        if (!CanLearnSkill(skill, out reason)) return false;
        int cost = SkillPointCostFor(skill);
        SkillPoints -= cost;
        SkillLevels[skill.Id] = SkillLevels.GetValueOrDefault(skill.Id, 0) + 1;
        return true;
    }

    public PotionState Potions { get; } = new();

    /// <summary>Bộ đếm của các bị động hồi sinh lực theo chu kỳ, theo id kỹ năng.</summary>
    public Dictionary<string, double> PeriodicHealTimers { get; } = new();
    /// <summary>Đồng hồ chu kỳ bị động bật/tắt theo kỹ năng (giây kể từ khi bắt đầu chu kỳ).</summary>
    public Dictionary<string, double> PassiveCycleTimers { get; } = new();
    /// <summary>Túi đồ của người chơi (phía host gắn vào), để chiêu tiêu hao vật phẩm như Bao Tên, Thiên Phật Châu.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Inventory? Inventory { get; set; }
    /// <summary>Cổ Mẫu của người chơi (host gắn từ tiến trình), để chiêu Cổ Sư trừ Cổ.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public CoMauState? CoMau { get; set; }
    /// <summary>Linh Điêu của người chơi (host gắn từ tiến trình). Chỉ có hiệu lực ở nhánh có Linh Điêu (xem ActiveLinhDieu).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public LinhDieuState? LinhDieu { get; set; }
    private string? _linhDieuKey;
    private bool _linhDieuBranch;
    /// <summary>Linh Điêu đang có hiệu lực: đã gắn và nhánh hiện tại có Linh Điêu (JASS GetUnitAbilityLevel(HZyi) &gt; 0).</summary>
    public LinhDieuState? ActiveLinhDieu
    {
        get
        {
            if (LinhDieu == null) return null;
            if (SkillCatalog == null) return LinhDieu;
            string key = SectId + "|" + Branch;
            if (key != _linhDieuKey) { _linhDieuKey = key; _linhDieuBranch = LinhDieuRules.HasLinhDieu(this, SkillCatalog); }
            return _linhDieuBranch ? LinhDieu : null;
        }
    }

    /// <summary>Bị động có chu kỳ (vd. VDB Quân Tử Công: bật 9s trong mỗi 10s) chỉ cộng chỉ số trong phần bật.</summary>
    public bool IsPassiveCycleOn(string id, SkillDefinition sk)
        => sk.PassiveCycle is not { PeriodSeconds: > 0 } c || PassiveCycleTimers.GetValueOrDefault(id, 0) < c.OnSeconds - 1e-9;

    public void Tick(double dt)
    {
        Potions.Tick(this, dt);
        TickPeriodicSelfHeal(dt);
        TickPassiveCycles(dt);
        if (AttackCooldownTimer > 0) AttackCooldownTimer = Math.Max(0, AttackCooldownTimer - dt);
        if (EvadeTimer > 0) EvadeTimer = Math.Max(0, EvadeTimer - dt);
        if (ActionLockTimer > 0)
        {
            ActionLockTimer = Math.Max(0, ActionLockTimer - dt);
            if (ActionLockTimer <= 0 && IsAlive && (AnimState == "Attack" || AnimState == "Spell" || AnimState.StartsWith("Clip:")))
                AnimState = "Stand";
        }
        if (!IsAlive && DeathCorpseTimer > 0)
        {
            DeathCorpseTimer = Math.Max(0, DeathCorpseTimer - dt);
        }
        if (SkillCooldowns.Count > 0) foreach (var k in new List<string>(SkillCooldowns.Keys))
        {
            SkillCooldowns[k] = Math.Max(0, SkillCooldowns[k] - dt);
            if (SkillCooldowns[k] <= 0) SkillCooldowns.Remove(k);
        }
        var pendingCleanse = ControlStatus.None;
        List<BuffInstance>? cleansers = null;
        List<string>? expired = null;
        Buffs.Tick(dt, buff =>
        {
            if (!IsAlive) return;
            var effStats = (buff.Def.FullHealOnTick || buff.Def.TickHeal > 0 || buff.Def.TickHealPctMaxHp > 0 || buff.Def.TickMpPctMaxMp > 0)
                ? GetEffectiveStats() : null;
            if (buff.Def.FullHealOnTick) CurrentHp = effStats!.MaxHp;
            else
            {
                double heal = buff.Def.TickHeal + (buff.Def.TickHealPctMaxHp > 0 ? buff.Def.TickHealPctMaxHp * effStats!.MaxHp : 0);
                if (heal > 0) CurrentHp = Math.Min(effStats!.MaxHp, CurrentHp + heal);
            }
            if (buff.Def.TickMpPctMaxMp > 0)
                CurrentMp = Math.Min(effStats!.MaxMp, CurrentMp + buff.Def.TickMpPctMaxMp * effStats.MaxMp);
            if (buff.Def.TickNoKhiGain != 0) AddNoKhi(buff.Def.TickNoKhiGain);
            if (buff.Def.DrainPetPct > 0 || buff.Def.AuraPoisonFlat > 0) DamageSink?.OnBuffTick?.Invoke(this, buff);
            if (buff.Def.TickMpCost > 0)
            {
                if (CurrentMp > buff.Def.TickMpCost)
                {
                    CurrentMp -= buff.Def.TickMpCost;
                    if (buff.Def.TickPaidStat is { } ps)
                    {
                        int i = buff.Def.Modifiers.FindIndex(m => m.Stat == ps);
                        if (i >= 0) buff.Def.Modifiers[i] = buff.Def.Modifiers[i] with { Value = buff.Def.Modifiers[i].Value + buff.Def.TickPaidStatGain };
                        else buff.Def.Modifiers.Add(new StatModifier(buff.Def.Id, ps, buff.Def.TickPaidStatGain));
                    }
                }
                else (expired ??= new()).Add(buff.Def.Id);
            }
            if (buff.Def.CleanseControls != ControlStatus.None
                && (DamageSink?.Roll?.Invoke() ?? Random.Shared.NextDouble()) * 100 <= buff.Def.CleanseChancePct)
            {
                pendingCleanse |= buff.Def.CleanseControls;
                (cleansers ??= new()).Add(buff);
            }
            if (buff.Def.TickDamage > 0 && (!buff.Def.TickNeedsLivingSource || DamageSink?.ResolveEntity?.Invoke(buff.SourceEntityId) is not { IsAlive: false }))
            {
                double tick = buff.Def.TickDamage * (!IsBoss && !IsPlayer ? buff.Def.NonBossTickMult : 1.0);
                if (buff.Def.TickBonusIfBearerBuff.Length > 0 && Buffs.ActiveBuffs.Any(b => b.Def.Id == buff.Def.TickBonusIfBearerBuff))
                    tick *= buff.Def.TickBonusMult;
                // zqi L105739: độc sát nhận vào ×(1 + Dsf).
                if (buff.Def.TickDamageKind == DamageKind.Poison) tick *= 1.0 + GetEffectiveStats().TakeExtraPoisonPct;
                if (DamageSink != null) DamageSink.ApplyDotTick(buff.SourceEntityId, this, tick, buff.Def.Id);
                else CurrentHp = Math.Max(0, CurrentHp - tick);
            }
            if (IsAlive && (buff.Def.TickBearerMpLossPctIfPlayer > 0 || buff.Def.TickSourceHealPctMaxHp > 0 || buff.Def.TickSourceMpPctMaxMp > 0
                || buff.Def.TickRandomControlRatePct > 0))
                DamageSink?.OnBuffTick?.Invoke(this, buff);
        });
        if (expired != null) foreach (var id in expired) Buffs.Remove(id);
        if (NoKhi <= 0)
            foreach (var id in Buffs.ActiveBuffs.Where(b => b.Def.EndsWhenNoKhiZero).Select(b => b.Def.Id).ToList())
                Buffs.Remove(id);
        if (pendingCleanse != ControlStatus.None)
        {
            var removed = Buffs.ActiveBuffs.Where(b => b.Def.IsDebuff && (b.Def.Control & pendingCleanse) != 0).ToList();
            foreach (var b in removed) Buffs.Remove(b.Def.Id);
            // Chỉ báo buff nào thật sự gỡ được khống chế (để vẽ nhịp giải trừ đúng lúc).
            if (cleansers != null)
                foreach (var c in cleansers)
                    if (removed.Any(b => (b.Def.Control & c.Def.CleanseControls) != 0)) NoteBuffProc(c, BuffProcKind.Cleanse);
        }
    }

    private void TickPassiveCycles(double dt)
    {
        if (SkillCatalog == null) return;
        foreach (var (id, lv) in SkillLevels)
        {
            if (lv <= 0 || !SkillCatalog.TryGetValue(id, out var sk) || sk.PassiveCycle is not { PeriodSeconds: > 0 } c) continue;
            double t = PassiveCycleTimers.GetValueOrDefault(id, 0) + dt;
            while (t >= c.PeriodSeconds - 1e-9) t -= c.PeriodSeconds;
            PassiveCycleTimers[id] = t;
        }
    }

    private void TickPeriodicSelfHeal(double dt)
    {
        if (SkillCatalog == null) return;
        foreach (var (id, lv) in SkillLevels)
        {
            if (lv <= 0 || !SkillCatalog.TryGetValue(id, out var sk) || sk.PeriodicSelfHeal == null) continue;
            if (sk.MatTich.Count > 0) sk = MatTichSkillMods.Apply(sk, this, () => Random.Shared.NextDouble() * 100);
            var ph = sk.PeriodicSelfHeal!;
            double interval = ph.IntervalAt(lv);
            if (interval <= 0) continue;
            double t = PeriodicHealTimers.GetValueOrDefault(id, 0) + dt;
            if (t >= interval - 1e-9)
            {
                t -= interval;
                if (IsAlive)
                {
                    double max = GetEffectiveStats().MaxHp;
                    double pct = ph.LinhDieuElement is { } le && ActiveLinhDieu?.ElementType == le ? ph.LinhDieuHealPctMaxHp : ph.HealPctMaxHp;
                    CurrentHp = Math.Min(max, CurrentHp + pct * max);
                    if (ph.MpPctMaxMp > 0)
                    {
                        double maxMp = GetEffectiveStats().MaxMp;
                        CurrentMp = Math.Min(maxMp, CurrentMp + ph.MpPctMaxMp * maxMp);
                    }
                }
            }
            PeriodicHealTimers[id] = t;
        }
    }
}
