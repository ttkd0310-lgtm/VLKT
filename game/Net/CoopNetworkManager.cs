using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

public sealed class GroundLoot
{
    public string? DungeonInstanceId { get; init; }
    public int DungeonStage { get; init; }
    public bool IsResourceChest { get; init; }
    /// <summary>Điểm thu thập kỹ năng sống: đứng yên mãi, lấy xong không mất.</summary>
    public string? GatherNodeId { get; init; }
    public bool IsGatherNode => GatherNodeId != null;
    /// <summary>0 = party/world loot; otherwise only this peer may see and pick it.</summary>
    public long OwnerPeerId { get; init; }
    public string LootId { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string ZoneId { get; set; } = "bien_kinh";
    public string ItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public ItemRarity Rarity { get; set; } = ItemRarity.Common;
    public int Quantity { get; set; } = 1;
    public int Silver { get; set; } = 0;
    public double X { get; set; }
    public double Z { get; set; }
    public double DespawnTimer { get; set; } = 90.0;
}

public sealed class PlayerSession
{
    internal string? OpeningChest;
    internal TownScroll? ReturnScroll;
    internal double ReturnSeconds;
    /// <summary>Đích chạy tiếp sau khi xuống xe (nút đi nhanh của Sư Môn).</summary>
    internal (double X, double Z)? ReturnRunTo;
    /// <summary>Trường ngoại hình của snapshot, tính lại khi hết hạn (Time.GetTicksMsec).</summary>
    internal (string Player, string Pet)? LookTokens;
    internal ulong LookExpiresAt;
    /// <summary>Cổng Biện Kinh (1..4) / Phượng Tường (1..3) nơi lên xe Xa Phu gần nhất — JASS b9/bw.</summary>
    internal int XaPhuBienKinhGate, XaPhuPhuongTuongGate;
    internal double ChestSeconds;
    /// <summary>Tổng thời gian và nhãn thanh tiến độ của việc đang làm (<see cref="OpeningChest"/>).</summary>
    internal double ChestTotal;
    internal string ChestLabel = "";
    internal readonly HeroRecovery Recovery = new();
    /// <summary>Lệnh đi tới trong lúc còn chờ hồi tìm đường (giữ chuột phải): áp khi hết RepathCooldown, chỉ giữ lệnh mới nhất.</summary>
    internal (double x, double z)? PendingMove;
    public long PeerId { get; set; }
    public string PlayerId { get; set; } = "";
    public string ZoneId { get; set; } = "bien_kinh";
    private CombatEntity _entity = new();
    private Inventory _inventory = new();
    public CombatEntity Entity { get => _entity; set { _entity = value; _entity.Inventory = _inventory; _entity.CoMau = _progression.CoMau; _entity.LinhDieu = _progression.LinhDieu; } }
    public Inventory Inventory { get => _inventory; set { _inventory = value; _entity.Inventory = value; } }
    private ProgressionState _progression = new();
    public ProgressionState Progression { get => _progression; set { _progression = value; _entity.CoMau = value.CoMau; _entity.LinhDieu = value.LinhDieu; } }
    public List<QuestProgress> Quests { get; set; } = new();
    public Vector3 TargetMovePos { get; set; }
    public bool HasMoveOrder { get; set; }
    public Queue<(double x, double z)> MoveWaypoints { get; } = new();
    public double RepathCooldown { get; set; }
    /// <summary>Đồng hồ 1 giây của Cổ Mẫu (rFmo/iIu9).</summary>
    public double CoMauClock { get; set; }
    /// <summary>Đồng hồ 15s tiếp tế ám khí / Cơ Quan của Đường Môn (DuongMonSupply).</summary>
    public double DuongMonClock { get; set; }
    /// <summary>Đồng hồ 1 giây của Linh Điêu (mquh).</summary>
    public double LinhDieuClock { get; set; }
    public Vector2 LastPathGoal { get; set; }
    /// <summary>Thời gian liên tục gần như không tiến được (cọ vào tường); quá ngưỡng thì tìm đường lại / dừng.</summary>
    public double StuckTimer { get; set; }
    /// <summary>Đường đi A* của đồng hành tới chỗ đứng cạnh chủ.</summary>
    public Queue<(double x, double z)> CompanionWaypoints { get; } = new();
    public double CompanionRepathTimer { get; set; }
    public string AutoAttackTargetMobId { get; set; } = "";
    /// <summary>Đích của lệnh tấn công-di chuyển (A-click đất), null = không có lệnh. Xem CoopAttackMove.</summary>
    public (double x, double z)? AttackMoveDest { get; set; }
    /// <summary>Kỹ năng đang bật tự động dùng khi đánh thường ("" = đánh thường trơn), xem HeroBasicAttackRules.</summary>
    public string AutoCastSkillId { get; set; } = "";
    /// <summary>Cấu hình chế độ Auto riêng của nhân vật.</summary>
    public Core.AutoPlay.AutoPlayConfig AutoPlay { get; set; } = new();
    /// <summary>Chu kỳ vung đòn đánh thường (damage point/backswing gốc).</summary>
    public BasicAttackSwing AttackSwing { get; } = new();
    public CombatEntity? Companion { get; set; }
    public bool IsDebugTestMode { get; set; }
    /// <summary>Trạng thái trọng thương (xem CoopDeathRespawn.cs).</summary>
    public DeathState Death { get; } = new();
}

/// <summary>
/// Host-Authoritative Co-op Networking & Simulation (max 4 players, Radmin VPN ready).
/// Handles: movement, WC3 auto-attack, skills, mob AI + respawn, ground loot drops,
/// NPC shop/quest/progression actions, 15-dungeon runner, companion AI, and host saves.
/// </summary>
public partial class CoopNetworkManager : Node
{
    public const string GameVersion = "0.3.1-vlkt";
    public const int DefaultPort = 7777;
    public const int MaxPlayers = 4;

    [Export] public string SaveRootDir { get; set; } = Path.Combine(ProjectPaths.SaveRootDir, "_personal");
    [Export] public string RawDataDir { get; set; } = ProjectPaths.RawDataDir;
    [Export] public float SnapshotRateHz { get; set; } = 20f;
    [Export] public float AutoSaveIntervalSeconds { get; set; } = 2f;
    [Export] public double SnapshotRadiusMeters { get; set; } = 135.0;
    [Export] public double AiActiveRadiusMeters { get; set; } = 45.0;

    public Vector2 ViewFocusPos { get; set; } = new(-316f, 328f);
    public ContentDatabase Content { get; set; } = new();
    public PathingMap? Pathing { get; private set; }
    public CombatWorld? Combat { get; private set; }
    public Dictionary<string, MobCatalogEntry> MobCatalog { get; private set; } = new();
    public bool IsHost => IsNetworkConnected && Multiplayer.IsServer();
    public bool IsNetworkConnected => Multiplayer.MultiplayerPeer != null &&
                                      Multiplayer.MultiplayerPeer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;

    public Dictionary<long, PlayerSession> Sessions { get; } = new();
    public Dictionary<string, (CombatEntity entity, MobAiController ai, string zoneId, double respawnTimer)> Mobs { get; } = new();
    public Dictionary<string, GroundLoot> GroundLoots { get; } = new();
    public DungeonInstance? ActiveDungeon { get; private set; }
    public string ActiveDungeonZoneId { get; private set; } = "";

    public event Action<string>? OnSystemMessage;
    public event Action<string, string>? OnChatMessage;
    public event Action<string>? OnStateSnapshotReceived;

    /// <summary>Máy khách vừa đoán trước động tác ra chiêu của mình: (trạng thái hoạt ảnh, điểm nhắm x, z).</summary>
    public event Action<string, float, float>? OnLocalCastPredicted;

    /// <summary>Thời điểm mô phỏng của host (giây) ứng với snapshot đang được phát qua <see cref="OnStateSnapshotReceived"/>.</summary>
    public double LastSnapshotHostTime { get; private set; }

    /// <summary>Đồng hồ mô phỏng của host: cộng dồn bước vật lý cố định, nên đều nhau kể cả khi FPS host tụt.</summary>
    private double _hostSimTime;
    public event Action<string, float, float, float, bool>? OnCombatVfxEvent;
    public event Action<string>? OnAudioEvent;
    /// <summary>Sự kiện chiến đấu chi tiết (cast/hit/buff/trap/summon) dạng JSON cho lớp VFX.</summary>
    public event Action<string, string>? OnCombatNetEvent;

    private readonly Random _rng = new();
    private double _snapshotAccum;
    private double _autoSaveAccum;

    public override void _Ready()
    {
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;

        LoadMapPortals();
        Pathing = PathingMap.LoadFromRaw(RawDataDir);
        if (Pathing != null)
        {
            GD.Print($"[VLKT] PathingMap loaded: {Pathing.Width}x{Pathing.Height} ({Pathing.CellMeters:F2}m/cell)");
            Pathing.RegionSize(0); // dựng vùng liên thông ngay lúc nạp, tránh khựng ở lần sinh quái phụ bản đầu tiên
        }
        else
        {
            GD.PushWarning($"[CoopNetworkManager] Failed to load PathingMap from {RawDataDir}");
        }
    }

    private void EnsureCombatWorld()
    {
        if (Combat != null) return;
        Combat = new CombatWorld(Content.Skills, _rng)
        {
            Pathing = Pathing,
            EntitySource = () => Sessions.Values.Select(p => p.Entity).Concat(Mobs.Values.Select(m => m.entity)).Concat(StressEntities())
        };
        Combat.OnCast += r => BroadcastCombatEvent(CombatNetEvents.Cast, CombatNetEvents.Serialize(CombatNetEvents.ToDto(r)));
        Combat.OnBuff += b => BroadcastCombatEvent(CombatNetEvents.Buff, CombatNetEvents.Serialize(CombatNetEvents.ToDto(b)));
        Combat.OnTrap += (t, phase) => BroadcastCombatEvent(CombatNetEvents.Trap, CombatNetEvents.Serialize(CombatNetEvents.ToDto(t, phase)));
        Combat.OnSummon += (t, phase) => BroadcastCombatEvent(CombatNetEvents.Summon, CombatNetEvents.Serialize(CombatNetEvents.ToDto(t, phase)));
        Combat.OnZoneEnd += z => BroadcastCombatEvent(CombatNetEvents.ZoneEnd, CombatNetEvents.Serialize(z));
        Combat.OnProcText += p => BroadcastCombatEvent(CombatNetEvents.ProcText, CombatNetEvents.Serialize(p));
        Combat.OnBuffProc += p =>
        {
            // Chỉ để vẽ: cùng buff trên cùng người tối đa một sự kiện mỗi BuffProcSendGapMs, đỡ lưu lượng khi bị đánh dồn.
            ulong now = Time.GetTicksMsec();
            var key = (p.EntityId, p.BuffId);
            if (_lastBuffProcSent.TryGetValue(key, out ulong last) && now - last < BuffProcSendGapMs && p.Kind != BuffProcKind.ControlNegated) return;
            _lastBuffProcSent[key] = now;
            if (_lastBuffProcSent.Count > 512) _lastBuffProcSent.Clear();
            BroadcastCombatEvent(CombatNetEvents.BuffProc, CombatNetEvents.Serialize(CombatNetEvents.ToDto(p)));
        };
        Combat.OnNotice += (e, msg) => { if (SessionOfEntity(e.Id) is { } ns) SendSystemMsgToPeer(ns.PeerId, msg); };
        Combat.HasBagSpace = _ => true;
        Combat.GrantThiPhu = GrantThiPhu;
        Combat.GiveJassItem = GiveJassItem;
        Combat.OfferRevive = OfferReviveNear;
        Combat.RawUnitIdOf = e => Content.Mobs.TryGetValue(e.UnitTypeId, out var md) && !string.IsNullOrEmpty(md.RawUnitId) ? md.RawUnitId! : e.UnitTypeId;
        Combat.OnChannel += c => BroadcastCombatEvent(CombatNetEvents.Channel, CombatNetEvents.Serialize(CombatNetEvents.ToDto(c)));
        Combat.OnStopOrder += entity =>
        {
            foreach (var session in Sessions.Values)
            {
                if (!ReferenceEquals(session.Entity, entity)) continue;
                session.HasMoveOrder = false;
                session.MoveWaypoints.Clear();
                session.AutoAttackTargetMobId = "";
                session.AttackMoveDest = null;
                break;
            }
        };
        Combat.OnMissileLaunch += launch =>
            BroadcastCombatEvent(CombatNetEvents.Launch, CombatNetEvents.Serialize(launch));
        Combat.OnGroundWarning += warning =>
            BroadcastCombatEvent(CombatNetEvents.Hit, CombatNetEvents.Serialize(warning));
        Combat.OnStrike += strike =>
        {
            BroadcastCombatEvent(CombatNetEvents.Hit, CombatNetEvents.Serialize(CombatNetEvents.ToDto(strike, Combat.FindEntity)));
            var casterEnt = Combat.FindEntity(strike.CasterId);
            foreach (var hit in strike.Hits)
            {
                var victim = Combat.FindEntity(hit.VictimId);
                if (victim == null) continue;
                EmitCombatVfx(strike.SkillId, (float)victim.X, (float)victim.Z, (float)hit.Damage, hit.IsCrit);
                if (hit.Damage > 0) ApplyBossDamageReflectIfActive(casterEnt, victim, hit.Damage);
            }
        };
        // Mọi nguồn sát thương (đòn trễ, DoT, bẫy, thú triệu hồi) đều qua Sink nên tính kill và thưởng ở một chỗ.
        AttachPlaytest(Combat);
        Combat.Sink.OnDamaged += (credited, victim, _, _) => { if (!victim.IsPlayer) OnMobDamaged(victim, credited); };
        Combat.Sink.OnKilled += (credited, victim, _) =>
        {
            if (victim.IsPlayer && credited != null) BossRageRules.OnKilledHero(credited);
            if (victim.Team != 1 || victim.DeathCorpseTimer > 0 || credited == null) return;
            var killer = Sessions.Values.FirstOrDefault(p => p.Entity.Id == credited.Id);
            if (killer != null) HandleMobKilled(killer, victim);
        };
    }

    /// <summary>Quái nhận sát thương: luật boss (Cuồng Bạo, 3% chiêu Điểm nhắm nguồn sát thương).</summary>
    private void OnMobDamaged(CombatEntity mob, CombatEntity? source)
    {
        if (!mob.IsBoss || !Mobs.TryGetValue(mob.Id, out var m)) return;
        if (m.ai.OnDamagedBy(mob, source, _rng, (b, skill, t) => Combat != null && Combat.TryMobCast(b, skill, t)))
            Combat?.NotifyBossRage(mob);
    }

    /// <summary>Gửi sự kiện chiến đấu tới mọi client và phát cục bộ cho host.</summary>
    private const ulong BuffProcSendGapMs = 300;
    private readonly Dictionary<(string, string), ulong> _lastBuffProcSent = new();

    private void BroadcastCombatEvent(string kind, string json)
    {
        OnCombatNetEvent?.Invoke(kind, json);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcCombatEvent, kind, json);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcCombatEvent(string kind, string json)
    {
        if (kind == CombatNetEvents.Channel && _mirrorSession is { } session &&
            CombatNetEvents.Deserialize<ChannelEventDto>(json) is { Phase: "start" } channel &&
            channel.CasterId == session.Entity.Id)
            LocalMove.Cancel();
        OnCombatNetEvent?.Invoke(kind, json);
    }

    private void AssignMovePath(PlayerSession s, double goalX, double goalZ, bool forceRecompute)
    {
        s.TargetMovePos = new Vector3((float)goalX, 0, (float)goalZ);
        s.HasMoveOrder = true;

        if (Pathing == null)
        {
            s.MoveWaypoints.Clear();
            s.MoveWaypoints.Enqueue((goalX, goalZ));
            return;
        }

        var newGoal = new Vector2((float)goalX, (float)goalZ);
        if (s.LastPathGoal.DistanceSquaredTo(newGoal) > 1.0f) s.StuckTimer = 0.0; // lệnh mới, bỏ đếm kẹt cũ
        if (!forceRecompute) _portalPendingGoal.Remove(s.PeerId); // lệnh mới (đuổi quái...) bỏ đích chờ qua cổng
        if (!forceRecompute && s.RepathCooldown > 0 && s.MoveWaypoints.Count > 0 && s.LastPathGoal.DistanceSquaredTo(newGoal) < 1.0f)
            return;

        s.MoveWaypoints.Clear();
        var path = Pathfinder.FindPath(Pathing, s.Entity.X, s.Entity.Z, goalX, goalZ, maxExpandedNodes: 12000);
        if (path.Count > 0)
        {
            foreach (var pt in path) s.MoveWaypoints.Enqueue(pt);
        }
        else
        {
            s.HasMoveOrder = false;
        }
        s.RepathCooldown = 0.12;
        s.LastPathGoal = newGoal;
    }

    /// <summary>Biến môi trường VLKT_PORT cho phép chạy kiểm thử song song với bản game đang mở (cổng mặc định đã bị chiếm).</summary>
    private static int PortOverride(int port) => port == DefaultPort && int.TryParse(OS.GetEnvironment("VLKT_PORT"), out var p) ? p : port;

    private readonly RoomDiscovery _rooms = new(false, msg => GD.Print(msg));
    private double _nextBeacon;
    public bool AdvertiseRoom { get; set; }
    public int RoomPort { get; private set; }

