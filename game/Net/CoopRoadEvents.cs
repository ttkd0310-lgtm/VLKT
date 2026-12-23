using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Sự kiện dọc đường của nội dung "Mở rộng": tiêu xa, sơn tặc, môn phái giao tranh, kỳ ngộ (số liệu ở RoadEventRules).</summary>
public partial class CoopNetworkManager
{
    private const string RoadEventPrefix = "sk_";
    private const string CartModel = DiscoveryItemPrefix + "war3mapImported/new212_xetieu (2).glb";
    private const string MerchantModel = DiscoveryItemPrefix + "war3mapImported/NPC_51.glb";
    private const double NoticeMeters = 110, DoneLingerSeconds = 12;

    private sealed class RoadEvent
    {
        public required int Id;
        public required RoadEventKind Kind;
        public double X, Z, DirX, DirZ, Age, Ignored, Over;
        public required int Level;
        public readonly List<string> Foes = new();
        /// <summary>Người và xe cần bảo vệ, quái của sự kiện cũng nhắm vào họ.</summary>
        public readonly List<CombatEntity> Friends = new();
        public string? TalkId;
        public bool Started, Done;
        // Tiêu xa
        public Queue<(double x, double z)> Path = new();
        public double PathMeters, Travelled, Alone;
        public string Destination = "";
        public int Ambushes;
        // Giao tranh: hai phe theo mã quái
        public string[] SideNames = Array.Empty<string>();
        public List<string>[] Sides = Array.Empty<List<string>>();
        public int Helped = -1;
        public double Blow;
        public StrangerMeeting? Meeting;
        public string Tag => RoadEventPrefix + Id + "_";
    }

    private readonly List<RoadEvent> _roadEvents = new();
    private List<StrangerMeeting>? _strangers;
    private int _roadEventSeq;
    private double _roadEventAccum;

    private IEnumerable<PlayerSession> Travellers() => Sessions.Values.Where(s => s.ZoneId != ActiveDungeonZoneId && !s.Death.IsDead && s.Ferry == null && s.Flight == null);
    private IEnumerable<PlayerSession> TravellersNear(double x, double z, double meters)
        => Travellers().Where(s => double.Hypot(s.Entity.X - x, s.Entity.Z - z) <= meters);

    private void TellNear(RoadEvent ev, string text, double meters = NoticeMeters)
    {
        foreach (var s in TravellersNear(ev.X, ev.Z, meters)) SendSystemMsgToPeer(s.PeerId, text);
    }

    private void TickRoadEvents(double delta)
    {
        if (WorldLayout.Active is not { } layout) return;
        for (int i = _roadEvents.Count - 1; i >= 0; i--)
        {
            var ev = _roadEvents[i];
            TickRoadEvent(ev, delta);
            if (ev.Over > 0 && (ev.Over -= delta) <= 0) { ClearRoadEvent(ev); _roadEvents.RemoveAt(i); }
        }
        foreach (var s in Sessions.Values) s.RoadEventWait -= delta;
        if ((_roadEventAccum += delta) < 1) return;
        _roadEventAccum = 0;
        foreach (var s in Travellers().ToList())
        {
            double dx = s.Entity.X - s.LastRoadX, dz = s.Entity.Z - s.LastRoadZ, moved = double.Hypot(dx, dz);
            if (moved is > .5 and < 30) (s.RoadHeadX, s.RoadHeadZ) = (dx / moved, dz / moved);
            (s.LastRoadX, s.LastRoadZ) = (s.Entity.X, s.Entity.Z);
            if (s.RoadEventWait > 0 || _roadEvents.Count >= RoadEventRules.MaxActive) continue;
            if (RoadEventRules.Spot(layout, s.Entity.X, s.Entity.Z, s.RoadHeadX, s.RoadHeadZ) is not { } at) continue;
            if (_roadEvents.Any(e => double.Hypot(e.X - at.X, e.Z - at.Z) < RoadEventRules.AreaMeters)) continue;
            var kind = RoadEventRules.Next(_rng, s.LastRoadEvent);
            if (StartRoadEvent(kind, s, at) is null) { s.RoadEventWait = 5; s.LastRoadEvent = kind; continue; }
            foreach (var near in TravellersNear(at.X, at.Z, RoadEventRules.AreaMeters)) near.LastRoadEvent = kind;
        }
    }

