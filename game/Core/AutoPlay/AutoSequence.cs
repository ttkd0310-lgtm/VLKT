using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.AutoPlay;

// Chỉ giữ tiến độ trong phiên. Thứ tự do người chơi chọn nằm trong AutoSkillSet.
public sealed class AutoSequence
{
    private List<SkillDefinition> _steps = new();
    private string _target = "", _pending = "", _error = "";
    private int _index;
    public bool BossActive { get; private set; }
    public double NextRange(AutoSelfState self) =>
        AutoSkillClassifier.EffectiveRange(_steps[_index], self);

    public bool InChain => _index > 0 && _steps[_index].RequiresComboFrom.Count > 0;

    public void Reset()
    {
        _steps.Clear();
        _target = _pending = _error = "";
        _index = 0;
        BossActive = false;
    }

    public static bool Eligible(SkillDefinition skill, int level, AutoBranchPreset? preset) =>
        level > 0 && !skill.IsPassive &&
        (skill.ComboOpenSeconds > 0 || skill.RequiresComboFrom.Count > 0 ||
         AutoSkillClassifier.Classify(skill, level, preset) is AutoSkillRole.SingleTarget
            or AutoSkillRole.AoE or AutoSkillRole.ReserveBurst);

    public static string Validate(IReadOnlyList<string> ids, IReadOnlyList<SkillDefinition> skills,
        IReadOnlyDictionary<string, int> levels, AutoSkillSet set, AutoBranchPreset? preset,
        int maxRage, out List<SkillDefinition> steps)
    {
        steps = new();
        foreach (var id in ids)
        {
            var sk = skills.FirstOrDefault(k => k.Id == id);
            if (sk == null || !Eligible(sk, levels.GetValueOrDefault(sk.Id), preset))
                return "Chỉ thêm chiêu tấn công đã học của nhánh hiện tại.";
            if (steps.Contains(sk)) return $"{sk.Name} đã có trong chuỗi.";
            if (set.IsSkillDisabled(id) || set.GetReserveMode(id) == ReserveSkillMode.Manual)
                return $"Hãy bật Auto cho {sk.Name} trước.";
            if (sk.RequiresComboFrom.Count > 0 && (steps.Count == 0 ||
                steps[^1].ComboOpenSeconds <= 0 || !sk.RequiresComboFrom.Contains(steps[^1].Id)))
            {
                var names = skills.Where(k => sk.RequiresComboFrom.Contains(k.Id)).Select(k => k.Name);
                return $"Trước {sk.Name} cần dùng {string.Join(" hoặc ", names)}.";
            }
            steps.Add(sk);
        }
        for (int i = 0; i < steps.Count; i++)
            if (Required(steps, i) > maxRage) return "Chuỗi cần nhiều nộ hơn mức tối đa.";
        return "";
    }

    // Chỉ dành nộ cho các bước bắt buộc phải nối liên tiếp.
    private static int Required(List<SkillDefinition> steps, int start)
    {
        int end = start + 1;
        while (end < steps.Count && steps[end].RequiresComboFrom.Count > 0) end++;
        return AutoComboPlanner.TotalRequiredNoKhi(steps.GetRange(start, end - start));
    }

    public bool Prepare(AutoPlaySnapshot snap, AutoEntityInfo? target, bool boss,
        AutoPlayConfig cfg, AutoBranchPreset? preset, AutoPlayLog log)
    {
        _pending = "";
        if (boss != BossActive)
        {
            _index = 0;
            log.Add(snap.NowSeconds, "Đổi bộ kỹ năng", target?.Name ?? "Hết mục tiêu", boss ? "Đánh Boss" : "Luyện cấp");
        }
        BossActive = boss;
        var ids = cfg.Combo;
        if (_target != target?.Id || !_steps.Select(k => k.Id).SequenceEqual(ids)) _index = 0;
        _target = target?.Id ?? "";
        if (target == null || ids.Count == 0)
        {
            _error = "";
            _steps.Clear();
            _index = 0;
            return false;
        }
        var error = Validate(ids, snap.BranchSkills, snap.Self.SkillLevels, cfg, preset, snap.Self.MaxNoKhi, out _steps);
        if (error.Length > 0 && error != _error)
            log.Add(snap.NowSeconds, "Combo", error, "Dùng mặc định");
        _error = error;
        if (error.Length > 0) { _index = 0; return false; }
        if (InChain && (!snap.Self.ComboWindows.TryGetValue(_steps[_index - 1].Id, out var window)
            || snap.CombatTimeSeconds > window.Until)) _index = 0;
        return true;
    }

    public void Confirm(string skillId)
    {
        if (_pending.Length == 0 || skillId != _pending) return;
        _pending = "";
        _index = (_index + 1) % _steps.Count;
    }

    public AutoIntent Decide(AutoPlaySnapshot snap, AutoPlayConfig cfg, AutoEntityInfo target)
    {
        var self = snap.Self;
        var sk = _steps[_index];
        int minimum = _index == 0 ? Math.Min(self.MaxNoKhi, cfg.ComboMinNoKhi) : 0;
        int need = Math.Max(minimum, Required(_steps, _index));
        if (!InChain && self.NoKhi < need)
        {
            var builders = snap.BranchSkills.Where(AutoResourceRules.IsNoKhiBuilder).ToList();
            var build = AutoResourceRules.TryCastBestBuilder(builders, snap, cfg, target, $"Tích nộ ({self.NoKhi}/{need})");
            if (build != null) return build;
        }
        else if (cfg.GetReserveMode(sk.Id) == ReserveSkillMode.BossOnly && !(target.IsBoss || target.IsElite))
        {
            _index = (_index + 1) % _steps.Count;
            return AutoIntent.None("Để dành chiêu cho Boss hoặc Tinh Anh");
        }
        else
        {
            bool onSelf = sk.Cast?.Targeting == SkillTargeting.Self;
            var gate = AutoCastGate.Check(sk, snap, cfg, target, !onSelf, out var key, out var warning);
            if (gate == CastGateResult.Ready)
            {
                _pending = sk.Id;
                return AutoIntent.CastSkill(sk.Id, onSelf ? self.Id : target.Id, onSelf ? self.X : target.X,
                    onSelf ? self.Z : target.Z, $"Combo {(_index + 1)}/{_steps.Count} · {sk.Name}");
            }
            if (key.Length > 0 || InChain) return AutoIntent.None($"Chờ {sk.Name}", key, warning);
        }
        if (cfg.BasicWhileWaiting && cfg.Tier == AutoPlayTier.Afk)
            return AutoIntent.AttackTarget(target.Id, target.X, target.Z, $"Đánh thường khi chờ {sk.Name}");
        return AutoIntent.None($"Chờ {sk.Name}");
    }
}
