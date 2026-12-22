using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using VLKT.Core;
using VLKT.Core.AutoPlay;
using VLKT.Net;
using VLKT.Presentation;
using VLKT.UI;

namespace VLKT.AutoPlay;

/// <summary>
/// Trình điều khiển Auto phía client (Godot): mỗi 0,2 giây chụp trạng thái, hỏi AutoPlayBrain
/// và gửi đúng các lệnh mạng mà người chơi vẫn gửi (không đổi giao thức co-op).
/// </summary>
public partial class AutoPlayDriver : Node
{
    public const double TickIntervalSeconds = 0.2;
    public const double PendingTimeoutSeconds = 0.8;

    private MainController _main = null!;
    private double _tickAccum;
    private double _lastManualInputSeconds = -100.0;
    private bool _hasPending;
    private double _pendingSinceSeconds;
    private string _pendingKind = "";
    private string _lastZoneId = "";
    private AutoPlayTier _lastActiveTier = AutoPlayTier.Combat;
    private string _loadedPlayerId = "";

    // Bộ đếm hồi thuốc & trạng thái chiến đấu phía client khi chơi co-op
    private double _clientHpPotEnd;
    private double _clientHpPotAmount;
    private double _clientMpPotEnd;
    private double _clientMpPotAmount;
    private string _pendingPotionItemId = "";
    private double _clientChannelEnd;
    private readonly Dictionary<string, (double From, double Until)> _clientComboWindows = new();
    private readonly Dictionary<string, int> _clientTrapCounts = new();

    public AutoPlayState State { get; } = new();
    public AutoDpsMeter DpsMeter { get; } = new();
    public event Action? ConfigChanged;

    private static double NowSeconds => Time.GetTicksMsec() / 1000.0;

    public AutoPlayConfig Config => _main?.Net?.LocalSession?.AutoPlay ?? _fallbackConfig;
    private readonly AutoPlayConfig _fallbackConfig = new();

    public void Initialize(MainController main)
    {
        _main = main;
        _main.Net.OnUiActionResult += OnUiActionResult;
        _main.Net.OnCombatNetEvent += OnCombatNetEvent;
        _main.Net.OnDeathStateChanged += (dead, _, _, _) =>
        {
            if (dead && Config.Tier != AutoPlayTier.Off)
            {
                SetTier(AutoPlayTier.Off, silent: true);
                ToastService.Show("Đã tắt Auto do nhân vật trọng thương.", ToastKind.Warn);
            }
        };
    }

    public void OnEnteredGame(PlayerSession session)
    {
        _lastZoneId = session.ZoneId;
        State.ResetSession();
        DpsMeter.Clear();
        _hasPending = false;
        _pendingKind = "";
        _clientHpPotEnd = 0;
        _clientMpPotEnd = 0;
        _clientChannelEnd = 0;
        _clientComboWindows.Clear();
        _clientTrapCounts.Clear();
        _loadedPlayerId = session.PlayerId;

        // Nếu là client nối mạng, nạp bản lưu cục bộ nếu có
        if (!_main.Net.IsHost)
            LoadLocalClientConfig(session);

        session.AutoPlay.Normalize();
        if (session.AutoPlay.Tier != AutoPlayTier.Off)
            _lastActiveTier = session.AutoPlay.Tier;
        if (session.AutoPlay.Tier == AutoPlayTier.Afk)
            State.SetAnchor(session.Entity.X, session.Entity.Z);
        ConfigChanged?.Invoke();
    }

    public void NotifyManualInput()
    {
        _lastManualInputSeconds = NowSeconds;
    }

    public void CycleTier()
    {
        var next = Config.Tier switch
        {
            AutoPlayTier.Off => AutoPlayTier.Survival,
            AutoPlayTier.Survival => AutoPlayTier.Combat,
            AutoPlayTier.Combat => AutoPlayTier.Afk,
            _ => AutoPlayTier.Off,
        };
        SetTier(next);
    }

    public void ToggleOnOff()
    {
        if (Config.Tier == AutoPlayTier.Off)
            SetTier(_lastActiveTier == AutoPlayTier.Off ? AutoPlayTier.Combat : _lastActiveTier);
        else
            SetTier(AutoPlayTier.Off);
    }

