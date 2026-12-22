using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>NPC do host tạo/xoá theo hoạt động (Cao Thủ Môn Phái...). Toạ độ Godot.</summary>
public readonly record struct EventNpc(string Id, string RawUnitId, string Name, float X, float Z);

/// <summary>Cao Thủ Môn Phái theo JASS (xem <see cref="CaoThuMonPhaiEvent"/>), cùng NPC sự kiện đồng bộ tới client.</summary>
public partial class CoopNetworkManager
{
    private CaoThuMonPhaiEvent? _caoThu;
    private string? _caoThuBossMobId;
    private readonly Dictionary<string, EventNpc> _eventNpcs = new();

    public CaoThuMonPhaiEvent? CaoThuEvent => _caoThu;
    public event Action<IReadOnlyList<EventNpc>>? OnEventNpcsChanged;

    private void TickCaoThu(double delta)
    {
        if (Content?.WorldBosses?.CaoThu is not { Entries.Count: > 0 } data) return;
        _caoThu ??= new CaoThuMonPhaiEvent(data, _rng);

        if (_caoThuBossMobId != null && Mobs.TryGetValue(_caoThuBossMobId, out var dead) && !dead.entity.IsAlive
            && dead.entity.DeathCorpseTimer <= 0)
        {
            Mobs.Remove(_caoThuBossMobId);
            _caoThuBossMobId = null;
        }

        foreach (var ev in _caoThu.Advance(delta))
        {
            switch (ev.Kind)
            {
                case CaoThuEventKind.NpcSpawned:
                    SetEventNpc(new EventNpc("caothu_npc", ev.Entry.NpcUnitId, ev.Entry.Name,
                        (float)(ev.Entry.Spawn.X / 64.0), (float)(-ev.Entry.Spawn.Y / 64.0)));
                    BroadcastChatAll("[Hệ thống]", ev.Entry.Announce);
                    break;
                case CaoThuEventKind.NpcExpired:
                    RemoveEventNpc("caothu_npc");
                    break;
                case CaoThuEventKind.BossUnfrozen:
                    if (_caoThuBossMobId != null && Mobs.TryGetValue(_caoThuBossMobId, out var b)) b.entity.Invulnerable = false;
                    break;
                case CaoThuEventKind.BossExpired:
                    if (_caoThuBossMobId != null && Mobs.TryGetValue(_caoThuBossMobId, out var m) && m.entity.IsAlive)
                    {
                        Mobs.Remove(_caoThuBossMobId);
                        _caoThuBossMobId = null;
                        BroadcastChatAll("[Hệ thống]", "Cao Thủ Môn Phái đã biến mất!");
                    }
                    break;
            }
        }
    }

    /// <summary>Option 70 (zXz) và 71 (zX2) của NPC cao thủ.</summary>
    internal string ActionCaoThu(PlayerSession s, string npcUnitId, string op)
    {
        if (_caoThu == null) return "Hiện chưa có Cao Thủ Môn Phái.";
        if (op == "reduce")
        {
            string msg = _caoThu.CycleReduce();
            BroadcastChatAll("[Hệ thống]", msg);
            return msg;
        }
        if (!_eventNpcs.TryGetValue("caothu_npc", out var npc)) return "Cao Thủ Môn Phái không còn ở đây.";
        if (double.Hypot(npc.X - s.Entity.X, npc.Z - s.Entity.Z) > 8) return "Hãy đến gần Cao Thủ Môn Phái.";
        if (s.Entity.ChuyenSinh < 1) return "Cần chuyển sinh 1 trở lên để khiêu chiến Cao Thủ Môn Phái.";
        var res = _caoThu.Challenge(npcUnitId, s.Entity.ChuyenSinh);
        if (res is not var (entry, cs)) return "Cao Thủ Môn Phái không còn ở đây.";

        RemoveEventNpc("caothu_npc");
        var sp = new VLKT.World.SpawnEntry
        {
            UnitId = entry.BossUnitId, Name = entry.Name, FacingDeg = 270,
            X = (float)(npc.X * 64.0), Y = (float)(-npc.Z * 64.0)
        };
        var boss = BuildMobEntity($"caothu_{entry.BossUnitId}_{_wbSeq++}", sp, isPreplacedBoss: true);
        MobCatalog.TryGetValue(entry.BossUnitId, out var cat);
        int baseCs = cat?.ChuyenSinh ?? 0;
        var (hp, armor, dmg) = CaoThuMonPhaiEvent.TierDelta(baseCs, cs);
        boss.BaseStats.PhaDichPct = 0;
        boss.BaseStats.VoCuPct = cat?.VoCuPct ?? 0;
        var st = boss.BaseStats.WithJassMobStats(cat?.RawLevel ?? boss.Level, Math.Max(cs, baseCs), true, scaled: true, baseChuyenSinh: baseCs);
        st.MaxHp += hp;
        st.NgoaiPhong += armor;
        st.NoiPhong += armor;
        if (boss.IsInternalAttack) st.NoiKich += dmg; else st.NgoaiCong += dmg;
        boss.ChuyenSinh = cs;
        boss.CurrentHp = boss.GetEffectiveStats().MaxHp;
        boss.RespawnSeconds = double.MaxValue;
        boss.DropTableId = ""; // zXH tự rơi đồ
        boss.Invulnerable = true;
        boss.ActionLockTimer = CaoThuMonPhaiEvent.FrozenSeconds;
        Mobs[boss.Id] = (boss, BuildMobAi(entry.BossUnitId), "world", 0.0);
        _caoThuBossMobId = boss.Id;
        BroadcastChatAll("[Hệ thống]", $"{s.Entity.Name} đã khiêu chiến cao thủ môn phái {boss.Name} chuyển sinh {cs}");
        return $"Khiêu chiến {boss.Name} (chuyển sinh {cs}).";
    }

