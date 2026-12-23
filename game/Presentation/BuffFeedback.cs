using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx;
using VLKT.Presentation.Vfx.Mdx;
using VLKT.Presentation.Vfx.Native;

namespace VLKT.Presentation;

/// <summary>Một buff đang thấy trên một người (định nghĩa để chọn hình + số giây còn lại).</summary>
/// <summary>Element: ngũ hành buff đang ép (host báo qua sự kiện buff); rỗng thì lấy từ Def.OverrideElement hoặc chiêu.</summary>
public readonly record struct SeenBuff(BuffDefinition Def, double Remaining, string Element = "", int Charges = 0);

/// <summary>
/// Cho thấy buff / debuff trên người: lúc vừa nhận thì loé hình riêng của loại buff + icon và tên bay lên trên đầu,
/// trong lúc còn hiệu lực thì hào quang nhẹ (<see cref="BuffMotifPreset"/>). Không dựa vào sự kiện buff của trận
/// (nhiều đường gắn buff không phát sự kiện): mỗi 0,1 s so danh sách buff của từng người với lần trước.
/// Client không có danh sách buff của quái → dùng sự kiện buff từ host (<see cref="OnBuffEvent"/>).
/// </summary>
public partial class BuffFeedback : Node3D
{
    public const double PollSeconds = 0.1;
    /// <summary>Số hào quang tối đa trên một người (ưu tiên khống chế, rồi buff mới nhất).</summary>
    public const int MaxAurasHero = 3, MaxAurasOther = 2;
    /// <summary>Tổng hào quang cùng lúc trên màn hình (bãi quái đông vẫn nhẹ).</summary>
    public const int MaxAurasTotal = 48;
    public const int MaxLabels = 8;

    private sealed class Track
    {
        /// <summary>Vừa nhận trong lúc đang theo dõi (không phải đã mang sẵn khi mới thấy người này).</summary>
        public bool Fresh;
        public BuffLook Look;
        public BuffDefinition Def = null!;
        public double LastRemaining;
        public double AppliedAt;
        public double LastProcAt = double.NegativeInfinity;
        public MdxEffect? Aura;
        /// <summary>Hình riêng của buff này (bảng buffs trong overrides.json); null thì dùng hình chung theo loại.</summary>
        public VfxOverrideEntry? Art;
        public int Charges;
        public bool Seen;
    }

    private sealed class Person
    {
        public readonly Dictionary<string, Track> Buffs = new(StringComparer.Ordinal);
        public Node3D Actor = null!;
        public string EntityId = "";
        public bool Baseline = true;
        public bool Seen;
    }

    private readonly Dictionary<string, Person> _people = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, (double expireAt, string element)>> _eventBuffs = new(StringComparer.Ordinal);
    private BuffCatalog _catalog = new(Array.Empty<SkillDefinition>());
    private BuffIcons? _icons;
    private Func<string, Node3D?> _spawnModel = _ => null;
    private Func<string, string, bool> _hasSkillArt = (_, _) => false;
    private static readonly VfxOverrideEntry NoArt = new() { Kind = "preset", Preset = "none" };
    private Func<string, VfxOverrideEntry?> _artOf = _ => null;
    private double _clock, _acc;
    private int _auraCount, _labelCount;

    /// <summary>Tắt được trong Cài đặt: chỉ tắt hào quang kéo dài, vẫn loé + tên lúc nhận.</summary>
    public static bool ShowAuras => VLKT.UI.UiSettings.ShowBuffAuras;

    /// <param name="hasSkillArt">(entityId, buffId) → đã có model buff gốc của chiêu (SkillVfxDirector) thì không thêm hào quang.</param>
    /// <param name="artOf">buffId → hình riêng của buff đó, null nếu không có.</param>
    public void Setup(ContentDatabase content, Func<string, Node3D?> spawnModel, Func<string, string, bool> hasSkillArt,
        Func<string, VfxOverrideEntry?>? artOf = null)
    {
        _artOf = artOf ?? (_ => null);
        _hasSkillArt = hasSkillArt;
        _catalog = new BuffCatalog(content.Skills.Values);
        _icons = new BuffIcons(content);
        _spawnModel = spawnModel;
    }

