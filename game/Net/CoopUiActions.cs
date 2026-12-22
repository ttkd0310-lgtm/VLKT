using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Kết quả một thao tác từ UI. Key dùng để UI chọn toast hay chỉ ghi log; Message luôn là tiếng Việt dễ hiểu.</summary>
public readonly record struct UiActionResult(bool Ok, string Key, string Message);

/// <summary>Trạng thái phụ bản gửi kèm để client hiện đồng hồ/ải trên HUD.</summary>
public sealed class DungeonStateDto
{
    public string DungeonId { get; set; } = "";
    public string Name { get; set; } = "";
    public int Stage { get; set; }
    public int StageCount { get; set; }
    public string StageName { get; set; } = "";
    public string ObjectiveText { get; set; } = "";
    public int RemainingMobs { get; set; }
    public int TotalMobs { get; set; }
    public int RemainingBosses { get; set; }
    public int TotalBosses { get; set; }
    public bool BossSpawned { get; set; }
    public bool WaitingForNextStage { get; set; }
    public double Remaining { get; set; }
    public bool Completed { get; set; }
    public bool Failed { get; set; }
    public bool Hell { get; set; }
}

public sealed class PlayerStateDto
{
    public string SaveJson { get; set; } = "";
    public string ZoneId { get; set; } = "bien_kinh";
    public bool IsDebugTestMode { get; set; }
    public bool HasCompanion { get; set; }
    public CombatStats BaseStats { get; set; } = new();
    public DungeonStateDto? Dungeon { get; set; }
}

/// <summary>
/// Mọi thao tác đổi trạng thái từ UI đi qua đây. Host chạy trực tiếp; client gửi RPC lên host,
/// host trả kết quả và đẩy lại trạng thái nhân vật (client giữ một phiên "gương" chỉ để hiển thị).
/// </summary>
public partial class CoopNetworkManager
{
    public event Action<UiActionResult>? OnUiActionResult;
    /// <summary>Client: kết nối ENet tới host thành công (chưa xác thực phiên bản).</summary>
    public event Action? OnJoinConnected;
    /// <summary>Client: không kết nối được tới host.</summary>
    public event Action<string>? OnJoinFailed;
    /// <summary>Client: host trả kết quả xác thực (ok=false kèm lý do, ví dụ lệch phiên bản).</summary>
    public event Action<bool, string>? OnHandshakeResult;
    public event Action? OnPlayerStateChanged;
    public event Action<string>? OnLocalZoneChanged;
    public event Action<string, float, float, string>? OnLocalTeleported;

    private PlayerSession? _mirrorSession;
    private DungeonStateDto? _mirrorDungeon;

    /// <summary>Phiên của người chơi cục bộ: thật nếu là host, bản sao đồng bộ nếu là client.</summary>
    public PlayerSession? LocalSession => IsHost ? Sessions.GetValueOrDefault(1) : _mirrorSession;

    public DungeonStateDto? LocalDungeonState
    {
        get
        {
            if (!IsHost) return _mirrorDungeon;
            return ActiveDungeon == null ? null : BuildDungeonDto(ActiveDungeon);
        }
    }

    private static DungeonStateDto BuildDungeonDto(DungeonInstance d) => new()
    {
        DungeonId = d.Def.Id,
        Name = d.Def.Name,
        Stage = Math.Min(d.CurrentStageIndex + 1, Math.Max(1, d.ActiveStages.Count)),
        StageCount = d.ActiveStages.Count,
        StageName = d.CurrentStage?.Name ?? (d.IsCompleted ? "Hoàn thành" : ""),
        ObjectiveText = d.WaitingForNextStage
            ? $"Đã hoàn thành ải! Nhặt vật phẩm & gặp Sứ Giả Chuyển Ải để sang {d.NextStage?.Name ?? "ải tiếp theo"}."
            : (d.CurrentStage?.ObjectiveText ?? ""),
        RemainingMobs = d.RemainingWaveMobs,
        TotalMobs = d.TotalWaveMobs,
        RemainingBosses = d.RemainingBosses,
        TotalBosses = d.TotalBosses,
        BossSpawned = d.BossSpawned,
        WaitingForNextStage = d.WaitingForNextStage,
        Remaining = d.RemainingSeconds,
        Completed = d.IsCompleted,
        Failed = d.IsFailed,
        Hell = d.Difficulty == DungeonDifficulty.Hell,
    };

    // ---- Điểm vào duy nhất cho UI ----

