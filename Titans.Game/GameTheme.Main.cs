using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [main] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class Main
  {
    public static float TerrainRoughness => GameTheme.Config.GetValue("main", "terrain_roughness", 0.95f).AsSingle();
    public static float TerrainUvScale => GameTheme.Config.GetValue("main", "terrain_uv_scale", 0.036f).AsSingle();
    public static float TerrainNormalScale => GameTheme.Config.GetValue("main", "terrain_normal_scale", 0.7f).AsSingle();
    public static Color DesertGroundLow => GameTheme.Config.GetValue("main", "desert_ground_low", new Color(0.70f, 0.565f, 0.335f)).AsColor();
    public static Color DesertGroundHigh => GameTheme.Config.GetValue("main", "desert_ground_high", new Color(0.79f, 0.66f, 0.42f)).AsColor();
    public static Color CityGroundLow => GameTheme.Config.GetValue("main", "city_ground_low", new Color(0.345f, 0.35f, 0.36f)).AsColor();
    public static Color CityGroundHigh => GameTheme.Config.GetValue("main", "city_ground_high", new Color(0.41f, 0.405f, 0.395f)).AsColor();
    public static Color ForestGroundLow => GameTheme.Config.GetValue("main", "forest_ground_low", new Color(0.185f, 0.36f, 0.145f)).AsColor();
    public static Color ForestGroundHigh => GameTheme.Config.GetValue("main", "forest_ground_high", new Color(0.36f, 0.485f, 0.21f)).AsColor();
    public static Color DryPatchColor => GameTheme.Config.GetValue("main", "dry_patch_color", new Color(0.44f, 0.43f, 0.235f)).AsColor();
    public static Color DesertDirtColor => GameTheme.Config.GetValue("main", "desert_dirt_color", new Color(0.60f, 0.46f, 0.29f)).AsColor();
    public static Color CityDirtColor => GameTheme.Config.GetValue("main", "city_dirt_color", new Color(0.42f, 0.385f, 0.335f)).AsColor();
    public static Color ForestDirtColor => GameTheme.Config.GetValue("main", "forest_dirt_color", new Color(0.40f, 0.315f, 0.205f)).AsColor();
    public static Color RockBaseColor => GameTheme.Config.GetValue("main", "rock_base_color", new Color(0.395f, 0.395f, 0.415f)).AsColor();
    public static Color DesertPeakColor => GameTheme.Config.GetValue("main", "desert_peak_color", new Color(0.84f, 0.75f, 0.57f)).AsColor();
    public static Color PeakColor => GameTheme.Config.GetValue("main", "peak_color", new Color(0.72f, 0.71f, 0.685f)).AsColor();
    public static Color DesertAsphaltColor => GameTheme.Config.GetValue("main", "desert_asphalt_color", new Color(0.50f, 0.40f, 0.27f)).AsColor();
    public static Color CityAsphaltColor => GameTheme.Config.GetValue("main", "city_asphalt_color", new Color(0.235f, 0.235f, 0.25f)).AsColor();
    public static Color ForestAsphaltColor => GameTheme.Config.GetValue("main", "forest_asphalt_color", new Color(0.16f, 0.16f, 0.175f)).AsColor();
    public static Color DesertRoadEdgeColor => GameTheme.Config.GetValue("main", "desert_road_edge_color", new Color(0.72f, 0.62f, 0.45f)).AsColor();
    public static Color RoadEdgeColor => GameTheme.Config.GetValue("main", "road_edge_color", new Color(0.5f, 0.48f, 0.4f)).AsColor();
    public static float PatchFieldScale => GameTheme.Config.GetValue("main", "patch_field_scale", 23f).AsSingle();
    public static float GrainFieldScale => GameTheme.Config.GetValue("main", "grain_field_scale", 6.5f).AsSingle();
    public static int ColorFieldOctaves => GameTheme.Config.GetValue("main", "color_field_octaves", 3).AsInt32();
    public static float DryPatchThreshold => GameTheme.Config.GetValue("main", "dry_patch_threshold", 0.6f).AsSingle();
    public static float DryPatchGain => GameTheme.Config.GetValue("main", "dry_patch_gain", 1.5f).AsSingle();
    public static float DryPatchMax => GameTheme.Config.GetValue("main", "dry_patch_max", 0.5f).AsSingle();
    public static float GrainLightBase => GameTheme.Config.GetValue("main", "grain_light_base", 0.9f).AsSingle();
    public static float GrainLightAmp => GameTheme.Config.GetValue("main", "grain_light_amp", 0.25f).AsSingle();
    public static float DirtSlopeStart => GameTheme.Config.GetValue("main", "dirt_slope_start", 0.05f).AsSingle();
    public static float DirtSlopeEnd => GameTheme.Config.GetValue("main", "dirt_slope_end", 0.1f).AsSingle();
    public static float DirtGrainWobble => GameTheme.Config.GetValue("main", "dirt_grain_wobble", 0.05f).AsSingle();
    public static float DirtBlend => GameTheme.Config.GetValue("main", "dirt_blend", 0.8f).AsSingle();
    public static float RockSlopeStart => GameTheme.Config.GetValue("main", "rock_slope_start", 0.15f).AsSingle();
    public static float RockSlopeEnd => GameTheme.Config.GetValue("main", "rock_slope_end", 0.3f).AsSingle();
    public static float RockGrainWobble => GameTheme.Config.GetValue("main", "rock_grain_wobble", 0.05f).AsSingle();
    public static float RockLightBase => GameTheme.Config.GetValue("main", "rock_light_base", 0.8f).AsSingle();
    public static float RockLightAmp => GameTheme.Config.GetValue("main", "rock_light_amp", 0.35f).AsSingle();
    public static float PeakHeightStart => GameTheme.Config.GetValue("main", "peak_height_start", 13.5f).AsSingle();
    public static float PeakHeightEnd => GameTheme.Config.GetValue("main", "peak_height_end", 19f).AsSingle();
    public static float PeakGrainWobble => GameTheme.Config.GetValue("main", "peak_grain_wobble", 3f).AsSingle();
    public static float PeakBlend => GameTheme.Config.GetValue("main", "peak_blend", 0.85f).AsSingle();
    public static float RoadPaintDistance => GameTheme.Config.GetValue("main", "road_paint_distance", 3f).AsSingle();
    public static float RoadShoulderStart => GameTheme.Config.GetValue("main", "road_shoulder_start", 2.5f).AsSingle();
    public static float AsphaltLightBase => GameTheme.Config.GetValue("main", "asphalt_light_base", 0.85f).AsSingle();
    public static float AsphaltLightAmp => GameTheme.Config.GetValue("main", "asphalt_light_amp", 0.3f).AsSingle();
    public static float RoadEdgeStart => GameTheme.Config.GetValue("main", "road_edge_start", 2f).AsSingle();
    public static float RoadEdgeEnd => GameTheme.Config.GetValue("main", "road_edge_end", 2.5f).AsSingle();
    public static float RoadEdgeBlend => GameTheme.Config.GetValue("main", "road_edge_blend", 0.35f).AsSingle();
    public static float AsphaltBlend => GameTheme.Config.GetValue("main", "asphalt_blend", 0.95f).AsSingle();
  }
}
