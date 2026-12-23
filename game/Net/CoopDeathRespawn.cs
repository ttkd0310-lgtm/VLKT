using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Chết và hồi sinh của người chơi (host tính, đồng bộ cho từng client qua RpcDeathState; đồng đội thấy máu 0 + hoạt ảnh Death trong snapshot).
/// File riêng để plan VFX sửa lõi combat không đụng vào. Điểm giao: vòng _PhysicsProcess (nhánh người chơi chết, mục 4 phụ bản)
/// và các handler lệnh người chơi (di chuyển, đánh, kỹ năng, nhặt đồ) chỉ thêm một dòng kiểm tra IsDead.
/// </summary>
public partial class CoopNetworkManager
{
    private static readonly (double x, double z) TownSpawn = (-316.0, 328.0);

    /// <summary>Trạng thái chết của người chơi cục bộ: (đã chết, giây đếm ngược, tên kẻ hạ gục).</summary>
    public event Action<bool, double, string, int>? OnDeathStateChanged;

    private bool IsDead(long peerId) => Sessions.TryGetValue(peerId, out var s) && s.Death.IsDead;

    /// <summary>Gọi mỗi tick cho từng người chơi; trả về true nếu người này đang trọng thương (bỏ qua di chuyển, đánh, hồi máu).</summary>
    private bool TickPlayerDeath(PlayerSession s, double delta)
    {
        if (s.Entity.Invulnerable)
        {
            if (s.Entity.CurrentHp < 1) s.Entity.CurrentHp = 1;
            return false;
        }
        if (!s.Death.IsDead && DeathRules.ShouldDie(s.Entity, s.Death)) OnPlayerDied(s);
        if (!s.Death.IsDead) return false;

        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
        s.AutoAttackTargetMobId = "";
        s.Entity.CurrentHp = 0;
        s.Entity.AnimState = "Death";
        int offer = s.Death.ReviveOfferPct;
        if (DeathRules.Tick(s.Death, delta)) ReviveSession(s, inPlace: false);
        else if (offer > 0 && s.Death.ReviveOfferPct == 0) SendDeathState(s);
        return s.Death.IsDead;
    }

