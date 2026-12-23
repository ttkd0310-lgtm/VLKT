using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

public enum WeatherMode { Clear, Rain, Snow }

/// <summary>
/// Forward+ graphics stack:
/// - Directional sun/moon light with soft cascaded shadows tuned to the WC3 camera range
/// - WorldEnvironment (tonemap, SSAO, sky-based ambient, color grading LUT, glow, fog, volumetric fog)
///   driven by a per-zone <see cref="RegionAtmosphereProfile"/>
/// - Smooth blend between zone profiles on zone change (<see cref="ApplyRegion"/>)
/// - Ambient particles per zone, optional day–night cycle and weather overlay
/// </summary>
public partial class GraphicsUpgrade : Node3D
{
    [Export] public bool EnableDayNightCycle { get; set; } = false;
    [Export] public float DayLengthSeconds { get; set; } = 360f;
    [Export] public float TimeOfDayHours { get; set; } = 11.5f; // 0..24
    [Export] public WeatherMode Weather { get; set; } = WeatherMode.Clear;
    [Export] public float RegionBlendSeconds { get; set; } = 2.5f;

    public DirectionalLight3D SunLight { get; private set; } = null!;
    public WorldEnvironment WorldEnv { get; private set; } = null!;
    public RegionAtmosphereProfile CurrentProfile { get; private set; } = RegionAtmosphereCatalog.Default;

    private GpuParticles3D? _weatherParticles;
    private ProceduralSkyMaterial _skyMaterial = null!;
    private AmbientParticleField _ambientParticles = null!;
    private readonly RegionColorGradingLut _gradingLut = new();
    private RegionAtmosphereProfile _blendFrom = RegionAtmosphereCatalog.Default;
    private RegionAtmosphereProfile _blendTo = RegionAtmosphereCatalog.Default;
    private float _blendElapsed;
    private float _blendDuration;
    private float _groundReferenceY;

    public override void _Ready()
    {
        SetupLighting();
        SetupEnvironment(ultraQuality: true);
        _ambientParticles = new AmbientParticleField { Name = "AmbientParticles" };
        AddChild(_ambientParticles);
        ApplyProfile(CurrentProfile);
        if (EnableDayNightCycle) ApplyTimeOfDay();
        ApplyQuality(VLKT.UI.UiSettings.AppliedQuality);
        VLKT.UI.UiSettings.QualityApplied += ApplyQuality;
    }

    private GraphicsQualityPreset _quality = GraphicsQualityPresets.For(GraphicsQuality.High);

    /// <summary>Áp mức chất lượng đồ hoạ: bóng, SSAO, glow, MSAA, sương thể tích (xem <see cref="GraphicsQualityPresets"/>).</summary>
    public void ApplyQuality(GraphicsQuality quality)
    {
        _quality = GraphicsQualityPresets.For(quality);
        if (SunLight != null)
        {
            SunLight.ShadowEnabled = _quality.Shadows;
            SunLight.DirectionalShadowMode = _quality.ShadowSplits >= 4
                ? DirectionalLight3D.ShadowMode.Parallel4Splits
                : DirectionalLight3D.ShadowMode.Parallel2Splits;
            SunLight.DirectionalShadowMaxDistance = _quality.ShadowMaxDistance;
        }
        if (WorldEnv?.Environment is { } env)
        {
            env.SsaoEnabled = _quality.Ssao;
            env.GlowEnabled = _quality.Glow;
            env.VolumetricFogEnabled = _quality.VolumetricFog && CurrentProfile.UsesVolumetricFog;
        }
        if (IsInsideTree())
            GetViewport().Msaa3D = _quality.Msaa3D >= 2 ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
    }

    public override void _ExitTree()
    {
        VLKT.UI.UiSettings.QualityApplied -= ApplyQuality;
        // Gỡ LUT khỏi Environment trước khi thoát để RenderingServer giải phóng texture 3D (tránh cảnh báo rò RID).
        if (WorldEnv?.Environment != null)
            WorldEnv.Environment.AdjustmentColorCorrection = null;
        _gradingLut.Dispose();
    }

