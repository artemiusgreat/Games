using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [team_lab] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class TeamLab
  {
    public static float LabAnchorSlack => GameTheme.Config.GetValue("team_lab", "lab_anchor_slack", 40f).AsSingle();
    public static float PelvisHeightFraction => GameTheme.Config.GetValue("team_lab", "pelvis_height_fraction", 0.45f).AsSingle();
    public static float LabFloorSize => GameTheme.Config.GetValue("team_lab", "lab_floor_size", 160f).AsSingle();
    public static float LabPlateRoughness => GameTheme.Config.GetValue("team_lab", "lab_plate_roughness", 0.75f).AsSingle();
    public static float LabPlateMetallic => GameTheme.Config.GetValue("team_lab", "lab_plate_metallic", 0.15f).AsSingle();
    public static float LabPlateUvScale => GameTheme.Config.GetValue("team_lab", "lab_plate_uv_scale", 4f).AsSingle();
    public static float LabPlateLift => GameTheme.Config.GetValue("team_lab", "lab_plate_lift", 0.02f).AsSingle();
    public static float LabDomeRadius => GameTheme.Config.GetValue("team_lab", "lab_dome_radius", 120f).AsSingle();
    public static float LabDomeLift => GameTheme.Config.GetValue("team_lab", "lab_dome_lift", 2f).AsSingle();
    public static int LabDomeSegments => GameTheme.Config.GetValue("team_lab", "lab_dome_segments", 32).AsInt32();
    public static int LabDomeRings => GameTheme.Config.GetValue("team_lab", "lab_dome_rings", 16).AsInt32();
    public static int LabLoadLayer => GameTheme.Config.GetValue("team_lab", "lab_load_layer", 5).AsInt32();
    public static Color PlateBaseColor => GameTheme.Config.GetValue("team_lab", "plate_base_color", new Color(0.25f, 0.27f, 0.31f)).AsColor();
    public static Color PlateSeamColor => GameTheme.Config.GetValue("team_lab", "plate_seam_color", new Color(0.10f, 0.11f, 0.13f)).AsColor();
    public static Color PlateBevelColor => GameTheme.Config.GetValue("team_lab", "plate_bevel_color", new Color(0.36f, 0.39f, 0.44f)).AsColor();
    public static Color PlateRivetColor => GameTheme.Config.GetValue("team_lab", "plate_rivet_color", new Color(0.42f, 0.46f, 0.52f)).AsColor();
    public static float PlateNoiseAmplitude => GameTheme.Config.GetValue("team_lab", "plate_noise_amplitude", 0.05f).AsSingle();
    public static float PlateBrushFrequency => GameTheme.Config.GetValue("team_lab", "plate_brush_frequency", 0.9f).AsSingle();
    public static float PlateBrushAmplitude => GameTheme.Config.GetValue("team_lab", "plate_brush_amplitude", 0.008f).AsSingle();
    public static int RivetRadiusSquared => GameTheme.Config.GetValue("team_lab", "rivet_radius_squared", 4).AsInt32();
    public static int RivetEdgeSquared => GameTheme.Config.GetValue("team_lab", "rivet_edge_squared", 3).AsInt32();
    public static Color LabSkyHorizonBand => GameTheme.Config.GetValue("team_lab", "lab_sky_horizon_band", new Color(0.075f, 0.092f, 0.120f)).AsColor();
  }
}
