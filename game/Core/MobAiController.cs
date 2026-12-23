using System;
using System.Collections.Generic;

namespace VLKT.Core;

public enum MobAiState { Idle, Chase, Attack, ReturnHome }

public sealed class MobAiController
{
    public MobAiState State { get; private set; } = MobAiState.Idle;
    public double AggroRange { get; set; } = 10.0;
    public double LeashRange { get; set; } = 22.0;
    /// <summary>Tầm vũ khí (mét, rangeN1/64), tính từ mép va chạm; tầm theo tâm = AttackRange + bán kính hai bên.</summary>
    public double AttackRange { get; set; } = 1.8;

    /// <summary>Bị đánh từ xa thì quái đuổi theo người gần nhất trong bán kính này (giây còn lại tính bằng <see cref="_provokedTimer"/>).</summary>
    public double ProvokedAggroRange { get; set; } = 30.0;
    private double _provokedTimer;
    private readonly Queue<(double x, double z)> _waypoints = new();
    private double _repathTimer;
    private CombatEntity? _target;

    /// <summary>Giây liền quái muốn đi mà gần như không nhích được (kẹt tường, mục tiêu ở bên kia khối chặn).</summary>
    private double _stuckTime;
    /// <summary>Giây liền mỗi bước gần như không nhích (cọ tường): dùng để đổi sang hoạt ảnh đứng.</summary>
    private double _blockedTime;
    /// <summary>Mốc đo tiến độ: vị trí và thời gian đã đi kể từ mốc (bắt cả kiểu đi qua đi lại tại chỗ).</summary>
    private double _anchorX = double.NaN, _anchorZ, _anchorTime;
    /// <summary>Mục tiêu vừa bỏ vì không tới được: tạm không nhắm lại trong <see cref="_unreachableTimer"/> giây.</summary>
    private CombatEntity? _unreachableTarget;
    private double _unreachableTimer;

    /// <summary>Kẹt khi đuổi quá ngần này giây thì bỏ mục tiêu, về nhà (creep WC3 không tới được thì quay về).</summary>
    public const double ChaseGiveUpSeconds = 2.5;
    /// <summary>Kẹt trên đường về quá ngần này giây thì đặt thẳng về chỗ đứng.</summary>
    public const double ReturnHomeStuckSeconds = 3.0;
    /// <summary>Thời gian không nhắm lại mục tiêu vừa bỏ vì không tới được.</summary>
    public const double UnreachableRetargetSeconds = 6.0;

    /// <summary>
    /// Quái đang đuổi / đánh / về nhà: host phải chạy AI tiếp kể cả khi không còn người chơi ở gần,
    /// nếu không quái bị bỏ lại giữa đường, đứng im mà vẫn phát hoạt ảnh đi (đi tại chỗ) và không bao giờ về chỗ cũ.
    /// </summary>
    public bool NeedsTickWithoutPlayers => State != MobAiState.Idle || Swing.IsBusy || Missiles.Any;
    /// <summary>Id thực thể mà quái đang nhắm đánh (chỉ đọc, phục vụ HUD/Auto).</summary>
    public string CurrentTargetId => _target is { IsAlive: true } ? _target.Id : "";

    /// <summary>Chu kỳ đánh thường WC3 (damage point, backswing, đệm tầm) của quái này.</summary>
    public BasicAttackSwing Swing { get; } = new();

    /// <summary>Đạn đánh thường đã bắn, đang bay tới mục tiêu.</summary>
    public MobMissileFlight Missiles { get; } = new();

    private MobAttackDef? _basicAttack;
    /// <summary>Đòn đánh thường của loại quái này (đạn bay, nội công, độc, khống chế); null = đòn cận chiến đơn.</summary>
    public MobAttackDef? BasicAttack
    {
        get => _basicAttack;
        set
        {
            _basicAttack = value;
            if (value == null) return;
            Swing.DamagePoint = value.DamagePoint;
            Swing.Backswing = value.Backswing;
            Swing.RangeBuffer = value.RangeBuffer;
        }
    }

    /// <summary>Về tới nhà thì hồi đầy máu (quái thường); thú triệu hồi của người chơi không hồi.</summary>
    public bool HealOnReturnHome { get; set; } = true;

    /// <summary>Quái được lệnh "tấn công di chuyển" tới chỗ đứng (attack point): gặp kẻ địch dọc đường thì đánh, không bỏ qua như quái về nhà.</summary>
    public bool AttackMovesHome { get; set; }

