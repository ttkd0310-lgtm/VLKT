namespace VLKT.Presentation.Vfx.Native;

/// <summary>Hiệu ứng của phái luyện thi: chiêu của người chơi, buff trên Cương Thi và đòn riêng từng loại Cương Thi.</summary>
public static partial class NativeVfxPresets
{
    public static readonly string[] CorpseNames =
    {
        "corpse_miasma", "corpse_blast", "death_blade", "death_blade_cross", "venom_slash", "seeping_cut",
        "gather_ghost", "gather_miasma", "gather_blood", "corpse_call", "corpse_rise", "corpse_draw", "corpse_sealed", "corpse_fizzle",
        "soul_light", "soul_mark", "soul_gather", "soul_arrive", "soul_swarm", "soul_drain",
        "blood_frenzy", "blood_veil", "ghost_fire", "triple_flame", "creeping_miasma", "miasma_lick",
        "abyss_rise", "abyss_appear", "abyss_sink", "reaper_cleave",
        "pet_sting", "pet_bite", "pet_swipe", "pet_spit", "pet_tail", "pet_ice", "pet_stomp", "pet_stone_line", "pet_sword_cut", "pet_quake",
        "pet_fire", "pet_water_blade", "pet_silk", "pet_root", "pet_spear", "pet_dark_wave", "pet_ink", "pet_steel_ring", "pet_grasp", "pet_venom",
    };

    private static NativePreset? CreateCorpse(string name) => name switch
    {
        // Vùng bán kính 2.34375 m (150/64), nổ xác 3.90625 m (250/64), tìm xác 3.125 m, hào quang độc 7.8125 m.
        "corpse_miasma" => new CorpseMiasmaPreset(2.34375f),
        "corpse_blast" => new CorpseBlastPreset(3.90625f),
        "death_blade" => new DeathBladePreset(cross: false),
        "death_blade_cross" => new DeathBladePreset(cross: true),
        "venom_slash" => new VenomSlashPreset(),
        "seeping_cut" => new SeepingCutPreset(),
        "gather_ghost" => new CorpseGatherPreset(CorpseMatter.Ghost),
        "gather_miasma" => new CorpseGatherPreset(CorpseMatter.Miasma),
        "gather_blood" => new CorpseGatherPreset(CorpseMatter.Blood),
        "corpse_call" => new CorpseCallPreset(3.125f),
        "corpse_rise" => new CorpseRisePreset(),
        "corpse_draw" => new CorpseDrawPreset(3.125f),
        "corpse_sealed" => new CorpseSealedPreset(),
        "corpse_fizzle" => new CorpseFizzlePreset(),
        "soul_light" => new SoulLightPreset(),
        "soul_mark" => new SoulMarkPreset(),
        "soul_gather" => new SoulGatherPreset(3.125f),
        "soul_arrive" => new SoulArrivePreset(),
        "soul_swarm" => new SoulSwarmPreset(),
        "soul_drain" => new SoulDrainPreset(),
        "blood_frenzy" => new BloodFrenzyPreset(),
        "blood_veil" => new BloodVeilPreset(),
        "ghost_fire" => new GhostFirePreset(),
        "triple_flame" => new TripleFlamePreset(),
        "creeping_miasma" => new CreepingMiasmaPreset(7.8125f),
        "miasma_lick" => new MiasmaLickPreset(7.8125f),
        "abyss_rise" => new AbyssRisePreset(2.34375f),
        "abyss_appear" => new AbyssAppearPreset(),
        "abyss_sink" => new AbyssSinkPreset(),
        "reaper_cleave" => new ReaperCleavePreset(),
        _ => CreatePetStrike(name),
    };

    private static NativePreset? CreatePetStrike(string name) => name switch
    {
        "pet_sting" => new PetStingPreset(),
        "pet_bite" => new PetBitePreset(),
        "pet_swipe" => new PetSwipePreset(),
        "pet_spit" => new PetSpitPreset(),
        "pet_tail" => new PetTailPreset(),
        "pet_ice" => new PetIcePreset(),
        "pet_stomp" => new PetQuakePreset("n009", 0.3f),
        "pet_stone_line" => new PetStoneLinePreset(),
        "pet_sword_cut" => new PetSwordCutPreset(),
        "pet_quake" => new PetQuakePreset("n00C", 1f),
        "pet_fire" => new PetFirePreset(),
        "pet_water_blade" => new PetWaterBladePreset(),
        "pet_silk" => new PetSilkPreset(),
        "pet_root" => new PetRootPreset(),
        "pet_spear" => new PetSpearPreset(),
        "pet_dark_wave" => new PetDarkWavePreset(),
        "pet_ink" => new PetInkPreset(),
        "pet_steel_ring" => new PetSteelRingPreset(),
        "pet_grasp" => new PetGraspPreset(),
        "pet_venom" => new PetVenomPreset(),
        _ => null,
    };
}
