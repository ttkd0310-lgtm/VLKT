using System;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Mdx;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Danh mục hiệu ứng dựng sẵn cho kiểu thay thế <c>"kind": "preset"</c> trong vfx-custom/overrides.json.
/// Tên preset là chung (không gắn với kỹ năng nào); overrides.json quyết định model gốc nào dùng preset nào.
/// </summary>
public static partial class NativeVfxPresets
{
    private const float FormationRadius = 7.8125f;

    public static readonly string[] Names =
    {
        "lightning_strike", "lightning_strike_cloud", "lightning_strike_heavy", "thunder_nova", "thunder_nova_cloud", "lightning_burst",
        "charge_orb", "lightning_orb_missile", "storm_aura", "wind_aura",
        "formation_metal", "formation_water", "formation_wood", "formation_fire", "formation_earth",
        "gather_metal", "gather_water", "gather_wood", "gather_fire", "gather_earth",
        "five_element_gather", "five_element_merge", "five_element_aura", "five_element_burst", "five_element_missile",
        "chain_seal", "blink_depart", "blink_arrive", "smoke_veil", "brush_stroke", "brush_hit",
        "none", "gu_hand_beetle", "gu_hand_fly", "gu_hand_blood", "gu_hand_silk", "gu_hand_moth", "gu_hand_centipede", "gu_hand_jade", "gu_hand_shadow",
        "gu_deliver_poison", "gu_deliver_blood", "gu_deliver_jade", "silk_thread", "silk_burst", "claw_marks", "gu_stream", "gu_swarm_zone", "shadow_web",
        "gu_crawl", "gu_cling_wind", "gu_cling_bite", "gu_cling_web", "blood_veins", "silk_cocoon_back", "silk_ankles", "silk_wrists", "silk_bound",
        "claw_wounds", "moth_powder", "moth_orbit", "centipede_guard", "cocoon_shell", "jade_gu",
        "water_draw", "water_blade", "water_cut", "heaven_sound",
        "moon_song", "dew_song", "petal_song", "raven_song", "scent_song", "wing_wheel", "tide_wave", "jade_cut", "tide_cut",
        "dew_seal", "dew_seal_frost", "dew_weigh", "petal_daze", "petal_daze_long", "petal_shed", "raven_drag", "raven_bind", "scent_daze",
        "tide_ankles", "tide_mark", "jade_wound", "raven_cloak", "water_film",
    };