    public void SetTier(AutoPlayTier tier, bool silent = false)
    {
        var s = _main.Net.LocalSession;
        if (s == null) return;
        if (tier != AutoPlayTier.Off) _lastActiveTier = tier;
        State.Sequence.Reset();
        s.AutoPlay.Tier = tier;
        if (tier == AutoPlayTier.Afk)
        {
            State.SetAnchor(s.Entity.X, s.Entity.Z);
            State.LastMoveTargetId = "";
            State.LastMoveCheckTime = -1;
            State.WasMovingTowardTarget = false;
        }
        else if (tier == AutoPlayTier.Off)
        {
            State.ClearAnchor();
            _hasPending = false;
        }
        SaveConfig();
        if (!silent)
            ToastService.Show($"Auto: {TierLabel(tier)}", tier == AutoPlayTier.Off ? ToastKind.Info : ToastKind.Good, 2.2);
    }

    public void ToggleSkillDisabled(string skillId)
    {
        var s = _main.Net.LocalSession;
        if (s == null || string.IsNullOrEmpty(skillId)) return;
        AutoSkillSet set = State.Sequence.BossActive ? s.AutoPlay.Boss : s.AutoPlay;
        if (set.Combo.Contains(skillId) && !set.IsSkillDisabled(skillId))
        {
            ToastService.Show("Hãy bỏ chiêu khỏi combo trong F7 trước khi tắt.", ToastKind.Warn);
            return;
        }
        bool manual = set.GetReserveMode(skillId) == ReserveSkillMode.Manual;
        if (manual) set.ReserveModes.Remove(skillId);
        bool next = !manual && !set.IsSkillDisabled(skillId);
        set.SetSkillDisabled(skillId, next);
        SaveConfig();
        string name = _main.Content.Skills.GetValueOrDefault(skillId)?.Name ?? skillId;
        ToastService.Show(next ? $"Auto: tắt {name}" : $"Auto: bật {name}", ToastKind.Info, 1.8);
    }

    public void ResetToPreset()
    {
        var s = _main.Net.LocalSession;
        if (s == null) return;
        var preset = _main.Content.GetAutoPreset(s.Entity.SectId, s.Entity.Branch);
        State.Sequence.Reset();
        s.AutoPlay.ApplyPresetDefaults(preset);
        SaveConfig();
        ToastService.Show("Đã đưa cấu hình Auto về mặc định theo nhánh.", ToastKind.Good, 2.2);
    }

    public void SaveConfig()
    {
        var s = _main.Net.LocalSession;
        if (s == null) return;
        s.AutoPlay.Normalize();
        if (_main.Net.IsHost)
            _main.Net.SavePlayer(s);
        else
            SaveLocalClientConfig(s);
        ConfigChanged?.Invoke();
    }

    public static string TierLabel(AutoPlayTier tier) => tier switch
    {
        AutoPlayTier.Off => "Tắt",
        AutoPlayTier.Survival => "Sinh tồn",
        AutoPlayTier.Combat => "Chiến đấu",
        AutoPlayTier.Afk => "Treo máy",
        _ => "Tắt"
    };

