using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Per-actor WC3 animation state machine:
/// - Resolves Stand / Walk / Attack / Spell / Death clip names accurately across heterogeneous GLB models
/// - Configures LoopMode (Linear for Stand/Walk, None for Attack/Spell/Death)
/// - Replays Attack/Spell cleanly on every ActionSeq increment without being clobbered by 20Hz snapshots
/// - Cycles through multiple Attack variants (Attack 1 / Attack 2) for natural combat feel
/// </summary>
public sealed class ActorAnimator
{
    private readonly AnimationPlayer? _ap;
    private readonly string? _standClip;
    private readonly string? _walkClip;
    private readonly List<string> _attackClips = new();
    private readonly List<string> _spellClips = new();
    private readonly string? _deathClip;

    /// <summary>"walk" (uwal) của anh hùng trong UnitUI.slk map gốc: 250 wc3/s.</summary>
    public const float WalkAnimSpeedMps = 250f / 64f;

    private int _lastActionSeq;
    private int _attackVariantIdx;
    private double _actionLockTimer;
    private bool _isDead;
    private bool _clipMode;
    /// <summary>Clip đang giữ có dấu "+" (SkillCastSpec.RepeatClipState): hết clip thì phát lại.</summary>
    private string? _repeatClip;

    /// <summary>Clip đứng thay thế khi đang biến thân (ví dụ "Stand Walk Alternate"); khi di chuyển vẫn dùng clip chạy. null = bình thường.</summary>
    public string? LocoOverride { get; set; }

    /// <summary>Khác null khi actor đang bay (Khinh Công): tốc độ clip chân trên không, ưu tiên hơn chạy bộ.</summary>
    public float? AirborneLegSpeed { get; set; }

    /// <summary>Đang cưỡi thú: đứng và chạy dùng clip ngồi ("gold") của nhân vật.</summary>
    public bool Riding { get; set; }
    private readonly string? _rideStandClip, _rideWalkClip;

    private readonly Node3D _root;

    public ActorAnimator(Node3D actorRoot)
    {
        _root = actorRoot;
        _ap = FindAnimationPlayer(actorRoot);
        if (_ap == null) return;

        var all = _ap.GetAnimationList();
        ConfigureLoopModes(_ap, all);
        // UnitUI.slk "blend" = 0.15s: WC3 trộn chuyển clip trong 0.15 giây.
        _ap.PlaybackDefaultBlendTime = 0.15;

        _standClip = PickBest(all, "stand", exclude: new[] { "hit", "channel", "death", "gold", "defend", "alternate" })
                  ?? PickBest(all, "stand", exclude: new[] { "death" });

        _walkClip = PickBest(all, "walk", exclude: new[] { "gold", "defend", "alternate", "spin" })
                 ?? PickBest(all, "walk", exclude: Array.Empty<string>());

        _rideStandClip = CollectAll(all, "gold", new[] { "work", "attack" }).FirstOrDefault(n => n.Contains("stand", StringComparison.OrdinalIgnoreCase));
        _rideWalkClip = CollectAll(all, "gold", new[] { "work", "attack" }).FirstOrDefault(n => n.Contains("walk", StringComparison.OrdinalIgnoreCase))
                        ?? _rideStandClip;

        _attackClips.AddRange(CollectAll(all, "attack", exclude: new[] { "off", "spin", "gold" }));
        if (_attackClips.Count == 0)
            _attackClips.AddRange(CollectAll(all, "attack", exclude: new[] { "off" }));

        _spellClips.AddRange(CollectAll(all, "spell", exclude: new[] { "gold" }));
        if (_spellClips.Count == 0)
            _spellClips.AddRange(_attackClips);
        if (_attackClips.Count == 0)
            _attackClips.AddRange(_spellClips);

        _deathClip = PickBest(all, "death", exclude: new[] { "alternate" })
                  ?? PickBest(all, "death", exclude: Array.Empty<string>());

        if (!string.IsNullOrEmpty(_standClip))
        {
            _ap.Play(_standClip);
        }
    }

    public static void ConfigureLoopModes(AnimationPlayer ap, string[]? animNames = null)
    {
        animNames ??= ap.GetAnimationList();
        foreach (string name in animNames)
        {
            var anim = ap.GetAnimation(name);
            if (anim == null) continue;
            string low = name.Trim().ToLowerInvariant();
            bool isLooping = (low.StartsWith("stand") || low.StartsWith("walk") || low.Contains("channel"))
                             && !low.Contains("death")
                             && !low.Contains("attack")
                             && !low.Contains("hit");
            anim.LoopMode = isLooping ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
        }
    }

    /// <summary>Nằm sẵn ở khung cuối của hoạt hoạ ngã (xác đặt ra từ Thi Phù, xác đã nằm từ trước khi mình tới).</summary>
    public void LieDown()
    {
        _isDead = true;
        if (_ap == null || string.IsNullOrEmpty(_deathClip)) return;
        _ap.Play(_deathClip, customBlend: 0);
        _ap.Seek(_ap.GetAnimation(_deathClip).Length, update: true);
    }

