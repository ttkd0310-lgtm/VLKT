using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Tu luyện của nội dung "Mở rộng": tọa thiền ở linh mạch, độ thiên kiếp, ngự kiếm phi hành.</summary>
public partial class CoopNetworkManager
{
    /// <summary>Hình dạng gửi kèm cảnh báo vùng nổ để mọi máy vẽ tia sét đánh xuống.</summary>
    public const string BoltShape = "bolt";
    private const string VeinModelKey = DiscoveryItemPrefix + "linh_mach";

    private void EnsureVeins(ExplorationMap map)
    {
        foreach (var v in map.Veins)
            GroundLoots[v.Id] = new GroundLoot
            {
                LootId = v.Id, Vein = v, ZoneId = "world", DisplayName = v.Name, ItemId = VeinModelKey, Rarity = ItemRarity.Blue,
                X = v.X, Z = v.Z, DespawnTimer = double.PositiveInfinity
            };
    }

    private void TickCultivation(double delta)
    {
        if (Exploration == null) return;
        foreach (var s in Sessions.Values)
        {
            TickMeditation(s, delta);
            TickTribulation(s, delta);
        }
    }

    // ---- Linh mạch ----

    private void BeginMeditation(PlayerSession s, SpiritVein vein)
    {
        if (double.Hypot(vein.X - s.Entity.X, vein.Z - s.Entity.Z) > SpiritVeinRules.UseMeters)
        {
            AssignMovePath(s, vein.X, vein.Z, forceRecompute: true);
            return;
        }
        StopOrders(s);
        s.Entity.FaceTowards(vein.X, vein.Z);
        s.Meditating = vein;
        s.MeditateSeconds = SpiritVeinRules.TickSeconds;
        s.MeditateGain = 0;
        SendSystemMsgToPeer(s.PeerId, $"Bắt đầu tọa thiền ở {vein.Name}. Ban đêm linh khí dồi dào hơn; đi lại hoặc ra chiêu thì dừng.");
    }

    private void TickMeditation(PlayerSession s, double delta)
    {
        if (s.Meditating is not { } vein) return;
        if (!s.Entity.IsAlive || s.Entity.IsDisplaced || s.HasMoveOrder
            || double.Hypot(vein.X - s.Entity.X, vein.Z - s.Entity.Z) > SpiritVeinRules.UseMeters + 1)
        {
            s.Meditating = null;
            return;
        }
        if ((s.MeditateSeconds -= delta) > 0) return;
        s.MeditateSeconds += SpiritVeinRules.TickSeconds;
        long gain = SpiritVeinRules.PerTick(WorldHours ?? WorldClock.StartHours);
        EventItemRules.GiveChanKhi(s.Progression, gain);
        s.MeditateGain += gain;
        if (s.PeerId == 1) OnPlayerStateChanged?.Invoke();
    }

    private static void StopOrders(PlayerSession s)
    {
        s.HasMoveOrder = false;
        s.MoveWaypoints.Clear();
        s.PendingMove = null;
        s.AutoAttackTargetMobId = "";
        s.AttackMoveDest = null;
    }

    // ---- Thiên kiếp ----

    /// <summary>Lần dung nạp này sẽ lên cảnh giới mới thì mở hộp thoại độ kiếp thay vì cho lên ngay.</summary>
    private bool OfferTribulation(PlayerSession s, bool bulk, out string message)
    {
        message = "";
        if (Exploration == null || s.Progression.RealmAfterAbsorb(bulk) is not { } realm) return false;
        if (s.Tribulation != null) { message = "Đang độ kiếp."; return true; }
        string name = KinhMachCatalog.GetRealmDef(realm).Name;
        ShowChoice(s, new ChoiceDialog("Thiên kiếp",
            $"Đột phá {name} sẽ dẫn thiên lôi trong {Tribulation.Seconds:0} giây. Vòng sáng trên đất là chỗ sét sắp đánh, hãy tránh ra; mỗi tia mất {Tribulation.BoltDamage:P0} máu tối đa. "
            + $"Bạn cùng phòng đứng trong {Tribulation.GuardMeters:0} m sẽ chia bớt sét. Thất bại không mất chân khí, {Tribulation.RetrySeconds / 60} phút sau thử lại được.",
            new[] { new ChoiceOption($"Độ kiếp lên {name}", "do_kiep", bulk ? "bulk" : "normal") }));
        message = $"Đột phá {name} phải vượt thiên kiếp.";
        return true;
    }