    /// <summary>
    /// kind: potential|skill|buy|use|enhance|unequip|sell|sell_many|drop|accept|turnin|dungeon|hoacanh|chuyensinh|acupoint|companion|teleport|save
    /// </summary>
    public UiActionResult DoUiAction(string kind, string a = "", string b = "", int n = 0)
    {
        if (IsHost)
        {
            var r = ExecuteUiAction(1, kind, a, b, n);
            OnUiActionResult?.Invoke(r);
            OnPlayerStateChanged?.Invoke();
            return r;
        }
        if (!IsNetworkConnected) return new UiActionResult(false, kind + ".offline", "Chưa kết nối tới phòng.");
        RpcId(1, MethodName.RpcUiAction, kind, a, b, n);
        return new UiActionResult(true, kind + ".pending", "");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcUiAction(string kind, string a, string b, int n)
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        var r = ExecuteUiAction(sender, kind, a, b, n);
        RpcId(sender, MethodName.RpcUiActionResult, r.Ok, r.Key, r.Message);
        PushPlayerState(sender);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcUiActionResult(bool ok, string key, string message)
        => OnUiActionResult?.Invoke(new UiActionResult(ok, key, message));

    private UiActionResult ExecuteUiAction(long peerId, string kind, string a, string b, int n)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return new UiActionResult(false, kind + ".nosession", "Chưa vào game.");
        if (s.Death.IsDead && !kind.StartsWith("respawn_") && kind != "save")
            return new UiActionResult(false, kind + ".dead", "Bạn đang trọng thương.");
        string before = StateSignature(s);
        string msg;
        switch (kind)
        {
            case "potential": msg = ActionAllocatePotential(peerId, a, Math.Max(1, n)); break;
            case "skill": msg = ActionUpgradeSkill(peerId, a); break;
            case "autocast": msg = ActionToggleAutoCast(s, a); break;
            case "mattich_claim": msg = ActionMatTichClaim(s); break;
            case "mattich_train": msg = ActionMatTichTrain(s, Math.Max(1, n)); break;
            case "mattich_breakthrough": msg = ActionMatTichBreakthrough(s); break;
            case "yeuquyet_toggle": msg = ActionYeuQuyetToggle(s, n); break;
            case "yeuquyet_upgrade": msg = ActionYeuQuyetUpgrade(s, n); break;
            case "buy": msg = ActionBuyItemQty(peerId, a, Math.Max(1, n)); break;
            case "use": msg = ActionUseOrEquipItem(peerId, a); break;
            case "enhance":
                msg = Enum.TryParse<EquipSlot>(a, out var es) ? ActionEnhanceEquipped(peerId, es) : "Ô trang bị không hợp lệ.";
                break;
            case "unequip": msg = ActionUnequip(peerId, a); break;
            case "sell": msg = ActionSellItem(peerId, a, Math.Max(1, n)); break;
            case "sell_many": msg = ActionSellItems(peerId, a.Split('|', StringSplitOptions.RemoveEmptyEntries)); break;
            case "drop": msg = ActionDropItem(peerId, a); break;
            case "respawn_town": msg = ActionRespawn(s, false); break;
            case "respawn_here": msg = ActionRespawn(s, true); break;
            case "respawn_daibi": msg = ActionAcceptDaiBi(s); break;
            case "move": msg = s.Inventory.TryMoveInSection(a, b, n == 1, Content.Items, out var mvErr) ? "" : mvErr; break;
            case "split": msg = s.Inventory.TrySplitStack(a, n, out var spErr) ? "Đã tách chồng vật phẩm." : spErr; break;
            case "sort": s.Inventory.SortBag(Content.Items); msg = "Đã sắp xếp túi."; break;
            case "socket": msg = s.Inventory.TrySocketGem(a, b, Content.Items, out var skErr) ? "Đã khảm đá vào trang bị." : skErr; break;
            case "accept": msg = ActionAcceptQuest(peerId, a); break;
            case "turnin": msg = ActionTurnInQuest(peerId, a); break;
            case "dungeon":
                msg = ActionStartDungeon(peerId, a, b == "hell" ? DungeonDifficulty.Hell : DungeonDifficulty.Normal, startStageIndex: Math.Max(0, n));
                break;
            case "dungeon_jump_stage":
                msg = ActionJumpDungeonStage(peerId, Math.Max(0, n));
                break;
            case "leave_dungeon":
                msg = ActionLeaveDungeon(peerId);
                break;
            case "hoacanh": msg = ActionAdvanceHoaCanh(peerId); break;
            case "chuyensinh": msg = ActionChuyenSinh(peerId, a); break;
            case "acupoint": msg = ActionUpgradeAcupoint(peerId, a); break;
            case "dandien_absorb": msg = ActionAbsorbChanKhi(peerId, a == "bulk"); break;
            case "kinhmach_reset": msg = ActionResetKinhMach(peerId); break;
            case "companion":
                msg = ActionToggleCompanion(peerId, n);
                break;
            case "companion_advance":
                msg = s.Progression.CompanionTraining.Advance(BuildRepeatableEnv(s));
                RefreshEntityModifiers(s);
                break;
            case "teleport": msg = ActionTeleport(peerId, a); break;
            case "heal": msg = ActionHealFull(peerId); break;
            case "craft_gear":
                if (Content.Sandbox == null || !int.TryParse(a,out int category) || !Content.Sects.TryGetValue(s.Entity.SectId,out var sectDef) ||
                    !sectDef.Branches.Any(x=>x.Id==s.Entity.Branch)) return new(false,"craft_gear.invalid","Công thức hoặc nhánh không hợp lệ.");
                bool crafted = Content.Sandbox.TryCraftGear(s.Progression,s.Inventory,s.Entity,n,category,_rng,out msg);
                GD.Print($"[Sandbox] craft gear category={category} tier={n} success={crafted}");
                break;
            case "brew_potion":
                if (Content.Sandbox == null || a is not ("hp" or "mp")) return new(false,"brew_potion.invalid","Công thức không hợp lệ.");
                bool made = Content.Sandbox.TryBrew(s.Progression,s.Inventory,a=="hp",n,out msg);
                GD.Print($"[Sandbox] brew {a} tier={n} success={made}");
                break;
            case "shop_slot": msg = ActionExecuteShopSlot(peerId, a, Math.Max(1, n)); break;
            case "xa_phu_area": msg = ActionXaPhuArea(peerId, a); break;
            case "hoat_bat_chest": msg = ActionClaimHoatBatChest(peerId); break;
            case "enhance_stone": msg = ActionEnhanceWithStone(peerId, a); break;
            case "downgrade_equip": msg = ActionDowngradeEquip(peerId, a); break;
            case "combine_stone": msg = ActionCombineStone(peerId, Math.Max(1, n)); break;
            case "reset_skills": msg = ActionResetSkills(peerId); break;
            case "reset_potentials": msg = ActionResetPotentials(peerId); break;
            case "dungeon_next_stage": msg = ActionDungeonNpcAdvance(peerId); break;
            case "direct_upgrade": msg = ActionDirectNpcUpgrade(peerId, n); break;
            case "npc_talk": msg = ActionNpcTalk(peerId, a); break;
            case "tanthu_skip": msg = ActionTanThuSkip(peerId); break;
            case "comau_feed": msg = ActionCoMauFeed(s, a); break;
            case "cao_thu": msg = ActionCaoThu(s, a, b); break;
            case "tu_linh": msg = ActionTuLinh(s, a); break;
            case "thanh_hoa": msg = ActionThanhHoaTurnIn(s); break;
            case "yen_tiec": msg = ActionYenTiec(s, a, n); break;
            case "event_npc": msg = ActionEventNpc(s, a, b); break;
            case "jianghu": msg = ActionJianghu(s, a, n); break;
            case "danh_hieu": msg = ActionTitle(s, a, n); break;
            case "phuc_loi": msg = ActionPhucLoi(s, n); break;
            case "ngoai_hinh": return ActionNgoaiHinh(s, a, b, n);
            case "ky_tran_cac": return ActionKyTranCac(s, n);
            case "lich_duyet_recall":
                bool started = TryRecall(s, out msg);
                return new UiActionResult(started, started ? "recall.ok" : "recall.fail", msg);
            case "hkh": msg = ActionHiepKhach(s, a, n); break;
            case "su_mon_pick": msg = ActionSuMonPick(s, n); break;
            case "su_mon_go":
                bool going = TrySuMonTravel(s, a == "master", out msg);
                return new UiActionResult(going, going ? "su_mon_go.ok" : "su_mon_go.fail", msg);
            case "guild_quest": msg = ActionGuildQuest(s); break;
            case "save":
                if (s.IsDebugTestMode) return new UiActionResult(false, "save.test", "Test Nhanh không lưu tiến trình.");
                SavePlayer(s);
                return new UiActionResult(true, "save.ok", "Đang lưu nhân vật trên máy bạn.");
            default: return new UiActionResult(false, kind + ".unknown", "Thao tác không được hỗ trợ.");
        }
        // Thành công = trạng thái nhân vật thực sự đổi (không đoán theo chữ trong thông báo)
        bool ok = before != StateSignature(s);
        if (ok && s.Inventory.PendingStageRewards.Count>0)
        {
            int pending=s.Inventory.PendingStageRewards.Count;
            s.Inventory.DeliverStageRewards();
            if (pending>s.Inventory.PendingStageRewards.Count) msg+=" Đã nhận thưởng phụ bản đang chờ.";
        }
        return new UiActionResult(ok, $"{kind}.{(ok ? "ok" : "fail")}", msg);
    }

