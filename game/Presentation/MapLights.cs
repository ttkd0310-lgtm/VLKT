using Godot;
using VLKT.World;
using System.Collections.Generic;

namespace VLKT.Presentation;

/// <summary>Chia sẻ đèn cục bộ giữa các trụ đèn có sẵn. Chỉ chọn lại khi camera dịch chuyển.</summary>
internal sealed class MapLights
{
    private readonly List<(Vector3 pos, bool tall)> _points = new();
    private readonly List<(float distance, int index)> _nearest = new();
    private readonly OmniLight3D[] _pool = new OmniLight3D[12];
    private readonly WorldManager _land;
    private readonly MeshInstance3D[] _halos = new MeshInstance3D[12];
    private readonly ShaderMaterial _halo = new() { Shader = GD.Load<Shader>("res://Presentation/Shaders/lantern_halo.gdshader") };
    private Vector3 _last = Vector3.Inf;
    private string _zone = "";
    private int _used;

    public MapLights(Node3D group, WorldManager land)
    {
        _land = land;
        foreach (var (transform, tall) in land.LampPosts())
        {
            var offset = tall ? new Vector3(.46f,4.25f,0) : new Vector3(0,.61f,0);
            _points.Add((transform * offset,tall));
        }
        for (int i=0; i<_pool.Length; i++)
        {
            var lamp = new OmniLight3D { Visible = false, ShadowEnabled = false,
                LightColor = new Color("ffb15d"), OmniAttenuation = 1.2f };
            group.AddChild(lamp);
            _pool[i] = lamp;
            var glow = new MeshInstance3D {
                Mesh = new QuadMesh { Size = Vector2.One * 2.15f, Material = _halo },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            lamp.AddChild(glow);
            _halos[i] = glow;
        }
    }

    public void Update(Vector3 focus, float level, float time)
    {
        if (level < .002f)
        {
            for (int i=0; i<_used; i++) _pool[i].Visible = false;
            _used = 0;
            _last = Vector3.Inf;
            return;
        }
        var zone = _land.CurrentZone;
        if (_last.DistanceSquaredTo(focus) > 2.25f || _zone != zone.Id)
        {
            _zone = zone.Id;
            _last = focus;
            _nearest.Clear();
            for (int i=0; i<_points.Count; i++)
            {
                var p = _points[i].pos;
                float d = p.DistanceSquaredTo(focus);
                if (d > 55f*55f) continue;
                if (zone.HasWc3Bounds && !zone.ContainsWc3(p.X/TerrainData.Wc3ToGodotScale,-p.Z/TerrainData.Wc3ToGodotScale)) continue;
                _nearest.Add((d,i));
            }
            _nearest.Sort();
        }
        _halo.SetShaderParameter(Interned.Name("lit"),level*2.3f);
        int budget = UI.UiSettings.AppliedQuality == Core.GraphicsQuality.Low ? 4 : _pool.Length;
        int count = Mathf.Min(budget,_nearest.Count);
        for (int i=count; i<_used; i++) _pool[i].Visible = false;
        _used = count;
        for (int i=0; i<count; i++)
        {
            var (p,tall) = _points[_nearest[i].index];
            var light = _pool[i];
            _halos[i].Scale = Vector3.One * (tall ? 1.35f : .62f);
            light.Position = p;
            light.Visible = true;
            light.OmniRange = tall ? 10.4f : 4.9f;
            float fade = 1f - Mathf.SmoothStep(40f,53f,focus.DistanceTo(p));
            light.LightEnergy = level * fade * (tall ? 7.2f : 2.25f) * (1f + .035f*Mathf.Sin(p.X+time*4.9f));
        }
    }
}
