using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [planet] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class Planet
  {
    public static float MapMinSize => GameTheme.Config.GetValue("planet", "map_min_size", 420f).AsSingle();
    public static float MapPanelStretchRatio => GameTheme.Config.GetValue("planet", "map_panel_stretch_ratio", 1.3f).AsSingle();
    public static int PlanetSelectorFontSize => GameTheme.Config.GetValue("planet", "planet_selector_font_size", 16).AsInt32();
  }
}
