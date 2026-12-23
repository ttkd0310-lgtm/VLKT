using System.Collections.Generic;
using Godot;

namespace VLKT.Presentation;

/// <summary>Thanh kiếm sáng dưới chân mỗi người đang ngự kiếm (nội dung "Mở rộng").</summary>
public partial class FlyingSwords : Node3D
{
    private const float BladeScale = .7f, BackMeters = -.7f, HoverMeters = .1f, BobMeters = .12f;
    private readonly Dictionary<string, (Node3D sword, bool used)> _swords = new();
    private readonly List<string> _gone = new();
    private double _time;
    public System.Func<string> RawDir = () => "";

    /// <summary>Gọi mỗi khung cho từng người đang bay; <paramref name="yaw"/> là hướng mặt.</summary>
    public void Carry(string key, Vector3 rider, float yaw)
    {
        if (!_swords.TryGetValue(key, out var ride)) { ride.sword = Forge(); AddChild(ride.sword); }
        ride.sword.Position = rider + Vector3.Down * (HoverMeters + BobMeters * .5f * (1 + Mathf.Sin((float)_time * 2.2f)));
        ride.sword.Rotation = new Vector3(0, yaw, 0);
        _swords[key] = (ride.sword, true);
    }

    public void Tick(double delta)
    {
        if (_swords.Count == 0) return;
        _time += delta;
        _gone.Clear();
        foreach (var (key, ride) in _swords) if (!ride.used) _gone.Add(key);
        foreach (var key in _gone) { _swords[key].sword.QueueFree(); _swords.Remove(key); }
        _gone.Clear();
        _gone.AddRange(_swords.Keys);
        foreach (var key in _gone) _swords[key] = (_swords[key].sword, false);
    }

    /// <summary>Kiếm có sẵn trong map gốc, lưỡi chĩa theo +X là hướng mặt của nhân vật khi góc quay bằng 0.</summary>
    private Node3D Forge()
    {
        var root = new Node3D { Name = "FlyingSword" };
        if (VfxSidecarLoader.LoadModelWithVfx(System.IO.Path.Combine(RawDir(), "models", "war3mapImported", "VK_kiemclts.glb")) is { } sword)
        {
            sword.Scale = Vector3.One * BladeScale;
            sword.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
            sword.Position = new Vector3(BackMeters, 0, 0);
            root.AddChild(sword);
        }
        root.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(3.6f, 1.1f) }, Position = new Vector3(-.4f, -.05f, 0), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(.45f, .85f, 1f, .35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoTexture = Glow()
            }
        });
        return root;
    }

    private static GradientTexture2D Glow() => new()
    {
        Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1, .5f),
        Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0) } }
    };
}