    /// <summary>Dấu vân tay các số liệu mà thao tác UI có thể đổi; so trước/sau để biết thao tác có hiệu lực hay không.</summary>
    /// <summary>Chuột phải ô kỹ năng: bật/tắt tự động dùng kỹ năng chính khi đánh thường (Cold Arrows của map gốc).</summary>
    private string ActionToggleAutoCast(PlayerSession s, string skillId)
    {
        if (!Content.Skills.TryGetValue(skillId, out var skill)) return "Không tìm thấy kỹ năng.";
        (s.AutoCastSkillId, string msg) = HeroBasicAttackRules.Toggle(s.AutoCastSkillId, skill, s.Entity);
        return msg;
    }

    private string StateSignature(PlayerSession s)
        => StateSignatureCore(s, includeVitals: true) + "|" + s.Progression.JianghuEquipped + "|" + s.Progression.JianghuTomeLevels.Values.Sum();

    private string StateSignatureCore(PlayerSession s, bool includeVitals)
    {
        var inv = s.Inventory; var p = s.Progression; var e = s.Entity;
        return string.Join('|',
            string.Join(',', inv.Bag.Select(i => i.InstanceId)), s.Death.IsDead, s.AutoCastSkillId,
            inv.Silver, inv.Gold, inv.Bag.Count, inv.Bag.Sum(i => (long)i.Quantity), inv.Bag.Sum(i => i.EnhanceLevel + i.SocketedGems.Count),
            inv.Equipped.Count, string.Join(',', inv.Equipped.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value.InstanceId}:{k.Value.EnhanceLevel}")),
            e.Potentials.UnspentPoints, e.SkillPoints, e.SkillLevels.Values.Sum(), e.Level, e.Exp,
            includeVitals ? (int)e.CurrentHp : 0, includeVitals ? (int)e.CurrentMp : 0,
            s.Quests.Count, s.Quests.Count(q => q.TurnedIn), s.ZoneId, s.Companion != null,
            p.ChuyenSinh, p.HoaCanhLevel, p.HoaCanhMeridian, p.HoaCanhExp, p.KinhMachPoints, p.Acupoints.Values.Sum(),
            p.DanDienChanKhi, p.KhiHaiCap, p.DanDienRealm, p.ChanKhi, p.KimXaTier, p.KimXa[0], p.KimXa[1], p.KimXa[2],
            p.CompanionTraining.Level, p.CompanionTraining.Active?.Type, p.MatTichTier, p.MatTichLevel, p.TranPhaiBookLevel,
            string.Join(',', p.YeuQuyetSlots), string.Join(',', p.YeuQuyetCaoCap),
            p.GuildFund, p.TichLuy, p.CongTrang, p.QuanCong, p.SuMonPoints, p.HiepNghia, p.HiepNghiaChiChung, p.ClaimedRewards.Count, p.TotalHoatBat, p.HeroMedals, p.EventPoints, p.MocNhanPoints, p.HoatBat, p.HoatBatCycles, p.HeroMedalsPending, p.NguSacChiTinh, p.CsPath.ToString(),
            ActiveDungeon?.InstanceId ?? "", ActiveDungeon?.CurrentStageIndex ?? -1, ActiveDungeon?.IsCompleted ?? false,
            ActiveDungeon?.Def.Id ?? "", ActiveDungeon?.Difficulty.ToString() ?? "",
            p.Repeatable.DaTauPoints, p.Repeatable.DaTauSelector, p.Repeatable.DaTauDone, p.Repeatable.DaTauMilestone,
            p.Repeatable.SuMonPoints, p.Repeatable.SuMonAccepted, p.Repeatable.SuMonMob, p.Repeatable.SuMonBoss, p.Repeatable.SuMonRemaining,
            p.Repeatable.SuMonCancels, p.Repeatable.SuMonMilestone, p.Repeatable.SuMonInMatThat, string.Join(',', p.Repeatable.SuMonOffers.Select(o => o.UnitId)), p.Repeatable.TanThuStage, p.Repeatable.TanThuRabbits);
    }

    // ---- Thao tác mới (trước đây UI gọi thẳng vào ProgressionState/Inventory) ----

    public string ActionAdvanceHoaCanh(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        s.Progression.TryAdvanceHoaCanh(s.Entity, s.Inventory, out string m);
        RefreshEntityModifiers(s);
        return m;
    }

