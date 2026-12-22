using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Danh mục hồ sơ không khí theo mã khu (<c>ZoneDefinition.Id</c>).
/// Khu chưa có hồ sơ riêng dùng <see cref="Default"/> — giữ nguyên diện mạo cũ của game.
/// </summary>
public static class RegionAtmosphereCatalog
{
    /// <summary>Diện mạo gốc (tương đương GraphicsUpgrade trước khi có hồ sơ khu, giờ 11:30, trời quang).</summary>
    public static readonly RegionAtmosphereProfile Default = new();

    /// <summary>
    /// Núi Thiếu Lâm: thiền, uy nghiêm. Nắng sớm xiên thấp màu mật ong, bóng dài;
    /// vùng chơi trong, phần xa nhạt dần như mực loãng, chút sương sát đất; tia nắng mỏng trong sương thể tích;
    /// lá thông khô rơi và bụi hương lấp lánh. Tông đất ấm, giảm bão hoà nhẹ, tăng tương phản.
    /// </summary>
    public static readonly RegionAtmosphereProfile ThieuLam = new()
    {
        Id = "thieu_lam_son",
        SunPitch = Mathf.DegToRad(-34f),
        SunYaw = Mathf.DegToRad(38f),
        SunEnergy = 1.32f,
        SunColor = new Color(1.0f, 0.84f, 0.62f),
        ShadowOpacity = 0.62f,

        SkyTop = new Color(0.36f, 0.50f, 0.66f),
        SkyHorizon = new Color(0.90f, 0.82f, 0.68f),
        GroundHorizon = new Color(0.84f, 0.78f, 0.66f),
        GroundBottom = new Color(0.24f, 0.21f, 0.16f),

        AmbientColor = new Color(0.66f, 0.70f, 0.74f),
        AmbientEnergy = 0.50f,

        FogDensity = 0.62f,
        FogDepthBegin = 78f,
        FogDepthEnd = 240f,
        FogColor = new Color(0.82f, 0.84f, 0.82f),
        FogSunScatter = 0.22f,
        FogAerialPerspective = 0.4f,
        FogSkyAffect = 0.7f,
        FogHeightAboveGround = 1.6f,
        FogHeightDensity = 0f, // tắt: mốc độ cao lấy ở một điểm nên khu phủ cả map bị mù ở chỗ thấp

        VolumetricDensity = 0.0035f,
        VolumetricAlbedo = new Color(1.0f, 0.90f, 0.76f),
        VolumetricAnisotropy = 0.6f,

        Exposure = 1.0f,
        Contrast = 1.08f,
        Saturation = 0.92f,
        GlowIntensity = 0.34f,
        GlowBloom = 0.08f,

        // Bóng ngả xanh lạnh của núi, chỗ sáng ấm màu mật ong như nắng sớm; nhẹ để không lộ.
        GradeShadowTint = new Color(0.94f, 0.98f, 1.04f),
        GradeHighlightTint = new Color(1.04f, 1.0f, 0.93f),

        Particles = new[] { AmbientParticleKind.FallingLeaves, AmbientParticleKind.DustMotes },
    };

    // Các phòng kín giữ đèn trong nhà, độc lập với giờ ngoài trời.
    private static readonly RegionAtmosphereProfile Hall = Default with
    {
        Id = "hall", SunColor = new Color(1f,.79f,.55f), SunEnergy = .81f,
        AmbientSkyContribution = .28f, AmbientColor = new Color(.84f,.68f,.58f),
        AmbientEnergy = .71f, ShadowOpacity = .25f, GlowIntensity = .37f,
        Particles = new[] { AmbientParticleKind.DustMotes }
    };

    private static readonly RegionAtmosphereProfile Crypt = Default with
    {
        Id = "crypt", SunColor = new Color(.59f,.77f,.95f), SunEnergy = .62f,
        AmbientSkyContribution = .18f, AmbientColor = new Color(.53f,.63f,.79f),
        AmbientEnergy = .65f, FogDensity = .28f, FogDepthBegin = 34f, FogDepthEnd = 94f,
        FogColor = new Color(.32f,.4f,.5f), GlowIntensity = .45f
    };

    public static RegionAtmosphereProfile For(string zoneId) => zoneId switch
    {
        "thieu_lam_son" => ThieuLam,
        "sat_thu_duong" or "yen_tiec_long_mon" or "mat_that_su_mon" => Hall,
        "tan_lang" or "quy_mon_hoi_lang" or "cuu_tang_yeu_thap" or "tu_quang_cac" => Crypt,
        _ => Default,
    };
}
