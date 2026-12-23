using Godot;
using VLKT.Core;
using VLKT.World;

namespace VLKT.Presentation;

/// <summary>Giờ cục bộ cho cảnh ngoài trời. Có <see cref="SharedHours"/> thì theo giờ chung của phòng.</summary>
public partial class GraphicsUpgrade
{
    /// <summary>Tổng số giờ chung do host giữ (nội dung "Mở rộng"); null = máy này tự chạy.</summary>
    public System.Func<double?> SharedHours = () => null;
    private Wc3Camera? _view;
    private WorldManager? _land;
    private CityLanterns? _lamps;
    private MultiMeshInstance3D? _rainField;
    private ShaderMaterial? _rainMaterial;
    private readonly WorldClimate _climate = new();
    private MultiMeshInstance3D? _snowField;
    private ShaderMaterial? _snowMaterial;
    public bool OutdoorScene => _climate.Outside;
    public float SnowIntensity { get; private set; }
    private float _outdoorMix;
    private float _lightUpdate;
    private float _drying;
    private float _elapsed;
    private bool _wasOutside;
    public float PollinatorActivity { get; private set; } = 1f;
    public float RainIntensity { get; private set; }
    public float RoadWetness { get; private set; }

    public void StartOutdoorCycle(WorldManager land, Wc3Camera view)
    {
        var args = OS.GetCmdlineUserArgs();
        if (DisplayServer.GetName() == "headless" || System.Array.Exists(args,
                x => x is "host-dedicated" or "ui-capture" or "static-sky")) return;
        _land = land;
        _view = view;
        DayLengthSeconds = 720f;
        TimeOfDayHours = 16.5f;
        EnableDayNightCycle = true;
        _lamps = new CityLanterns(this, land);
        TickOutdoor(0f);
    }

    private static float Window(float h, float a, float b, float c, float d) =>
        Mathf.SmoothStep(a, b, h) * (1f - Mathf.SmoothStep(c, d, h));