    public static NativePreset? Create(string name) => name switch
    {
        // Một tia trời, sóng 1.8 (vừa vùng nổ Thiên Lôi Phù r 1.875).
        "lightning_strike" => new LightningImpactPreset(new(1, 1f, 0, 0, 1.8f, false, 0, 0, 0, -1, 1.1f, 0.05f, 6f, 1.1f, 28, 0)),
        // Như lightning_strike nhưng tia giáng từ đáy mây thấp (6.5 m), cho chiêu có mây giông phía trên (thunder_nova_cloud).
        "lightning_strike_cloud" => new LightningImpactPreset(new(1, 1f, 0, 0, 1.8f, false, 0, 0, 0, -1, 1.1f, 0.03f, 6f, 1.1f, 24, 0, SkyHeight: 6.5f)),
        // Ba tia trời chạm lệch nhịp 0.06 s, sóng + vòng nghiêng 3.1.
        "lightning_strike_heavy" => new LightningImpactPreset(new(3, 1.5f, 1.5f, 0.06f, 3.1f, false, 0, 0, 0, -1, 3.1f, 0.14f, 9f, 1.8f, 50, 35)),
        // Tia trời xuống tâm, nổ nova: sáu tia bò mặt đất, hạt phụt thẳng lên.
        "thunder_nova" => new LightningImpactPreset(new(1, 1.3f, 0, 0, 3f, true, 6, 2.6f, 0.15f, -1, 2.8f, 0.12f, 9f, 1.6f, 36, 100)),
        // Nova dưới một đám mây giông bán kính 3.6 m ở độ cao 6.5 m; gọi mỗi đợt thì mây các đợt nối nhau thành mây liền.
        "thunder_nova_cloud" => new LightningImpactPreset(new(1, 1.1f, 0, 0, 2.6f, true, 6, 2.4f, 0.15f, -1, 2.8f, 0.06f, 9f, 1.4f, 30, 70, SkyHeight: 6.5f, CloudRadius: 3.6f)),
        // Cầu điện nổ ngang hông (Arc Urchin): tám tia cắm xuống đất quanh điểm nổ.
        "lightning_burst" => new LightningImpactPreset(new(0, 0.8f, 0, 0, 1.5f, false, 8, 1.8f, 0.7f, -1, 0, 0.04f, 6f, 1f, 20, 24)),
        "charge_orb" => new ChargeOrbPreset(),
        "lightning_orb_missile" => new LightningOrbMissilePreset(),
        "storm_aura" => new StormAuraPreset(),
        "wind_aura" => new WindAuraPreset(),
        // Năm trận pháp ngũ hành phủ vùng bán kính 7.8125 m (radius jass 500/64), đợt 1 s, sống theo hold của bước.
        "formation_metal" => new MetalFormationPreset(FormationRadius, 1f),
        "formation_water" => new WaterFormationPreset(FormationRadius, 1f),
        "formation_wood" => new WoodFormationPreset(FormationRadius, 1f),
        "formation_fire" => new FireFormationPreset(FormationRadius, 1f),
        "formation_earth" => new EarthFormationPreset(FormationRadius, 1f),
        // Tụ khí một hệ quanh người khi gồng.
        "gather_metal" => new ElementGatherPreset(VfxElement.Metal),
        "gather_water" => new ElementGatherPreset(VfxElement.Water),
        "gather_wood" => new ElementGatherPreset(VfxElement.Wood),
        "gather_fire" => new ElementGatherPreset(VfxElement.Fire),
        "gather_earth" => new ElementGatherPreset(VfxElement.Earth),
        // Ngũ hành: tụ khi gồng 1.5 s, nhập vào người, hào quang, nổ tại đích, quang cầu bay.
        "five_element_gather" => new FiveElementGatherPreset(1.4f, merge: false),
        "five_element_merge" => new FiveElementGatherPreset(1f, merge: true),
        "five_element_aura" => new FiveElementAuraPreset(),
        "five_element_burst" => new FiveElementBurstPreset(),
        "five_element_missile" => new FiveElementMissilePreset(),
        // Xích phong bế vùng bán kính 3.125 m (jass 200/64).
        "chain_seal" => new ChainSealPreset(3.125f),
        "blink_depart" => new BlinkPreset(arrive: false),
        "blink_arrive" => new BlinkPreset(arrive: true),
        "smoke_veil" => new SmokeVeilPreset(),
        "brush_stroke" => new BrushStrokePreset(),
        "brush_hit" => new BrushHitPreset(),
        // Tiếng đàn hoá nước (Nga My Tục Gia). Lưỡi nước rộng 3.75 m, bay 15 m/s như làn đạn Tùy Ý Khúc; đàn nước nhận bán kính thật từ host.
        "water_draw" => new WaterDrawPreset(),
        "water_blade" => new WaterBladePreset(3.75f, 15f),
        "water_cut" => new WaterCutPreset(),
        "heaven_sound" => new HeavenSoundPreset(9.375f),
        "jade_cut" => new WaterCutPreset(1.4f, jade: true),
        "tide_cut" => new WaterCutPreset(1.7f),
        // Khí kình của từng khúc; bán kính là số gốc, host báo số thật lúc bắt đầu khúc.
        "moon_song" => new MoonSongPreset(4.6875f),
        "dew_song" => new DewSongPreset(7.5f),
        "petal_song" => new PetalSongPreset(5.15625f),
        "raven_song" => new RavenSongPreset(7.8125f),
        "scent_song" => new ScentSongPreset(9.375f),
        // Phẫn Cầm rộng 5.625 m bay 15 m/s; Bích Hải rộng 7.8125 m.
        "wing_wheel" => new WingWheelPreset(5.625f, 15f),
        "tide_wave" => new TideWavePreset(7.8125f),
        // Khí bám trên người.
        "dew_seal" => new QiBindPreset(new(QiLook.Dew, 0.80f, 0.06f, 4, 0.10f, 1.6f, QiMote.Drop, 6)),
        "dew_seal_frost" => new QiBindPreset(new(QiLook.Moon, 0.80f, 0.16f, 6, 0.14f, 1.6f, QiMote.Drop, 14)),
        "dew_weigh" => new QiBindPreset(new(QiLook.Dew, 0.66f, 0.05f, 2, 0.12f, 0.7f, QiMote.Drop, 12, Fall: true)),
        "petal_daze" => new QiBindPreset(new(QiLook.Peach, 1.02f, 0.06f, 3, 0.26f, -4.2f, QiMote.Petal, 8)),
        "petal_daze_long" => new QiBindPreset(new(QiLook.Peach, 1.02f, 0.14f, 5, 0.32f, -4.2f, QiMote.Petal, 14)),
        "petal_shed" => new QiBindPreset(new(QiLook.Peach, 0.52f, 0.08f, 2, 0.14f, 0.9f, QiMote.Petal, 9, Fall: true)),
        "raven_drag" => new QiBindPreset(new(QiLook.Raven, 0.20f, 0.12f, 3, 0.20f, 1.1f, QiMote.Feather, 8, Fall: true)),
        "raven_bind" => new QiBindPreset(new(QiLook.Raven, 0.22f, 0.30f, 6, 0.36f, 2.4f, QiMote.Feather, 14)),
        "scent_daze" => new QiBindPreset(new(QiLook.Scent, 0.98f, 0.08f, 3, 0.24f, 2.6f, QiMote.Petal, 5)),
        "tide_ankles" => new QiBindPreset(new(QiLook.Tide, 0.06f, 0.06f, 5, 0.26f, 1.8f, QiMote.Drop, 10)),
        "tide_mark" => new QiBindPreset(new(QiLook.Tide, 0.60f, 0.10f, 3, 0.08f, 1.0f, QiMote.Drop, 10, Fall: true)),
        "jade_wound" => new QiBindPreset(new(QiLook.Jade, 0.48f, 0.10f, 3, 0.12f, 0.5f, QiMote.Drop, 6, Pulse: 1f)),
        "raven_cloak" => new QiBindPreset(new(QiLook.Raven, 0.62f, 0.16f, 5, 0.30f, 1.3f, QiMote.Feather, 10, Flare: true)),
        "water_film" => new WaterFilmPreset(),
        // Hào khí, tàn ảnh, gió hoa và bút pháp của các phái chưa làm trọn bộ.
        "hero_spirit" => new HeroSpiritPreset(),
        "phantom_spirit" => new PhantomSpiritPreset(),
        "blossom_wind" => new BlossomWindPreset(9.375f),
        "ink_vanish" => new InkVanishPreset(),
        "ink_shadow" => new InkShadowPreset(),
        "ink_cleave" => new InkCleavePreset(3.125f),
        "ink_hit" => new BrushHitPreset(gilded: false),
        "golden_palm" => HeroHitPreset.Palm(),
        "dragon_claw" => HeroHitPreset.DragonClaw(),
        _ => CreateGu(name),
    };

