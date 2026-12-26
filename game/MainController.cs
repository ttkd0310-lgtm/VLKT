using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using VLKT.Core;
using VLKT.Net;
using VLKT.Presentation;
using VLKT.UI;
using VLKT.World;

namespace VLKT;

/// <summary>
/// Main scene controller integrating:
/// - 10-sect distinct GLB hero models + real GLB mob/NPC/companion models
/// - WC3 controls: Right-click move/attack/talk/pickup, Left-click select/talk, A-click, Q/W/E/R/T
/// - 3D floating HP bars, 3D skill AoE/impact VFX bursts, ground loot visuals
/// - Interactive HUD (B/K/I/U/L/M, NPC Dialog/Shop/Quest, Minimap, Quest Tracker)
/// - AudioManager + Forward+ GraphicsUpgrade + ENet 4-player Co-op
/// </summary>
public sealed class UnitModelMeta
{
    public string Glb { get; set; } = "";
    public float ModelScale { get; set; } = 1.0f;
    public int[]? Rgb { get; set; }
    public bool IsBoss { get; set; }
    public float CollisionRadius { get; set; } = 0.5f;
}

public partial class MainController : Node3D
{
    public ContentDatabase Content { get; private set; } = null!;
    public WorldManager World { get; private set; } = null!;
    public CoopNetworkManager Net { get; private set; } = null!;
    public Wc3Camera Wc3Cam { get; private set; } = null!;
    public GraphicsUpgrade Graphics { get; private set; } = null!;
    public AudioManager Audio { get; private set; } = null!;
    public GameHud Hud { get; private set; } = null!;
    /// <summary>Có dùng luồng màn hình ngoài game mới không (tắt ở smoke test, chụp ảnh, host-dedicated).</summary>
    public bool UseFrontEnd { get; private set; }
    public UiRoot Ui { get; private set; } = null!;

    private sealed class ActorSyncState
    {
        public Vector3 TargetPos;
        public float TargetYaw;
        public string AnimState = "Stand";
        /// <summary>Đang ngự kiếm hoặc chưa chạm đất hẳn.</summary>
        public bool Airborne;
        /// <summary>Đang nhảy lên hoặc xuống mỏm đá: độ cao nền đi thẳng từ chỗ bật tới chỗ đáp.</summary>
        public Vector3? LeapFrom;
        public Vector3 LeapTo;
        public double LeapSeconds;
        public int ActionSeq;
        public float MoveSpeedMps = 4.0f;
        /// <summary>Vị trí theo thời gian host, dùng để vẽ người/quái khác trễ một nhịp cố định cho mượt.</summary>
        public readonly PositionTimeline Timeline = new();
    }

    /// <summary>Đồng hồ vẽ người/quái khác: trễ hai nhịp snapshot (mất một khung vẫn không khựng), mạng chập chờn thì tự trễ thêm.</summary>
    private readonly SnapshotPlayout _playout = new();

    /// <summary>Động tác ra chiêu máy khách đang diễn trước, chờ host xác nhận: (trạng thái, số thứ tự, hạn chờ).</summary>
    private (string Anim, int Seq, double Until)? _predictedCast;

    private void HandleLocalCastPredicted(string anim, float tx, float tz)
    {
        if (!_actorStates.TryGetValue(_localPeerKey, out var st) || !_actorNodes.TryGetValue(_localPeerKey, out var node)) return;
        if (st.AnimState == SwordFlight.AnimState) return; // đang ngự kiếm thì host không cho ra chiêu
        st.ActionSeq = Math.Max(st.ActionSeq, _predictedCast?.Seq ?? 0) + 1;
        st.AnimState = anim;
        float dx = tx - node.GlobalPosition.X, dz = tz - node.GlobalPosition.Z;
        if (dx * dx + dz * dz > 1e-4f) st.TargetYaw = Mathf.Atan2(-dz, dx);
        _predictedCast = (anim, st.ActionSeq, LocalSeconds + CastAnimationPrediction.ConfirmTimeoutSeconds);
    }

    /// <summary>
    /// Snapshot của nhân vật mình khi đang chờ xác nhận chiêu đã đoán. Trả true nếu snapshot đã được xử lý
    /// (giữ động tác đoán trước, hoặc nhận số thứ tự của host mà không diễn lại).
    /// </summary>
    private bool ResolvePredictedCast(ActorSyncState st, string hostAnim, int hostSeq)
    {
        if (_predictedCast is not { } p) return false;
        bool confirmed = hostSeq >= p.Seq && CastAnimationPrediction.SameAction(hostAnim, p.Anim);
        bool expired = LocalSeconds > p.Until;
        if (!confirmed && !expired) return true; // host chưa nhận lệnh: giữ động tác đang diễn
        _predictedCast = null;
        st.AnimState = hostAnim;
        st.ActionSeq = hostSeq;
        if (_actorAnimators.TryGetValue(_localPeerKey, out var animator))
            animator.AdoptActionSeq(hostSeq, stopAction: !confirmed);
        return true;
    }
    private static double LocalSeconds => Time.GetTicksUsec() / 1_000_000.0;

    private Node3D _actorsRoot = null!;
    private VLKT.Presentation.FloatingTextPool _floatText = null!;
    private VLKT.Presentation.CursorManager _cursor = null!;
    private double _hoverTimer;

    /// <summary>Actor đang rê chuột lên (dùng cho thanh máu trên đầu và con trỏ). Rỗng nếu không có.</summary>
    public string HoverKey { get; private set; } = "";
    private readonly Dictionary<string, Node3D> _actorNodes = new();
    private readonly Dictionary<string, ActorAnimator> _actorAnimators = new();
    private readonly VLKT.Presentation.ActorFormPresenter _forms = new();
    private readonly Dictionary<string, ActorSyncState> _actorStates = new();
    private readonly Dictionary<string, string> _actorSectIds = new();
    /// <summary>Chuyển sinh của boss lúc dựng hình; boss đổi chuyển sinh (boss thế giới) thì dựng lại để đổi kích thước.</summary>
    private readonly Dictionary<string, int> _actorBossCs = new();
    /// <summary>Actor đang được dựng với dáng Tinh Anh; quái hồi sinh thành/hết Tinh Anh thì dựng lại.</summary>
    private readonly HashSet<string> _actorEliteLook = new();
    private Dictionary<string, string> _sectModelPaths = new();
    private Dictionary<string, UnitModelMeta> _unitModels = new();
    private string _selectedEntityId = "";
    /// <summary>Thông tin thực thể từ snapshot mạng, cho HUD đọc.</summary>
    public ActorInfoStore ActorInfos { get; } = new();
    public VLKT.AutoPlay.AutoPlayDriver AutoPlay { get; private set; } = null!;
    /// <summary>Khoá thực thể đang chọn (M_xxx, P_xxx...), rỗng nếu không chọn gì.</summary>
    public string SelectedEntityId => _selectedEntityId;
    public string LocalPeerKey => _localPeerKey;
    internal Node3D? LocalActor => _actorNodes.GetValueOrDefault(_localPeerKey);

    public void ClearSelection()
    {
        _selectedEntityId = "";
        Hud.SetSelectedTarget("");
    }

    /// <summary>Chọn một actor theo khoá snapshot (M_xxx, P_xxx...) như khi click chuột.</summary>
    public void SelectActor(string key)
    {
        _selectedEntityId = key;
        Hud.SetSelectedTarget(key);
    }
    private bool _attackMoveArmed;
    private VLKT.Presentation.Vfx.SkillVfxDirector _vfxDirector = null!;
    private BuffFeedback _buffFeedback = null!;
    private string _localPeerKey = "P_1";
    private readonly Presentation.ExplorationMarkers _explorationMarkers = new() { Name = "ExplorationMarkers" };
    private readonly Presentation.FerryBoats _ferryBoats = new() { Name = "FerryBoats" };
    private readonly Presentation.FlyingSwords _flyingSwords = new() { Name = "FlyingSwords" };
    private void BeginJump(Node3D actor, float peak, Vector2 end, double seconds)
    {
        var from = actor.GlobalPosition;
        _forms.BeginJump(actor, peak, from.DistanceTo(new Vector3(end.X, from.Y, end.Y)), seconds);
        if (World.Ledges == null || !_actorStates.TryGetValue(actor.Name.ToString(), out var st)) return;
        var to = new Vector3(end.X, World.SampleActorHeight(end.X, end.Y), end.Y);
        // Chênh ít thì để bước đi bình thường lo; chỗ bật trùng chỗ đáp thì không có đường bay.
        if (MathF.Abs(to.Y - from.Y) < .5f || new Vector2(to.X - from.X, to.Z - from.Z).LengthSquared() < .25f) return;
        st.LeapFrom = from;
        st.LeapTo = to;
        st.LeapSeconds = seconds + .15;
    }

    private bool LocalFlying => _actorStates.TryGetValue(_localPeerKey, out var me) && me.AnimState == SwordFlight.AnimState;
    /// <summary>Độ cao đứng: người đang ngồi thuyền đứng trên sàn thuyền chứ không phải đáy hồ.</summary>
    private float ActorHeight(string animState, float x, float z)
        => animState == FerryRide.AnimState ? Presentation.FerryBoats.DeckHeight
            : World.SampleActorHeight(x, z) + (animState == SwordFlight.AnimState ? (float)SwordFlight.HeightMeters : 0);
    private int _localLevel = 1;
    /// <summary>Thể lực Khinh Công của nhân vật cục bộ theo snapshot host: phần nguyên = điểm đầy, phần lẻ = tiến độ hồi.</summary>
    public float LocalStamina { get; private set; } = CombatEntity.StaminaMax;
    private Vector3 _localPos = Vector3.Zero;