    private void TickOutdoor(float dt)
    {
        if (_land == null || _view == null || _lamps == null) return;
        _elapsed += dt;
        float h = TimeOfDayHours;
        float prev = _outdoorMix;
        _outdoorMix = Mathf.MoveToward(prev, _climate.Outside && EnableDayNightCycle ? 1f : 0f,
            dt / Mathf.Max(0.1f, RegionBlendSeconds));
        float mix = _outdoorMix;
        var focus = _view.GlobalPosition;
        _climate.Update(_land.Terrain,focus,dt);
        float cold = _climate.Cold;
        float dry = _climate.Aridity;
        float shower = SharedHours() is { } shared ? (float)WorldClock.Shower(shared) : Window(h, 19.65f, 20.05f, 21.65f, 22.25f)
            + 0.58f * Window(h, 12.7f, 13.15f, 13.65f, 14.1f);
        float automatic = Weather == WeatherMode.Clear ? mix : 0f;
        RainIntensity = automatic * shower * (1f - cold) * (1f - .59f*dry);
        SnowIntensity = automatic * cold * (.38f + .62f*shower);
        float precipitation = RainIntensity + SnowIntensity;
        // Mặt đường còn ướt một lúc sau khi mưa ngừng.
        _drying = Mathf.MoveToward(_drying, Mathf.Min(1f, RainIntensity * 1.65f),
            dt * (RainIntensity > 0.15f ? 0.28f : 0.036f));
        RoadWetness = mix * _drying * (1f - cold);
        if (!_climate.Outside) PollinatorActivity = 0;
        if (mix == 0 && !_wasOutside) return;
        _wasOutside = mix > 0;
        PollinatorActivity = Mathf.Lerp(_climate.Outside ? 1f : 0f, Window(h, 5.9f, 7.4f, 17.6f, 18.9f) *
            (1f - cold) * (1f - Mathf.SmoothStep(.06f,.53f,precipitation)), mix);
        float day = Window(h, 5.1f, 6.95f, 17.25f, 19.45f);
        float night = 1f - day;
        float gold = Window(h, 5.0f, 6.15f, 6.9f, 9.1f) + Window(h, 15.4f, 17.45f, 18.0f, 19.35f);
        float fog = Window(h, 4.3f, 5.65f, 6.8f, 8.65f);
        _lamps.Update(focus, mix * (1f - Window(h, 5.7f, 7.1f, 17.35f, 18.7f)), _elapsed,
            _wasOutside, _climate.Overworld);
        UpdateField(focus, RainIntensity, false, ref _rainField, ref _rainMaterial);
        UpdateField(focus, SnowIntensity, true, ref _snowField, ref _snowMaterial);
        _lightUpdate -= dt;
        if (_lightUpdate > 0f && prev == mix && mix > 0f) return;
        _lightUpdate = .085f;
        if (mix == 0f)
        {
            _drying = 0f;
            _land.SetSurfaceWeather(0, 0, 0);
            ApplyProfile(CurrentProfile);
            return;
        }
        float storm = RainIntensity + .38f*SnowIntensity;
        float altitude = Mathf.Max(0f, Mathf.Cos((h - 12f) * Mathf.Pi / 12f));
        var p = CurrentProfile;
        float pitch = Mathf.Lerp(-.49f, p.SunPitch, altitude) - .38f * night;
        float yaw = p.SunYaw + .96f * Mathf.Sin((h - 12f) * Mathf.Pi / 12f);
        SunLight.Rotation = new Vector3(Mathf.Lerp(p.SunPitch,pitch,mix), Mathf.Lerp(p.SunYaw,yaw,mix), 0f);
        SunLight.LightEnergy = p.SunEnergy * Mathf.Lerp(1f, (.42f + day*.44f + altitude*.14f) * (1f - storm*.5f), mix);
        SunLight.LightColor = p.SunColor.Lerp(new Color(1f,.62f,.32f), gold*mix)
            .Lerp(new Color(.49f,.64f,.97f), night*mix).Lerp(new Color(.67f,.76f,.88f),storm*.45f)
            .Lerp(new Color(.78f,.88f,1f),cold*mix*day*.56f)
            .Lerp(new Color(1f,.83f,.65f),dry*day*mix*.36f);
        SunLight.ShadowOpacity = p.ShadowOpacity * (1f - storm*.7f) * (1f + gold*.33f*mix);

        var sky = p.SkyTop.Lerp(new Color(.45f,.42f,.6f), gold).Lerp(new Color(.06f,.105f,.25f),night);
        var horizon = p.SkyHorizon.Lerp(new Color(1f,.54f,.27f),gold).Lerp(new Color(.17f,.26f,.45f),night);
        _skyMaterial.SkyTopColor = p.SkyTop.Lerp(sky,mix);
        _skyMaterial.SkyHorizonColor = p.SkyHorizon.Lerp(horizon,mix);
        _skyMaterial.GroundHorizonColor = p.GroundHorizon.Lerp(horizon,mix);
        _skyMaterial.GroundBottomColor = p.GroundBottom.Lerp(new Color(.07f,.10f,.18f),night*mix);
        var env = WorldEnv.Environment;
        env.AmbientLightColor = p.AmbientColor.Lerp(new Color(.42f,.56f,.81f),night*mix);
        env.AmbientLightEnergy = p.AmbientEnergy * (1f - mix * (.32f*night + .16f*gold + .12f*storm));
        env.TonemapExposure = p.Exposure * (1f + mix * (.05f*gold + .09f*night));
        // Giữ nền đủ sáng để đọc mục tiêu trong vùng chiến đấu không có đèn.
        float fieldLight = _climate.Overworld ? .07f : .20f;
        env.TonemapExposure *= 1f + fieldLight * night * mix * (1f - cold);
        env.GlowIntensity = p.GlowIntensity + .35f*night*mix;
        float mist = _climate.Mist;
        float haze = mix * ((.23f*fog + .14f*storm + .046f*gold + .043f*night)*(1f-.43f*dry)
            + mist*(.06f+.09f*fog) + cold*.067f);
        env.VolumetricFogAlbedo = p.VolumetricAlbedo.Lerp(new Color(.49f,.61f,.88f),night*mix);
        float depth = _view.Distance;
        float blend = Mathf.SmoothStep(0f,.04f,haze);
        env.FogEnabled = p.UsesFog || haze > .0005f;
        env.FogDensity = Mathf.Lerp(p.FogDensity,haze,blend);
        env.FogDepthBegin = Mathf.Lerp(p.FogDepthBegin,depth*.78f,blend);
        env.FogDepthEnd = Mathf.Lerp(p.FogDepthEnd,depth*1.38f,blend);
        var pale = new Color(.96f,.79f,.66f).Lerp(new Color(.73f,.85f,1f),Mathf.Max(cold,mist));
        env.FogLightColor = p.FogColor.Lerp(pale.Lerp(new Color(.20f,.31f,.49f),night),blend);
        _land.SetSurfaceWeather(RoadWetness, RainIntensity, mix*day*(1f-precipitation)*.16f);
    }

    private void UpdateField(Vector3 center, float strength, bool snow,
        ref MultiMeshInstance3D? field, ref ShaderMaterial? material)
    {
        if (strength < .003f)
        {
            if (field is { Visible: true }) field.Visible = false;
            return;
        }
        if (field == null)
        {
            material = new ShaderMaterial { Shader = GD.Load<Shader>(snow ? "res://Presentation/Shaders/snowfall.gdshader" : "res://Presentation/Shaders/showers.gdshader") };
            var streaks = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new QuadMesh { Size = Vector2.One, Material = material },
                InstanceCount = snow ? 3800 : 7200,
                CustomAabb = new Aabb(new Vector3(-50,-8,-50),new Vector3(100,32,100))
            };
            for (int i = 0; i < streaks.InstanceCount; i++)
                streaks.SetInstanceTransform(i,Transform3D.Identity);
            field = new MultiMeshInstance3D { Name = snow ? "Snow" : "Rain", Multimesh = streaks,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(field);
        }
        if (!field.Visible) field.Visible = true;
        field.GlobalPosition = center;
        float budget = field.Multimesh.InstanceCount * (UI.UiSettings.AppliedQuality switch { GraphicsQuality.Low => .33f, GraphicsQuality.Medium => .62f, _ => 1f });
        float width = Mathf.Clamp(_view!.Distance*1.65f, 34f, 88f);
        field.Multimesh.VisibleInstanceCount = (int)(budget * (.24f + .76f * strength));
        material!.SetShaderParameter(Interned.Name("strength"), strength);
        material.SetShaderParameter(Interned.Name("width_m"), width);
        material.SetShaderParameter(Interned.Name("seconds"), _elapsed);
    }
}
