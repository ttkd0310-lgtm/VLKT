using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Chế độ test kỹ năng chạy trên host: /test, /dummies, /castall, /reset. Mọi chiêu đi qua CombatWorld và phát sự kiện mạng như thật.</summary>
public partial class CoopNetworkManager
{
    /// <summary>Host phát khi cần chụp màn hình sau một chiêu (sectId, skillId).</summary>
    public event Action<string, string>? OnTestShot;
    /// <summary>Báo cáo từng dòng của /castall (cũng in ra console với tiền tố [CASTALL]).</summary>
    public event Action<string>? OnTestLog;

    private readonly List<string> _dummyIds = new();
    private CastAllRun? _castAll;
    public bool CastAllRunning => _castAll is { Done: false };
    public CastAllRun? LastCastAll => _castAll;

    public sealed class CastAllRun
    {
        public List<string> Sects = new();
        public int SectIdx, SkillIdx;
        public List<SkillDefinition> Queue = new();
        public double OriginX, OriginZ;
        public double Timer, WaitFor; public int ShotsTaken;
        public SkillCastResult? Current;
        public int Strikes, Hits;
        /// <summary>Số lần gọi được thú hoặc phong ấn được xác.</summary>
        public int PetOutcomes;
        public double Damage;
        public int Total, Passed;
        public HashSet<string> ExpectedCastIds = new();
        public List<string> Failures = new();
        public bool Done, Casting;
        public string ScreenshotSect = "";
    }

    /// <summary>Công cụ test: hạ ngay mọi quái phụ bản đang sống để thử luồng qua ải và bảng kết quả (lặp lại cho tới khi hoàn thành).</summary>
    private string ClearDungeonMobsForTest(PlayerSession s)
    {
        if (ActiveDungeon == null) return "Chưa ở trong phụ bản.";
        int n = 0;
        foreach (var m in Mobs.Values.Where(x => x.entity.Id.StartsWith("dg_") && x.entity.IsAlive).Select(x => x.entity).ToList())
        {
            m.CurrentHp = 0;
            HandleMobKilled(s, m);
            n++;
        }
        return $"Đã hạ {n} quái phụ bản.";
    }

    private bool TryHandleTestCommand(long peerId, PlayerSession s, string[] parts)
    {
        string cmd = parts[0].ToLowerInvariant();
        if (TryHandleDeathTestCommand(peerId, s, cmd)) return true;
        switch (cmd)
        {
            case "/test":
                if (parts.Length < 2) { TestSay(peerId, "Dùng: /test <phái> [nhánh]"); return true; }
                s.IsDebugTestMode = true; s.Entity.FreeCasting = true;
                TestSay(peerId, ActionSwitchSectDebug(peerId, parts[1].ToLowerInvariant(), parts.Length > 2 ? parts[2].ToLowerInvariant() : ""));
                SpawnDummies(s);
                return true;
            case "/dummies": TestSay(peerId, SpawnDummies(s)); return true;
            case "/stress":
                StartStress(s, parts.Length > 1 && double.TryParse(parts[1], out var secs) ? secs : 30);
                TestSay(peerId, "[stress] 4 người cùng dùng Trấn Phái liên tục.");
                return true;
            case "/reset": TestSay(peerId, ResetTest(s)); return true;
            case "/dg":
                if (!RequireTestMode(peerId, s)) return true;
                if (parts.Length < 2)
                {
                    var ids = Content.Dungeons.Values.OrderBy(d => d.ReqChuyenSinh).ThenBy(d => d.ReqLevel)
                        .Select(d => $"{d.Id} ({d.Name})");
                    TestSay(peerId, "Dùng: /dg <mã> [ải] [hell] hoặc /dg <ải> (nhảy ải trong phụ bản hiện tại). Danh sách: " + string.Join(", ", ids));
                    return true;
                }
                if (parts.Length == 2 && int.TryParse(parts[1], out int jumpStageNum))
                {
                    TestSay(peerId, ActionJumpDungeonStage(peerId, jumpStageNum - 1));
                    return true;
                }
                var dgId = parts[1].ToLowerInvariant();
                int dgStageIdx = 0;
                for (int i = 2; i < parts.Length; i++)
                {
                    if (int.TryParse(parts[i], out int stgNum) && stgNum > 0) dgStageIdx = stgNum - 1;
                }
                TestSay(peerId, ActionStartDungeon(peerId, dgId, startStageIndex: dgStageIdx));
                return true;
            case "/dgclear":
                if (!s.IsDebugTestMode) { TestSay(peerId, "Cần chế độ test (Test Nhanh) trước."); return true; }
                TestSay(peerId, ClearDungeonMobsForTest(s));
                return true;
            case "/castall":
                if (!s.IsDebugTestMode) { TestSay(peerId, "Cần chế độ test (/test <phái> [nhánh]) trước."); return true; }
                StartCastAll(s, ResolveCastAllTargets(parts.Length > 1 ? parts[1] : $"{s.Entity.SectId}:{s.Entity.Branch}"));
                TestSay(peerId, $"[castall] bắt đầu {_castAll!.Sects.Count} nhánh.");
                return true;
        }
        return false;
    }