    private RoadEvent? StartRoadEvent(RoadEventKind kind, PlayerSession s, (double X, double Z, double DirX, double DirZ) at)
    {
        var ev = new RoadEvent { Id = ++_roadEventSeq, Kind = kind, X = at.X, Z = at.Z, DirX = at.DirX, DirZ = at.DirZ, Level = s.Entity.Level };
        // Lề đường: lệch khỏi tim đường để không chắn lối
        var (sideX, sideZ) = ResolveWalkablePos(at.X - at.DirZ * 4, at.Z + at.DirX * 4);
        switch (kind)
        {
            case RoadEventKind.Escort:
                if (!PlanCaravan(ev, s)) return null;
                AddFriend(ev, "Tiêu Xa", CartModel, sideX, sideZ, 1);
                AddTalk(ev, "Tiêu Đầu", DiscoveryItemPrefix + "war3mapImported/NPC_30.glb", at.X, at.Z);
                TellNear(ev, $"Phía trước có đoàn xe tiêu đi {ev.Destination} đang tìm người hộ tống.");
                break;
            case RoadEventKind.Robbery:
                AddFriend(ev, "Xe Hàng", CartModel, sideX, sideZ, 1);
                AddFriend(ev, "Thương Nhân", MerchantModel, at.X, at.Z, 1);
                AddFoes(ev, RoadEventRules.RobberyBandits, at.X, at.Z, 5);
                TellNear(ev, "Phía trước có tiếng kêu cứu: sơn tặc đang chặn đường cướp xe hàng!");
                break;
            case RoadEventKind.SectFight:
                PlanSectFight(ev, at);
                TellNear(ev, $"Phía trước đệ tử {ev.SideNames[0]} và {ev.SideNames[1]} đang giao đấu. Đánh bên nào tức là giúp bên kia, hoặc cứ đi tiếp.");
                break;
            default:
                _strangers ??= RoadEventRules.LoadStrangers(ProjectSettings.GlobalizePath("res://Content"));
                ev.Meeting = _strangers[_rng.Next(_strangers.Count)];
                AddTalk(ev, ev.Meeting.Name, DiscoveryItemPrefix + ev.Meeting.Model, sideX, sideZ);
                TellNear(ev, "Ven đường phía trước có người đang vẫy tay gọi.");
                break;
        }
        _roadEvents.Add(ev);
        GD.Print($"[ROAD] {kind} #{ev.Id} tại ({ev.X:0}, {ev.Z:0}) cách người chơi {double.Hypot(ev.X - s.Entity.X, ev.Z - s.Entity.Z):0} m");
        return ev;
    }

    private void AddTalk(RoadEvent ev, string name, string model, double x, double z)
    {
        ev.TalkId = ev.Tag + "talk";
        GroundLoots[ev.TalkId] = new GroundLoot
        {
            LootId = ev.TalkId, RoadEventId = ev.Id, ZoneId = "world", DisplayName = name, ItemId = model, Rarity = ItemRarity.Purple,
            X = x, Z = z, DespawnTimer = double.PositiveInfinity
        };
    }

    private void AddFriend(RoadEvent ev, string name, string model, double x, double z, double share)
    {
        double hits = MobCatalog.GetValueOrDefault(RoadEventRules.BanditFor(ev.Level))?.Attack ?? 100;
        var e = new CombatEntity
        {
            Id = $"{ev.Tag}ban{ev.Friends.Count}", Name = name, UnitTypeId = model, Team = 0, Level = ev.Level, X = x, Z = z, HomeX = x, HomeZ = z,
            FacingDeg = Math.Atan2(-ev.DirZ, ev.DirX) * 180 / Math.PI,
            BaseStats = new CombatStats { MaxHp = Math.Max(1000, hits * RoadEventRules.CartHits * share), TocChay = 0 }
        };
        e.CurrentHp = e.GetEffectiveStats().MaxHp;
        ev.Friends.Add(e);
    }