    /// <summary>
    /// Nhận số thứ tự động tác của host mà không phát lại động tác (động tác đã được diễn trước trên máy khách).
    /// <paramref name="stopAction"/>: host từ chối chiêu đã đoán, dừng động tác đang diễn để về đứng/đi.
    /// </summary>
    public void AdoptActionSeq(int actionSeq, bool stopAction)
    {
        _lastActionSeq = actionSeq;
        if (!stopAction) return;
        _actionLockTimer = 0;
        _clipMode = false;
        _repeatClip = null;
    }

    public void Update(double dt, string serverAnim, int actionSeq, bool isMoving, float actualSpeedMps = 4.0f)
    {
        if (_ap == null || !GodotObject.IsInstanceValid(_ap)) return;

        if (_actionLockTimer > 0)
            _actionLockTimer = Math.Max(0, _actionLockTimer - dt);

        if (serverAnim == "Death")
        {
            if (!_isDead)
            {
                _isDead = true;
                _actionLockTimer = 0;
                _ap.SpeedScale = 1.0f;
                if (!string.IsNullOrEmpty(_deathClip))
                {
                    _ap.Stop();
                    _ap.Play(_deathClip);
                }
            }
            return;
        }

        if (_isDead)
        {
            _isDead = false;
            _lastActionSeq = actionSeq;
        }

        // Clip chỉ định (chiêu có animation gốc, gồng): giữ clip suốt khi host còn báo trạng thái này.
        bool isClip = serverAnim.StartsWith("Clip:");
        if (isClip && (actionSeq != _lastActionSeq || !_clipMode))
        {
            _lastActionSeq = actionSeq;
            PlayNamedClip(serverAnim);
            return;
        }
        if (isClip)
        {
            if (_repeatClip != null && !_ap.IsPlaying()) _ap.Play(_repeatClip);
            return;
        }
        if (_clipMode)
        {
            _clipMode = false;
            _repeatClip = null;
            _actionLockTimer = 0;
            // Hủy gồng cũng tăng ActionSeq. Lệnh đứng/đi không được phát thêm một đòn đánh.
            if (serverAnim is "Stand" or "Walk") _lastActionSeq = actionSeq;
        }

        // New attack or spell swing triggered by host
        if (actionSeq != _lastActionSeq)
        {
            _lastActionSeq = actionSeq;
            string? clip = serverAnim == "Spell"
                ? PickNext(_spellClips)
                : PickNext(_attackClips);

            if (!string.IsNullOrEmpty(clip))
            {
                _ap.SpeedScale = 1.0f;
                _ap.Stop();
                _ap.Play(clip);
                double len = _ap.GetAnimation(clip)?.Length ?? 0.6;
                _actionLockTimer = Math.Clamp(len, 0.35, 0.85);
                return;
            }
            if (serverAnim == "Attack") Lunge();
        }

        // Keep playing active Attack/Spell swing until finished (allow slight cancel if moving away)
        if (_actionLockTimer > 0)
        {
            if (!(isMoving && _actionLockTimer < 0.28))
                return;
            _actionLockTimer = 0;
        }

        // Đang bay Khinh Công: dùng clip chân (Walk) với tốc độ riêng thay vì chạy bộ theo vận tốc 24 m/s.
        if (AirborneLegSpeed is { } airSpeed)
        {
            string? airClip = ResolveOverride() ?? _walkClip ?? _standClip;
            if (string.IsNullOrEmpty(airClip)) return;
            if (_ap.CurrentAnimation != airClip || !_ap.IsPlaying()) _ap.Play(airClip);
            _ap.SpeedScale = airSpeed;
            return;
        }

        bool shouldWalk = serverAnim == "Walk" || (string.IsNullOrEmpty(serverAnim) && isMoving);
        string? locoClip = (shouldWalk ? null : ResolveOverride()) ?? (shouldWalk ? (_walkClip ?? _standClip) : _standClip);
        if (Riding && _rideStandClip != null) locoClip = ResolveOverride() ?? (shouldWalk ? _rideWalkClip : _rideStandClip);
        // WC3: clip walk phát nhanh/chậm theo tốc độ chạy / "walk" của UnitUI.slk (anh hùng H000..H00I = 250 wc3 = 3.906 m/s).
        _ap.SpeedScale = shouldWalk && !Riding ? Mathf.Clamp(actualSpeedMps / WalkAnimSpeedMps, 0.9f, 2.25f) : 1.0f;
        if (!string.IsNullOrEmpty(locoClip) && (_ap.CurrentAnimation != locoClip || !_ap.IsPlaying()))
        {
            _ap.Play(locoClip);
        }
    }

    private Tween? _lunge;
    private Vector3 _bodyRest;