    /// <summary>Client: host báo buff gắn lên ai (chủ yếu debuff trên quái).</summary>
    /// <summary>Giãn cách tối thiểu giữa hai lần loé kích hoạt của cùng một buff (đòn đánh dồn không làm loé liên tục).</summary>
    private const double ProcFlashGap = 0.4;

    /// <summary>
    /// Buff vừa phát huy tác dụng (phản đòn, hoá giải, triệt tiêu khống chế...): loé lại hình của buff đó trên người mang.
    /// Hình kích hoạt riêng từng chiêu sẽ thay chỗ này; ở đây là nhịp chung cho mọi buff.
    /// </summary>
    public void OnBuffProc(BuffProcEventDto p)
    {
        if (!_people.TryGetValue(p.EntityId, out var person) || !IsInstanceValid(person.Actor)) return;
        if (!person.Buffs.TryGetValue(p.BuffId, out var t) || _clock - t.LastProcAt < ProcFlashGap) return;
        t.LastProcAt = _clock;
        if (t.Aura is { Preset: BodyPreset body } && IsInstanceValid(t.Aura))
        {
            Vector3? other = _people.TryGetValue(p.OtherEntityId, out var o) && IsInstanceValid(o.Actor)
                ? o.Actor.GlobalPosition + Vector3.Up * HeightOf(o.Actor) * 0.55f : null;
            body.Proc(other);
            return;
        }
        MakeEffect(person.Actor, t.Look, burst: true);
    }

    /// <summary>Người này vừa làm việc liên quan tới buff đang mang (thú ra đòn, mục tiêu bị thú đánh): hình riêng của buff bùng một nhịp. buffId rỗng = mọi buff.</summary>
    public void Pulse(string entityId, string buffId = "")
    {
        if (!_people.TryGetValue(entityId, out var person)) return;
        foreach (var (id, t) in person.Buffs)
            if ((buffId == "" || id == buffId) && t.Aura is { Preset: BodyPreset body } && IsInstanceValid(t.Aura)) body.Proc(null);
    }

    /// <summary>Đòn vừa trúng người này đã có hình riêng: khống chế nó gây ra trong chốc lát tới chỉ hiện hào quang và tên, không loé hình chung chồng lên.</summary>
    public void HoldBursts(string entityId)
    {
        if (_quietUntil.Count > 256) _quietUntil.Clear();
        _quietUntil[entityId] = _clock + QuietSeconds;
    }

    private const double QuietSeconds = 0.5;
    private readonly Dictionary<string, double> _quietUntil = new(StringComparer.Ordinal);

    public void OnBuffEvent(BuffEventDto b)
    {
        if (!_eventBuffs.TryGetValue(b.EntityId, out var map)) _eventBuffs[b.EntityId] = map = new(StringComparer.Ordinal);
        if (!b.Applied) { map.Remove(b.BuffId); return; }
        double dur = b.Duration > 0 ? b.Duration : 3;
        map[b.BuffId] = (_clock + dur, b.Element);
    }

    /// <summary>Buff (theo sự kiện) còn hạn của một người, cho client.</summary>
    public IEnumerable<SeenBuff> EventBuffsOf(string entityId)
    {
        if (!_eventBuffs.TryGetValue(entityId, out var map)) yield break;
        foreach (var (id, v) in map.ToList())
        {
            if (v.expireAt <= _clock) { map.Remove(id); continue; }
            yield return new SeenBuff(_catalog.ResolveId(id), v.expireAt - _clock, v.element);
        }
    }