    private List<string> AddFoes(RoadEvent ev, int count, double x, double z, double radius)
    {
        var ids = new List<string>();
        string unit = RoadEventRules.BanditFor(ev.Level);
        for (int i = 0; i < count; i++)
        {
            double a = i * Math.Tau / count;
            var foe = BuildMobEntity($"{ev.Tag}{unit}_{ev.Foes.Count}", new VLKT.World.SpawnEntry
            {
                UnitId = unit, Name = MobCatalog.GetValueOrDefault(unit)?.Name ?? "Sơn Tặc", Level = ev.Level,
                X = (float)((x + Math.Cos(a) * radius) * 64), Y = (float)(-(z + Math.Sin(a) * radius) * 64)
            }, isPreplacedBoss: false);
            foe.RespawnSeconds = double.MaxValue;   // chết là hết
            foe.FaceTowards(x, z);
            Mobs[foe.Id] = (foe, BuildMobAi(unit), "world", 0.0);
            ev.Foes.Add(foe.Id);
            ids.Add(foe.Id);
        }
        return ids;
    }

    private int Alive(IEnumerable<string> ids) => ids.Count(id => Mobs.TryGetValue(id, out var m) && m.entity.IsAlive);

    private void ClearRoadEvent(RoadEvent ev)
    {
        foreach (string id in ev.Foes) Mobs.Remove(id);
        if (ev.TalkId != null) GroundLoots.Remove(ev.TalkId);
        ev.Friends.Clear();
    }

    private void EndRoadEvent(RoadEvent ev, bool won, string text)
    {
        if (ev.Done) return;
        ev.Done = true;
        ev.Over = DoneLingerSeconds;
        if (ev.TalkId != null) GroundLoots.Remove(ev.TalkId);
        foreach (var s in TravellersNear(ev.X, ev.Z, RoadEventRules.AreaMeters)) s.RoadEventWait = RoadEventRules.Gap;
        if (!won) { if (text != "") TellNear(ev, text); return; }
        foreach (var s in TravellersNear(ev.X, ev.Z, RoadEventRules.ShareMeters))
        {
            int silver = RoadEventRules.Silver(ev.Kind, s.Entity.Level), danhVong = RoadEventRules.DanhVong(ev.Kind);
            var env = BuildRepeatableEnv(s);
            env.GiveBac(silver);
            env.GiveDanhVong(danhVong);
            SendSystemMsgToPeer(s.PeerId, $"{text} Nhận {silver:N0} bạc và {danhVong} danh vọng.");
        }
        OnAudioEvent?.Invoke("quest_complete");
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }

    private void TickRoadEvent(RoadEvent ev, double delta)
    {
        ev.Age += delta;
        foreach (var f in ev.Friends) f.Tick(delta);
        foreach (string id in ev.Foes)
            if (Mobs.TryGetValue(id, out var m) && !m.entity.IsAlive && m.entity.DeathCorpseTimer <= 0) Mobs.Remove(id);
        if (ev.Done) return;
        bool watched = TravellersNear(ev.X, ev.Z, NoticeMeters).Any();
        ev.Ignored = watched && (ev.Started || ev.Age < RoadEventRules.IgnoreSeconds) ? 0 : ev.Ignored + delta;
        if (ev.Ignored > 15) { EndRoadEvent(ev, false, ""); ev.Over = .01; return; }
        switch (ev.Kind)
        {
            case RoadEventKind.Robbery: TickRobbery(ev); break;
            case RoadEventKind.Escort: TickCaravan(ev, delta); break;
            case RoadEventKind.SectFight: TickSectFight(ev, delta); break;
        }
    }

    private void TickRobbery(RoadEvent ev)
    {
        ev.Started |= Alive(ev.Foes) < RoadEventRules.RobberyBandits;
        if (ev.Friends.Any(f => !f.IsAlive)) EndRoadEvent(ev, false, "Sơn tặc đã cướp xong và bỏ chạy.");
        else if (Alive(ev.Foes) == 0) EndRoadEvent(ev, true, "Thương nhân cảm tạ ơn cứu mạng.");
        if (ev.Done && Alive(ev.Foes) > 0) ev.Over = 1;
    }

