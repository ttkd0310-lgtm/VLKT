using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>Vòng sáng ở điểm đạp gần nhân vật và cột sáng ở nơi cần tới (nội dung "Mở rộng").</summary>
public partial class ExplorationMarkers : Node3D
{
    private const float SightMeters = 45, RefreshSeconds = .25f;
    private static readonly Color Ring = new(.45f, .9f, 1f), Goal = new(1f, .82f, .3f);

    /// <summary>Độ cao mặt đất tại (x, z).</summary>
    public Func<float, float, float> Height = (_, _) => 0;
    public Func<ExplorationMap?> Map = () => null;
    public Func<(double X, double Z)?> Mark = () => null;
    /// <summary>Tên phím Khinh Công đang dùng.</summary>
    public Func<string> LeapKey = () => "C";

    private readonly Dictionary<(string Id, bool B), Node3D> _rings = new();
    private readonly HashSet<(string, bool)> _wanted = new();
    private readonly List<(string, bool)> _gone = new();
    private Node3D? _goal;
    private Label3D? _prompt;
    private double _wait;

    public void Tick(double delta, Vector3 hero)
    {
        ShowGoal();
        if ((_wait -= delta) > 0) return;
        _wait = RefreshSeconds;
        if (Map() is not { } map) return;
        _wanted.Clear();
        (float X, float Z)? near = null;
        foreach (var l in map.Leaps)
        {
            Want(l.Id, false, l.Ax, l.Az);
            Want(l.Id, true, l.Bx, l.Bz);
        }
        _gone.Clear();
        foreach (var key in _rings.Keys) if (!_wanted.Contains(key)) _gone.Add(key);
        foreach (var key in _gone) { _rings[key].QueueFree(); _rings.Remove(key); }
        ShowPrompt(near);

        void Want(string id, bool b, double x, double z)
        {
            double meters = double.Hypot(x - hero.X, z - hero.Z);
            if (meters > SightMeters) return;
            _wanted.Add((id, b));
            if (!_rings.ContainsKey((id, b))) _rings[(id, b)] = AddRing((float)x, (float)z);
            if (meters <= ExplorationRules.LeapReach) near = ((float)x, (float)z);
        }
    }

    private Node3D AddRing(float x, float z)
    {
        var root = new Node3D { Position = new Vector3(x, Height(x, z) + .1f, z) };
        root.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = .95f, OuterRadius = 1.1f, Rings = 32, RingSegments = 6 }, MaterialOverride = Glow(Ring, .85f) });
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .95f, BottomRadius = .95f, Height = 1.2f, CapTop = false, CapBottom = false }, Position = new Vector3(0, .6f, 0), MaterialOverride = Glow(Ring, .16f) });
        AddChild(root);
        return root;
    }

    private void ShowPrompt((float X, float Z)? at)
    {
        if (at is not { } p) { if (_prompt != null) _prompt.Visible = false; return; }
        if (_prompt == null)
        {
            _prompt = new Label3D
            {
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = true, PixelSize = FloatingTextPool.ScreenTextPixelSize,
                FontSize = 34, OutlineSize = 9, Modulate = Ring, OutlineModulate = new Color(0, 0, 0, .95f), RenderPriority = 12
            };
            AddChild(_prompt);
        }
        _prompt.Text = $"Hướng chuột sang vòng bên kia, bấm {LeapKey()} để bay qua";
        _prompt.Position = new Vector3(p.X, Height(p.X, p.Z) + 3.2f, p.Z);
        _prompt.Visible = true;
    }

    private void ShowGoal()
    {
        if (Mark() is not { } m) { if (_goal != null) _goal.Visible = false; return; }
        if (_goal == null)
        {
            _goal = new Node3D();
            _goal.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .5f, BottomRadius = .9f, Height = 30, CapTop = false, CapBottom = false }, Position = new Vector3(0, 15, 0), MaterialOverride = Glow(Goal, .4f) });
            _goal.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 2.7f, OuterRadius = 3f }, MaterialOverride = Glow(Goal, .8f) });
            AddChild(_goal);
        }
        float x = (float)m.X, z = (float)m.Z;
        var at = new Vector3(x, Height(x, z) + .1f, z);
        if (_goal.Position != at) _goal.Position = at;
        _goal.Visible = true;
    }

    private static StandardMaterial3D Glow(Color c, float alpha) => new()
    {
        AlbedoColor = new Color(c, alpha), EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 1.4f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };
}