    /// <summary>Gọi mỗi khung; trả true khi tới nhịp quét (lúc đó gọi <see cref="Observe"/> cho từng người rồi <see cref="EndPass"/>).</summary>
    public bool BeginPass(double delta)
    {
        _clock += delta;
        _acc += delta;
        if (_acc < PollSeconds) return false;
        _acc = 0;
        foreach (var p in _people.Values) p.Seen = false;
        return true;
    }

    /// <summary>Danh sách buff hiện có của một người. <paramref name="isLocalHero"/>: nhân vật mình (hiện tên cả buff, nhiều hào quang hơn).</summary>
    /// <param name="debuffsOnly">Quái: chỉ hiện debuff (buff của quái như hào quang Tinh Anh đã có hình riêng).</param>
    public void Observe(string entityId, Node3D actor, IEnumerable<SeenBuff> buffs, bool isLocalHero, bool showNames, bool debuffsOnly = false)
    {
        if (!IsInstanceValid(actor)) return;
        if (!_people.TryGetValue(entityId, out var person) || person.Actor != actor)
        {
            if (person != null) Drop(person);
            _people[entityId] = person = new Person { Actor = actor, EntityId = entityId };
        }
        person.Seen = true;
        foreach (var t in person.Buffs.Values) t.Seen = false;

        // Độc cộng dồn có nhiều bản cùng mã, mỗi bản một hạn: gộp theo bản còn lâu nhất, không thì hạn nhảy qua lại và bị hiểu là vừa làm mới.
        foreach (var sb in buffs.OrderByDescending(b => b.Remaining).DistinctBy(b => b.Def.Id).ToList())
        {
            // Resolve trả bản đầy đủ trong danh mục, mất OverrideElement của bản thật: lấy ngũ hành hiện tại trước.
            string current = sb.Element is { Length: > 0 } ? sb.Element : sb.Def.OverrideElement?.ToString() ?? "";
            var def = _catalog.Resolve(sb.Def);
            var look = _catalog.LookFor(def, current);
            var art = _artOf(def.Id);
            if (art is { Wearer: "pet" } && !actor.HasMeta(UndeadLook.HeightMeta)) art = NoArt;
            if (art == null && (!look.Visible || debuffsOnly && !(look.IsDebuff || def.IsDebuff))) continue;
            if (!person.Buffs.TryGetValue(def.Id, out var tr))
            {
                person.Buffs[def.Id] = tr = new Track { Look = look, Def = def, Art = art, Charges = sb.Charges, LastRemaining = sb.Remaining, AppliedAt = _clock, Fresh = !person.Baseline };
                if (!person.Baseline) Burst(person, tr, isLocalHero, showNames);
            }
            else if (tr.Look.Element != look.Element)
            {
                // Buff đổi ngũ hành đang ép (vd. Phụ Kỳ Lệnh theo trận kỳ mới): dựng lại hào quang theo màu mới và loé một lần.
                tr.Look = look;
                EndAura(tr);
                tr.AppliedAt = _clock;
                Burst(person, tr, isLocalHero, showNames);
            }
            else if (sb.Remaining > tr.LastRemaining + 0.75 && !sb.Def.IndependentInstances)
            {
                // Dùng lại / làm mới buff: loé lại (không dựng lại hào quang).
                tr.AppliedAt = _clock;
                Burst(person, tr, isLocalHero, showNames);
            }
            tr.LastRemaining = sb.Remaining;
            tr.Charges = sb.Charges;
            if (tr.Aura is { Preset: BodyPreset body } && IsInstanceValid(tr.Aura)) { body.Remaining = (float)sb.Remaining; body.Charges = sb.Charges; }
            tr.Seen = true;
        }

        foreach (var (id, tr) in person.Buffs.ToList())
            if (!tr.Seen) { EndAura(tr); person.Buffs.Remove(id); }
        person.Baseline = false;
        RefreshAuras(person, isLocalHero ? MaxAurasHero : MaxAurasOther, isLocalHero);
    }