    /// <summary>Chọn cửa vùng làm nơi tới, và đường đi trên đất.</summary>
    private bool PlanCaravan(RoadEvent ev, PlayerSession s)
    {
        if (Pathing == null || Exploration is not { } map) return false;
        string here = RegionNear(ev.X, ev.Z);
        var gates = RoadEventRules.Gates(WorldLayout.Active!)
            .Where(g => g.Region != here && double.Hypot(g.X - ev.X, g.Z - ev.Z) is > RoadEventRules.CartTripMin * .7 and < RoadEventRules.CartTripMax * .8)
            .OrderByDescending(g => (g.X - ev.X) * s.RoadHeadX + (g.Z - ev.Z) * s.RoadHeadZ).Take(3);
        foreach (var g in gates)
        {
            var (gx, gz) = Pathing.SnapToWalkable(g.X, g.Z);
            var path = SeamlessRoads.FindPath(Pathing, WorldLayout.Active!, ev.X, ev.Z, gx, gz);
            if (!SeamlessRoads.Reaches(Pathing, path, gx, gz)) continue;
            double meters = 0, px = ev.X, pz = ev.Z;
            foreach (var (x, z) in path) { meters += double.Hypot(x - px, z - pz); (px, pz) = (x, z); }
            if (meters is < RoadEventRules.CartTripMin or > RoadEventRules.CartTripMax) continue;
            ev.Path = new Queue<(double, double)>(path);
            ev.PathMeters = meters;
            ev.Destination = map.Region(g.Region)?.Name ?? "nơi xa";
            return true;
        }
        return false;
    }

    private static string RegionNear(double x, double z)
    {
        double tx = (x + WorldLayout.HalfExtent) / WorldLayout.TileMeters, ty = (WorldLayout.HalfExtent - z) / WorldLayout.TileMeters;
        return WorldLayout.Active!.Blocks.MinBy(b => WorldLayout.RectDistance(b, tx, ty))!.Id;
    }

    private void TickCaravan(RoadEvent ev, double delta)
    {
        if (!ev.Started) return;
        var cart = ev.Friends[0];
        if (!cart.IsAlive) { EndRoadEvent(ev, false, "Xe tiêu đã bị phá, chuyến hàng coi như mất."); return; }
        ev.Alone = TravellersNear(cart.X, cart.Z, RoadEventRules.CartLostMeters).Any() ? 0 : ev.Alone + delta;
        if (ev.Alone > RoadEventRules.CartLostSeconds) { EndRoadEvent(ev, false, "Đoàn xe tiêu đã đi khuất, chuyến hộ tống coi như bỏ dở."); ev.Over = .01; return; }
        if (ev.Ambushes < RoadEventRules.AmbushAt.Length && ev.Travelled >= ev.PathMeters * RoadEventRules.AmbushAt[ev.Ambushes])
        {
            ev.Ambushes++;
            AddFoes(ev, RoadEventRules.AmbushBandits, cart.X, cart.Z, 8);
            TellNear(ev, $"Có mai phục, bảo vệ xe tiêu! ({ev.Ambushes}/{RoadEventRules.AmbushAt.Length})");
        }
        if (Alive(ev.Foes) > 0) { cart.AnimState = "Stand"; return; }
        double left = RoadEventRules.CartSpeed * delta;
        ev.Travelled += left;
        while (left > 0 && ev.Path.TryPeek(out var next))
        {
            double d = double.Hypot(next.x - cart.X, next.z - cart.Z);
            if (d <= left) { (cart.X, cart.Z) = next; left -= d; ev.Path.Dequeue(); continue; }
            cart.FaceTowards(next.x, next.z);
            cart.X += (next.x - cart.X) / d * left;
            cart.Z += (next.z - cart.Z) / d * left;
            left = 0;
        }
        cart.AnimState = "Walk";
        (ev.X, ev.Z) = (cart.X, cart.Z);
        if (ev.Path.Count > 0) return;
        cart.AnimState = "Stand";
        EndRoadEvent(ev, true, $"Xe tiêu đã tới {ev.Destination} an toàn.");
    }

