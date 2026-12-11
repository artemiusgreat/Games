using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [universe_map] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class UniverseMap
  {
    public static Color GridColor => GameTheme.Config.GetValue("universe_map", "grid_color", new Color(0.38f, 0.52f, 0.75f, 0.055f)).AsColor();
    public static Color LaneColor => GameTheme.Config.GetValue("universe_map", "lane_color", new Color(0.45f, 0.60f, 0.85f, 0.28f)).AsColor();
    public static Color DecoNodeColor => GameTheme.Config.GetValue("universe_map", "deco_node_color", new Color(0.55f, 0.75f, 0.95f, 0.55f)).AsColor();
    public static Color RouteColor => GameTheme.Config.GetValue("universe_map", "route_color", new Color(0.45f, 0.60f, 0.85f, 0.40f)).AsColor();
    public static Color LabelShadowColor => GameTheme.Config.GetValue("universe_map", "label_shadow_color", new Color(0f, 0f, 0f, 0.55f)).AsColor();
    public static int GridDivisions => GameTheme.Config.GetValue("universe_map", "grid_divisions", 12).AsInt32();
    public static float HitMinDistance => GameTheme.Config.GetValue("universe_map", "hit_min_distance", 26f).AsSingle();
    public static float HitDistanceFraction => GameTheme.Config.GetValue("universe_map", "hit_distance_fraction", 0.035f).AsSingle();
    public static float DecoNodeRadius => GameTheme.Config.GetValue("universe_map", "deco_node_radius", 3f).AsSingle();
    public static float RouteWidth => GameTheme.Config.GetValue("universe_map", "route_width", 1.5f).AsSingle();
    public static float RouteHotAlpha => GameTheme.Config.GetValue("universe_map", "route_hot_alpha", 0.75f).AsSingle();
    public static float SelectedHaloAlpha => GameTheme.Config.GetValue("universe_map", "selected_halo_alpha", 0.16f).AsSingle();
    public static int RingSegments => GameTheme.Config.GetValue("universe_map", "ring_segments", 40).AsInt32();
    public static float HoverRingAlpha => GameTheme.Config.GetValue("universe_map", "hover_ring_alpha", 0.7f).AsSingle();
    public static float NodeBodyLerp => GameTheme.Config.GetValue("universe_map", "node_body_lerp", 0.55f).AsSingle();
    public static float NodeHighlightOffset => GameTheme.Config.GetValue("universe_map", "node_highlight_offset", 4f).AsSingle();
    public static float NodeHighlightAlpha => GameTheme.Config.GetValue("universe_map", "node_highlight_alpha", 0.5f).AsSingle();
    public static float RouteHotWidth => GameTheme.Config.GetValue("universe_map", "route_hot_width", 2f).AsSingle();
    public static float NodeRadius => GameTheme.Config.GetValue("universe_map", "node_radius", 12f).AsSingle();
    public static float NodeHighlightRadius => GameTheme.Config.GetValue("universe_map", "node_highlight_radius", 5f).AsSingle();
    public static float NodeBorderRadius => GameTheme.Config.GetValue("universe_map", "node_border_radius", 14f).AsSingle();
    public static float NodeBorderWidth => GameTheme.Config.GetValue("universe_map", "node_border_width", 3.5f).AsSingle();
    public static float NodeSelectedBorderWidth => GameTheme.Config.GetValue("universe_map", "node_selected_border_width", 4.5f).AsSingle();
    public static float SelectedHaloRadius => GameTheme.Config.GetValue("universe_map", "selected_halo_radius", 25f).AsSingle();
    public static float SelectedRingRadius => GameTheme.Config.GetValue("universe_map", "selected_ring_radius", 21f).AsSingle();
    public static float SelectedRingWidth => GameTheme.Config.GetValue("universe_map", "selected_ring_width", 2f).AsSingle();
    public static float HoverRingRadius => GameTheme.Config.GetValue("universe_map", "hover_ring_radius", 19f).AsSingle();
    public static float HoverRingWidth => GameTheme.Config.GetValue("universe_map", "hover_ring_width", 1.5f).AsSingle();
    public static float LabelWidth => GameTheme.Config.GetValue("universe_map", "label_width", 160f).AsSingle();
    public static float NameLabelOffsetY => GameTheme.Config.GetValue("universe_map", "name_label_offset_y", 48f).AsSingle();
    public static float SystemLabelOffsetY => GameTheme.Config.GetValue("universe_map", "system_label_offset_y", 64f).AsSingle();
    public static int NameFontSize => GameTheme.Config.GetValue("universe_map", "name_font_size", 16).AsInt32();
    public static int SystemFontSize => GameTheme.Config.GetValue("universe_map", "system_font_size", 11).AsInt32();
    public static float LabelShadowOffset => GameTheme.Config.GetValue("universe_map", "label_shadow_offset", 1.5f).AsSingle();
  }
}