    public Error HostRoom(int port = DefaultPort, bool solo = false, bool dedicated = false)
    {
        if (solo)
        {
            Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
            EnsureCombatWorld();
            SpawnInitialMobs();
            return Error.Ok;
        }
        port = PortOverride(port);
        var peer = new ENetMultiplayerPeer();
        Error err = Error.Failed;
        int usedPort = port;
        for (int p = port; p < port + 5; p++)
        {
            _snapEncoders.Clear();
            err = peer.CreateServer(p, dedicated ? MaxPlayers : MaxPlayers - 1);
            if (err == Error.Ok) { usedPort = p; break; }
        }
        if (err != Error.Ok)
        {
            OnSystemMessage?.Invoke($"Không thể tạo phòng (port {port}): {err}");
            return err;
        }
        Multiplayer.MultiplayerPeer = peer;
        RoomPort = usedPort;
        AdvertiseRoom = dedicated;
        GD.Print($"[Room] UDP {usedPort} dedicated={dedicated}");
        EnsureCombatWorld();
        SpawnInitialMobs();
        OnSystemMessage?.Invoke($"Đã tạo phòng co-op trên cổng {usedPort} (tối đa {MaxPlayers} người).");
        return Error.Ok;
    }

    public Error JoinRoom(string ipAddress, int port = DefaultPort)
    {
        port = PortOverride(port);
        var peer = new ENetMultiplayerPeer();
        _frames = new SnapshotFrames();
        _snapDecoder = new SnapshotDelta.Decoder();
        _snapEncoders.Clear();
        var err = peer.CreateClient(ipAddress, port);
        if (err != Error.Ok)
        {
            OnSystemMessage?.Invoke($"Không thể kết nối tới {ipAddress}:{port}: {err}");
            return err;
        }
        Multiplayer.MultiplayerPeer = peer;
        OnSystemMessage?.Invoke($"Đang kết nối tới {ipAddress}:{port}...");
        return Error.Ok;
    }

    private Guid _activityMatchId = Guid.NewGuid();

    public void Disconnect()
    {
        if (IsHost) SaveAllPlayers();
        FlushSaves();
        _slot = null;
        _checkpoints.Clear();
        _lastPushedSignature.Clear();
        _lastLiveSelf = null;
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = null;
        RoomPort = 0;
        _rooms.Dispose();
        Sessions.Clear();
        GroundLoots.Clear();
        _nextChests = ResourceChests.Period;
        _activityMatchId = Guid.NewGuid();
        _mirrorSession = null;
        StopClientChase();
        _mirrorDungeon = null;
    }

    public PlayerSession CreateOrLoadLocalHostPlayer(string playerId, string charName, string sectId, string branch, bool testMaxLevel = true)
        => RegisterPlayerInternal(1, playerId, charName, sectId, branch, testMaxLevel);

    private void SpawnInitialMobs()
    {
        Mobs.Clear();
        _tombBoss = null;
        _tombSchedule = new();
        _itemSummons.Clear();
        _itemSummonCounts.Clear();
        _summonedWorldBosses.Clear();
        var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        // 1. Load exact original map mob/boss stat catalog (z85 + zLS formulas)
        string catPath = Path.Combine(RawDataDir, "mob-catalog.json");
        if (Content.Sandbox is { } sandbox) MobCatalog = sandbox.Units;
        else if (File.Exists(catPath))
        {
            try
            {
                MobCatalog = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, MobCatalogEntry>>(
                    File.ReadAllText(catPath), opts) ?? new();
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[CoopNetworkManager] Failed to load mob-catalog.json: {ex.Message}");
            }
        }

        // 2. Load ALL 1,138 open-world creeps (dfvn/zqo) + 54 pre-placed bosses (iroz) from world-spawns.json
        string wsPath = Path.Combine(RawDataDir, "world-spawns.json");
        if (File.Exists(wsPath))
        {
            try
            {
                var ws = System.Text.Json.JsonSerializer.Deserialize<VLKT.World.WorldSpawnsFile>(
                    File.ReadAllText(wsPath), opts);
                if (ws != null)
                {
                    IndexSuMonMasters(ws.Npcs);
                    int creepIdx = 0;
                    foreach (var sp in ws.WorldCreeps)
                    {
                        var ent = BuildMobEntity($"creep_{sp.UnitId}_{creepIdx++}", sp, isPreplacedBoss: false);
                        var ai = BuildMobAi(sp.UnitId);
                        Mobs[ent.Id] = (ent, ai, "world", 0.0);
                    }

                    int bossIdx = 0;
                    foreach (var sp in ws.WorldBosses)
                    {
                        // Boss Hoàng Kim / boss thế giới một lần do lịch edpy1 tạo (CoopWorldBosses), không đặt sẵn.
                        if (Content.WorldBosses.IsScheduled(sp.UnitId)) continue;
                        var ent = BuildMobEntity($"boss_{sp.UnitId}_{bossIdx++}", sp, isPreplacedBoss: true);
                        var ai = BuildMobAi(sp.UnitId);
                        Mobs[ent.Id] = (ent, ai, "world", 0.0);
                    }

                    GD.Print($"[VLKT] Spawned map-accurate world mobs: {creepIdx} creeps (dfvn/zqo) + {bossIdx} bosses (iroz) = {Mobs.Count} total (catalog={MobCatalog.Count})");
                    return;
                }
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[CoopNetworkManager] Failed to load world-spawns.json: {ex.Message}");
            }
        }

        GD.PushWarning("[CoopNetworkManager] world-spawns.json not found; falling back to Content.Mobs.");
        int fallbackIdx = 0;
        foreach (var mobDef in Content.Mobs.Values)
        {
            var ent = new CombatEntity
            {
                Id = $"mob_{mobDef.Id}_{fallbackIdx++}",
                Name = mobDef.Name,
                UnitTypeId = mobDef.Id,
                IsBoss = mobDef.IsBoss,
                Team = 1,
                Level = mobDef.Level,
                X = -282.0 + fallbackIdx * 4.0,
                Z = 328.0,
                HomeX = -282.0 + fallbackIdx * 4.0,
                HomeZ = 328.0,
                DropTableId = mobDef.DropTableId,
                BaseStats = new CombatStats
                {
                    MaxHp = mobDef.MaxHp,
                    NgoaiCong = mobDef.Attack,
                    NgoaiPhong = mobDef.Defense,
                    NoiPhong = mobDef.Defense,
                    Element = mobDef.Element,
                    TocChay = 260,
                    BaseAttackCooldown = 1.35
                }.WithJassMobStats(mobDef.Level, mobDef.TierChuyenSinh, mobDef.IsBoss, scaled: false),
                CurrentHp = mobDef.MaxHp
            };
            Mobs[ent.Id] = (ent, new MobAiController(), "world", 0.0);
        }
    }

    private CombatEntity BuildMobEntity(string id, VLKT.World.SpawnEntry sp, bool isPreplacedBoss)
    {
        MobCatalog.TryGetValue(sp.UnitId, out var cat);
        // Vị trí đặt quái lấy từ map gốc có thể nằm sát/đè khối chặn đường: đẩy ra ô đi được gần nhất.
        var (gx, gz) = ResolveWalkablePos(sp.X / 64.0, -sp.Y / 64.0);
        double maxHp = cat?.MaxHp ?? Math.Max(300.0, sp.Hp);
        double atk = cat?.Attack ?? Math.Max(20.0, sp.Level * 6.0);
        double defPhy = cat?.NgoaiPhong ?? Math.Max(5.0, sp.Level * 1.5);
        double defInt = cat?.NoiPhong ?? defPhy;
        bool isInternal = cat?.IsInternalAttack ?? false;
        bool isDummy = cat?.IsStaticDummy ?? false;
        bool isBoss = cat?.IsBoss ?? (isPreplacedBoss && !isDummy);

        return new CombatEntity
        {
            Id = id,
            Name = !string.IsNullOrWhiteSpace(cat?.Name) ? cat.Name : sp.Name,
            UnitTypeId = sp.UnitId,
            IsBoss = isBoss,
            IsStaticDummy = isDummy,
            IsInternalAttack = isInternal,
            Team = 1,
            Level = cat?.Level ?? Math.Max(1, sp.Level),
            ChuyenSinh = cat?.ChuyenSinh ?? 0,
            X = gx,
            Z = gz,
            HomeX = gx,
            HomeZ = gz,
            FacingDeg = sp.FacingDeg,
            CollisionRadius = cat?.CollisionRadius ?? 0.5,
            RespawnSeconds = MobRespawnRules.Seconds(sp.UnitId, isBoss, MobRespawnRules.MatThatSuMon.Contains(sp.UnitId)),
            DropTableId = isDummy ? "" : (cat?.DropTableId ?? (isBoss ? "drop_wb_lv30" : "drop_train_lv1")),
            BaseStats = new CombatStats
            {
                MaxHp = maxHp,
                NgoaiCong = isInternal ? 10 : atk,
                NoiKich = isInternal ? atk : 0,
                NgoaiPhong = defPhy,
                NoiPhong = defInt,
                VoCuPct = cat?.VoCuPct ?? 0,
                BaseAttackCooldown = cat?.AttackCooldown > 0 ? cat.AttackCooldown : 1.35,
                TocChay = cat?.MoveSpeed ?? (isDummy ? 0 : 240)
            }.WithJassMobStats(cat?.RawLevel ?? Math.Max(1, sp.Level), cat?.ChuyenSinh ?? 0, isBoss, scaled: false),
            CurrentHp = maxHp
        };
    }

    private MobAiController BuildMobAi(string unitId)
    {
        if (MobCatalog.TryGetValue(unitId, out var cat))
        {
            var ai = new MobAiController
            {
                AggroRange = cat.AcquireRange,
                LeashRange = Math.Max(18.0, cat.AcquireRange * 2.0),
                // Tầm vũ khí gốc (rangeN1/64); AI cộng bán kính va chạm hai bên như WC3 đo mép-tới-mép.
                AttackRange = cat.AttackRange,
                Skills = MobSkillCatalog.For(unitId) is { } kit ? new MobSkillBrain(kit) : null
            };
            ai.Swing.DamagePoint = cat.DamagePoint;
            ai.Swing.Backswing = cat.Backswing;
            ai.Swing.RangeBuffer = cat.RangeBuffer;
            ai.BasicAttack = MobAttackCatalog.For(unitId);
            return ai;
        }
        return new MobAiController();
    }

    /// <summary>Quái đang hoạt động trong tick hiện tại (trong tầm AI của người chơi), dùng cho tách va chạm.</summary>
    private readonly List<CombatEntity> _activeMobs = new();

