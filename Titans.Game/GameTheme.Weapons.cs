using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [weapons] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class Weapons
  {
    public static float BeamGlowWidthScale => GameTheme.Config.GetValue("weapons", "beam_glow_width_scale", 5f).AsSingle();
    public static float SplashLightIntensity => GameTheme.Config.GetValue("weapons", "splash_light_intensity", 3f).AsSingle();
    public static float BeamWidth => GameTheme.Config.GetValue("weapons", "beam_width", 0.05f).AsSingle();
    public static float BeamLife => GameTheme.Config.GetValue("weapons", "beam_life", 0.1f).AsSingle();
    public static float BeamGlowAlpha => GameTheme.Config.GetValue("weapons", "beam_glow_alpha", 0.7f).AsSingle();
    public static float MuzzleFlashSize => GameTheme.Config.GetValue("weapons", "muzzle_flash_size", 0.3f).AsSingle();
    public static float CannonMuzzleFlashSize => GameTheme.Config.GetValue("weapons", "cannon_muzzle_flash_size", 0.4f).AsSingle();
    public static float MuzzleFlashLife => GameTheme.Config.GetValue("weapons", "muzzle_flash_life", 0.1f).AsSingle();
    public static float ImpactFxMergeRadius => GameTheme.Config.GetValue("weapons", "impact_fx_merge_radius", 1f).AsSingle();
    public static float ProjectileScale => GameTheme.Config.GetValue("weapons", "projectile_scale", 1.5f).AsSingle();
    public static float MinOrientSpeedSq => GameTheme.Config.GetValue("weapons", "min_orient_speed_sq", 0.01f).AsSingle();
    public static float PuffSpacingSq => GameTheme.Config.GetValue("weapons", "puff_spacing_sq", 0.3f).AsSingle();
    public static float PuffLife => GameTheme.Config.GetValue("weapons", "puff_life", 0.4f).AsSingle();
    public static float ImpactExplosionScale => GameTheme.Config.GetValue("weapons", "impact_explosion_scale", 0.5f).AsSingle();
    public static int LaserImpactSparkCount => GameTheme.Config.GetValue("weapons", "laser_impact_spark_count", 16).AsInt32();
    public static float LaserImpactSparkSpeed => GameTheme.Config.GetValue("weapons", "laser_impact_spark_speed", 6.0f).AsSingle();
    public static float LaserImpactLightEnergy => GameTheme.Config.GetValue("weapons", "laser_impact_light_energy", 2.5f).AsSingle();
    public static float LaserImpactLightRange => GameTheme.Config.GetValue("weapons", "laser_impact_light_range", 10f).AsSingle();
    public static float LaserImpactLightLife => GameTheme.Config.GetValue("weapons", "laser_impact_light_life", 0.3f).AsSingle();
    public static int LaserImpactBurstCount => GameTheme.Config.GetValue("weapons", "laser_impact_burst_count", 26).AsInt32();
    public static float LaserImpactBurstLife => GameTheme.Config.GetValue("weapons", "laser_impact_burst_life", 0.6f).AsSingle();
    public static float LaserImpactBurstVelMin => GameTheme.Config.GetValue("weapons", "laser_impact_burst_vel_min", 6f).AsSingle();
    public static float LaserImpactBurstVelMax => GameTheme.Config.GetValue("weapons", "laser_impact_burst_vel_max", 11f).AsSingle();
    public static float LaserImpactBurstGravityY => GameTheme.Config.GetValue("weapons", "laser_impact_burst_gravity_y", -12f).AsSingle();
    public static float LaserImpactBurstMeshRadius => GameTheme.Config.GetValue("weapons", "laser_impact_burst_mesh_radius", 0.1f).AsSingle();
    public static float LaserImpactBurstScaleMin => GameTheme.Config.GetValue("weapons", "laser_impact_burst_scale_min", 0.5f).AsSingle();
    public static float LaserImpactBurstScaleMax => GameTheme.Config.GetValue("weapons", "laser_impact_burst_scale_max", 1f).AsSingle();
    public static float RocketImpactLightRange => GameTheme.Config.GetValue("weapons", "rocket_impact_light_range", 14f).AsSingle();
    public static float RocketImpactLightLife => GameTheme.Config.GetValue("weapons", "rocket_impact_light_life", 0.5f).AsSingle();
    public static int RocketImpactBurstCount => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_count", 54).AsInt32();
    public static float RocketImpactBurstLife => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_life", 1f).AsSingle();
    public static float RocketImpactBurstVelMin => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_vel_min", 5f).AsSingle();
    public static float RocketImpactBurstVelMax => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_vel_max", 10f).AsSingle();
    public static float RocketImpactBurstGravityY => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_gravity_y", -7f).AsSingle();
    public static float RocketImpactBurstMeshRadius => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_mesh_radius", 0.15f).AsSingle();
    public static float RocketImpactBurstScaleMin => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_scale_min", 0.8f).AsSingle();
    public static float RocketImpactBurstScaleMax => GameTheme.Config.GetValue("weapons", "rocket_impact_burst_scale_max", 1.5f).AsSingle();
    public static int CannonImpactSparkCount => GameTheme.Config.GetValue("weapons", "cannon_impact_spark_count", 10).AsInt32();
    public static float CannonImpactSparkSpeed => GameTheme.Config.GetValue("weapons", "cannon_impact_spark_speed", 5f).AsSingle();
    public static float CannonImpactLightEnergy => GameTheme.Config.GetValue("weapons", "cannon_impact_light_energy", 2.5f).AsSingle();
    public static float CannonImpactLightRange => GameTheme.Config.GetValue("weapons", "cannon_impact_light_range", 11f).AsSingle();
    public static float CannonImpactLightLife => GameTheme.Config.GetValue("weapons", "cannon_impact_light_life", 0.35f).AsSingle();
    public static int CannonImpactBurstCount => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_count", 16).AsInt32();
    public static float CannonImpactBurstLife => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_life", 0.7f).AsSingle();
    public static float CannonImpactBurstVelMin => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_vel_min", 4.5f).AsSingle();
    public static float CannonImpactBurstVelMax => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_vel_max", 8.5f).AsSingle();
    public static float CannonImpactBurstGravityY => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_gravity_y", -9f).AsSingle();
    public static float CannonImpactBurstMeshRadius => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_mesh_radius", 0.15f).AsSingle();
    public static float CannonImpactBurstScaleMin => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_scale_min", 0.6f).AsSingle();
    public static float CannonImpactBurstScaleMax => GameTheme.Config.GetValue("weapons", "cannon_impact_burst_scale_max", 1f).AsSingle();
    public static float BreakFlashSize => GameTheme.Config.GetValue("weapons", "break_flash_size", 1f).AsSingle();
    public static float BreakFlashLife => GameTheme.Config.GetValue("weapons", "break_flash_life", 0.15f).AsSingle();
    public static float BreakHotFlashSize => GameTheme.Config.GetValue("weapons", "break_hot_flash_size", 0.5f).AsSingle();
    public static float BreakHotFlashLife => GameTheme.Config.GetValue("weapons", "break_hot_flash_life", 0.1f).AsSingle();
    public static float RocketLaunchVolumeDb => GameTheme.Config.GetValue("weapons", "rocket_launch_volume_db", -1f).AsSingle();
    public static float ExplosionSoundVolumeDb => GameTheme.Config.GetValue("weapons", "explosion_sound_volume_db", 3f).AsSingle();
    public static float LimpRollAngle => GameTheme.Config.GetValue("weapons", "limp_roll_angle", 0.1f).AsSingle();
    public static float HeadHitFlickerSeconds => GameTheme.Config.GetValue("weapons", "head_hit_flicker_seconds", 1.2f).AsSingle();
    public static float ExplosionSoundHeight => GameTheme.Config.GetValue("weapons", "explosion_sound_height", 4f).AsSingle();
    public static float ExplosionSoundPitch => GameTheme.Config.GetValue("weapons", "explosion_sound_pitch", 0.8f).AsSingle();
    public static Color LaserBeamColor => GameTheme.Config.GetValue("weapons", "laser_beam_color", new Color(1f, 0.82f, 0.18f)).AsColor();
    public static Color PpcBeamColor => GameTheme.Config.GetValue("weapons", "ppc_beam_color", new Color(1f, 1f, 1f)).AsColor();
    public static Color LaserMuzzleColor => GameTheme.Config.GetValue("weapons", "laser_muzzle_color", new Color(1f, 0.8f, 0.25f)).AsColor();
    public static Color LaserSparkColor => GameTheme.Config.GetValue("weapons", "laser_spark_color", new Color(1f, 0.82f, 0.3f)).AsColor();
    public static Color PpcSparkColor => GameTheme.Config.GetValue("weapons", "ppc_spark_color", new Color(0.65f, 0.95f, 1f)).AsColor();
    public static Color LaserLightColor => GameTheme.Config.GetValue("weapons", "laser_light_color", new Color(1f, 0.78f, 0.3f)).AsColor();
    public static Color PpcLightColor => GameTheme.Config.GetValue("weapons", "ppc_light_color", new Color(0.55f, 0.9f, 1f)).AsColor();
    public static Color CannonMuzzleColor => GameTheme.Config.GetValue("weapons", "cannon_muzzle_color", new Color(1f, 0.6f, 0.2f)).AsColor();
    public static Color RocketColor => GameTheme.Config.GetValue("weapons", "rocket_color", new Color(1f, 0.55f, 0.2f)).AsColor();
    public static Color CannonSparkColor => GameTheme.Config.GetValue("weapons", "cannon_spark_color", new Color(1f, 0.8f, 0.5f)).AsColor();
    public static Color CannonLightColor => GameTheme.Config.GetValue("weapons", "cannon_light_color", new Color(1f, 0.75f, 0.4f)).AsColor();
    public static Color BreakFlashColor => GameTheme.Config.GetValue("weapons", "break_flash_color", new Color(1f, 0.62f, 0.22f)).AsColor();
    public static Color BreakFlashHotColor => GameTheme.Config.GetValue("weapons", "break_flash_hot_color", new Color(1f, 0.88f, 0.55f)).AsColor();
    public static float BeamMinDrawLength => GameTheme.Config.GetValue("weapons", "beam_min_draw_length", 0.1f).AsSingle();
    public static float OrientMinSpeedSq => GameTheme.Config.GetValue("weapons", "orient_min_speed_sq", 0.01f).AsSingle();
    public static Color TracerCoreColor => GameTheme.Config.GetValue("weapons", "tracer_core_color", new Color(0.23f, 0.16f, 0.07f)).AsColor();
    public static Color TracerEmissionColor => GameTheme.Config.GetValue("weapons", "tracer_emission_color", new Color(1f, 0.38f, 0.06f)).AsColor();
    public static Color TracerGlowColor => GameTheme.Config.GetValue("weapons", "tracer_glow_color", new Color(1f, 0.5f, 0.1f, 0.3f)).AsColor();
    public static Color RocketBodyColor => GameTheme.Config.GetValue("weapons", "rocket_body_color", new Color(0.15f, 0.15f, 0.2f)).AsColor();
    public static Color RocketFinColor => GameTheme.Config.GetValue("weapons", "rocket_fin_color", new Color(0.62f, 0.62f, 0.66f)).AsColor();
    public static Color RocketTipColor => GameTheme.Config.GetValue("weapons", "rocket_tip_color", new Color(1f, 0.45f, 0.1f)).AsColor();
    public static Color TrailPuffColor => GameTheme.Config.GetValue("weapons", "trail_puff_color", new Color(0.9f, 0.9f, 0.92f, 0.45f)).AsColor();
    public static float BeamMinLength => GameTheme.Config.GetValue("weapons", "beam_min_length", 0.1f).AsSingle();
    public static float OpaqueAlpha => GameTheme.Config.GetValue("weapons", "opaque_alpha", 0.99f).AsSingle();
    public static int BeamFalloffTexSize => GameTheme.Config.GetValue("weapons", "beam_falloff_tex_size", 64).AsInt32();
    public static float BeamFalloffSharpness => GameTheme.Config.GetValue("weapons", "beam_falloff_sharpness", 2f).AsSingle();
    public static float TracerMetallic => GameTheme.Config.GetValue("weapons", "tracer_metallic", 0.8f).AsSingle();
    public static float TracerRoughness => GameTheme.Config.GetValue("weapons", "tracer_roughness", 0.32f).AsSingle();
    public static float TracerEmissionEnergy => GameTheme.Config.GetValue("weapons", "tracer_emission_energy", 0.35f).AsSingle();
    public static float TracerRadius => GameTheme.Config.GetValue("weapons", "tracer_radius", 0.075f).AsSingle();
    public static float TracerBodyLength => GameTheme.Config.GetValue("weapons", "tracer_body_length", 0.62f).AsSingle();
    public static float TracerTipLength => GameTheme.Config.GetValue("weapons", "tracer_tip_length", 0.3f).AsSingle();
    public static float TracerTipOffsetZ => GameTheme.Config.GetValue("weapons", "tracer_tip_offset_z", -0.46f).AsSingle();
    public static int TracerRadialSegments => GameTheme.Config.GetValue("weapons", "tracer_radial_segments", 8).AsInt32();
    public static float TracerGlowRadius => GameTheme.Config.GetValue("weapons", "tracer_glow_radius", 0.09f).AsSingle();
    public static int TracerGlowRings => GameTheme.Config.GetValue("weapons", "tracer_glow_rings", 4).AsInt32();
    public static float TracerGlowStretch => GameTheme.Config.GetValue("weapons", "tracer_glow_stretch", 8f).AsSingle();
    public static float RocketBodyRoughness => GameTheme.Config.GetValue("weapons", "rocket_body_roughness", 0.5f).AsSingle();
    public static float RocketRadius => GameTheme.Config.GetValue("weapons", "rocket_radius", 0.09f).AsSingle();
    public static float RocketBodyLength => GameTheme.Config.GetValue("weapons", "rocket_body_length", 0.72f).AsSingle();
    public static float RocketTipLength => GameTheme.Config.GetValue("weapons", "rocket_tip_length", 0.3f).AsSingle();
    public static float RocketTipOffsetZ => GameTheme.Config.GetValue("weapons", "rocket_tip_offset_z", -0.5f).AsSingle();
    public static float RocketFinSpan => GameTheme.Config.GetValue("weapons", "rocket_fin_span", 0.1f).AsSingle();
    public static float RocketFinChord => GameTheme.Config.GetValue("weapons", "rocket_fin_chord", 0.25f).AsSingle();
    public static float RocketFinThickness => GameTheme.Config.GetValue("weapons", "rocket_fin_thickness", 0.02f).AsSingle();
    public static float RocketFinOffsetZ => GameTheme.Config.GetValue("weapons", "rocket_fin_offset_z", 0.25f).AsSingle();
    public static float TrailPuffSize => GameTheme.Config.GetValue("weapons", "trail_puff_size", 0.14f).AsSingle();
  }
}