    public void EndPass()
    {
        foreach (var (id, p) in _people.ToList())
            if (!p.Seen || !IsInstanceValid(p.Actor)) { Drop(p); _people.Remove(id); }
    }

    private void Drop(Person p)
    {
        foreach (var t in p.Buffs.Values) EndAura(t);
        p.Buffs.Clear();
    }

    private void EndAura(Track t)
    {
        if (t.Aura == null) return;
        if (IsInstanceValid(t.Aura))
        {
            if (t.Aura.Preset is BodyPreset) t.Aura.Cancel(); else t.Aura.Destroy();
        }
        t.Aura = null;
        _auraCount = Math.Max(0, _auraCount - 1);
    }

    private void RefreshAuras(Person p, int max, bool isLocalHero)
    {
        var want = ShowAuras
            ? p.Buffs.Values.Where(t => t.Look.HasAura && !_hasSkillArt(p.EntityId, t.Def.Id))
                .OrderByDescending(t => t.Look.Priority).ThenByDescending(t => t.AppliedAt).Where(t => t.Art == null).Take(max).ToHashSet()
            : new HashSet<Track>();
        // Hình riêng nhỏ và nằm mỗi cái một chỗ trên thân nên không tính vào giới hạn mỗi người, chỉ tính vào tổng.
        if (ShowAuras) want.UnionWith(p.Buffs.Values.Where(t => t.Art != null));
        foreach (var t in p.Buffs.Values)
        {
            if (t.Aura != null && !IsInstanceValid(t.Aura)) { t.Aura = null; _auraCount = Math.Max(0, _auraCount - 1); }
            if (!want.Contains(t)) { EndAura(t); continue; }
            if (t.Aura != null || _auraCount >= MaxAurasTotal) continue;
            t.Aura = t.Art != null ? MakeArt(p.Actor, t, isLocalHero) : MakeEffect(p.Actor, t.Look, burst: false);
            if (t.Aura != null) _auraCount++;
        }
    }

    /// <summary>Chiều cao người (m): thanh máu trên đầu nằm ngay trên đỉnh model.</summary>
    internal static float HeightOf(Node3D actor)
    {
        if (actor.GetNodeOrNull<Node3D>(Interned.Path(OverheadHpBar.NodeName)) is { } bar)
        {
            float h = bar.GlobalPosition.Y - actor.GlobalPosition.Y - 0.25f;
            if (h > 0.6f) return h;
        }
        return actor.HasMeta(UndeadLook.HeightMeta) ? (float)actor.GetMeta(UndeadLook.HeightMeta) : 2.1f;
    }

    /// <summary>Nơi buff được gửi tới từ đó (tay chủ của thú), để hình bay từ chủ sang thú khi vừa nhận; null = hiện tại chỗ.</summary>
    public Func<Node3D, Vector3?> SourceOf { get; set; } = _ => null;

    private MdxEffect? MakeArt(Node3D actor, Track t, bool isLocalHero)
    {
        if (NativeVfxPresets.Effect(t.Art!, -1f) is not { } fx) return null;
        if (fx.Preset is BodyPreset body)
        {
            body.Fit(actor);
            body.Remaining = (float)t.LastRemaining;
            body.Charges = t.Charges;
            body.Lite = !isLocalHero && !t.Def.IsDebuff && !actor.HasMeta(UndeadLook.HeightMeta);
            if (t.Fresh && SourceOf(actor) is { } hand) body.SetSource(hand);
        }
        actor.AddChild(fx);
        return fx;
    }