    private void PlanSectFight(RoadEvent ev, (double X, double Z, double DirX, double DirZ) at)
    {
        var sects = Content.Sects.Values.Where(x => HeroModels.For(x.Id) != null).OrderBy(_ => _rng.Next()).Take(2).ToArray();
        ev.SideNames = sects.Select(x => x.Name).ToArray();
        ev.Sides = new List<string>[2];
        for (int side = 0; side < 2; side++)
        {
            ev.Sides[side] = AddFoes(ev, RoadEventRules.FightSide, at.X, at.Z, 1);
            for (int i = 0; i < RoadEventRules.FightSide; i++)
            {
                var e = Mobs[ev.Sides[side][i]].entity;
                double across = (i - 1) * 2.6, along = side == 0 ? -1.1 : 1.1;
                (e.X, e.Z) = ResolveWalkablePos(at.X + at.DirX * along - at.DirZ * across, at.Z + at.DirZ * along + at.DirX * across);
                (e.HomeX, e.HomeZ) = (e.X, e.Z);
                e.Name = "Đệ Tử " + sects[side].Name;
                e.LookModel = DiscoveryItemPrefix + HeroModels.For(sects[side].Id);
                e.IsStaticDummy = true;     // đứng đấu với nhau, chưa để ý tới người chơi
            }
        }
    }

    private void TickSectFight(RoadEvent ev, double delta)
    {
        if (ev.Helped < 0)
        {
            for (int side = 0; side < 2 && ev.Helped < 0; side++)
                foreach (string id in ev.Sides[side])
                    if (Mobs.TryGetValue(id, out var hit) && hit.entity.CurrentHp < hit.entity.GetEffectiveStats().MaxHp * .999) { JoinSectFight(ev, 1 - side); break; }
            if (ev.Helped < 0 && (ev.Blow -= delta) <= 0)
            {
                ev.Blow = .5;
                Duel(ev.Sides[0], ev.Sides[1]);
                Duel(ev.Sides[1], ev.Sides[0]);
            }
            return;
        }
        var foes = ev.Sides[1 - ev.Helped];
        if (Alive(foes) == 0) { EndRoadEvent(ev, true, $"Đệ tử {ev.SideNames[ev.Helped]} ôm quyền cảm tạ."); return; }
        if ((ev.Blow -= delta) > 0) return;
        ev.Blow = 1.4;
        foreach (string id in ev.Sides[ev.Helped])
        {
            if (!Mobs.TryGetValue(id, out var ally) || !ally.entity.IsAlive) continue;
            var target = foes.Where(f => Mobs.TryGetValue(f, out var m) && m.entity.IsAlive).Select(f => Mobs[f].entity)
                .MinBy(e => double.Hypot(e.X - ally.entity.X, e.Z - ally.entity.Z))!;
            ally.entity.FaceTowards(target.X, target.Z);
            if (double.Hypot(target.X - ally.entity.X, target.Z - ally.entity.Z) > 4) continue;
            ally.entity.TriggerAction("Attack", .8);
            // Đỡ đòn phụ, chừa đòn cuối cho người chơi để còn tính kinh nghiệm và đồ rơi.
            double max = target.GetEffectiveStats().MaxHp;
            target.CurrentHp = Math.Max(Math.Min(target.CurrentHp, max * .1), target.CurrentHp - max * .03);
        }
    }

    private void Duel(List<string> side, List<string> other)
    {
        for (int i = 0; i < side.Count; i++)
        {
            if (_rng.Next(3) != 0 || !Mobs.TryGetValue(side[i], out var m) || !Mobs.TryGetValue(other[i], out var foe)) continue;
            m.entity.FaceTowards(foe.entity.X, foe.entity.Z);
            m.entity.TriggerAction("Attack", .8);
        }
    }

    private void JoinSectFight(RoadEvent ev, int helped)
    {
        ev.Helped = helped;
        ev.Started = true;
        foreach (string id in ev.Sides[1 - helped]) if (Mobs.TryGetValue(id, out var m)) m.entity.IsStaticDummy = false;
        foreach (string id in ev.Sides[helped])
            if (Mobs.TryGetValue(id, out var m)) { m.entity.Team = 0; m.entity.Invulnerable = true; }
        TellNear(ev, $"Bạn đã đứng về phía {ev.SideNames[helped]}!", RoadEventRules.ShareMeters);
    }