    public override void _PhysicsProcess(double delta)
    {
        if (!IsHost) return;
        PlaytestTickBegin();
        _hostSimTime += delta;
        if (AdvertiseRoom && RoomPort != 0 && _hostSimTime >= _nextBeacon)
        {
            _nextBeacon = _hostSimTime + 1;
            _rooms.Tick(_hostSimTime, RoomPort, Sessions.Count, Sessions.GetValueOrDefault(1)?.Entity.Name ?? "Phòng độc lập");
        }
        EnsureCombatWorld();
        Combat?.Tick(delta);
        TickChestWave(delta);
        EnsureGatherNodes();
        TickCastAll(delta);
        TickStress(delta);

        // 1. Players: movement, auto-attack, companion, regen, death respawn
        foreach (var s in Sessions.Values)
        {
            s.Entity.Tick(delta);
            TickCoMau(s, delta);
            { double c = s.DuongMonClock; DuongMonSupply.Tick(s.Entity, ref c, delta); s.DuongMonClock = c; }
            TickLinhDieu(s, delta);
            if (s.RepathCooldown > 0) s.RepathCooldown = Math.Max(0, s.RepathCooldown - delta);
            if (s.PendingMove is { } pm && s.RepathCooldown <= 0)
            {
                s.PendingMove = null;
                if (!s.Death.IsDead && s.OpeningChest == null && !s.Entity.IsDancing && string.IsNullOrEmpty(s.AutoAttackTargetMobId))
                    IssueMoveOrder(s, pm.x, pm.z, forceRecompute: false);
            }
            if (TickPlayerDeath(s, delta))
            {
                s.OpeningChest = null;
                s.ReturnScroll = null;
                s.Recovery.Advance(delta); // Keep the clock running but discard ticks while dead.
                continue;
            }

            // Passive HP/MP regen
            var curStats = s.Entity.GetEffectiveStats();
            if (Content.Sandbox is { } sandbox)
                s.Recovery.Tick(s.Entity, curStats, sandbox, delta);
            else
            {
                // Legacy content packs do not contain branch recovery tables.
                s.Entity.CurrentHp = Math.Min(curStats.MaxHp, s.Entity.CurrentHp + curStats.MaxHp * 0.015 * delta);
                s.Entity.CurrentMp = Math.Min(curStats.MaxMp, s.Entity.CurrentMp + curStats.MaxMp * 0.03 * (1.0 + curStats.MpRegenPct) * delta);
            }

            // Đang gồng: đứng yên, không đánh thường, không đi (mọi lệnh mới đã huỷ gồng ở Handle*).
            bool ordersPaused = TickReturnScroll(s, delta) || TickChest(s,delta) || s.Entity.IsDisplaced || Combat?.IsChanneling(s.Entity) == true || s.Entity.IsDancing;
            TickPlayerConfuse(s, delta);
            if (!ordersPaused) TickAttackMove(s);

            // Đánh thường kiểu WC3: đuổi tới tầm vũ khí gốc của nhánh, vung đòn, trúng ở damage point.
            if (!ordersPaused && !string.IsNullOrEmpty(s.AutoAttackTargetMobId))
            {
                if (Mobs.TryGetValue(s.AutoAttackTargetMobId, out var mt) && mt.entity.IsAlive && (mt.zoneId == "world" || ZoneSpace.Same(mt.zoneId, s.ZoneId)))
                    TickHeroBasicAttack(s, mt.entity, mt.ai, curStats, delta);
                else
                {
                    s.AutoAttackTargetMobId = "";
                    s.AttackSwing.Cancel();
                }
            }
            else if (s.AttackSwing.IsBusy)
            {
                s.AttackSwing.Cancel();
            }

            // Movement along A* waypoints with wall-sliding collision
            bool playerMoved = false;
            if (!ordersPaused && s.HasMoveOrder && s.Entity.Buffs.CanMove)
            {
                while (s.MoveWaypoints.Count > 0)
                {
                    var wp = s.MoveWaypoints.Peek();
                    if (double.Hypot(wp.x - s.Entity.X, wp.z - s.Entity.Z) < LocalMovePredictor.WaypointReach)
                        s.MoveWaypoints.Dequeue();
                    else
                        break;
                }

                if (s.MoveWaypoints.Count == 0)
                {
                    s.HasMoveOrder = false;
                }
                else
                {
                    var (tx, tz) = s.MoveWaypoints.Peek();
                    double dx = tx - s.Entity.X;
                    double dz = tz - s.Entity.Z;
                    double dist = double.Hypot(dx, dz);
                    if (dist >= 0.02)
                    {
                        double speedMeters = curStats.EffectiveMoveSpeed / 64.0;
                        double step = Math.Min(dist, speedMeters * delta);
                        double nx = s.Entity.X + (dx / dist) * step;
                        double nz = s.Entity.Z + (dz / dist) * step;

                        if (Pathing != null)
                        {
                            bool resolved = Pathing.TryResolveStep(s.Entity.X, s.Entity.Z, nx, nz, PathingMap.DefaultActorRadius, out double rx, out double rz);
                            double movedDist = resolved ? double.Hypot(rx - s.Entity.X, rz - s.Entity.Z) : 0.0;
                            if (movedDist > 1e-4)
                            {
                                // Quay mặt theo hướng đi tới waypoint, không theo hướng trượt tường (tránh giật mặt khi cọ tường).
                                s.Entity.FaceTowards(tx, tz);
                                s.Entity.X = rx;
                                s.Entity.Z = rz;
                                playerMoved = true;
                            }
                            // Tiến < 30% bước dự kiến = đang cọ tường/góc: sau 0.35s tìm đường lại, lần 2 vẫn kẹt thì dừng hẳn
                            // thay vì đứng "đi bộ tại chỗ" vào tường.
                            s.StuckTimer = movedDist < step * 0.3 ? s.StuckTimer + delta : 0.0;
                            if (s.StuckTimer > 0.7)
                            {
                                s.MoveWaypoints.Clear();
                                s.HasMoveOrder = false;
                                s.StuckTimer = 0.0;
                                playerMoved = false;
                            }
                            else if (s.StuckTimer > 0.35 && s.RepathCooldown <= 0)
                            {
                                IssueMoveOrder(s, s.TargetMovePos.X, s.TargetMovePos.Z, forceRecompute: true);
                                s.RepathCooldown = 0.5;
                            }
                        }
                        else
                        {
                            s.Entity.FaceTowards(nx, nz);
                            s.Entity.X = nx;
                            s.Entity.Z = nz;
                            playerMoved = true;
                        }
                    }
                }
            }

            if (s.Entity.ActionLockTimer <= 0)
            {
                s.Entity.AnimState = playerMoved ? "Walk" : "Stand";
            }
            if (playerMoved) TickMapPortals(s);

            // Companion AI (Đồng Hành)
            if (s.Companion != null)
            {
                s.Companion.Tick(delta);
                double targetCx = s.Entity.X - 2.2;
                double targetCz = s.Entity.Z - 2.2;
                double cdx = targetCx - s.Companion.X;
                double cdz = targetCz - s.Companion.Z;
                double cdist = double.Hypot(cdx, cdz);
                bool compMoved = false;
                if (cdist > 18.0)
                {
                    // Teleport near owner if stuck far behind a wall
                    s.Companion.X = s.Entity.X;
                    s.Companion.Z = s.Entity.Z;
                    s.CompanionWaypoints.Clear();
                }
                else if (cdist > 1.8)
                {
                    // Đồng hành đi theo A* (không cọ tường): tính lại đường mỗi 0.5s khi không đi thẳng được.
                    double goalCx = targetCx, goalCz = targetCz;
                    if (Pathing != null)
                    {
                        s.CompanionRepathTimer -= delta;
                        if (s.CompanionRepathTimer <= 0)
                        {
                            s.CompanionRepathTimer = 0.5;
                            s.CompanionWaypoints.Clear();
                            var (sgx, sgz) = Pathing.SnapToWalkable(targetCx, targetCz, 8);
                            if (!Pathing.HasClearance(s.Companion.X, s.Companion.Z, sgx, sgz))
                                foreach (var pt in Pathfinder.FindPath(Pathing, s.Companion.X, s.Companion.Z, sgx, sgz, maxExpandedNodes: 3000))
                                    s.CompanionWaypoints.Enqueue(pt);
                        }
                        while (s.CompanionWaypoints.Count > 0
                               && double.Hypot(s.CompanionWaypoints.Peek().x - s.Companion.X, s.CompanionWaypoints.Peek().z - s.Companion.Z) < 0.3)
                            s.CompanionWaypoints.Dequeue();
                        if (s.CompanionWaypoints.Count > 0) (goalCx, goalCz) = s.CompanionWaypoints.Peek();
                    }
                    double gdx = goalCx - s.Companion.X, gdz = goalCz - s.Companion.Z;
                    double gdist = Math.Max(1e-4, double.Hypot(gdx, gdz));
                    double cstep = Math.Min(gdist, 5.5 * delta);
                    double cnx = s.Companion.X + (gdx / gdist) * cstep;
                    double cnz = s.Companion.Z + (gdz / gdist) * cstep;
                    if (Pathing != null)
                    {
                        if (Pathing.TryResolveStep(s.Companion.X, s.Companion.Z, cnx, cnz, PathingMap.DefaultActorRadius, out double crx, out double crz))
                        {
                            if (double.Hypot(crx - s.Companion.X, crz - s.Companion.Z) > 1e-4)
                            {
                                s.Companion.FaceTowards(cnx, cnz);
                                s.Companion.X = crx;
                                s.Companion.Z = crz;
                                compMoved = true;
                            }
                        }
                    }
                    else
                    {
                        s.Companion.FaceTowards(cnx, cnz);
                        s.Companion.X = cnx;
                        s.Companion.Z = cnz;
                        compMoved = true;
                    }
                }
                // Attack player's target if nearby
                if (!string.IsNullOrEmpty(s.AutoAttackTargetMobId) && Mobs.TryGetValue(s.AutoAttackTargetMobId, out var cmt) && cmt.entity.IsAlive)
                {
                    if (s.Companion.AttackCooldownTimer <= 0 && double.Hypot(cmt.entity.X - s.Companion.X, cmt.entity.Z - s.Companion.Z) < 6.0)
                    {
                        s.Companion.AttackCooldownTimer = 1.2;
                        s.Companion.FaceTowards(cmt.entity.X, cmt.entity.Z);
                        s.Companion.TriggerAction("Attack", 0.55);
                        double dmg = Math.Max(15, curStats.NgoaiCong * 0.45);
                        cmt.entity.CurrentHp = Math.Max(0, cmt.entity.CurrentHp - dmg);
                        EmitCombatVfx("companion", (float)cmt.entity.X, (float)cmt.entity.Z, (float)dmg, false);
                        if (!cmt.entity.IsAlive) HandleMobKilled(s, cmt.entity);
                    }
                }
                if (s.Companion.ActionLockTimer <= 0)
                {
                    s.Companion.AnimState = compMoved ? "Walk" : "Stand";
                }
            }
        }

        TickPets(delta);
        TickSuMonElites(delta);
        TickWorldBosses(delta);

        // 2. Mobs AI & Respawn (spatially culled for 60 FPS with 1,192+ world mobs)
        var allPlayers = Sessions.Values.Select(p => p.Entity).ToList();
        allPlayers.AddRange(PlayerPets().Where(p => !p.Invulnerable));
        double aiRadiusSq = AiActiveRadiusMeters * AiActiveRadiusMeters;
        _activeMobs.Clear();
        _mobIds.Clear();
        _mobIds.AddRange(Mobs.Keys);
        foreach (var mobId in _mobIds)
        {
            var (mob, ai, zId, respawnTimer) = Mobs[mobId];
            if (!mob.IsAlive)
            {
                mob.Tick(delta); // ticks DeathCorpseTimer so Death anim plays before despawn
                if (!mobId.StartsWith("dg_")) // normal world mobs & world bosses respawn at home
                {
                    respawnTimer += delta;
                    if (respawnTimer >= mob.RespawnSeconds)
                    {
                        mob.CurrentHp = mob.GetEffectiveStats().MaxHp;
                        mob.X = mob.HomeX;
                        mob.Z = mob.HomeZ;
                        mob.AnimState = "Stand";
                        mob.DeathCorpseTimer = 0;
                        mob.CorpseSealed = false;
                        ai.Missiles.Clear();
                        respawnTimer = 0.0;
                        OnWorldMobRespawned(mobId, mob);
                    }
                    Mobs[mobId] = (mob, ai, zId, respawnTimer);
                }
                continue;
            }

            if (allPlayers.Count == 0) continue;

            // Spatial check: only tick buffs/AI for mobs within AiActiveRadiusMeters of any player
            bool nearAnyPlayer = false;
            for (int i = 0; i < allPlayers.Count; i++)
            {
                var pe = allPlayers[i];
                double dx = pe.X - mob.X;
                double dz = pe.Z - mob.Z;
                if (dx * dx + dz * dz <= aiRadiusSq)
                {
                    nearAnyPlayer = true;
                    break;
                }
            }
            if (!nearAnyPlayer && zId == ActiveDungeonZoneId && _dgEscortEntity != null && _dgEscortEntity.IsAlive)
            {
                double edx = _dgEscortEntity.X - mob.X;
                double edz = _dgEscortEntity.Z - mob.Z;
                if (edx * edx + edz * edz <= aiRadiusSq) nearAnyPlayer = true;
            }
            // Quái đang đuổi / về nhà vẫn chạy AI khi người chơi đã đi xa, để nó về tới chỗ đứng
            // thay vì bị bỏ lại giữa đường, đứng im mà vẫn phát hoạt ảnh đi.
            if (!nearAnyPlayer && !ai.NeedsTickWithoutPlayers) continue;

            mob.Tick(delta);
            _activeMobs.Add(mob);
            if (!mob.IsStaticDummy) TickMobAi(mob, ai, zId, allPlayers, delta);
        }

        // 2b. Va chạm unit: quái không đứng chồng lên nhau hay lên anh hùng (WC3 collision).
        if (_activeMobs.Count > 1 || (_activeMobs.Count > 0 && allPlayers.Count > 0))
        {
            var blockers = new List<CombatEntity>(allPlayers);
            if (_dgEscortEntity != null && _dgEscortEntity.IsAlive) blockers.Add(_dgEscortEntity);
            UnitSeparation.Resolve(_activeMobs, blockers, Pathing);
        }

        // 3. Đồ Dã Tẩu / bình máu / mana tự vào túi; rồi đếm ngược biến mất
        TickAutoPickup();
        if (GroundLoots.Count > 0) foreach (var lid in GroundLoots.Keys.ToList())
        {
            GroundLoots[lid].DespawnTimer -= delta;
            if (GroundLoots[lid].DespawnTimer <= 0) GroundLoots.Remove(lid);
        }

        // 4. Active Dungeon Timer & Stage Mechanics
        if (ActiveDungeon != null && !ActiveDungeon.IsCompleted && !ActiveDungeon.IsFailed)
        {
            ActiveDungeon.Tick(delta);
            if (ActiveDungeon.IsFailed)
            {
                FailDungeon("Đã hết thời gian");
            }
            else
            {
                TickDungeonMechanics(delta);
            }
        }

        TickClientSync(delta);

        // 5. Broadcast 20 Hz snapshots
        _snapshotAccum += delta;
        if (_snapshotAccum >= 1.0 / SnapshotRateHz)
        {
            _snapshotAccum = 0;
            BroadcastSnapshots();
        }

        // 6. Auto-save
        TickTuLuyen(delta);
        _autoSaveAccum += delta;
        if (_autoSaveAccum >= AutoSaveIntervalSeconds)
        {
            _autoSaveAccum = 0;
            foreach (var player in Sessions.Values) Checkpoint(player);
        }
        PlaytestTickEnd(delta);
    }

    private readonly List<string> _mobIds = new();

    /// <summary>
    /// AI của một quái đang hoạt động. Để riêng khỏi vòng lặp của _PhysicsProcess: các lambda ở đây giữ biến mob/ai,
    /// nằm trong vòng lặp thì mỗi nhịp phải cấp phát cho cả hơn 1.200 quái trên bản đồ, kể cả con đứng ngoài tầm.
    /// </summary>
    private void TickMobAi(CombatEntity mob, MobAiController ai, string zId, List<CombatEntity> allPlayers, double delta)
    {
        var zonePlayers = zId == "world"
            ? allPlayers
            : Sessions.Values.Where(p => ZoneSpace.Same(p.ZoneId, zId)).Select(p => p.Entity).Concat(PetsInZone(zId)).ToList();
        if (zId == ActiveDungeonZoneId && _dgEscortEntity != null && _dgEscortEntity.IsAlive)
            zonePlayers.Add(_dgEscortEntity);
        if (zonePlayers.Count > 0 || ai.NeedsTickWithoutPlayers)
        {
            ai.Update(
                mob,
                zonePlayers,
                delta,
                _rng,
                onHit: (victim, dmgRes) =>
                {
                    EmitCombatVfx("mob_attack", (float)victim.X, (float)victim.Z, (float)dmgRes.FinalDamage, dmgRes.IsCrit);
                    if (!dmgRes.IsDodged)
                        BroadcastCombatEvent(CombatNetEvents.MobHit, CombatNetEvents.Serialize(
                            new MobHitDto(mob.Id, mob.UnitTypeId, victim.Id, victim.X, victim.Z, dmgRes.IsCrit)));
                },
                pathing: Pathing,
                onAttacked: (attacker, victim) => Combat?.ReactToBasicAttack(attacker, victim),
                tryCast: (m, skill, t) => Combat != null && Combat.TryMobCast(m, skill, t),
                attackProc: (m, skill, t) => Combat != null && Combat.TryMobAttackProc(m, skill, t),
                onMissile: victim => BroadcastCombatEvent(CombatNetEvents.MobShot, CombatNetEvents.Serialize(
                    new MobShotDto(mob.Id, mob.UnitTypeId, victim.Id))),
                onEffects: (victim, def) => Combat?.ApplyMobAttackEffects(mob, victim, def));
        }
    }

    // Chuỗi snapshot của từng thực thể dựng một lần mỗi lượt gửi rồi dùng chung cho mọi người chơi
    // (trước đây mỗi người chơi lại tính GetEffectiveStats của từng quái, tốn CPU host theo số người).
    private readonly Dictionary<CombatEntity, string> _snapTokenCache = new(ReferenceEqualityComparer.Instance);

    private void BroadcastSnapshots()
    {
        _snapTokenCache.Clear();
        foreach (var (peerId, session) in Sessions)
        {
            var parts = new List<string>();
            foreach (var p in Sessions.Values.Where(p => ZoneSpace.Same(p.ZoneId, session.ZoneId)))
            {
                if (_snapTokenCache.TryGetValue(p.Entity, out var ptok)) parts.Add(ptok);
                else parts.Add(_snapTokenCache[p.Entity] = FormattableString.Invariant($"P|{p.PeerId}|{p.Entity.Name}|{p.Entity.SectId}|{p.Entity.Level}|{p.Entity.X:F2}|{p.Entity.Z:F2}|{p.Entity.CurrentHp:F0}|{p.Entity.GetEffectiveStats().MaxHp:F0}|{p.Entity.CurrentMp:F0}|{p.Entity.FacingDeg:F0}|{p.Entity.AnimState}|{p.Entity.ActionSeq}|{p.Entity.Branch}|{(Combat?.StaminaProgressOf(p.Entity) ?? CombatEntity.StaminaMax):F2}|{(p.Entity.Buffs.IsStealthed ? 1 : 0)}|{LookTokens(p).Player}"));
                if (p.Companion != null)
                {
                    parts.Add(FormattableString.Invariant($"C|{p.Companion.Id}|{p.Companion.Name}|{p.Entity.Level}|{p.Companion.X:F2}|{p.Companion.Z:F2}|{p.Companion.CurrentHp:F0}|{p.Companion.GetEffectiveStats().MaxHp:F0}|{p.Companion.FacingDeg:F0}|{p.Companion.AnimState}|{p.Companion.ActionSeq}|{LookTokens(p).Pet}"));
                }
            }
            AppendPetSnapshot(parts, session.ZoneId);
            AppendLinhDieuSnapshot(parts, session.ZoneId);
            if (session.ZoneId == ActiveDungeonZoneId && _dgEscortEntity != null && _dgEscortEntity.IsAlive)
            {
                parts.Add(FormattableString.Invariant($"C|{_dgEscortEntity.Id}|{_dgEscortEntity.Name}|{_dgEscortEntity.Level}|{_dgEscortEntity.X:F2}|{_dgEscortEntity.Z:F2}|{_dgEscortEntity.CurrentHp:F0}|{_dgEscortEntity.GetEffectiveStats().MaxHp:F0}|{_dgEscortEntity.FacingDeg:F0}|{_dgEscortEntity.AnimState}|{_dgEscortEntity.ActionSeq}|{_dgEscortEntity.UnitTypeId}"));
            }
            double snapRadiusSq = SnapshotRadiusMeters * SnapshotRadiusMeters;
            double bossSnapRadiusSq = (SnapshotRadiusMeters * 1.8) * (SnapshotRadiusMeters * 1.8);
            bool useViewFocus = peerId == 1;
            foreach (var m in Mobs.Values)
            {
                if (!m.entity.IsAlive && m.entity.DeathCorpseTimer <= 0) continue;
                if (m.zoneId != "world" && !ZoneSpace.Same(m.zoneId, session.ZoneId)) continue;
                double limitSq = m.entity.IsBoss ? bossSnapRadiusSq : snapRadiusSq;
                double dx = m.entity.X - session.Entity.X;
                double dz = m.entity.Z - session.Entity.Z;
                // Boss thế giới luôn được gửi cho người chơi cùng map để minimap có thể đánh dấu vị trí.
                bool inHeroRange = (m.entity.IsBoss && ZoneSpace.Same(m.zoneId, session.ZoneId))
                    || dx * dx + dz * dz <= limitSq;
                bool inCamRange = false;
                if (!inHeroRange && useViewFocus)
                {
                    double cdx = m.entity.X - ViewFocusPos.X;
                    double cdz = m.entity.Z - ViewFocusPos.Y;
                    inCamRange = cdx * cdx + cdz * cdz <= limitSq;
                }
                if (!inHeroRange && !inCamRange) continue;
                if (!_snapTokenCache.TryGetValue(m.entity, out var tok))
                {
                    tok = FormattableString.Invariant(
                        $"M|{m.entity.Id}|{m.entity.Name}|{m.entity.Level}|{m.entity.X:F2}|{m.entity.Z:F2}|{m.entity.CurrentHp:F0}|{m.entity.GetEffectiveStats().MaxHp:F0}|{(m.entity.IsBoss ? 1 : 0)}|{m.entity.UnitTypeId}|{m.entity.FacingDeg:F0}|{m.entity.ChuyenSinh}|{m.entity.AnimState}|{m.entity.ActionSeq}");
                    _snapTokenCache[m.entity] = tok;
                }
                parts.Add(tok);
            }
            foreach (var l in GroundLoots.Values.Where(l => CanSeeLoot(session,l)))
            {
                if (l.IsGatherNode)
                {
                    double gdx = l.X - session.Entity.X, gdz = l.Z - session.Entity.Z;
                    bool near = gdx * gdx + gdz * gdz <= snapRadiusSq;
                    if (!near && useViewFocus)
                    {
                        double cdx = l.X - ViewFocusPos.X, cdz = l.Z - ViewFocusPos.Y;
                        near = cdx * cdx + cdz * cdz <= snapRadiusSq;
                    }
                    if (!near) continue;
                }
                string lootItemKey = l.IsResourceChest ? "I06W" : !string.IsNullOrEmpty(l.ItemId) ? l.ItemId : "silver";
                parts.Add(FormattableString.Invariant($"L|{l.LootId}|{l.DisplayName}|{(int)l.Rarity}|{l.X:F2}|{l.Z:F2}|0|0|{lootItemKey}"));
            }

            string payload = string.Join(";", parts);
            if (peerId == 1)
            {
                LastSnapshotHostTime = _hostSimTime;
                OnStateSnapshotReceived?.Invoke(payload);
            }
            else
            {
                long sequence = ++_frameSequence;
                if (!_snapEncoders.TryGetValue(peerId, out var encoder))
                    _snapEncoders[peerId] = encoder = new SnapshotDelta.Encoder();
                byte[] bytes = NetCodec.Pack(encoder.Encode(sequence, payload));
                if (bytes.Length > SnapshotFrames.MaxBytes)
                {
                    GD.PushError($"[Snapshot] Oversized frame ({bytes.Length} bytes) for peer {peerId}");
                    continue;
                }
                PlaytestRecorder.Active?.SnapshotSent(bytes.Length);
                int index = 0;
                foreach (byte[] part in SnapshotFrames.Split(bytes))
                    RpcId(peerId, MethodName.RpcReceiveSnapshot, sequence, _hostSimTime, bytes.Length, index++, part);
            }
        }
    }

