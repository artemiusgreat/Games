using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [arena] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class Arena
  {
    public static float ArenaScrollMinHeight => GameTheme.Config.GetValue("arena", "arena_scroll_min_height", 132f).AsSingle();
    public static int ArenaNameFontSize => GameTheme.Config.GetValue("arena", "arena_name_font_size", 16).AsInt32();
    public static int ArenaSelectorFontSize => GameTheme.Config.GetValue("arena", "arena_selector_font_size", 15).AsInt32();
    public static float DescScrollStretchRatio => GameTheme.Config.GetValue("arena", "desc_scroll_stretch_ratio", 1.25f).AsSingle();
    public static float ArenaScrollStretchRatio => GameTheme.Config.GetValue("arena", "arena_scroll_stretch_ratio", 0.8f).AsSingle();
    public static float ViewHolderMinWidth => GameTheme.Config.GetValue("arena", "view_holder_min_width", 386f).AsSingle();
    public static float ViewHolderMinHeight => GameTheme.Config.GetValue("arena", "view_holder_min_height", 420f).AsSingle();
    public static float ViewMinSize => GameTheme.Config.GetValue("arena", "view_min_size", 380f).AsSingle();
    public static float ArenaSize => GameTheme.Config.GetValue("arena", "arena_size", 260f).AsSingle();
  }
}
