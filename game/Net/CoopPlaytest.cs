using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Gắn bộ ghi buổi chơi (<see cref="PlaytestRecorder"/>) vào mô phỏng của host: chiêu, đòn, hạ boss,
/// tử vong, tiến độ nhiệm vụ và thời gian mô phỏng. Chỉ đọc trạng thái, không đổi luật chơi.
/// </summary>
public partial class CoopNetworkManager
{
    private sealed class PlaytestPlayerMark
    {
        public int Level, ChuyenSinh;
        public string Zone = "";
        public Dictionary<int, int> Story = new();
    }

    private readonly Dictionary<string, PlaytestPlayerMark> _playtestMarks = new();
    private double _playtestCheckAccum, _playtestStateAccum;
    private long _playtestTickStart;

    /// <summary>Nhãn loại người thi triển: "môn phái/nhánh" cho người chơi, "mob:mã quái" cho quái.</summary>
    private string PlaytestLabel(string entityId)
    {
        foreach (var s in Sessions.Values)
            if (s.Entity.Id == entityId) return s.Entity.SectId + "/" + s.Entity.Branch;
        return Mobs.TryGetValue(entityId, out var m) ? "mob:" + m.entity.UnitTypeId : "other";
    }

    private void AttachPlaytest(CombatWorld combat)
    {
        combat.OnCast += r => PlaytestRecorder.Active?.Cast(r.CastId, PlaytestLabel(r.CasterId), r.SkillId);
        combat.OnStrike += strike =>
        {
            if (PlaytestRecorder.Active is not { } rec) return;
            int hits = 0, dodged = 0, crits = 0, kills = 0;
            double damage = 0, maxHit = 0;
            foreach (var h in strike.Hits)
            {
                if (h.IsDodged) { dodged++; continue; }
                hits++;
                if (h.IsCrit) crits++;
                if (h.Killed) kills++;
                damage += h.Damage;
                if (h.Damage > maxHit) maxHit = h.Damage;
            }
            rec.Strike(strike.CastId, PlaytestLabel(strike.CasterId), strike.SkillId, hits, dodged, crits, kills, damage, maxHit);
        };
        combat.Sink.OnKilled += (credited, victim, skillId) =>
        {
            if (PlaytestRecorder.Active is not { } rec) return;
            if (victim.IsPlayer)
                rec.Event("death", ("player", victim.Name), ("who", PlaytestLabel(victim.Id)), ("level", victim.Level),
                    ("killer", credited?.Name), ("killerUnit", credited?.UnitTypeId), ("skill", skillId),
                    ("x", Math.Round(victim.X)), ("z", Math.Round(victim.Z)));
            else if (victim.IsBoss || victim.IsElite)
                rec.Event("kill", ("mob", victim.Name), ("unit", victim.UnitTypeId), ("boss", victim.IsBoss), ("elite", victim.IsElite),
                    ("killer", credited?.Name), ("skill", skillId));
        };
    }

    private void PlaytestTickBegin()
    {
        if (PlaytestRecorder.Active != null) _playtestTickStart = Stopwatch.GetTimestamp();
    }

    private void PlaytestTickEnd(double delta)
    {
        if (PlaytestRecorder.Active is not { } rec) return;
        rec.HostTick(Stopwatch.GetElapsedTime(_playtestTickStart).TotalMilliseconds);

        _playtestCheckAccum += delta;
        if (_playtestCheckAccum < 1) return;
        _playtestStateAccum += _playtestCheckAccum;
        _playtestCheckAccum = 0;
        bool fullState = _playtestStateAccum >= 60;
        if (fullState) _playtestStateAccum = 0;

        foreach (var s in Sessions.Values)
        {
            if (!_playtestMarks.TryGetValue(s.PlayerId, out var mark))
            {
                _playtestMarks[s.PlayerId] = mark = new PlaytestPlayerMark
                {
                    Level = s.Entity.Level, ChuyenSinh = s.Progression.ChuyenSinh, Zone = s.ZoneId,
                    Story = new Dictionary<int, int>(s.Progression.Story.Step),
                };
                rec.Event("player", ("player", s.Entity.Name), ("who", PlaytestLabel(s.Entity.Id)), ("level", mark.Level),
                    ("cs", mark.ChuyenSinh), ("zone", mark.Zone), ("story", StoryText(mark.Story)), ("debug", s.IsDebugTestMode));
                continue;
            }
            if (s.Entity.Level != mark.Level || s.Progression.ChuyenSinh != mark.ChuyenSinh)
            {
                rec.Event("level", ("player", s.Entity.Name), ("from", mark.Level), ("to", s.Entity.Level),
                    ("cs", s.Progression.ChuyenSinh));
                mark.Level = s.Entity.Level;
                mark.ChuyenSinh = s.Progression.ChuyenSinh;
            }
            if (s.ZoneId != mark.Zone)
            {
                rec.Event("zone", ("player", s.Entity.Name), ("from", mark.Zone), ("to", s.ZoneId));
                mark.Zone = s.ZoneId;
            }
            foreach (var (chain, step) in s.Progression.Story.Step)
            {
                if (mark.Story.GetValueOrDefault(chain) == step) continue;
                rec.Event("quest_step", ("player", s.Entity.Name), ("chain", chain), ("from", mark.Story.GetValueOrDefault(chain)), ("to", step));
                mark.Story[chain] = step;
            }
            if (fullState)
                rec.Event("state", ("player", s.Entity.Name), ("who", PlaytestLabel(s.Entity.Id)), ("level", s.Entity.Level),
                    ("cs", s.Progression.ChuyenSinh), ("zone", s.ZoneId), ("x", Math.Round(s.Entity.X)), ("z", Math.Round(s.Entity.Z)),
                    ("hpPct", Math.Round(100 * s.Entity.CurrentHp / Math.Max(1, s.Entity.GetEffectiveStats().MaxHp))));
        }
        if (fullState)
            rec.Event("world", ("players", Sessions.Count), ("mobs", Mobs.Count), ("activeMobs", _activeMobs.Count));
    }

    private static string StoryText(Dictionary<int, int> steps) =>
        string.Join(",", steps.OrderBy(kv => kv.Key).Select(kv => kv.Key + ":" + kv.Value));

    /// <summary>Độ trễ khứ hồi (ms) và tỉ lệ mất gói tới host, hoặc null khi đang là host hay chơi đơn.</summary>
    public (double pingMs, double lossPct)? PlaytestLinkToHost()
    {
        if (IsHost || Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer enet) return null;
        var host = enet.GetPeer(1);
        if (host == null) return null;
        double loss = host.GetStatistic(ENetPacketPeer.PeerStatistic.PacketLoss) / (double)ENetPacketPeer.PacketLossScale * 100.0;
        return (host.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime), Math.Round(loss, 2));
    }

    /// <summary>Độ trễ khứ hồi (ms) tới từng khách khi đang là host của phòng co-op.</summary>
    public IEnumerable<(long peer, double pingMs, double lossPct)> PlaytestLinksToClients()
    {
        if (!IsHost || Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer enet) yield break;
        foreach (int id in Multiplayer.GetPeers())
        {
            var p = enet.GetPeer(id);
            if (p == null) continue;
            double loss = p.GetStatistic(ENetPacketPeer.PeerStatistic.PacketLoss) / (double)ENetPacketPeer.PacketLossScale * 100.0;
            yield return (id, p.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime), Math.Round(loss, 2));
        }
    }
}
