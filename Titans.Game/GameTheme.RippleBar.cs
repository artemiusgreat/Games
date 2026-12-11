using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [ripple_bar] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class RippleBar
  {
    public static float TrackWidth => GameTheme.Config.GetValue("ripple_bar", "track_width", 2f).AsSingle();
    public static float TickHalfHeight => GameTheme.Config.GetValue("ripple_bar", "tick_half_height", 5f).AsSingle();
    public static float GlowWidth => GameTheme.Config.GetValue("ripple_bar", "glow_width", 7f).AsSingle();
    public static float GlowAlpha => GameTheme.Config.GetValue("ripple_bar", "glow_alpha", 0.22f).AsSingle();
    public static float CoreWidth => GameTheme.Config.GetValue("ripple_bar", "core_width", 2.5f).AsSingle();
    public static float SegmentFraction => GameTheme.Config.GetValue("ripple_bar", "segment_fraction", 0.34f).AsSingle();
    public static float SweepSpeed => GameTheme.Config.GetValue("ripple_bar", "sweep_speed", 1.9f).AsSingle();
    public static Color TrackColor => GameTheme.Config.GetValue("ripple_bar", "track_color", new Color(0.45f, 0.52f, 0.60f, 0.35f)).AsColor();
  }
}