    /// <summary>Model không có clip đánh (thỏ, thú nhỏ): lấy đà rồi chồm tới trước một nhịp để thấy được đòn đánh.</summary>
    private void Lunge()
    {
        if (_ap?.GetParent() is not Node3D body || body == _root || body.GetParent() is not Node3D holder || !body.IsInsideTree()) return;
        if (_lunge is { } old && old.IsValid()) old.Kill(); else _bodyRest = body.Position;
        var rest = _bodyRest;
        // Mặt trước của actor là +X; đổi độ dài mét sang hệ của nút chứa model.
        var toHolder = holder.GlobalBasis.Inverse();
        var forward = toHolder * _root.GlobalBasis.X.Normalized();
        var up = toHolder * Vector3.Up;
        _lunge = body.CreateTween();
        _lunge.TweenMethod(Callable.From<float>(k =>
        {
            float reach = k < 0.3f ? -0.14f * Mathf.Sin(k / 0.3f * Mathf.Pi * 0.5f) : Mathf.Lerp(-0.14f, 0.8f, Mathf.SmoothStep(0.3f, 0.58f, k)) * (1 - Mathf.SmoothStep(0.62f, 1f, k));
            float hop = k < 0.3f ? 0 : 0.32f * Mathf.Sin((k - 0.3f) / 0.7f * Mathf.Pi);
            body.Position = rest + forward * reach + up * hop;
        }), 0f, 1f, 0.52f);
    }

    /// <summary>Phát clip từ trạng thái "Clip:&lt;tên&gt;*&lt;tốc độ&gt;"; không có clip đó thì dùng clip Spell kế tiếp.</summary>
    private void PlayNamedClip(string state)
    {
        if (_ap == null) return;
        string body = state[5..];
        int star = body.LastIndexOf('*');
        string name = star >= 0 ? body[..star] : body;
        bool repeat = name.EndsWith('+');
        if (repeat) name = name[..^1];
        float speed = star >= 0 && float.TryParse(body[(star + 1)..], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 1f;
        string? clip = name.Equals("death", StringComparison.OrdinalIgnoreCase) ? _deathClip
            : _ap!.GetAnimationList().FirstOrDefault(a => string.Equals(a.Trim(), name, StringComparison.OrdinalIgnoreCase))
                       ?? PickNext(repeat ? _attackClips : _spellClips);
        _clipMode = true;
        _repeatClip = repeat ? clip : null;
        if (string.IsNullOrEmpty(clip)) return;
        _ap.SpeedScale = speed;
        _ap.Stop();
        _ap.Play(clip);
    }

    private string? ResolveOverride() => string.IsNullOrEmpty(LocoOverride) ? null
        : _ap!.GetAnimationList().FirstOrDefault(a => string.Equals(a.Trim(), LocoOverride, StringComparison.OrdinalIgnoreCase));

    private string? PickNext(List<string> list)
    {
        if (list.Count == 0) return null;
        string clip = list[_attackVariantIdx % list.Count];
        _attackVariantIdx++;
        return clip;
    }

    /// <summary>Clip đứng yên của model (cùng cách chọn với actor đang chạy); null nếu không có.</summary>
    public static string? StandClip(AnimationPlayer ap)
    {
        var all = ap.GetAnimationList();
        return PickBest(all, "stand", exclude: new[] { "hit", "channel", "death", "gold", "defend", "alternate" })
            ?? PickBest(all, "stand", exclude: new[] { "death" });
    }

    /// <summary>Clip đi của model; null nếu không có.</summary>
    public static string? WalkClip(AnimationPlayer ap) => PickBest(ap.GetAnimationList(), "walk", new[] { "gold", "defend", "alternate", "spin" });

    private static string? PickBest(string[] names, string keyword, string[] exclude)
    {
        var matches = CollectAll(names, keyword, exclude);
        return matches.Count > 0 ? matches[0] : null;
    }

    private static List<string> CollectAll(string[] names, string keyword, string[] exclude)
    {
        var list = new List<(int score, string name)>();
        foreach (string raw in names)
        {
            string trimmed = raw.Trim();
            string low = trimmed.ToLowerInvariant();
            if (!low.Contains(keyword)) continue;
            if (exclude.Any(ex => low.Contains(ex))) continue;

            int score = 100 + trimmed.Length;
            if (low == keyword) score = 0;
            else if (low == keyword + " 1" || low == keyword + " - 1" || low == keyword + " -1") score = 10;
            else if (low == keyword + " 2" || low == keyword + " - 2") score = 15;
            else if (low.StartsWith(keyword)) score = 30 + trimmed.Length;
            list.Add((score, raw));
        }
        return list.OrderBy(x => x.score).Select(x => x.name).ToList();
    }

    public static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer ap) return ap;
        foreach (Node c in node.GetChildren())
        {
            var found = FindAnimationPlayer(c);
            if (found != null) return found;
        }
        return null;
    }
}