    private void TalkOnRoad(PlayerSession s, GroundLoot who)
    {
        if (_roadEvents.FirstOrDefault(e => e.Id == who.RoadEventId) is not { Done: false } ev) return;
        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
        s.Entity.FaceTowards(who.X, who.Z);
        if (ev.Meeting is { } meeting)
            ShowChoice(s, new ChoiceDialog(meeting.Name, meeting.Text,
                meeting.Choices.Select((c, i) => new ChoiceOption(c.Label, "su_kien", "ky_ngo", ev.Id.ToString(), i)).ToList()));
        else if (ev.Kind == RoadEventKind.Escort && !ev.Started)
            ShowChoice(s, new ChoiceDialog(who.DisplayName,
                $"Chuyến này ta đi {ev.Destination}, chừng {ev.PathMeters:0} mét. Nghe nói dọc đường có hai chỗ hay bị mai phục. Các hạ đi cùng thì tới nơi ta chia tiền công.",
                new[] { new ChoiceOption("Nhận hộ tống", "su_kien", "ho_tong", ev.Id.ToString()) }));
    }

    private UiActionResult ActionRoadEvent(PlayerSession s, string what, string id, int n)
    {
        UiActionResult Result(bool ok, string text) => new(ok, ok ? "su_kien.ok" : "su_kien.fail", text);
        if (_roadEvents.FirstOrDefault(e => e.Id.ToString() == id) is not { Done: false } ev
            || double.Hypot(ev.X - s.Entity.X, ev.Z - s.Entity.Z) > 15) return Result(false, "Người ấy đã đi mất.");
        if (what == "ho_tong" && ev.Kind == RoadEventKind.Escort)
        {
            if (ev.Started) return Result(false, "Đoàn xe đã lên đường.");
            ev.Started = true;
            GroundLoots.Remove(ev.TalkId!);
            TellNear(ev, $"Đoàn xe tiêu lên đường đi {ev.Destination}. Đừng rời xe quá xa!");
            return Result(true, "Đã nhận hộ tống.");
        }
        if (what == "ky_ngo" && ev.Meeting is { } meeting && n >= 0 && n < meeting.Choices.Count)
        {
            var env = BuildRepeatableEnv(s);
            var choice = meeting.Choices[n];
            if (!RoadEventRules.CanAfford(env, choice)) return Result(false, $"Cần {choice.Cost} bạc.");
            var outcome = RoadEventRules.Resolve(env, choice);
            ShowChoice(s, new ChoiceDialog(meeting.Name, outcome.Text, Array.Empty<ChoiceOption>()));
            EndRoadEvent(ev, false, "");
            return Result(true, outcome.Text + Gains(outcome));
        }
        return Result(false, "Thao tác không được hỗ trợ.");
    }

    private static string Gains(StrangerOutcome o)
    {
        var parts = new List<string>();
        if (o.Silver > 0) parts.Add($"+{o.Silver} bạc");
        if (o.DanhVong > 0) parts.Add($"+{o.DanhVong} danh vọng");
        if (o.Materials > 0) parts.Add($"+{o.Materials} nguyên liệu");
        if (o.Heal) parts.Add("hồi đầy máu và nội lực");
        if (o.LoseHpPct > 0) parts.Add($"mất {o.LoseHpPct}% máu");
        return parts.Count == 0 ? "" : $" ({string.Join(", ", parts)})";
    }

    private void AppendRoadEventSnapshot(List<string> parts, PlayerSession session)
    {
        foreach (var f in _roadEvents.SelectMany(e => e.Friends))
            if (f.IsAlive && double.Hypot(f.X - session.Entity.X, f.Z - session.Entity.Z) <= SnapshotRadiusMeters)
                parts.Add(FormattableString.Invariant($"C|{f.Id}|{f.Name}|{f.Level}|{f.X:F2}|{f.Z:F2}|{f.CurrentHp:F0}|{f.GetEffectiveStats().MaxHp:F0}|{f.FacingDeg:F0}|{f.AnimState}|{f.ActionSeq}|{f.UnitTypeId}"));
    }

    /// <summary>Sự kiện gần nhất người chơi này nên biết, để vẽ dấu trên bản đồ nhỏ.</summary>
    private (double X, double Z)? RoadEventFor(PlayerSession s)
        => _roadEvents.Where(e => !e.Done && double.Hypot(e.X - s.Entity.X, e.Z - s.Entity.Z) <= NoticeMeters * 1.5)
            .Select(e => ((double X, double Z)?)(e.X, e.Z)).FirstOrDefault();
}