    private void OnPlayerDied(PlayerSession s)
    {
        DeathRules.MarkDead(s.Entity, s.Death);
        BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name} đã trọng thương bởi {s.Death.KillerName}.");
        SendDeathState(s);
        // Chỉ Cửu Tầng Yêu Tháp thua khi cả đội trọng thương (vsz5): đồng hồ rút còn 30 giây rồi kết thúc.
        if (ActiveDungeon is { IsCompleted: false, IsFailed: false, Def.FailsOnWipe: true })
        {
            var inDungeon = Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId).ToList();
            if (inDungeon.Count > 0 && DeathRules.AllDead(inDungeon.Select(p => p.Death)))
            {
                if (ActiveDungeon.CutTimeTo(TowerProgress.WipeSeconds))
                    BroadcastChatAll("[Phụ Bản]", $"{ActiveDungeon.Def.Name}: tất cả người chơi đều trọng thương, khiêu chiến thất bại, phụ bản đóng sau {TowerProgress.WipeSeconds:0} giây!");
            }
        }
    }

    /// <summary>Hồi sinh tại thành (hoặc đầu ải đang đánh nếu ở phụ bản) hoặc tại chỗ; luôn đầy máu và nội lực.</summary>
    private void ReviveSession(PlayerSession s, bool inPlace)
    {
        var st = s.Entity.GetEffectiveStats();
        DeathRules.Revive(s.Entity, s.Death, st.MaxHp, st.MaxMp);
        if (!inPlace)
        {
            if (ActiveDungeon != null && !ActiveDungeon.IsCompleted && !ActiveDungeon.IsFailed &&
                s.ZoneId == ActiveDungeonZoneId && ActiveDungeon.CurrentStage != null)
            {
                var stg = ActiveDungeon.CurrentStage;
                var (rx, rz) = ResolveStagePos(stg, stg.PlayerSpawnX ?? ActiveDungeon.Def.EntryX, stg.PlayerSpawnZ ?? ActiveDungeon.Def.EntryZ);
                MoveSessionTo(s, ActiveDungeonZoneId, rx, rz, $"{ActiveDungeon.Def.Name} — {stg.Name}");
                BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name} trọng thương, hồi sinh tại đầu {stg.Name}.");
            }
            else
            {
                MoveSessionTo(s, "bien_kinh", TownSpawn.x, TownSpawn.z, UiTextFormatter.Zone("bien_kinh"));
                BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name} trọng thương về thành dưỡng sức.");
            }
        }
        else
        {
            BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name} dùng Hồi Sinh Đan, hồi sinh tại chỗ.");
        }
        SendDeathState(s);
        if (s.PeerId != 1) PushPlayerState(s.PeerId);
        OnPlayerStateChanged?.Invoke();
    }

    /// <summary>Người chơi chọn "Về thành" (hồi sinh ngay, không chờ hết đếm ngược) hoặc "Hồi sinh tại chỗ" (tốn 1 Hồi Sinh Đan).</summary>
    private string ActionRespawn(PlayerSession s, bool inPlace)
    {
        if (!s.Death.IsDead) return "Bạn chưa bị trọng thương.";
        if (inPlace)
        {
            if (!DeathRules.TryConsumeReviveItem(s.Inventory, s.Death, out var err)) return err;
            ReviveSession(s, inPlace: true);
            return "Đã hồi sinh tại chỗ.";
        }
        ReviveSession(s, inPlace: false);
        return "Đã về thành.";
    }

    /// <summary>Đại Bi Chú (zc0/zcw): người chơi trọng thương đầu tiên trong bán kính quanh điểm đích nhận lời mời hồi sinh.</summary>
    private bool OfferReviveNear(CombatEntity caster, double x, double z, double radius, int pct, double shield)
    {
        var casterSession = SessionOfEntity(caster.Id);
        var target = Sessions.Values.FirstOrDefault(p => p.Death.IsDead && p.Death.ReviveOfferPct == 0 && p.Entity.Id != caster.Id
            && (casterSession == null || ZoneSpace.Same(p.ZoneId, casterSession.ZoneId)) && p.Entity.Team == caster.Team
            && double.Hypot(p.Entity.X - x, p.Entity.Z - z) <= radius);
        if (target == null) return false;
        if (pct <= 0) return true;
        if (!DeathRules.OfferRevive(target.Death, pct, shield)) return false;
        SendDeathState(target);
        SendSystemMsgToPeer(target.PeerId, $"{caster.Name} thi triển Đại Bi Chú: chấp nhận để hồi sinh với {pct}% sinh lực và nội lực.");
        return true;
    }

    /// <summary>Chấp nhận lời mời Đại Bi Chú: hồi sinh tại chỗ.</summary>
    private string ActionAcceptDaiBi(PlayerSession s)
    {
        var st = s.Entity.GetEffectiveStats();
        if (!DeathRules.AcceptReviveOffer(s.Entity, s.Death, st.MaxHp, st.MaxMp)) return "Không có lời mời Đại Bi Chú.";
        BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name}: Đại Bi Chú phục sinh!");
        SendDeathState(s);
        if (s.PeerId != 1) PushPlayerState(s.PeerId);
        OnPlayerStateChanged?.Invoke();
        return "Đại Bi Chú phục sinh!";
    }

    private void SendDeathState(PlayerSession s)
    {
        if (s.PeerId == 1) OnDeathStateChanged?.Invoke(s.Death.IsDead, s.Death.Countdown, s.Death.KillerName, s.Death.ReviveOfferPct);
        else RpcId(s.PeerId, MethodName.RpcDeathState, s.Death.IsDead, (float)s.Death.Countdown, s.Death.KillerName, s.Death.ReviveOfferPct);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcDeathState(bool dead, float countdown, string killer, int reviveOfferPct) => OnDeathStateChanged?.Invoke(dead, countdown, killer, reviveOfferPct);

    /// <summary>Phụ bản thất bại (hết giờ hoặc cả đội trọng thương): dọn quái, hồi sinh mọi người ở thành và báo bảng kết quả thất bại.</summary>
    private void FailDungeon(string reason)
    {
        if (ActiveDungeon == null) return;
        string failName = ActiveDungeon.Def.Name;
        string failZone = ActiveDungeonZoneId;
        int used = (int)ActiveDungeon.ElapsedSeconds;
        ClearDungeonRun();
        BroadcastChatAll("[Phụ Bản]", $"{failName}: {reason}. Tổ đội thất bại và trở về Biện Kinh.");
        BroadcastDungeonResult(failName, false, Math.Max(0, used), ActiveDungeon.CurrentStageIndex, 0, 0, reason);
        foreach (var ps in Sessions.Values.Where(p => p.ZoneId == failZone).ToList())
        {
            if (ps.Death.IsDead)
            {
                var st = ps.Entity.GetEffectiveStats();
                DeathRules.Revive(ps.Entity, ps.Death, st.MaxHp, st.MaxMp);
                SendDeathState(ps);
            }
            MoveSessionTo(ps, "bien_kinh", TownSpawn.x, TownSpawn.z, UiTextFormatter.Zone("bien_kinh"));
        }
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }

    // ---- Công cụ test (chỉ khi bật Test Nhanh) ----
    private bool TryHandleDeathTestCommand(long peerId, PlayerSession s, string cmd)
    {
        switch (cmd)
        {
            case "/god":
                if (!RequireTestMode(peerId, s)) return true;
                bool godOn = !s.Entity.Invulnerable;
                s.Entity.Invulnerable = godOn;
                s.Entity.OneHitKill = godOn;
                TestSay(peerId, godOn ? "Chế độ Thần (/god): BẬT (bất tử + 1 hit hạ quái)." : "Chế độ Thần (/god): TẮT.");
                return true;
            case "/die":
                if (!RequireTestMode(peerId, s)) return true;
                if (s.Death.IsDead) { TestSay(peerId, "Bạn đã trọng thương rồi."); return true; }
                s.Entity.Invulnerable = false;
                s.Entity.LastAttackerName = "Chính bạn (lệnh test)";
                s.Entity.CurrentHp = 0;
                return true;
        }
        return false;
    }

    private bool RequireTestMode(long peerId, PlayerSession s)
    {
        if (s.IsDebugTestMode) return true;
        TestSay(peerId, "Cần bật Test Nhanh trước.");
        return false;
    }
}
