using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

// Linh Điêu của Thúy Yên Linh Nữ: độ đói khát (mquh), vật phẩm Mật Quả / quả ngũ hành (tjnaw / eNh9r),
// con Linh Điêu bay theo bên trái chủ (chỉ để hiển thị, không thể bị chọn như Aloc).
public partial class CoopNetworkManager
{
    private readonly Dictionary<long, CombatEntity> _linhDieuFollowers = new();
    private const double LinhDieuSpeed = 522.0 / 64;

    private bool HasLinhDieu(PlayerSession s) => LinhDieuRules.HasLinhDieu(s.Entity, Content.Skills);

    private void TickLinhDieu(PlayerSession s, double delta)
    {
        if (!HasLinhDieu(s)) { s.LinhDieuClock = 0; _linhDieuFollowers.Remove(s.PeerId); return; }
        var st = s.Progression.LinhDieu;
        s.LinhDieuClock += delta;
        while (s.LinhDieuClock >= 1.0)
        {
            s.LinhDieuClock -= 1.0;
            if (LinhDieuRules.Second(st)) PushPlayerState(s.PeerId);
        }
        TickLinhDieuFollower(s, st, delta);
    }

    private void TickLinhDieuFollower(PlayerSession s, LinhDieuState st, double delta)
    {
        var owner = s.Entity;
        if (!_linhDieuFollowers.TryGetValue(s.PeerId, out var f))
        {
            f = new CombatEntity { Id = $"linhdieu_{s.PeerId}", X = owner.X, Z = owner.Z, Team = owner.Team, OwnerId = owner.Id };
            _linhDieuFollowers[s.PeerId] = f;
        }
        f.UnitTypeId = LinhDieuRules.UnitId(st);
        f.Name = LinhDieuRules.Title(st);
        f.Level = st.Level;
        double fr = owner.FacingDeg * Math.PI / 180.0;
        // mquh: điểm (x + 50·cos(f+90°), y + 50·sin(f+90°)) của WC3, tức bên trái chủ.
        double tx = owner.X - Math.Sin(fr) * LinhDieuRules.FollowSide, tz = owner.Z - Math.Cos(fr) * LinhDieuRules.FollowSide;
        double dx = tx - f.X, dz = tz - f.Z, d = Math.Sqrt(dx * dx + dz * dz);
        if (double.Hypot(owner.X - f.X, owner.Z - f.Z) > LinhDieuRules.TeleportRange) { f.X = owner.X; f.Z = owner.Z; f.AnimState = "Stand"; return; }
        double step = LinhDieuSpeed * delta;
        if (d <= 0.05) { f.AnimState = "Stand"; f.FacingDeg = owner.FacingDeg; return; }
        double k = Math.Min(1.0, step / d);
        f.X += dx * k; f.Z += dz * k;
        f.FacingDeg = Math.Atan2(-dz, dx) * 180.0 / Math.PI;
        f.AnimState = "Walk";
    }

    private void AppendLinhDieuSnapshot(List<string> parts, string zoneId)
    {
        foreach (var (peer, f) in _linhDieuFollowers)
        {
            if (!Sessions.TryGetValue(peer, out var s) || !ZoneSpace.Same(s.ZoneId, zoneId) || !s.Entity.IsAlive) continue;
            parts.Add(FormattableString.Invariant($"C|{f.Id}|{f.Name}|{f.Level}|{f.X:F2}|{f.Z:F2}|1|1|{f.FacingDeg:F0}|{f.AnimState}|0|{f.UnitTypeId}"));
        }
    }

    /// <summary>Dùng Mật Quả (384–388) hoặc quả ngũ hành (389–393). Nhánh khác: không dùng được, không mất vật phẩm.</summary>
    private string? TryUseLinhDieuItem(PlayerSession s, ItemDefinition def)
    {
        if (JassIndexOfItem(def.Id) is not { } j || !LinhDieuRules.CanFeed(j)) return null;
        if (!HasLinhDieu(s)) return "Chỉ Thúy Yên Linh Nữ mới dùng được vật phẩm này.";
        var st = s.Progression.LinhDieu;
        string? msg = LinhDieuRules.Feed(st, j, out _);
        s.Inventory.RemoveItem(def.Id, 1);
        PushPlayerState(s.PeerId);
        return msg ?? $"{LinhDieuRules.Title(st)}: độ đói khát {st.Hunger}/100.";
    }
}