    public override void _ExitTree()
    {
        // Only duplicates enter the scene tree; the original GLB templates have no parent.
        VfxSidecarLoader.ClearCache();
        Presentation.Vfx.Mdx.MdxEffect.ClearTemplates();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && UseFrontEnd && Net != null && IsInsideTree())
            Net.SaveAndLeave(() => GetTree().Quit());
        else if (what == NotificationWMGoBackRequest) TouchBack();
        else if (what == NotificationApplicationPaused) TouchSuspend();
    }

    public override void _Ready()
    {
        string contentDir = ProjectPaths.ContentDir;
        Content = ContentDatabase.LoadFromDirectory(contentDir);
        if (Content.Sandbox is { } data)
            GD.Print($"[Sandbox] units={data.Units.Count} shop={data.Npc.ShopSlots.Count} journal={data.Quests.Length}");
        GD.Print($"[VLKT] Content loaded: {Content.Sects.Count} sects, {Content.Skills.Count} skills, {Content.Items.Count} items, {Content.Mobs.Count} mobs, {Content.Dungeons.Count} dungeons (hash={Content.ContentHash})");

        World = new WorldManager { Name = "WorldManager" };
        AddChild(World);

        var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        string sectModelsFile = Path.Combine(World.RawDataDir, "sect-models.json");
        if (File.Exists(sectModelsFile))
        {
            _sectModelPaths = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(sectModelsFile), jsonOpts) ?? new();
        }
        string unitModelsFile = Path.Combine(World.RawDataDir, "unit-models.json");
        if (File.Exists(unitModelsFile))
        {
            _unitModels = JsonSerializer.Deserialize<Dictionary<string, UnitModelMeta>>(File.ReadAllText(unitModelsFile), jsonOpts) ?? new();
            GD.Print($"[VLKT] Unit model registry loaded: {_unitModels.Count} unit GLB mappings");
        }

        Graphics = new GraphicsUpgrade { Name = "GraphicsUpgrade" };
        Graphics.SharedHours = () => Net?.WorldHours; // cảnh trời chạy trước khi Net được tạo
        AddChild(Graphics);
        var startZone = World.CurrentZone;
        Graphics.ApplyRegion(startZone.Id, World.SampleActorHeight(startZone.DefaultSpawnGodot.X, startZone.DefaultSpawnGodot.Z), instant: true);
        AddChild(_ferryBoats);
        _flyingSwords.RawDir = () => World.RawDataDir;
        AddChild(_flyingSwords);
        _explorationMarkers.Height = World.SampleActorHeight;
        _explorationMarkers.Map = () => Net.Exploration;
        _explorationMarkers.Mark = () => Net.LocalMark;
        _explorationMarkers.LeapKey = () => VLKT.UI.Keybinds.Label("slot_C");
        AddChild(_explorationMarkers);
        World.ZoneEntered += (zone, x, z) => Graphics.ApplyRegion(zone.Id, World.SampleActorHeight(x, z));

        Audio = new AudioManager { Name = "AudioManager" };
        AddChild(Audio);
        Audio.Setup(World.RawDataDir, Content.Skills, (x, z) => World.SampleActorHeight(x, z));

        Wc3Cam = new Wc3Camera { Name = "Wc3Camera", GroundHeightAt = (x, z) => World.SampleActorHeight(x, z) };
        AddChild(Wc3Cam);
        Graphics.StartOutdoorCycle(World, Wc3Cam);

        _actorsRoot = new Node3D { Name = "Actors" };
        AddChild(_actorsRoot);
        _floatText = new VLKT.Presentation.FloatingTextPool { Name = "FloatingText" };
        AddChild(_floatText);
        _cursor = new VLKT.Presentation.CursorManager { Name = "Cursor" };
        AddChild(_cursor);
        AddChild(new VLKT.Presentation.NpcMarkers(this) { Name = "NpcMarkers" });

        Net = new CoopNetworkManager { Name = "CoopNetworkManager", Content = Content };
        AddChild(Net);
        if (Net.Pathing != null && Net.Exploration != null) World.RaiseLedges(Net.Pathing, Net.Exploration);
        AddChild(new VLKT.Tools.PlaytestProbe(Net, Content.ContentHash) { Name = "PlaytestProbe" });
        AutoPlay = new VLKT.AutoPlay.AutoPlayDriver { Name = "AutoPlayDriver" };
        AddChild(AutoPlay);
        AutoPlay.Initialize(this);
        Net.OnStateSnapshotReceived += HandleSnapshot;
        Net.OnLocalCastPredicted += HandleLocalCastPredicted;
        Net.OnCombatVfxEvent += ShowCombatNumber;
        Net.OnDungeonTelegraph += SpawnDungeonTelegraph;
        _vfxDirector = new VLKT.Presentation.Vfx.SkillVfxDirector { Name = "SkillVfxDirector" };
        AddChild(_vfxDirector);
        _vfxDirector.DirectHpLoss += (pos, pct) =>
            _floatText.Spawn(pos + Vector3.Up, VLKT.Presentation.FloatKind.HpPercent, pct);
        _vfxDirector.Setup(Content.Skills, World.RawDataDir, (x, z) => World.SampleActorHeight(x, z),
            ActorNodeForEntity,
            () => $"player_{Multiplayer.GetUniqueId()}");
        Net.OnCombatNetEvent += _vfxDirector.OnCombatEvent;
        _vfxDirector.PetStruck += (petId, victims) =>
        {
            _buffFeedback.Pulse(petId);
            foreach (var v in victims)
            {
                _buffFeedback.Pulse(v, CombatWorld.DanHonMarkBuffId);
                _buffFeedback.HoldBursts(v);
            }
        };
        _buffFeedback = new BuffFeedback { Name = "BuffFeedback", SourceOf = PetOwnerHand };
        AddChild(_buffFeedback);
        _buffFeedback.Setup(Content, model => _vfxDirector.Library.Spawn(model, Colors.White), _vfxDirector.HasBuffArt,
            id => _vfxDirector.Library is { UseOverrides: true, Overrides: { } set } && set.Buffs.TryGetValue(id, out var art) ? art : null);
        Net.OnCombatNetEvent += (kind, json) =>
        {
            if (kind != CombatNetEvents.ProcText || CombatNetEvents.Deserialize<ProcTextEventDto>(json) is not { } pt) return;
            var actor = ActorNodeForEntity(pt.CasterId);
            Vector3 pos = actor != null && IsInstanceValid(actor)
                ? actor.GlobalPosition
                : new Vector3((float)pt.X, World.SampleActorHeight((float)pt.X, (float)pt.Z), (float)pt.Z);
            _floatText.SpawnProcName(pos, pt.Text);
        };
        Net.OnCombatNetEvent += (kind, json) =>
        {
            if (!Net.IsHost && kind == CombatNetEvents.Buff && CombatNetEvents.Deserialize<BuffEventDto>(json) is { } be) _buffFeedback.OnBuffEvent(be);
            if (kind == CombatNetEvents.BuffProc && CombatNetEvents.Deserialize<BuffProcEventDto>(json) is { } bp) _buffFeedback.OnBuffProc(bp);
        };
        _vfxDirector.LocalChannel += (label, seconds, phase) =>
        {
            var bar = Hud.NewHud?.Cast;
            if (bar == null) return;
            if (phase == "start")
            {
                _rightPressStartedInWorld = false;
                bar.Begin(label, seconds);
            }
            else if (phase is "interrupt" or "end")
                bar.Cancel();
        };
        _vfxDirector.ActorForm += (actor, spec, seconds) =>
        {
            if (seconds > 0) _forms.Begin(actor, (float)spec.FlyHeight, spec.FormAnim, seconds);
            else _forms.End(actor);
        };
        _vfxDirector.ActorJump += BeginJump;
        Net.OnCombatNetEvent += Audio.OnCombatEvent;
        Net.OnAudioEvent += cue => Audio.PlayCue(cue);
        Net.OnLocalTeleported += (zoneId, tx, tz, banner) =>
        {
            string title = string.IsNullOrWhiteSpace(banner) ? UiTextFormatter.Zone(zoneId) : banner;
            bool sameZone = string.Equals(World.CurrentZone.Id, zoneId, StringComparison.Ordinal);
            if (sameZone)
            {
                // Cùng khu vực (chuyển ải trong phó bản, chạm cơ quan trả về, hồi sinh trong ải):
                // không loé chuyển cảnh đen — chỉ cập nhật vị trí/camera mượt mà.
                World.LoadZoneAt(zoneId, tx, tz);
                SnapLocalHeroAndCamera(tx, tz);
                if (!string.IsNullOrWhiteSpace(banner))
                    Ui.Zones.ShowBanner(title);
            }
            else
            {
                Ui.Zones.Go(title, () =>
                {
                    World.LoadZoneAt(zoneId, tx, tz);
                    SnapLocalHeroAndCamera(tx, tz);
                });
            }
        };
        Net.OnDungeonStageNpcChanged += (active, x, z, name) => World.SetDungeonStageNpc(active, x, z, name);
        Net.OnEventNpcsChanged += list => World.SetEventNpcs(list.Select(n =>
        {
            var u = Content.Sandbox?.Units.GetValueOrDefault(n.RawUnitId);
            return (n.Id, n.RawUnitId, n.Name, n.X, n.Z, u?.GlbRel, u?.ModelScale > 0 ? (float)u.ModelScale : 1f);
        }).ToList());
        int activeLocalStageVoteId = -1;
        string activeLocalStageVoteTitle = "";
        bool localPlayerAgreedVote = false;
        Net.OnDungeonStageVoteStarted += (voteId, initiator, nextStageName, agreed, total) =>
        {
            activeLocalStageVoteId = voteId;
            activeLocalStageVoteTitle = nextStageName;
            localPlayerAgreedVote = false;
            string prompt = total <= 1
                ? $"Bạn có muốn chuyển sang {nextStageName} không?\n(Hãy kiểm tra đã nhặt hết vật phẩm chưa)"
                : $"{initiator} đề nghị chuyển sang {nextStageName}.\nCần tất cả thành viên đồng ý để chuyển ải ({agreed}/{total}).";
            ConfirmDialog.Ask(
                prompt,
                onYes: () =>
                {
                    localPlayerAgreedVote = true;
                    if (total > 1)
                        ConfirmDialog.UpdatePrompt($"Bạn đã đồng ý sang {nextStageName}.\nĐang chờ đồng đội xác nhận ({Math.Min(agreed + 1, total)}/{total})...", yesDisabled: true, yesText: "Đã đồng ý");
                    Net.SendDungeonStageVoteResponse(voteId, true);
                },
                yesText: "Đồng ý",
                onNo: () => Net.SendDungeonStageVoteResponse(voteId, false),
                noText: total <= 1 ? "Ở lại nhặt đồ" : "Từ chối",
                closeOnYes: total <= 1);
        };
        Net.OnDungeonStageVoteUpdated += (voteId, agreed, total) =>
        {
            if (voteId != activeLocalStageVoteId) return;
            string prompt = localPlayerAgreedVote
                ? $"Bạn đã đồng ý sang {activeLocalStageVoteTitle}.\nĐang chờ đồng đội xác nhận ({agreed}/{total})..."
                : $"Đề nghị chuyển sang {activeLocalStageVoteTitle}.\nCần tất cả thành viên đồng ý để chuyển ải ({agreed}/{total}).";
            ConfirmDialog.UpdatePrompt(prompt, yesDisabled: localPlayerAgreedVote ? true : null);
        };
        Net.OnDungeonStageVoteEnded += (voteId, approved, reason) =>
        {
            if (voteId == activeLocalStageVoteId) activeLocalStageVoteId = -1;
            ConfirmDialog.CloseIfOpen();
            if (!approved && !string.IsNullOrWhiteSpace(reason))
                ToastService.Show(reason, ToastKind.Warn);
        };

        Ui = new UiRoot { Name = "UiRoot" };
        AddChild(Ui);
        Ui.Initialize(this);

        if (OS.GetCmdlineUserArgs().Contains("baseline")) UiCapture.LegacyLook = true;
        var startArgs = OS.GetCmdlineUserArgs();
        UseFrontEnd = !UiCapture.LegacyLook && !(startArgs.Contains("wuji-test") || startArgs.Contains("mob-attack-smoke") || startArgs.Contains("smoke") || (startArgs.Contains("ui-capture") && !startArgs.Contains("frontend")) || startArgs.Contains("castall-smoke") || startArgs.Contains("fx-test") || startArgs.Contains("jump-test") || startArgs.Contains("join-smoke") || startArgs.Contains("host-dedicated"));
        Hud = new GameHud { Name = "GameHud" };
        AddChild(Hud);
        Hud.Initialize(this);
        LivingWorld.Install(this);
        if (UseFrontEnd)
        {
            Ui.StartFrontEnd();
            GetTree().AutoAcceptQuit = false;
        }

        var cmdArgs = OS.GetCmdlineUserArgs();
#if DEBUG
        if (cmdArgs.Contains("chest-smoke"))
        {
            Net.RunChestSmoke(cmdArgs.Contains("server"));
            return;
        }
        if (cmdArgs.Contains("mob-attack-smoke"))
        {
            RunMobAttackSmoke(cmdArgs);
            return;
        }
        if (cmdArgs.Contains("exp-smoke"))
        {
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-exp-" + Guid.NewGuid().ToString("N"));
            var session = PrepareHost("exp_probe", "Solo", "thieu_lam", "tuc_gia", false, solo: true);
            GetTree().Quit(session != null && Net.RunKillExperienceSmoke(session) ? 0 : 1);
            return;
        }
        if (cmdArgs.Contains("dungeon-smoke"))
        {
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-dungeon-" + Guid.NewGuid().ToString("N"));
            var session = PrepareHost("dungeon_probe", "Solo", "thieu_lam", "tuc_gia", false, solo: true);
            GetTree().Quit(session != null && Net.RunDungeonFlowSmoke(session) ? 0 : 1);
            return;
        }
        if (cmdArgs.Contains("boss-corpse-smoke"))
        {
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-corpse-" + Guid.NewGuid().ToString("N"));
            var session = PrepareHost("corpse_probe", "Solo", "ngu_doc", "ta_hiep", false, solo: true);
            if (session == null) { GetTree().Quit(1); return; }
            Net.RunBossCorpseSmoke(session).ContinueWith(t => Callable.From(() =>
            {
                if (t.IsFaulted) GD.PrintErr(t.Exception);
                GetTree().Quit(t.IsCompletedSuccessfully && t.Result ? 0 : 1);
            }).CallDeferred());
            return;
        }
        if (cmdArgs.Contains("ritual-smoke"))
        {
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-ritual-" + Guid.NewGuid().ToString("N"));
            var session = PrepareHost("ritual_probe", "Solo", "thieu_lam", "tuc_gia", false, solo: true);
            if (session == null) { GetTree().Quit(1); return; }
            Net.RunDungeonRitualSmoke(session).ContinueWith(t => Callable.From(() =>
            {
                if (t.IsFaulted) GD.PrintErr(t.Exception);
                GetTree().Quit(t.IsCompletedSuccessfully && t.Result ? 0 : 1);
            }).CallDeferred());
            return;
        }
        if (cmdArgs.Contains("loot-smoke"))
        {
            Net.RunLootSmoke(cmdArgs.Contains("server"));
            return;
        }