    /// <summary>Mục tiêu bị chỉ định (vd. Dẫn Hồn Tà Chú): đuổi đánh bất kể tầm phát hiện và không bị kéo về nhà.</summary>
    public CombatEntity? ForcedTarget { get; set; }
    private bool HasForcedTarget => ForcedTarget is { IsAlive: true };

    /// <summary>Bộ kỹ năng của quái (null = chỉ đánh thường).</summary>
    public MobSkillBrain? Skills { get; set; }

    /// <summary>Quái bị đánh thường (sự kiện "bị công kích", map gốc qsjz): boss hẹn lượt ra chiêu nhắm kẻ đánh.</summary>
    public void OnAttackedBy(CombatEntity attacker)
    {
        Skills?.Provoke(attacker);
        // Quái đang rảnh (chưa có mục tiêu sống) quay sang đánh kẻ vừa đánh mình, như creep WC3.
        if ((_target == null || !_target.IsAlive) && attacker.Team != 1) _target = attacker;
    }

    /// <summary>
    /// Quái nhận sát thương từ bất kỳ nguồn nào (map gốc bIfx8 → zqd, nhánh TAUREN): boss bật Cuồng Bạo khi máu ≤ 50%,
    /// và 3% ra lệnh chiêu Điểm nhắm nguồn sát thương. Trả về true khi vừa bật Cuồng Bạo.
    /// </summary>
    public bool OnDamagedBy(CombatEntity mob, CombatEntity? source, Random rng,
        Func<CombatEntity, SkillDefinition, CombatEntity, bool>? tryCast)
    {
        if (!mob.IsBoss || !mob.IsAlive) return false;
        // zqd → z84: kiểm tra khi nhận sát thương, không phải mỗi frame.
        if (double.Hypot(mob.X - mob.HomeX, mob.Z - mob.HomeZ) > 4000.0 / 64
            && rng.NextDouble() <= 0.30)
        {
            System.Diagnostics.Debug.WriteLine($"[z84] {mob.Id} ({mob.X},{mob.Z}) -> ({mob.HomeX},{mob.HomeZ})");
            mob.X = mob.HomeX;
            mob.Z = mob.HomeZ;
            Swing.Cancel();
            _target = null;
            _waypoints.Clear();
            _repathTimer = _provokedTimer = 0;
            State = MobAiState.Idle;
            mob.AnimState = "Stand";
            BossRageRules.OnLeashReset(mob);
            mob.CurrentHp = mob.AiLastHp = mob.GetEffectiveStats().MaxHp;
        }
        if (source != null && source.IsAlive && Skills != null && tryCast != null && mob.Buffs.CanCast
            && rng.NextDouble() * 100.0 <= MobSkillBrain.PointOnDamageChancePct)
            Skills.CastPoint(mob, source, tryCast);
        return BossRageRules.OnBossDamaged(mob);
    }