    private MdxEffect? MakeEffect(Node3D actor, BuffLook look, bool burst)
    {
        float h = HeightOf(actor);
        Node3D content;
        Action<float>? tick;
        // Choáng giữ hình gốc của WC3 (ThunderclapTarget: sao quay trên đầu) như trước.
        if (!burst && look.Motif == BuffMotif.Stun && _spawnModel("ThunderclapTarget") is { } stars)
        {
            content = new Node3D { Name = "buff_stun" };
            content.AddChild(stars);
            stars.Position = new Vector3(0, h + 0.1f, 0);
            VfxModelLibrary.PlayFirstAnimation(stars);
            tick = null;
        }
        else
        {
            var preset = new BuffMotifPreset(look, h, burst);
            content = new Node3D { Name = (burst ? "buff_burst_" : "buff_aura_") + look.Motif };
            content.AddChild(preset.Root);
            tick = preset.Tick;
        }
        var fx = MdxEffect.Custom(content, burst ? BuffMotifPreset.BurstLife : -1f, burst ? BuffMotifPreset.BurstLife : 1f, tick);
        actor.AddChild(fx);
        return fx;
    }

    private void Burst(Person p, Track t, bool isLocalHero, bool showNames)
    {
        // Hình riêng tự có đoạn xuất hiện; chỉ loé hình chung khi không dựng hình riêng.
        bool quiet = t.Look.IsDebuff && _quietUntil.GetValueOrDefault(p.EntityId) > _clock;
        if (!quiet && (t.Art == null || !ShowAuras)) MakeEffect(p.Actor, t.Look, burst: true);
        if (showNames || isLocalHero) ShowName(p.Actor, t);
    }

    /// <summary>Icon + tên buff bay lên trên đầu (xanh = có lợi, đỏ = bất lợi).</summary>
    private void ShowName(Node3D actor, Track t)
    {
        if (_labelCount >= MaxLabels || string.IsNullOrWhiteSpace(t.Def.Name)) return;
        float h = HeightOf(actor);
        var root = new Node3D { Name = "BuffName", TopLevel = true };
        AddChild(root);
        root.GlobalPosition = actor.GlobalPosition + Vector3.Up * (h + 0.55f);
        var tint = BuffMotifPreset.TintFor(t.Look).Lerp(Colors.White, 0.45f);
        var lbl = new Label3D
        {
            Text = (t.Look.IsDebuff ? "▼ " : "▲ ") + t.Def.Name, Modulate = t.Look.IsDebuff ? new Color(1f, 0.55f, 0.5f).Lerp(tint, 0.35f) : tint,
            FontSize = 30, OutlineSize = 8, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = true,
            PixelSize = FloatingTextPool.ScreenTextPixelSize, Shaded = false, HorizontalAlignment = HorizontalAlignment.Left,
            Position = new Vector3(0, 0, 0), Offset = new Vector2(20, 0),
        };
        root.AddChild(lbl);
        if (_icons != null && VLKT.UI.UiAssets.Load(_icons.For(t.Def) ?? "") is { } tex)
        {
            var icon = new Sprite3D
            {
                Texture = tex, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = true, Shaded = false,
                // Icon WC3 64 px → ~30 px trên màn như chữ.
                PixelSize = FloatingTextPool.ScreenTextPixelSize * 30f / Math.Max(16, tex.GetHeight()) * 1.75f,
                Offset = new Vector2(-tex.GetWidth() * 0.5f, 0), RenderPriority = 1,
            };
            root.AddChild(icon);
        }
        _labelCount++;
        float y0 = root.GlobalPosition.Y;
        var tw = root.CreateTween().SetParallel();
        tw.TweenProperty(root, "global_position:y", y0 + 1.0f, 1.6).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        foreach (var c in root.GetChildren())
        {
            if (c is GeometryInstance3D g) tw.TweenProperty(g, "transparency", 1f, 0.45).SetDelay(1.15);
            if (c is Label3D l) tw.TweenProperty(l, "outline_modulate:a", 0f, 0.45).SetDelay(1.15);
        }
        tw.Chain().TweenCallback(Callable.From(() => { _labelCount = Math.Max(0, _labelCount - 1); root.QueueFree(); }));
    }
}
