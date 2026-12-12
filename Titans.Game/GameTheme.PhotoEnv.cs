using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [photo_env] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class PhotoEnv
  {
    public static float ApronDrop => GameTheme.Config.GetValue("photo_env", "apron_drop", 3f).AsSingle();
    public static Color DesertGrassTint => GameTheme.Config.GetValue("photo_env", "desert_grass_tint", new Color(1.30f, 1.10f, 0.62f)).AsColor();
    public static Color DesertDirtTint => GameTheme.Config.GetValue("photo_env", "desert_dirt_tint", new Color(1.22f, 1.02f, 0.66f)).AsColor();
    public static Color DesertRockTint => GameTheme.Config.GetValue("photo_env", "desert_rock_tint", new Color(1.05f, 0.98f, 0.90f)).AsColor();
    public static Color DesertAsphTint => GameTheme.Config.GetValue("photo_env", "desert_asph_tint", new Color(1.05f, 0.98f, 0.85f)).AsColor();
    public static Color CityGrassTint => GameTheme.Config.GetValue("photo_env", "city_grass_tint", new Color(0.55f, 0.58f, 0.55f)).AsColor();
    public static Color CityDirtTint => GameTheme.Config.GetValue("photo_env", "city_dirt_tint", new Color(0.80f, 0.78f, 0.75f)).AsColor();
    public static Color CityRockTint => GameTheme.Config.GetValue("photo_env", "city_rock_tint", new Color(1.0f, 1.0f, 1.0f)).AsColor();
    public static Color CityAsphTint => GameTheme.Config.GetValue("photo_env", "city_asph_tint", new Color(0.78f, 0.78f, 0.82f)).AsColor();
    public static Color SnowGroundTint => GameTheme.Config.GetValue("photo_env", "snow_ground_tint", new Color(1.35f, 1.45f, 1.75f)).AsColor();
    public static Color SnowRockTint => GameTheme.Config.GetValue("photo_env", "snow_rock_tint", new Color(0.88f, 0.89f, 0.94f)).AsColor();
    public static Color SnowAsphTint => GameTheme.Config.GetValue("photo_env", "snow_asph_tint", new Color(1.05f, 1.12f, 1.30f)).AsColor();
    public static float SnowSteepLo => GameTheme.Config.GetValue("photo_env", "snow_steep_lo", 0.52f).AsSingle();
    public static float SnowSteepHi => GameTheme.Config.GetValue("photo_env", "snow_steep_hi", 1.00f).AsSingle();
    public static float SnowSteepPow => GameTheme.Config.GetValue("photo_env", "snow_steep_pow", 1.8f).AsSingle();
    public static float SnowSteepCeil => GameTheme.Config.GetValue("photo_env", "snow_steep_ceil", 0.42f).AsSingle();
    public static float ApronFadeStart => GameTheme.Config.GetValue("photo_env", "apron_fade_start", 0.92f).AsSingle();
    public static float ApronFadeEnd => GameTheme.Config.GetValue("photo_env", "apron_fade_end", 1.12f).AsSingle();
    public static Color DesertFogColor => GameTheme.Config.GetValue("photo_env", "desert_fog_color", new Color(0.80f, 0.70f, 0.53f)).AsColor();
    public static Color CityFogColor => GameTheme.Config.GetValue("photo_env", "city_fog_color", new Color(0.42f, 0.52f, 0.60f)).AsColor();
    public static Color ForestFogColor => GameTheme.Config.GetValue("photo_env", "forest_fog_color", new Color(0.55f, 0.65f, 0.78f)).AsColor();
    public static float SdfgiCellSize => GameTheme.Config.GetValue("photo_env", "sdfgi_cell_size", 0.35f).AsSingle();
    public static float GlowIntensityValue => GameTheme.Config.GetValue("photo_env", "glow_intensity_value", 0.15f).AsSingle();
    public static float GlowStrengthValue => GameTheme.Config.GetValue("photo_env", "glow_strength_value", 0.7f).AsSingle();
    public static float TonemapExposureValue => GameTheme.Config.GetValue("photo_env", "tonemap_exposure_value", 0.94f).AsSingle();
    public static float AmbientEnergyValue => GameTheme.Config.GetValue("photo_env", "ambient_energy_value", 0.50f).AsSingle();
    public static float SdfgiEnergyValue => GameTheme.Config.GetValue("photo_env", "sdfgi_energy_value", 0.85f).AsSingle();
    public static float AdjustmentContrastValue => GameTheme.Config.GetValue("photo_env", "adjustment_contrast_value", 1.08f).AsSingle();
    public static float AdjustmentSaturationValue => GameTheme.Config.GetValue("photo_env", "adjustment_saturation_value", 1.05f).AsSingle();
    public static float SunShadowOpacity => GameTheme.Config.GetValue("photo_env", "sun_shadow_opacity", 0.55f).AsSingle();
    public static float MissionShadowDistance => GameTheme.Config.GetValue("photo_env", "mission_shadow_distance", 900f).AsSingle();
    public static float ArenaShadowDistance => GameTheme.Config.GetValue("photo_env", "arena_shadow_distance", 520f).AsSingle();
    public static float PineStandInHeight => GameTheme.Config.GetValue("photo_env", "pine_stand_in_height", 7.6f).AsSingle();
    public static float IslandTreeHeight => GameTheme.Config.GetValue("photo_env", "island_tree_height", 5.9f).AsSingle();
    public static int BackdropTreeCount => GameTheme.Config.GetValue("photo_env", "backdrop_tree_count", 44).AsInt32();
    public static int HeroClumpCap => GameTheme.Config.GetValue("photo_env", "hero_clump_cap", 320).AsInt32();
    public static int GrassSpotTarget => GameTheme.Config.GetValue("photo_env", "grass_spot_target", 6000).AsInt32();
    public static int GrassScatterMaxAttempts => GameTheme.Config.GetValue("photo_env", "grass_scatter_max_attempts", 120000).AsInt32();
    public static float GrassScatterBound => GameTheme.Config.GetValue("photo_env", "grass_scatter_bound", 84f).AsSingle();
    public static float GrassRoadClearance => GameTheme.Config.GetValue("photo_env", "grass_road_clearance", 2.9f).AsSingle();
    public static float GrassMaxHeight => GameTheme.Config.GetValue("photo_env", "grass_max_height", 10f).AsSingle();
    public static float GrassMinHeight => GameTheme.Config.GetValue("photo_env", "grass_min_height", 0.3f).AsSingle();
    public static float GrassSlopeSampleStep => GameTheme.Config.GetValue("photo_env", "grass_slope_sample_step", 0.4f).AsSingle();
    public static float GrassMaxSlope => GameTheme.Config.GetValue("photo_env", "grass_max_slope", 0.45f).AsSingle();
    public static float GrassPropClearanceMargin => GameTheme.Config.GetValue("photo_env", "grass_prop_clearance_margin", 0.5f).AsSingle();
    public static float GrassSpotSink => GameTheme.Config.GetValue("photo_env", "grass_spot_sink", 0.04f).AsSingle();
    public static float GrassSpotScaleMin => GameTheme.Config.GetValue("photo_env", "grass_spot_scale_min", 0.75f).AsSingle();
    public static float GrassSpotScaleMax => GameTheme.Config.GetValue("photo_env", "grass_spot_scale_max", 1.5f).AsSingle();
    public static int HeroSpotStride => GameTheme.Config.GetValue("photo_env", "hero_spot_stride", 37).AsInt32();
    public static float HeroClumpScaleMin => GameTheme.Config.GetValue("photo_env", "hero_clump_scale_min", 1.1f).AsSingle();
    public static float HeroClumpScaleMax => GameTheme.Config.GetValue("photo_env", "hero_clump_scale_max", 1.9f).AsSingle();
    public static float BackdropArenaReference => GameTheme.Config.GetValue("photo_env", "backdrop_arena_reference", 260f).AsSingle();
    public static float BackdropPlaneSize => GameTheme.Config.GetValue("photo_env", "backdrop_plane_size", 1700f).AsSingle();
    public static float RingMissionInnerMargin => GameTheme.Config.GetValue("photo_env", "ring_mission_inner_margin", 18f).AsSingle();
    public static float RingMissionOuterMargin => GameTheme.Config.GetValue("photo_env", "ring_mission_outer_margin", 95f).AsSingle();
    public static float RingArenaDistMin => GameTheme.Config.GetValue("photo_env", "ring_arena_dist_min", 124f).AsSingle();
    public static float RingArenaDistMax => GameTheme.Config.GetValue("photo_env", "ring_arena_dist_max", 175f).AsSingle();
    public static float RingClampInset => GameTheme.Config.GetValue("photo_env", "ring_clamp_inset", 4f).AsSingle();
    public static float RingArenaClamp => GameTheme.Config.GetValue("photo_env", "ring_arena_clamp", 84f).AsSingle();
    public static float RingTreeSink => GameTheme.Config.GetValue("photo_env", "ring_tree_sink", 0.3f).AsSingle();
    public static float BackdropTreeScaleMin => GameTheme.Config.GetValue("photo_env", "backdrop_tree_scale_min", 1.15f).AsSingle();
    public static float BackdropTreeScaleMax => GameTheme.Config.GetValue("photo_env", "backdrop_tree_scale_max", 1.6f).AsSingle();
  }
}