    public void Update(
        CombatEntity mob,
        IReadOnlyList<CombatEntity> players,
        double dt,
        Random rng,
        Action<CombatEntity, DamageResult>? onHit = null,
        PathingMap? pathing = null,
        Action<CombatEntity, CombatEntity>? onAttacked = null,
        Func<CombatEntity, SkillDefinition, CombatEntity, bool>? tryCast = null,
        Func<CombatEntity, SkillDefinition, CombatEntity, bool>? attackProc = null,
        Action<CombatEntity>? onMissile = null,
        Action<CombatEntity, MobAttackDef>? onEffects = null)
    {
        if (!mob.IsAlive) { Missiles.Clear(); return; } // kẻ bắn chết thì đạn đang bay không gây sát thương (VjQ)
        if (mob.IsStaticDummy) return;
        if (mob.Paused) { Swing.Cancel(); return; }
        if (Missiles.Any)
            foreach (var struck in Missiles.Advance(mob, BasicAttack?.MissileSpeed ?? 0, dt, t => Contains(players, t)))
                LandBasicAttack(mob, struck, rng, onHit, onEffects);
        // Map gốc ra lệnh kỹ năng boss cả khi bị trói chân hay không di chuyển được; chỉ khống chế cấm chiêu mới chặn.
        if (Skills != null && tryCast != null && mob.Buffs.CanCast) Skills.Tick(mob, dt, tryCast);
        if (mob.IsDisplaced || mob.BaseStats.TocChay <= 0) { Swing.Cancel(); return; }
        if (UpdateConfused(mob, dt, rng, pathing)) return;

        // Bị trúng đòn (máu giảm so với lần kiểm trước) thì nổi giận và mở rộng tầm phát hiện một lúc
        if (mob.AiLastHp != double.MaxValue && mob.CurrentHp < mob.AiLastHp - 0.01) _provokedTimer = 8.0;
        mob.AiLastHp = mob.CurrentHp;
        if (_provokedTimer > 0) _provokedTimer = Math.Max(0, _provokedTimer - dt);
        double aggro = _provokedTimer > 0 ? Math.Max(AggroRange, ProvokedAggroRange) : AggroRange;

        if (_repathTimer > 0) _repathTimer = Math.Max(0, _repathTimer - dt);
        if (_unreachableTimer > 0 && (_unreachableTimer -= dt) <= 0) _unreachableTarget = null;

        // 1. Đòn đang vung: chờ damage point rồi gây sát thương; quái đứng yên tới hết backswing.
        if (Swing.Target is { } swingTarget)
        {
            var hit = Swing.Advance(mob, dt, ReachTo(mob, swingTarget));
            if (hit != null) ReleaseBasicAttack(mob, hit, rng, onHit, onMissile, onEffects);
        }
        else if (Swing.IsBusy)
        {
            Swing.Advance(mob, dt, 0);
        }

        bool canMove = mob.Buffs.CanMove;
        double distHome = double.Hypot(mob.X - mob.HomeX, mob.Z - mob.HomeZ);
        if (!mob.IsBoss && !HasForcedTarget && !AttackMovesHome && distHome > LeashRange && !Swing.IsWindingUp && State != MobAiState.ReturnHome)
        {
            State = MobAiState.ReturnHome;
            _target = null;
            ResetStuck();
        }

        if (State == MobAiState.ReturnHome && (HasForcedTarget || AttackMovesHome && PickTarget(mob, players, aggro) != null)) State = MobAiState.Idle;
        if (State == MobAiState.ReturnHome)
        {
            Swing.Cancel();
            if (!canMove) return;
            MoveTowards(mob, mob.HomeX, mob.HomeZ, dt, pathing);
            // Kẹt không về được (đường về bị chặn, A* không tìm ra): đặt thẳng về chỗ đứng thay vì đi tại chỗ mãi.
            if (_stuckTime >= ReturnHomeStuckSeconds)
            {
                mob.X = mob.HomeX;
                mob.Z = mob.HomeZ;
            }
            if (double.Hypot(mob.X - mob.HomeX, mob.Z - mob.HomeZ) < HomeArrivalTolerance(mob))
            {
                ResetStuck();
                if (HealOnReturnHome) mob.CurrentHp = mob.GetEffectiveStats().MaxHp;
                BossRageRules.OnLeashReset(mob);
                _waypoints.Clear();
                State = MobAiState.Idle;
                if (mob.ActionLockTimer <= 0) mob.AnimState = "Stand";
            }
            return;
        }

        var target = PickTarget(mob, players, aggro);
        if (target == null)
        {
            Swing.Cancel();
            State = distHome > HomeArrivalTolerance(mob) + 0.4 ? MobAiState.ReturnHome : MobAiState.Idle;
            if (State == MobAiState.Idle)
            {
                _waypoints.Clear();
                if (mob.ActionLockTimer <= 0) mob.AnimState = "Stand";
            }
            return;
        }

        double dist = BasicAttackSwing.Distance(mob, target);
        double reach = ReachTo(mob, target);
        if (Swing.IsWindingUp) { State = MobAiState.Attack; return; }

        if (dist <= reach)
        {
            State = MobAiState.Attack;
            _waypoints.Clear();
            ResetStuck();
            if (Swing.IsBusy) return; // đang thu đòn (backswing)
            mob.FaceTowards(target.X, target.Z);
            if (mob.AttackCooldownTimer <= 0 && mob.Buffs.CanAttack)
            {
                BeginBasicAttack(mob, target, rng, onAttacked, attackProc);
                // Bước nhỏ hơn damage point thì đòn chưa trúng; dt lớn (máy chậm) xử lý luôn trong tick này.
                var hit = Swing.Advance(mob, dt, reach);
                if (hit != null) ReleaseBasicAttack(mob, hit, rng, onHit, onMissile, onEffects);
            }
            else if (mob.ActionLockTimer <= 0)
            {
                mob.AnimState = "Stand";
            }
            return;
        }

        // Mục tiêu rời tầm: bỏ backswing, đuổi theo (AI WC3 ra lệnh đánh mới, cắt hoạt ảnh thu đòn).
        Swing.SkipBackswing();
        if ((dist <= aggro * 1.4 || HasForcedTarget) && canMove)
        {
            State = MobAiState.Chase;
            if (mob.AnimState == "Attack") mob.ActionLockTimer = 0;
            MoveTowards(mob, target.X, target.Z, dt, pathing);
            if (_stuckTime >= ChaseGiveUpSeconds && !HasForcedTarget)
            {
                // Mục tiêu ở chỗ không tới được (bên kia tường thành, trên vách): bỏ, về nhà, tạm không nhắm lại.
                _unreachableTarget = target;
                _unreachableTimer = UnreachableRetargetSeconds;
                _target = null;
                _waypoints.Clear();
                ResetStuck();
                State = MobAiState.ReturnHome;
            }
        }
        else if (mob.ActionLockTimer <= 0)
        {
            mob.AnimState = "Stand";
        }
    }