    public override void _Process(double delta)
    {
        if (_main == null || _main.Hud.IsLobbyVisible) return;
        var s = _main.Net.LocalSession;
        if (s == null) return;

        // Tắt auto khi đổi bản đồ
        if (_lastZoneId.Length > 0 && s.ZoneId != _lastZoneId)
        {
            _lastZoneId = s.ZoneId;
            if (s.AutoPlay.Tier != AutoPlayTier.Off)
            {
                SetTier(AutoPlayTier.Off, silent: true);
                ToastService.Show("Đã tắt Auto do chuyển khu vực.", ToastKind.Info, 2.5);
            }
            return;
        }
        _lastZoneId = s.ZoneId;

        if (s.AutoPlay.Tier == AutoPlayTier.Off) return;

        // Tắt auto khi mở cửa sổ NPC / giao dịch
        if (_main.Ui.Windows.IsOpen("npc"))
        {
            SetTier(AutoPlayTier.Off, silent: true);
            ToastService.Show("Đã tắt Auto khi trò chuyện NPC.", ToastKind.Info, 2.2);
            return;
        }

        if (!s.Entity.IsAlive || s.Death.IsDead)
        {
            SetTier(AutoPlayTier.Off, silent: true);
            return;
        }

        _tickAccum += delta;
        if (_tickAccum < TickIntervalSeconds) return;
        _tickAccum = 0;

        double now = NowSeconds;
        if (_hasPending)
        {
            if (now - _pendingSinceSeconds < PendingTimeoutSeconds) return;
            _hasPending = false;
            _pendingKind = "";
            State.Log.UpdateLastResult("hết giờ chờ");
        }

        var snap = BuildSnapshot(s, now);
        var preset = _main.Content.GetAutoPreset(s.Entity.SectId, s.Entity.Branch);
        var intent = AutoPlayBrain.Decide(snap, s.AutoPlay, preset, State);

        // Cảnh báo hết thuốc một lần
        CheckOutOfPotionWarnings(snap, s.AutoPlay);

        if (!string.IsNullOrEmpty(intent.WarningKey) && State.TryMarkWarningSent(intent.WarningKey))
            ToastService.Show(intent.WarningMessage, ToastKind.Warn, 3.5);

        // Nếu hết thuốc + máu nguy hiểm và đã về tới neo -> tự tắt treo máy
        if (intent.WarningKey == AutoMovementRules.StopNoPotionWarningKey)
        {
            SetTier(AutoPlayTier.Off, silent: true);
            return;
        }

        if (intent.Kind == AutoIntentKind.None) return;

        ExecuteIntent(intent, s, now);
    }

    private void CheckOutOfPotionWarnings(AutoPlaySnapshot snap, AutoPlayConfig cfg)
    {
        bool hasHp = AutoSurvivalRules.HasUsablePotion(snap.BagItems, snap.Self, wantHp: true);
        if (hasHp) State.SentWarnings.Remove("out_of_hp_potion");
        else if (snap.Self.HpPct < cfg.HpPotionThresholdPct && State.TryMarkWarningSent("out_of_hp_potion"))
            ToastService.Show("Auto: hết thuốc hồi sinh lực!", ToastKind.Warn, 3.5);

        bool hasMp = AutoSurvivalRules.HasUsablePotion(snap.BagItems, snap.Self, wantHp: false);
        if (hasMp) State.SentWarnings.Remove("out_of_mp_potion");
        else if (snap.Self.MpPct < cfg.MpPotionThresholdPct && State.TryMarkWarningSent("out_of_mp_potion"))
            ToastService.Show("Auto: hết thuốc hồi nội lực!", ToastKind.Warn, 3.5);
    }

