using System;
using System.Collections.Generic;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>
/// Thực thi chính xác cơ chế từng ải phụ bản theo bản gốc war3map.readable.j (VLKT 2.396):
/// - Hồi sinh quái theo chu kỳ (Tàng Kiếm ải 1, Nhất Phẩm Đường, Thư Viện Thạch Cổ ải 1, Quỷ Môn Hồi Lang...)
/// - Đếm ngược đợt quái & reset (Lương Sơn Bạc ải 2 Cọp Rừng 120s)
/// - Song Boss / Tam Boss / Boss xuất hiện nối tiếp theo thời gian (Tử Quang Các ải 3/6, Nhất Phẩm Đường ải 2, Lương Sơn Bạc ải 2/3, Quang Minh Đỉnh ải 10)
/// - Cơ chế đặc thù từng ải (Tử Quang Các ải 1-6, Tàng Kiếm ải 4/5/7, Thiên Môn Trận ải 1/2/3, Thư Viện Thạch Cổ ải 1/3/4, Mật Thất Sư Môn...)
/// - Bảo Rương thưởng sau ải (Tàng Kiếm, Sát Thủ Đường, Tử Quang Các, Nhất Phẩm Đường)
/// </summary>
public partial class CoopNetworkManager
{
    private double _dgStageElapsed;
    private double _dgWaveTimer;
    private double _dgMechanicTimer;
    private double _dgSubTimer;
    private int _dgMechanicCounter;
    private int _dgMechanicTargetIndex;
    private bool _dgMechanicFlag;
    private int _dgQmOanLinhKills;
    private int _dgQmDaoBinhKills;
    private readonly bool[] _dgWineCollected = new bool[4];
    private readonly List<(double triggerAt, DungeonBossSpawnDef boss, int bossIdx)> _dgPendingBosses = new();
    private readonly List<(double respawnAt, string unitId, double cx, double cz, double spread, string dropId)> _dgPendingRespawns = new();
    private readonly List<(string mobId, double expireAt)> _dgTimedMobs = new();
    private sealed class RoamingTrapState
    {
        public string MobId = "";
        public double MinX, MaxX, MinZ, MaxZ;
        public double TargetX, TargetZ;
        public double RetargetTimer;
        public double TelegraphTimer;
    }
    private readonly List<RoamingTrapState> _dgRoamingTraps = new();
    private CombatEntity? _dgEscortEntity;
    /// <summary>Đường A* của NPC hộ tống tới điểm lộ trình hiện tại (vài đoạn lộ trình gốc cắt qua khối chặn đường).</summary>
    private readonly Queue<(double x, double z)> _dgEscortPath = new();
    private int _dgEscortPathWp = -1;
    private double _dgEscortRepathTimer;
    private readonly bool[] _dgEscortAmbushes = new bool[7];
    private double _dgEscortTelegraphTimer;
    private readonly Dictionary<long, double> _dgPortalCooldowns = new();

    private bool _npdShieldBroken;

    private string BreakNpdShield(PlayerSession player, ItemDefinition item)
    {
        if (ActiveDungeon?.CurrentStage?.MechanicType != "npd_ai4_phan_don" || _npdShieldBroken ||
            _dgStageElapsed >= 300 || ActiveDungeon.IsCompleted || ActiveDungeon.IsFailed ||
            !Mobs.Values.Any(m => m.zoneId == player.ZoneId && m.entity.IsAlive && m.entity.UnitTypeId == "n0DH" &&
                double.Hypot(m.entity.X-player.Entity.X, m.entity.Z-player.Entity.Z) <= 1500.0/64))
            return "Cần đứng gần Thác Bạc Hoằng khi Thiên Môn Thuẫn còn hiệu lực.";
        if (!player.Inventory.TryConsume(item.Id, 1)) return "Không còn Hắc Khuyển Linh Huyết.";
        _npdShieldBroken = true;
        BroadcastChatAll("[Phụ Bản]", "Thiên Môn Thuẫn đã bị phá!");
        Godot.GD.Print($"[ItemUse] peer={player.PeerId} shield=broken");
        return "Đã phá Thiên Môn Thuẫn.";
    }

    private void ResetDungeonStageRuntime()
    {
        _npdShieldBroken = false;
        _dgStageElapsed = 0;
        _dgWaveTimer = 0;
        _dgMechanicTimer = 0;
        _dgSubTimer = 0;
        _dgMechanicCounter = 0;
        _dgMechanicTargetIndex = -1;
        _dgMechanicFlag = false;
        _dgQmOanLinhKills = 0;
        _dgQmDaoBinhKills = 0;
        Array.Clear(_dgWineCollected);
        _dgPendingBosses.Clear();
        _dgPendingRespawns.Clear();
        _dgTimedMobs.Clear();
        _dgRoamingTraps.Clear();
        _dgEscortEntity = null;
        Array.Clear(_dgEscortAmbushes);
        _dgEscortTelegraphTimer = 0;
        _dgPortalCooldowns.Clear();
    }

    private void ClearDungeonMobs(bool includeBosses = true)
    {
        foreach (var id in Mobs.Keys.ToList())
        {
            if (id.StartsWith("dg_mob_") || id.StartsWith("dg_add_") || id.StartsWith("dg_chest_")
                || (includeBosses && id.StartsWith("dg_boss_")))
                Mobs.Remove(id);
        }
    }

    private void TickDungeonMechanics(double dt)
    {
        if (ActiveDungeon == null || ActiveDungeon.IsCompleted || ActiveDungeon.IsFailed) return;
        var stg = ActiveDungeon.CurrentStage;
        if (stg == null) return;

        _dgStageElapsed += dt;

        // 1. Xóa quái có thời hạn sống (vd 9 Kiếm Hồn tồn tại 30s ở Tàng Kiếm ải 7)
        for (int i = _dgTimedMobs.Count - 1; i >= 0; i--)
        {
            if (_dgStageElapsed >= _dgTimedMobs[i].expireAt)
            {
                Mobs.Remove(_dgTimedMobs[i].mobId);
                _dgTimedMobs.RemoveAt(i);
            }
        }

        // 2. Hồi sinh quái theo lịch (Tàng Kiếm ải 1: 5s, Nhất Phẩm Đường: 5s, TVTC ải 1: 5s, Quỷ Môn: 10s...)
        for (int i = _dgPendingRespawns.Count - 1; i >= 0; i--)
        {
            if (_dgStageElapsed >= _dgPendingRespawns[i].respawnAt)
            {
                var r = _dgPendingRespawns[i];
                _dgPendingRespawns.RemoveAt(i);
                int aliveWave = CountAliveDungeonMobs("dg_mob_");
                if (ActiveDungeon.RemainingWaveMobs > aliveWave || stg.MechanicType == "tvtc_ai1_bon_vo_ruou")
                {
                    SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, r.unitId, r.cx, r.cz, r.spread, r.dropId, "dg_mob_");
                }
            }
        }

        // 3. Triệu hồi Boss theo độ trễ (vd Lương Sơn Bạc ải 3 Lỗ Trí Thâm 180s / Lâm Xung 420s, ải 4-9 10s, Hạo Hãn Kiếm Tôn 30s)
        for (int i = _dgPendingBosses.Count - 1; i >= 0; i--)
        {
            if (_dgStageElapsed >= _dgPendingBosses[i].triggerAt)
            {
                var pb = _dgPendingBosses[i];
                _dgPendingBosses.RemoveAt(i);
                SpawnDungeonBossEntity(ActiveDungeonZoneId, stg, pb.boss.UnitId, pb.boss.Name, pb.boss.Hp,
                    pb.boss.DropTableId, pb.boss.SpawnX, pb.boss.SpawnZ, pb.bossIdx);
            }
        }

        // 4. Giới hạn thời gian riêng của đợt quái (Lương Sơn Bạc ải 2: 120s diệt 10 Cọp Rừng, hết giờ reset đợt)
        if (stg.WaveTimeoutSeconds > 0 && ActiveDungeon.RemainingWaveMobs > 0)
        {
            _dgWaveTimer += dt;
            if (_dgWaveTimer >= stg.WaveTimeoutSeconds)
            {
                _dgWaveTimer = 0;
                ClearDungeonMobs(includeBosses: false);
                BroadcastChatAll("[Phụ Bản]", $"{stg.Name}: Đã hết {(int)stg.WaveTimeoutSeconds} giây chưa diệt xong quái — đợt quái được khởi động lại!");
                SpawnCurrentDungeonStageWave(ActiveDungeonZoneId);
                return;
            }
        }