    /// <summary>
    /// Ngưỡng coi là đã về nhà: tách va chạm giữ các quái chung một chỗ đứng cách nhau ~2 bán kính,
    /// nên ngưỡng phải rộng hơn thế, nếu không quái bị đẩy ra sẽ đi về mãi không tới.
    /// </summary>
    private static double HomeArrivalTolerance(CombatEntity mob) => Math.Max(0.6, mob.CollisionRadius * 2.5);

    /// <summary>Tầm đánh theo tâm: tầm vũ khí (rangeN1) cộng bán kính va chạm hai bên, như WC3 đo từ mép tới mép.</summary>
    private double ReachTo(CombatEntity mob, CombatEntity target)
        => AttackRange + mob.CollisionRadius + target.CollisionRadius;

    /// <summary>
    /// Giữ mục tiêu đang đánh (WC3 không đổi mục tiêu mỗi khung hình); chỉ chọn người gần nhất khi mục tiêu cũ
    /// chết, đổi phe hoặc chạy quá xa (1,4 × tầm phát hiện). Mục tiêu mới phải nằm trong tầm phát hiện.
    /// </summary>
    private CombatEntity? PickTarget(CombatEntity mob, IReadOnlyList<CombatEntity> players, double aggro)
    {
        if (ForcedTarget is { IsAlive: true } forced && forced.Team != mob.Team) return _target = forced;
        if (_target != null && _target.IsAlive && _target.Team != mob.Team && !_target.Buffs.IsStealthed && Contains(players, _target)
            && BasicAttackSwing.Distance(mob, _target) <= aggro * 1.4)
            return _target;

        _target = null;
        double bestDist = double.MaxValue;
        foreach (var p in players)
        {
            if (!p.IsAlive || p.Team == mob.Team || p.Buffs.IsStealthed) continue;
            if (ReferenceEquals(p, _unreachableTarget)) continue;
            double d = BasicAttackSwing.Distance(mob, p);
            if (d < bestDist) { bestDist = d; _target = p; }
        }
        if (_target != null && bestDist > aggro) _target = null;
        return _target;
    }