    private AutoPlaySnapshot BuildSnapshot(PlayerSession s, double now)
    {
        var e = s.Entity;
        AutoPotionChannelState potions;
        if (_main.Net.IsHost)
        {
            potions = new AutoPotionChannelState(
                e.Potions.HpCooldownRemaining,
                e.Potions.HpPendingTotal,
                e.Potions.MpCooldownRemaining,
                e.Potions.MpPendingTotal);
        }
        else
        {
            double hpRem = Math.Max(0, _clientHpPotEnd - now);
            double mpRem = Math.Max(0, _clientMpPotEnd - now);
            double hpPend = hpRem > 5.0 ? _clientHpPotAmount * Math.Clamp(hpRem - 5.0, 0, 10) : 0;
            double mpPend = mpRem > 5.0 ? _clientMpPotAmount * Math.Clamp(mpRem - 5.0, 0, 10) : 0;
            potions = new AutoPotionChannelState(hpRem, hpPend, mpRem, mpPend);
        }

        var enemies = new List<AutoEntityInfo>();
        var allies = new List<AutoEntityInfo>();
        var loots = new List<AutoLootInfo>();
        AutoEntityInfo? selected = null;
        string selKey = _main.SelectedEntityId;
        string localKey = _main.LocalPeerKey;
        // Máy khách: thú, bẫy, quái đang đánh ai, buff/ngũ hành quái chỉ host biết → lấy từ trạng thái sống host gửi.
        var clientAuto = _main.Net.IsHost ? null : _main.Net.LastLiveSelf?.Auto;

        foreach (var kv in _main.ActorInfos.All)
        {
            var info = kv.Value;
            if (info.Kind == "M")
            {
                string mobId = info.Key.StartsWith("M_") ? info.Key[2..] : info.Key;
                IReadOnlyList<AutoBuffSnapshot>? buffs = null;
                string targetOfMob = "";
                ElementType el = ElementType.VoHe;
                if (_main.Net.IsHost && _main.Net.Combat != null && _main.Net.Combat.FindEntity(mobId) is { } mobEnt)
                {
                    buffs = mobEnt.Buffs.ActiveBuffs
                        .Select(b => new AutoBuffSnapshot(b.Def.Id, b.Remaining, b.Def.IsDebuff, b.Def.Control))
                        .ToList();
                    el = mobEnt.GetEffectiveStats().Element;
                    if (_main.Net.Mobs.TryGetValue(mobId, out var mobEntry))
                        targetOfMob = mobEntry.ai.CurrentTargetId;
                }
                else if (clientAuto != null && clientAuto.Mobs.TryGetValue(mobId, out var liveMob))
                {
                    buffs = ToAutoBuffs(liveMob.Buffs);
                    el = liveMob.Element;
                    targetOfMob = liveMob.Target;
                }
                bool isElite = info.IsBoss || info.Name.Contains("Tinh Anh", StringComparison.OrdinalIgnoreCase);
                var ae = new AutoEntityInfo(
                    mobId, info.Name, info.Level, info.ChuyenSinh,
                    info.Hp, info.MaxHp, info.IsBoss, isElite,
                    info.Hp > 0, info.X, info.Z, targetOfMob, buffs, el);
                enemies.Add(ae);
                if (info.Key == selKey) selected = ae;
            }
            else if (info.Kind == "P" && info.Key != localKey)
            {
                string peerEntityId = info.Key.StartsWith("P_") ? "player_" + info.Key[2..] : info.Key;
                IReadOnlyList<AutoBuffSnapshot>? buffs = null;
                if (_main.Net.IsHost && _main.Net.Combat != null && _main.Net.Combat.FindEntity(peerEntityId) is { } allyEnt)
                {
                    buffs = allyEnt.Buffs.ActiveBuffs
                        .Select(b => new AutoBuffSnapshot(b.Def.Id, b.Remaining, b.Def.IsDebuff, b.Def.Control))
                        .ToList();
                }
                else if (clientAuto != null && clientAuto.AllyBuffs.TryGetValue(peerEntityId, out var allyLive))
                    buffs = ToAutoBuffs(allyLive);
                allies.Add(new AutoEntityInfo(
                    peerEntityId, info.Name, info.Level, info.ChuyenSinh,
                    info.Hp, info.MaxHp, false, false,
                    info.Hp > 0, info.X, info.Z, "", buffs));
            }
            else if (info.Kind == "L")
            {
                // Điểm thu thập kỹ năng sống không bao giờ mất: Auto mà nhặt thì sẽ đứng thu thập mãi.
                if (GatherNodes.SkillForItem(info.UnitTypeId) != null) continue;
                string lootId = info.Key.StartsWith("L_") ? info.Key[2..] : info.Key;
                loots.Add(new AutoLootInfo(lootId, info.UnitTypeId, info.X, info.Z));
            }
        }

        // Tìm các thú triệu hồi đang sống, buff trên thú và số bẫy đang đặt của bản thân
        var pets = new HashSet<string>();
        var petBuffs = new List<AutoBuffSnapshot>();
        IReadOnlyDictionary<string, int> trapCounts;
        if (_main.Net.IsHost && _main.Net.Combat != null)
        {
            foreach (var ent in _main.Net.Combat.AllEntities())
            {
                if (!ent.IsAlive || !ent.IsSummon || ent.OwnerId != e.Id) continue;
                if (!string.IsNullOrEmpty(ent.PetKind)) pets.Add(ent.PetKind);
                foreach (var b in ent.Buffs.ActiveBuffs)
                    petBuffs.Add(new AutoBuffSnapshot(b.Def.Id, b.Remaining, b.Def.IsDebuff, b.Def.Control));
            }
            var hostTraps = new Dictionary<string, int>();
            foreach (var tr in _main.Net.Combat.Traps)
                if (tr.Owner == e)
                    hostTraps[tr.Skill.Id] = hostTraps.GetValueOrDefault(tr.Skill.Id) + 1;
            trapCounts = hostTraps;
        }
        else if (clientAuto != null)
        {
            foreach (var kind in clientAuto.PetKinds) pets.Add(kind);
            petBuffs.AddRange(ToAutoBuffs(clientAuto.PetBuffs));
            trapCounts = new Dictionary<string, int>(clientAuto.TrapCounts);
        }
        else
        {
            trapCounts = new Dictionary<string, int>(_clientTrapCounts);
        }

        double combatTime = _main.Net.IsHost && _main.Net.Combat != null ? _main.Net.Combat.Time : now;
        bool isSafeZone = _main.World.CurrentZone.IsSafeZone;

        return AutoPlaySnapshot.From(
            e, s.Inventory, s.Progression, _main.Content,
            now, combatTime, s.ZoneId, isSafeZone, potions,
            selected, enemies, allies, loots, _lastManualInputSeconds,
            s.AutoCastSkillId, pets, _main.Net.Pathing,
            activePetBuffs: petBuffs,
            activeTrapCounts: trapCounts,
            staminaOverride: _main.Net.IsHost ? null : (int)_main.LocalStamina,
            isChannelingOverride: _main.Net.IsHost ? null : (now < _clientChannelEnd),
            comboWindowsOverride: _main.Net.IsHost ? null : new Dictionary<string, (double, double)>(_clientComboWindows));
    }