        // 5. Cơ chế đặc thù từng ải (100% theo war3map.readable.j)
        switch (stg.MechanicType)
        {
            case "tqc_ai1_li_yen":
                TickTqcAi1LiYen(dt, stg);
                break;
            case "tqc_ai2_ba_kieu":
                TickTqcAi2BaKieu(dt, stg);
                break;
            case "tqc_ai3_song_boss":
                TickTqcAi3SongBoss(dt);
                break;
            case "tqc_ai4_dia_huyen":
                TickTqcAi4DiaHuyen(dt, stg);
                break;
            case "tqc_ai5_tiet_hoanh":
                TickTqcAi5TietHoanh(dt);
                break;
            case "tqc_ai6_hoa_vu":
                TickTqcAi6HoaVu(dt);
                break;
            case "tang_kiem_kiem_ma":
                TickTangKiemKiemMa(dt, stg);
                break;
            case "tang_kiem_tu_truc_lam":
                TickTangKiemTuTrucLam(dt);
                break;
            case "tmt_ai2_phao_dai":
                TickTmtAi2PhaoDai(dt);
                break;
            case "tmt_ai3_te_dan":
                TickTmtAi3CoQuan(dt);
                break;
            case "tvtc_ai2_ho_tong":
                TickTvtcAi2HoTong(dt, stg);
                break;
            case "tvtc_ai4_ngu_hon_thach":
                TickTvtcAi4NguHonThach(dt, stg);
                break;
            case "npd_ai4_phan_don":
                TickNpdAi4PhanDon(dt);
                break;
        }
    }

    private int CountAliveDungeonMobs(string prefix)
    {
        int count = 0;
        foreach (var kv in Mobs)
        {
            if (kv.Key.StartsWith(prefix) && kv.Value.entity.IsAlive) count++;
        }
        return count;
    }

    private void DamageDungeonPartyPct(double pct, Func<PlayerSession, bool>? filter = null, string? warnText = null)
    {
        foreach (var ps in Sessions.Values)
        {
            if (ps.ZoneId != ActiveDungeonZoneId || !ps.Entity.IsAlive) continue;
            if (filter != null && !filter(ps)) continue;
            double maxHp = ps.Entity.GetEffectiveStats().MaxHp;
            double minHp = Math.Max(1.0, maxHp * 0.01);
            ps.Entity.CurrentHp = Math.Max(minHp, ps.Entity.CurrentHp - maxHp * pct);
        }
        if (!string.IsNullOrEmpty(warnText))
            BroadcastChatAll("[Phụ Bản]", warnText);
    }

    // Tử Quang Các Ải 1 (L100579-100629): mỗi 120s gọi 12 Li Yên Nữ Tướng, phải diệt hết trong 120s
    private void TickTqcAi1LiYen(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon == null || ActiveDungeon.RemainingBosses <= 0) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicFlag)
        {
            _dgSubTimer += dt;
            if (CountAliveDungeonMobs("dg_add_") == 0)
            {
                _dgMechanicFlag = false;
                _dgSubTimer = 0;
            }
            else if (_dgSubTimer >= 120.0)
            {
                ActiveDungeon.FailByWipe();
                FailDungeon("Không tiêu diệt kịp 12 Li Yên Nữ Tướng trong 120 giây!");
                return;
            }
        }
        if (_dgMechanicTimer >= 120.0)
        {
            _dgMechanicTimer -= 120.0;
            // Chính xác JASS L100615-100618: 3 con ở mỗi vùng VB, Vn, V1, VX
            (double x, double z)[] rects = { (272.0, -192.0), (320.0, -192.0), (320.0, -160.0), (272.0, -160.0) };
            foreach (var (rx, rz) in rects)
                for (int i = 0; i < 3; i++)
                    SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n06O", rx, rz, 5.0, "drop_tqc_mob", "dg_add_");
            _dgMechanicFlag = true;
            _dgSubTimer = 0;
            BroadcastChatAll("[Tử Quang Các]", "Trong 120 giây tiêu diệt toàn bộ 12 Li Yên Nữ Tướng xuất hiện!");
        }
    }

    // Tử Quang Các Ải 2 (L100630-100658): mỗi 60s gọi 10 Cấm Vệ Binh, >= 30 con sống -> thất bại
    private void TickTqcAi2BaKieu(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon == null || ActiveDungeon.RemainingBosses <= 0) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer >= 60.0)
        {
            _dgMechanicTimer -= 60.0;
            // Chính xác JASS L100637-100641: 2 con ở mỗi vùng VB, Vn, Vo, V1, VX
            (double x, double z)[] rects = { (272.0, -192.0), (320.0, -192.0), (296.0, -160.0), (320.0, -160.0), (272.0, -160.0) };
            foreach (var (rx, rz) in rects)
                for (int i = 0; i < 2; i++)
                    SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n06P", rx, rz, 5.0, "drop_tqc_mob", "dg_add_");
            int alive = CountAliveDungeonMobs("dg_add_");
            if (alive >= 30)
            {
                ActiveDungeon.FailByWipe();
                FailDungeon("Số lượng Cấm Vệ Binh vượt quá 30, vượt ải thất bại!");
            }
            else
            {
                BroadcastChatAll("[Tử Quang Các]", $"10 Cấm Vệ Binh xuất hiện (hiện có {alive}/30)! Không để đạt 30 con!");
            }
        }
    }

    // Tử Quang Các Ải 3 (L100659-100708): mỗi 10s kiểm tra khoảng cách Phong Dương & Vân Thùy
    private void TickTqcAi3SongBoss(double dt)
    {
        if (ActiveDungeon == null || ActiveDungeon.RemainingBosses <= 0) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer < 10.0) return;
        _dgMechanicTimer -= 10.0;

        var bosses = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_")).Select(kv => kv.Value.entity).ToList();
        var alive = bosses.Where(b => b.IsAlive).ToList();
        if (alive.Count == 1)
        {
            DamageDungeonPartyPct(0.40, warnText: "[Tử Quang Các] Một Boss đã ngã xuống — dư chấn gây 40% sinh lực toàn đội!");
        }
        else if (alive.Count >= 2)
        {
            double dist = double.Hypot(alive[0].X - alive[1].X, alive[0].Z - alive[1].Z);
            if (dist >= 500.0 / 64.0)
            {
                BroadcastDungeonTelegraph("circle", (float)alive[0].X, (float)alive[0].Z, 4.5f, 4.5f, 1.5f, "#ff2222");
                BroadcastDungeonTelegraph("circle", (float)alive[1].X, (float)alive[1].Z, 4.5f, 4.5f, 1.5f, "#ff2222");
                DamageDungeonPartyPct(0.40, warnText: "[Tử Quang Các] Phong Dương và Vân Thùy cách quá xa nhau — gây 40% sinh lực!");
            }
            else if (dist >= 150.0 / 64.0)
            {
                BroadcastDungeonTelegraph("circle", (float)alive[0].X, (float)alive[0].Z, 3.5f, 3.5f, 1.2f, "#ff8822");
                BroadcastDungeonTelegraph("circle", (float)alive[1].X, (float)alive[1].Z, 3.5f, 3.5f, 1.2f, "#ff8822");
                DamageDungeonPartyPct(0.10, warnText: "[Tử Quang Các] Phong Dương và Vân Thùy tách nhau — gây 10% sinh lực!");
            }
        }
    }

    // Tử Quang Các Ải 4 (L100709-100748): mỗi 30s luân phiên nổ nửa phải/trái (cảnh báo trước 5s) + gọi 4 Tứ Đại Tiện Nhân
    private void TickTqcAi4DiaHuyen(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon == null || ActiveDungeon.RemainingBosses <= 0) return;
        _dgMechanicTimer += dt;
        bool rightSide = (_dgMechanicCounter % 2) == 0;
        if (!_dgMechanicFlag && _dgMechanicTimer >= 25.0)
        {
            _dgMechanicFlag = true;
            // Hiển thị cảnh báo đỏ nhấp nháy 5 giây phủ kín nửa sân Phải (VC) hoặc Trái (VA) theo đúng rect JASS (L103194-103195)
            float rectCx = rightSide ? (float)((18976.0 + 21408.0) * 0.5 / 64.0) : (float)((16544.0 + 18976.0) * 0.5 / 64.0);
            float rectCz = (float)(-(9344.0 + 13152.0) * 0.5 / 64.0);
            float rectW = (float)((21408.0 - 18976.0) / 64.0);
            float rectD = (float)((13152.0 - 9344.0) / 64.0);
            BroadcastDungeonTelegraph("rect", rectCx, rectCz, rectW, rectD, 5.0f, "#ff2222");
            BroadcastChatAll("[Tử Quang Các]", $"Cơ quan sẽ phát nổ ở bên {(rightSide ? "PHẢI" : "TRÁI")} sau 5 giây — hãy chạy sang nửa sân an toàn!");
        }
        if (_dgMechanicTimer >= 30.0)
        {
            _dgMechanicTimer -= 30.0;
            _dgMechanicFlag = false;
            _dgMechanicCounter++;
            double splitX = 18976.0 / 64.0; // ranh giới VA (trái) / VC (phải)
            DamageDungeonPartyPct(0.99,
                filter: ps => rightSide ? ps.Entity.X >= splitX : ps.Entity.X < splitX,
                warnText: $"[Tử Quang Các] Cơ quan bên {(rightSide ? "PHẢI" : "TRÁI")} phát nổ (99% sinh lực) & triệu hồi 4 Tứ Đại Tiện Nhân!");
            // Chính xác JASS L100720-100723: 1 con ở mỗi vùng VB, Vn, V1, VX
            (double x, double z)[] rects = { (272.0, -192.0), (320.0, -192.0), (320.0, -160.0), (272.0, -160.0) };
            foreach (var (rx, rz) in rects)
                SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n06Q", rx, rz, 4.0, "drop_tqc_mob", "dg_add_");
        }
    }

    // Tử Quang Các Ải 5: vòng cảnh báo phạm vi 5.5m quanh Tiệt Hoành Thú để người chơi dẫn Boss lại gần Cơ Quan
    private void TickTqcAi5TietHoanh(double dt)
    {
        if (ActiveDungeon == null || !_dgMechanicFlag) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer < 3.0) return;
        _dgMechanicTimer -= 3.0;
        var boss = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_") && kv.Value.entity.IsAlive).Select(kv => kv.Value.entity).FirstOrDefault();
        if (boss != null)
            BroadcastDungeonTelegraph("circle", (float)boss.X, (float)boss.Z, (float)(350.0 / 64.0), (float)(350.0 / 64.0), 2.8f, "#ffaa00");
    }

    // Nhất Phẩm Đường Ải 4 (JASS L97673): Thác Bạc Hoằng (n0DH) bật Thiên Môn Thuẫn phản đòn 100% sát thương trong 5 phút đầu
    private void ApplyBossDamageReflectIfActive(CombatEntity? attacker, CombatEntity victim, double dealtDamage)
    {
        if (attacker == null || dealtDamage <= 0 || !attacker.IsAlive || attacker.Invulnerable || attacker.Team != 0) return;
        if (ActiveDungeon == null || ActiveDungeon.IsCompleted || ActiveDungeon.IsFailed) return;
        if (ActiveDungeon.CurrentStage?.MechanicType != "npd_ai4_phan_don") return;
        if (_npdShieldBroken || victim.UnitTypeId != "n0DH" || _dgStageElapsed >= 300.0) return;

        attacker.CurrentHp = Math.Max(0, attacker.CurrentHp - dealtDamage);
        EmitCombatVfx("reflect", (float)attacker.X, (float)attacker.Z, (float)dealtDamage, false);
    }

    // Tây Hạ Nhất Phẩm Đường Ải 4: Thác Bạc Hoằng có Thiên Môn Thuẫn (300s) — hiện vòng cảnh báo vàng quanh Boss
    private void TickNpdAi4PhanDon(double dt)
    {
        if (_npdShieldBroken || ActiveDungeon == null || _dgStageElapsed >= 300.0) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer < 4.0) return;
        _dgMechanicTimer -= 4.0;
        var boss = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_") && kv.Value.entity.IsAlive).Select(kv => kv.Value.entity).FirstOrDefault();
        if (boss != null)
            BroadcastDungeonTelegraph("circle", (float)boss.X, (float)boss.Z, 4.0f, 4.0f, 3.6f, "#ffdd22");
    }

    // Tử Quang Các Ải 6 (L100749-100787): mỗi 10s so sánh %HP Hỏa Vũ & Lưu Quang
    private void TickTqcAi6HoaVu(double dt)
    {
        if (ActiveDungeon == null || ActiveDungeon.RemainingBosses <= 0) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer < 10.0) return;
        _dgMechanicTimer -= 10.0;

        var alive = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_") && kv.Value.entity.IsAlive).Select(kv => kv.Value.entity).ToList();
        if (alive.Count == 1)
        {
            DamageDungeonPartyPct(0.90, warnText: "[Tử Quang Các] Một trong 2 Boss đã chết — Hỏa Vũ/Lưu Quang phản chấn 90% sinh lực!");
        }
        else if (alive.Count >= 2)
        {
            double p1 = alive[0].CurrentHp / Math.Max(1.0, alive[0].GetEffectiveStats().MaxHp);
            double p2 = alive[1].CurrentHp / Math.Max(1.0, alive[1].GetEffectiveStats().MaxHp);
            double dmgPct = Math.Clamp(Math.Abs(p1 - p2) + 0.10, 0.10, 0.99);
            DamageDungeonPartyPct(dmgPct, warnText: $"[Tử Quang Các] Chênh lệch sinh lực Hỏa Vũ/Lưu Quang gây {(int)Math.Round(dmgPct * 100)}% sát thương!");
        }
    }

    // Tàng Kiếm Ải 7 (L96201-96228, L96290-96307): mỗi 90s gọi 9 Kiếm Hồn (tồn tại 30s), đổi ngũ hành sau 180s
    private void TickTangKiemKiemMa(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon == null || ActiveDungeon.RemainingBosses <= 0) return;
        _dgMechanicTimer += dt;
        _dgSubTimer += dt;
        if (_dgMechanicTimer >= 90.0)
        {
            _dgMechanicTimer -= 90.0;
            double cx = stg.MobCenterX ?? stg.BossSpawnX ?? ActiveDungeon.Def.EntryX;
            double cz = stg.MobCenterZ ?? stg.BossSpawnZ ?? ActiveDungeon.Def.EntryZ;
            for (int i = 0; i < 9; i++)
            {
                string id = SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n05R", cx, cz, 10.0, "drop_tk_mob", "dg_add_");
                _dgTimedMobs.Add((id, _dgStageElapsed + 30.0));
            }
            BroadcastChatAll("[Tàng Kiếm]", "Cửu Tuyệt Kiếm Ma triệu hồi 9 Kiếm Hồn (tồn tại 30 giây)!");
        }
        if (!_dgMechanicFlag && _dgSubTimer >= 180.0)
        {
            _dgMechanicFlag = true;
            var boss = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_") && kv.Value.entity.IsAlive).Select(kv => kv.Value.entity).FirstOrDefault();
            if (boss != null)
            {
                ElementType[] elems = { ElementType.Kim, ElementType.Moc, ElementType.Thuy, ElementType.Hoa, ElementType.Tho };
                boss.BaseStats.Element = elems[_rng.Next(elems.Length)];
                boss.BaseStats.GiamStNgoaiPct = Math.Max(0, boss.BaseStats.GiamStNgoaiPct - 0.50);
                boss.BaseStats.GiamStNoiPct = Math.Max(0, boss.BaseStats.GiamStNoiPct - 0.50);
                BroadcastChatAll("[Tàng Kiếm]", $"Cửu Tuyệt Kiếm Ma đã mất thuộc tính Âm và đổi ngũ hành sang hệ {boss.BaseStats.Element}!");
            }
        }
    }

    // Thiên Môn Trận Ải 2 (L98968-99000): 2 Pháo Đài rút 15% sinh lực mỗi 3s cho đến khi bị phá hủy
    private void TickTmtAi2PhaoDai(double dt)
    {
        if (ActiveDungeon == null) return;
        int aliveTowers = Mobs.Count(kv => kv.Key.StartsWith("dg_add_tower_") && kv.Value.entity.IsAlive);
        if (aliveTowers <= 0) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer >= 3.0)
        {
            _dgMechanicTimer -= 3.0;
            DamageDungeonPartyPct(0.15);
        }
    }

    // Thiên Môn Trận Ải 3 (L99001-99039, L99148-99151): 4 vòng Bát Quái Cơ Quan (n0C3) di chuyển dọc 2 hành lang VT & Vh,
    // chạm vào trong bán kính 150/64 (2.34m) lập tức bị đẩy về VZ (-418.0, -232.2); tự biến mất khi phá xong 2 Tế Đàn!
    private void TickTmtAi3CoQuan(double dt)
    {
        if (ActiveDungeon == null || _dgRoamingTraps.Count == 0) return;
        if (ActiveDungeon.BossSpawned)
        {
            foreach (var tr in _dgRoamingTraps) Mobs.Remove(tr.MobId);
            _dgRoamingTraps.Clear();
            return;
        }

        const double speed = 300.0 / 64.0;
        const double hitRadius = 150.0 / 64.0;
        foreach (var tr in _dgRoamingTraps)
        {
            if (!Mobs.TryGetValue(tr.MobId, out var entry)) continue;
            var ent = entry.entity;
            tr.RetargetTimer -= dt;
            if (tr.RetargetTimer <= 0 || double.Hypot(tr.TargetX - ent.X, tr.TargetZ - ent.Z) < 0.8)
            {
                tr.RetargetTimer = 5.0;
                tr.TargetX = tr.MinX + _rng.NextDouble() * (tr.MaxX - tr.MinX);
                tr.TargetZ = tr.MinZ + _rng.NextDouble() * (tr.MaxZ - tr.MinZ);
            }
            double dx = tr.TargetX - ent.X, dz = tr.TargetZ - ent.Z;
            double d = double.Hypot(dx, dz);
            if (d > 0.05)
            {
                double step = Math.Min(d, speed * dt);
                ent.X += (dx / d) * step;
                ent.Z += (dz / d) * step;
                ent.HomeX = ent.X;
                ent.HomeZ = ent.Z;
            }
            tr.TelegraphTimer -= dt;
            if (tr.TelegraphTimer <= 0)
            {
                tr.TelegraphTimer = 1.6;
                BroadcastDungeonTelegraph("circle", (float)ent.X, (float)ent.Z, (float)hitRadius, (float)hitRadius, 1.5f, "#cc33ff");
            }
            foreach (var ps in Sessions.Values)
            {
                if (ps.ZoneId != ActiveDungeonZoneId || !ps.Entity.IsAlive) continue;
                if (double.Hypot(ps.Entity.X - ent.X, ps.Entity.Z - ent.Z) <= hitRadius)
                {
                    var (rx, rz) = ResolveWalkablePos(-418.0, -232.2);
                    MoveSessionTo(ps, ActiveDungeonZoneId, rx, rz, "Chạm vào Cơ Quan Pháp Trận!");
                    SendSystemMsgToPeer(ps.PeerId, "[Thiên Môn Trận] Chạm vào Cơ Quan Pháp Trận — bị đẩy trở về!");
                }
            }
        }
    }

    // Tàng Kiếm Sơn Trang Ải 6 (war3map.readable.j L96427-96444, L97001-97038, L97197-97218):
    // 8 điểm đích SLa[0..7] (SZ, SU, Sy, Sh, ST, S5, SQ, Sj) và 9 vòng dịch chuyển phát sáng (Se, Ss, VD, VV, V6, Vz, VS, V7, V8)
    private static readonly (double x, double z)[] TkMazeTargets =
    {
        (332.25, -245.0), // 0: SZ
        (281.75, -245.5), // 1: SU
        (280.25, -311.0), // 2: Sy
        (332.25, -310.0), // 3: Sh
        (318.25, -295.5), // 4: ST (lõi mê cung)
        (265.25, -296.5), // 5: S5
        (254.25, -260.5), // 6: SQ (Sứ Giả Tàng Kiếm)
        (304.25, -260.0), // 7: Sj
    };

    // mode: 0 = random SLa[0..3] (sQ2d), 1 = fixed SLa[3] Sh (nEiwm), 2 = fixed SLa[4] ST (fZhpp), 3 = random SLa[4..7] (hJd5r)
    private static readonly (double x, double z, int mode)[] TkMazePortals =
    {
        (333.25, -273.25, 0), // Se -> random 0..3
        (292.75, -246.75, 0), // Ss -> random 0..3
        (239.75, -283.25, 0), // VD -> random 0..3
        (332.75, -285.25, 0), // VV -> random 0..3
        (239.25, -272.75, 1), // V6 -> fixed Sh (3)
        (292.25, -312.25, 2), // Vz -> fixed ST (4) (đường vào lõi mê cung)
        (254.25, -299.75, 3), // VS -> random 4..7
        (305.75, -297.75, 3), // V7 -> random 4..7
        (318.25, -259.25, 3), // V8 -> random 4..7
    };

    private void TickTangKiemTuTrucLam(double dt)
    {
        if (ActiveDungeon == null) return;
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer >= 4.0)
        {
            _dgMechanicTimer -= 4.0;
            BroadcastDungeonTelegraph("circle", 254.25f, -260.5f, 3.2f, 3.2f, 4.0f, "#33dd77");
            foreach (var p in TkMazePortals)
                BroadcastDungeonTelegraph("circle", (float)p.x, (float)p.z, 1.8f, 1.8f, 4.0f, "#33ccff");
        }

        foreach (var ps in Sessions.Values.Where(p => p.ZoneId == ActiveDungeonZoneId && p.Entity.IsAlive))
        {
            if (_dgPortalCooldowns.TryGetValue(ps.PeerId, out double cdUntil) && _dgStageElapsed < cdUntil) continue;
            foreach (var portal in TkMazePortals)
            {
                double dx = ps.Entity.X - portal.x;
                double dz = ps.Entity.Z - portal.z;
                if (dx * dx + dz * dz <= 1.8 * 1.8)
                {
                    int targetIdx = portal.mode switch
                    {
                        0 => _rng.Next(0, 4), // sQ2d: SLa[1..4]
                        1 => 3,               // nEiwm: SLa[4] (Sh)
                        2 => 4,               // fZhpp: SLa[5] (ST)
                        _ => _rng.Next(4, 8), // hJd5r: SLa[5..8]
                    };
                    var dest = TkMazeTargets[targetIdx];
                    var (rx, rz) = ResolveWalkablePos(dest.x, dest.z);
                    _dgPortalCooldowns[ps.PeerId] = _dgStageElapsed + 1.5;
                    MoveSessionTo(ps, ActiveDungeonZoneId, rx, rz, "");
                    break;
                }
            }
        }
    }

    // Thư Viện Thạch Cổ Ải 2 (war3map.readable.j L99914-99941, L100409-100446):
    // Hộ tống Vô Ưu Thư Sinh (n07S) từ zK (121.75,-399.0) theo đường lát đá qua zH -> z2 -> zi -> zA -> zg -> zl -> zF -> zc -> đích zC (56.0,-458.5).
    // Qua 7 điểm phục kích zH, z2, zi, zg, zl, zF, zc -> mỗi điểm sinh 5 Mật Thám (n07I) vây đánh.
    // Vô Ưu Thư Sinh chết -> thất bại; đến zC an toàn -> gọi Boss Đông Quách Dật Trần (n07O) tại zE (62.75,-447.0).
    private static readonly (double x, double z, int ambushIndex)[] TvtcEscortWaypoints =
    {
        (124.0, -427.5, 0), // zH (phục kích 1)
        (125.5, -438.0, 1), // z2 (phục kích 2)
        (123.5, -449.0, 2), // zi (phục kích 3)
        (122.75, -459.0, -1), // zA (góc rẽ VOd=true)
        (112.0, -455.5, 3), // zg (phục kích 4)
        (100.0, -456.5, 4), // zl (phục kích 5)
        (88.0, -454.0, 5),  // zF (phục kích 6)
        (74.5, -449.0, 6),  // zc (phục kích 7)
        (56.0, -458.5, -1), // zC (đích đến Tri Lễ Các)
    };

    private void TickTvtcAi2HoTong(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon == null || ActiveDungeon.BossSpawned || _dgEscortEntity == null) return;
        var esc = _dgEscortEntity;
        esc.Tick(dt);

        if (!esc.IsAlive)
        {
            _dgEscortEntity = null;
            ActiveDungeon.FailByWipe();
            FailDungeon("Vô Ưu Thư Sinh bị sát hại, vượt ải thất bại!");
            return;
        }

        // Vòng xanh báo đích đến Tri Lễ Các (zC) mỗi 4s
        _dgEscortTelegraphTimer -= dt;
        if (_dgEscortTelegraphTimer <= 0)
        {
            _dgEscortTelegraphTimer = 4.0;
            BroadcastDungeonTelegraph("circle", 56.0f, -458.5f, 3.5f, 3.5f, 4.0f, "#33dd77");
        }

        // Chờ 5s đầu cho tổ đội chuẩn bị trước khi khởi hành
        if (_dgStageElapsed < 5.0)
        {
            esc.AnimState = "Stand";
            return;
        }

        int wpIdx = Math.Clamp(_dgMechanicCounter, 0, TvtcEscortWaypoints.Length - 1);
        var wp = TvtcEscortWaypoints[wpIdx];
        double dx = wp.x - esc.X;
        double dz = wp.z - esc.Z;
        double dist = Math.Sqrt(dx * dx + dz * dz);

        if (dist <= 2.2)
        {
            // Kích hoạt phục kích nếu là 1 trong 7 điểm phục kích JASS
            if (wp.ambushIndex >= 0 && !_dgEscortAmbushes[wp.ambushIndex])
            {
                _dgEscortAmbushes[wp.ambushIndex] = true;
                for (int k = 1; k <= 5; k++)
                {
                    double rad = k * 72.0 * Math.PI / 180.0;
                    double sx = esc.X + 2.34 * Math.Cos(rad);
                    double sz = esc.Z + 2.34 * Math.Sin(rad);
                    SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n07I", sx, sz, 0.5, "drop_tvtc_mob", "dg_add_");
                }
                BroadcastChatAll("[Thư Viện Thạch Cổ]", $"Mật Thám phục kích Vô Ưu Thư Sinh! (Đợt {wp.ambushIndex + 1}/7)");
            }

            _dgMechanicCounter++;
            if (_dgMechanicCounter >= TvtcEscortWaypoints.Length)
            {
                // Đến Tri Lễ Các (zC) an toàn! (xKg8 L100409-100419)
                _dgEscortEntity = null;
                BroadcastChatAll("[Thư Viện Thạch Cổ]", "Vô Ưu Thư Sinh đã đến nơi an toàn. Thủ lĩnh Tri Lễ Các Đông Quách Dật Trần xuất hiện!");
                ActiveDungeon.RecordWaveMobKilled();
                SpawnCurrentDungeonStageBoss(ActiveDungeonZoneId);
                return;
            }
        }
        else
        {
            // Đi theo A* tới điểm lộ trình (tính lại khi đổi điểm hoặc mỗi 1s) để không xuyên tường.
            double gx = wp.x, gz = wp.z;
            if (Pathing != null)
            {
                _dgEscortRepathTimer -= dt;
                if (_dgEscortPathWp != wpIdx || _dgEscortRepathTimer <= 0)
                {
                    _dgEscortPathWp = wpIdx;
                    _dgEscortRepathTimer = 1.0;
                    _dgEscortPath.Clear();
                    foreach (var pt in Pathfinder.FindPath(Pathing, esc.X, esc.Z, wp.x, wp.z, maxExpandedNodes: 6000))
                        _dgEscortPath.Enqueue(pt);
                }
                while (_dgEscortPath.Count > 1 && double.Hypot(_dgEscortPath.Peek().x - esc.X, _dgEscortPath.Peek().z - esc.Z) < 0.3)
                    _dgEscortPath.Dequeue();
                // Hết đường mà chưa tới bán kính 2.2m của điểm lộ trình (điểm nằm trong tường): đi thẳng như lộ trình gốc.
                if (_dgEscortPath.Count > 0 && double.Hypot(_dgEscortPath.Peek().x - esc.X, _dgEscortPath.Peek().z - esc.Z) >= 0.3)
                    (gx, gz) = _dgEscortPath.Peek();
            }
            double gdx = gx - esc.X, gdz = gz - esc.Z;
            double gdist = Math.Max(1e-4, double.Hypot(gdx, gdz));
            double step = Math.Min(gdist, 2.2 * dt); // tốc độ hộ tống vừa phải (~120-140 WC3)
            double nx = esc.X + (gdx / gdist) * step;
            double nz = esc.Z + (gdz / gdist) * step;
            // Trượt theo tường như unit khác; nếu bị chặn hẳn vẫn đi tiếp để không kẹt màn.
            if (Pathing != null && Pathing.TryResolveStep(esc.X, esc.Z, nx, nz, PathingMap.DefaultActorRadius, out double rx, out double rz)
                && double.Hypot(rx - esc.X, rz - esc.Z) > step * 0.3)
            {
                nx = rx;
                nz = rz;
            }
            esc.FaceTowards(nx, nz);
            esc.X = nx;
            esc.Z = nz;
            esc.AnimState = "Walk";
        }
    }

    // Thư Viện Thạch Cổ Ải 4 (L99942-99972): mỗi 6s gọi 1 Ngự Hồn Thạch (tổng 15 viên gồm 1 viên lúc đầu), >3 viên cùng lúc -> thất bại
    private void TickTvtcAi4NguHonThach(double dt, DungeonStageDef stg)
    {
        if (ActiveDungeon == null || ActiveDungeon.BossSpawned) return;
        if (_dgMechanicCounter == 0) _dgMechanicCounter = 1; // 1 viên đã sinh ngay đầu ải
        _dgMechanicTimer += dt;
        if (_dgMechanicTimer < 6.0) return;
        _dgMechanicTimer -= 6.0;

        if (_dgMechanicCounter < 15)
        {
            _dgMechanicCounter++;
            double cx = stg.MobCenterX ?? ActiveDungeon.Def.EntryX;
            double cz = stg.MobCenterZ ?? ActiveDungeon.Def.EntryZ;
            SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n07K", cx, cz, stg.MobSpreadRadius, "drop_tvtc_mob", "dg_mob_");
            int alive = CountAliveDungeonMobs("dg_mob_");
            if (alive > 3)
            {
                ActiveDungeon.FailByWipe();
                FailDungeon("Số lượng Ngự Hồn Thạch vượt quá 3, vượt ải thất bại!");
            }
        }
    }

    // Thiết lập các đối tượng bổ sung ngay đầu ải theo cơ chế JASS
    private void InitDungeonStageMechanics(string zoneId, DungeonStageDef stg)
    {
        double cx = stg.MobCenterX ?? stg.BossSpawnX ?? ActiveDungeon!.Def.EntryX;
        double cz = stg.MobCenterZ ?? stg.BossSpawnZ ?? ActiveDungeon!.Def.EntryZ;
        switch (stg.MechanicType)
        {
            case "tang_kiem_lu_huong":
                // Chính xác JASS L96386-96393: 32 Tàng Kiếm Đệ Tử = 4 con trên mỗi 8 đảo đá Sw, S0, Sb, SN, Sp, Sf, SW, Su (không bao giờ rơi xuống nước!)
                (double x, double z)[] tkIslands =
                {
                    (317.2, -394.8), (317.2, -453.2), (243.2, -454.2), (243.2, -395.2),
                    (280.0, -424.8), (279.8, -456.8), (317.2, -424.8), (242.8, -424.8)
                };
                foreach (var (ix, iz) in tkIslands)
                    for (int i = 0; i < 4; i++)
                        SpawnSingleDungeonMob(zoneId, stg, "n05P", ix, iz, 4.0, "drop_tk_mob", "dg_add_");
                break;

            case "tang_kiem_tu_truc_lam":
                // Chính xác JASS L96427-96444: Tử Trúc Lâm — 9 vòng dịch chuyển mê cung + Sứ Giả Tàng Kiếm ở cuối mê cung (SQ: 254.25, -260.5)
                ActiveDungeon!.MarkStageClearedPendingAdvance();
                var (sgx, sgz) = ResolveWalkablePos(254.25, -260.5);
                BroadcastDungeonStageNpc(true, (float)sgx, (float)sgz, "Sứ Giả Tàng Kiếm [Qua Ải 7]");
                BroadcastDungeonTelegraph("circle", (float)sgx, (float)sgz, 3.2f, 3.2f, 4.0f, "#33dd77");
                foreach (var p in TkMazePortals)
                    BroadcastDungeonTelegraph("circle", (float)p.x, (float)p.z, 1.8f, 1.8f, 4.0f, "#33ccff");
                BroadcastChatAll("[Tàng Kiếm]", "Tổ đội tiến vào Tử Trúc Lâm! Hãy đi qua các vòng dịch chuyển mê cung tìm Sứ Giả Tàng Kiếm để sang Kiếm Chủng.");
                break;

            case "tmt_ai1_tu_mon":
                // Chính xác JASS L99345-99369: 32 Liêu Sĩ Binh = 8 con ở mỗi vùng Va, Vr, Vv, VP + 1 Trận Nhãn ngẫu nhiên
                _dgMechanicTargetIndex = _rng.Next(0, 4);
                string[] gateNames = { "Cảnh Môn", "Diệt Môn", "Sinh Môn", "Tử Môn" };
                BroadcastChatAll("[Thiên Môn Trận]", $"Trận nhãn {gateNames[_dgMechanicTargetIndex]} phải được phá hủy sau cùng!");
                (double x, double z)[] tmtS1Rects = { (-389.2, -169.5), (-388.8, -199.5), (-449.2, -202.0), (-449.8, -171.0) };
                foreach (var (rx, rz) in tmtS1Rects)
                    for (int i = 0; i < 8; i++)
                        SpawnSingleDungeonMob(zoneId, stg, "n076", rx, rz, 5.0, "drop_tmt_mob", "dg_add_");
                break;

            case "tmt_ai2_phao_dai":
                // 2 Thiên Môn Trận Pháo Đài (L99100-99105)
                SpawnSingleDungeonMob(zoneId, stg, "n07E", -24880.0 / 64.0, -14848.0 / 64.0, 0.5, "drop_tmt_mob", "dg_add_tower_");
                SpawnSingleDungeonMob(zoneId, stg, "n07E", -28688.0 / 64.0, -14912.0 / 64.0, 0.5, "drop_tmt_mob", "dg_add_tower_");
                break;

            case "tmt_ai3_te_dan":
                // Chính xác JASS L99127-99128: 20 Liêu Tiễn Thủ ở Vh + 20 ở VT
                for (int i = 0; i < 20; i++)
                    SpawnSingleDungeonMob(zoneId, stg, "n078", -380.2, -279.8, 6.0, "drop_tmt_mob", "dg_add_");
                for (int i = 0; i < 20; i++)
                    SpawnSingleDungeonMob(zoneId, stg, "n078", -453.5, -279.0, 6.0, "drop_tmt_mob", "dg_add_");
                // Chính xác JASS L99148-99151: 4 vòng Bát Quái Cơ Quan (n0C3) di chuyển lên xuống — 2 ở VT (trái), 2 ở Vh (phải)
                (double minX, double maxX, double minZ, double maxZ)[] corridors =
                {
                    (-460.0, -447.0, -310.5, -247.5),
                    (-460.0, -447.0, -310.5, -247.5),
                    (-386.5, -374.0, -310.0, -249.5),
                    (-386.5, -374.0, -310.0, -249.5),
                };
                for (int t = 0; t < corridors.Length; t++)
                {
                    var c = corridors[t];
                    double sx = (c.minX + c.maxX) * 0.5;
                    double sz = c.minZ + (t % 2 == 0 ? 0.3 : 0.7) * (c.maxZ - c.minZ);
                    string tid = SpawnSingleDungeonMob(zoneId, stg, "n0C3", sx, sz, 0.5, "drop_tmt_mob", "dg_add_trap_");
                    if (Mobs.TryGetValue(tid, out var trEntry))
                    {
                        trEntry.entity.Invulnerable = true;
                        trEntry.entity.BaseStats.TocChay = 0; // tự điều khiển quỹ đạo bởi TickTmtAi3CoQuan
                        trEntry.entity.BaseStats.NgoaiCong = 0;
                    }
                    _dgRoamingTraps.Add(new RoamingTrapState
                    {
                        MobId = tid, MinX = c.minX, MaxX = c.maxX, MinZ = c.minZ, MaxZ = c.maxZ,
                        TargetX = sx, TargetZ = c.minZ + (t % 2 == 0 ? 0.75 : 0.25) * (c.maxZ - c.minZ),
                        RetargetTimer = 5.0, TelegraphTimer = 0.1
                    });
                }
                break;

            case "tvtc_ai2_ho_tong":
                // Chính xác JASS L99936-99941: Triệu hồi Vô Ưu Thư Sinh (n07S, 3.000.000 HP, 90 giáp) tại zK (121.75, -399.0)
                var (ex, ez) = ResolveWalkablePos(121.75, -399.0);
                _dgEscortPath.Clear();
                _dgEscortPathWp = -1;
                _dgEscortEntity = new CombatEntity
                {
                    Id = "escort_n07S",
                    UnitTypeId = "n07S",
                    Name = "Vô Ưu Thư Sinh",
                    Team = 0,
                    Level = 140,
                    X = ex,
                    Z = ez,
                    HomeX = ex,
                    HomeZ = ez,
                    BaseStats = new CombatStats
                    {
                        MaxHp = 3_000_000,
                        NgoaiPhong = 90,
                        NoiPhong = 90,
                        TocChay = 120
                    }
                };
                _dgEscortEntity.CurrentHp = 3_000_000;
                _dgEscortTelegraphTimer = 0.2;
                BroadcastChatAll("[Thư Viện Thạch Cổ]", "Hộ tống Vô Ưu Thư Sinh đi đến Tri Lễ Các (vòng xanh phía Tây Bắc)!");
                break;

            case "tqc_ai5_tiet_hoanh":
                // Tiệt Hoành Thú bất hoại (+99999 phòng thủ) cho đến khi HP <= 30% (L100832-100837)
                var boss = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_")).Select(kv => kv.Value.entity).FirstOrDefault();
                if (boss != null)
                {
                    boss.BaseStats.NgoaiPhong += 99999;
                    boss.BaseStats.NoiPhong += 99999;
                    _dgMechanicFlag = true; // còn bất hoại
                }
                break;
        }
    }

    // Xử lý khi 1 quái/vật thể phụ bản bị tiêu diệt (trả về true nếu đã xử lý hoàn tất thay cho luồng mặc định)
    private bool HandleDungeonMobDeathMechanic(CombatEntity mob, PlayerSession killer, DungeonStageDef stg)
    {
        if (ActiveDungeon == null) return false;

        // Mật Thất Sư Môn: cộng điểm Mộc Nhân chuẩn JASS (1/2/3/4/5) + hoàn thành ngay nhiệm vụ Sư Môn
        if (stg.MechanicType == "mat_that_moc_nhan")
        {
            int pts = mob.UnitTypeId switch
            {
                "n0A2" => 1,
                "n0A3" => 2,
                "n0A4" => 3,
                "n0A5" => 4,
                "n0A6" => 5,
                _ => 1
            };
            killer.Progression.AddPoint("moc_nhan", pts);
            SendSystemMsgToPeer(killer.PeerId, $"Bạn đã đánh bại {mob.Name}, nhận được +{pts} tích lũy Mộc Nhân (hiện có {killer.Progression.MocNhanPoints}).");
            // zXb → zX0: đòn kết liễu đầu tiên hoàn thành ngay nhiệm vụ Sư Môn
            var done = SuMonRules.CompleteInMatThat(BuildRepeatableEnv(killer));
            if (done.Ok) SendSystemMsgToPeer(killer.PeerId, done.Message);
        }

        // Tàng Kiếm Ải 5: mỗi Ngũ Hành Du Long Kiếm (n060) phá hủy gọi 5 Ngũ Hành Thủ Vệ (n05Q)
        if (stg.MechanicType == "tang_kiem_ngu_hanh" && mob.UnitTypeId == "n060")
        {
            for (int i = 0; i < 5; i++)
                SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n05Q", mob.X, mob.Z, 4.0, "drop_tk_mob", "dg_add_");
            BroadcastChatAll("[Tàng Kiếm]", "Rút Ngũ Hành Du Long Kiếm — 5 Ngũ Hành Thủ Vệ xuất hiện!");
        }

        // Thiên Môn Trận Ải 1: phá nhầm Trận Nhãn trước khi 3 cửa kia vỡ -> hồi sinh Trận Nhãn +30% HP & hồi đầy các cửa khác
        if (stg.MechanicType == "tmt_ai1_tu_mon" && mob.Id.StartsWith("dg_mob_"))
        {
            string targetSuffix = $"_{_dgMechanicTargetIndex}";
            if (mob.Id.EndsWith(targetSuffix) && ActiveDungeon.RemainingWaveMobs > 1)
            {
                BroadcastChatAll("[Thiên Môn Trận]", "Phá hủy trúng trận nhãn, tự động hồi phục và tăng thêm 30% sinh lực!");
                double newHp = mob.GetEffectiveStats().MaxHp * 1.3;
                foreach (var kv in Mobs)
                {
                    if (kv.Key.StartsWith("dg_mob_") && kv.Value.entity.IsAlive)
                    {
                        kv.Value.entity.BaseStats.MaxHp = Math.Max(kv.Value.entity.BaseStats.MaxHp, newHp);
                        kv.Value.entity.CurrentHp = kv.Value.entity.BaseStats.MaxHp;
                    }
                }
                var respawnedId = SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, mob.UnitTypeId, mob.HomeX, mob.HomeZ, 0.5, "drop_tmt_mob", "dg_mob_", fixedSuffix: _dgMechanicTargetIndex);
                if (Mobs.TryGetValue(respawnedId, out var entry))
                {
                    entry.entity.BaseStats.MaxHp = newHp;
                    entry.entity.CurrentHp = newHp;
                }
                return true; // KHÔNG trừ RemainingWaveMobs
            }
        }

        // Tử Quang Các Ải 5: phá Cơ Quan (n06R) trong phạm vi 350/64 (~5.5m) của Tiệt Hoành Thú -> giảm 7% max HP
        if (stg.MechanicType == "tqc_ai5_tiet_hoanh" && mob.UnitTypeId == "n06R")
        {
            var boss = Mobs.Where(kv => kv.Key.StartsWith("dg_boss_") && kv.Value.entity.IsAlive).Select(kv => kv.Value.entity).FirstOrDefault();
            if (boss != null && _dgMechanicFlag)
            {
                double dist = double.Hypot(mob.X - boss.X, mob.Z - boss.Z);
                if (dist <= 350.0 / 64.0)
                {
                    double maxHp = boss.GetEffectiveStats().MaxHp;
                    boss.CurrentHp = Math.Max(1.0, boss.CurrentHp - maxHp * 0.07);
                    BroadcastChatAll("[Tử Quang Các]", "Cơ quan bị phá hủy, sinh lực của Tiệt Hoành Thú giảm đi 7%!");
                    if (boss.CurrentHp / Math.Max(1.0, maxHp) <= 0.30)
                    {
                        _dgMechanicFlag = false;
                        boss.BaseStats.NgoaiPhong = Math.Max(0, boss.BaseStats.NgoaiPhong - 99999);
                        boss.BaseStats.NoiPhong = Math.Max(0, boss.BaseStats.NoiPhong - 99999);
                        BroadcastChatAll("[Tử Quang Các]", "Tiệt Hoành Thú đã mất đi khả năng bất hoại!");
                    }
                }
                else
                {
                    BroadcastChatAll("[Tử Quang Các]", "Khoảng cách Cơ Quan và Tiệt Hoành Thú quá xa!");
                }
                if (_dgMechanicFlag)
                {
                    // Chính xác JASS L100932-100934: sinh Cơ Quan kế tiếp ngẫu nhiên tại 1 trong 6 vùng VO3[1..6] (VB, VO, Vn, Vo, V1, VX)
                    (double x, double z)[] vo3 = { (272.0, -192.0), (296.0, -192.0), (320.0, -192.0), (296.0, -160.0), (320.0, -160.0), (272.0, -160.0) };
                    var pick = vo3[_rng.Next(vo3.Length)];
                    SpawnSingleDungeonMob(ActiveDungeonZoneId, stg, "n06R", pick.x, pick.z, 1.0, "drop_tqc_mob", "dg_add_");
                }
            }
            return true;
        }

        // Thư Viện Thạch Cổ Ải 1: 30% tỉ lệ nhặt 1 trong 4 Vò Rượu; đủ 4 vò mới gọi Tiêu Dao Thư Sinh
        if (stg.MechanicType == "tvtc_ai1_bon_vo_ruou" && mob.Id.StartsWith("dg_mob_"))
        {
            _dgPendingRespawns.Add((_dgStageElapsed + 5.0, "n07H", stg.MobCenterX ?? mob.HomeX, stg.MobCenterZ ?? mob.HomeZ, stg.MobSpreadRadius, "drop_tvtc_mob"));
            if (_rng.NextDouble() <= 0.30)
            {
                int w = _rng.Next(0, 4);
                bool wasNew = !_dgWineCollected[w];
                _dgWineCollected[w] = true;
                string[] wines = { "Nữ Nhi Hồng", "Tây Bắc Vọng", "Hạnh Hoa Thôn", "Thiên Đao Tửu" };
                int collected = _dgWineCollected.Count(x => x);
                BroadcastChatAll("[Thư Viện Thạch Cổ]", $"Tìm thấy {wines[w]}! Đã thu thập {collected}/4 Vò Rượu.");
                if (wasNew)
                {
                    bool triggerBoss = ActiveDungeon.RecordWaveMobKilled();
                    if (triggerBoss) SpawnCurrentDungeonStageBoss(ActiveDungeonZoneId);
                    PushAllPlayerStates();
                    OnPlayerStateChanged?.Invoke();
                }
            }
            return true;
        }

        // Thư Viện Thạch Cổ Ải 3 (JASS zCV L100021-100066): phá Bảo Rương Thần Bí (n07J) nhận ngẫu nhiên 1 trong 10 buff/debuff 5 phút
        if (stg.MechanicType == "tvtc_ai3_bao_ruong" && mob.UnitTypeId == "n07J")
        {
            int roll = _rng.Next(1, 11);
            (StatKey stat, double val, bool isDebuff, string desc) = roll switch
            {
                1 => (StatKey.ChinhXac, -500.0, true, "-500 chính xác"),
                2 => (StatKey.BaoKich, -60.0, true, "-60 bạo kích"),
                3 => (StatKey.StBaoKichPct, -0.30, true, "-30% sát thương bạo kích"),
                4 => (StatKey.TocDoXuatChieuPct, -0.20, true, "-20% tốc độ xuất chiêu"),
                5 => (StatKey.NeTranh, -500.0, true, "-500 né tránh"),
                6 => (StatKey.ChinhXac, 500.0, false, "+500 chính xác"),
                7 => (StatKey.BaoKich, 60.0, false, "+60 bạo kích"),
                8 => (StatKey.StBaoKichPct, 0.30, false, "+30% sát thương bạo kích"),
                9 => (StatKey.TocDoXuatChieuPct, 0.20, false, "+20% tốc độ xuất chiêu"),
                _ => (StatKey.NeTranh, 500.0, false, "+500 né tránh"),
            };
            killer.Entity.Buffs.Replace(new BuffDefinition
            {
                Id = $"tvtc_box_{roll}",
                Name = isDebuff ? $"Lời Nguyền Bảo Rương ({desc})" : $"Phúc Lợi Bảo Rương ({desc})",
                IsDebuff = isDebuff,
                Duration = 300.0,
                Modifiers = new List<StatModifier> { new StatModifier($"tvtc_box_{roll}", stat, val) }
            }, mob.Id);
            string verb = isDebuff ? "trúng phải trạng thái" : "nhận được trạng thái";
            SendSystemMsgToPeer(killer.PeerId, $"Phá vỡ Bảo Rương Thần Bí {verb} {desc} trong 5 phút!");
        }

        // Quỷ Môn Hồi Lang Đèn 1 (L125157-125174): đếm RIÊNG 100 Oán Linh (n0BM) và 100 Quỷ Môn Đao Binh (n0BN)
        if (stg.MechanicType == "quy_mon_huyet_lien" && mob.Id.StartsWith("dg_mob_"))
        {
            _dgPendingRespawns.Add((_dgStageElapsed + 10.0, mob.UnitTypeId, stg.MobCenterX ?? mob.HomeX, stg.MobCenterZ ?? mob.HomeZ, stg.MobSpreadRadius, "drop_qm_mob"));
            bool counted = false;
            if (mob.UnitTypeId == "n0BM" && _dgQmOanLinhKills < 100)
            {
                _dgQmOanLinhKills++;
                counted = true;
            }
            else if (mob.UnitTypeId == "n0BN" && _dgQmDaoBinhKills < 100)
            {
                _dgQmDaoBinhKills++;
                counted = true;
            }
            if (counted)
            {
                if (_dgQmOanLinhKills % 10 == 0 || _dgQmDaoBinhKills % 10 == 0 || (_dgQmOanLinhKills >= 98 && _dgQmDaoBinhKills >= 98))
                    BroadcastChatAll("[Quỷ Môn Hồi Lang]", $"Oán Linh: {_dgQmOanLinhKills}/100 • Quỷ Môn Đao Binh: {_dgQmDaoBinhKills}/100");
                bool triggerBoss = ActiveDungeon.RecordWaveMobKilled();
                if (triggerBoss) SpawnCurrentDungeonStageBoss(ActiveDungeonZoneId);
                PushAllPlayerStates();
                OnPlayerStateChanged?.Invoke();
            }
            return true;
        }

        return false;
    }

    private void SpawnStageChests(string zoneId, DungeonStageDef stg)
    {
        if (string.IsNullOrWhiteSpace(stg.ChestUnitId) || stg.ChestCount <= 0) return;
        double cx = stg.BossSpawnX ?? stg.MobCenterX ?? ActiveDungeon!.Def.EntryX;
        double cz = stg.BossSpawnZ ?? stg.MobCenterZ ?? ActiveDungeon!.Def.EntryZ;
        for (int i = 0; i < stg.ChestCount; i++)
        {
            SpawnSingleDungeonMob(zoneId, stg, stg.ChestUnitId, cx, cz, 5.0, stg.ChestDropTableId, "dg_chest_");
        }
        BroadcastChatAll("[Phụ Bản]", $"Đã xuất hiện {stg.ChestCount} Bảo Rương thưởng — hãy phá hủy để nhận vật phẩm!");
    }

    private string SpawnSingleDungeonMob(
        string zoneId, DungeonStageDef stg, string unitId, double cx, double cz,
        double spread, string dropTableId, string idPrefix, int? fixedSuffix = null)
    {
        double hellMul = ActiveDungeon!.Difficulty == DungeonDifficulty.Hell ? 2.5 : 1.0;
        MobCatalog.TryGetValue(unitId, out var cat);

        double ang = _rng.NextDouble() * Math.PI * 2.0;
        double r = spread * (0.25 + 0.75 * _rng.NextDouble());
        var (mx, mz) = ResolveStagePos(stg, cx + Math.Cos(ang) * r, cz + Math.Sin(ang) * r);

        bool isStaticProp = unitId is "n05Z" or "n060" or "n066" or "n06R"
            or "n07A" or "n07B" or "n07C" or "n07D" or "n07E" or "n07F" or "n07G"
            or "n07J" or "n07K" or "n090" or "n096" or "n0DK"
            or "n0A2" or "n0A3" or "n0A4" or "n0A5" or "n0A6";
        double gHp = (cat?.MaxHp > 0 ? cat.MaxHp : 4500) * hellMul;
        double gAtk = isStaticProp ? 0 : (cat?.Attack > 0 ? cat.Attack : 85) * (ActiveDungeon.Difficulty == DungeonDifficulty.Hell ? 1.5 : 1.0);
        double gMove = isStaticProp ? 0 : (cat?.MoveSpeed ?? 250);
        double gPhyDef = cat?.NgoaiPhong ?? 25;
        double gIntDef = cat?.NoiPhong ?? 25;

        // Tăng chỉ số quái theo từng ải chuẩn JASS:
        // - Thái Hư Huyễn Cảnh (zKK L97968-97972): HP/Thủ *(1 + 0.5*(ải-1)), Công *(1 + 0.35*(ải-1))
        // - Sát Thủ Đường (mwvm9 L95604-95606): Thủ +15*(ải-1), Công & HP tăng tiến theo ải
        if (ActiveDungeon.Def.Id == "thai_hu" && stg.StageIndex > 1)
        {
            double stageHpArmorMul = 1.0 + 0.5 * (stg.StageIndex - 1);
            double stageAtkMul = 1.0 + 0.35 * (stg.StageIndex - 1);
            gHp *= stageHpArmorMul;
            gPhyDef *= stageHpArmorMul;
            gIntDef *= stageHpArmorMul;
            gAtk *= stageAtkMul;
        }
        else if (ActiveDungeon.Def.Id == "sat_thu_duong" && stg.StageIndex > 1)
        {
            gHp *= 1.0 + 0.2 * (stg.StageIndex - 1);
            gPhyDef += 15.0 * (stg.StageIndex - 1);
            gIntDef += 15.0 * (stg.StageIndex - 1);
            gAtk += 50.0 * stg.StageIndex;
        }

        string mobId = fixedSuffix.HasValue
            ? $"{idPrefix}{ActiveDungeon.InstanceId}_{stg.StageIndex}_{fixedSuffix.Value}"
            : $"{idPrefix}{ActiveDungeon.InstanceId}_{stg.StageIndex}_{Guid.NewGuid().ToString("N")[..6]}";

        // Thuộc tính Âm (ZNqk / GH[6] trong war3map.readable.j L105651-105754): giảm 50% sát thương Ngoại & Nội
        bool isAmElement = unitId is "n07F" or "n0ED" or "n0EE";
        // Quái nội công: công gốc nằm ở phần nội, phần vật lý còn 10 (hhhs), như quái ngoài bản đồ.
        bool isInternal = cat?.IsInternalAttack == true && !isStaticProp;
        var ent = new CombatEntity
        {
            IsInternalAttack = isInternal,
            Id = mobId,
            Name = !string.IsNullOrWhiteSpace(cat?.Name) ? cat.Name : "Hộ Vệ Phụ Bản",
            UnitTypeId = unitId,
            IsBoss = false,
            Team = 1,
            Level = cat?.Level ?? ActiveDungeon.Def.ReqLevel,
            ChuyenSinh = Math.Max(cat?.ChuyenSinh ?? 0, ActiveDungeon.EffectiveChuyenSinh),
            X = mx,
            Z = mz,
            HomeX = mx,
            HomeZ = mz,
            CollisionRadius = cat?.CollisionRadius ?? 0.5,
            DropTableId = dropTableId,
            BaseStats = new CombatStats
            {
                MaxHp = gHp,
                NgoaiCong = isInternal ? 10 : gAtk,
                NoiKich = isInternal ? gAtk : 0,
                NgoaiPhong = gPhyDef,
                NoiPhong = gIntDef,
                GiamStNgoaiPct = isAmElement ? 0.50 : 0.0,
                GiamStNoiPct = isAmElement ? 0.50 : 0.0,
                BaseAttackCooldown = cat?.AttackCooldown > 0 ? cat.AttackCooldown : 1.35,
                TocChay = gMove
            }.WithJassMobStats(cat?.RawLevel ?? ActiveDungeon.Def.ReqLevel, Math.Max(cat?.ChuyenSinh ?? 0, ActiveDungeon.EffectiveChuyenSinh), false, scaled: true),
            CurrentHp = gHp
        };
        Mobs[ent.Id] = (ent, BuildMobAi(unitId), zoneId, 0.0);
        return mobId;
    }

    private void SpawnDungeonBossEntity(
        string zoneId, DungeonStageDef stg, string rawBossUnitId, string bossName, double fallbackHp,
        string dropTableId, double? spawnX, double? spawnZ, int bossIdx)
    {
        if (ActiveDungeon == null) return;
        double hellMul = ActiveDungeon.Difficulty == DungeonDifficulty.Hell ? 2.5 : 1.0;

        string bossUnitId = rawBossUnitId;
        if (!MobCatalog.ContainsKey(bossUnitId) && Content.Mobs.TryGetValue(bossUnitId, out var mDef) && !string.IsNullOrEmpty(mDef.RawUnitId))
            bossUnitId = mDef.RawUnitId;
        MobCatalog.TryGetValue(bossUnitId, out var bossCat);

        double rawBx = spawnX ?? stg.BossSpawnX ?? stg.MobCenterX ?? ((stg.PlayerSpawnX ?? ActiveDungeon.Def.EntryX) + 12.0);
        double rawBz = spawnZ ?? stg.BossSpawnZ ?? stg.MobCenterZ ?? (stg.PlayerSpawnZ ?? ActiveDungeon.Def.EntryZ);
        var (bx, bz) = ResolveStagePos(stg, rawBx, rawBz);

        double bossHp = (bossCat?.MaxHp > 0 ? bossCat.MaxHp : Math.Max(10000, fallbackHp)) * hellMul;
        double bossAtk = (bossCat?.Attack > 0 ? bossCat.Attack : 120 + stg.StageIndex * 45) * (ActiveDungeon.Difficulty == DungeonDifficulty.Hell ? 1.6 : 1.0);
        var boss = new CombatEntity
        {
            Id = $"dg_boss_{ActiveDungeon.InstanceId}_{stg.StageIndex}_{bossIdx}",
            Name = $"{bossName} [Boss Ải {stg.StageIndex}]",
            UnitTypeId = bossUnitId,
            IsBoss = true,
            Team = 1,
            Level = bossCat?.Level ?? (ActiveDungeon.Def.ReqLevel + stg.StageIndex * 5),
            ChuyenSinh = Math.Max(bossCat?.ChuyenSinh ?? 0, ActiveDungeon.EffectiveChuyenSinh),
            X = bx,
            Z = bz,
            HomeX = bx,
            HomeZ = bz,
            CollisionRadius = bossCat?.CollisionRadius ?? 0.5,
            DropTableId = dropTableId,
            BaseStats = new CombatStats
            {
                MaxHp = bossHp,
                NgoaiCong = bossCat?.IsInternalAttack == true ? 10 : bossAtk,
                NoiKich = bossCat?.IsInternalAttack == true ? bossAtk : 0,
                NgoaiPhong = bossCat?.NgoaiPhong ?? (40 + stg.StageIndex * 15),
                NoiPhong = bossCat?.NoiPhong ?? (40 + stg.StageIndex * 15),
                VoCuPct = bossCat?.VoCuPct ?? 0,
                GiamStNgoaiPct = bossUnitId == "n05X" ? 0.50 : 0.0, // Cửu Tuyệt Kiếm Ma khởi đầu mang hệ Âm (GH[6]) trong 3 phút đầu
                GiamStNoiPct = bossUnitId == "n05X" ? 0.50 : 0.0,
                BaseAttackCooldown = bossCat?.AttackCooldown > 0 ? bossCat.AttackCooldown : 1.35,
                TocChay = bossCat?.MoveSpeed ?? 280
            }.WithJassMobStats(bossCat?.RawLevel ?? 1, Math.Max(bossCat?.ChuyenSinh ?? 0, ActiveDungeon.EffectiveChuyenSinh), true, scaled: true,
                baseChuyenSinh: bossCat?.ChuyenSinh ?? 0),
            CurrentHp = bossHp
        };
        Mobs[boss.Id] = (boss, BuildMobAi(bossUnitId), zoneId, 0.0);
        BroadcastChatAll("[Phụ Bản]", $"[Boss] {bossName} đã xuất hiện tại {stg.Name}!");
    }
}