    private static bool Contains(IReadOnlyList<CombatEntity> list, CombatEntity e)
    {
        for (int i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], e)) return true;
        return false;
    }

    /// <summary>
    /// Bắt đầu vung: đặt hồi đòn, phát hoạt ảnh. Sự kiện "bị công kích" (EVENT_PLAYER_UNIT_ATTACKED) của WC3 bắn lúc
    /// bắt đầu vung, nên boss hẹn chiêu, đòn kèm theo (attackProc) và phản ứng của người bị đánh chạy ở đây.
    /// </summary>
    private void BeginBasicAttack(CombatEntity mob, CombatEntity target, Random rng,
        Action<CombatEntity, CombatEntity>? onAttacked,
        Func<CombatEntity, SkillDefinition, CombatEntity, bool>? attackProc)
    {
        Swing.Begin(mob, target, mob.GetEffectiveStats());
        Skills?.Provoke(target);
        if (attackProc != null) Skills?.OnSwing(mob, target, attackProc);
        if (onAttacked != null) onAttacked(mob, target);
        else AttackedReactionRules.OnAttacked(mob, target, rng);
    }

    /// <summary>Tới damage point: cận chiến trúng ngay, đánh xa thì bắn đạn đuổi mục tiêu.</summary>
    private void ReleaseBasicAttack(CombatEntity mob, CombatEntity target, Random rng, Action<CombatEntity, DamageResult>? onHit,
        Action<CombatEntity>? onMissile, Action<CombatEntity, MobAttackDef>? onEffects)
    {
        if (BasicAttack is not { IsRanged: true }) { LandBasicAttack(mob, target, rng, onHit, onEffects); return; }
        Missiles.Launch(mob, target);
        onMissile?.Invoke(target);
    }

    /// <summary>
    /// Đòn chạm mục tiêu: lăn sát thương đánh thường và trừ máu. Quái nội công của map gốc (hhhs) đánh hai phần riêng:
    /// vật lý theo công gốc còn 10, cộng đòn nội công InternalScale × công nội (hoặc độc, xem onEffects).
    /// </summary>
    private void LandBasicAttack(CombatEntity mob, CombatEntity target, Random rng,
        Action<CombatEntity, DamageResult>? onHit, Action<CombatEntity, MobAttackDef>? onEffects)
    {
        if (target.IsEvading || !target.IsAlive) return; // đang né bằng Khinh Công: đòn đánh thường của quái trượt
        var def = BasicAttack;
        bool split = def is { SplitsInternal: true };
        var res = RollBasicHit(mob, target, mob.IsInternalAttack && !split ? DamageKind.Internal : DamageKind.Physical, 1.0, rng);
        if (def is { InternalScale: > 0 })
        {
            var inner = RollBasicHit(mob, target, DamageKind.Internal, def.InternalScale, rng);
            res = res with { FinalDamage = res.FinalDamage + inner.FinalDamage, IsCrit = res.IsCrit || inner.IsCrit, IsDodged = res.IsDodged && inner.IsDodged };
        }
        if (!target.IsAlive) BossRageRules.OnKilledHero(mob);
        onHit?.Invoke(target, res);
        if (def is { HasOnHitEffects: true } && target.IsAlive) onEffects?.Invoke(target, def);
    }

    /// <summary>Một phần sát thương của đòn đánh thường: lăn bạo / né / chặn riêng rồi trừ máu.</summary>
    private static DamageResult RollBasicHit(CombatEntity mob, CombatEntity target, DamageKind kind, double scale, Random rng)
    {
        var st = mob.GetEffectiveStats();
        var tst = target.GetEffectiveStats();
        var res = DamageCalculator.Calculate(
            st, tst, kind,
            0, scale, target.Buffs.IsWounded, rng.NextDouble(), rng.NextDouble(),
            ignoreDodgeRoll: tst.BoQuaNeTranhPct > 0 ? rng.NextDouble() : 1.0,
            blockRoll: tst.BlockChancePct > 0 ? rng.NextDouble() : 1.0,
            procDamageRoll: st.ProcDamageBonusPct > 0 ? rng.NextDouble() : 1.0);
        if (res.IsDodged || target.Invulnerable) return res;
        double dealt = DamageNegateRules.Apply(target, res.FinalDamage, rng);
        target.CurrentHp = Math.Max(0, target.CurrentHp - Math.Max(0, ManaShieldRules.Apply(target, dealt)));
        target.LastAttackerName = mob.Name;
        return res;
    }

    /// <summary>Hỗn loạn: bỏ đòn/mục tiêu, đi tới điểm ngẫu nhiên đổi mỗi 0,3s (zze). Trả true nếu đang hỗn loạn.</summary>
    private bool UpdateConfused(CombatEntity mob, double dt, Random rng, PathingMap? pathing)
    {
        var step = ConfuseWander.Tick(mob, dt, rng, out double wx, out double wz);
        if (step == ConfuseWanderStep.None) return false;
        if (step == ConfuseWanderStep.Started)
        {
            Swing.Cancel();
            _target = null;
            _waypoints.Clear();
            _confuseDest = null;
            if (mob.ActionLockTimer <= 0) mob.AnimState = "Stand";
            return true;
        }
        if (step == ConfuseWanderStep.NewPoint)
        {
            _confuseDest = (wx, wz);
            _waypoints.Clear();
            ResetStuck();
        }
        if (_confuseDest is { } d && mob.Buffs.CanMove)
        {
            State = MobAiState.Chase;
            MoveTowards(mob, d.x, d.z, dt, pathing);
        }
        return true;
    }

    private (double x, double z)? _confuseDest;

    private void MoveTowards(CombatEntity mob, double tx, double tz, double dt, PathingMap? pathing)
    {
        double destX = tx, destZ = tz;
        if (_waypoints.Count > 0)
        {
            var wp = _waypoints.Peek();
            if (double.Hypot(wp.x - mob.X, wp.z - mob.Z) < 0.45)
            {
                _waypoints.Dequeue();
            }
            if (_waypoints.Count > 0)
            {
                var nextWp = _waypoints.Peek();
                destX = nextWp.x;
                destZ = nextWp.z;
            }
        }

        double dx = destX - mob.X, dz = destZ - mob.Z;
        double d = double.Hypot(dx, dz);
        if (d < 0.05) { ResetStuck(); return; }

        double speedMeters = mob.GetEffectiveStats().EffectiveMoveSpeed / 64.0;
        double step = Math.Min(d, speedMeters * dt);
        double nx = mob.X + (dx / d) * step;
        double nz = mob.Z + (dz / d) * step;

        bool moved = true;
        double actualMove = step;
        if (pathing != null)
        {
            moved = pathing.TryResolveStep(mob.X, mob.Z, nx, nz, PathingMap.DefaultActorRadius, out double rx, out double rz);
            actualMove = double.Hypot(rx - mob.X, rz - mob.Z);
            if (actualMove > 1e-4)
            {
                // Quay mặt theo hướng muốn đi, không theo hướng trượt tường (tránh giật mặt khi cọ tường).
                mob.FaceTowards(destX, destZ);
                mob.X = rx;
                mob.Z = rz;
            }
            // If blocked or stuck against a wall, compute a short A* detour
            if ((!moved || actualMove < step * 0.25) && _repathTimer <= 0)
            {
                _repathTimer = 0.6;
                _waypoints.Clear();
                var path = Pathfinder.FindPath(pathing, mob.X, mob.Z, tx, tz, maxExpandedNodes: MobDetourSearchNodes);
                foreach (var pt in path) _waypoints.Enqueue(pt);
            }
        }
        else
        {
            mob.FaceTowards(nx, nz);
            mob.X = nx;
            mob.Z = nz;
        }

        // Bước gần như không nhích (cọ tường, bị chặn): đứng yên thì phát hoạt ảnh đứng, không đi tại chỗ.
        bool progressing = moved && actualMove >= step * 0.25;
        _blockedTime = progressing ? 0 : _blockedTime + dt;
        if (mob.ActionLockTimer <= 0)
        {
            if (progressing) mob.AnimState = "Walk";
            else if (_blockedTime >= StandWhenStuckSeconds) mob.AnimState = "Stand";
        }

        // Kẹt = sau mỗi khoảng đo mà quái gần như vẫn ở chỗ cũ: cọ tường, hoặc đi qua đi lại giữa hai điểm vòng.
        if (double.IsNaN(_anchorX)) { _anchorX = mob.X; _anchorZ = mob.Z; _anchorTime = 0; }
        _anchorTime += dt;
        if (_anchorTime >= StuckWindowSeconds)
        {
            bool stayed = double.Hypot(mob.X - _anchorX, mob.Z - _anchorZ) < StuckWindowMinTravel;
            _stuckTime = stayed ? _stuckTime + _anchorTime : 0;
            _anchorX = mob.X; _anchorZ = mob.Z; _anchorTime = 0;
        }
    }

    private void ResetStuck()
    {
        _stuckTime = _blockedTime = 0;
        _anchorX = double.NaN;
    }

    /// <summary>Khoảng đo tiến độ và quãng tối thiểu phải đi được trong khoảng đó (quái chạy ~4 m/s).</summary>
    private const double StuckWindowSeconds = 0.5, StuckWindowMinTravel = 0.3;

    /// <summary>Ô A* tối đa khi tìm đường vòng (600 cũ chỉ ~5 m quanh quái, không vòng qua nổi tường thành / vách núi).</summary>
    private const int MobDetourSearchNodes = 4000;
    /// <summary>Kẹt quá ngần này giây thì chuyển sang hoạt ảnh đứng (khoảng ngắn hơn để không nháy khi trượt tường).</summary>
    private const double StandWhenStuckSeconds = 0.3;
}
