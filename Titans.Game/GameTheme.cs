using Godot;
using Titans.Definitions;

namespace Titans;

// The look-and-feel theme (owner, 2026-12-09): every
// colour, size and spacing the UI draws lives in one
// res://theme.ini (Godot ConfigFile, INI) instead of
// scattered constants, so the look can be tuned in a
// text file - edit a value, relaunch, see it, no code,
// no rebuild. Each value falls back to the constant
// the code used before the theme existed, so a missing
// key never changes the look and the file can hold just
// the values being tuned. Radar is the pilot section;
// more sections follow the same pattern (one nested
// class per instrument, one key per value).
public static partial class GameTheme
{
  private static ConfigFile Loaded;

  // The shared theme file, loaded once. A missing or
  // unreadable file is not an error - every value has
  // a built-in default, so the game draws exactly as
  // before and the file can be created later.
  private static ConfigFile Config
  {
    get
    {
      if (Loaded != null)
      {
        return Loaded;
      }

      Loaded = new ConfigFile();
      if (Loaded.Load(Paths.Theme) != Error.Ok)
      {
        Dbg.Print("THEME theme.ini not found or unreadable; using built-in defaults");
        Loaded = new ConfigFile();
      }

      return Loaded;
    }
  }

  // The cockpit radar (pilot section, owner, 2026-12-09).
  public static class Radar
  {
    public static Color ScopeInk => GameTheme.Config.GetValue("radar", "scope_ink", new Color(0.45f, 0.9f, 0.95f)).AsColor();
    public static Color Panel => GameTheme.Config.GetValue("radar", "panel", new Color(0.03f, 0.06f, 0.09f, 0.5f)).AsColor();
    public static Color EnemyContact => GameTheme.Config.GetValue("radar", "enemy_contact", new Color(Colors.OrangeRed, 0.95f)).AsColor();
    public static Color NeutralContact => GameTheme.Config.GetValue("radar", "neutral_contact", new Color(Colors.White, 0.95f)).AsColor();
    public static Color Friendly => GameTheme.Config.GetValue("radar", "friendly", new Color(Colors.Blue, 0.95f)).AsColor();
    public static Color HeightDeep => GameTheme.Config.GetValue("radar", "height_deep", new Color(0.05f, 0.10f, 0.13f)).AsColor();
    public static Color HeightMid => GameTheme.Config.GetValue("radar", "height_mid", new Color(0.13f, 0.23f, 0.22f)).AsColor();
    public static Color HeightCrest => GameTheme.Config.GetValue("radar", "height_crest", new Color(0.42f, 0.48f, 0.42f)).AsColor();
    public static Color HeightTint => GameTheme.Config.GetValue("radar", "height_tint", new Color(1f, 1f, 1f, 0.75f)).AsColor();
    public static float ContactRadius => GameTheme.Config.GetValue("radar", "contact_radius", 4.5f).AsSingle();
    public static float ContactRimInset => GameTheme.Config.GetValue("radar", "contact_rim_inset", 6f).AsSingle();
    public static float ScopeInset => GameTheme.Config.GetValue("radar", "scope_inset", 10f).AsSingle();
    public static int HeightFanSegments => GameTheme.Config.GetValue("radar", "height_fan_segments", 48).AsInt32();
    public static float GridDivisions => GameTheme.Config.GetValue("radar", "grid_divisions", 12f).AsSingle();
    public static float GridMinorAlpha => GameTheme.Config.GetValue("radar", "grid_minor_alpha", 0.10f).AsSingle();
    public static float GridMajorAlpha => GameTheme.Config.GetValue("radar", "grid_major_alpha", 0.20f).AsSingle();
    public static int RingCount => GameTheme.Config.GetValue("radar", "ring_count", 3).AsInt32();
    public static int RingSegments => GameTheme.Config.GetValue("radar", "ring_segments", 96).AsInt32();
    public static float RingAlpha => GameTheme.Config.GetValue("radar", "ring_alpha", 0.28f).AsSingle();
    public static float RimRingAlpha => GameTheme.Config.GetValue("radar", "rim_ring_alpha", 0.4f).AsSingle();
    public static float RimAlpha => GameTheme.Config.GetValue("radar", "rim_alpha", 0.55f).AsSingle();
    public static int TickStepDeg => GameTheme.Config.GetValue("radar", "tick_step_deg", 10).AsInt32();
    public static int MajorTickDeg => GameTheme.Config.GetValue("radar", "major_tick_deg", 30).AsInt32();
    public static float TickLength => GameTheme.Config.GetValue("radar", "tick_length", 5f).AsSingle();
    public static float MajorTickLength => GameTheme.Config.GetValue("radar", "major_tick_length", 9f).AsSingle();
    public static float TickAlpha => GameTheme.Config.GetValue("radar", "tick_alpha", 0.5f).AsSingle();
    public static float MajorTickAlpha => GameTheme.Config.GetValue("radar", "major_tick_alpha", 0.85f).AsSingle();
    public static float MajorTickWidth => GameTheme.Config.GetValue("radar", "major_tick_width", 1.5f).AsSingle();
    public static float MinNorthDirSq => GameTheme.Config.GetValue("radar", "min_north_dir_sq", 0.001f).AsSingle();
    public static float CardinalLabelInset => GameTheme.Config.GetValue("radar", "cardinal_label_inset", 11f).AsSingle();
    public static int CardinalLabelFontSize => GameTheme.Config.GetValue("radar", "cardinal_label_font_size", 10).AsInt32();
    public static float CardinalLabelAlpha => GameTheme.Config.GetValue("radar", "cardinal_label_alpha", 0.95f).AsSingle();
    public static float CardinalLabelBoxWidth => GameTheme.Config.GetValue("radar", "cardinal_label_box_width", 12f).AsSingle();
    public static float OuterRingGap => GameTheme.Config.GetValue("radar", "outer_ring_gap", 6f).AsSingle();
    public static float OuterRingAlpha => GameTheme.Config.GetValue("radar", "outer_ring_alpha", 0.30f).AsSingle();
    public static float CornerBracketInset => GameTheme.Config.GetValue("radar", "corner_bracket_inset", 5f).AsSingle();
    public static float CornerBracketLength => GameTheme.Config.GetValue("radar", "corner_bracket_length", 12f).AsSingle();
    public static float CornerBracketAlpha => GameTheme.Config.GetValue("radar", "corner_bracket_alpha", 0.45f).AsSingle();
  }
}