    private void SetupLighting()
    {
        // Camera WC3 cách đất 18–85 m (mặc định 36 m), góc 56°: vùng nhìn thấy ở mặc định nằm khoảng 25–55 m.
        // Dồn 4 split vào 0–120 m (30 / 48 / 78 / 120 m) để hai split giữa phủ đúng vùng chơi với độ phân giải cao;
        // split gần dư ra nên bias thấp hơn mặc định mà không bị sọc bóng.
        SunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 120f,
            DirectionalShadowSplit1 = 0.25f,
            DirectionalShadowSplit2 = 0.40f,
            DirectionalShadowSplit3 = 0.65f,
            DirectionalShadowBlendSplits = true,
            DirectionalShadowFadeStart = 0.85f,
            ShadowBias = 0.04f,
            ShadowNormalBias = 0.9f,
            ShadowBlur = 1.4f
        };
        AddChild(SunLight);
    }

    public void SetupEnvironment(bool ultraQuality = true)
    {
        _skyMaterial = new ProceduralSkyMaterial();
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            // Radiance nhỏ: bầu trời thủ tục đổi màu liên tục khi chuyển khu, và ánh sáng nền chỉ cần tần số thấp.
            Sky = new Sky { SkyMaterial = _skyMaterial, RadianceSize = Sky.RadianceSizeEnum.Size64 },
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AdjustmentEnabled = true,
            AdjustmentBrightness = 1.0f,
            GlowEnabled = _quality.Glow,
            GlowHdrThreshold = 1.25f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            // SSAO bật ở mọi mức: mức vừa đủ làm chân tường, gốc cây, khe mái bám đất; ultra đậm và rộng hơn.
            SsaoEnabled = _quality.Ssao,
            SsaoRadius = ultraQuality ? 1.2f : 0.9f,
            SsaoIntensity = ultraQuality ? 1.1f : 0.8f,
            SsaoPower = 1.4f,
            SsaoDetail = 0.5f,
            SsaoLightAffect = 0.08f,
            SsilEnabled = false,
            SdfgiEnabled = false,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            VolumetricFogLength = 80f,
        };

        if (WorldEnv == null)
        {
            WorldEnv = new WorldEnvironment { Name = "WorldEnvironment", Environment = env };
            AddChild(WorldEnv);
        }
        else
        {
            WorldEnv.Environment = env;
        }
        if (SunLight != null) ApplyProfile(CurrentProfile);
    }

    /// <summary>
    /// Đổi không khí sang hồ sơ của khu <paramref name="zoneId"/>.
    /// <paramref name="groundReferenceY"/> là cao độ mặt đất điểm vào khu, làm mốc cho sương sát đất.
    /// </summary>
    public void ApplyRegion(string zoneId, float groundReferenceY, bool instant = false)
    {
        _climate.Enter(zoneId, instant);
        if (instant || !_climate.Outside) _outdoorMix = _climate.Outside ? 1f : 0f;
        _lightUpdate = 0;
        var target = RegionAtmosphereCatalog.For(zoneId);
        _groundReferenceY = groundReferenceY;
        _blendFrom = CurrentProfile;
        _blendTo = target;
        _blendElapsed = 0f;
        _blendDuration = instant ? 0f : RegionBlendSeconds;
        _ambientParticles.SetKinds(target.Particles);
        if (instant) ApplyProfile(target);
        // Dừng ngay hạt ngoài trời khi chuyển vào phòng, kể cả trước khung hình kế.
        if (_view != null && !_climate.Outside) TickOutdoor(0f);
    }

    /// <summary>Áp ngay một hồ sơ tuỳ ý (dùng khi tinh chỉnh/chụp so sánh), bỏ qua danh mục khu.</summary>
    public void PreviewProfile(RegionAtmosphereProfile profile, float groundReferenceY)
    {
        _groundReferenceY = groundReferenceY;
        _blendFrom = _blendTo = profile;
        _ambientParticles.SetKinds(profile.Particles);
        ApplyProfile(profile);
    }

    public void SetWeather(WeatherMode mode)
    {
        Weather = mode;
        if (_weatherParticles != null && IsInstanceValid(_weatherParticles))
        {
            _weatherParticles.QueueFree();
            _weatherParticles = null;
        }
        if (mode == WeatherMode.Clear) return;

        var mat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(32f, 1f, 32f),
            Direction = new Vector3(0f, -1f, 0f),
            InitialVelocityMin = mode == WeatherMode.Rain ? 18f : 2.5f,
            InitialVelocityMax = mode == WeatherMode.Rain ? 24f : 4.0f,
            Gravity = new Vector3(0f, mode == WeatherMode.Rain ? -12f : -1.2f, 0f),
            Color = mode == WeatherMode.Rain ? new Color(0.75f, 0.85f, 1f, 0.45f) : new Color(0.96f, 0.98f, 1f, 0.85f)
        };
        var mesh = mode == WeatherMode.Rain
            ? (Mesh)new BoxMesh { Size = new Vector3(0.03f, 0.7f, 0.03f) }
            : new SphereMesh { Radius = 0.08f, Height = 0.16f };

        _weatherParticles = new GpuParticles3D
        {
            Name = "WeatherParticles",
            Amount = mode == WeatherMode.Rain ? 600 : 400,
            Lifetime = 2.5f,
            Position = new Vector3(0, 22f, 0),
            ProcessMaterial = mat,
            DrawPass1 = mesh
        };
        AddChild(_weatherParticles);
    }

    public override void _Process(double delta)
    {
        if (!ReferenceEquals(CurrentProfile, _blendTo))
        {
            _blendElapsed += (float)delta;
            float t = _blendDuration <= 0f ? 1f : _blendElapsed / _blendDuration;
            // smoothstep cho cảm giác chuyển cảnh mềm ở hai đầu
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f));
            ApplyProfile(t >= 1f ? _blendTo : RegionAtmosphereProfile.Lerp(_blendFrom, _blendTo, eased));
        }

        if (_view != null)
        {
            if (SharedHours() is { } shared) TimeOfDayHours = (float)WorldClock.Hour(shared);
            else if (EnableDayNightCycle && DayLengthSeconds > 0)
                TimeOfDayHours = (TimeOfDayHours + (float)delta * 24f / DayLengthSeconds) % 24f;
            TickOutdoor((float)delta);
            return;
        }
        if (!EnableDayNightCycle || DayLengthSeconds <= 0) return;
        TimeOfDayHours = (TimeOfDayHours + (float)delta * (24f / DayLengthSeconds)) % 24f;
        ApplyTimeOfDay();
    }

    private void ApplyProfile(RegionAtmosphereProfile p)
    {
        CurrentProfile = p;
        SunLight.Rotation = new Vector3(p.SunPitch, p.SunYaw, 0f);
        SunLight.LightEnergy = p.SunEnergy;
        SunLight.LightColor = p.SunColor;
        SunLight.ShadowOpacity = p.ShadowOpacity;

        _skyMaterial.SkyTopColor = p.SkyTop;
        _skyMaterial.SkyHorizonColor = p.SkyHorizon;
        _skyMaterial.GroundHorizonColor = p.GroundHorizon;
        _skyMaterial.GroundBottomColor = p.GroundBottom;

        var env = WorldEnv.Environment;
        env.AmbientLightColor = p.AmbientColor;
        env.AmbientLightEnergy = p.AmbientEnergy;
        env.AmbientLightSkyContribution = p.AmbientSkyContribution;
        env.TonemapExposure = p.Exposure;
        env.AdjustmentContrast = p.Contrast;
        env.AdjustmentSaturation = p.Saturation;
        env.GlowIntensity = p.GlowIntensity;
        env.GlowBloom = p.GlowBloom;
        env.AdjustmentColorCorrection = _gradingLut.For(p.GradeShadowTint, p.GradeHighlightTint);

        env.FogEnabled = p.UsesFog;
        env.FogDensity = p.FogDensity;
        env.FogDepthBegin = p.FogDepthBegin;
        env.FogDepthEnd = p.FogDepthEnd;
        env.FogLightColor = p.FogColor;
        env.FogSunScatter = p.FogSunScatter;
        env.FogAerialPerspective = p.FogAerialPerspective;
        env.FogSkyAffect = p.FogSkyAffect;
        env.FogHeight = _groundReferenceY + p.FogHeightAboveGround;
        env.FogHeightDensity = p.FogHeightDensity;

        env.VolumetricFogEnabled = p.UsesVolumetricFog && _quality.VolumetricFog;
        env.VolumetricFogDensity = p.VolumetricDensity;
        env.VolumetricFogAlbedo = p.VolumetricAlbedo;
        env.VolumetricFogAnisotropy = p.VolumetricAnisotropy;
    }

    private void ApplyTimeOfDay()
    {
        float sunAngle = ((TimeOfDayHours - 6f) / 24f) * Mathf.Tau;
        float elevation = Mathf.Sin(sunAngle);
        SunLight.Rotation = new Vector3(-Mathf.Clamp(elevation * 0.95f, -1.1f, 1.15f) - 0.30f, 0.55f, 0f);

        bool isDay = elevation > 0f;
        SunLight.LightEnergy = isDay ? Mathf.Lerp(0.55f, 1.08f, elevation) : 0.32f;
        SunLight.LightColor = isDay
            ? new Color(1.0f, Mathf.Lerp(0.90f, 0.98f, elevation), Mathf.Lerp(0.84f, 0.95f, elevation))
            : new Color(0.45f, 0.58f, 0.85f);
    }
}