    /// <summary>Chạy một dòng chat/lệnh như thể người chơi trên host gõ (dùng cho smoke test).</summary>
    public void HandleLocalChat(long peerId, string text) => HandleChatOrCommand(peerId, text);

    private void TestSay(long peerId, string msg)
    {
        GD.Print($"[CASTALL] {msg}");
        OnTestLog?.Invoke(msg);
        SendSystemMsgToPeer(peerId, msg);
    }

    private string SpawnDummies(PlayerSession s)
    {
        foreach (var id in _dummyIds) Mobs.Remove(id);
        _dummyIds.Clear();
        var dummyType = MobCatalog.FirstOrDefault(kv => kv.Value.IsStaticDummy).Key ?? "";
        // Cả 8 con nằm trong bán kính 7,81 m quanh hình nộm 1, để trận pháp nhắm con đó trúng đủ (trước đây con 2 và 3 cách 8 m, lọt ngoài 19 cm).
        var offsets = new (double dx, double dz)[] { (4, 0), (11, 0), (-3, 0), (0, 4), (0, -4), (4, 4), (8, -3), (7, 6) };
        for (int i = 0; i < offsets.Length; i++)
        {
            var id = $"dummy_{i}";
            var e = new CombatEntity
            {
                Id = id, Name = "Hình nộm " + (i + 1), UnitTypeId = dummyType, Team = 1, IsStaticDummy = true, Level = 100,
                X = s.Entity.X + offsets[i].dx, Z = s.Entity.Z + offsets[i].dz, HomeX = s.Entity.X + offsets[i].dx, HomeZ = s.Entity.Z + offsets[i].dz,
                RespawnSeconds = 5,
                BaseStats = new CombatStats { MaxHp = 1e12, NgoaiPhong = 0, NoiPhong = 0 }, CurrentHp = 1e12
            };
            Mobs[id] = (e, new MobAiController(), s.ZoneId, 0.0);
            _dummyIds.Add(id);
        }
        return $"Đã dựng {_dummyIds.Count} hình nộm quanh nhân vật.";
    }

    private string ResetTest(PlayerSession s)
    {
        EnsureCombatWorld();
        Combat!.ResetTransient();
        s.Entity.SkillCooldowns.Clear();
        s.Entity.Buffs.Dispel(false);
        var st = s.Entity.GetEffectiveStats();
        s.Entity.CurrentHp = st.MaxHp; s.Entity.CurrentMp = st.MaxMp;
        foreach (var id in _dummyIds)
            if (Mobs.TryGetValue(id, out var m)) { m.entity.Buffs.Dispel(false); m.entity.CurrentHp = m.entity.BaseStats.MaxHp; }
        _castAll = null;
        return "Đã reset: hồi chiêu, buff, bẫy, thú triệu hồi, hình nộm.";
    }