    private UiActionResult ActionTribulation(PlayerSession s, bool bulk)
    {
        static UiActionResult Result(bool ok, string text) => new(ok, ok ? "do_kiep.ok" : "do_kiep.fail", text);
        if (WorldLayout.Active is not { } layout || s.Progression.RealmAfterAbsorb(bulk) is not { } realm) return Result(false, "Chưa tới lúc đột phá.");
        if (s.Tribulation != null || s.Flight != null || !s.Entity.IsAlive) return Result(false, "Không độ kiếp lúc này được.");
        long wait = s.Progression.Exploration.TribulationReadyAt - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (wait > 0) return Result(false, $"Khí huyết chưa ổn định, {(wait + 59) / 60} phút nữa hãy thử lại.");
        if (s.ZoneId == ActiveDungeonZoneId || !SwordFlight.OnJoinedLand(layout, s.Entity.X, s.Entity.Z)
            || Pathing != null && !Tribulation.IsOpen(Pathing, s.Entity.X, s.Entity.Z))
            return Result(false, "Hãy ra chỗ trống trải ngoài trời rồi mới độ kiếp.");
        s.Tribulation = new Tribulation(realm, s.Entity.X, s.Entity.Z, _rng);
        s.TribulationBulk = bulk;
        foreach (var o in Near(s, Tribulation.GuardMeters * 3))
            if (o != s) SendSystemMsgToPeer(o.PeerId, $"{s.Entity.Name} đang độ thiên kiếp gần đây. Đứng cạnh trong {Tribulation.GuardMeters:0} m để hộ pháp.");
        return Result(true, "Thiên lôi đang tụ lại. Tránh các vòng sáng!");
    }

    private IEnumerable<PlayerSession> Near(PlayerSession s, double meters)
        => Sessions.Values.Where(o => o.Entity.IsAlive && o.Flight == null && ZoneSpace.Same(o.ZoneId, s.ZoneId)
            && double.Hypot(o.Entity.X - s.Entity.X, o.Entity.Z - s.Entity.Z) <= meters);

    private void TickTribulation(PlayerSession s, double delta)
    {
        if (s.Tribulation is not { } trial) return;
        var people = Near(s, Tribulation.GuardMeters).OrderBy(o => o == s ? 0 : 1).ToList();
        bool standing = s.Entity.IsAlive;
        var state = !standing ? TribulationState.Failed : trial.Tick(delta, people.Select(o => (o.Entity.X, o.Entity.Z)).ToList(),
            bolt => BroadcastDungeonTelegraph("circle", (float)bolt.X, (float)bolt.Z, (float)Tribulation.BoltRadius, (float)Tribulation.BoltRadius,
                (float)Tribulation.WarnSeconds, "#66c8ff"),
            bolt =>
            {
                BroadcastDungeonTelegraph(BoltShape, (float)bolt.X, (float)bolt.Z, 1, 1, 1);
                foreach (var o in people)
                {
                    // Đang lướt Khinh Công thì né được như mọi đòn khác
                    if (o.Entity.EvadeTimer > 0 || double.Hypot(o.Entity.X - bolt.X, o.Entity.Z - bolt.Z) > Tribulation.BoltRadius) continue;
                    double maxHp = o.Entity.GetEffectiveStats().MaxHp;
                    bool holds = Tribulation.Hit(o.Entity, maxHp);
                    EmitCombatVfx("mob_attack", (float)o.Entity.X, (float)o.Entity.Z, (float)(maxHp * Tribulation.BoltDamage), true);
                    if (o == s) standing &= holds;
                }
            });
        if (!standing) state = TribulationState.Failed;
        if (state == TribulationState.Running) return;
        s.Tribulation = null;
        if (state == TribulationState.Failed)
        {
            s.Progression.Exploration.TribulationReadyAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Tribulation.RetrySeconds;
            SendSystemMsgToPeer(s.PeerId, $"Độ kiếp thất bại, chân khí vẫn còn nguyên. {Tribulation.RetrySeconds / 60} phút nữa hãy thử lại.");
            return;
        }
        s.Progression.TryAbsorbChanKhi(s.TribulationBulk, out string message);
        SendSystemMsgToPeer(s.PeerId, "Thiên lôi tan, trời quang mây tạnh. " + message);
        OnAudioEvent?.Invoke("quest_complete");
        PushAllPlayerStates();
        OnPlayerStateChanged?.Invoke();
    }

    // ---- Ngự kiếm ----

