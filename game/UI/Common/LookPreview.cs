using System.Collections.Generic;
using System.IO;
using Godot;
using VLKT.Core;
using VLKT.Presentation;

namespace VLKT.UI;

/// <summary>Khung xem trước 3D: nhân vật của người chơi với ngoại hình thử, hoặc một hình đồng hành.</summary>
public partial class LookPreview : SubViewportContainer
{
    private const float HeroHeight = 1.9f, PetHeight = 1.6f;
    private SubViewport _viewport = null!;
    private Node3D _pivot = null!;
    private Camera3D _camera = null!;
    private NgoaiHinhView? _view;
    private ActorAnimator? _animator;
    private Node3D? _hero, _pet;
    private string _shown = "";
    /// <summary>false = giữ góc nhìn cố định để so nhiều món cạnh nhau.</summary>
    public bool Spin { get; set; } = true;

    public override void _Ready()
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        _viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        AddChild(_viewport);
        _camera = new Camera3D { Fov = 38 };
        _viewport.AddChild(_camera);
        _viewport.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), LightEnergy = 1.3f });
        _viewport.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(.05f, .09f, .1f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.8f, .9f, .9f), AmbientLightEnergy = .7f } });
        _pivot = new Node3D { RotationDegrees = new Vector3(0, -50, 0) };
        _viewport.AddChild(_pivot);
    }

    /// <summary>Hiện nhân vật <paramref name="sectKey"/> ("phái:nhánh") với ngoại hình <paramref name="look"/>.</summary>
    public void ShowHero(string sectKey, NgoaiHinhLook look, string rawDir)
    {
        string wanted = $"{sectKey}|{look.Encode()}";
        if (_shown == wanted || HeroModels.For(sectKey) is not { } glb) return;
        bool sameHero = _hero != null && _shown.StartsWith(sectKey + "|");
        _shown = wanted;
        _pet?.QueueFree();
        _pet = null;
        if (!sameHero && !BuildHero(sectKey, glb, rawDir)) return;
        _view!.Apply(look);
        Frame(_view.Riding ? 6.4f : 4.2f, _view.Riding ? 1.5f : 1.05f);
    }

    public void ShowPet(int id, string rawDir)
    {
        string wanted = $"pet|{id}";
        if (_shown == wanted || NgoaiHinhCatalog.Get(rawDir).Pets.GetValueOrDefault(id) is not { } art) return;
        _shown = wanted;
        DropAll();
        _pet = VfxSidecarLoader.LoadModelWithMdxEmitters(Path.Combine(rawDir, "models", art.Model));
        if (_pet == null) return;
        Fit(_pet, PetHeight);
        _pivot.AddChild(_pet);
        _animator = new ActorAnimator(_pet);
        Frame(3.6f, .85f);
    }

    private bool BuildHero(string sectKey, string glb, string rawDir)
    {
        DropAll();
        var model = VfxSidecarLoader.LoadModelWithMdxEmitters(Path.Combine(rawDir, "models", glb));
        if (model == null) return false;
        Fit(model, HeroHeight);
        _hero = new Node3D();
        _hero.AddChild(model);
        _pivot.AddChild(_hero);
        var parts = sectKey.Split(':', 2);
        _view = new NgoaiHinhView(_hero, model, glb, KinhMachCatalog.ResolveWc3SectIndex(parts[0], parts.Length > 1 ? parts[1] : ""), rawDir);
        _animator = new ActorAnimator(_hero);
        return true;
    }

    private void DropAll()
    {
        _hero?.QueueFree();
        _pet?.QueueFree();
        _hero = _pet = null;
        _view = null;
        _animator = null;
    }

    private void Fit(Node3D model, float height)
    {
        float raw = ModelBounds.MeasureInStandPose(model, this, out _, out _);
        if (raw > .1f) model.Scale = Vector3.One * (height / raw);
    }

    private void Frame(float distance, float height)
    {
        _camera.Position = new Vector3(0, height + .35f, distance);
        _camera.LookAt(new Vector3(0, height, 0));
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (Spin) _pivot.RotateY((float)delta * .5f);
        _view?.Update(false, false);
        if (_animator == null) return;
        _animator.Riding = _view?.Riding ?? false;
        _animator.Update(delta, "Stand", 0, false);
    }
}