    /// <summary>Phân giải đối số /castall thành danh sách "sectId:branchId" (loại nhánh dùng chung bộ kỹ năng).</summary>
    private List<string> ResolveCastAllTargets(string arg)
    {
        var list = new List<string>();
        void AddDistinctBranches(string sectId)
        {
            if (!Content.Sects.TryGetValue(sectId, out var sect)) return;
            var seenSets = new HashSet<string>();
            foreach (var b in sect.Branches)
            {
                string sig = string.Join(",", b.SkillIds);
                if (seenSets.Add(sig)) list.Add($"{sectId}:{b.Id}");
            }
        }
        if (arg == "all")
        {
            foreach (var k in Content.Sects.Keys.OrderBy(k => k)) AddDistinctBranches(k);
            return list;
        }
        foreach (var raw in arg.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = raw.Trim().ToLowerInvariant();
            if (token.Contains(':'))
            {
                var sp = token.Split(':', 2);
                if (Content.Sects.TryGetValue(sp[0], out var sect) && sect.Branches.Any(b => b.Id == sp[1]))
                    list.Add(token);
            }
            else AddDistinctBranches(token);
        }
        return list;
    }

    private void StartCastAll(PlayerSession s, List<string> sects)
    {
        _castAll = new CastAllRun { Sects = sects, SectIdx = -1 };
        AdvanceCastAllSect(s);
    }

    private bool AdvanceCastAllSect(PlayerSession s)
    {
        var run = _castAll!;
        run.SectIdx++;
        if (run.SectIdx >= run.Sects.Count) { FinishCastAll(); return false; }
        string entry = run.Sects[run.SectIdx];
        var sp = entry.Split(':', 2);
        string sectId = sp[0];
        var sect = Content.Sects[sectId];
        string branchId = sp.Length > 1 && !string.IsNullOrEmpty(sp[1]) ? sp[1] : sect.Branches[0].Id;
        var branch = sect.Branches.FirstOrDefault(b => b.Id == branchId) ?? sect.Branches[0];
        DebugLoadout.ApplyDebugLevel100(s.Entity, s.Inventory, s.Progression, Content, sectId, branch.Id, out _);
        s.Entity.FreeCasting = true;
        run.OriginX = s.Entity.X; run.OriginZ = s.Entity.Z;
        SpawnDummies(s);
        var branchIds = new HashSet<string>(branch.SkillIds);
        branchIds.Add($"{sectId}_c");
        run.Queue = Content.Skills.Values.Where(k => branchIds.Contains(k.Id) && !k.IsPassive && k.Effects.Count > 0)
            .OrderBy(k => k.Slot).ThenBy(k => k.Id).ToList();
        run.SkillIdx = -1; run.Casting = false; run.Timer = 0;
        TestLogLine($"== {sectId}:{branch.Id}: {run.Queue.Count} chiêu chủ động");
        return true;
    }

    private void TestLogLine(string line) { GD.Print($"[CASTALL] {line}"); OnTestLog?.Invoke(line); }

    private void FinishCastAll()
    {
        var r = _castAll!;
        r.Done = true;
        TestLogLine($"HOÀN TẤT: {r.Passed}/{r.Total} chiêu đạt, {r.Failures.Count} lỗi");
        foreach (var f in r.Failures) TestLogLine("FAIL " + f);
    }