    private static List<AutoBuffSnapshot> ToAutoBuffs(List<LiveAutoBuffDto> src) =>
        src.Select(b => new AutoBuffSnapshot(b.Id, b.Remaining, b.IsDebuff, b.Control)).ToList();

    private void ExecuteIntent(AutoIntent intent, PlayerSession s, double now)
    {
        string actionName = intent.Kind switch
        {
            AutoIntentKind.UsePotion => _main.Content.Items.GetValueOrDefault(intent.ItemId)?.Name ?? intent.ItemId,
            AutoIntentKind.CastSkill => _main.Content.Skills.GetValueOrDefault(intent.SkillId)?.Name ?? intent.SkillId,
            AutoIntentKind.PressTomeV => "Phím V (Mật Tịch)",
            AutoIntentKind.Move => $"Di chuyển ({intent.TargetX:F0},{intent.TargetZ:F0})",
            AutoIntentKind.AttackTarget => $"Đánh {intent.TargetId}",
            AutoIntentKind.PickupLoot => $"Nhặt {intent.TargetId}",
            AutoIntentKind.ToggleAutoAttack => $"Bật đánh thường {intent.SkillId}",
            _ => intent.Kind.ToString()
        };
        State.Log.Add(now, actionName, intent.Reason, "đã gửi");

        switch (intent.Kind)
        {
            case AutoIntentKind.UsePotion:
                _pendingPotionItemId = intent.ItemId;
                SetPending("potion", now);
                _main.Net.DoUiAction("use", intent.ItemInstanceId);
                break;

            case AutoIntentKind.CastSkill:
                SetPending("cast", now);
                _main.Net.SendCastSkill(intent.SkillId, intent.TargetId, (float)intent.TargetX, (float)intent.TargetZ);
                break;

            case AutoIntentKind.PressTomeV:
                SetPending("jianghu", now);
                _main.Net.DoUiAction("jianghu", "cast");
                break;

            case AutoIntentKind.Move:
                // Di chuyển không khóa pending dài
                _main.Net.SendMoveOrder((float)intent.TargetX, (float)intent.TargetZ);
                break;

            case AutoIntentKind.AttackTarget:
                _main.SelectActor("M_" + intent.TargetId);
                _main.Net.SendAttackMob(intent.TargetId);
                break;

            case AutoIntentKind.PickupLoot:
                SetPending("loot", now);
                _main.Net.SendPickupLoot(intent.TargetId);
                break;

            case AutoIntentKind.ToggleAutoAttack:
                SetPending("autocast", now);
                _main.Net.DoUiAction("autocast", intent.SkillId);
                break;
        }
    }

    private void SetPending(string kind, double now)
    {
        _hasPending = true;
        _pendingKind = kind;
        _pendingSinceSeconds = now;
    }