    private UiActionResult ActionFlight(PlayerSession s)
    {
        static UiActionResult Result(bool ok, string text) => new(ok, ok ? "ngu_kiem.ok" : "ngu_kiem.fail", text);
        if (WorldLayout.Active is not { } layout) return Result(false, "Ngự kiếm chỉ có trong nội dung mở rộng.");
        if (s.Flight is { } flight)
        {
            if (SwordFlight.Refuse(layout, s.Progression, s.Entity.X, s.Entity.Z) != null)
                return Result(false, "Vùng bên dưới chưa từng đặt chân, không đáp được. Hãy bay tiếp.");
            if (Pathing == null || SwordFlight.LandingAt(Pathing, layout, s.Entity.X, s.Entity.Z) is not { } at)
                return Result(false, "Bên dưới không có chỗ đứng, hãy bay tới nơi khác rồi đáp.");
            flight.Goal = at;
            flight.Landing = true;
            return Result(true, "Đang đáp xuống.");
        }
        s.Progression.NormalizeKinhMachState();
        if (s.Progression.DanDienRealm < SwordFlight.MinRealm)
            return Result(false, $"Đan Điền đạt {KinhMachCatalog.GetRealmDef(SwordFlight.MinRealm).Name} mới ngự kiếm được.");
        if (s.ZoneId == ActiveDungeonZoneId || !SwordFlight.OnJoinedLand(layout, s.Entity.X, s.Entity.Z))
            return Result(false, "Chỉ ngự kiếm được ở ngoài trời.");
        if (!s.Entity.IsAlive || s.Entity.IsDisplaced || s.Entity.IsDancing || Combat?.IsChanneling(s.Entity) == true
            || s.Tribulation != null || s.Run != null || s.ReturnScroll != null || BusyWithWork(s))
            return Result(false, "Đang bận, không ngự kiếm được.");
        if (_activeMobs.Any(m => m.IsAlive && double.Hypot(m.X - s.Entity.X, m.Z - s.Entity.Z) < SwordFlight.CalmMeters))
            return Result(false, "Quái đang ở sát bên, không rảnh tay ngự kiếm.");
        StopOrders(s);
        s.Flight = new SwordFlight { TakeoffX = s.Entity.X, TakeoffZ = s.Entity.Z, WasInvulnerable = s.Entity.Invulnerable };
        s.Entity.Invulnerable = true;
        return Result(true, "Ngự kiếm bay lên. Bấm chuột phải để bay tới, bấm phím lần nữa để đáp.");
    }

    private void SteerFlight(PlayerSession s, SwordFlight flight, double x, double z)
    {
        if (flight.Landing) return;
        if (SwordFlight.Refuse(WorldLayout.Active!, s.Progression, x, z) is { } reason)
        {
            if (_hostSimTime < flight.QuietUntil) return;
            flight.QuietUntil = _hostSimTime + 3;
            SendSystemMsgToPeer(s.PeerId, reason);
            return;
        }
        flight.Goal = (x, z);
    }

    private static void EndFlight(PlayerSession s)
    {
        if (s.Flight is not { } flight) return;
        s.Flight = null;
        s.Entity.Invulnerable = flight.WasInvulnerable;
    }

    /// <summary>Đang ngự kiếm thì vị trí do đường bay quyết định; mọi lệnh khác phải chờ đáp xuống.</summary>
    private bool TickFlight(PlayerSession s, double delta)
    {
        if (s.Flight is not { } flight) return false;
        var (x, z) = flight.Advance(s.Entity.X, s.Entity.Z, delta);
        if (x != s.Entity.X || z != s.Entity.Z) s.Entity.FaceTowards(x, z);
        (s.Entity.X, s.Entity.Z) = (x, z);
        if (s.Companion is { } friend)
        {
            double yaw = s.Entity.FacingDeg * Math.PI / 180;
            (friend.X, friend.Z) = (x - Math.Cos(yaw) * 1.8, z + Math.Sin(yaw) * 1.8);
            friend.FacingDeg = s.Entity.FacingDeg;
            friend.AnimState = SwordFlight.AnimState;
            s.CompanionWaypoints.Clear();
        }
        if (!flight.Landing || flight.Goal != null) return true;
        EndFlight(s);
        // Đáp đúng ô cổng thì phải bước ra rồi vào lại mới qua cổng
        _insidePortal[s.PeerId] = _mapPortals.FindAt(x, z)?.Id ?? "";
        return false;
    }
}