    /// <summary>Gọi mỗi physics tick trên host khi /castall đang chạy.</summary>
    private void TickCastAll(double dt)
    {
        var run = _castAll;
        if (run == null || run.Done || !Sessions.TryGetValue(1, out var s)) return;
        run.Timer += dt;
        if (!run.Casting)
        {
            run.SkillIdx++;
            if (run.SkillIdx >= run.Queue.Count) { AdvanceCastAllSect(s); return; }
            var skill = run.Queue[run.SkillIdx];
            run.ExpectedCastIds.Add(skill.Id);
            if (skill.Cast?.RequiresMount == true && !s.Entity.GetEffectiveStats().IsMounted)
            {
                var mount = s.Inventory.Bag.FirstOrDefault(item => item.ItemId == "mount_tuyet_anh");
                string reason = "thiếu Tuyết Ảnh";
                if (mount == null || !s.Inventory.TryEquip(mount.InstanceId, s.Entity, Content.Items, out reason))
                {
                    run.Total++;
                    run.Failures.Add($"{skill.Id}: {reason}");
                    return;
                }
                s.Entity.BaseStats.IsMounted = s.Inventory.Equipped.ContainsKey(EquipSlot.Mount);
                GD.Print($"[CAST_MOUNT] {skill.Id} mounted={s.Entity.BaseStats.IsMounted}");
            }
            Combat!.ResetTransient();
            // Không mang vị trí sau lướt/đẩy lùi của chiêu trước sang phép thử kế tiếp.
            s.Entity.X = run.OriginX; s.Entity.Z = run.OriginZ;
            foreach (var id in _dummyIds)
            {
                var dummy = Mobs[id].entity;
                dummy.CurrentHp = dummy.BaseStats.MaxHp;
                dummy.X = dummy.HomeX; dummy.Z = dummy.HomeZ;
            }
            s.Entity.SkillCooldowns.Clear();
            var st = s.Entity.GetEffectiveStats(); s.Entity.CurrentMp = st.MaxMp; s.Entity.CurrentHp = st.MaxHp;
            var target = Mobs[_dummyIds[0]].entity;
            // Hình nộm đầu mặc định cách 4 m, ngoài tầm nhiều chiêu cận chiến.
            if (skill.Range is > 0 and < 4) target.X = run.OriginX + skill.Range * 0.9;
            GD.Print($"[CAST_GEOMETRY] {skill.Id} distance={double.Hypot(target.X - s.Entity.X, target.Z - s.Entity.Z):F3} range={skill.Range:F3}");
            run.Strikes = 0; run.Hits = 0; run.Damage = 0;
            void OnStrike(StrikeRecord k) { if (k.SkillId == skill.Id) { run.Strikes++; run.Hits += k.Hits.Count; run.Damage += k.Hits.Sum(h => h.Damage);
                foreach (var h in k.Hits.Where(h => h.Damage == 0))
                    GD.Print($"[CAST_ZERO] skill={k.SkillId} cast={k.CastId} wave={k.Wave} victim={h.VictimId} dodged={h.IsDodged}"); } }
            void OnSummoned(SummonRecord r, string phase) { if (r.SkillId == skill.Id && IsPetOutcome(phase)) run.PetOutcomes++; }
            run.PetOutcomes = 0;
            PrepareTestPet(s.Entity, skill, target.X, target.Z);
            Combat.OnStrike += OnStrike;
            Combat.OnSummon += OnSummoned;
            run.Total++;
            if (!Combat.TryCast(s.Entity, skill, target, target.X, target.Z, out var res, out var err) || res == null)
            {
                run.Failures.Add($"{skill.Id} {skill.Name}: không thi triển được ({err})");
                Combat.OnStrike -= OnStrike; Combat.OnSummon -= OnSummoned; return;
            }
            run.Current = res; run.Casting = true; run.Timer = 0; run.ShotsTaken = 0;
            double lastWave = skill.Effects.Select(e => e.Delay + Math.Max(0, e.Waves - 1) * e.WaveInterval
                + e.Duration + e.ScatterImpactDelay).DefaultIfEmpty(0).Max();
            run.WaitFor = Math.Max(3.0, (skill.Cast?.HoldSeconds ?? 0) + lastWave + 1.5);
            _castAllUnsub = () => { Combat.OnStrike -= OnStrike; Combat.OnSummon -= OnSummoned; };
            return;
        }
        var cur = run.Queue[run.SkillIdx];
        // chụp giữa lúc hiệu ứng đang chạy (không chờ tới khi tắt hết)
        if (run.Casting && run.ShotsTaken == 0 && run.Timer >= 0.45) { OnTestShot?.Invoke(cur.SectId, cur.Id + "_a"); run.ShotsTaken = 1; }
        else if (run.Casting && run.ShotsTaken == 1 && run.Timer >= 1.1) { OnTestShot?.Invoke(cur.SectId, cur.Id + "_b"); run.ShotsTaken = 2; }
        if (run.Timer < run.WaitFor) return;
        bool pureControlHit = run.Hits > 0 && cur.Effects.Any(e => e.StatScale == 0 && e.FlatBase == 0 && e.HitBuffs.Count > 0);
        bool dealt = run.Damage > 0 || run.PetOutcomes > 0 || pureControlHit || run.Current!.Buffs.Count > 0 || run.Current.Heals.Count > 0 || run.Current.Dashed || run.Current.Summons.Count > 0 || run.Current.Traps.Count > 0;
        if (dealt) run.Passed++; else run.Failures.Add($"{cur.Id} {cur.Name}: không có hiệu lực (strikes={run.Strikes})");
        TestLogLine($"{(dealt ? "OK  " : "FAIL")} {cur.Id} {cur.Name}: strikes={run.Strikes} hits={run.Hits} dmg={run.Damage:F0}");
        _castAllUnsub?.Invoke(); _castAllUnsub = null;
        run.Casting = false;
    }

