using System;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Bộ Phi Yên: Sinh Thần Cang triệu hồi ở Dã Trư Lâm (z_T / z_h / wKvfu), thưởng khi hạ.</summary>
public partial class CoopNetworkManager
{
    private string? _bpyMobId;
    private long _bpySummoner;
    private int _bpyTier;
    private double _bpyAge;

    private string? TryUseBoPhiYenItem(PlayerSession s, ItemDefinition def)
    {
        if (JassIndexOfItem(def.Id) != BoPhiYenRules.SummonItem) return null;
        if (!BoPhiYenRules.InSummonArea(s.Entity.X * 64.0, -s.Entity.Z * 64.0))
            return "Vật phẩm chỉ có thể sử dụng khi đứng ở Dã Trư Lâm!";
        if (_bpyMobId != null && Mobs.ContainsKey(_bpyMobId)) return "Mỗi thời điểm chỉ có thể triệu hồi 1 Boss!";
        int cs = s.Entity.ChuyenSinh;
        var sp = new VLKT.World.SpawnEntry
        {
            UnitId = BoPhiYenRules.UnitId, Name = "Bộ Phi Yên", FacingDeg = 270,
            X = (float)BoPhiYenRules.SpawnX, Y = (float)BoPhiYenRules.SpawnY
        };
        var boss = BuildMobEntity($"bpy_{_wbSeq++}", sp, isPreplacedBoss: true);
        MobCatalog.TryGetValue(BoPhiYenRules.UnitId, out var cat);
        int baseCs = cat?.ChuyenSinh ?? 0;
        var (hp, armor, dmg) = CaoThuMonPhaiEvent.TierDelta(baseCs, cs);
        var st = boss.BaseStats.WithJassMobStats(cat?.RawLevel ?? boss.Level, Math.Max(cs, baseCs), true, scaled: true, baseChuyenSinh: baseCs, bossBase: cat?.JassCombatStats);
        st.MaxHp += hp;
        st.NgoaiPhong += armor;
        st.NoiPhong += armor;
        if (boss.IsInternalAttack) st.NoiKich += dmg; else st.NgoaiCong += dmg;
        boss.ChuyenSinh = Math.Max(cs, baseCs);
        boss.CurrentHp = boss.GetEffectiveStats().MaxHp;
        boss.RespawnSeconds = double.MaxValue;
        boss.DropTableId = "";
        boss.Invulnerable = true;
        boss.Paused = true;
        Mobs[boss.Id] = (boss, BuildMobAi(BoPhiYenRules.UnitId), "world", 0.0);
        s.Inventory.RemoveItem(def.Id, 1);
        _bpyMobId = boss.Id;
        _bpySummoner = s.PeerId;
        _bpyTier = cs;
        _bpyAge = 0;
        BroadcastChatAll("[Hệ thống]", $"Bộ Phi Yên xuất hiện ở Dã Trư Lâm do {s.Entity.Name} triệu hồi!!!");
        return "";
    }

    private void TickBoPhiYen(double delta)
    {
        if (_bpyMobId == null) return;
        if (!Mobs.TryGetValue(_bpyMobId, out var m)) { _bpyMobId = null; return; }
        double before = _bpyAge;
        _bpyAge += delta;
        if (before < BoPhiYenRules.FrozenSeconds && _bpyAge >= BoPhiYenRules.FrozenSeconds) m.entity.Invulnerable = m.entity.Paused = false;
        if (_bpyAge >= BoPhiYenRules.LifetimeSeconds && m.entity.IsAlive)
        {
            Mobs.Remove(_bpyMobId);
            _bpyMobId = null;
            BroadcastChatAll("[Hệ thống]", "Bộ Phi Yên đã biến mất!");
        }
    }

    /// <summary>Thưởng khi hạ: lời rao, zC9 cả đội, rơi đồ tại chỗ; Thiên Thạch và hiệp nghĩa cho người triệu hồi.</summary>
    private bool OnBoPhiYenKilled(PlayerSession killer, CombatEntity mob)
    {
        if (mob.Id != _bpyMobId) return false;
        _bpyMobId = null;
        var summoner = Sessions.TryGetValue(_bpySummoner, out var sm) ? sm : null;
        string who = summoner?.Entity.Name ?? killer.Entity.Name;
        BroadcastChatAll("[Hệ thống]", $"Đội ngũ của {who} tại Dã Trư Lâm đánh bại Bộ Phi Yên chuyển sinh {_bpyTier} nhận được phần thưởng cao quý!");
        var rw = BoPhiYenRules.Reward(_bpyTier, _rng);
        ApplyWorldBossReward(summoner ?? killer, mob, rw, () => BoPhiYenRules.Reward(_bpyTier, _rng));
        if (summoner != null)
        {
            var (tt, hn) = BoPhiYenRules.SummonerReward(_bpyTier);
            var env = BuildRepeatableEnv(summoner);
            if (tt > 0) EventItemRules.GiveStone(env, 2, tt);
            summoner.Progression.AddPoint("hiep_nghia", hn);
            SendSystemMsgToPeer(summoner.PeerId, $"Nhận được {tt} Thiên Thạch, {hn} hiệp nghĩa!");
        }
        return true;
    }
}
