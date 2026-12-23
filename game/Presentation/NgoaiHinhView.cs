using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>
/// Vẽ ngoại hình lên một nhân vật: vũ khí theo dáng, hiệu ứng vũ khí, ngoại trang, vòng sáng và thú cưỡi.
/// Đổi món thì chỉ dựng lại các phần này, không dựng lại nhân vật.
/// Khi cưỡi: thú đứng dưới chân, người được nâng lên và dùng clip "gold", vòng sáng chuyển sang thú (JASS aOiet).
/// </summary>
public sealed class NgoaiHinhView
{
    private const float Wc3PerMeter = 64f;

    private readonly Node3D _modelRoot, _hero;
    private readonly string _heroGlb, _rawDir;
    private readonly int _b2;
    private readonly float _heroY;
    private readonly List<Node3D> _parts = new();
    private Node3D? _mount;
    private AnimationPlayer? _mountPlayer;
    private string? _mountStand, _mountWalk;
    private float _mountRate = 1, _lift;
    private bool _down;

    /// <summary>Người được nâng lên bao nhiêu mét so với khi đi bộ.</summary>
    public float Lift => _down ? 0 : _lift;
    public bool Riding => _mount != null && !_down;

    public NgoaiHinhView(Node3D modelRoot, Node3D hero, string heroGlbRel, int b2, string rawDataDir)
    {
        (_modelRoot, _hero, _heroGlb, _b2, _rawDir) = (modelRoot, hero, heroGlbRel, b2, rawDataDir);
        _heroY = hero.Position.Y;
    }

    public void Apply(NgoaiHinhLook look)
    {
        Clear();
        var catalog = NgoaiHinhCatalog.Get(_rawDir);
        _parts.AddRange(HeroWeaponMounter.Mount(_modelRoot, _hero, _heroGlb, _rawDir, look.Weapon, look.Glow));
        foreach (int id in look.Outfits)
            foreach (var part in catalog.OutfitFor(_b2, id)) AddPart(_modelRoot, _hero, part, PartKind.Look);
        if (catalog.Mounts.TryGetValue(look.Mount, out var art)) AddMount(look.Mount, art);
        foreach (var part in catalog.AuraFor(_b2, look.Aura))
            if (_mount != null) AddPart(_mount, _mount, part, PartKind.Effect);
            else AddPart(_modelRoot, _hero, part, PartKind.Effect);
        PlaceHero();
    }

    /// <summary>
    /// True khi mọi món có hình khối của bộ này (vũ khí, ngoại trang, thú cưỡi) mặc vào được ngay; món còn thiếu thì luồng nền đang nạp.
    /// Hiệu ứng nhẹ hơn và có bộ nạp riêng nên không tính.
    /// </summary>
    public bool Ready(NgoaiHinhLook look)
    {
        var catalog = NgoaiHinhCatalog.Get(_rawDir);
        var models = HeroWeaponMounter.WeaponParts(_heroGlb, _rawDir, look.Weapon)
            .Concat(look.Outfits.SelectMany(id => catalog.OutfitFor(_b2, id)))
            .Select(part => part.Model).ToList();
        if (catalog.Mounts.TryGetValue(look.Mount, out var mount)) models.Add(mount.Model);
        bool ready = true;
        foreach (string model in models)
            ready &= VfxSidecarLoader.TemplateReady(Path.Combine(_rawDir, "models", model), mdxEmitters: true);
        return ready;
    }

    /// <summary>Gọi mỗi khung: thú chạy hay đứng theo người; người trọng thương thì thú biến mất.</summary>
    public void Update(bool moving, bool dead)
    {
        if (_mount == null) return;
        if (_down != dead)
        {
            _down = dead;
            _mount.Visible = !dead;
            PlaceHero();
        }
        if (_mountPlayer == null || dead) return;
        string? clip = moving ? _mountWalk ?? _mountStand : _mountStand ?? _mountWalk;
        _mountPlayer.SpeedScale = moving ? _mountRate : _mountStand == null ? 0 : 1;
        if (clip != null && (_mountPlayer.CurrentAnimation != clip || !_mountPlayer.IsPlaying())) _mountPlayer.Play(clip);
    }

    private void Clear()
    {
        foreach (var n in _parts) n.QueueFree();
        _parts.Clear();
        _mount?.QueueFree();
        _mount = null;
        _mountPlayer = null;
        _lift = 0;
        _down = false;
    }

    private void PlaceHero() => _hero.Position = new Vector3(_hero.Position.X, _heroY + Lift, _hero.Position.Z);

    private void AddMount(int id, LookUnitArt art)
    {
        if (NgoaiHinhRules.Mount(id) is not { } spec) return;
        var model = VfxSidecarLoader.LoadModelWithMdxEmitters(Path.Combine(_rawDir, "models", art.Model));
        if (model == null) return;
        // Giữ đúng tương quan người và thú của map gốc, theo cỡ nhân vật trong game này.
        float unit = _hero.Scale.Y / NgoaiHinhCatalog.Get(_rawDir).HeroScale.GetValueOrDefault(_b2, .9f);
        model.Name = "Mount";
        model.Scale = Vector3.One * (art.Scale > 0 ? art.Scale : 1) * unit;
        _modelRoot.AddChild(model);
        _mount = model;
        _lift = Mathf.Max(0, NgoaiHinhRules.RideHeight(id, _b2) / Wc3PerMeter * unit);
        _mountRate = (float)spec.AnimSpeed;
        _mountPlayer = ActorAnimator.FindAnimationPlayer(model);
        if (_mountPlayer == null) return;
        _mountPlayer.PlaybackDefaultBlendTime = .15;
        _mountStand = ActorAnimator.StandClip(_mountPlayer);
        _mountWalk = ActorAnimator.WalkClip(_mountPlayer);
        if ((_mountStand ?? _mountWalk) is { } first) _mountPlayer.Play(first);
    }

    private void AddPart(Node3D parent, Node3D body, WeaponPart part, PartKind kind)
    {
        if (HeroWeaponMounter.Attach(parent, body, part, _rawDir, kind) is not { } node) return;
        if (kind == PartKind.Look && ActorAnimator.FindAnimationPlayer(node) is { } ap && (ActorAnimator.StandClip(ap) ?? FirstClip(ap)) is { } clip)
        {
            ap.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.Linear;
            ap.Play(clip);
        }
        if (parent == _modelRoot) _parts.Add(node);
    }

    private static string? FirstClip(AnimationPlayer ap) => ap.GetAnimationList() is { Length: > 0 } all ? all[0] : null;
}
