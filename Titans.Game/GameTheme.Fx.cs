using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [fx] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class Fx
  {
    public static Color FireColor => GameTheme.Config.GetValue("fx", "fire_color", new Color(1f, 1f, 1f, 0.95f)).AsColor();
    public static Color SparkColor => GameTheme.Config.GetValue("fx", "spark_color", new Color(0.75f, 0.96f, 1f)).AsColor();
    public static Color FireballModulate => GameTheme.Config.GetValue("fx", "fireball_modulate", new Color(1.5f, 1.5f, 1.5f, 1f)).AsColor();
    public static Color ExplosionSparkColor => GameTheme.Config.GetValue("fx", "explosion_spark_color", new Color(1f, 0.62f, 0.25f)).AsColor();
    public static Color DeathFlashColor => GameTheme.Config.GetValue("fx", "death_flash_color", new Color(1f, 0.72f, 0.3f)).AsColor();
    public static Color DeathCoreColor => GameTheme.Config.GetValue("fx", "death_core_color", new Color(1f, 0.95f, 0.72f)).AsColor();
    public static Color DeathLowColor => GameTheme.Config.GetValue("fx", "death_low_color", new Color(1f, 0.5f, 0.18f)).AsColor();
    public static float DenyFlashSeconds => GameTheme.Config.GetValue("fx", "deny_flash_seconds", 0.5f).AsSingle();
    public static float HitSfxThrottleSeconds => GameTheme.Config.GetValue("fx", "hit_sfx_throttle_seconds", 0.06f).AsSingle();
    public static float RocketHitSfxThrottleSeconds => GameTheme.Config.GetValue("fx", "rocket_hit_sfx_throttle_seconds", 1.1f).AsSingle();
    public static float JoltLaser => GameTheme.Config.GetValue("fx", "jolt_laser", 1.0f).AsSingle();
    public static float JoltRocket => GameTheme.Config.GetValue("fx", "jolt_rocket", 1.0f).AsSingle();
    public static float JoltCannon => GameTheme.Config.GetValue("fx", "jolt_cannon", 1.0f).AsSingle();
    public static float JoltMg => GameTheme.Config.GetValue("fx", "jolt_mg", 0.3f).AsSingle();
    public static float JoltDefault => GameTheme.Config.GetValue("fx", "jolt_default", 0.4f).AsSingle();
    public static float PlayerHitShake => GameTheme.Config.GetValue("fx", "player_hit_shake", 0.22f).AsSingle();
    public static float PlayerHitShakeMax => GameTheme.Config.GetValue("fx", "player_hit_shake_max", 0.5f).AsSingle();
    public static float DeathShake => GameTheme.Config.GetValue("fx", "death_shake", 1.0f).AsSingle();
    public static float DeathShakeRange => GameTheme.Config.GetValue("fx", "death_shake_range", 45f).AsSingle();
    public static float SparkEmissionEnergy => GameTheme.Config.GetValue("fx", "spark_emission_energy", 2.2f).AsSingle();
    public static float BurnStopFadeSeconds => GameTheme.Config.GetValue("fx", "burn_stop_fade_seconds", 1.8f).AsSingle();
    public static float ParticleAabbHalf => GameTheme.Config.GetValue("fx", "particle_aabb_half", 45f).AsSingle();
    public static int FlipbookCell => GameTheme.Config.GetValue("fx", "flipbook_cell", 128).AsInt32();
    public static int FlipbookFrameCount => GameTheme.Config.GetValue("fx", "flipbook_frame_count", 64).AsInt32();
    public static int FlipbookColumns => GameTheme.Config.GetValue("fx", "flipbook_columns", 8).AsInt32();
    public static float SparkGravity => GameTheme.Config.GetValue("fx", "spark_gravity", 3.4f).AsSingle();
    public static float PuffFadePeakAlpha => GameTheme.Config.GetValue("fx", "puff_fade_peak_alpha", 0.45f).AsSingle();
    public static float ParticleEmissionRadius => GameTheme.Config.GetValue("fx", "particle_emission_radius", 0.45f).AsSingle();
    public static float ParticleDampingMin => GameTheme.Config.GetValue("fx", "particle_damping_min", 0.4f).AsSingle();
    public static float ParticleDampingMax => GameTheme.Config.GetValue("fx", "particle_damping_max", 1.2f).AsSingle();
    public static float BurstExplosiveness => GameTheme.Config.GetValue("fx", "burst_explosiveness", 0.88f).AsSingle();
    public static float BurstTailSeconds => GameTheme.Config.GetValue("fx", "burst_tail_seconds", 0.5f).AsSingle();
    public static float DefaultBurstSpreadDeg => GameTheme.Config.GetValue("fx", "default_burst_spread_deg", 180f).AsSingle();
    public static float FlameQuadWidthScale => GameTheme.Config.GetValue("fx", "flame_quad_width_scale", 1.05f).AsSingle();
    public static float FlameQuadHeightScale => GameTheme.Config.GetValue("fx", "flame_quad_height_scale", 1.9f).AsSingle();
    public static float PuffQuadScale => GameTheme.Config.GetValue("fx", "puff_quad_scale", 1.7f).AsSingle();
    public static int SparkMeshSegments => GameTheme.Config.GetValue("fx", "spark_mesh_segments", 6).AsInt32();
    public static int SparkMeshRings => GameTheme.Config.GetValue("fx", "spark_mesh_rings", 4).AsInt32();
    public static float SparkDirYMin => GameTheme.Config.GetValue("fx", "spark_dir_y_min", 0.1f).AsSingle();
    public static float SparkSpeedJitterMin => GameTheme.Config.GetValue("fx", "spark_speed_jitter_min", 0.5f).AsSingle();
    public static float SparkSpeedJitterMax => GameTheme.Config.GetValue("fx", "spark_speed_jitter_max", 1.15f).AsSingle();
    public static float SparkLifeMin => GameTheme.Config.GetValue("fx", "spark_life_min", 0.3f).AsSingle();
    public static float SparkLifeMax => GameTheme.Config.GetValue("fx", "spark_life_max", 0.55f).AsSingle();
    public static int BurnAmount => GameTheme.Config.GetValue("fx", "burn_amount", 26).AsInt32();
    public static float BurnLifetime => GameTheme.Config.GetValue("fx", "burn_lifetime", 0.9f).AsSingle();
    public static float BurnVelMin => GameTheme.Config.GetValue("fx", "burn_vel_min", 2.4f).AsSingle();
    public static float BurnVelMax => GameTheme.Config.GetValue("fx", "burn_vel_max", 4.4f).AsSingle();
    public static float BurnRiseY => GameTheme.Config.GetValue("fx", "burn_rise_y", 2.5f).AsSingle();
    public static float BurnMeshRadius => GameTheme.Config.GetValue("fx", "burn_mesh_radius", 0.3f).AsSingle();
    public static float BurnScaleMin => GameTheme.Config.GetValue("fx", "burn_scale_min", 0.8f).AsSingle();
    public static float BurnScaleMax => GameTheme.Config.GetValue("fx", "burn_scale_max", 1.5f).AsSingle();
    public static float BurnSpread => GameTheme.Config.GetValue("fx", "burn_spread", 35f).AsSingle();
    public static int FlipbookStartFrameMax => GameTheme.Config.GetValue("fx", "flipbook_start_frame_max", 6).AsInt32();
    public static float FlipbookTailSeconds => GameTheme.Config.GetValue("fx", "flipbook_tail_seconds", 0.1f).AsSingle();
    public static float ExplosionFireballSize => GameTheme.Config.GetValue("fx", "explosion_fireball_size", 3.4f).AsSingle();
    public static float ExplosionFireballSeconds => GameTheme.Config.GetValue("fx", "explosion_fireball_seconds", 0.9f).AsSingle();
    public static float ExplosionFullScale => GameTheme.Config.GetValue("fx", "explosion_full_scale", 1f).AsSingle();
    public static float ExplosionViewOffset => GameTheme.Config.GetValue("fx", "explosion_view_offset", 3.5f).AsSingle();
    public static int ExplosionFireballExtraCount => GameTheme.Config.GetValue("fx", "explosion_fireball_extra_count", 2).AsInt32();
    public static float ExplosionFireballOffset => GameTheme.Config.GetValue("fx", "explosion_fireball_offset", 0.8f).AsSingle();
    public static float ExplosionFireballExtraSizeMin => GameTheme.Config.GetValue("fx", "explosion_fireball_extra_size_min", 0.6f).AsSingle();
    public static float ExplosionFireballExtraSizeMax => GameTheme.Config.GetValue("fx", "explosion_fireball_extra_size_max", 0.75f).AsSingle();
    public static int ExplosionSparkCount => GameTheme.Config.GetValue("fx", "explosion_spark_count", 5).AsInt32();
    public static float ExplosionSparkSpeed => GameTheme.Config.GetValue("fx", "explosion_spark_speed", 3.8f).AsSingle();
    public static float HitSfxVolumeDb => GameTheme.Config.GetValue("fx", "hit_sfx_volume_db", -2f).AsSingle();
    public static float MinJoltPushSq => GameTheme.Config.GetValue("fx", "min_jolt_push_sq", 0.01f).AsSingle();
    public static float DeathFxHeight => GameTheme.Config.GetValue("fx", "death_fx_height", 6.5f).AsSingle();
    public static float DeathFlashSize => GameTheme.Config.GetValue("fx", "death_flash_size", 2.8f).AsSingle();
    public static float DeathFlashLife => GameTheme.Config.GetValue("fx", "death_flash_life", 0.4f).AsSingle();
    public static float DeathCoreSize => GameTheme.Config.GetValue("fx", "death_core_size", 1.5f).AsSingle();
    public static float DeathCoreLife => GameTheme.Config.GetValue("fx", "death_core_life", 0.25f).AsSingle();
    public static float DeathLowHeight => GameTheme.Config.GetValue("fx", "death_low_height", 2.2f).AsSingle();
    public static float DeathLowSize => GameTheme.Config.GetValue("fx", "death_low_size", 1.9f).AsSingle();
    public static float DeathLowLife => GameTheme.Config.GetValue("fx", "death_low_life", 0.55f).AsSingle();
    public static float DeathExplosionHeight => GameTheme.Config.GetValue("fx", "death_explosion_height", 1.5f).AsSingle();
    public static float DeathFireballSize => GameTheme.Config.GetValue("fx", "death_fireball_size", 10f).AsSingle();
    public static float DeathFireballSeconds => GameTheme.Config.GetValue("fx", "death_fireball_seconds", 1.2f).AsSingle();
    public static float DeathBurnHeight => GameTheme.Config.GetValue("fx", "death_burn_height", 1.2f).AsSingle();
    public static float DeathBurnSeconds => GameTheme.Config.GetValue("fx", "death_burn_seconds", 8f).AsSingle();
    public static int DeathBurstAmount => GameTheme.Config.GetValue("fx", "death_burst_amount", 70).AsInt32();
    public static float DeathBurstLife => GameTheme.Config.GetValue("fx", "death_burst_life", 1.6f).AsSingle();
    public static float DeathBurstVelMin => GameTheme.Config.GetValue("fx", "death_burst_vel_min", 5f).AsSingle();
    public static float DeathBurstVelMax => GameTheme.Config.GetValue("fx", "death_burst_vel_max", 12f).AsSingle();
    public static float DeathBurstGravityY => GameTheme.Config.GetValue("fx", "death_burst_gravity_y", -6f).AsSingle();
    public static float DeathBurstMeshRadius => GameTheme.Config.GetValue("fx", "death_burst_mesh_radius", 0.2f).AsSingle();
    public static float DeathBurstScaleMin => GameTheme.Config.GetValue("fx", "death_burst_scale_min", 1f).AsSingle();
    public static float DeathBurstScaleMax => GameTheme.Config.GetValue("fx", "death_burst_scale_max", 2.1f).AsSingle();
    public static float FlameBlobFalloff => GameTheme.Config.GetValue("fx", "flame_blob_falloff", 2.6f).AsSingle();
    public static float FlameNoiseFreqU1 => GameTheme.Config.GetValue("fx", "flame_noise_freq_u1", 39.7f).AsSingle();
    public static float FlameNoiseFreqV1 => GameTheme.Config.GetValue("fx", "flame_noise_freq_v1", 17.3f).AsSingle();
    public static float FlameNoiseFreqU2 => GameTheme.Config.GetValue("fx", "flame_noise_freq_u2", 11.9f).AsSingle();
    public static float FlameNoiseFreqV2 => GameTheme.Config.GetValue("fx", "flame_noise_freq_v2", 29.1f).AsSingle();
    public static float FlameErosionBase => GameTheme.Config.GetValue("fx", "flame_erosion_base", 0.82f).AsSingle();
    public static float FlameErosionGain => GameTheme.Config.GetValue("fx", "flame_erosion_gain", 0.28f).AsSingle();
    public static float FlameDensityBase => GameTheme.Config.GetValue("fx", "flame_density_base", 1.25f).AsSingle();
    public static float FlameDensityFalloff => GameTheme.Config.GetValue("fx", "flame_density_falloff", 0.45f).AsSingle();
    public static float FlipChance => GameTheme.Config.GetValue("fx", "flip_chance", 0.5f).AsSingle();
  }
}