    // ---- Handshake & Registration ----

    private void OnPeerConnected(long id)
    {
        if (IsHost) OnSystemMessage?.Invoke($"Người chơi #{id} đã kết nối (chờ xác thực phiên bản...).");
    }

    private void OnPeerDisconnected(long id)
    {
        if (IsHost && Sessions.TryGetValue(id, out var s))
        {
            _checkpoints.Remove(id);
            Sessions.Remove(id);
            _lastPushedSignature.Remove(id);
            _snapEncoders.Remove(id);
            HandlePeerDisconnectDuringStageVote(id);
            OnSystemMessage?.Invoke($"{s.Entity.Name} đã thoát.");
        }
    }

    private void OnConnectedToServer() { OnSystemMessage?.Invoke("Đã kết nối máy chủ! Đang xác thực..."); OnJoinConnected?.Invoke(); }
    private void OnConnectionFailed() { OnSystemMessage?.Invoke("Kết nối thất bại. Kiểm tra IP Radmin và cổng 7777."); OnJoinFailed?.Invoke("connection"); }

    public void SendJoinHandshake(string playerId, string charName, string sectId, string branch, bool testMaxLevel = true, string? versionOverride = null)
    {
        byte[] packet = Array.Empty<byte>();
        _slot = null;
        if (!testMaxLevel)
        {
            try
            {
                var data = ReadLocal(playerId);
                if (data != null) packet = NetCodec.Pack(PersonalSave.Snapshot(data));
                _slot = playerId;
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[Save] Join: {ex.GetType().Name}");
                OnHandshakeResult?.Invoke(false, "Không đọc được bản lưu cá nhân. Hãy kiểm tra file lưu.");
                return;
            }
        }
        RpcId(1, MethodName.RpcHandshake, versionOverride ?? $"{GameVersion}/p{NetProtocol.Version}", Content.ContentHash, playerId, charName, sectId, branch, testMaxLevel, packet);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcHandshake(string clientVersion, string clientHash, string playerId, string charName, string sectId, string branch, bool testMaxLevel, byte[] packet)
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (clientVersion != $"{GameVersion}/p{NetProtocol.Version}" || (!string.IsNullOrEmpty(Content.ContentHash) && clientHash != Content.ContentHash))
        {
            RpcId(sender, MethodName.RpcHandshakeResult, false, $"Sai phiên bản/giao thức/dữ liệu! Host={GameVersion}/p{NetProtocol.Version}/{Content.ContentHash}, bạn={clientVersion}/{clientHash}");
            return;
        }
        if (Sessions.ContainsKey(sender)) return;
        PlayerSession s;
        try
        {
            var data = packet.Length == 0 ? null : PersonalSave.Read(packet, playerId);
            if (!CharacterNameValidator.AvailableForJoin(playerId, Array.Empty<string>()) ||
                CharacterNameValidator.Validate(charName) != null ||
                !Content.Sects.TryGetValue(sectId, out var sect) || !sect.Branches.Any(b => b.Id == branch) ||
                data != null && (testMaxLevel || data.SectId != sectId || data.Branch != branch || data.CharacterName != charName))
                throw new InvalidDataException();
            s = RegisterPlayerInternal(sender, playerId, charName, sectId, branch, testMaxLevel, data);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Save] Rejected peer {sender}: {ex.GetType().Name}");
            RpcId(sender, MethodName.RpcHandshakeResult, false, "Không thể nạp nhân vật này vào phòng.");
            return;
        }
        RpcId(sender, MethodName.RpcHandshakeResult, true, $"Chào mừng {s.Entity.Name} gia nhập giang hồ!");
        SendEventNpcsTo(sender);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcHandshakeResult(bool ok, string msg) { OnSystemMessage?.Invoke(msg); OnHandshakeResult?.Invoke(ok, msg); }

    private PlayerSession RegisterPlayerInternal(long peerId, string playerId, string charName, string sectId, string branch,
        bool testMaxLevel = true, CharacterSaveData? loaded = null)
    {
        if (peerId == 1 && !testMaxLevel) loaded = ReadLocal(playerId);
        var session = new PlayerSession
        {
            PeerId = peerId,
            PlayerId = playerId,
            ZoneId = loaded?.ZoneId ?? "bien_kinh",
            Inventory = loaded?.Inventory ?? new Inventory(),
            Progression = loaded?.Progression ?? new ProgressionState(),
            Quests = loaded?.Quests ?? new List<QuestProgress>(),
            IsDebugTestMode = testMaxLevel,
            AutoCastSkillId = loaded?.AutoCastSkillId ?? "",
            AutoPlay = loaded?.AutoPlay ?? new Core.AutoPlay.AutoPlayConfig()
        };

        if (loaded != null && Content.Sandbox is { } saveCatalog)
        {
            var restored = saveCatalog.RestoreLegacyGear(session.Inventory);
            if (restored.Converted + restored.Unresolved > 0)
                GD.Print($"[VLKT] Legacy gear: converted={restored.Converted}, preserved={restored.Unresolved}");
        }
        session.Progression.EnterActivityMatch(_activityMatchId);
        var sect = Content.Sects.GetValueOrDefault(loaded?.SectId ?? sectId);
        var resolvedBranchDef = sect?.Branches.FirstOrDefault(b => b.Id == (loaded?.Branch ?? branch)) ?? sect?.Branches.FirstOrDefault();
        if (loaded != null) SkillIdMigration.MigrateForBranch(loaded.SkillLevels, resolvedBranchDef, Content.Skills);

        session.Entity = new CombatEntity
        {
            Id = $"player_{peerId}",
            Name = loaded?.CharacterName ?? charName,
            SectId = loaded?.SectId ?? sectId,
            Branch = loaded?.Branch ?? branch,
            IsPlayer = true,
            Team = 0,
            Level = loaded?.Level ?? 1,
            Exp = loaded?.Exp ?? 0,
            ChuyenSinh = session.Progression.ChuyenSinh,
            SkillPoints = loaded?.SkillPoints ?? 5,
            X = (loaded != null && (Math.Abs(loaded.PosX) > 0.1 || Math.Abs(loaded.PosZ) > 0.1)) ? loaded.PosX : -316.0,
            Z = (loaded != null && (Math.Abs(loaded.PosX) > 0.1 || Math.Abs(loaded.PosZ) > 0.1)) ? loaded.PosZ : 328.0,
            Potentials = loaded?.Potentials ?? new PotentialStats { UnspentPoints = 4 } /* map gốc: cấp 1 có 4 điểm (qJ), trần 2 (qt) */,
            SkillLevels = loaded?.SkillLevels ?? new Dictionary<string, int>(),
            BaseStats = new CombatStats
            {
                // Khởi tạo anh hùng như map gốc (dòng ~84365): EL 100, E6 100, E7 1,5; unit anh hùng 0 mana, 0 công gốc.
                // 10 điểm sẵn mỗi tiềm năng cộng ở CombatEntity (JassCombatCurves.StartingPotential).
                MaxHp = 100,
                MaxMp = 0,
                NgoaiCong = 0,
                NoiKich = 0,
                NgoaiPhong = 0,
                NoiPhong = 0,
                ChinhXac = 100,
                StBaoKichPct = 1.5,
                Element = sect?.Element ?? ElementType.Kim,
                // Tốc chạy gốc anh hùng: unit H000..H00I umvs 280, JASS SaveReal(oh, $118); trần đi bộ 522 ($20A, z8K).
                TocChay = JassCombatCurves.HeroBaseMoveSpeed
            }
        };

        if (testMaxLevel)
        {
            DebugLoadout.ApplyDebugLevel100(session.Entity, session.Inventory, session.Progression, Content, sectId, branch, out string summary);
            SendSystemMsgToPeer(peerId, summary);
        }
        else
        {
            var branchDef = sect?.Branches.FirstOrDefault(b => b.Id == session.Entity.Branch) ?? sect?.Branches.FirstOrDefault();
            if (branchDef != null && branchDef.SkillIds.Count > 0 && !session.Entity.SkillLevels.ContainsKey(branchDef.SkillIds[0]))
            {
                session.Entity.SkillLevels[branchDef.SkillIds[0]] = 1;
            }
            if (loaded == null)
            {
                session.Inventory.AddItem("pot_hp_1", 5);
                session.Inventory.AddItem("pot_mp_1", 5);
                session.Inventory.AddItem("wpn_tan_thu", 1, stackable: false);
            }
            if (session.Progression.CompanionTraining.Active != null && session.Companion == null)
                SpawnCompanion(session);
            RefreshEntityModifiers(session);
            session.Entity.CurrentHp = loaded?.CurrentHp > 0 ? loaded.CurrentHp : session.Entity.GetEffectiveStats().MaxHp;
            session.Entity.CurrentMp = loaded?.CurrentMp > 0 ? loaded.CurrentMp : session.Entity.GetEffectiveStats().MaxMp;
        }

        // Bản lưu cũ có thể đứng trong tường mới (khối chặn đường của map): đẩy ra ô đi được gần nhất.
        (session.Entity.X, session.Entity.Z) = ResolveWalkablePos(session.Entity.X, session.Entity.Z);
        Sessions[peerId] = session;
        Checkpoint(session);
        return session;
    }

    public void SendSwitchSectDebug(string sectId, string branchId)
    {
        if (IsHost)
        {
            string msg = ActionSwitchSectDebug(1, sectId, branchId);
            SendSystemMsgToPeer(1, msg);
        }
        else
        {
            RpcId(1, MethodName.RpcRequestSwitchSectDebug, sectId, branchId);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcRequestSwitchSectDebug(string sectId, string branchId)
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        string msg = ActionSwitchSectDebug(sender, sectId, branchId);
        SendSystemMsgToPeer(sender, msg);
    }

    public string ActionSwitchSectDebug(long peerId, string sectId, string branchId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!s.IsDebugTestMode) return "Chỉ hỗ trợ đổi môn phái nhanh trong bản Debug Test Level 100.";
        if (!DebugLoadout.ApplyDebugLevel100(s.Entity, s.Inventory, s.Progression, Content, sectId, branchId, out string summary))
            return summary;
        s.AutoAttackTargetMobId = "";
        OnAudioEvent?.Invoke("levelup");
        return summary;
    }

    public void RefreshEntityModifiers(PlayerSession s)
    {
        s.Entity.ExternalModifiers.Clear();
        s.Entity.ExternalModifiers.AddRange(s.Inventory.CollectEquipmentModifiers(Content.Items, Content.Sets, s.Entity));
        s.Entity.BaseStats.IsDuongMonMountedWithoutKyThuat = s.Entity.SectId == "duong_gia";
        s.Entity.ExternalModifiers.AddRange(s.Progression.GetProgressionModifiers(s.Entity.SectId, s.Entity.Branch));
        s.Entity.BaseStats.IsMounted = s.Inventory.Equipped.ContainsKey(EquipSlot.Mount);
        ApplyStableMount(s);
        SyncMatTichSkill(s);
    }

    /// <summary>Đồng bộ cấp kỹ năng ô 14 (DMp) và tầng Mật Tịch Cao Cấp (rl) theo JASS oJ0mi.</summary>
    private void SyncMatTichSkill(PlayerSession s)
    {
        SyncYeuQuyet(s);
        s.Entity.MatTichTier = s.Progression.MatTichTier;
        s.Entity.MatTichCaoCapLevel = s.Progression.MatTichCaoCapLevel;
        if (!Content.Sects.TryGetValue(s.Entity.SectId, out var sect)) return;
        var branch = sect.Branches.FirstOrDefault(b => b.Id == s.Entity.Branch) ?? sect.Branches.FirstOrDefault();
        if (branch == null) return;
        string? mtSkillId = branch.SkillIds.FirstOrDefault(id => Content.Skills.TryGetValue(id, out var sk) && sk.IsMatTich);
        if (mtSkillId == null) return;
        int mtLv = s.Progression.MatTichSkillLevel;
        if (s.Inventory.Equipped.TryGetValue(EquipSlot.Book, out var book))
            mtLv = Math.Max(mtLv, Math.Clamp(1 + book.EnhanceLevel, 1, 10));
        if (mtLv > 0)
            s.Entity.SkillLevels[mtSkillId] = mtLv;
        else if (!s.Entity.FreeCasting)
            s.Entity.SkillLevels.Remove(mtSkillId);
    }

    // ---- Player Movement, Attack, Skills, Loot ----

    /// <summary>Dự đoán di chuyển của nhân vật mình trên máy khách (host không cần: đã đọc thẳng vị trí gốc).</summary>
    public LocalMovePredictor LocalMove { get; } = new();

    public void SendMoveOrder(float x, float z)
    {
        StopClientChase();
        if (IsHost) HandleMoveOrder(1, x, z);
        else
        {
            RpcId(1, MethodName.RpcRequestMove, x, z);
            if (_mirrorSession is { } ms && !ms.Entity.IsDancing && (_lastLiveSelf?.CanMove ?? true)) LocalMove.Order(Pathing, x, z);
        }
    }