#endif
        if (cmdArgs.Contains("wuji-test"))
        {
            Net.SaveRootDir = ProjectPaths.SaveRootDir;
            const string slot = "wuji-test";
            bool create = !Directory.Exists(Path.Combine(Net.SaveRootDir, slot));
            var session = PrepareHost(slot, HeroModels.WujiName, "minh_giao", "thanh_chien", create);
            if (session == null)
            {
                GD.PushError("[Wuji] Không thể mở phòng thử.");
                GetTree().Quit(1);
                return;
            }
            if (create) SaveSystem.SaveWithBackup(Net.SaveRootDir, CoopNetworkManager.Capture(session));
            LoadWorldFor(session);
            EnterWorld(session);
            Wc3Cam.SetZoom(0f);
            GD.Print($"[Wuji] {session.Entity.Name} level={session.Entity.Level} new={create}");
        }
        else if (cmdArgs.Contains("smoke"))
        {
            if (cmdArgs.Contains("offline"))
            {
                Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-offline-" + Guid.NewGuid().ToString("N"));
                var session = PrepareHost("offline_probe", "Solo", "thieu_lam", "tuc_gia", false, solo: true);
                if (session == null || !Net.IsHost || Net.RoomPort != 0 || Multiplayer.MultiplayerPeer is not OfflineMultiplayerPeer)
                {
                    GetTree().Quit(2);
                    return;
                }
                LoadWorldFor(session);
                EnterWorld(session);
                GD.Print("[RoomSmoke] solo offline");
                session.Inventory.AddItem("pot_hp_1", 2);
                int expected = session.Inventory.CountOf("pot_hp_1");
                GetTree().CreateTimer(1.1).Timeout += () =>
                {
                    Net.FlushSaves();
                    var first = SaveSystem.LoadPlayerSave(Net.SaveRootDir, session.PlayerId);
                    bool fast = first?.Inventory.CountOf("pot_hp_1") == expected;
                    session.Entity.Exp = 7;
                    GetTree().CreateTimer(2.25).Timeout += () =>
                    {
                        Net.FlushSaves();
                        var last = SaveSystem.LoadPlayerSave(Net.SaveRootDir, session.PlayerId);
                        GD.Print($"[RoomSmoke] inventory={fast} timed={last?.Exp == 7}");
                        GetTree().Quit(fast && last?.Exp == 7 ? 0 : 1);
                    };
                };
                return;
            }
            else StartHostGame("smoke_host", "TieuPhong", "thieu_lam", "tuc_gia");
            GD.Print($"[VLKT_SMOKE_OK] Chunks={World.LoadedChunkCount} Doodads={World.LoadedDoodadCount} Spawns={World.LoadedSpawnCount} InteractiveNpcs={World.InteractiveNpcs.Count} Sects={Content.Sects.Count} Dungeons={Content.Dungeons.Count}");
            GetTree().Quit(0);
        }
        else if (cmdArgs.Contains("ui-capture"))
        {
            var cap = new UiCapture { Name = "UiCapture" };
            AddChild(cap);
            string mode = cmdArgs.Contains("atmosphere") ? "atmosphere"
                : cmdArgs.Contains("seamless") ? "seamless"
                : cmdArgs.Contains("terrain") ? "terrain"
                : cmdArgs.Contains("lighting") ? "lighting"
                : cmdArgs.Contains("weapons") ? "weapons"
                : cmdArgs.Contains("hpbars") ? "hpbars"
                : cmdArgs.Contains("readability") ? "readability"
                : cmdArgs.Contains("tanthu-ui") ? "tanthu-ui"
                : cmdArgs.Contains("render-check") ? "render-check"
                : cmdArgs.Contains("baseline") ? "baseline" : "after";
            cap.Begin(this, mode);
        }
        else if (cmdArgs.Contains("coop-ui"))
        {
            RunCoopUiTest(cmdArgs);
        }
        else if (cmdArgs.Contains("fx-test"))
        {
            RunFxTest(cmdArgs);
        }
        else if (cmdArgs.Contains("jump-test"))
        {
            RunJumpTest(cmdArgs);
        }
        else if (cmdArgs.Contains("join-smoke"))
        {
            RunJoinSmoke(cmdArgs);
        }
        else if (cmdArgs.Contains("castall-smoke"))
        {
            RunCastAllSmoke();
        }
        else if (cmdArgs.Contains("host-dedicated"))
        {
            if (cmdArgs.Contains("room-smoke"))
                Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-room-" + Guid.NewGuid().ToString("N"));
            if (Net.HostRoom(dedicated: true) != Error.Ok) GetTree().Quit(1);
        }
    }

    /// <summary>Dựng từng model hiệu ứng gốc cạnh nhân vật rồi chụp ảnh: fx-test models=A,B hold=0.5 shots=0.3,0.9.</summary>
    private void RunFxTest(string[] args)
    {
        string Arg(string k, string d) => args.FirstOrDefault(a => a.StartsWith(k + "="))?.Substring(k.Length + 1) ?? d;
        var models = Arg("models", "CLTS_tiaset4").Split(',');
        float hold = float.Parse(Arg("hold", "0"), System.Globalization.CultureInfo.InvariantCulture);
        var shots = Arg("shots", "0.3,0.9").Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        string firstSect = Content.Sects.Keys.OrderBy(k => k).First();
        StartHostGame("fxtest", "Tester", firstSect, Content.Sects[firstSect].Branches[0].Id);
        string dir = ProjectSettings.GlobalizePath("res://") + "../saves/fx-test";
        System.IO.Directory.CreateDirectory(dir);
        int step = 0;
        var timer = new Timer { WaitTime = 0.2, Autostart = true };
        AddChild(timer);
        timer.Timeout += async () =>
        {
            if (step < 8 || !Net.Sessions.TryGetValue(1, out var s)) { step++; return; }
            timer.Stop();
            foreach (var m in models)
            {
                var fx = _vfxDirector.SpawnModel(m, s.Entity.X, s.Entity.Z + 0.01 * 0, hold);
                if (args.Contains("sidecam") && fx != null)
                {
                    var cam = GetNodeOrNull<Camera3D>("FxCam") ?? new Camera3D { Name = "FxCam", Fov = 45 };
                    if (cam.GetParent() == null) AddChild(cam);
                    cam.Current = true;
                    cam.GlobalPosition = fx.GlobalPosition + new Vector3(0, 3.5f, 8);
                    cam.LookAt(fx.GlobalPosition + new Vector3(0, 3.2f, 0));
                }
                GD.Print($"[FXTEST] {m} spawned={(fx != null)}");
                float t = 0;
                foreach (var sh in shots)
                {
                    await ToSignal(GetTree().CreateTimer(sh - t), SceneTreeTimer.SignalName.Timeout); t = sh;
                    GetViewport().GetTexture().GetImage().SavePng($"{dir}/{m}_{sh:0.0}.png");
                }
                if (fx != null && GodotObject.IsInstanceValid(fx)) fx.Destroy();
                await ToSignal(GetTree().CreateTimer(3.0), SceneTreeTimer.SignalName.Timeout);
            }
            GetTree().Quit(0);
        };
    }

    /// <summary>Client thử vào phòng host: đếm sự kiện chiến đấu nhận được; "bad-protocol" cố tình gửi sai phiên bản để kiểm tra bị từ chối.</summary>
    private void RunJoinSmoke(string[] args)
    {
        if (args.Contains("room-smoke"))
        {
            Net.SaveRootDir = Path.Combine(Path.GetTempPath(), "vlkt-client-" + Guid.NewGuid().ToString("N"));
            string branch = Content.Sects["con_lon"].Branches[0].Id;
            SaveSystem.SaveWithBackup(Net.SaveRootDir, new CharacterSaveData {
                PlayerId = "tạ thanh phong", CharacterName = "Tạ Thanh Phong", SectId = "con_lon", Branch = branch, Level = 17
            });
            BeginJoin("127.0.0.1", "tạ thanh phong", "Tạ Thanh Phong", "con_lon", branch,
                false, 12, session =>
                {
                    Net.FlushSaves();
                    var first = SaveSystem.LoadPlayerSave(Net.SaveRootDir, "tạ thanh phong");
                    bool received = first?.Level == 17 && first.SkillLevels.Count > 0;
                    GD.Print($"[RoomSmoke] joined={session.Entity.Name} level={session.Entity.Level} checkpoint={received}");
                    Net.SaveAndLeave(() =>
                    {
                        var saved = SaveSystem.LoadPlayerSave(Net.SaveRootDir, "tạ thanh phong");
                        bool ok = received && session.Entity.Level == 17 && saved?.Level == 17 &&
                            saved.CharacterName == "Tạ Thanh Phong" && saved.SavedAtUtc > first!.SavedAtUtc;
                        GD.Print($"[RoomSmoke] final={ok}");
                        GetTree().Quit(ok ? 0 : 1);
                    });
                }, message => { GD.Print($"[RoomSmoke] failed={message}"); GetTree().Quit(2); });
            return;
        }
        bool bad = args.Contains("bad-protocol");
        int secs = int.TryParse(args.FirstOrDefault(a => a.StartsWith("secs="))?.Substring(5), out var sv) ? sv : 30;
        int casts = 0, hits = 0; string reject = "";
        Net.OnCombatNetEvent += (k, _) => { if (k == "cast") casts++; else if (k == "hit") hits++; };
        Net.OnSystemMessage += m => { if (m.Contains("Sai phiên bản")) reject = m; };
        if (args.Contains("watch")) WatchPetVisuals(args);
        if (Net.JoinRoom("127.0.0.1") != Error.Ok) { GD.Print("[JOIN_SMOKE] connect-failed"); GetTree().Quit(2); return; }
        GetTree().CreateTimer(0.8).Timeout += () =>
            Net.SendJoinHandshake("join_smoke", "Khach", "con_lon", Content.Sects["con_lon"].Branches[0].Id, true, bad ? "0.0.1-old/p0" : null);
        GetTree().CreateTimer(secs).Timeout += () =>
        {
            GD.Print($"[JOIN_SMOKE] bad={bad} rejected={(reject.Length > 0)} casts={casts} hits={hits}");
            GetTree().Quit(bad ? (reject.Length > 0 ? 0 : 1) : (casts > 0 && hits > 0 ? 0 : 1));
        };
    }

    /// <summary>Chạy /castall cho mọi phái (headless hoặc có cửa sổ), in kết quả và thoát với mã lỗi nếu có chiêu hỏng.</summary>
    private void RunCastAllSmoke()
    {
        var cmdArgs = OS.GetCmdlineUserArgs();
        var firstSect = Content.Sects.Keys.OrderBy(k => k).First();
        StartHostGame("castall", "Tester", firstSect, Content.Sects[firstSect].Branches[0].Id);
        bool headless = DisplayServer.GetName() == "headless";
        Engine.TimeScale = headless && !cmdArgs.Contains("realtime") ? 4.0 : 1.0; // headless chạy nhanh để cả 10 phái xong trong vài phút
        Net.OnTestShot += (sect, skill) =>
        {
            if (headless) return;
            string dir = ProjectSettings.GlobalizePath("res://") + $"../saves/skill-gallery/{sect}";
            System.IO.Directory.CreateDirectory(dir);
            GetViewport().GetTexture().GetImage().SavePng($"{dir}/{skill}.png");
        };
        var timer = new Timer { WaitTime = 0.5, Autostart = true };
        AddChild(timer);
        int ticks = 0;
        bool started = false;
        double fpsMin = 1e9, fpsSum = 0; int fpsN = 0;
        timer.Timeout += () =>
        {
            ticks++;
            if (started && !headless) { double f = Engine.GetFramesPerSecond(); fpsMin = Math.Min(fpsMin, f); fpsSum += f; fpsN++; }
            int startAt = int.TryParse(cmdArgs.FirstOrDefault(a => a.StartsWith("startat="))?.Substring(8), out var sa) ? sa : 1;
            if (!started && ticks >= startAt && Net.Sessions.ContainsKey(1))
            {
                string sects = cmdArgs.FirstOrDefault(a => a.StartsWith("sects="))?.Substring(6) ?? "all";
                if (cmdArgs.Contains("stress")) { Net.HandleLocalChat(1, "/test con_lon"); Net.HandleLocalChat(1, "/stress 30"); }
                else Net.HandleLocalChat(1, "/castall " + sects);
                started = true;
                return;
            }
            bool done = cmdArgs.Contains("stress") ? Net.StressDone : Net.LastCastAll is { Done: true };
            if (!done && ticks < 2400) return;
            var r = Net.LastCastAll;
            GD.Print($"[CASTALL_VFX] castEvents={_vfxDirector.CastEventsSeen} skillsWithCast={_vfxDirector.CastSkillIds.Count} spawned={_vfxDirector.SpawnedTotal} modelsLoaded={_vfxDirector.Library.LoadedCount} modelsMissing={_vfxDirector.Library.MissingCount} missing={string.Join(',', _vfxDirector.Library.MissingNames)}");
            if (fpsN > 0) GD.Print($"[CASTALL_FPS] min={fpsMin:F0} avg={fpsSum / fpsN:F0} samples={fpsN}");
            GD.Print($"[CASTALL_DONE] passed={r?.Passed ?? 0} total={r?.Total ?? 0} failures={(r?.Failures.Count ?? -1)} timedOut={!done}");
            timer.Stop();
            // Common skills occur on multiple branches; verify both the IDs and the number of casts.
            GetTree().Quit(cmdArgs.Contains("stress") ? (done ? 0 : 1) : (done && r!.Total > 0
                && r.Failures.Count == 0 && r.Passed == r.Total && _vfxDirector.CastEventsSeen >= r.Total
                && r.ExpectedCastIds.IsSubsetOf(_vfxDirector.CastSkillIds) ? 0 : 1));
        };
    }

    public void StartHostGame(string playerId, string charName, string sectId, string branch, bool testMaxLevel = true)
    {
        Net.HostRoom();
        var session = Net.CreateOrLoadLocalHostPlayer(playerId, charName, sectId, branch, testMaxLevel);
        _localPeerKey = "P_1";
        LoadWorldFor(session);
        EnterWorld(session);
    }

    /// <summary>Mở phòng và tạo nhân vật chủ phòng (chưa nạp bản đồ). Null nếu không mở được cổng mạng.</summary>
    public PlayerSession? PrepareHost(string playerId, string charName, string sectId, string branch, bool testMaxLevel, bool solo = false)
    {
        if (Net.HostRoom(solo: solo) != Error.Ok) return null;
        var session = Net.CreateOrLoadLocalHostPlayer(playerId, charName, sectId, branch, testMaxLevel);
        _localPeerKey = "P_1";
        return session;
    }

    public void LoadWorldFor(PlayerSession session) => World.LoadZone(session.ZoneId);

    public void EnterWorld(PlayerSession session)
    {
        Hud.OnEnteredGame(session);
        AutoPlay.OnEnteredGame(session);
    }

    /// <summary>
    /// Vào phòng bạn bè: kết nối, gửi handshake khi đã nối, chờ trạng thái nhân vật đầu tiên từ host.
    /// Gọi đúng một trong onJoined / onFailed (thất bại, bị từ chối hoặc quá <paramref name="timeoutSec"/> giây). Trả về hàm huỷ.
    /// </summary>
    /// <summary>Cổng phòng khi vào (mặc định 7777; kiểm thử co-op 2 instance đặt cổng riêng).</summary>
    public int JoinPort { get; set; } = CoopNetworkManager.DefaultPort;

    public Action BeginJoin(string ip, string playerId, string charName, string sectId, string branch, bool testMaxLevel,
        double timeoutSec, Action<PlayerSession> onJoined, Action<string> onFailed)
    {
        bool finished = false;
        Action? onConnected = null; Action<string>? onNetFail = null; Action<bool, string>? onHandshake = null; Action? onState = null;
        void Finish(Action after)
        {
            if (finished) return;
            finished = true;
            Net.OnJoinConnected -= onConnected; Net.OnJoinFailed -= onNetFail; Net.OnHandshakeResult -= onHandshake; Net.OnPlayerStateChanged -= onState;
            after();
        }
        string notFound = $"Không tìm thấy phòng ở {ip}. Kiểm tra Radmin VPN và chắc chắn chủ phòng đã mở phòng.";
        onConnected = () =>
        {
            _localPeerKey = $"P_{Multiplayer.GetUniqueId()}";
            Net.SendJoinHandshake(playerId, charName, sectId, branch, testMaxLevel);
        };
        onNetFail = _ => Finish(() => { Net.Disconnect(); onFailed(notFound); });
        onHandshake = (ok, msg) => { if (!ok) Finish(() => { Net.Disconnect(); onFailed(msg); }); };
        onState = () => { var ls = Net.LocalSession; if (ls != null) Finish(() => onJoined(ls)); };
        Net.OnJoinConnected += onConnected; Net.OnJoinFailed += onNetFail; Net.OnHandshakeResult += onHandshake; Net.OnPlayerStateChanged += onState;

        if (Net.JoinRoom(ip, JoinPort) != Error.Ok)
        {
            Finish(() => onFailed($"Không thể kết nối tới {ip}. Kiểm tra lại địa chỉ IP."));
            return () => { };
        }
        GetTree().CreateTimer(timeoutSec).Timeout += () => Finish(() => { Net.Disconnect(); onFailed(notFound); });
        return () => Finish(() => Net.Disconnect());
    }

    /// <summary>Tương thích cũ: vào phòng không qua màn hình mới (không còn dùng trong luồng chính).</summary>
    public void StartJoinGame(string ip, string playerId, string charName, string sectId, string branch, bool testMaxLevel = true)
        => BeginJoin(ip, playerId, charName, sectId, branch, testMaxLevel, FrontEnd.JoinTimeoutSeconds,
            ls => { LoadWorldFor(ls); EnterWorld(ls); }, msg => Hud.PushLog($"[color=yellow]{msg}[/color]"));

    public void TeleportLocalPlayerToZone(string zoneId)
    {
        Net.DoUiAction("teleport", zoneId);
    }

    private void SnapLocalHeroAndCamera(float x, float z)
    {
        float y = World.SampleActorHeight(x, z);
        var pos = new Vector3(x, y, z);
        if (_actorNodes.TryGetValue(_localPeerKey, out var node) && GodotObject.IsInstanceValid(node))
        {
            node.GlobalPosition = pos;
            if (_actorStates.TryGetValue(_localPeerKey, out var st))
                st.TargetPos = pos;
            Wc3Cam.FollowTarget = node;
            Wc3Cam.SnapToTarget();
        }
        else
        {
            Wc3Cam.GlobalPosition = pos;
        }
        Net.ViewFocusPos = new Vector2(x, z);
    }

    /// <summary>Cú nhấn chuột phải hiện tại bắt đầu trong thế giới (không bị HUD nuốt), mới cho giữ chuột để chạy.</summary>
    private bool _rightPressStartedInWorld;
    private readonly VLKT.Core.MoveOrderThrottle _holdMoveThrottle = new();

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _holdMoveThrottle.Tick(delta);

        // Smooth 60+ FPS interpolation, ground height clamping, crisp rotation, and foot-matched walk speed
        float posAlpha = 1f - Mathf.Exp(-22f * dt);
        float rotAlpha = 1f - Mathf.Exp(-18f * dt);
        float heightAlpha = 1f - Mathf.Exp(-25f * dt);
        float flyAlpha = 1f - Mathf.Exp(-3f * dt);
        if (!Net.IsHost) Net.TickClientChase(delta, ChaseTargetOf);
        UpdateWorkBar();
        double renderTime = _playout.Advance(LocalSeconds);
        foreach (var (key, st) in _actorStates)
        {
            if (!_actorNodes.TryGetValue(key, out var node) || !GodotObject.IsInstanceValid(node)) continue;

            // Client: nhân vật mình đi theo dự đoán ngay khi bấm chuột (không chờ ping + snapshot), host vẫn là gốc.
            bool predicted = false;
            if (key == _localPeerKey && !Net.IsHost)
            {
                var live = Net.LastLiveSelf;
                bool canMove = live?.CanMove ?? true;
                if (!canMove) Net.LocalMove.Cancel();
                Net.LocalMove.Step(Net.Pathing, delta, (live?.MoveSpeed ?? 0) / 64.0, canMove);
                if (Net.LocalMove.Active)
                {
                    float px = (float)Net.LocalMove.X, pz = (float)Net.LocalMove.Z;
                    st.TargetPos = new Vector3(px, World.SampleActorHeight(px, pz), pz);
                    if (Net.LocalMove.IsMoving)
                    {
                        st.TargetYaw = Mathf.DegToRad((float)Net.LocalMove.FacingDeg);
                        if (st.AnimState is "Stand" or "Walk") st.AnimState = "Walk";
                        st.MoveSpeedMps = (float)((live?.MoveSpeed ?? 0) / 64.0);
                    }
                    predicted = true;
                }
            }

            // On host, follow the authoritative local player directly at 60 FPS (zero 20Hz snapshot lag)
            if (key == _localPeerKey && Net.IsHost && Net.Sessions.TryGetValue(1, out var hs))
            {
                float hx = (float)hs.Entity.X;
                float hz = (float)hs.Entity.Z;
                float hy = ActorHeight(hs.Entity.AnimState, hx, hz);
                st.TargetPos = new Vector3(hx, hy, hz);
                st.TargetYaw = Mathf.DegToRad((float)hs.Entity.FacingDeg);
                st.AnimState = hs.Entity.AnimState;
                st.ActionSeq = hs.Entity.ActionSeq;
                st.MoveSpeedMps = (float)(hs.Entity.GetEffectiveStats().EffectiveMoveSpeed / 64.0);
            }

            Vector3 cur = node.GlobalPosition;
            Vector2 horizDiff = new(st.TargetPos.X - cur.X, st.TargetPos.Z - cur.Z);
            float distSq = horizDiff.LengthSquared();
            bool flying = st.AnimState == SwordFlight.AnimState;
            if ((key != _localPeerKey || flying && !Net.IsHost) && _playout.IsInitialized
                && st.Timeline.TrySample(renderTime, out double ix, out double iz))
            {
                // Người/quái khác: nội suy giữa các snapshot theo đồng hồ host (trễ cố định), không kéo dần về khung mới nhất.
                float fx = (float)ix, fz = (float)iz;
                Vector2 step = new(fx - cur.X, fz - cur.Z);
                distSq = step.LengthSquared() / MathF.Max(dt * dt, 1e-6f) * 0.0025f; // quy về quãng đi trong 1/20 s cho ngưỡng "đang đi"
                float groundY = ActorHeight(st.AnimState, fx, fz);
                float y = step.LengthSquared() > 64f ? groundY : Mathf.Lerp(cur.Y, groundY, heightAlpha);
                node.GlobalPosition = new Vector3(fx, y, fz);
            }
            else if (predicted && distSq <= 64f)
            {
                // Vị trí dự đoán đã mượt theo từng khung: đặt thẳng, chỉ làm mượt độ cao lên/xuống cầu.
                Vector3 next = st.TargetPos;
                if (World.Terrain != null) next.Y = Mathf.Lerp(cur.Y, next.Y, heightAlpha);
                node.GlobalPosition = next;
            }
            else if (distSq > 64f || distSq < 0.000225f)
            {
                node.GlobalPosition = st.TargetPos;
            }
            else
            {
                Vector3 next = cur.Lerp(st.TargetPos, posAlpha);
                // Bước lên/xuống đầu cầu: làm mượt độ cao thay vì giật lên ván cầu trong 1 khung hình.
                if (World.Terrain != null) next.Y = Mathf.Lerp(cur.Y, ActorHeight(st.AnimState, next.X, next.Z), heightAlpha);
                node.GlobalPosition = next;
            }

            // Ngự kiếm: lên xuống từ từ thay vì nhảy thẳng tới độ cao bay
            if (flying || st.Airborne)
            {
                var at = node.GlobalPosition;
                float wanted = ActorHeight(st.AnimState, at.X, at.Z);
                at.Y = Mathf.Lerp(cur.Y, wanted, flyAlpha);
                node.GlobalPosition = at;
                st.Airborne = flying || at.Y - wanted > .1f;
            }

            if (st.LeapFrom is { } leapFrom)
            {
                st.LeapSeconds -= dt;
                var at = node.GlobalPosition;
                Vector2 way = new(st.LeapTo.X - leapFrom.X, st.LeapTo.Z - leapFrom.Z);
                float along = Mathf.Clamp(new Vector2(at.X - leapFrom.X, at.Z - leapFrom.Z).Dot(way) / way.LengthSquared(), 0, 1);
                at.Y = Mathf.Lerp(leapFrom.Y, st.LeapTo.Y, along);
                node.GlobalPosition = at;
                if (st.LeapSeconds <= 0) st.LeapFrom = null;
            }

            var visual = node.GetNodeOrNull<Node3D>(Interned.Path("ModelRoot"));
            if (visual != null)
            {
                visual.Rotation = new Vector3(0, Mathf.LerpAngle(visual.Rotation.Y, st.TargetYaw, rotAlpha), 0);
            }

            if (_actorAnimators.TryGetValue(key, out var animator))
            {
                bool aboard = st.AnimState == FerryRide.AnimState || flying;
                bool isMoving = !aboard && (st.AnimState == "Walk" || distSq > 0.004f);
                if (flying && key.StartsWith("P_")) _flyingSwords.Carry(key, node.GlobalPosition, st.TargetYaw);
                else if (aboard && key.StartsWith("P_")) _ferryBoats.Carry(key, node.GlobalPosition, st.TargetYaw);
                _forms.Apply(node, animator, delta);
                if (_lookViews.TryGetValue(key, out var lookView))
                {
                    lookView.Update(isMoving, st.AnimState == "Death");
                    animator.Riding = lookView.Riding;
                }
                animator.Update(delta, aboard ? "Stand" : st.AnimState, st.ActionSeq, isMoving, st.MoveSpeedMps);
            }
        }

        _flyingSwords.Tick(delta);
        _ferryBoats.Tick(delta, Wc3Cam.GlobalPosition, Graphics.TimeOfDayHours);
        _explorationMarkers.Tick(delta, _localPos);
        UpdateBuffFeedback(delta);
        World.UpdateStreamingAround(Wc3Cam.GlobalPosition.X, Wc3Cam.GlobalPosition.Z);
        Net.ViewFocusPos = new Vector2(Wc3Cam.GlobalPosition.X, Wc3Cam.GlobalPosition.Z);

        if (Hud.IsLobbyVisible || Hud.IsChatFocused || Hud.IsModalOpen) return;
        if (!Net.IsHost && !Net.IsNetworkConnected) return;

        UpdateHover(delta);

        // WC3 hold right-mouse button for smooth movement (when not targeting NPC/Mob/Loot).
        // Chỉ khi cú nhấn bắt đầu trong thế giới: chuột phải lên HUD (vd. bật tự động kỹ năng ở thanh hành động) không làm nhân vật chạy.
        if (!Input.IsMouseButtonPressed(MouseButton.Right)) _rightPressStartedInWorld = false;
        if (_rightPressStartedInWorld && Input.IsMouseButtonPressed(MouseButton.Right) && _actorNodes.TryGetValue(_localPeerKey, out var heroNode))
        {
            var hitPos = Wc3Cam.RaycastGround(GetViewport().GetMousePosition(), heroNode.GlobalPosition.Y, World.Terrain);
            if (hitPos.HasValue)
            {
                bool onNpc = !LocalFlying && World.FindNearestNpc(hitPos.Value, 2.2f).HasValue;
                string nearActor = LocalFlying ? "" : FindNearestActorKey(hitPos.Value, 2.2f, includePlayer: false);
                if (!onNpc && string.IsNullOrEmpty(nearActor) && _holdMoveThrottle.ShouldSend(hitPos.Value.X, hitPos.Value.Z))
                {
                    // Giữ chuột: tối đa 10 lệnh/giây và chỉ khi đích đổi ≥ 0.5m (trước đây gửi mỗi khung hình, host tìm đường A* mỗi lệnh).
                    Net.SendMoveOrder(hitPos.Value.X, hitPos.Value.Z);
                }
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Hud.IsLobbyVisible || Hud.IsChatFocused) return;
        // Giao diện cảm ứng tự xử lý chạm vào thế giới (TouchHud); chuột giả lập từ ngón tay không được ra lệnh lần nữa.
        if (VLKT.UI.TouchMode.Active && @event is InputEventMouse) return;

        if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            float heroY = _actorNodes.TryGetValue(_localPeerKey, out var heroNode) ? heroNode.GlobalPosition.Y : 0f;
            var hitPos = Wc3Cam.RaycastGround(mb.Position, heroY, World.Terrain);
            if (!hitPos.HasValue) return;

            if (mb.ButtonIndex == MouseButton.Right)
            {
                _rightPressStartedInWorld = true;
                _attackMoveArmed = false;

                if (LocalFlying)
                {
                    _holdMoveThrottle.Force(hitPos.Value.X, hitPos.Value.Z);
                    Net.SendMoveOrder(hitPos.Value.X, hitPos.Value.Z);
                    SpawnMoveIndicator(hitPos.Value);
                    return;
                }

                // 1. Check NPC interaction first
                var npc = World.FindNearestNpc(hitPos.Value, 3.0f);
                if (npc.HasValue)
                {
                    Net.SendMoveOrder(npc.Value.pos.X, npc.Value.pos.Z + 1.8f);
                    Hud.OpenNpcDialog(npc.Value.npcId, npc.Value.name, npc.Value.rawUnitId);
                    return;
                }

                // 2. Check Ground Loot pickup or Mob auto-attack
                string actorKey = FindNearestActorKey(hitPos.Value, 3.0f, includePlayer: false);
                if (actorKey.StartsWith("L_"))
                {
                    Net.SendPickupLoot(actorKey[2..]);
                    return;
                }
                if (actorKey.StartsWith("M_"))
                {
                    _selectedEntityId = actorKey;
                    Hud.SetSelectedTarget(actorKey);
                    Net.SendAttackMob(actorKey[2..]);
                    return;
                }

                // 3. Move order
                _holdMoveThrottle.Force(hitPos.Value.X, hitPos.Value.Z);
                Net.SendMoveOrder(hitPos.Value.X, hitPos.Value.Z);
                SpawnMoveIndicator(hitPos.Value);
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                var npc = World.FindNearestNpc(hitPos.Value, 3.0f);
                if (npc.HasValue)
                {
                    Hud.SetSelectedTarget(npc.Value.name);
                    Hud.OpenNpcDialog(npc.Value.npcId, npc.Value.name, npc.Value.rawUnitId);
                    return;
                }

                string actorKey = FindNearestActorKey(hitPos.Value, 3.5f, includePlayer: true);
                _selectedEntityId = actorKey;
                Hud.SetSelectedTarget(actorKey);

                if (actorKey.StartsWith("L_"))
                {
                    Net.SendPickupLoot(actorKey[2..]);
                    return;
                }
                if (_attackMoveArmed)
                {
                    _attackMoveArmed = false;
                    AutoPlay.NotifyManualInput();
                    if (actorKey.StartsWith("M_")) Net.SendAttackMob(actorKey[2..]);
                    else
                    {
                        // WC3 A-click đất: đi tới đó, gặp quái trên đường thì đánh.
                        Net.SendAttackMove(hitPos.Value.X, hitPos.Value.Z);
                        SpawnMoveIndicator(hitPos.Value);
                    }
                }
            }
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            string action = VLKT.UI.Keybinds.ActionFor(key.Keycode);
            if (key.Keycode == Key.Escape && _attackMoveArmed) { _attackMoveArmed = false; return; }
            if (action == "attack_move") { _attackMoveArmed = true; Hud.PushLog("[color=orange]A-Click: chọn quái để đánh, hoặc chọn nơi để vừa đi vừa đánh quái quanh đó.[/color]"); }
            else if (action.StartsWith("slot_")) { AutoPlay.NotifyManualInput(); CastHotkeySkill(action[5..]); }
            else if (action == "jianghu_cast") { AutoPlay.NotifyManualInput(); Net.DoUiAction("jianghu", "cast"); }
            else if (action == "khinh_cong_alt") { AutoPlay.NotifyManualInput(); CastHotkeySkill("C"); }
            else if (action == "camera_mode")
            {
                Wc3Cam.LockOnHero = !Wc3Cam.LockOnHero;
                Hud.PushLog(Wc3Cam.LockOnHero
                    ? "[color=#9fe8a0]Camera: khóa theo nhân vật.[/color]"
                    : "[color=#9fe8a0]Camera: tự do kiểu WC3 (kéo mép màn hình, F1 về nhân vật).[/color]");
            }
        }
    }

    public void CastHotkeySkill(string hotkey, Vector3? targetPosOverride = null)
    {
        AutoPlay?.NotifyManualInput();
        var s = Net.LocalSession;
        if (s == null) return;
        var sect = Content.Sects.GetValueOrDefault(s.Entity.SectId);
        var branch = sect?.Branches.FirstOrDefault(b => b.Id == s.Entity.Branch) ?? sect?.Branches.FirstOrDefault();
        if (branch == null) return;

        var branchSkills = branch.SkillIds.Select(id => Content.Skills.GetValueOrDefault(id)).Where(k => k != null).Select(k => k!).ToList();
        // Ô phím có thể đã được người chơi kéo thả đổi chiêu: hỏi bố cục thanh hành động trước
        var layout = Hud.NewHud?.Actions.Layout ?? new HotbarLayout();
        string? skillId = layout.Resolve(hotkey.ToUpperInvariant(), branchSkills);
        var skill = skillId == null ? null : Content.Skills.GetValueOrDefault(skillId);
        if (skill == null) return;
        // Giữ chuột từ trước không được phát lệnh đi mới trong lúc chờ host nhận chiêu.
        if (skill.Cast?.HoldFromPulses == true) _rightPressStartedInWorld = false;

        var heroPos = new Vector3((float)s.Entity.X, 0, (float)s.Entity.Z);
        if (!targetPosOverride.HasValue && ResolveSkillTarget(skill, heroPos, out var point, out var mobId))
        {
            Net.SendCastSkill(skill.Id, mobId, point.X, point.Z);
            return;
        }
        Vector3 targetPos = targetPosOverride ?? heroPos;
        if (!targetPosOverride.HasValue && _actorNodes.TryGetValue(_selectedEntityId, out var selNode))
            targetPos = selNode.GlobalPosition;

        string targetMobId = _selectedEntityId.StartsWith("M_") ? _selectedEntityId[2..] : "";
        Net.SendCastSkill(skill.Id, targetMobId, targetPos.X, targetPos.Z);
    }

    /// <summary>Rê chuột: cập nhật actor đang trỏ tới (cho thanh máu trên đầu) và đổi con trỏ theo loại mục tiêu.</summary>
    private void UpdateHover(double delta)
    {
        _hoverTimer -= delta;
        if (_hoverTimer > 0) return;
        _hoverTimer = 0.06;
        if (VLKT.UI.TouchMode.Active) { HoverKey = ""; UpdateLootLabels(0f); return; }
        var mouse = GetViewport().GetMousePosition();
        float y = _actorNodes.TryGetValue(_localPeerKey, out var hero) ? hero.GlobalPosition.Y : 0f;
        var hit = Wc3Cam.RaycastGround(mouse, y, World.Terrain);
        HoverKey = "";
        var kind = VLKT.Presentation.CursorKind.Default;
        if (hit.HasValue && !Input.IsMouseButtonPressed(MouseButton.Right))
        {
            if (World.FindNearestNpc(hit.Value, 3.0f).HasValue) kind = VLKT.Presentation.CursorKind.Talk;
            else
            {
                HoverKey = FindNearestActorKey(hit.Value, 2.5f, includePlayer: true);
                if (HoverKey.StartsWith("M_")) kind = VLKT.Presentation.CursorKind.Attack;
                else if (HoverKey.StartsWith("L_")) { kind = VLKT.Presentation.CursorKind.Pickup; }
            }
        }
        _cursor.Set(kind);
        UpdateLootLabels(y);
    }

    /// <summary>Nhãn loot: đồ từ Xanh Dương trở lên luôn hiện; đồ thường chỉ hiện khi đứng gần, rê chuột hoặc giữ Alt (hiện tất cả).</summary>
    private void UpdateLootLabels(float heroY)
    {
        bool alt = Input.IsKeyPressed(Key.Alt);
        var hero = _actorNodes.TryGetValue(_localPeerKey, out var h) ? h.GlobalPosition : Vector3.Zero;
        foreach (var (k, node) in _actorNodes)
        {
            if (!k.StartsWith("L_")) continue;
            var lbl = node.GetNodeOrNull<Label3D>(Interned.Path("LootLabel"));
            if (lbl == null) continue;
            int rarity = (int)lbl.GetMeta(Interned.Name("rarity"), 0);
            float d = new Vector2(node.GlobalPosition.X - hero.X, node.GlobalPosition.Z - hero.Z).Length();
            lbl.Visible = alt || rarity >= 1 || d < 14f || (HoverKey == k);
        }
    }

    private string FindNearestActorKey(Vector3 clickPos, float maxDist, bool includePlayer)
    {
        string bestKey = "";
        float bestDist = maxDist;
        foreach (var (k, node) in _actorNodes)
        {
            if (!includePlayer && k == _localPeerKey) continue;
            if (k.StartsWith("M_") && ActorInfos.Get(k) is { Hp: <= 0 }) continue; // xác không che đồ rơi và quái đứng cạnh
            float d = new Vector2(node.GlobalPosition.X - clickPos.X, node.GlobalPosition.Z - clickPos.Z).Length();
            if (d < bestDist) { bestDist = d; bestKey = k; }
        }
        return bestKey;
    }

    /// <summary>Vị trí + bán kính va chạm của quái theo snapshot mới nhất, cho máy khách tự đuổi tới tầm đánh.</summary>
    private (double X, double Z, double Radius)? ChaseTargetOf(string mobId)
    {
        if (ActorInfos.Get("M_" + mobId) is not { Hp: > 0 } info) return null;
        double radius = Content.Sandbox?.Units.GetValueOrDefault(info.UnitTypeId)?.CollisionRadius ?? 0.5;
        return (info.X, info.Z, radius);
    }

    /// <summary>Thời gian tối đa để dựng hình nhân vật mới trong một snapshot; phần dư sang snapshot sau.</summary>
    private const double ActorBuildBudgetMs = 6;
    /// <summary>Ai đứng gần chừng này thì đang ở trên màn hình: có model là dựng luôn, không đợi lượt.</summary>
    private const float ActorBuildFirstMeters = 30f;

    private void HandleSnapshot(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return;
        var seen = new HashSet<string>();
        double buildMs = 0;
        double hostTime = Net.LastSnapshotHostTime;
        _playout.Observe(hostTime, LocalSeconds, 1.0 / Math.Max(1f, Net.SnapshotRateHz));

        foreach (var token in payload.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = token.Split('|');
            if (f.Length < 8) continue;
            string kind = f[0]; // P, C, M, L
            string key = $"{kind}_{f[1]}";
            seen.Add(key);

            string name = f[2];
            string sectId = kind == "P" ? f[3] : "";
            string branchId = kind == "P" && f.Length > 13 ? f[13] : "";
            string sectKey = string.IsNullOrEmpty(branchId) ? sectId : $"{sectId}:{branchId}";
            int level = kind != "L" && int.TryParse(kind == "P" ? f[4] : f[3], out int lv) ? lv : 1;
            float x = float.Parse(kind == "P" ? f[5] : f[4], CultureInfo.InvariantCulture);
            float z = float.Parse(kind == "P" ? f[6] : f[5], CultureInfo.InvariantCulture);
            float hp = float.Parse(kind == "P" ? f[7] : f[6], CultureInfo.InvariantCulture);
            float maxHp = float.Parse(kind == "P" ? f[8] : f[7], CultureInfo.InvariantCulture);
            bool isBoss = kind == "M" && f.Length > 8 && f[8] == "1";
            string unitTypeId = kind == "M" && f.Length > 9 ? f[9]
                              : kind == "L" && f.Length > 8 ? f[8]
                              : kind == "C" && f.Length > 11 ? f[11]
                              : "";
            string look = kind == "P" ? (f.Length > 16 ? f[16] : "") : kind == "C" ? unitTypeId : "";
            float facingDeg = 270f;
            if (kind == "M" && f.Length > 10 && float.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out float fdM)) facingDeg = fdM;
            else if (kind == "P" && f.Length > 10 && float.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out float fdP)) facingDeg = fdP;
            else if (kind == "C" && f.Length > 8 && float.TryParse(f[8], NumberStyles.Float, CultureInfo.InvariantCulture, out float fdC)) facingDeg = fdC;
            int chuyenSinh = kind == "M" && f.Length > 11 && int.TryParse(f[11], out int cs) ? cs : 0;
            string animState = kind == "M" && f.Length > 12 ? f[12]
                             : kind == "P" && f.Length > 11 ? f[11]
                             : kind == "C" && f.Length > 9 ? f[9]
                             : "Stand";
            int actionSeq = 0;
            if (kind == "M" && f.Length > 13) int.TryParse(f[13], out actionSeq);
            else if (kind == "P" && f.Length > 12) int.TryParse(f[12], out actionSeq);
            else if (kind == "C" && f.Length > 10) int.TryParse(f[10], out actionSeq);
            ElementType? element = kind == "M" && f.Length > 14 && int.TryParse(f[14], out int el) && Enum.IsDefined((ElementType)el) ? (ElementType)el : null;
            float y = ActorHeight(animState, x, z);
            if (kind != "L") ActorInfos.Update(new ActorInfo(key, kind, name, level, hp, maxHp, isBoss, chuyenSinh, x, z, unitTypeId, element ?? ElementType.VoHe));
            if (kind == "M" && hp <= 0 && key == _selectedEntityId) ClearSelection();

            Vector3 targetPos = new(x, y, z);
            if (key == _localPeerKey)
            {
                if (!Net.IsHost) Net.LocalMove.Reconcile(x, z);
                _localLevel = level;
                _localPos = targetPos;
                if (kind == "P" && f.Length > 14 && float.TryParse(f[14], NumberStyles.Float, CultureInfo.InvariantCulture, out float stam))
                    LocalStamina = stam;
            }
            bool newlyCreated = false;
            bool sectChanged = kind == "P" && _actorNodes.ContainsKey(key) && _actorSectIds.GetValueOrDefault(key) != sectKey;
            // Hình boss phụ thuộc chuyển sinh (và cờ boss): đổi thì dựng lại, ví dụ boss thế giới đổi chuyển sinh theo server
            bool hadBossLook = _actorBossCs.TryGetValue(key, out int builtCs);
            bool bossLookChanged = kind == "M" && _actorNodes.ContainsKey(key) && (isBoss ? !hadBossLook || builtCs != chuyenSinh : hadBossLook);
            if (bossLookChanged) _actorBossCs.Remove(key);
            bool eliteNow = kind == "M" && !isBoss && MobEliteRules.IsEliteName(name);
            bool eliteLookChanged = kind == "M" && _actorNodes.ContainsKey(key) && _actorEliteLook.Contains(key) != eliteNow;
            // Đồng hành đổi hình thì dựng lại model; người chơi đổi ngoại hình chỉ thay phần gắn thêm (ApplyPlayerLook).
            bool petLookChanged = kind == "C" && _actorNodes.ContainsKey(key) && _actorLooks.GetValueOrDefault(key, "") != look;
            if (kind == "C") _actorLooks[key] = look;
            if (sectChanged || bossLookChanged || eliteLookChanged || petLookChanged)
            {
                _actorNodes[key].QueueFree();
                _actorNodes.Remove(key);
                _actorAnimators.Remove(key);
                _actorStates.Remove(key);
            }
            if (!_actorNodes.TryGetValue(key, out var node))
            {
                // Model chưa nạp xong, hoặc khung hình này đã dựng đủ: để snapshot sau dựng tiếp.
                if (key != _localPeerKey && !World.StreamImmediately
                    && (buildMs >= ActorBuildBudgetMs && _localPos.DistanceTo(targetPos) > ActorBuildFirstMeters
                        || !ActorModelReady(kind, sectKey, name, unitTypeId))) continue;
                long buildStart = System.Diagnostics.Stopwatch.GetTimestamp();
                node = CreateActorVisual(key, kind, name, sectKey, kind == "L" ? int.Parse(f[3]) : 0, unitTypeId, isBoss, facingDeg, chuyenSinh);
                node.Position = targetPos;
                _actorsRoot.AddChild(node);
                _actorNodes[key] = node;
                if (kind != "L")
                {
                    var animator = _actorAnimators[key] = new ActorAnimator(node);
                    if (kind == "M") DressCorpse(f, animator);
                    _actorStates[key] = new ActorSyncState
                    {
                        TargetPos = targetPos,
                        TargetYaw = Mathf.DegToRad(facingDeg),
                        AnimState = animState,
                        ActionSeq = actionSeq
                    };
                }
                if (kind == "P") _actorSectIds[key] = sectKey;
                if (isBoss) _actorBossCs[key] = chuyenSinh;
                if (eliteNow) _actorEliteLook.Add(key); else _actorEliteLook.Remove(key);
                buildMs += System.Diagnostics.Stopwatch.GetElapsedTime(buildStart).TotalMilliseconds;
                newlyCreated = true;
                if (key == _localPeerKey)
                {
                    Wc3Cam.FollowTarget = node;
                    if (!sectChanged) Wc3Cam.SnapToTarget();
                }
            }

            if (kind == "P") ApplyPlayerLook(key, node, look);
            if (kind is "C" or "M") UpdateUndead(node, kind, key, unitTypeId, f, hp, maxHp);
            if (!newlyCreated && kind != "L" && _actorStates.TryGetValue(key, out var st))
            {
                Vector2 snapDelta = new(targetPos.X - st.TargetPos.X, targetPos.Z - st.TargetPos.Z);
                float snapDist = snapDelta.Length();
                float snapDt = 1f / MathF.Max(1f, Net.SnapshotRateHz);
                if (snapDist > 0.02f && snapDist < 8f)
                {
                    st.MoveSpeedMps = Mathf.Lerp(st.MoveSpeedMps, snapDist / snapDt, 0.35f);
                    // WC3 GLB models face +X; R_y(yaw)*(1,0,0) = (cos(yaw), 0, -sin(yaw)) -> yaw = atan2(-dz, dx)
                    st.TargetYaw = Mathf.Atan2(-snapDelta.Y, snapDelta.X);
                }
                else
                {
                    st.TargetYaw = Mathf.DegToRad(facingDeg);
                }
                st.TargetPos = targetPos;
                if (!(key == _localPeerKey && ResolvePredictedCast(st, animState, actionSeq)))
                {
                    st.AnimState = animState;
                    st.ActionSeq = actionSeq;
                }
            }
            if (kind != "L" && _actorStates.TryGetValue(key, out var timelineState))
                timelineState.Timeline.Add(hostTime, x, z);

            if (kind == "P")
            {
                // Ẩn thân (Tấn Ảnh Lệnh): người khác không thấy, bản thân thấy mờ.
                bool stealthed = f.Length > 15 && f[15] == "1";
                if (key == _localPeerKey) SetActorTransparency(node, stealthed ? 0.6f : 0f);
                else node.Visible = !stealthed;
            }

            if (kind != "L")
            {
                var ctx = new VLKT.Presentation.OverheadContext(_localPeerKey, _selectedEntityId, HoverKey, _localLevel, _localPos);
                VLKT.Presentation.ActorOverhead.Update(node, kind, key, name, level, chuyenSinh, hp, maxHp, isBoss, ctx, element);
                if (key == _localPeerKey) UpdateLocalOverheadExtras(node);
            }
        }

        ActorInfos.RemoveMissing(seen);
        if (_selectedEntityId.Length > 0 && !seen.Contains(_selectedEntityId)) ClearSelection();
        foreach (var k in _actorNodes.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _actorNodes[k].QueueFree();
            _actorNodes.Remove(k);
            _actorAnimators.Remove(k);
            _actorStates.Remove(k);
            _actorSectIds.Remove(k);
            _actorBossCs.Remove(k);
            _actorEliteLook.Remove(k);
            _lookViews.Remove(k);
            _actorLooks.Remove(k);
        }

        var localSession = Net.LocalSession;
        if (localSession != null) Hud.RefreshStats(localSession);
    }

    /// <summary>
    /// Nút của một thực thể trận đấu: người chơi "player_X" ↔ khoá "P_X", quái "id" ↔ "M_id" (trước đây quái không khớp
    /// nên hình gắn vào quái — trúng đòn ở ngực, choáng, hào quang địch — không bao giờ hiện).
    /// </summary>
    private Node3D? ActorNodeForEntity(string id)
    {
        if (id.StartsWith("player_") && _actorNodes.TryGetValue("P_" + id.Substring(7), out var n)) return n;
        if (_actorNodes.TryGetValue(id, out var m)) return m;
        if (_actorNodes.TryGetValue("M_" + id, out var mob)) return mob;
        return _actorNodes.GetValueOrDefault("C_" + id);
    }

    private readonly Dictionary<string, CombatEntity> _buffEntities = new(StringComparer.Ordinal);

    /// <summary>Hiệu ứng buff / debuff trên người (BuffFeedback): quét 10 lần/giây các người gần mình.</summary>
    private void UpdateBuffFeedback(double delta)
    {
        if (!_buffFeedback.BeginPass(delta)) return;
        var localEnt = Net.LocalSession?.Entity;
        Dictionary<string, CombatEntity>? byId = null;
        if (Net.IsHost && Net.Combat != null)
        {
            byId = _buffEntities;
            byId.Clear();
            foreach (var e in Net.Combat.AllEntities()) byId.TryAdd(e.Id, e);
        }
        foreach (var (key, node) in _actorNodes)
        {
            if (!GodotObject.IsInstanceValid(node) || !node.Visible) continue;
            bool isMob = key.StartsWith("M_"), isPlayer = key.StartsWith("P_"), isPet = key.StartsWith("C_");
            if (!isMob && !isPlayer && !isPet) continue;
            if (new Vector2(node.GlobalPosition.X - _localPos.X, node.GlobalPosition.Z - _localPos.Z).LengthSquared() > 40f * 40f) continue;
            if (isMob && ActorInfos.Get(key) is { Hp: <= 0 }) continue;
            string entityId = isPlayer ? "player_" + key[2..] : key[2..];
            bool isLocal = key == _localPeerKey;
            IEnumerable<SeenBuff> buffs;
            if (isLocal && localEnt != null) buffs = localEnt.Buffs.ActiveBuffs.Select(b => new SeenBuff(b.Def, b.Remaining, "", b.Charges));
            else if (byId != null && byId.TryGetValue(entityId, out var ent)) buffs = ent.Buffs.ActiveBuffs.Select(b => new SeenBuff(b.Def, b.Remaining, "", b.Charges));
            else buffs = _buffFeedback.EventBuffsOf(entityId);
            bool names = key == _selectedEntityId || isMob && ActorInfos.Get(key) is { IsBoss: true };
            _buffFeedback.Observe(entityId, node, buffs, isLocal, names, debuffsOnly: isMob || isPet);
        }
        _buffFeedback.EndPass();
    }

    /// <summary>Nhân vật mình: luôn có thanh nội lực dưới thanh máu và các thanh debuff đếm ngược trên đầu.</summary>
    private void UpdateLocalOverheadExtras(Node3D node)
    {
        var bar = node.GetNodeOrNull<OverheadHpBar>(Interned.Path(OverheadHpBar.NodeName));
        var e = Net.LocalSession?.Entity;
        if (bar == null) return;
        if (e == null) { bar.SetMana(null); bar.SetDebuffs(System.Array.Empty<BuffInstance>()); return; }
        double maxMp = e.GetEffectiveStats().MaxMp;
        bar.SetMana(maxMp > 0 ? e.CurrentMp / maxMp : 0);
        bar.SetDebuffs(e.Buffs.ActiveBuffs);
    }

    private string ResolveLootModelPath(string lootItemId, out float dropScale)
    {
        if (CoopNetworkManager.DiscoveryModel(lootItemId) is { } discovery)
        {
            dropScale = discovery.Scale;
            return discovery.Model;
        }
        if (GatherNodes.SkillForItem(lootItemId) is { } gather)
        {
            dropScale = 1.0f;
            return gather.ModelPath;
        }
        if (Net.Content.Items.TryGetValue(lootItemId, out var def))
        {
            if (!string.IsNullOrWhiteSpace(def.DropModelPath))
            {
                dropScale = Mathf.Clamp(def.DropModelScale > 0.05f ? def.DropModelScale : 0.85f, 0.25f, 2.5f);
                return def.DropModelPath;
            }
            if (def.IsConsumable)
            {
                dropScale = 0.45f;
                return def.RestoreMp > 0 && def.RestoreHp <= 0
                    ? "war3mapImported/Item_PotionBlue.glb"
                    : "war3mapImported/Item_PotionGreen.glb";
            }
            if (def.Slot == EquipSlot.Mount)
            {
                dropScale = 0.42f;
                return "war3mapImported/Item_trunglinhthu.glb";
            }
            if (def.Slot == EquipSlot.Book)
            {
                dropScale = 0.42f;
                return "war3mapImported/Item_yeuquyet.glb";
            }
            if (def.Slot != EquipSlot.None)
            {
                dropScale = 1.0f;
                return "war3mapImported/Item_trangbi.glb";
            }
        }

        dropScale = 0.85f;
        return "war3mapImported/Item_ruongvatpham.glb";
    }

    /// <summary>Model của quái theo unit-models.json; null nếu bảng không có hoặc không ghi file.</summary>
    private UnitModelMeta? MobModelMeta(string unitTypeId)
    {
        if (string.IsNullOrEmpty(unitTypeId)) return null;
        if (!_unitModels.TryGetValue(unitTypeId, out var meta)
            && Content.Mobs.TryGetValue(unitTypeId, out var mobDef) && !string.IsNullOrWhiteSpace(mobDef.RawUnitId))
            _unitModels.TryGetValue(mobDef.RawUnitId, out meta);
        return meta != null && !string.IsNullOrWhiteSpace(meta.Glb) ? meta : null;
    }

    /// <summary>File GLB (tính từ data/raw/models) của người chơi, đồng hành hoặc quái.</summary>
    private string ActorModelPath(string kind, string sectId, string unitTypeId)
    {
        if (kind != "P" && CoopNetworkManager.DiscoveryModel(unitTypeId) is { } eventModel) return eventModel.Model;
        if (kind == "P")
        {
            string baseSect = sectId.Split(':', 2)[0];
            // Model theo nhánh từ hero H000..H00I của map gốc, rồi mới tới sect-models.json.
            return HeroModels.For(sectId)
                ?? _sectModelPaths.GetValueOrDefault(sectId)
                ?? _sectModelPaths.GetValueOrDefault(baseSect)
                ?? "war3mapImported/hero_thieulamquyennew6.glb";
        }
        if (kind == "C")
        {
            // Standard VLKT companion/pet model (Linh Nhi), or specific pet unitTypeId if provided
            if (PetLookModel(unitTypeId) is { } lookGlb) return lookGlb;
            if (!string.IsNullOrEmpty(unitTypeId) && _unitModels.TryGetValue(unitTypeId, out var petMeta) && !string.IsNullOrWhiteSpace(petMeta.Glb))
                return petMeta.Glb;
            return CuongThiData.ByUnit(unitTypeId)?.Glb ?? LinhDieuRules.GlbFor(unitTypeId) ?? "war3mapImported/pet_linhnhi.glb";
        }
        return MobModelMeta(unitTypeId)?.Glb ?? CuongThiData.ByUnit(unitTypeId)?.Glb ?? "war3mapImported/Creep_luumanh.glb";
    }

    /// <summary>Người chơi và hình đồng hành phát hạt đúng dữ liệu gốc, bám xương, nên không lơ lửng khi cưỡi thú.</summary>
    private bool UsesMdxEmitters(string kind, string unitTypeId) => kind == "P" || kind == "C" && PetLookModel(unitTypeId) != null;

    /// <summary>True khi dựng được hình này mà không phải đọc file model; chưa thì luồng nền đang nạp.</summary>
    private bool ActorModelReady(string kind, string sectId, string displayName, string unitTypeId)
    {
        string models = Path.Combine(World.RawDataDir, "models");
        if (kind == "L") return VfxSidecarLoader.TemplateReady(Path.Combine(models, ResolveLootModelPath(unitTypeId, out _)));
        if (kind == "P" && HeroModels.IsWuji(sectId, displayName) && !VfxSidecarLoader.TemplateReady(Path.Combine(models, HeroModels.WujiModel)))
            return false;
        return VfxSidecarLoader.TemplateReady(Path.Combine(models, ActorModelPath(kind, sectId, unitTypeId)), UsesMdxEmitters(kind, unitTypeId));
    }

    private Node3D CreateActorVisual(string key, string kind, string displayName, string sectId, int rarityInt, string unitTypeId = "", bool isBoss = false, float facingDeg = 270f, int chuyenSinh = 0)
    {
        var root = new Node3D { Name = key };
        bool isElite = kind == "M" && !isBoss && MobEliteRules.IsEliteName(displayName);

        if (kind == "L")
        {
            // Authentic VLKT 3D ground loot drop model + subtle rarity ring + floating label
            Color rCol = rarityInt switch
            {
                1 => Colors.LimeGreen,
                2 => Colors.DeepSkyBlue,
                3 => Colors.MediumPurple,
                4 => Colors.Gold,
                5 => Colors.Cyan,
                _ => Colors.White
            };

            string dropGlbRel = ResolveLootModelPath(unitTypeId, out float dropScale);
            string fullDropGlb = Path.Combine(World.RawDataDir, "models", dropGlbRel);
            Node3D? lootModel = VfxSidecarLoader.LoadModelWithVfx(fullDropGlb);
            float lootVisualH = 0.50f;
            if (lootModel != null)
            {
                // Chuẩn hóa chiều cao vật phẩm rơi theo tỷ lệ gọn gàng của bản gốc (không bị hộp quá to hay bình thuốc lọt dưới cỏ)
                float rawDropH = MeasureModelHeight(lootModel);
                bool isPotion = dropGlbRel.Contains("Potion", StringComparison.OrdinalIgnoreCase);
                // Điểm thu thập (I01W/I01X/I01Y/I01Z/I07B) là item WC3 vẽ đúng cỡ model gốc (item không có tỷ lệ riêng):
                // không chuẩn hoá chiều cao, vì các lớp sáng cao của Unit_go/Unit_khoangthach làm thân tinh thể bị thu nhỏ xíu.
                bool isGatherNode = GatherNodes.SkillForItem(unitTypeId) != null || CoopNetworkManager.DiscoveryModel(unitTypeId) != null;
                if (dropGlbRel.Contains("NPC_") && rawDropH > .1f)
                {
                    // Cao nhân: cao bằng NPC thân thiện, đứng thở như NPC
                    dropScale = Mathf.Clamp(rawDropH, (float)ActorVisualSize.Height(ActorVisualSize.NpcMinHeight), (float)ActorVisualSize.Height(ActorVisualSize.NpcMaxHeight)) / rawDropH;
                    _ = new ActorAnimator(lootModel);
                }
                float targetDropH = isPotion ? 0.42f : 0.52f;
                float normScale = isGatherNode ? dropScale
                    : rawDropH > 0.05f ? Mathf.Clamp(targetDropH / rawDropH, 0.12f, 1.8f) : dropScale;
                lootModel.Scale = new Vector3(normScale, normScale, normScale);
                lootModel.Position = new Vector3(0, 0.08f, 0);
                lootVisualH = rawDropH > 0.05f ? rawDropH * normScale : targetDropH;
                root.AddChild(lootModel);
            }
            else
            {
                // Fallback only if model file is missing on disk
                root.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.28f, 0.36f) },
                    Position = new Vector3(0, 0.20f, 0),
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = rCol, EmissionEnabled = true, Emission = rCol, EmissionEnergyMultiplier = 1.2f }
                });
            }

            // Vòng sáng mảnh dưới chân vật phẩm rơi theo phẩm chất
            var lootRing = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.31f, Rings = 20, RingSegments = 8 },
                Position = new Vector3(0, 0.05f, 0),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(rCol.R, rCol.G, rCol.B, 0.78f),
                    EmissionEnabled = true,
                    Emission = rCol,
                    EmissionEnergyMultiplier = rarityInt >= 3 ? 1.8f : 1.15f,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                }
            };
            root.AddChild(lootRing);

            if (rarityInt >= 4)
            {
                // Cột sáng cho Hoàng Kim / Bạch Kim để nhìn thấy từ xa
                root.AddChild(new MeshInstance3D
                {
                    Name = "LootBeam",
                    Mesh = new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.16f, Height = 8f },
                    Position = new Vector3(0, 4.0f, 0),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(rCol.R, rCol.G, rCol.B, 0.32f), EmissionEnabled = true, Emission = rCol, EmissionEnergyMultiplier = 2.0f,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                    }
                });
            }
            var lbl = new Label3D
            {
                Name = "LootLabel",
                Text = $"[{displayName}]",
                Position = new Vector3(0, lootVisualH + 0.42f, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                RenderPriority = 12,
                FixedSize = true, // giữ ~17 px trên màn ở mọi mức zoom
                PixelSize = VLKT.Presentation.FloatingTextPool.ScreenTextPixelSize,
                FontSize = 30,
                OutlineSize = 9,
                OutlineModulate = new Color(0f, 0f, 0f, 0.96f),
                Modulate = rCol
            };
            lbl.SetMeta("rarity", rarityInt);
            root.AddChild(lbl);
            return root;
        }

        var modelRoot = new Node3D { Name = "ModelRoot" };
        float modelScale = kind == "C" ? 0.85f : 1.0f;
        float ringRadius = kind == "C" ? 0.48f : 0.56f;
        string glbRel;

        glbRel = ActorModelPath(kind, sectId, unitTypeId);
        if (kind == "C")
        {
            if (LinhDieuRules.GlbFor(unitTypeId) == glbRel) modelScale = (float)LinhDieuRules.ModelScale;
        }
        else if (kind == "M")
        {
            // Real WC3 mob/boss model from unit-models.json (100% map-accurate!)
            if (MobModelMeta(unitTypeId) is { } meta)
            {
                modelScale = Mathf.Clamp(meta.ModelScale > 0.05f ? meta.ModelScale : 1.0f, 0.2f, 5.0f);
                ringRadius = isBoss
                    ? (float)ActorVisualSize.BossRingRadius(chuyenSinh)
                    : Mathf.Clamp(Mathf.Max(0.46f, meta.CollisionRadius * 0.95f), 0.46f, 0.78f);
            }
            else if (CuongThiData.ByUnit(unitTypeId) is { } corpseType)
            {
                modelScale = (float)corpseType.ModelScale;
            }
            else
            {
                modelScale = isBoss ? 1.4f : 1.0f;
                ringRadius = isBoss ? (float)ActorVisualSize.BossRingRadius(chuyenSinh) : 0.52f;
            }
        }
        modelRoot.Rotation = new Vector3(0, Mathf.DegToRad(facingDeg), 0);

        string fullGlb = Path.Combine(World.RawDataDir, "models", glbRel);
        Node3D? realModel = null;
        if (kind == "P" && HeroModels.IsWuji(sectId, displayName))
        {
            realModel = VfxSidecarLoader.LoadModelWithVfx(Path.Combine(World.RawDataDir, "models", HeroModels.WujiModel));
            if (realModel != null)
            {
                // The Blender rig faces +Z. Actor yaw assumes +X, and the dao is already skinned.
                realModel.RotateY(Mathf.Pi / 2);
                glbRel = HeroModels.WujiModel;
                GD.Print($"[Wuji] {key} clips={string.Join(",", ActorAnimator.FindAnimationPlayer(realModel)?.GetAnimationList() ?? Array.Empty<string>())}");
            }
            else GD.PushWarning("[Wuji] GLB unavailable, using branch model.");
        }
        realModel ??= UsesMdxEmitters(kind, unitTypeId) ? VfxSidecarLoader.LoadModelWithMdxEmitters(fullGlb) : VfxSidecarLoader.LoadModelWithVfx(fullGlb);
        float visualHeight = 1.90f;
        if (realModel != null)
        {
            float rawH = ModelBounds.MeasureInStandPose(realModel, this, out float rawMinY, out float _);
            if (kind == "P")
            {
                // "-ride" trong tên file (Thiếu Lâm Thiền Tông, Cái Bang Tịnh Y, Ngũ Độc Cổ Sư) không phải cưỡi thú: map gốc vẽ ba nhánh này
                // cùng cỡ các nhánh đi bộ khác (~2,35m), nên mọi anh hùng dùng chung một chiều cao.
                float targetH = (float)ActorVisualSize.Height(ActorVisualSize.HeroHeight);
                modelScale = rawH > 0.1f ? Mathf.Clamp(targetH / rawH, 0.15f, 4.0f) : 0.72f;
            }
            else if (glbRel.Contains("xetieu"))
            {
                // Xe tiêu: giữ cỡ gốc; model quay đầu về +Z còn hướng đi tính theo +X
                modelScale = 1f;
                realModel.RotateY(Mathf.Pi / 2);
            }
            else if (kind == "C" && glbRel.Contains("NPC_") && rawH > .1f)
                modelScale = (float)ActorVisualSize.Height(ActorVisualSize.NpcMaxHeight) / rawH;
            else if (kind == "C")
            {
                modelScale = UndeadLook.Scale(unitTypeId, rawH)
                    ?? (rawH > 0.1f ? Mathf.Clamp((float)ActorVisualSize.Height(ActorVisualSize.CompanionHeight) / rawH, 0.15f, 5.0f) : 0.65f);
            }
            else if (key.StartsWith("M_corpse_") && UndeadLook.Scale(unitTypeId, rawH) is { } corpseScale)
            {
                modelScale = corpseScale; // xác to đúng bằng con thú lúc còn đứng
            }
            else if (rawH > 0.1f)
            {
                // Giữ đúng tỷ lệ bản gốc cho sinh vật nhỏ (Thỏ, Gà, Chuột...) và thú nhỏ, không ép kéo cao 1.5m bằng người lớn
                bool isTinyCritter = !isBoss && (
                    glbRel.Contains("critters", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Rabbit", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Chicken", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Rat", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Frog", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Thỏ", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Gà", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Chuột", StringComparison.OrdinalIgnoreCase));
                bool isSmallBeast = !isBoss && !isTinyCritter && (
                    glbRel.Contains("Wolf", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Spider", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Snake", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Boar", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Pig", StringComparison.OrdinalIgnoreCase) ||
                    glbRel.Contains("Fox", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Sói", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Hồ Ly", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Nhện", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Rắn", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Heo", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Lợn", StringComparison.OrdinalIgnoreCase) ||
                    displayName.Contains("Chó", StringComparison.OrdinalIgnoreCase));

                if (isBoss)
                {
                    // Boss: chiều cao cố định theo chuyển sinh, để mọi boss cùng cấp to xấp xỉ nhau và luôn hơn hẳn quái thường
                    double bossH = IsSealBoss(unitTypeId) ? ActorVisualSize.SealBossHeight(chuyenSinh, rawH, modelScale) : ActorVisualSize.BossHeight(chuyenSinh);
                    modelScale = Mathf.Clamp((float)bossH / rawH, 0.08f, 8.0f);
                }
                else
                {
                    float renderedH = rawH * modelScale;
                    float minH = (float)ActorVisualSize.Height(isTinyCritter ? ActorVisualSize.TinyCritterMinHeight : isSmallBeast ? ActorVisualSize.SmallBeastMinHeight : ActorVisualSize.MobMinHeight);
                    float maxH = (float)ActorVisualSize.Height(isTinyCritter ? ActorVisualSize.TinyCritterMaxHeight : isSmallBeast ? ActorVisualSize.SmallBeastMaxHeight : ActorVisualSize.MobMaxHeight);
                    if (isTinyCritter) ringRadius = 0.28f;
                    else if (isSmallBeast) ringRadius = Mathf.Min(ringRadius, 0.44f);
                    float clampedH = Mathf.Clamp(renderedH, minH, maxH);
                    modelScale = Mathf.Clamp(clampedH / rawH, 0.08f, 6.0f);
                }
            }
            if (isElite) modelScale *= (float)ActorVisualSize.EliteScale; // quái Tinh Anh: to hơn bản thường
            visualHeight = rawH > 0.1f ? rawH * modelScale : 1.75f;
            if (!isBoss) ringRadius *= (float)ActorVisualSize.GlobalScale; // vòng chọn to theo model (boss đã tính trong BossRingRadius)
            if (kind == "C") ringRadius = MathF.Max(ringRadius, visualHeight * 0.2f); // thú to thì vòng chân to theo
            realModel.Scale = new Vector3(modelScale, modelScale, modelScale);
            if (rawH > 0.1f && rawMinY * modelScale < -0.22f)
            {
                realModel.Position = new Vector3(0, -rawMinY * modelScale, 0);
            }
            modelRoot.AddChild(realModel);
            if (isElite) EliteLook.ApplyRim(realModel);
            if (kind == "C" || key.StartsWith("M_corpse_")) UndeadLook.Dress(root, realModel, unitTypeId, corpse: kind == "M", visualHeight);
            // Bản gốc vẽ vũ khí bằng model rời gắn vào tay hero; gắn sau khi đo chiều cao để không lệch tỷ lệ.
            if (kind == "P") RegisterLookView(key, sectId, modelRoot, realModel, glbRel);
        }
        else
        {
            modelRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CapsuleMesh { Radius = 0.36f, Height = 1.35f },
                Position = new Vector3(0, 0.75f, 0),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = kind == "M" ? Colors.IndianRed : Colors.Gold }
            });
            visualHeight = 1.55f;
        }

        Color ringCol = kind == "P"
            ? new Color(0.22f, 0.90f, 0.28f, 0.78f)
            : kind == "C"
                ? new Color(0.25f, 0.85f, 0.95f, 0.72f)
                : isBoss
                    ? new Color(1.0f, 0.62f, 0.12f, 0.85f)
                    : isElite
                        ? new Color(EliteLook.NameColor.R, EliteLook.NameColor.G, EliteLook.NameColor.B, 0.85f)
                        : new Color(0.95f, 0.24f, 0.18f, 0.78f);
        var ring = new MeshInstance3D
        {
            Name = "SelectionRing",
            Mesh = new TorusMesh { InnerRadius = MathF.Max(0.32f, ringRadius - 0.06f), OuterRadius = ringRadius },
            Position = new Vector3(0, 0.05f, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = ringCol,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                EmissionEnabled = true,
                Emission = new Color(ringCol.R, ringCol.G, ringCol.B),
                EmissionEnergyMultiplier = isBoss ? 1.25f : 0.85f
            }
        };

        // 3D Floating HP Bar (with dark backing) & Nameplate positioned accurately above model head
        float headHeight = Mathf.Clamp(visualHeight + 0.32f, 1.55f, 9f);
        // Thanh máu trên đầu vẽ 2D theo pixel (OverheadBarLayer): quái đỏ, phe mình xanh lục, boss to hơn có khung vàng
        var hpBar = OverheadHpBar.Create(isBoss,
            kind == "M" ? (isBoss ? HealthBarPainter.BossRed : HealthBarPainter.EnemyRed) : HealthBarPainter.FriendGreen,
            isBoss ? new Vector2(128, 10) : isElite ? new Vector2(92, 8) : new Vector2(68, 7), isElite);
        hpBar.Position = new Vector3(0, headHeight, 0);

        // Tên vẽ 2D theo pixel ngay trên thanh máu (OverheadBarLayer); màu được ActorOverhead cập nhật mỗi snapshot
        var lblName = OverheadName.Create(displayName,
            kind == "P" ? Colors.Gold : kind == "C" ? Colors.Aqua : isBoss ? new Color(1.0f, 0.82f, 0.25f) : isElite ? EliteLook.NameColor : Colors.White,
            isBoss, new Vector3(0, headHeight, 0), isElite);

        root.AddChild(modelRoot);
        root.AddChild(ring);
        root.AddChild(hpBar);
        root.AddChild(lblName);
        // Ánh sáng xanh của Tinh Anh.
        if (isElite) root.AddChild(EliteLook.CreateAura(MathF.Max(1.1f, ringRadius * 2.0f)));
        return root;
    }

    private static float MeasureModelHeight(Node3D model)
        => MeasureModelBounds(model, out _, out _);

    /// <summary>Chiều cao model theo hình thật được vẽ (có tính khung xương, bỏ mesh/surface ẩn).</summary>
    private static float MeasureModelBounds(Node3D model, out float minY, out float maxY)
        => ModelBounds.Measure(model, out minY, out maxY);

    private static void PlayActorAnim(Node3D actorRoot, string keyword)
    {
        var ap = FindAnimationPlayer(actorRoot);
        if (ap == null) return;
        foreach (string animName in ap.GetAnimationList())
        {
            if (animName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                if (ap.CurrentAnimation != animName) ap.Play(animName);
                return;
            }
        }
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer ap) return ap;
        foreach (Node c in node.GetChildren())
        {
            var f = FindAnimationPlayer(c);
            if (f != null) return f;
        }
        return null;
    }

    private void SpawnMoveIndicator(Vector3 pos)
    {
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.25f, OuterRadius = 0.42f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.LimeGreen, EmissionEnabled = true, Emission = Colors.LimeGreen, EmissionEnergyMultiplier = 2.0f }
        };
        AddChild(ring);
        ring.GlobalPosition = pos + new Vector3(0, 0.12f, 0);
        GetTree().CreateTimer(0.45).Timeout += () => { if (IsInstanceValid(ring)) ring.QueueFree(); };
    }

    /// <summary>Hiển thị vùng cảnh báo đỏ/vàng nhấp nháy trên mặt đất cho cơ chế phụ bản (nổ nửa sân Tử Quang Các Ải 4, phạm vi Cơ Quan Ải 5, tách Boss Ải 3...).</summary>
    private void SpawnDungeonTelegraph(string shape, float cx, float cz, float sizeX, float sizeZ, float duration, string colorHex)
    {
        if (shape == CoopNetworkManager.BoltShape) { SpawnBolt(cx, cz); return; }
        float y = (World.SampleActorHeight(cx, cz)) + 0.16f;
        Color baseCol = Color.FromHtml(string.IsNullOrWhiteSpace(colorHex) ? "#ff2222" : colorHex);

        var root = new Node3D { Name = "DungeonTelegraph" };
        AddChild(root);
        root.GlobalPosition = new Vector3(cx, y, cz);

        var fillMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(baseCol.R, baseCol.G, baseCol.B, 0.36f),
            EmissionEnabled = true,
            Emission = new Color(baseCol.R, baseCol.G, baseCol.B),
            EmissionEnergyMultiplier = 1.6f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = false,
        };

        var fillMi = new MeshInstance3D { MaterialOverride = fillMat };
        if (shape == "circle")
        {
            float r = MathF.Max(1.0f, sizeX);
            fillMi.Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.04f, RadialSegments = 40 };
        }
        else
        {
            fillMi.Mesh = new PlaneMesh { Size = new Vector2(MathF.Max(1.0f, sizeX), MathF.Max(1.0f, sizeZ)) };
        }
        root.AddChild(fillMi);

        // Viền sáng đậm xung quanh vùng nguy hiểm để nhìn rõ ranh giới an toàn
        var borderMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(baseCol.R, baseCol.G, baseCol.B, 0.92f),
            EmissionEnabled = true,
            Emission = new Color(baseCol.R, baseCol.G, baseCol.B),
            EmissionEnergyMultiplier = 2.6f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (shape == "circle")
        {
            float r = MathF.Max(1.0f, sizeX);
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = MathF.Max(0.2f, r - 0.18f), OuterRadius = r + 0.18f, Rings = 40, RingSegments = 8 },
                MaterialOverride = borderMat,
                Scale = new Vector3(1f, 0.15f, 1f),
            };
            root.AddChild(ring);
        }
        else
        {
            float w = MathF.Max(1.0f, sizeX), d = MathF.Max(1.0f, sizeZ), t = 0.35f;
            void AddEdge(float ex, float ez, float ew, float ed)
            {
                var edge = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(ew, 0.08f, ed) },
                    MaterialOverride = borderMat,
                    Position = new Vector3(ex, 0.03f, ez),
                };
                root.AddChild(edge);
            }
            AddEdge(0f, -d * 0.5f, w, t);
            AddEdge(0f, d * 0.5f, w, t);
            AddEdge(-w * 0.5f, 0f, t, d);
            AddEdge(w * 0.5f, 0f, t, d);
        }

        float dur = MathF.Max(0.4f, duration);
        int pulses = Math.Max(1, (int)MathF.Round(dur / 0.5f));
        var tween = root.CreateTween();
        for (int i = 0; i < pulses; i++)
        {
            float half = (dur / pulses) * 0.5f;
            tween.TweenProperty(fillMat, "albedo_color:a", 0.55f, half);
            tween.TweenProperty(fillMat, "albedo_color:a", 0.22f, half);
        }
        tween.TweenCallback(Callable.From(() => { if (GodotObject.IsInstanceValid(root)) root.QueueFree(); }));
    }

    /// <summary>Thiên lôi đánh xuống một điểm.</summary>
    private void SpawnBolt(float x, float z)
    {
        _vfxDirector.SpawnModel("CLTS_tiaset5", x, z, 0);
        Audio.PlayAttack3D(x, z, "bash");
    }

    /// <summary>
    /// Mỗi đòn trúng: tiếng va chạm và số sát thương, không vẽ hiệu ứng. Hình của chiêu, đòn tay, thú và quái đều do SkillVfxDirector dựng;
    /// đòn chưa có hình riêng (phản đòn, nội tại) chỉ hiện số.
    /// </summary>
    private void ShowCombatNumber(string skillId, float x, float z, float dmg, bool isCrit)
    {
        if (skillId == "attack") Audio.PlayAttack3D(x, z, "metal");
        else if (skillId == "mob_attack") Audio.PlayAttack3D(x, z, "bash");
        SpawnDamageText(x, World.SampleActorHeight(x, z) + 0.6f, z, dmg, isCrit, taken: skillId == "mob_attack");
    }

    private void SpawnDamageText(float x, float y, float z, float dmg, bool isCrit, bool taken = false)
        => _floatText.Spawn(new Vector3(x, y, z), taken ? VLKT.Presentation.FloatKind.Taken : isCrit ? VLKT.Presentation.FloatKind.Crit : VLKT.Presentation.FloatKind.Damage, dmg);

    private static void SetActorTransparency(Node node, float t)
    {
        if (node is GeometryInstance3D g && !Mathf.IsEqualApprox(g.Transparency, t)) g.Transparency = t;
        foreach (var c in node.GetChildren()) SetActorTransparency(c, t);
    }
}