    /// <summary>Hiệu ứng cổ trùng, tơ, độc.</summary>
    private static NativePreset? CreateGu(string name) => name switch
    {
        "none" => new EmptyPreset(),
        // Gọi cổ ở tay khi gồng, mỗi loài một kiểu.
        "gu_hand_beetle" => new GuHandPreset(GuMeshes.Beetle, GuLook.Poison, false, 0.15f),
        "gu_hand_fly" => new GuHandPreset(GuMeshes.Fly, GuLook.Poison, true, 0.17f),
        "gu_hand_blood" => new GuHandPreset(GuMeshes.Beetle, GuLook.Blood, false, 0.17f),
        "gu_hand_silk" => new GuHandPreset(GuMeshes.Grub, GuLook.Silkworm, false, 0.09f, silk: true),
        "gu_hand_moth" => new GuHandPreset(GuMeshes.Moth, GuLook.Moth, true, 0.18f),
        "gu_hand_centipede" => new GuHandPreset(GuMeshes.Joint, GuLook.Centipede, false, 0.13f),
        "gu_hand_jade" => new GuHandPreset(GuMeshes.Moth, GuLook.Jade, true, 0.15f),
        "gu_hand_shadow" => new GuHandPreset(GuMeshes.Beetle, GuLook.Shadow, false, 0.17f, silk: true),
        // Thả cổ từ tay vào người trúng.
        "gu_deliver_poison" => new GuDeliverPreset(GuRoute.Fly, GuMeshes.Fly, GuLook.Poison, 5, 0.42f, 0.36f, bubbles: true),
        "gu_deliver_blood" => new GuDeliverPreset(GuRoute.Crawl, GuMeshes.Beetle, GuLook.Blood, 5, 0.44f, 0.55f, blood: true),
        "gu_deliver_jade" => new GuDeliverPreset(GuRoute.Fly, GuMeshes.Moth, GuLook.Jade, 1, 0.42f, 0.5f),
        "silk_thread" => new SilkThreadPreset(),
        // Nổ kén bán kính 4.6875 m (300/64).
        "silk_burst" => new SilkBurstPreset(4.6875f),
        "claw_marks" => new ClawMarkPreset(),
        // Làn đạn rộng 3.75 m.
        "gu_stream" => new GuStreamPreset(1.875f),
        // Vùng bán kính 5.46875 m (350/64).
        "gu_swarm_zone" => new GuSwarmZonePreset(5.46875f),
        // Vùng bán kính 6.25 m (400/64) tiến 1.5 m/s, 15 đợt mỗi giây một đợt.
        "shadow_web" => new ShadowWebPreset(6.25f, 1.5f, 1f, 15),
        // Bám trên người.
        "gu_crawl" => new GuCrawlPreset(new(4, 0.08f, 0.55f, 0.27f, GuLook.Poison)),
        "gu_cling_wind" => new GuCrawlPreset(new(3, 0.45f, 0.8f, 0.25f, GuLook.Poison)),
        "gu_cling_bite" => new GuCrawlPreset(new(3, 0.1f, 0.4f, 0.29f, GuLook.Poison)),
        "gu_cling_web" => new GuCrawlPreset(new(2, 0.4f, 0.75f, 0.26f, GuLook.Shadow, Webbed: true)),
        "blood_veins" => new BloodVeinPreset(),
        "silk_cocoon_back" => new SilkBindPreset(SilkPlace.Back),
        "silk_ankles" => new SilkBindPreset(SilkPlace.Ankles),
        "silk_wrists" => new SilkBindPreset(SilkPlace.Wrists),
        "silk_bound" => new SilkBindPreset(SilkPlace.Ankles | SilkPlace.Wrists),
        "claw_wounds" => new ClawWoundPreset(),
        "moth_powder" => new MothPowderPreset(),
        "moth_orbit" => new MothOrbitPreset(),
        "centipede_guard" => new CentipedeGuardPreset(),
        "cocoon_shell" => new CocoonShellPreset(),
        "jade_gu" => new JadeGuPreset(),
        _ => CreateCorpse(name),
    };