    // Lệnh đi phải tới host: gửi tin cậy trên kênh riêng để mất gói không làm nhân vật bị kéo lùi,
    // và không phải chờ sau các gói tin cậy khác (sự kiện combat, giao diện) trên kênh mặc định.
    public const int MoveOrderChannel = 2;

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = MoveOrderChannel)]
    private void RpcRequestMove(float x, float z) { if (IsHost) HandleMoveOrder(Multiplayer.GetRemoteSenderId(), x, z); }

    private void HandleMoveOrder(long peerId, float x, float z)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return;
        if (s.Death.IsDead || BusyWithWork(s) || s.ReturnScroll != null) return;
        // Đang múa (YeC2): map gốc zww/Vjf huỷ mọi lệnh đi/đánh.
        if (s.Entity.IsDancing) return;
        Combat?.InterruptChannel(s.Entity);
        s.AutoAttackTargetMobId = "";
        s.AttackMoveDest = null;
        // Giữ chuột phải gửi lệnh liên tục: mỗi lệnh là một lần A* (cộng dò cổng dịch chuyển nếu không tới được).
        // Trong lúc chờ hồi tìm đường chỉ ghi nhận đích mới nhất, khung vật lý sẽ áp khi hết hồi.
        if (s.RepathCooldown > 0 && s.HasMoveOrder)
        {
            s.PendingMove = (x, z);
            return;
        }
        s.PendingMove = null;
        IssueMoveOrder(s, x, z, forceRecompute: false);
    }

    public void SendAttackMob(string mobId)
    {
        LocalMove.Cancel();
        if (IsHost) HandleAttackMob(1, mobId);
        else
        {
            RpcId(1, MethodName.RpcRequestAttackMob, mobId);
            StartClientChase(mobId);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcRequestAttackMob(string mobId) { if (IsHost) HandleAttackMob(Multiplayer.GetRemoteSenderId(), mobId); }

    private void HandleAttackMob(long peerId, string mobId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return;
        if (s.Death.IsDead || BusyWithWork(s) || s.ReturnScroll != null) return;
        // Đang múa (YeC2): map gốc zww/Vjf huỷ mọi lệnh đi/đánh.
        if (s.Entity.IsDancing) return;
        Combat?.InterruptChannel(s.Entity);
        s.AutoAttackTargetMobId = mobId;
        s.AttackMoveDest = null;
        s.PendingMove = null;
    }

    public void SendPickupLoot(string lootId)
    {
        StopClientChase();
        LocalMove.Cancel();
        if (IsHost) HandlePickupLoot(1, lootId);
        else RpcId(1, MethodName.RpcRequestPickupLoot, lootId);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcRequestPickupLoot(string lootId) { if (IsHost) HandlePickupLoot(Multiplayer.GetRemoteSenderId(), lootId); }

    private void HandlePickupLoot(long peerId, string lootId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return;
        if (s.Death.IsDead || BusyWithWork(s) || s.ReturnScroll != null) return;
        if (string.IsNullOrEmpty(lootId) || !GroundLoots.TryGetValue(lootId, out var loot) || !CanSeeLoot(s,loot)) return;
        Combat?.InterruptChannel(s.Entity);
        s.PendingMove = null;
        if (!(double.Hypot(loot.X - s.Entity.X, loot.Z - s.Entity.Z) <= 6.0))
        {
            AssignMovePath(s, loot.X, loot.Z, forceRecompute: true);
            return;
        }
        if (loot.IsResourceChest) { BeginChest(s,loot); return; }
        if (loot.IsGatherNode) { BeginGather(s,loot); return; }
        if (!string.IsNullOrEmpty(loot.ItemId))
        {
            var itemDef = Content.Items.GetValueOrDefault(loot.ItemId);
            bool stackable = itemDef == null || itemDef.Slot == EquipSlot.None;
            if (!s.Inventory.AddItem(loot.ItemId, loot.Quantity, stackable))
            {
                OnAudioEvent?.Invoke("error");
                SendSystemMsgToPeer(peerId, $"Không thể gộp thêm {loot.DisplayName}.");
                return;
            }
        }
        if (loot.Silver > 0) s.Inventory.Silver += loot.Silver;
        GroundLoots.Remove(lootId);
        OnAudioEvent?.Invoke(loot.Silver > 0 && string.IsNullOrEmpty(loot.ItemId) ? "gold" : "loot");
        SendSystemMsgToPeer(peerId, $"Đã nhặt: {loot.DisplayName}");
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }

    public void SendCastSkill(string skillId, string targetId, float tx, float tz)
    {
        StopClientChase();
        // Chiêu gồng / vũ đạo: nhân vật đứng tại chỗ ngay, không chờ host báo CanMove=false.
        if (Content.Skills.TryGetValue(skillId, out var castSk) && (castSk.Cast is { ChannelSeconds: > 0 } || castSk.Dance != null))
            LocalMove.Cancel();
        if (IsHost) HandleCastSkill(1, skillId, targetId, tx, tz);
        else
        {
            if (Content.Skills.GetValueOrDefault(skillId)?.Cast is { HoldSeconds: > 0 })
                LocalMove.Cancel();
            RpcId(1, MethodName.RpcRequestCastSkill, skillId, targetId, tx, tz);
            // Diễn động tác ngay trên máy mình (host vẫn quyết định; sai thì MainController huỷ khi hết hạn chờ).
            if (_mirrorSession is { } ms && Content.Skills.TryGetValue(skillId, out var predicted)
                && CastAnimationPrediction.PredictAnimState(predicted, ms.Entity, !string.IsNullOrEmpty(targetId)) is { } anim)
                OnLocalCastPredicted?.Invoke(anim, tx, tz);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcRequestCastSkill(string skillId, string targetId, float tx, float tz)
    {
        if (IsHost) HandleCastSkill(Multiplayer.GetRemoteSenderId(), skillId, targetId, tx, tz);
    }

    private void HandleCastSkill(long peerId, string skillId, string targetId, float tx, float tz)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return;
        if (s.Death.IsDead || BusyWithWork(s) || s.ReturnScroll != null) return;
        if (!Content.Skills.TryGetValue(skillId, out var skill)) return;
        EnsureCombatWorld();

        CombatEntity? target = null;
        if (!string.IsNullOrEmpty(targetId) && Mobs.TryGetValue(targetId, out var mt)) target = mt.entity;
        else if (targetId?.StartsWith("player_") == true) target = Sessions.Values.FirstOrDefault(o => o.Entity.Id == targetId)?.Entity;
        else if (!string.IsNullOrEmpty(targetId)) target = Combat?.Summons.FirstOrDefault(p => p.Id == targetId && p.IsAlive);

        string err = "";
        if (Combat != null && Combat.TryCast(s.Entity, skill, target, tx, tz, out var castRes, out err) && castRes != null)
        {
            s.AttackSwing.Cancel(); // lệnh ra chiêu cắt đòn đánh thường đang vung, như WC3
            // Client: gửi snapshot ngay khung sau để động tác ra chiêu hiện sớm (thay vì chờ tới 50ms của chu kỳ 20 Hz).
            if (peerId != 1) _snapshotAccum = 1.0 / SnapshotRateHz;
            if (skill.CommandsPet.Length > 0) CommandPet(s, skill.CommandsPet, target, tx, tz);

            if (Combat.IsChanneling(s.Entity) || s.Entity.IsDancing)
            {
                // Lệnh gồng thay mọi lệnh đi/đánh đang có, kể cả lệnh chờ tìm đường và đích qua cổng.
                if (s.IsDebugTestMode && (s.HasMoveOrder || s.PendingMove.HasValue))
                    GD.Print($"[CAST_MOVE_CANCEL] peer={peerId} skill={skillId} pending={s.PendingMove.HasValue}");
                _portalPendingGoal.Remove(peerId);
                s.PendingMove = null;
                s.HasMoveOrder = false;
                s.MoveWaypoints.Clear();
                s.AutoAttackTargetMobId = "";
                s.AttackMoveDest = null;
            }
            OnAudioEvent?.Invoke("skill");
        }
        else if (!string.IsNullOrEmpty(err))
        {
            SendSystemMsgToPeer(peerId, err);
            OnAudioEvent?.Invoke("error");
        }
    }

    private void HandleMobKilled(PlayerSession killer, CombatEntity mob)
    {
        mob.AnimState = "Death";
        mob.DeathCorpseTimer = 1.6;
        GrantEliteKillBonus(killer, mob);
        OnWorldMobKilled(killer, mob);
        OnCaoThuKilled(killer, mob);
        HkhOnKill(killer, mob);
        Content.Mobs.TryGetValue(mob.UnitTypeId, out var def);
        GrantKillExperience(killer, mob, Content.Sandbox?.Units.GetValueOrDefault(def?.RawUnitId ?? mob.UnitTypeId));

        // Static dummy (Cọc Gỗ, Cơ Quan Mộc Nhân, Tháp Canh...) không rớt đồ hay tiền.
        bool currencyAwarded = false;
        if (!mob.IsStaticDummy)
        {
            string dropId = !string.IsNullOrEmpty(mob.DropTableId) ? mob.DropTableId : (def?.DropTableId ?? "");
            if (!string.IsNullOrEmpty(dropId) && Content.DropTables.TryGetValue(dropId, out var dt))
            {
                bool isDungeonEntity = mob.Id.StartsWith("dg_mob_") || mob.Id.StartsWith("dg_boss_") || mob.Id.StartsWith("dg_add_") || mob.Id.StartsWith("dg_chest_");
                // JASS already scales these rolls by effective rebirths.
                int effectiveCs = isDungeonEntity && ActiveDungeon != null ? ActiveDungeon.EffectiveChuyenSinh : killer.Entity.ChuyenSinh;
                if (isDungeonEntity && ActiveDungeon != null)
                {
                    if (DungeonRewards.Manual(mob.UnitTypeId, killer.Entity.ChuyenSinh, effectiveCs) is int book
                        && ResolveJassItem(book) is { } id)
                    {
                        DungeonRewards.Give(killer.Inventory, id);
                        SendSystemMsgToPeer(killer.PeerId, $"Thưởng phụ bản: {Content.Items[id].Name}.");
                        GD.Print($"[DungeonLoot] unit={mob.UnitTypeId} manual={book} peer={killer.PeerId}");
                        currencyAwarded = true;
                    }
                    if (ActiveDungeon.Def.Id == "cuu_tang_yeu_thap" && mob.IsBoss && _rng.Next(101) <= 15
                        && ResolveJassItem(451) is { } notebook)
                    {
                        DungeonRewards.Give(killer.Inventory, notebook);
                        currencyAwarded = true;
                    }
                    if (dropId == "drop_npd_chest")
                    {
                        string reward = DungeonRewards.OpenNhatPhamChest(killer.Inventory, killer.Progression, _rng);
                        SendSystemMsgToPeer(killer.PeerId, $"Bảo Rương Nhất Phẩm Đường: {reward}.");
                        GD.Print($"[DungeonLoot] chest={dropId} peer={killer.PeerId} reward={reward}");
                        currencyAwarded = true;
                    }
                }
                var roll = isDungeonEntity && ActiveDungeon != null
                    ? DungeonRewards.RollKill(ActiveDungeon, Content.DropTables, dt,
                        mob.Id.StartsWith("dg_boss_"), mob.Id.StartsWith("dg_mob_"), _rng, Sessions.Count)
                    : dt.RollDetailed(killer.Entity.GetEffectiveStats().MayMan, _rng, effectiveCs: effectiveCs, playerCount: Sessions.Count);

                if (roll.Silver > 0 || roll.Gold > 0)
                {
                    var recipients = Sessions.Values
                        .Where(p => p.PeerId == killer.PeerId
                            || (!isDungeonEntity && !dropId.StartsWith("drop_thb_") && ZoneSpace.Same(p.ZoneId, killer.ZoneId) && !p.Death.IsDead && double.Hypot(p.Entity.X - mob.X, p.Entity.Z - mob.Z) <= 35.0))
                        .ToList();
                    int partyCount = Math.Max(1, recipients.Count);
                    int silverEach = roll.Silver > 0 ? Math.Max(1, roll.Silver / partyCount) : 0;
                    int goldEach = roll.Gold > 0 ? Math.Max(1, roll.Gold / partyCount) : 0;

                    foreach (var p in recipients)
                    {
                        if (silverEach > 0) p.Inventory.Silver += silverEach;
                        if (goldEach > 0) p.Inventory.Gold += goldEach;
                        if (goldEach > 0 || mob.IsBoss)
                        {
                            string rewardText = (silverEach > 0 && goldEach > 0)
                                ? $"+{silverEach:N0} Bạc, +{goldEach:N0} Vàng"
                                : goldEach > 0 ? $"+{goldEach:N0} Vàng" : $"+{silverEach:N0} Bạc";
                            SendSystemMsgToPeer(p.PeerId, $"Chiến lợi phẩm từ {mob.Name}: {rewardText}.");
                        }
                    }
                    if (goldEach > 0 || mob.IsBoss) OnAudioEvent?.Invoke("gold");
                    currencyAwarded = true;
                }

                int k = 0;
                foreach (var (itemId, qty) in roll.Items)
                {
                    var itemDef = Content.Items.GetValueOrDefault(itemId);
                    double angle = isDungeonEntity ? k * Math.Tau / roll.Items.Count : k * 1.5;
                    double radius = isDungeonEntity ? Math.Clamp(roll.Items.Count * 0.45, 1.1, 4) : 1.1;
                    var (x, z) = ResolveWalkablePos(mob.X + Math.Cos(angle) * radius, mob.Z + Math.Sin(angle) * radius);
                    var l = new GroundLoot
                    {
                        DungeonInstanceId = isDungeonEntity ? ActiveDungeon?.InstanceId : null,
                        DungeonStage = ActiveDungeon?.CurrentStageIndex ?? -1,
                        ZoneId = killer.ZoneId, ItemId = itemId, Quantity = qty,
                        DisplayName = itemDef?.Name ?? itemId,
                        Rarity = itemDef?.Rarity ?? ItemRarity.Green,
                        X = x, Z = z
                    };
                    GroundLoots[l.LootId] = l;
                    k++;
                }
                if (isDungeonEntity && mob.IsBoss)
                    GD.Print($"[DungeonLoot] boss={mob.UnitTypeId} table={dropId} cs={effectiveCs} pos={mob.X:F1},{mob.Z:F1} drops={string.Join(", ", roll.Items)}");
            }
        }
        if (!mob.IsStaticDummy) DropCreepKillItems(killer, mob, def?.RawUnitId ?? mob.UnitTypeId);
        if (currencyAwarded)
        {
            PushAllPlayerStates();
            OnPlayerStateChanged?.Invoke();
        }

        foreach (var q in killer.Quests)
        {
            if (Content.Quests.TryGetValue(q.QuestId, out var qDef))
                q.RecordEvent("kill", mob.UnitTypeId, qDef);
        }
        RecordRepeatableKill(killer, mob);

        // Check active dungeon wave & boss progression
        if (ActiveDungeon != null && !ActiveDungeon.IsCompleted && !ActiveDungeon.IsFailed && ActiveDungeon.CurrentStage != null)
        {
            var curStg = ActiveDungeon.CurrentStage;

            if (mob.Id.StartsWith("dg_mob_") || mob.Id.StartsWith("dg_add_"))
            {
                if (HandleDungeonMobDeathMechanic(mob, killer, curStg))
                {
                    PushAllPlayerStates();
                    OnPlayerStateChanged?.Invoke();
                }
                else if (mob.Id.StartsWith("dg_mob_"))
                {
                    // Hồi sinh quái nếu ải cần nhiều lượt giết hơn số lượng sống đồng thời (vd Tàng Kiếm ải 1: 15/20, Nhất Phẩm Đường: 16/30)
                    if (curStg.MobRespawnSeconds > 0 && ActiveDungeon.RemainingWaveMobs > 1)
                    {
                        _dgPendingRespawns.Add((_dgStageElapsed + curStg.MobRespawnSeconds, mob.UnitTypeId,
                            curStg.MobCenterX ?? mob.HomeX, curStg.MobCenterZ ?? mob.HomeZ,
                            curStg.MobSpreadRadius, ResolveDungeonMobDropTableId(ActiveDungeon.Def, curStg)));
                    }

                    bool waveDone = ActiveDungeon.RecordWaveMobKilled();
                    if (waveDone)
                    {
                        if (!curStg.HasAnyBoss)
                        {
                            // Ải thuần quái (Thái Hư, Sát Thủ Đường 1-5/7-11/13-17, Yến Tiệc Long Môn 1-6, LSB Cọp Rừng...)
                            if (!string.IsNullOrWhiteSpace(curStg.DropTableId) && Content.DropTables.TryGetValue(curStg.DropTableId, out var stgDt))
                            {
                                void GrantStageTable(DropTable table)
                                {
                                    var roll = table.RollDetailed(killer.Entity.GetEffectiveStats().MayMan, _rng,
                                        effectiveCs: ActiveDungeon.EffectiveChuyenSinh, playerCount: Sessions.Count, dungeon: ActiveDungeon);
                                    foreach (var (itemId, qty) in roll.Items)
                                        DungeonRewards.Give(killer.Inventory, itemId, qty);
                                }
                                // zKA rolls the normal stage first, including on the final wave.
                                if (ActiveDungeon.Def.Id == "thai_hu")
                                {
                                    GrantStageTable(Content.DropTables["drop_thai_hu_stage"]);
                                    if (!ActiveDungeon.HasNextStage) GrantStageTable(Content.DropTables["drop_thai_hu_final"]);
                                }
                                else GrantStageTable(stgDt);
                            }
                            AdvanceOrCompleteDungeonStage(killer, mob.UnitTypeId);
                        }
                        else if (!curStg.BossSpawnsWithWave)
                        {
                            // Đã diệt đủ quái -> triệu hồi Boss (cùng quân mai phục nếu có cơ chế JASS)
                            if (curStg.MechanicType == "tmt_ai1_tu_mon")
                            {
                                for (int k = 0; k < 16; k++)
                                    SpawnSingleDungeonMob(ActiveDungeonZoneId, curStg, "n076", curStg.MobCenterX ?? mob.X, curStg.MobCenterZ ?? mob.Z, 12.0, "drop_tmt_mob", "dg_add_");
                            }
                            else if (curStg.MechanicType == "tmt_ai3_te_dan")
                            {
                                for (int k = 0; k < 20; k++)
                                    SpawnSingleDungeonMob(ActiveDungeonZoneId, curStg, "n078", curStg.MobCenterX ?? mob.X, curStg.MobCenterZ ?? mob.Z, 12.0, "drop_tmt_mob", "dg_add_");
                            }
                            else if (curStg.MechanicType == "tvtc_ai3_bao_ruong")
                            {
                                for (int k = 0; k < 15; k++)
                                    SpawnSingleDungeonMob(ActiveDungeonZoneId, curStg, "n07L", curStg.MobCenterX ?? mob.X, curStg.MobCenterZ ?? mob.Z, 12.0, "drop_tvtc_mob", "dg_add_");
                            }
                            SpawnCurrentDungeonStageBoss(ActiveDungeonZoneId);
                        }
                        else if (ActiveDungeon.RemainingBosses == 0)
                        {
                            AdvanceOrCompleteDungeonStage(killer, mob.UnitTypeId);
                        }
                    }
                    else if (ActiveDungeon.RemainingWaveMobs <= 3 || ActiveDungeon.RemainingWaveMobs % 5 == 0)
                    {
                        BroadcastChatAll("[Phụ Bản]", $"{curStg.Name}: còn {ActiveDungeon.RemainingWaveMobs}/{ActiveDungeon.TotalWaveMobs} mục tiêu.");
                    }
                    PushAllPlayerStates();
                    OnPlayerStateChanged?.Invoke();
                }
            }
            else if (mob.Id.StartsWith("dg_boss_"))
            {
                // Lương Sơn Bạc Ải 3 (L94618, L94629): Lý Quỳ chết -> gọi Lỗ Trí Thâm ngay; cả 2 chết -> gọi Lâm Xung ngay
                if (curStg.MechanicType == "lsb_ai3_ba_boss")
                {
                    if (mob.UnitTypeId == "n07Y")
                    {
                        var ltt = _dgPendingBosses.FirstOrDefault(p => p.boss.UnitId == "n07Z");
                        if (ltt.boss != null)
                        {
                            _dgPendingBosses.Remove(ltt);
                            SpawnDungeonBossEntity(ActiveDungeonZoneId, curStg, ltt.boss.UnitId, ltt.boss.Name, ltt.boss.Hp, ltt.boss.DropTableId, ltt.boss.SpawnX, ltt.boss.SpawnZ, ltt.bossIdx);
                        }
                    }
                    else if (mob.UnitTypeId == "n07Z")
                    {
                        var lx = _dgPendingBosses.FirstOrDefault(p => p.boss.UnitId == "n080");
                        if (lx.boss != null)
                        {
                            _dgPendingBosses.Remove(lx);
                            SpawnDungeonBossEntity(ActiveDungeonZoneId, curStg, lx.boss.UnitId, lx.boss.Name, lx.boss.Hp, lx.boss.DropTableId, lx.boss.SpawnX, lx.boss.SpawnZ, lx.bossIdx);
                        }
                    }
                }

                bool stageCleared = ActiveDungeon.RecordBossKilled();

                // Boss hồi sinh nhiều lần trong cùng ải (vd Tử Quang Các ải 2: Bá Kiều x3, L100868-100884)
                if (!stageCleared && curStg.BossRespawnCount > 1 && mob.UnitTypeId == curStg.BossUnitId && ActiveDungeon.RemainingBosses > 0)
                {
                    int nextKillNum = curStg.BossRespawnCount - ActiveDungeon.RemainingBosses + 1;
                    BroadcastChatAll("[Tử Quang Các]", $"{curStg.BossName} hồi sinh! (Lần {nextKillNum}/{curStg.BossRespawnCount})");
                    SpawnDungeonBossEntity(ActiveDungeonZoneId, curStg, curStg.BossUnitId, curStg.BossName, curStg.BossHp,
                        curStg.DropTableId, curStg.BossSpawnX, curStg.BossSpawnZ, nextKillNum);
                }
                else if (stageCleared)
                {
                    AdvanceOrCompleteDungeonStage(killer, mob.UnitTypeId);
                }
                else
                {
                    BroadcastChatAll("[Phụ Bản]", $"{curStg.Name}: còn {ActiveDungeon.RemainingBosses} Boss" + (ActiveDungeon.RemainingWaveMobs > 0 ? $" và {ActiveDungeon.RemainingWaveMobs} quái." : "."));
                }
                PushAllPlayerStates();
                OnPlayerStateChanged?.Invoke();
            }
        }
    }

    private void AdvanceOrCompleteDungeonStage(PlayerSession killer, string killedUnitId)
    {
        if (ActiveDungeon == null || ActiveDungeon.WaitingForNextStage) return;
        var prevStage = ActiveDungeon.CurrentStage;
        string finishedStageName = prevStage?.Name ?? "";
        if (!ReferenceEquals(_hkhStageRun, ActiveDungeon) || _hkhStageMark != ActiveDungeon.CurrentStageIndex)
        {
            _hkhStageRun = ActiveDungeon;
            _hkhStageMark = ActiveDungeon.CurrentStageIndex;
            foreach (var member in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId))
                HkhOnStage(member, ActiveDungeon.Def.Id, ActiveDungeon.CurrentStageIndex + 1);
        }
        int activity = ActiveDungeon.TakeStageActivity();
        foreach (var member in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId))
        {
            if (Content.Sandbox is { } data)
            {
                foreach (var group in data.RollPersonalRewards(ActiveDungeon, _rng).GroupBy(id => id))
                {
                    string reward = group.Key;
                    int quantity = group.Count();
                    DungeonRewards.Give(member.Inventory, reward, quantity);
                    SendSystemMsgToPeer(member.PeerId, $"Thưởng phụ bản: {Content.Items[reward].Name} x{quantity}.");
                    GD.Print($"[StageLoot] peer={member.PeerId} item={reward} qty={quantity}");
                }
            }
        }
        if (activity > 0)
        {
            foreach (var member in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId))
            {
                var hoatBatLines = HoatBatRules.Gain(member.Progression, activity);
                // Tử Quang Các / Yến Tiệc Long Môn đã rơi Hỏa Diệm qua RollPersonalRewards.
                if (Content.Sandbox is { } rewards && ActiveDungeon.Def.Id is not ("tu_quang_cac" or "yen_tiec_long_mon"))
                {
                    var ids=rewards.RollCheckpointRewards(ActiveDungeon.Def.Id,ActiveDungeon.CurrentStageIndex+1,_rng);
                    foreach (var id in ids)
                    {
                        var itemDef = Content.Items[id];
                        var loot = new GroundLoot
                        {
                            OwnerPeerId = member.PeerId,
                            ZoneId = ActiveDungeonZoneId,
                            ItemId = id,
                            Quantity = 1,
                            DisplayName = itemDef.Name,
                            Rarity = itemDef.Rarity,
                            X = killer.Entity.X,
                            Z = killer.Entity.Z,
                            DespawnTimer = 180
                        };
                        GroundLoots[loot.LootId] = loot;
                        SendSystemMsgToPeer(member.PeerId,$"Rơi trên mặt đất: {itemDef.Name}. Hãy nhặt phần thưởng.");
                        GD.Print($"[StageLoot] dungeon={ActiveDungeon.Def.Id} stage={ActiveDungeon.CurrentStageIndex+1} peer={member.PeerId} item={id} loot={loot.LootId}");
                    }
                }
                if (ActiveDungeon.Def.Id == "thai_hu" && Content.Sandbox is { } sandbox)
                {
                    string reward = sandbox.AwardThaiHuRing(member.Progression, ActiveDungeon.CurrentStageIndex+1, killedUnitId, _rng);
                    SendSystemMsgToPeer(member.PeerId, reward);
                    GD.Print($"[ThaiHu] stage={ActiveDungeon.CurrentStageIndex+1} unit={killedUnitId} {reward}");
                }
                SendSystemMsgToPeer(member.PeerId, $"{finishedStageName}: +{activity} Hoạt Bát.");
                foreach (var line in hoatBatLines.Skip(1)) SendSystemMsgToPeer(member.PeerId, line);

            }
            GD.Print($"[Dungeon] {ActiveDungeon.Def.Id} stage={ActiveDungeon.CurrentStageIndex+1} activity={activity}");
        }
        if (!ActiveDungeon.HasNextStage)
        {
            var remaining = GroundLoots.Values.Where(l => l.DungeonInstanceId == ActiveDungeon.InstanceId
                && l.DungeonStage == ActiveDungeon.CurrentStageIndex && l.ZoneId == ActiveDungeonZoneId).ToList();
            ActiveDungeon.CompleteCurrentStage();
            ClearStageAdvanceNpcAndVote();
            ResetDungeonStageRuntime();
            ClearDungeonMobs(includeBosses: false);
            if (prevStage != null) SpawnStageChests(ActiveDungeonZoneId, prevStage);
            string dgId = ActiveDungeon.Def.Id;
            string dgName = ActiveDungeon.Def.Name;
            double diffMul = ActiveDungeon.Difficulty == DungeonDifficulty.Hell ? 1.5 : 1.0;
            int rewardGold = (int)Math.Round(ActiveDungeon.Def.RewardGold * diffMul);
            long rewardCk = (long)Math.Round(ActiveDungeon.Def.RewardChanKhi * diffMul);
            long rewardExp = (long)Math.Round(ActiveDungeon.Def.RewardExp * diffMul);
            string ptKey = string.IsNullOrWhiteSpace(ActiveDungeon.Def.RewardPointKey) ? "hiep_nghia" : ActiveDungeon.Def.RewardPointKey;
            int ptAmt = (int)Math.Round(ActiveDungeon.Def.RewardPointAmount * diffMul);
            foreach (var ps in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId || p.PeerId == killer.PeerId))
            {
                ps.Inventory.Gold += rewardGold;
                ps.Progression.ChanKhi += rewardCk;
                ps.Progression.DungeonClears++;
                if (rewardExp > 0) ps.Progression.AddExp(ps.Entity, rewardExp, out _);
                ps.Progression.AddPoint(ptKey, GuildShop.DungeonPoints(ps.Progression,ptKey,ptAmt,DateTimeOffset.UtcNow));
                if (dgId == "thien_mon_tran") ps.Progression.AddPoint("quan_cong", (int)Math.Round(500 * diffMul));
                foreach (var q in ps.Quests)
                {
                    if (Content.Quests.TryGetValue(q.QuestId, out var qDef))
                        q.RecordEvent("dungeon", dgId, qDef);
                }
            }
            BroadcastChatAll("[Phụ Bản]", $"CHÚC MỪNG! Tổ đội đã hoàn thành {dgName}! Toàn đội nhận +{rewardGold:N0} Vàng, +{rewardCk:N0} Chân Khí, +{rewardExp:N0} EXP. Bấm 'Rời phụ bản' hoặc mở bản đồ (M) để về Biện Kinh.");
            string drops = string.Join(", ", remaining.Select(l => l.Quantity > 1 ? $"{l.DisplayName} ×{l.Quantity}" : l.DisplayName));
            Vector2 target = remaining.Count == 0 ? default : new((float)remaining[0].X, (float)remaining[0].Z);
            BroadcastDungeonResult(dgName, true, (int)(ActiveDungeon.Def.TimeLimitSeconds - ActiveDungeon.RemainingSeconds), ActiveDungeon.ActiveStages.Count, rewardGold, (int)Math.Min(int.MaxValue, rewardCk), drops: drops, target: target);
        }
        else
        {
            // Không tự ý biến sang ải mới liền: dọn quái còn lại & triệu hồi Sứ Giả Chuyển Ải để người chơi nhặt đồ xong mới biểu quyết qua ải.
            ResetDungeonStageRuntime();
            ClearDungeonMobs(includeBosses: true);
            if (prevStage != null) SpawnStageChests(ActiveDungeonZoneId, prevStage);
            ActiveDungeon.MarkStageClearedPendingAdvance();
            var nextStage = ActiveDungeon.NextStage!;
            var (nx, nz) = ResolveWalkablePos(killer.Entity.X + 2.4, killer.Entity.Z);
            BroadcastDungeonStageNpc(true, (float)nx, (float)nz, $"Sứ Giả Chuyển Ải ({nextStage.Name})");
            BroadcastChatAll("[Phụ Bản]", $"Đã vượt qua {finishedStageName}! Hãy nhặt hết vật phẩm rồi đối thoại với Sứ Giả Chuyển Ải để sang {nextStage.Name} (tất cả thành viên đồng ý mới chuyển).");
            PushAllPlayerStates();
        }
    }

    private void PerformAdvanceToNextDungeonStage()
    {
        if (ActiveDungeon == null || !ActiveDungeon.HasNextStage) return;
        var prevStage = ActiveDungeon.CurrentStage;
        ClearStageAdvanceNpcAndVote();
        ClearDungeonMobs(includeBosses: true);
        ActiveDungeon.CompleteCurrentStage();
        var nextStage = ActiveDungeon.CurrentStage!;
        BroadcastChatAll("[Phụ Bản]", $"Tổ đội đồng thuận tiến vào {nextStage.Name} ({ActiveDungeon.CurrentStageIndex + 1}/{ActiveDungeon.ActiveStages.Count}) — {nextStage.ObjectiveText}");
        double prevX = prevStage?.PlayerSpawnX ?? ActiveDungeon.Def.EntryX;
        double prevZ = prevStage?.PlayerSpawnZ ?? ActiveDungeon.Def.EntryZ;
        double nextX = nextStage.PlayerSpawnX ?? ActiveDungeon.Def.EntryX;
        double nextZ = nextStage.PlayerSpawnZ ?? ActiveDungeon.Def.EntryZ;
        double stageMoveDist = Math.Sqrt((nextX - prevX) * (nextX - prevX) + (nextZ - prevZ) * (nextZ - prevZ));
        if (stageMoveDist > 3.0)
            TeleportPartyToDungeonStage(ActiveDungeonZoneId, nextStage, $"{ActiveDungeon.Def.Name} — {nextStage.Name}");
        SpawnCurrentDungeonStageWave(ActiveDungeonZoneId);
        PushAllPlayerStates();
    }

    // ---- Interactive UI / NPC Actions (Host-Authoritative) ----

    public string ActionAllocatePotential(long peerId, string statCode, int amt)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        s.Entity.Potentials.TryAllocate(statCode, amt, out string msg);
        RefreshEntityModifiers(s);
        return msg;
    }

    public string ActionUpgradeSkill(long peerId, string skillId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!Content.Skills.TryGetValue(skillId, out var sk)) return "Không tìm thấy kỹ năng.";
        if (s.Entity.TryLearnSkill(sk, out string reason))
            return $"Đã nâng {sk.Name} lên cấp {s.Entity.SkillLevels[skillId]}!";
        // Thông báo lý do dùng tên kỹ năng thay cho mã nội bộ
        if (!string.IsNullOrEmpty(sk.PrereqSkillId) && Content.Skills.TryGetValue(sk.PrereqSkillId, out var pre))
            reason = reason.Replace(sk.PrereqSkillId, pre.Name);
        return reason;
    }

    public string ActionBuyItem(long peerId, string itemId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!Content.Items.TryGetValue(itemId, out var item)) return "Không tìm thấy vật phẩm.";
        if (!s.Inventory.CanAffordSilver(item.BuyPriceSilver)) return $"Không đủ ngân lượng (cần {item.BuyPriceSilver} bạc, tính cả vàng).";
        if (!s.Inventory.AddItem(item.Id, 1, stackable: item.Slot == EquipSlot.None)) return "Không thể thêm vào chồng vật phẩm.";
        s.Inventory.TrySpendSilver(item.BuyPriceSilver);
        OnAudioEvent?.Invoke("gold");
        return $"Đã mua {item.Name} (-{item.BuyPriceSilver} bạc).";
    }

    private bool TickReturnScroll(PlayerSession s, double delta)
    {
        if (s.ReturnScroll is not { } scroll) return false;
        s.ReturnSeconds -= delta;
        if (s.ReturnSeconds > 0) return true;
        string zone = scroll.Name == "Biện Kinh" ? "bien_kinh" : "toan_map";
        var runTo = s.ReturnRunTo;
        MoveSessionTo(s, zone, scroll.X, scroll.Z, scroll.Name);
        ClearEmptyDungeon();
        if (runTo is { } goal) SuMonRunTo(s, goal);
        GD.Print($"[TownScroll] peer={s.PeerId} destination={scroll.Name} pos={s.Entity.X},{s.Entity.Z}");
        return true;
    }

    public string ActionUseOrEquipItem(long peerId, string instanceId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        var inst = s.Inventory.Bag.FirstOrDefault(i => i.InstanceId == instanceId);
        if (inst == null || !Content.Items.TryGetValue(inst.ItemId, out var def)) return "Không tìm thấy vật phẩm.";
        if (s.ReturnScroll != null) return "Đang dùng Hồi Thành Phù.";
        if (TownScroll.FromIndex(JassIndexOfItem(def.Id)) is { } scroll)
        {
            if (!CanBeginReturn(s)) return "Không thể hồi thành lúc này.";
            if (!s.Inventory.RemoveItem(def.Id)) return "Không còn Hồi Thành Phù.";
            return BeginReturn(s, scroll, TownScroll.Duration);
        }
        if (JassIndexOfItem(def.Id) == 416) return BreakNpdShield(s, def);
        if (JassIndexOfItem(def.Id) is int jass && MapSummon.KindFor(jass) is > 0 and var summon)
            return UseSummonItem(s, def, summon);
        if (JassIndexOfItem(def.Id) is int mapItem && MapItemUse.Handles(mapItem))
        {
            var use = MapItemUse.Use(BuildRepeatableEnv(s), mapItem, def.Name);
            if (use.used) RefreshEntityModifiers(s);
            GD.Print($"[ItemUse] peer={peerId} mapItem={mapItem} used={use.used} result={use.message}");
            return use.message;
        }
        if (JassIndexOfItem(def.Id) == YenTiecRules.TuChanYeuQuyet)
        {
            if (YeuQuyetRules.UseTuChan(s.Progression, s.Inventory, def.Id, out string result))
            {
                RefreshEntityModifiers(s);
                GD.Print($"[ItemUse] peer={peerId} item={def.Id} level={s.Progression.MatTichLevel}");
            }
            return result;
        }
        if (JassIndexOfItem(def.Id) == YeuQuyetRules.TanQuyenMapItem) return def.Description;
        if (def.Id == "mat_tien_lo") return def.Description;
        if (TryUseThiPhu(s, def) is { } thiPhu) return thiPhu;
        if (TryUseLinhDieuItem(s, def) is { } linhDieu) return linhDieu;
        if (TryUseTuLinhItem(s, def) is { } tuLinh) return tuLinh;
        if (TryUseThanhHoaFlame(s, def) is { } flame) return flame;
        if (TryUseToolBagItem(s, def) is { } tool) return tool;
        if (TryUseEventItem(s, def) is { } ev) return ev;
        if (TryUseJianghuUpgradeItem(s, def) is { } jh) return jh;
        if (TryUseBoPhiYenItem(s, def) is { } bpy) return bpy;
        if (JassIndexOfItem(def.Id) is int ej && ElixirRules.Kind(ej) != null)
        {
            var (used, emsg) = ElixirRules.Use(s.Entity.Buffs, ej, def.Name);
            if (used) { s.Inventory.RemoveItem(def.Id, 1); RefreshEntityModifiers(s); }
            return emsg;
        }

        if (def.Potion is { } potion)
            return s.Entity.Potions.Use(s.Entity, s.Inventory, inst, potion);
        if (def.IsConsumable)
        {
            if (def.ExpandKhiHaiAmount > 0)
            {
                if (!s.Progression.TryExpandKhiHai(def.ExpandKhiHaiAmount, out string khMsg)) return khMsg;
                s.Inventory.RemoveItem(def.Id, 1);
                return khMsg;
            }
            if (def.GrantKinhMachPoints > 0)
            {
                int maxUses = def.KinhMachMaxUses > 0 ? def.KinhMachMaxUses : 1;
                if (!s.Progression.TryUseKinhMachPointItem(def.Id, maxUses, out string kmMsg)) return kmMsg;
                s.Inventory.RemoveItem(def.Id, 1);
                return kmMsg;
            }
            if (def.GrantChanKhi > 0)
            {
                s.Progression.ChanKhi += def.GrantChanKhi;
                s.Inventory.RemoveItem(def.Id, 1);
                return $"Bạn nhận được {def.GrantChanKhi:N0} chân khí.";
            }

            if (def.RestoreHp <= 0 && def.RestoreMp <= 0) return "Vật phẩm này không thể dùng trực tiếp.";
            var st = s.Entity.GetEffectiveStats();
            double mul = 1.0 + st.HieuLucThuocPct;
            if (def.RestoreHp > 0) s.Entity.CurrentHp = Math.Min(st.MaxHp, s.Entity.CurrentHp + def.RestoreHp * mul);
            if (def.RestoreMp > 0) s.Entity.CurrentMp = Math.Min(st.MaxMp, s.Entity.CurrentMp + def.RestoreMp * mul);
            s.Inventory.RemoveItem(def.Id, 1);
            return $"Đã dùng {def.Name}.";
        }
        if (s.Inventory.TryEquip(instanceId, s.Entity, Content.Items, out string err))
        {
            if (def.Slot == EquipSlot.Mount) s.Progression.NgoaiHinh.Dismounted = false;
            RefreshEntityModifiers(s);
            return $"Đã trang bị {def.Name}.";
        }
        return err;
    }

    public string ActionEnhanceEquipped(long peerId, EquipSlot slot)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!s.Inventory.Equipped.TryGetValue(slot, out var inst)) return "Ô trang bị trống.";
        int cost = 150 * (inst.EnhanceLevel + 1);
        if (s.Inventory.TryEnhance(inst.InstanceId, cost, out string err))
        {
            RefreshEntityModifiers(s);
            return $"Cường hóa thành công lên +{inst.EnhanceLevel} (-{cost} bạc)!";
        }
        return err;
    }

    public string ActionAcceptQuest(long peerId, string questId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!Content.Quests.TryGetValue(questId, out var def)) return "Không thấy nhiệm vụ.";
        if (s.Quests.Any(q => q.QuestId == questId)) return "Đã nhận nhiệm vụ này rồi.";
        s.Quests.Add(new QuestProgress { QuestId = questId });
        OnAudioEvent?.Invoke("quest_new");
        return $"Đã nhận nhiệm vụ: {def.Title} — {def.Description}";
    }

    public string ActionTurnInQuest(long peerId, string questId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        var qp = s.Quests.FirstOrDefault(q => q.QuestId == questId && q.Completed && !q.TurnedIn);
        if (qp == null || !Content.Quests.TryGetValue(questId, out var def)) return "Chưa hoàn thành mục tiêu nhiệm vụ.";
        qp.TurnedIn = true;
        s.Progression.AddExp(s.Entity, def.RewardExp, out _);
        s.Inventory.Silver += def.RewardSilver;
        if (def.RewardGold > 0) s.Inventory.Gold += def.RewardGold;
        if (def.RewardChanKhi > 0) s.Progression.ChanKhi += def.RewardChanKhi;
        if (def.RewardKinhMachPoints > 0) s.Progression.AddKinhMachPoints(def.RewardKinhMachPoints);
        s.Progression.SuMonPoints += def.RewardSuMonPoints;
        foreach (var rid in def.RewardItems)
        {
            bool rewardStackable = !Content.Items.TryGetValue(rid, out var rDef) || rDef.Slot == EquipSlot.None;
            s.Inventory.AddItem(rid, 1, rewardStackable);
        }
        RefreshEntityModifiers(s);
        OnAudioEvent?.Invoke("quest_complete");
        return $"Trả nhiệm vụ {def.Title} thành công! (+{def.RewardExp} Exp, +{def.RewardSilver} Bạc)";
    }

    private (double x, double z) ResolveWalkablePos(double x, double z)
    {
        return Pathing == null ? (x, z) : Pathing.SnapToWalkable(x, z, 28);
    }

    private void MoveSessionTo(PlayerSession s, string zoneId, double x, double z, string bannerText)
    {
        s.ReturnScroll = null;
        s.ReturnRunTo = null;
        s.OpeningChest = null;
        (x, z) = ResolveWalkablePos(x, z);
        s.ZoneId = zoneId;
        s.Entity.X = x;
        s.Entity.Z = z;
        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
        s.StuckTimer = 0.0;
        s.CompanionWaypoints.Clear();
        s.AutoAttackTargetMobId = "";
        s.AttackMoveDest = null;
        s.Entity.AnimState = "Stand";
        if (s.Companion != null)
        {
            var (cx, cz) = ResolveWalkablePos(x - 1.8, z - 1.8);
            s.Companion.X = cx;
            s.Companion.Z = cz;
        }
        NotifyPeerTeleported(s.PeerId, zoneId, (float)x, (float)z, bannerText);
        if (s.PeerId != 1) PushPlayerState(s.PeerId);
    }

    // ClearDungeonMobs được định nghĩa trong CoopDungeonMechanics.cs

    private void TeleportPartyToDungeonStage(string zoneId, DungeonStageDef stage, string bannerText)
    {
        double baseX = stage.PlayerSpawnX ?? ActiveDungeon?.Def.EntryX ?? 444.8;
        double baseZ = stage.PlayerSpawnZ ?? ActiveDungeon?.Def.EntryZ ?? -352.8;
        int idx = 0;
        foreach (var ps in Sessions.Values)
        {
            double ox = idx == 0 ? 0.0 : Math.Cos(idx * 2.094) * 2.2;
            double oz = idx == 0 ? 0.0 : Math.Sin(idx * 2.094) * 2.2;
            var (tx, tz) = ResolveStagePos(stage, baseX + ox, baseZ + oz);
            MoveSessionTo(ps, zoneId, tx, tz, bannerText);
            idx++;
        }
    }

    public bool ActiveDungeonReducedDifficulty { get; private set; }

    public string ActionStartDungeon(long peerId, string dungeonId, DungeonDifficulty diff, bool reducedDifficulty = false, int startStageIndex = 0)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!Content.Dungeons.TryGetValue(dungeonId, out var def)) return "Không tìm thấy phụ bản.";
        int partyCs = DungeonRewards.PartyCs(Sessions.Values.Select(p => p.Entity.ChuyenSinh), def.ReqChuyenSinh);
        if (s.IsDebugTestMode)
        {
            int maxStageCs = def.Stages
                .Where(st => diff == DungeonDifficulty.Hell || !st.HellOnly)
                .Select(st => st.MinChuyenSinh)
                .DefaultIfEmpty(0)
                .Max();
            partyCs = Math.Max(partyCs, maxStageCs);
        }
        if (reducedDifficulty) partyCs = Math.Max(def.ReqChuyenSinh, partyCs - 1);
        var inst = new DungeonInstance(def, diff, partyCs);
        if (!inst.CanEnter(s.Entity, out string reason, bypassRequirements: s.IsDebugTestMode)) return $"Chưa đủ điều kiện vào {def.Name}: {reason}";
        if (s.IsDebugTestMode && startStageIndex > 0 && inst.ActiveStages.Count > 0)
            inst.JumpToStage(Math.Clamp(startStageIndex, 0, inst.ActiveStages.Count - 1));
        if (inst.CurrentStage == null) return $"Phụ bản {def.Name} chưa có dữ liệu ải.";
        if (dungeonId == "mat_that_su_mon" && !s.IsDebugTestMode)
        {
            // zXp: cần nhiệm vụ Sư Môn đang làm + tiêu hao 1 Lệnh Bài Sư Môn
            var gate = SuMonRules.EnterMatThat(BuildRepeatableEnv(s));
            if (!gate.Ok) return gate.Message;
        }

        ClearStageAdvanceNpcAndVote();
        ResetDungeonStageRuntime();
        ClearDungeonMobs(includeBosses: true);
        string targetZoneId = !string.IsNullOrWhiteSpace(def.ZoneId) ? def.ZoneId : "tang_kiem_son_trang";
        ActiveDungeon = inst;
        ActiveDungeonZoneId = targetZoneId;
        ActiveDungeonReducedDifficulty = reducedDifficulty;

        var stg = inst.CurrentStage;
        string diffLabel = diff == DungeonDifficulty.Hell ? "Địa Ngục" : (reducedDifficulty ? "Giảm Cấp" : "Thường");
        TeleportPartyToDungeonStage(targetZoneId, stg, $"{def.Name} — {stg.Name}");
        SpawnCurrentDungeonStageWave(targetZoneId);
        PushAllPlayerStates();

        string objective = !string.IsNullOrWhiteSpace(stg.ObjectiveText)
            ? stg.ObjectiveText
            : (inst.TotalWaveMobs > 0
                ? $"Tiêu diệt {inst.TotalWaveMobs} quái để triệu hồi Boss {stg.BossName}!"
                : $"Đánh bại Boss {stg.BossName}!");
        BroadcastChatAll("[Phụ Bản]", $"Đã mở {def.Name} ({diffLabel}, CS{inst.EffectiveChuyenSinh})! {stg.Name} ({inst.CurrentStageIndex + 1}/{inst.ActiveStages.Count}) — {objective}");
        return $"Đã vào phụ bản {def.Name} ({diffLabel}) — {stg.Name}!";
    }

    public string ActionJumpDungeonStage(long peerId, int stageIndex)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (!s.IsDebugTestMode) return "Chỉ hỗ trợ ở chế độ Test Nhanh.";
        if (ActiveDungeon == null) return "Bạn chưa ở trong phụ bản nào.";
        if (!ActiveDungeon.JumpToStage(stageIndex))
            return $"Ải không hợp lệ (chọn từ 1 đến {ActiveDungeon.ActiveStages.Count}).";

        var stg = ActiveDungeon.CurrentStage!;
        ClearStageAdvanceNpcAndVote();
        ResetDungeonStageRuntime();
        ClearDungeonMobs(includeBosses: true);
        TeleportPartyToDungeonStage(ActiveDungeonZoneId, stg, $"{ActiveDungeon.Def.Name} — {stg.Name}");
        SpawnCurrentDungeonStageWave(ActiveDungeonZoneId);
        PushAllPlayerStates();

        string objective = !string.IsNullOrWhiteSpace(stg.ObjectiveText)
            ? stg.ObjectiveText
            : (ActiveDungeon.TotalWaveMobs > 0
                ? $"Tiêu diệt {ActiveDungeon.TotalWaveMobs} quái để triệu hồi Boss {stg.BossName}!"
                : $"Đánh bại Boss {stg.BossName}!");
        BroadcastChatAll("[Phụ Bản]", $"[Test] Nhảy tới {stg.Name} ({ActiveDungeon.CurrentStageIndex + 1}/{ActiveDungeon.ActiveStages.Count}) — {objective}");
        return $"Đã nhảy tới {stg.Name} ({ActiveDungeon.CurrentStageIndex + 1}/{ActiveDungeon.ActiveStages.Count})!";
    }

    public string ActionLeaveDungeon(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        if (ActiveDungeon == null) return "Bạn không ở trong phụ bản nào.";
        string name = ActiveDungeon.Def.Name;
        string dgZone = ActiveDungeonZoneId;
        ClearStageAdvanceNpcAndVote();
        ResetDungeonStageRuntime();
        ClearDungeonMobs(includeBosses: true);
        ActiveDungeon = null;
        ActiveDungeonZoneId = "";
        foreach (var ps in Sessions.Values.Where(p => p.ZoneId == dgZone || p.PeerId == peerId))
            MoveSessionTo(ps, "bien_kinh", -316.0, 328.0, UiTextFormatter.Zone("bien_kinh"));
        PushAllPlayerStates();
        BroadcastChatAll("[Phụ Bản]", $"Tổ đội đã rời khỏi {name} và trở về Biện Kinh.");
        return $"Đã rời {name} về Biện Kinh.";
    }

    private void SpawnCurrentDungeonStageWave(string zoneId)
    {
        if (ActiveDungeon?.CurrentStage == null) return;
        ResetDungeonStageRuntime();
        var stg = ActiveDungeon.CurrentStage;

        double playerX = stg.PlayerSpawnX ?? ActiveDungeon.Def.EntryX;
        double playerZ = stg.PlayerSpawnZ ?? ActiveDungeon.Def.EntryZ;
        double mobCx = stg.MobCenterX ?? (playerX + 12.0);
        double mobCz = stg.MobCenterZ ?? playerZ;
        double spread = Math.Clamp(stg.MobSpreadRadius, 4.0, 24.0);
        string mobDrop = ResolveDungeonMobDropTableId(ActiveDungeon.Def, stg);

        // Xác định loại quái cho ải (Thái Hư chọn ngẫu nhiên 1 trong 8 loại; Tứ Môn/Tế Đàn/Mật Thất/Quỷ Môn sinh đều theo danh sách)
        string chosenSingleUnitId = !string.IsNullOrWhiteSpace(stg.MobUnitId)
            ? stg.MobUnitId
            : ResolveDungeonMobUnitId(ActiveDungeon.Def.Id);
        bool cyclePool = stg.MobPoolUnitIds is { Count: > 0 } && stg.MechanicType != "thai_hu_stage";
        if (stg.MechanicType == "thai_hu_stage" && stg.MobPoolUnitIds is { Count: > 0 })
            chosenSingleUnitId = stg.MobPoolUnitIds[_rng.Next(stg.MobPoolUnitIds.Count)];

        int spawnCount = Math.Max(0, stg.MobCount);
        bool mobsRequired = stg.EffectiveMobsRequired;
        string idPrefix = mobsRequired ? "dg_mob_" : "dg_add_";

        if (stg.MobSpawnPoints is { Count: > 0 })
        {
            int seqIdx = 0;
            foreach (var sp in stg.MobSpawnPoints)
            {
                int cnt = Math.Max(1, sp.Count);
                for (int k = 0; k < cnt; k++)
                {
                    string uid = !string.IsNullOrWhiteSpace(sp.UnitId)
                        ? sp.UnitId
                        : (cyclePool ? stg.MobPoolUnitIds![seqIdx % stg.MobPoolUnitIds.Count] : chosenSingleUnitId);
                    SpawnSingleDungeonMob(zoneId, stg, uid, sp.X, sp.Z, sp.Spread, mobDrop, idPrefix, fixedSuffix: seqIdx);
                    seqIdx++;
                }
            }
        }
        else
        {
            for (int i = 0; i < spawnCount; i++)
            {
                string uid = cyclePool
                    ? stg.MobPoolUnitIds![i % stg.MobPoolUnitIds.Count]
                    : chosenSingleUnitId;
                SpawnSingleDungeonMob(zoneId, stg, uid, mobCx, mobCz, spread, mobDrop, idPrefix, fixedSuffix: i);
            }
        }

        int killTarget = stg.EffectiveMobKillTarget;
        bool isEscortStage = stg.MechanicType == "tvtc_ai2_ho_tong";
        bool spawnBossNow = !isEscortStage && stg.HasAnyBoss && (stg.BossSpawnsWithWave || killTarget == 0);
        ActiveDungeon.BeginCurrentStage(isEscortStage ? 1 : killTarget, stg.EffectiveBossCount, bossAlreadySpawned: spawnBossNow);

        if (spawnBossNow)
        {
            SpawnCurrentDungeonStageBoss(zoneId);
        }

        InitDungeonStageMechanics(zoneId, stg);
    }

    private void SpawnCurrentDungeonStageBoss(string zoneId)
    {
        if (ActiveDungeon?.CurrentStage == null) return;
        var stg = ActiveDungeon.CurrentStage;

        if (!string.IsNullOrWhiteSpace(stg.BossUnitId))
        {
            SpawnDungeonBossEntity(zoneId, stg, stg.BossUnitId, stg.BossName, stg.BossHp,
                stg.DropTableId, stg.BossSpawnX, stg.BossSpawnZ, 0);
        }

        if (stg.ExtraBosses is { Count: > 0 })
        {
            for (int i = 0; i < stg.ExtraBosses.Count; i++)
            {
                var eb = stg.ExtraBosses[i];
                if (eb.SpawnDelaySeconds > 0)
                {
                    _dgPendingBosses.Add((_dgStageElapsed + eb.SpawnDelaySeconds, eb, i + 1));
                }
                else
                {
                    SpawnDungeonBossEntity(zoneId, stg, eb.UnitId, eb.Name, eb.Hp,
                        string.IsNullOrWhiteSpace(eb.DropTableId) ? stg.DropTableId : eb.DropTableId,
                        eb.SpawnX, eb.SpawnZ, i + 1);
                }
            }
        }
    }

    private static string ResolveDungeonMobDropTableId(DungeonDefinition def, DungeonStageDef stg)
    {
        if (!string.IsNullOrWhiteSpace(stg.MobDropTableId)) return stg.MobDropTableId;
        if (def.ReqChuyenSinh >= 5) return "drop_dg_mob_cs5";
        if (def.ReqChuyenSinh >= 1) return "drop_dg_mob_cs1";
        return "drop_dg_mob_b0";
    }

    private static string ResolveDungeonMobUnitId(string dungeonId) => dungeonId switch
    {
        "tang_kiem" => "n05M",        // Tàng Kiếm Gia Đinh
        "thai_hu" => "n069",          // Thái Hư Kiếm Sát
        "tu_quang_cac" => "n06O",     // Li Yên Nữ Tướng
        "thu_vien_thach_co" => "n07H",// Hoa Tặc
        "luong_son_bac" => "n07V",    // Lương Sơn Hảo Hán
        _ => "n00Y"                   // Đao Khách
    };

    public string ActionToggleCompanion(long peerId, int slot = 0)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Không có phiên.";
        var training = s.Progression.CompanionTraining;
        var bag = s.Progression.CompanionEssences;
        if (s.Companion != null)
        {
            if (training.Active != null)
            {
                string result = training.Recall(bag);
                if (training.Active != null) return result;
            }
            s.Companion = null;
            RefreshEntityModifiers(s);
            return "Đã thu hồi Đồng Hành.";
        }
        if (bag.Count > 0)
        {
            string result = training.Deploy(bag, slot);
            if (training.Active == null) return result;
        }
        SpawnCompanion(s);
        RefreshEntityModifiers(s);
        return "Đã triệu hồi Đồng Hành chiến đấu cùng bạn!";
    }

    private static void SpawnCompanion(PlayerSession s)
    {
        long peerId = s.PeerId;
        s.Companion = new CombatEntity
        {
            Id = $"comp_{peerId}",
            Name = $"Đồng Hành của {s.Entity.Name}",
            Team = 0,
            Level = s.Entity.Level,
            X = s.Entity.X - 2.0,
            Z = s.Entity.Z - 2.0,
            BaseStats = new CombatStats { MaxHp = 500, NgoaiCong = 45, TocChay = 340, BaseAttackCooldown = 2.0 },
            CurrentHp = 500
        };
    }

    // ---- Chat & Commands ----

    public void SendChatOrCommand(string text)
    {
        if (IsHost) HandleChatOrCommand(1, text);
        else RpcId(1, MethodName.RpcChatOrCommand, text);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcChatOrCommand(string text) { if (IsHost) HandleChatOrCommand(Multiplayer.GetRemoteSenderId(), text); }

    private void HandleChatOrCommand(long peerId, string text)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return;
        string trimmed = text.Trim();
        if (trimmed.StartsWith("/") && TryHandleTestCommand(peerId, s, trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries))) return;
        if (trimmed.StartsWith("-"))
        {
            var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // Map gốc zzX: "-sm max" (hoặc "-smmax") cộng hết điểm còn lại, vẫn bị cắt ở trần mỗi thuộc tính.
            string? maxCode = parts.Length == 2 && parts[1].Equals("max", StringComparison.OrdinalIgnoreCase) ? parts[0]
                : parts.Length == 1 && parts[0].Length == 6 && parts[0].EndsWith("max", StringComparison.OrdinalIgnoreCase) ? parts[0][..3]
                : null;
            if (maxCode != null && PotentialStats.NormalizeCode(maxCode) != null)
            {
                SendSystemMsgToPeer(peerId, ActionAllocatePotential(peerId, maxCode, s.Entity.Potentials.UnspentPoints));
                return;
            }
            if (parts.Length == 2 && int.TryParse(parts[1], out int amt))
            {
                SendSystemMsgToPeer(peerId, ActionAllocatePotential(peerId, parts[0], amt));
                return;
            }
            if (trimmed == "-save")
            {
                SavePlayer(s);
                SendSystemMsgToPeer(peerId, s.IsDebugTestMode ? "Test Nhanh không lưu tiến trình." : "Đang lưu nhân vật trên máy bạn.");
                return;
            }
            if (parts.Length >= 2 && parts[0].Equals("-phai", StringComparison.OrdinalIgnoreCase))
            {
                string targetSect = parts[1].ToLowerInvariant();
                string targetBranch = parts.Length >= 3 ? parts[2].ToLowerInvariant() : "";
                SendSystemMsgToPeer(peerId, ActionSwitchSectDebug(peerId, targetSect, targetBranch));
                return;
            }
        }
        BroadcastChatAll(s.Entity.Name, trimmed);
    }

    private long _frameSequence;
    private SnapshotFrames _frames = new();
    /// <summary>Host: bộ mã hoá delta theo từng máy khách. Máy khách: bộ dựng lại khung đủ.</summary>
    private readonly Dictionary<long, SnapshotDelta.Encoder> _snapEncoders = new();
    private SnapshotDelta.Decoder _snapDecoder = new();

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void RpcAckSnapshot(long sequence)
    {
        if (IsHost && _snapEncoders.TryGetValue(Multiplayer.GetRemoteSenderId(), out var encoder)) encoder.Ack(sequence);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void RpcReceiveSnapshot(long sequence, double hostTime, int size, int index, byte[] part)
    {
        if (_frames.ReceiveBytes(sequence,size,index,part) is not { } packed || NetCodec.Unpack(packed) is not { } packet) return;
        string? payload = _snapDecoder.Decode(sequence, packet, out bool accepted);
        if (accepted) RpcId(1, MethodName.RpcAckSnapshot, sequence);
        PlaytestRecorder.Active?.SnapshotReceived(sequence);
        if (payload == null) return;
        LastSnapshotHostTime = hostTime;
        OnStateSnapshotReceived?.Invoke(payload);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcCombatVfx(string skillId, float x, float z, float dmg, bool isCrit)
        => OnCombatVfxEvent?.Invoke(skillId, x, z, dmg, isCrit);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcChatBroadcast(string sender, string msg) => OnChatMessage?.Invoke(sender, msg);

    private void EmitCombatVfx(string skillId, float x, float z, float dmg, bool isCrit)
    {
        OnCombatVfxEvent?.Invoke(skillId, x, z, dmg, isCrit);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcCombatVfx, skillId, x, z, dmg, isCrit);
    }

    /// <summary>Cảnh báo vùng nguy hiểm trên mặt đất trong phụ bản: shape ("rect"|"circle"), tâm (cx,cz), kích thước (sizeX,sizeZ hoặc bán kính), thời lượng (giây), mã màu hex.</summary>
    public event Action<string, float, float, float, float, float, string>? OnDungeonTelegraph;

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDungeonTelegraph(string shape, float cx, float cz, float sizeX, float sizeZ, float duration, string colorHex)
        => OnDungeonTelegraph?.Invoke(shape, cx, cz, sizeX, sizeZ, duration, colorHex);

    private void BroadcastDungeonTelegraph(string shape, float cx, float cz, float sizeX, float sizeZ, float duration, string colorHex = "#ff2222")
    {
        OnDungeonTelegraph?.Invoke(shape, cx, cz, sizeX, sizeZ, duration, colorHex);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcDungeonTelegraph, shape, cx, cz, sizeX, sizeZ, duration, colorHex);
    }

    /// <summary>Kết quả phụ bản (thắng/hết giờ): tên, thành công?, giây đã dùng, số ải, vàng và chân khí mỗi người nhận.</summary>
    public event Action<string, bool, int, int, int, int, string>? OnDungeonResult;

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDungeonResult(string name, bool success, int seconds, int stages, int gold, int chanKhi, string reason, string drops, Vector2 target)
    {
        ResultDrops = drops;
        ResultDropTarget = target;
        OnDungeonResult?.Invoke(name, success, seconds, stages, gold, chanKhi, reason);
    }

    public string ResultDrops { get; private set; } = "";
    public Vector2 ResultDropTarget { get; private set; }

    private void BroadcastDungeonResult(string name, bool success, int seconds, int stages, int gold, int chanKhi, string reason = "", string drops = "", Vector2 target = default)
    {
        if (!success) ClearStageAdvanceNpcAndVote();
        RpcDungeonResult(name, success, seconds, stages, gold, chanKhi, reason, drops, target);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcDungeonResult, name, success, seconds, stages, gold, chanKhi, reason, drops, target);
    }

    // ---- NPC Chuyển Ải & Biểu quyết toàn đội đồng ý mới qua ải ----

    public event Action<bool, float, float, string>? OnDungeonStageNpcChanged;
    public event Action<int, string, string, int, int>? OnDungeonStageVoteStarted;
    public event Action<int, int, int>? OnDungeonStageVoteUpdated;
    public event Action<int, bool, string>? OnDungeonStageVoteEnded;

    private bool _stageVoteActive;
    private int _stageVoteId;
    private string _stageVoteNextStageName = "";
    private readonly HashSet<long> _stageVoteRequiredPeers = new();
    private readonly HashSet<long> _stageVoteAgreedPeers = new();

    private void ClearStageAdvanceNpcAndVote()
    {
        if (_stageVoteActive)
        {
            _stageVoteActive = false;
            _stageVoteRequiredPeers.Clear();
            _stageVoteAgreedPeers.Clear();
            BroadcastDungeonStageVoteEnd(_stageVoteId, false, "");
        }
        BroadcastDungeonStageNpc(false, 0f, 0f, "");
    }

    private void BroadcastDungeonStageNpc(bool active, float x, float z, string npcName)
    {
        OnDungeonStageNpcChanged?.Invoke(active, x, z, npcName);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcDungeonStageNpc, active, x, z, npcName);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDungeonStageNpc(bool active, float x, float z, string npcName)
        => OnDungeonStageNpcChanged?.Invoke(active, x, z, npcName);

    public void RequestDungeonStageAdvanceVote()
    {
        if (IsHost) HandleDungeonStageAdvanceVoteRequest(1);
        else RpcId(1, MethodName.RpcRequestDungeonStageAdvanceVote);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcRequestDungeonStageAdvanceVote()
    {
        if (IsHost) HandleDungeonStageAdvanceVoteRequest(Multiplayer.GetRemoteSenderId());
    }

    private void HandleDungeonStageAdvanceVoteRequest(long peerId)
    {
        if (ActiveDungeon == null || !ActiveDungeon.WaitingForNextStage || !ActiveDungeon.HasNextStage)
        {
            SendSystemMsgToPeer(peerId, "Hiện chưa hoàn thành ải để chuyển sang ải tiếp theo.");
            return;
        }
        if (_stageVoteActive)
        {
            SendSystemMsgToPeer(peerId, "Đang có cuộc biểu quyết chuyển ải, vui lòng chờ các thành viên xác nhận.");
            return;
        }
        if (!Sessions.TryGetValue(peerId, out var initiator)) return;

        var voters = Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId).ToList();
        if (voters.Count == 0) voters.Add(initiator);

        _stageVoteActive = true;
        _stageVoteId++;
        _stageVoteNextStageName = ActiveDungeon.NextStage?.Name ?? "Ải tiếp theo";
        _stageVoteRequiredPeers.Clear();
        _stageVoteAgreedPeers.Clear();
        foreach (var v in voters) _stageVoteRequiredPeers.Add(v.PeerId);

        BroadcastChatAll("[Phụ Bản]", $"{initiator.Entity.Name} đề nghị chuyển sang {_stageVoteNextStageName}. Cần tất cả thành viên đồng ý ({_stageVoteAgreedPeers.Count}/{_stageVoteRequiredPeers.Count}).");
        foreach (long voterPeer in _stageVoteRequiredPeers)
        {
            if (voterPeer == 1)
                OnDungeonStageVoteStarted?.Invoke(_stageVoteId, initiator.Entity.Name, _stageVoteNextStageName, 0, _stageVoteRequiredPeers.Count);
            else
                RpcId(voterPeer, MethodName.RpcDungeonStageVoteStart, _stageVoteId, initiator.Entity.Name, _stageVoteNextStageName, 0, _stageVoteRequiredPeers.Count);
        }
    }

    public void SendDungeonStageVoteResponse(int voteId, bool agree)
    {
        if (IsHost) HandleDungeonStageVoteResponse(1, voteId, agree);
        else RpcId(1, MethodName.RpcSubmitDungeonStageVoteResponse, voteId, agree);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcSubmitDungeonStageVoteResponse(int voteId, bool agree)
    {
        if (IsHost) HandleDungeonStageVoteResponse(Multiplayer.GetRemoteSenderId(), voteId, agree);
    }

    private void HandleDungeonStageVoteResponse(long peerId, int voteId, bool agree)
    {
        if (!_stageVoteActive || voteId != _stageVoteId || !_stageVoteRequiredPeers.Contains(peerId)) return;
        string voterName = Sessions.TryGetValue(peerId, out var ps) ? ps.Entity.Name : $"Người chơi {peerId}";

        if (!agree)
        {
            _stageVoteActive = false;
            _stageVoteRequiredPeers.Clear();
            _stageVoteAgreedPeers.Clear();
            string reason = $"{voterName} chưa sẵn sàng chuyển ải (hãy nhặt đồ rồi đối thoại Sứ Giả Chuyển Ải lại).";
            BroadcastChatAll("[Phụ Bản]", reason);
            BroadcastDungeonStageVoteEnd(voteId, false, reason);
            return;
        }

        _stageVoteAgreedPeers.Add(peerId);
        int agreed = _stageVoteAgreedPeers.Count;
        int total = _stageVoteRequiredPeers.Count;
        if (total > 1)
            BroadcastChatAll("[Phụ Bản]", $"{voterName} đồng ý sang {_stageVoteNextStageName} ({agreed}/{total}).");

        if (_stageVoteAgreedPeers.IsSupersetOf(_stageVoteRequiredPeers))
        {
            _stageVoteActive = false;
            _stageVoteRequiredPeers.Clear();
            _stageVoteAgreedPeers.Clear();
            BroadcastDungeonStageVoteEnd(voteId, true, "");
            PerformAdvanceToNextDungeonStage();
        }
        else
        {
            BroadcastDungeonStageVoteUpdate(voteId, agreed, total);
        }
    }

    private void HandlePeerDisconnectDuringStageVote(long peerId)
    {
        if (!_stageVoteActive || !_stageVoteRequiredPeers.Contains(peerId)) return;
        _stageVoteRequiredPeers.Remove(peerId);
        _stageVoteAgreedPeers.Remove(peerId);
        if (_stageVoteRequiredPeers.Count == 0)
        {
            _stageVoteActive = false;
            BroadcastDungeonStageVoteEnd(_stageVoteId, false, "");
        }
        else if (_stageVoteAgreedPeers.IsSupersetOf(_stageVoteRequiredPeers))
        {
            _stageVoteActive = false;
            _stageVoteRequiredPeers.Clear();
            _stageVoteAgreedPeers.Clear();
            BroadcastDungeonStageVoteEnd(_stageVoteId, true, "");
            PerformAdvanceToNextDungeonStage();
        }
        else
        {
            BroadcastDungeonStageVoteUpdate(_stageVoteId, _stageVoteAgreedPeers.Count, _stageVoteRequiredPeers.Count);
        }
    }

    private void BroadcastDungeonStageVoteUpdate(int voteId, int agreed, int total)
    {
        OnDungeonStageVoteUpdated?.Invoke(voteId, agreed, total);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcDungeonStageVoteUpdate, voteId, agreed, total);
    }

    private void BroadcastDungeonStageVoteEnd(int voteId, bool approved, string reason)
    {
        OnDungeonStageVoteEnded?.Invoke(voteId, approved, reason);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcDungeonStageVoteEnd, voteId, approved, reason);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDungeonStageVoteStart(int voteId, string initiatorName, string nextStageName, int agreedCount, int totalCount)
        => OnDungeonStageVoteStarted?.Invoke(voteId, initiatorName, nextStageName, agreedCount, totalCount);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDungeonStageVoteUpdate(int voteId, int agreedCount, int totalCount)
        => OnDungeonStageVoteUpdated?.Invoke(voteId, agreedCount, totalCount);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDungeonStageVoteEnd(int voteId, bool approved, string reason)
        => OnDungeonStageVoteEnded?.Invoke(voteId, approved, reason);

    private void BroadcastChatAll(string sender, string msg)
    {
        OnChatMessage?.Invoke(sender, msg);
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcChatBroadcast, sender, msg);
    }

    /// <summary>Cổ Mẫu sinh sản mỗi giây theo bộ đếm khi đã học bị động nuôi Cổ (NDCS ô 2).</summary>
    private void TickCoMau(PlayerSession s, double delta)
    {
        if (CoMauRules.IntervalFor(s.Entity, Content.Skills) is not { } interval) { s.CoMauClock = 0; return; }
        s.CoMauClock += delta;
        if (s.CoMauClock < 1.0) return;
        s.CoMauClock -= 1.0;
        var say = new List<string>();
        CoMauRules.Second(s.Progression.CoMau, interval, _rng, say, CoMauRules.KingBreed(s.Entity));
        if (say.Count == 0) return;
        foreach (var line in say) SendSystemMsgToPeer(s.PeerId, line);
        PushPlayerState(s.PeerId);
    }

    private void SendSystemMsgToPeer(long peerId, string msg)
    {
        if (peerId == 1) OnSystemMessage?.Invoke(msg);
        else RpcId(peerId, MethodName.RpcChatBroadcast, "[Hệ thống]", msg);
    }

    internal static CharacterSaveData Capture(PlayerSession s) => new()
        {
            PlayerId = s.PlayerId, CharacterName = s.Entity.Name, SectId = s.Entity.SectId,
            Branch = s.Entity.Branch, ZoneId = s.ZoneId, PosX = s.Entity.X, PosZ = s.Entity.Z,
            Level = s.Entity.Level, Exp = s.Entity.Exp, SkillPoints = s.Entity.SkillPoints,
            CurrentHp = s.Entity.CurrentHp, CurrentMp = s.Entity.CurrentMp,
            Potentials = s.Entity.Potentials, SkillLevels = s.Entity.SkillLevels,
            Inventory = s.Inventory, Progression = s.Progression, Quests = s.Quests,
            AutoCastSkillId = s.AutoCastSkillId, AutoPlay = s.AutoPlay, SavedAtUtc = default
        };

    private readonly SaveWriteQueue _saveWrites = new((playerId, ex) => GD.PushError($"[Save] Lưu nhân vật {playerId} thất bại: {ex.Message}"));

    /// <summary>Chờ các lần lưu đang ghi dở xong (ngắt kết nối, thoát game).</summary>
    public void FlushSaves()
    {
        if (!_saveWrites.Flush(TimeSpan.FromSeconds(10)))
            GD.PushError("[Save] Quá 10 giây vẫn chưa ghi xong file lưu.");
    }

    public override void _ExitTree()
    {
        if (Sessions.TryGetValue(1, out var local)) Checkpoint(local);
        _rooms.Dispose();
        FlushSaves();
    }

    public void SaveAllPlayers() { foreach (var s in Sessions.Values) SavePlayer(s); }
}