    /// <summary>zXH: gọi từ HandleMobKilled.</summary>
    private void OnCaoThuKilled(PlayerSession killer, CombatEntity mob)
    {
        if (_caoThu == null || mob.Id != _caoThuBossMobId || _caoThu.Boss is not { } entry) return;
        int cs = _caoThu.BossChuyenSinh;
        _caoThu.NotifyBossKilled();
        BroadcastChatAll("[Hệ thống]", $"{killer.Entity.Name} đánh bại cao thủ môn phái {mob.Name}, tất cả người chơi nhận được phần thưởng!");
        HkhRecord(killer, 32);   // zXH: Vbd(lk,4,32)

        foreach (var p in Sessions.Values)
        {
            var r = CaoThuMonPhaiEvent.RewardFor(p.Entity.ChuyenSinh, cs, _rng, p.Progression.HiepNghia >= 180 * RepeatableQuestConst.Fh,
                p.Progression.KyTran.LenhKy ? KyTranCacRules.LenhKyBonus : 0);
            if (r is not { } rw) continue;
            var env = BuildRepeatableEnv(p);
            env.GiveDanhVong(rw.DanhVong);
            EventItemRules.GiveSuMon(p.Progression, rw.SuMon);
            env.GiveExp(rw.Exp);
            SendSystemMsgToPeer(p.PeerId, $"Đánh bại Cao Thủ Môn Phái nhận được {rw.DanhVong} danh vọng, {rw.SuMon} điểm sư môn, {rw.Exp:N0} kinh nghiệm.");
            if (rw.HiepNghiaRoll)
                p.Progression.HiepNghia = (int)Math.Min(180L * RepeatableQuestConst.Fh, (long)p.Progression.HiepNghia + 100);
            env.GiveHoatBat(rw.HoatBat);
        }

        int b2 = KinhMachCatalog.ResolveWc3SectIndex(killer.Entity.SectId, killer.Entity.Branch);
        int k = 0;
        foreach (int jass in CaoThuMonPhaiEvent.Drops(entry.Index, cs, b2, _rng))
        {
            string? id = ResolveJassItem(jass);
            if (id == null) { GD.Print($"[CAOTHU] thiếu vật phẩm JASS {jass}"); continue; }
            var def = Content.Items.GetValueOrDefault(id);
            var loot = new GroundLoot
            {
                ZoneId = killer.ZoneId, ItemId = id, Quantity = 1, DisplayName = def?.Name ?? id,
                Rarity = def?.Rarity ?? ItemRarity.Green,
                X = mob.X + Math.Cos(k * 2.1) * 1.5, Z = mob.Z + Math.Sin(k * 2.1) * 1.5
            };
            GroundLoots[loot.LootId] = loot;
            k++;
        }
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }

    // ---------------- NPC sự kiện ----------------

    private void SetEventNpc(EventNpc npc)
    {
        _eventNpcs[npc.Id] = npc;
        BroadcastEventNpcs();
    }

    private void RemoveEventNpc(string id)
    {
        if (_eventNpcs.Remove(id)) BroadcastEventNpcs();
    }

    private static string EncodeEventNpcs(IEnumerable<EventNpc> npcs) =>
        string.Join(";", npcs.Select(n => string.Join("|", n.Id, n.RawUnitId, n.Name.Replace("|", " ").Replace(";", " "),
            n.X.ToString(System.Globalization.CultureInfo.InvariantCulture), n.Z.ToString(System.Globalization.CultureInfo.InvariantCulture))));

    internal static List<EventNpc> DecodeEventNpcs(string s)
    {
        var list = new List<EventNpc>();
        foreach (var row in s.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = row.Split('|');
            if (f.Length != 5) continue;
            list.Add(new EventNpc(f[0], f[1], f[2], float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture)));
        }
        return list;
    }

    private void BroadcastEventNpcs()
    {
        string payload = EncodeEventNpcs(_eventNpcs.Values);
        OnEventNpcsChanged?.Invoke(_eventNpcs.Values.ToList());
        if (Multiplayer.MultiplayerPeer != null && Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.RpcEventNpcs, payload);
    }

    /// <summary>Gửi lại danh sách NPC sự kiện cho người vừa vào.</summary>
    private void SendEventNpcsTo(long peerId)
    {
        if (peerId == 1 || _eventNpcs.Count == 0) return;
        RpcId(peerId, MethodName.RpcEventNpcs, EncodeEventNpcs(_eventNpcs.Values));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcEventNpcs(string payload) => OnEventNpcsChanged?.Invoke(DecodeEventNpcs(payload));
}