    private void OnUiActionResult(UiActionResult r)
    {
        double now = NowSeconds;
        if (_hasPending && _pendingKind is "potion" or "jianghu" or "autocast" or "loot")
        {
            _hasPending = false;
            _pendingKind = "";
            State.Log.UpdateLastResult(r.Ok ? "OK" : r.Message);
        }

        if (_pendingKind == "potion" || (!string.IsNullOrEmpty(_pendingPotionItemId)))
        {
            if (r.Ok && r.Message.StartsWith("Đã dùng ", StringComparison.Ordinal))
            {
                var def = _main.Content.Items.GetValueOrDefault(_pendingPotionItemId);
                if (def?.Potion is { } rule)
                {
                    if (rule.Hp) { _clientHpPotEnd = now + 15.0; _clientHpPotAmount = rule.Amount; }
                    else { _clientMpPotEnd = now + 15.0; _clientMpPotAmount = rule.Amount; }
                }
                _pendingPotionItemId = "";
            }
            else if (!r.Ok && r.Message.Contains("giãn cách", StringComparison.OrdinalIgnoreCase))
            {
                var def = _main.Content.Items.GetValueOrDefault(_pendingPotionItemId);
                if (def?.Potion is { } rule)
                {
                    if (rule.Hp) _clientHpPotEnd = Math.Max(_clientHpPotEnd, now + 1.0);
                    else _clientMpPotEnd = Math.Max(_clientMpPotEnd, now + 1.0);
                }
                _pendingPotionItemId = "";
            }
        }
    }

    private void OnCombatNetEvent(string kind, string json)
    {
        var s = _main.Net.LocalSession;
        if (s == null) return;
        string selfId = s.Entity.Id;
        double now = NowSeconds;

        if (kind == CombatNetEvents.Cast)
        {
            var dto = CombatNetEvents.Deserialize<CastEventDto>(json);
            if (dto != null && dto.CasterId == selfId)
            {
                if (_hasPending && _pendingKind == "cast")
                {
                    _hasPending = false;
                    _pendingKind = "";
                    State.Sequence.Confirm(dto.SkillId);
                    State.Log.UpdateLastResult("đã tung");
                }
                if (!_main.Net.IsHost && _main.Content.Skills.TryGetValue(dto.SkillId, out var sk) && sk.ComboOpenSeconds > 0)
                    _clientComboWindows[sk.Id] = (now + sk.ComboOpenDelay, now + sk.ComboOpenDelay + sk.ComboOpenSeconds);
            }
        }
        else if (kind == CombatNetEvents.Channel)
        {
            var dto = CombatNetEvents.Deserialize<ChannelEventDto>(json);
            if (dto != null && dto.CasterId == selfId)
            {
                _clientChannelEnd = dto.Phase == "start" ? now + dto.Seconds : 0;
            }
        }
        else if (kind == CombatNetEvents.Trap)
        {
            var dto = CombatNetEvents.Deserialize<TrapEventDto>(json);
            if (dto != null && dto.OwnerId == selfId)
            {
                if (dto.Phase == "spawn")
                    _clientTrapCounts[dto.SkillId] = _clientTrapCounts.GetValueOrDefault(dto.SkillId) + 1;
                else if (dto.Phase is "trigger" or "expire" or "cleared")
                    _clientTrapCounts[dto.SkillId] = Math.Max(0, _clientTrapCounts.GetValueOrDefault(dto.SkillId) - 1);
            }
        }
        else if (kind == CombatNetEvents.Hit)
        {
            var dto = CombatNetEvents.Deserialize<HitEventDto>(json);
            if (dto != null && dto.CasterId == selfId)
            {
                double total = 0;
                foreach (var h in dto.Hits)
                    if (!h.IsDodged && h.Damage > 0) total += h.Damage;
                if (total > 0) DpsMeter.RecordDamage(now, dto.SkillId, total);
            }
        }
    }

    private static string ClientConfigPath(string playerId)
    {
        string safe = string.Concat(playerId.Split(Path.GetInvalidFileNameChars()));
        return ProjectSettings.GlobalizePath($"user://autoplay/{(string.IsNullOrEmpty(safe) ? "default" : safe)}.json");
    }

    private static void SaveLocalClientConfig(PlayerSession s)
    {
        try
        {
            string path = ClientConfigPath(s.PlayerId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(s.AutoPlay, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* ignore local IO errors */ }
    }

    private static void LoadLocalClientConfig(PlayerSession s)
    {
        try
        {
            string path = ClientConfigPath(s.PlayerId);
            if (!File.Exists(path)) return;
            var cfg = JsonSerializer.Deserialize<AutoPlayConfig>(File.ReadAllText(path));
            if (cfg != null) s.AutoPlay = cfg;
        }
        catch { /* ignore corrupted local file */ }
    }
}