    private Action? _castAllUnsub;

    // ---- /stress: 4 nhân vật (1 thật + 3 giả lập) liên tục dùng Trấn Phái để đo tải VFX ----
    private readonly List<CombatEntity> _stressCasters = new();
    private SkillDefinition? _stressSkill;
    private double _stressRemaining, _stressTimer;
    public bool StressDone { get; private set; }

    private IEnumerable<CombatEntity> StressEntities() => _stressCasters;

    private void StartStress(PlayerSession s, double seconds)
    {
        EnsureCombatWorld();
        _stressSkill = Content.Skills.Values.FirstOrDefault(k => k.SectId == s.Entity.SectId && k.IsTranPhai);
        if (_stressSkill == null) return;
        s.Entity.SkillLevels[_stressSkill.Id] = _stressSkill.MaxLevel;
        _stressCasters.Clear();
        for (int i = 0; i < 3; i++)
        {
            var c = new CombatEntity
            {
                Id = $"stress_{i}", Name = $"Giả lập {i + 1}", Team = 0, Level = 100, ChuyenSinh = 4, FreeCasting = true, IsPlayer = false,
                X = s.Entity.X + (i - 1) * 3, Z = s.Entity.Z + 6, BaseStats = s.Entity.BaseStats.Clone(),
                CurrentHp = 1e12, CurrentMp = 1e12
            };
            c.BaseStats.MaxHp = 1e12; c.BaseStats.MaxMp = 1e12;
            c.SkillLevels[_stressSkill.Id] = _stressSkill.MaxLevel;
            _stressCasters.Add(c);
        }
        _stressRemaining = seconds; _stressTimer = 0; StressDone = false;
    }

    private void TickStress(double dt)
    {
        if (_stressSkill == null || _stressRemaining <= 0 || !Sessions.TryGetValue(1, out var s)) return;
        _stressRemaining -= dt; _stressTimer -= dt;
        if (_stressTimer <= 0)
        {
            _stressTimer = 1.0;
            var target = Mobs.Values.Select(m => m.entity).FirstOrDefault(m => m.IsStaticDummy);
            foreach (var c in _stressCasters.Append(s.Entity))
            {
                c.SkillCooldowns.Clear(); c.CurrentMp = Math.Max(c.CurrentMp, 1e6); c.FreeCasting = true;
                Combat!.TryCast(c, _stressSkill, target, target?.X ?? c.X + 4, target?.Z ?? c.Z, out _, out _);
            }
        }
        if (_stressRemaining <= 0) { StressDone = true; TestLogLine("[stress] xong"); }
    }
}
