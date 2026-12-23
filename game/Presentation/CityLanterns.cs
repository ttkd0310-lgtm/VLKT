using Godot;
using System.Collections.Generic;
using VLKT.World;

namespace VLKT.Presentation;

/// <summary>Đèn lụa treo trên giá gỗ ở thành thị và cổng môn phái. Không tạo thân va chạm hoặc mục tiêu.</summary>
internal sealed class CityLanterns
{
    private readonly Node3D _group;
    private readonly MapLights _mapLights;
    private readonly List<(Node3D stand, Node3D silk, OmniLight3D light, float phase)> _stands = new();
    private readonly ShaderMaterial _silk = new() { Shader = GD.Load<Shader>("res://Presentation/Shaders/lantern.gdshader") };
    private readonly ShaderMaterial _glow = new() { Shader = GD.Load<Shader>("res://Presentation/Shaders/lantern_halo.gdshader") };
    private readonly StandardMaterial3D _wood = new() { AlbedoColor = new Color("61291c"), Roughness = .63f };
    private readonly StandardMaterial3D _bronze = new() { AlbedoColor = new Color("daa454"), Metallic = .42f, Roughness = .42f };
    private readonly StandardMaterial3D _thread = new() { AlbedoColor = new Color("dd2817"), Roughness = .81f };

    public CityLanterns(Node3D owner, WorldManager land)
    {
        var group = _group = new Node3D { Name = "CityLanterns" };
        owner.AddChild(group);
        _mapLights = new MapLights(group,land);
        // X, Z và hướng tay đỡ. Các đèn né lối giữa, NPC và cổng dịch chuyển.
        (float x, float z, int dir)[] anchors = {
            (-328.04f,325.55f,-1),(-317.92f,325.55f,1),(-313.76f,324.92f,1),(-307.64f,324.91f,-1),
            (-318.74f,331.35f,-1),(-314.22f,331.35f,-1),(-327.99f,316.48f,1),(-317.83f,316.48f,-1),
            (-313.73f,313.25f,-1),(-313.73f,302.41f,-1),(-313.73f,296.48f,-1),
            (-297.35f,325.08f,1),(-290.71f,325.08f,-1),(-285.14f,325.08f,-1),
            (-280.6f,341.57f,1),(-275.27f,341.57f,-1),(-280.6f,346.1f,1),(-275.27f,346.1f,-1),
            (-330.07f,331.45f,-1),(-341.95f,331.45f,1),(-330.07f,349.14f,-1),(-341.95f,349.14f,1),
            (-330.07f,356.93f,-1),(-341.95f,356.93f,1),(-325.55f,367.83f,1),(-316.48f,368.14f,-1),
            (-370.39f,298.37f,-1),(-377.82f,296.02f,1),
            // Cổng Thiếu Lâm, Dương Môn, Nga My, Võ Đang
            (-78.45f,325.2f,1),(-64.1f,325.2f,-1),(174.9f,420.8f,1),(189.2f,420.8f,-1),
            (240.7f,246.9f,1),(253.5f,246.9f,-1),(6.7f,217.8f,1),(17.8f,217.8f,-1),
            // Ngũ Độc, Côn Lôn, Thúy Yên và Minh Giáo
            (320.96f,135.91f,1),(329.13f,135.91f,-1),(196.4f,-149.4f,1),(209.6f,-149.4f,-1),
            (-53.4f,-406.7f,1),(-41.4f,-406.7f,-1),(-209.1f,-239.3f,1),(-195.5f,-239.3f,-1),
            // Phượng Tường, Đại Lý và cổng núi
            (61.1f,-74f,1),(61.1f,-65.6f,1),(96.3f,-84.2f,1),(104.9f,-84.2f,-1),
            (141.1f,-67.9f,-1),(141.1f,-59.9f,-1),(320.2f,-78.9f,1),(327.6f,-78.9f,-1),
            (-331.8f,68.75f,1),(-324.7f,69.25f,-1)
        };
        foreach (var (x,z,dir) in anchors)
        {
            var at = SeamlessWorldSwitch.Map(x,z);
            bool onBridge = z > 341 && z < 347 && x > -283 && x < -273;
            var y = land.SampleActorHeight(at.X, onBridge ? SeamlessWorldSwitch.Map(x,343.8f).Y : at.Y);
            // Mép bậc gỗ Ngũ Độc nằm cao hơn đáy sông, ngoài vùng cầu đi được.
            if (z == 135.91f) y = -1.39f;
            var stand = new Node3D { Position = new Vector3(at.X,y,at.Y), Visible = false };
            group.AddChild(stand);
            Part(stand, Rod(.068f,3.62f),_wood,0,1.81f);
            Part(stand, Rod(.14f,.35f),_bronze,0,.175f);
            Part(stand, Rod(.10f,.12f),_bronze,0,3.64f);
            Part(stand, new BoxMesh { Size = new Vector3(1.28f,.10f,.11f) },_wood,.40f*dir,3.41f);
            Part(stand, new BoxMesh { Size = new Vector3(.63f,.075f,.08f) },_wood,.23f*dir,3.17f)
                .Rotation = new Vector3(0,0,dir*.75f);
            var silk = new Node3D { Position = new Vector3(dir*.84f,3.39f,0) };
            stand.AddChild(silk);
            Part(silk,Rod(.016f,.27f),_bronze,0,-.13f);
            Part(silk,new SphereMesh { Radius=.399f, Height=.90f, RadialSegments=24, Rings=14 },_silk,0,-.62f);
            Part(silk,Rod(.213f,.093f),_bronze,0,-.247f);
            Part(silk,Rod(.205f,.09f),_bronze,0,-.99f);
            Part(silk,Rod(.043f,.36f),_thread,0,-1.21f);
            Part(silk,Rod(.058f,.07f),_bronze,0,-1.12f);
            Part(silk,new QuadMesh { Size = Vector2.One*2.74f },_glow,0,-.62f);
            var bulb = new OmniLight3D { Position = new Vector3(0,-.91f,.22f), LightColor = new Color("ff9340"),
                OmniRange = 6.7f, OmniAttenuation = 1.24f, ShadowEnabled = false, LightEnergy = 0 };
            silk.AddChild(bulb);
            _stands.Add((stand,silk,bulb,x*1.71f+z*.35f));
        }
    }

