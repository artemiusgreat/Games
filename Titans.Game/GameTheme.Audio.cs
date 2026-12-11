using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [audio] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class Audio
  {
    public static float SfxPoolMaxDistance => GameTheme.Config.GetValue("audio", "sfx_pool_max_distance", 220f).AsSingle();
    public static float SfxBaseVolumeDb => GameTheme.Config.GetValue("audio", "sfx_base_volume_db", -6f).AsSingle();
    public static float VoxVolumeDb => GameTheme.Config.GetValue("audio", "vox_volume_db", -4f).AsSingle();
    public static float AmbienceSilentDb => GameTheme.Config.GetValue("audio", "ambience_silent_db", -60f).AsSingle();
    public static float WindWorldDb => GameTheme.Config.GetValue("audio", "wind_world_db", -38f).AsSingle();
    public static float WindFadeRate => GameTheme.Config.GetValue("audio", "wind_fade_rate", 9f).AsSingle();
    public static float ServoFadeRate => GameTheme.Config.GetValue("audio", "servo_fade_rate", 26f).AsSingle();
    public static float ServoBaseDb => GameTheme.Config.GetValue("audio", "servo_base_db", -46f).AsSingle();
    public static float ServoActivityDb => GameTheme.Config.GetValue("audio", "servo_activity_db", 6f).AsSingle();
    public static float ServoPitchBase => GameTheme.Config.GetValue("audio", "servo_pitch_base", 0.92f).AsSingle();
    public static float ServoPitchRange => GameTheme.Config.GetValue("audio", "servo_pitch_range", 0.16f).AsSingle();
    public static float PitchJitterMin => GameTheme.Config.GetValue("audio", "pitch_jitter_min", 0.94f).AsSingle();
    public static float PitchJitterMax => GameTheme.Config.GetValue("audio", "pitch_jitter_max", 1.06f).AsSingle();
    public static float RunStepSpeedThreshold => GameTheme.Config.GetValue("audio", "run_step_speed_threshold", 7f).AsSingle();
    public static float PlayerStepDb => GameTheme.Config.GetValue("audio", "player_step_db", -1f).AsSingle();
    public static float NpcStepDb => GameTheme.Config.GetValue("audio", "npc_step_db", -3f).AsSingle();
    public static float RunStepDbBonus => GameTheme.Config.GetValue("audio", "run_step_db_bonus", 2.5f).AsSingle();
    public static float RunStepPitch => GameTheme.Config.GetValue("audio", "run_step_pitch", 0.9f).AsSingle();
    public static float ThrusterMaxDistance => GameTheme.Config.GetValue("audio", "thruster_max_distance", 260f).AsSingle();
    public static float ThrusterVolumeDb => GameTheme.Config.GetValue("audio", "thruster_volume_db", -13f).AsSingle();
    public static float ThrusterSoundHeight => GameTheme.Config.GetValue("audio", "thruster_sound_height", 2f).AsSingle();
    public static float ServoSpeedScale => GameTheme.Config.GetValue("audio", "servo_speed_scale", 4.2f).AsSingle();
    public static float ServoSpeedWeight => GameTheme.Config.GetValue("audio", "servo_speed_weight", 0.75f).AsSingle();
    public static float ServoYawScale => GameTheme.Config.GetValue("audio", "servo_yaw_scale", 1.2f).AsSingle();
    public static float ServoYawWeight => GameTheme.Config.GetValue("audio", "servo_yaw_weight", 0.6f).AsSingle();
    public static float ServoIdleThreshold => GameTheme.Config.GetValue("audio", "servo_idle_threshold", 0.02f).AsSingle();
    public static float TickVolumeDb => GameTheme.Config.GetValue("audio", "tick_volume_db", -36f).AsSingle();
  }
}
