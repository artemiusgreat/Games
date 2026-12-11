using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [map_node] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class MapNode
  {
    public static float StaticStreamBaseRange => GameTheme.Config.GetValue("map_node", "static_stream_base_range", 750f).AsSingle();
    public static float StaticStreamSizeFactor => GameTheme.Config.GetValue("map_node", "static_stream_size_factor", 0.75f).AsSingle();
  }
}