    private static CylinderMesh Rod(float r,float h) => new() { TopRadius=r, BottomRadius=r, Height=h, RadialSegments=10 };
    private static MeshInstance3D Part(Node3D parent, PrimitiveMesh mesh, Material mat,float x,float y)
    {
        mesh.Material = mat;
        var part = new MeshInstance3D { Position = new Vector3(x,y,0), Mesh = mesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(part);
        return part;
    }

    public void Update(Vector3 focus, float level, float time, bool active, bool overworld)
    {
        if (_group.Visible != active) _group.Visible = active;
        if (!active) return;
        _mapLights.Update(focus,level,time);
        _silk.SetShaderParameter(Interned.Name("lit"),level);
        _glow.SetShaderParameter(Interned.Name("lit"),level);
        float radius = UI.UiSettings.AppliedQuality == Core.GraphicsQuality.Low ? 22f : 42f;
        foreach (var (stand,silk,light,phase) in _stands)
        {
            float distance = stand.Position.DistanceTo(focus);
            bool nearby = overworld && distance < 70f;
            if (stand.Visible != nearby) stand.Visible = nearby;
            if (!nearby) continue;
            silk.Rotation = new Vector3(.043f*Mathf.Sin(2.4f*time+phase),0,
                .085f*Mathf.Sin(2.1f*time+phase)+.052f*Mathf.Sin(1.27f*time+phase*.3f));
            float amount = level*(1f-Mathf.SmoothStep(radius-7f,radius,distance));
            light.Visible = amount > .002f;
            if (light.Visible) light.LightEnergy = amount*(5.15f+.18f*Mathf.Sin(6f*time+phase)+.09f*Mathf.Sin(13f*time+phase));
        }
    }
}