    public string ActionChuyenSinh(long peerId, string pathCode)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var rule = Content.NpcCatalog.ShopSlots.Values.FirstOrDefault(x => x.RebirthTier > 0 && x.RebirthTier == s.Progression.ChuyenSinh + 1);
        if (rule == null) return "Không có tầng chuyển sinh tiếp theo.";
        if (NpcShopLogic.TryPurchaseOrCraft(rule,s.Entity,s.Inventory,s.Progression,Content,1,out string m))
            RefreshEntityModifiers(s);
        return m;
    }

    public string ActionUpgradeAcupoint(long peerId, string acupointId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        s.Progression.TryUpgradeAcupoint(acupointId, out string m);
        RefreshEntityModifiers(s);
        return m;
    }

    public string ActionAbsorbChanKhi(long peerId, bool bulk)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        s.Progression.TryAbsorbChanKhi(bulk, out string m);
        return m;
    }

    public string ActionResetKinhMach(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        s.Progression.TryResetKinhMach(out string m);
        RefreshEntityModifiers(s);
        return m;
    }

    public string ActionUnequip(long peerId, string slotName)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        if (!Enum.TryParse<EquipSlot>(slotName, out var slot) || !s.Inventory.TryUnequip(slot, out var inst) || inst == null)
            return "Ô trang bị trống.";
        RefreshEntityModifiers(s);
        string name = Content.Items.GetValueOrDefault(inst.ItemId)?.Name ?? "trang bị";
        return $"Đã tháo {name}.";
    }

    public string ActionSellItem(long peerId, string instanceId, int qty)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var inst = s.Inventory.Bag.FirstOrDefault(i => i.InstanceId == instanceId);
        if (inst == null || !Content.Items.TryGetValue(inst.ItemId, out var def)) return "Không tìm thấy vật phẩm.";
        int amount = Math.Clamp(qty, 1, inst.Quantity);
        inst.Quantity -= amount;
        if (inst.Quantity <= 0) s.Inventory.Bag.Remove(inst);
        long gain = (long)def.SellPriceSilver * amount;
        s.Inventory.Silver += gain;
        OnAudioEvent?.Invoke("gold");
        return $"Đã bán {def.Name} x{amount} (+{gain} bạc).";
    }

    /// <summary>Bán cả chồng của nhiều vật phẩm trong túi cùng lúc (Chủ Tiệm Tạp Hóa).</summary>
    public string ActionSellItems(long peerId, IReadOnlyCollection<string> instanceIds)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        int count = 0;
        long gain = 0;
        foreach (string id in instanceIds.Distinct())
        {
            var inst = s.Inventory.Bag.FirstOrDefault(i => i.InstanceId == id);
            if (inst == null || !Content.Items.TryGetValue(inst.ItemId, out var def) || def.SellPriceSilver <= 0) continue;
            gain += (long)def.SellPriceSilver * Math.Max(1, inst.Quantity);
            s.Inventory.Bag.Remove(inst);
            count++;
        }
        if (count == 0) return "Không có vật phẩm nào được bán.";
        s.Inventory.Silver += gain;
        OnAudioEvent?.Invoke("gold");
        return $"Đã bán {count} món (+{gain} bạc).";
    }

    public string ActionDropItem(long peerId, string instanceId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var inst = s.Inventory.Bag.FirstOrDefault(i => i.InstanceId == instanceId);
        if (inst == null) return "Không tìm thấy vật phẩm.";
        s.Inventory.Bag.Remove(inst);
        string name = Content.Items.GetValueOrDefault(inst.ItemId)?.Name ?? "vật phẩm";
        return $"Đã vứt {name}.";
    }

    public string ActionBuyItemQty(long peerId, string itemId, int qty)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        if (!Content.Items.TryGetValue(itemId, out var item)) return "Không tìm thấy vật phẩm.";
        if (qty <= 0 || qty > Inventory.MaxPurchaseBatch) return "Số lượng mua không hợp lệ.";
        long total = (long)item.BuyPriceSilver * qty;
        if (!s.Inventory.CanAffordSilver(total)) return $"Không đủ ngân lượng (cần {UiTextFormatter.Number(total)} bạc, tính cả vàng).";
        bool stackable = item.Slot == EquipSlot.None;
        int bought = 0;
        for (int i = 0; i < qty; i++)
        {
            if (stackable) { if (!s.Inventory.AddItem(item.Id, 1, true)) break; }
            else if (!s.Inventory.AddItem(item.Id, 1, false)) break;
            bought++;
        }
        if (bought == 0) return "Không thể thêm vào chồng vật phẩm.";
        long paid = (long)item.BuyPriceSilver * bought;
        s.Inventory.TrySpendSilver(paid);
        OnAudioEvent?.Invoke("gold");
        return $"Đã mua {item.Name} x{bought} (-{UiTextFormatter.Number(paid)} bạc).";
    }

    public string ActionHealFull(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var st = s.Entity.GetEffectiveStats();
        bool need = s.Entity.CurrentHp < st.MaxHp - 0.5 || s.Entity.CurrentMp < st.MaxMp - 0.5;
        s.Entity.CurrentHp = st.MaxHp;
        s.Entity.CurrentMp = st.MaxMp;
        return need ? "Đã hồi đầy Sinh Lực và Nội Lực!" : "Sinh Lực và Nội Lực đã đầy.";
    }

    /// <summary>rRoop: bấm rương Hoạt Bát trên HUD → nhận mốc kế tiếp (z1c với SE8[Fk]).</summary>
    public string ActionClaimHoatBatChest(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        if (HoatBatRules.NextMilestone(s.Progression, Content.NpcCatalog) is not { } next)
            return "Thiếu dữ liệu thưởng Hoạt Bát.";
        if (!HoatBatRules.CanClaimNext(s.Progression, Content.NpcCatalog))
            return "Điểm hoạt bát chưa đủ yêu cầu!";
        return ActionExecuteShopSlot(peerId, next.slot.Id.ToString(), 1);
    }

    public string ActionExecuteShopSlot(long peerId, string slotIdStr, int qty)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        if (!int.TryParse(slotIdStr, out int slotId)) return "Ô cửa hàng không hợp lệ.";
        var slot = Content.NpcCatalog.GetShopSlot(slotId);
        if (slot == null) return "Không tìm thấy mục cửa hàng này.";

        if (slot.Id is >= 395 and <= 398 || slot.RebirthTier > 0)
        {
            if (NpcShopLogic.TryPurchaseOrCraft(slot,s.Entity,s.Inventory,s.Progression,Content,qty,out var csMsg))
            {
                RefreshEntityModifiers(s);
                OnAudioEvent?.Invoke("gold");
            }
            return csMsg;
        }

        if (slot.MatchReward != null || slot.RebirthReward != null || slot.ActionKind is "hiep_nghia_exchange" or "military_exchange" or "activity_total")
        {
            if (NpcShopLogic.TryPurchaseOrCraft(slot,s.Entity,s.Inventory,s.Progression,Content,qty,out var result))
                OnAudioEvent?.Invoke("gold");
            return result;
        }

        if (slotId == XaPhuTeleport.OwnSectSlot)
            return SuMonTravel.CoachIndexOf(s.Entity.SectId) is int own
                ? ActionXaPhuTeleport(s, XaPhuTeleport.ForJassIndex(own)!) : "Bạn chưa gia nhập môn phái.";

        // Option 20 & 50: Nhiệm vụ Dã Tẩu (36/37/38) & Nhiệm vụ Sư Môn (123/124/125) — port JASS z1x/z1N/z1w, z1W/z1u/z1a
        if (slotId is 36 or 37 or 38 or 123 or 124 or 125)
            return ActionRepeatableQuest(peerId, slotId);

        // Option 35: Đổi Quẻ Thái Hư Bát Quái (slots 76..82, 107)
        if (slotId is >= 76 and <= 82 or 107)
        {
            if (s.Inventory.Gold < 5) return "Cần 5 vàng để mở Quẻ Thái Hư Bát Quái!";
            s.Inventory.Gold -= 5;
            s.Progression.ChanKhi += 800;
            s.Progression.AddPoint("cong_trang", 500);
            OnAudioEvent?.Invoke("gold");
            return $"Đổi {slot.Title} thành công: +800 Chân Khí, +500 Công trạng!";
        }

        switch (slot.ActionKind)
        {
            case "teleport":
            {
                // Xa Phu: miễn phí, đặt đúng rect đích của JASS zbb (khu môn phái / cổng thành).
                if (XaPhuTeleport.ForSlot(slot.Id) is { } dest)
                    return ActionXaPhuTeleport(s, dest);
                string zoneId = string.IsNullOrEmpty(slot.TargetId) ? "bien_kinh" : slot.TargetId;
                return ActionTeleport(peerId, zoneId);
            }
            case "dungeon_challenge":
            case "dungeon_enter":
            {
                string dgId = string.IsNullOrEmpty(slot.TargetId) ? "tang_kiem" : slot.TargetId;
                return ActionStartDungeon(peerId, dgId, DungeonDifficulty.Normal);
            }
            case "dungeon_reduce":
            {
                string dgId = string.IsNullOrEmpty(slot.TargetId) ? "tang_kiem" : slot.TargetId;
                return ActionStartDungeon(peerId, dgId, DungeonDifficulty.Normal, reducedDifficulty: true);
            }
            case "cs_advance":
                return ActionChuyenSinh(peerId, s.Progression.CsPath.ToString());
            default:
            {
                bool ok = NpcShopLogic.TryPurchaseOrCraft(slot, s.Entity, s.Inventory, s.Progression, Content, qty, out string msg);
                if (ok)
                {
                    RefreshEntityModifiers(s);
                    OnAudioEvent?.Invoke("gold");
                }
                return msg;
            }
        }
    }

    public string ActionEnhanceWithStone(long peerId, string equipInstanceId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        bool ok = EquipmentEnhanceLogic.TryEnhanceAuthentic(s.Inventory, equipInstanceId, Content, out string msg);
        if (ok)
        {
            RefreshEntityModifiers(s);
            OnAudioEvent?.Invoke("gold");
        }
        return msg;
    }

    public string ActionDowngradeEquip(long peerId, string equipInstanceId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        bool ok = EquipmentEnhanceLogic.TryDowngrade(s.Inventory, equipInstanceId, Content, out string msg);
        if (ok) RefreshEntityModifiers(s);
        return msg;
    }

    public string ActionCombineStone(long peerId, int tier)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        bool ok = EquipmentEnhanceLogic.TryCombineStone(s.Inventory, tier, out string msg);
        if (ok) OnAudioEvent?.Invoke("gold");
        return msg;
    }

    /// <summary>Nhận Mật Tịch Sơ Cấp (map gốc z_2: qL=1, qV=1).</summary>
    private string ActionMatTichClaim(PlayerSession s)
    {
        var p = s.Progression;
        if (p.MatTichTier > 0) return "Bạn đã sở hữu Mật Tịch môn phái rồi!";
        p.MatTichTier = 1;
        p.MatTichLevel = 1;
        RefreshEntityModifiers(s);
        return "Đã nhận Mật Tịch Sơ Cấp (cấp 1/100)! Tu luyện đạt cấp 10 sẽ mở kỹ năng ô 14.";
    }

    /// <summary>Tu luyện tăng cấp Mật Tịch (map gốc z_g: qV +1 tối đa 100).</summary>
    private string ActionMatTichTrain(PlayerSession s, int steps)
    {
        var p = s.Progression;
        if (p.MatTichTier <= 0) return "Cần nhận Mật Tịch Sơ Cấp trước!";
        if (p.MatTichLevel >= 100) return "Mật Tịch đã đạt cấp độ tối đa (100/100)!";
        int actual = Math.Min(steps, 100 - p.MatTichLevel);
        long cost = actual * 5L;
        if (s.Inventory.Gold < cost) return $"Cần {cost} vàng để tu luyện +{actual} cấp Mật Tịch (hiện có {s.Inventory.Gold:N0} vàng)!";
        s.Inventory.Gold -= cost;
        p.MatTichLevel += actual;
        RefreshEntityModifiers(s);
        OnAudioEvent?.Invoke("gold");
        string tierName = p.MatTichTier >= 2 ? $"Cao Cấp (tầng phụ {p.MatTichCaoCapLevel}/10)" : $"Sơ Cấp (ô 14 cấp {p.MatTichSkillLevel}/10)";
        return $"Tu luyện Mật Tịch {tierName} lên cấp {p.MatTichLevel}/100!";
    }

    /// <summary>Đột phá Mật Tịch Cao Cấp (map gốc z_i: qL=1 & qV=100, CS3+, 500 vàng, 60000 điểm sư môn → qL=2, qV=1).</summary>
    private string ActionMatTichBreakthrough(PlayerSession s)
    {
        var p = s.Progression;
        if (p.MatTichTier >= 2) return "Bạn đã sở hữu Mật Tịch Cao Cấp rồi!";
        if (p.MatTichTier < 1 || p.MatTichLevel < 100)
            return $"Yêu cầu Mật Tịch Sơ Cấp đạt cấp 100 (hiện cấp {p.MatTichLevel}/100)!";
        if (p.ChuyenSinh < 3)
            return $"Yêu cầu đạt Chuyển Sinh 3 trở lên để đột phá Mật Tịch Cao Cấp (hiện CS {p.ChuyenSinh})!";
        if (s.Inventory.Gold < 500)
            return $"Yêu cầu 500 vàng để đột phá Mật Tịch Cao Cấp (hiện có {s.Inventory.Gold:N0} vàng)!";
        if (p.SuMonPoints < 60000)
            return $"Yêu cầu 60.000 điểm sư môn (hiện có {p.SuMonPoints:N0})!";
        s.Inventory.Gold -= 500;
        p.MatTichTier = 2;
        p.MatTichLevel = 1;
        RefreshEntityModifiers(s);
        OnAudioEvent?.Invoke("gold");
        return "Đột phá Mật Tịch Cao Cấp thành công! Kỹ năng ô 14 đạt cấp 10 — tiếp tục tu luyện để tăng tầng Cao Cấp (1–10)!";
    }

    public string ActionResetSkills(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        int refund = 0;
        foreach (var k in s.Entity.SkillLevels.Keys.ToList())
        {
            if (Content.Skills.TryGetValue(k, out var skDef) && skDef.IsMatTich) continue;
            int lv = s.Entity.SkillLevels[k];
            if (lv > 1) { refund += lv - 1; s.Entity.SkillLevels[k] = 1; }
        }
        if (refund <= 0) return "Chưa có điểm kỹ năng nào để tẩy.";
        s.Entity.SkillPoints += refund;
        RefreshEntityModifiers(s);
        return $"Đã tẩy điểm kỹ năng và hoàn trả {refund} điểm!";
    }

    public string ActionResetPotentials(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var p = s.Entity.Potentials;
        int refund = p.SucManh + p.GanCot + p.NoiCong + p.ThanPhap;
        if (refund <= 0) return "Chưa có điểm tiềm năng nào để tẩy.";
        p.SucManh = p.GanCot = p.NoiCong = p.ThanPhap = 0;
        p.UnspentPoints += refund;
        RefreshEntityModifiers(s);
        return $"Đã tẩy điểm tiềm năng và hoàn trả {refund} điểm!";
    }

    public string ActionDungeonNpcAdvance(long peerId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        if (ActiveDungeon == null) return "Hiện bạn không ở trong phụ bản nào.";
        if (ActiveDungeon.IsCompleted) return "Phụ bản đã hoàn thành! Hãy chọn 'Rời Khỏi' để về Biện Kinh.";
        if (ActiveDungeon.RemainingWaveMobs > 0)
            return $"Cần tiêu diệt hết {ActiveDungeon.RemainingWaveMobs} quái vật của {ActiveDungeon.CurrentStage?.Name ?? "ải hiện tại"} trước!";
        if (ActiveDungeon.BossSpawned)
            return $"Hãy tiêu diệt Boss {ActiveDungeon.CurrentStage?.BossName ?? ""} của ải hiện tại trước!";
        return "Ải hiện tại đang diễn ra — hãy tiếp tục chiến đấu!";
    }

    /// <summary>Các tùy chọn nâng cấp trực tiếp không mở lưới 5×4 (theo đúng zCC/zCA/zCq/Vpt/z_i/znu/zna trong war3map.readable.j).</summary>
    public string ActionDirectNpcUpgrade(long peerId, int optionId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var inv = s.Inventory;
        var prog = s.Progression;
        int tinhThach = inv.Bag.Where(i => i.ItemId == EquipmentEnhanceLogic.StoneTinhThachId).Sum(i => i.Quantity);

        switch (optionId)
        {
            // zCC/zCA/zCq replace the item; enhancing the input is not equivalent.
            case 54 or 80 or 122:
                return "Chưa xác định được trang bị sau nâng cấp. Không trừ vàng, điểm hay nguyên liệu.";
            case 83: // Nâng Cấp Vũ Khí Chiến Cuồng (Vpt)
                return $"Yêu cầu 500 vàng (có {inv.Gold:N0}), 20 Thiên Thạch Tinh Thạch (có {tinhThach}) và Vũ Khí Tuyệt Thế Phá Quân trong hành trang!";
            case 58: // Nâng Cấp Mật Tịch Cao Cấp (z_i)
                return ActionMatTichBreakthrough(s);
            case 59 or 60:
                if (NpcShopLogic.TryAdvanceTranPhaiBook(inv, prog, s.Entity, Content, optionId == 59, out string bookMessage))
                    RefreshEntityModifiers(s);
                return bookMessage;
            case 52: // Nhận Thú Cưỡi Đằng Vụ miễn phí (Dương Môn)
                if (!prog.ClaimedRewards.Add("free_dang_vu"))
                    return "Bạn đã nhận Thú Cưỡi Đằng Vụ miễn phí rồi!";
                inv.AddItem("mount_hoang_phieu", 1, false);
                return "Nhận thành công Thú Cưỡi Đằng Vụ (miễn phí tân thủ)!";
            case 53: // Đổi Quân Công Chương
                if (prog.QuanCong < 100) return $"Cần 100 Quân công để đổi Quân Công Chương (hiện có {prog.QuanCong})!";
                prog.TrySpendPoint("quan_cong", 100);
                inv.Gold += 5;
                prog.AddPoint("cong_trang", 1000);
                OnAudioEvent?.Invoke("gold");
                return "Đổi Quân Công Chương thành công: +5 Vàng, +1.000 Công trạng!";
            case 106: // Nhận Phúc Lợi Bang Hội
                if (prog.GuildLevel < 2) return $"Bang hội cần đạt cấp 2 trở lên (hiện cấp {prog.GuildLevel})!";
                if (!prog.ClaimedRewards.Add($"guild_welfare_{prog.GuildLevel}"))
                    return $"Đã nhận phúc lợi Bang Hội cấp {prog.GuildLevel} rồi!";
                inv.Gold += 30 * prog.GuildLevel;
                prog.ChanKhi += 1000L * prog.GuildLevel;
                OnAudioEvent?.Invoke("gold");
                return $"Nhận phúc lợi Bang Hội cấp {prog.GuildLevel}: +{30 * prog.GuildLevel} Vàng, +{1000 * prog.GuildLevel:N0} Chân Khí!";
            case 112: // Mua Vũ Khí Tinh Khắc (900 vàng, CS1)
                if (prog.ChuyenSinh < 1) return "Yêu cầu Chuyển Sinh 1 trở lên để mua Vũ Khí Tinh Khắc!";
                if (inv.Gold < 900) return $"Cần 900 vàng để mua Vũ Khí Tinh Khắc (hiện có {inv.Gold:N0} vàng)!";
                inv.Gold -= 900;
                inv.AddItem("wpn_tang_kiem", 1, false);
                OnAudioEvent?.Invoke("gold");
                return "Mua thành công Vũ Khí Tinh Khắc (-900 vàng)!";
            case 119: // Nâng Cấp Vũ Khí Sát Tinh
                return $"Yêu cầu: Vũ Khí Sát Thủ trong túi + 500 vàng (có {inv.Gold:N0}) + 10 Thiên Thạch Tinh Thạch (có {tinhThach}) + Thất Thải Linh Lung + Sát Tinh Lệnh!";
            case 120: // Nâng Cấp Chiến Khí Sát Thần
                return $"Yêu cầu: Vũ Khí Sát Tinh trong túi + 1.500 vàng (có {inv.Gold:N0}) + 40 Thiên Thạch Tinh Thạch (có {tinhThach}) + Thất Thải Linh Lung + Sát Thần Lệnh + 3 Hòa Thị Bích!";
            case 125: // Nâng Cấp Vô Cực Giới Chỉ
                return $"Yêu cầu: Chuyển Sinh 10 (hiện CS {prog.ChuyenSinh}) + Thiên Địa Giới + 2.000 vàng (có {inv.Gold:N0}) + 50 Thiên Thạch Tinh Thạch (có {tinhThach}) + Vô Cực Nguyên Tinh!";
            case 126: // Nâng Cấp Minh Tinh Giới Chỉ
                return $"Yêu cầu: Chuyển Sinh 10 (hiện CS {prog.ChuyenSinh}) + Nhật Nguyệt Giới + 2.000 vàng (có {inv.Gold:N0}) + 50 Thiên Thạch Tinh Thạch (có {tinhThach}) + Minh Tinh Chi Hồn!";
            case 97: // Tiết Hạ (sự kiện)
                if (!prog.ClaimedRewards.Add("event_tiet_ha")) return "Bạn đã nhận thưởng Tiết Hạ trong trận này rồi!";
                inv.Silver += 2000;
                prog.AddPoint("su_kien", 2);
                inv.AddItem(EquipmentEnhanceLogic.StoneThienThachId, 1, true);
                OnAudioEvent?.Invoke("gold");
                // z1h: Vsl(lk,4,false)
                return "Nhận thưởng Tiết Hạ: +2.000 Bạc, +1 Thiên Thạch, +2 Điểm Sự Kiện! " + string.Join(". ", HoatBatRules.Gain(prog, HoatBatRules.TietHa));
            case 134: return prog.ClaimHeroMedal();
            case 132: // Nhận Thưởng Cửu Tầng Yêu Tháp
                if (prog.ChuyenSinh < 10) return "Cần tham gia Cửu Tầng Yêu Tháp (CS10+) để nhận thưởng!";
                if (!prog.ClaimedRewards.Add("yeu_thap_reward")) return "Bạn đã nhận thưởng Cửu Tầng Yêu Tháp rồi!";
                inv.Gold += 200;
                prog.ChanKhi += 5000;
                OnAudioEvent?.Invoke("gold");
                return "Nhận thưởng Cửu Tầng Yêu Tháp: +200 Vàng, +5.000 Chân Khí!";
            case 133: // Nhiệm Vụ Bang Hội
                return ActionAcceptQuest(peerId, "q_hiep_khach_hanh");
            default:
            {
                var def = Content.NpcCatalog.GetMenuOption(optionId);
                return def != null && !string.IsNullOrWhiteSpace(def.Description)
                    ? $"{def.Title}: {def.Description}"
                    : "Chưa đủ điều kiện hoặc nguyên liệu thực hiện thao tác này.";
            }
        }
    }

    public string ActionTeleport(long peerId, string zoneId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        var zone = Array.Find(VLKT.World.WorldManager.Zones, z => z.Id == zoneId);
        if (zone == null) return "Không tìm thấy khu vực.";
        var (tx, tz) = ResolveWalkablePos(zone.DefaultSpawnGodot.X, zone.DefaultSpawnGodot.Z);
        MoveSessionTo(s, zone.Id, tx, tz, zone.DisplayName);
        if (!zone.IsDungeon) ClearEmptyDungeon();
        return $"Đã tới {UiTextFormatter.Zone(zone.Id)}.";
    }

    private string ActionXaPhuTeleport(PlayerSession s, XaPhuTeleport.Destination dest)
    {
        // JASS zbb nhớ cổng Biện Kinh / Phượng Tường nơi người chơi lên xe để lúc quay về đặt đúng cổng đó.
        int bk = XaPhuTeleport.GateAt(XaPhuTeleport.BienKinhGates, s.Entity.X, s.Entity.Z);
        int pt = XaPhuTeleport.GateAt(XaPhuTeleport.PhuongTuongGates, s.Entity.X, s.Entity.Z);
        int remembered = dest.GateGroup switch
        {
            XaPhuTeleport.BienKinhGates => s.XaPhuBienKinhGate,
            XaPhuTeleport.PhuongTuongGates => s.XaPhuPhuongTuongGate,
            _ => 0
        };
        var (x, z) = XaPhuTeleport.PickPoint(dest, remembered, Random.Shared);
        if (bk > 0) s.XaPhuBienKinhGate = bk;
        if (pt > 0) s.XaPhuPhuongTuongGate = pt;
        MoveSessionTo(s, dest.ZoneId, x, z, dest.Name);
        ClearEmptyDungeon();
        return $"Xa Phu đã đưa bạn tới {dest.Name}.";
    }

    private string ActionXaPhuArea(long peerId, string areaId)
    {
        if (!Sessions.TryGetValue(peerId, out var s)) return "Chưa vào game.";
        if (XaPhuAreas.Find(areaId) is not { } area) return "Không tìm thấy khu vực.";
        string msg = ActionXaPhuTeleport(s, new(area.Name, "toan_map", new[] { area.Point }, XaPhuTeleport.NoGates));
        // Vài bước cốt truyện chỉ tính khi bước vào ô cổng dẫn tới vùng này.
        if (area.Gate is { } gate) StoryEnterRegionAt(s, gate.X, gate.Z);
        return msg;
    }

    private void ClearEmptyDungeon()
    {
        if (ActiveDungeon != null && !Sessions.Values.Any(p => p.ZoneId == ActiveDungeonZoneId))
        {
            ClearDungeonMobs();
            ActiveDungeon = null;
            ActiveDungeonZoneId = "";
        }
    }

    internal void NotifyPeerTeleported(long peerId, string zoneId, float x, float z, string bannerText)
    {
        if (peerId == 1)
        {
            OnLocalZoneChanged?.Invoke(zoneId);
            OnLocalTeleported?.Invoke(zoneId, x, z, bannerText);
        }
        else
        {
            RpcId(peerId, MethodName.RpcLocalTeleported, zoneId, x, z, bannerText);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcLocalZoneChanged(string zoneId) => OnLocalZoneChanged?.Invoke(zoneId);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcLocalTeleported(string zoneId, float x, float z, string bannerText)
    {
        OnLocalZoneChanged?.Invoke(zoneId);
        OnLocalTeleported?.Invoke(zoneId, x, z, bannerText);
    }

    // ---- Đồng bộ trạng thái nhân vật cho client ----

    /// <summary>Host: gửi trạng thái cho mọi client (gọi định kỳ bởi UiRoot).</summary>
    public void PushAllPlayerStates()
    {
        if (!IsHost) return;
        foreach (long peer in Sessions.Keys.Where(k => k != 1).ToList()) PushPlayerState(peer);
    }

    public void PushPlayerState(long peerId)
    {
        if (!IsHost || peerId == 1 || !Sessions.TryGetValue(peerId, out var s)) return;
        var e = s.Entity;
        var save = Capture(s);
        var dto = new PlayerStateDto
        {
            SaveJson = JsonSerializer.Serialize(save), ZoneId = s.ZoneId, IsDebugTestMode = s.IsDebugTestMode,
            HasCompanion = s.Companion != null, BaseStats = e.BaseStats, Dungeon = ActiveDungeon == null ? null : BuildDungeonDto(ActiveDungeon),
        };
        // Nén + kênh riêng: gói nhân vật lớn (vài chục KB) không chặn hàng đợi tin cậy của lệnh ra chiêu / hiệu ứng.
        RpcId(peerId, MethodName.RpcPlayerState, NetCodec.Pack(JsonSerializer.Serialize(dto)));
        var (major, minor) = PersistentSignature(s);
        if (_lastPushedSignature.GetValueOrDefault(peerId).Major != major) Checkpoint(s);
        _lastPushedSignature[peerId] = (major, minor, Time.GetTicksMsec());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 1)]
    private void RpcPlayerState(byte[] packed)
    {
        if (IsHost) return;
        try
        {
            string? json = NetCodec.Unpack(packed);
            if (json == null) return;
            var dto = JsonSerializer.Deserialize<PlayerStateDto>(json);
            if (dto == null) return;
            var save = JsonSerializer.Deserialize<CharacterSaveData>(dto.SaveJson);
            if (save == null) return;
            var previous = _mirrorSession;
            _mirrorSession = BuildMirrorSession(save, dto);
            // Cấu hình Auto của client chỉ sống ở phía client (lưu file cục bộ), host không gửi về.
            // Giữ lại khi dựng lại bản sao, nếu không mỗi lần host đẩy trạng thái Auto lại về "Tắt".
            if (previous != null && previous.PlayerId == _mirrorSession.PlayerId)
                _mirrorSession.AutoPlay = previous.AutoPlay;
            if (_lastLiveSelf != null) LiveSelfSync.Apply(_mirrorSession.Entity, _lastLiveSelf);
            _mirrorDungeon = dto.Dungeon;
            OnPlayerStateChanged?.Invoke();
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[CoopUiActions] Bỏ qua trạng thái lỗi: {ex.Message}");
        }
    }

    private PlayerSession BuildMirrorSession(CharacterSaveData save, PlayerStateDto dto)
    {
        long me = Multiplayer.GetUniqueId();
        var entity = new CombatEntity
        {
            Id = $"player_{me}", Name = save.CharacterName, SectId = save.SectId, Branch = save.Branch, IsPlayer = true,
            Level = save.Level, Exp = save.Exp, ChuyenSinh = save.Progression.ChuyenSinh, SkillPoints = save.SkillPoints,
            X = save.PosX, Z = save.PosZ, Potentials = save.Potentials, SkillLevels = save.SkillLevels,
            BaseStats = dto.BaseStats,
        };
        var session = new PlayerSession
        {
            PeerId = me, PlayerId = save.PlayerId, ZoneId = dto.ZoneId, Entity = entity, Inventory = save.Inventory,
            Progression = save.Progression, Quests = save.Quests, IsDebugTestMode = dto.IsDebugTestMode,
            AutoCastSkillId = save.AutoCastSkillId ?? "",
        };
        // Client chỉ cần biết có đồng hành hay không để HUD đổi nhãn nút
        if (dto.HasCompanion) session.Companion = new CombatEntity { Id = $"companion_{me}", Name = "Đồng Hành" };
        RefreshEntityModifiers(session);
        entity.CurrentHp = save.CurrentHp;
        entity.CurrentMp = save.CurrentMp;
        return session;
    }
}