    /// <summary>Bọc một preset dựng sẵn thành hiệu ứng giữ tới khi Destroy hoặc Cancel.</summary>
    public static MdxEffect Wrap(NativePreset preset, string name)
    {
        preset.Hold = -1;
        var fx = MdxEffect.Custom(preset.Root, -1, preset.Life, preset.Tick, preset);
        fx.Name = name;
        return fx;
    }

    /// <summary>
    /// Bọc preset thành MdxEffect để mọi chỗ gọi dùng như model gốc: hold âm = giữ tới khi Destroy() (gồng, đạn, buff),
    /// không thì sống max(hold, thời gian tự nhiên của preset).
    /// </summary>
    public static MdxEffect? Effect(VfxOverrideEntry e, float holdSeconds)
    {
        var preset = Create(e.Preset);
        if (preset == null) { GD.PushWarning($"[VFX] không có preset '{e.Preset}'"); return null; }
        preset.Hold = holdSeconds;
        var root = new Node3D { Name = "preset_" + e.Preset };
        var inner = new Node3D { Scale = Vector3.One * (float)Math.Max(0.01, e.Scale), Position = new Vector3(0, (float)e.OffsetY, 0) };
        root.AddChild(inner);
        inner.AddChild(preset.Root);
        return MdxEffect.Custom(root, holdSeconds, e.Life > 0 ? (float)e.Life : preset.Life, preset.Tick, preset);
    }
}
