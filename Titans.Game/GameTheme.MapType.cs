using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [map_type] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class MapType
  {
    public static int PageMarginHorizontal => GameTheme.Config.GetValue("map_type", "page_margin_horizontal", 44).AsInt32();
    public static int PageMarginTop => GameTheme.Config.GetValue("map_type", "page_margin_top", 30).AsInt32();
    public static int PageMarginBottom => GameTheme.Config.GetValue("map_type", "page_margin_bottom", 34).AsInt32();
    public static int CardGap => GameTheme.Config.GetValue("map_type", "card_gap", 30).AsInt32();
    public static float CardMinWidth => GameTheme.Config.GetValue("map_type", "card_min_width", 320f).AsSingle();
    public static float CardMaxWidth => GameTheme.Config.GetValue("map_type", "card_max_width", 600f).AsSingle();
    public static float CardMinHeight => GameTheme.Config.GetValue("map_type", "card_min_height", 380f).AsSingle();
    public static float CardMaxHeight => GameTheme.Config.GetValue("map_type", "card_max_height", 620f).AsSingle();
    public static float CardVerticalAllowance => GameTheme.Config.GetValue("map_type", "card_vertical_allowance", 225f).AsSingle();
    public static float CardMarginAllowance => GameTheme.Config.GetValue("map_type", "card_margin_allowance", 62f).AsSingle();
    public static float CardInteriorAllowance => GameTheme.Config.GetValue("map_type", "card_interior_allowance", 182f).AsSingle();
    public static float DescBreakpointWidth => GameTheme.Config.GetValue("map_type", "desc_breakpoint_width", 470f).AsSingle();
    public static float DescWideHeight => GameTheme.Config.GetValue("map_type", "desc_wide_height", 62f).AsSingle();
    public static float DescNarrowHeight => GameTheme.Config.GetValue("map_type", "desc_narrow_height", 84f).AsSingle();
    public static float DescMinHeight => GameTheme.Config.GetValue("map_type", "desc_min_height", 72f).AsSingle();
    public static float CardTextInset => GameTheme.Config.GetValue("map_type", "card_text_inset", 52f).AsSingle();
    public static float ArtMinHeight => GameTheme.Config.GetValue("map_type", "art_min_height", 72f).AsSingle();
    public static float ArtMaxHeight => GameTheme.Config.GetValue("map_type", "art_max_height", 246f).AsSingle();
    public static float TitleBaseWidth => GameTheme.Config.GetValue("map_type", "title_base_width", 300f).AsSingle();
    public static float TitleBaseHeight => GameTheme.Config.GetValue("map_type", "title_base_height", 96f).AsSingle();
    public static float TitleMinHeight => GameTheme.Config.GetValue("map_type", "title_min_height", 60f).AsSingle();
    public static float TitleMaxHeight => GameTheme.Config.GetValue("map_type", "title_max_height", 96f).AsSingle();
    public static float TitleHeightFraction => GameTheme.Config.GetValue("map_type", "title_height_fraction", 0.115f).AsSingle();
    public static int CardMarginHorizontal => GameTheme.Config.GetValue("map_type", "card_margin_horizontal", 26).AsInt32();
    public static int CardMarginTop => GameTheme.Config.GetValue("map_type", "card_margin_top", 22).AsInt32();
    public static int CardMarginBottom => GameTheme.Config.GetValue("map_type", "card_margin_bottom", 32).AsInt32();
    public static int CardColumnSeparation => GameTheme.Config.GetValue("map_type", "card_column_separation", 14).AsInt32();
    public static int CardHeaderSeparation => GameTheme.Config.GetValue("map_type", "card_header_separation", 16).AsInt32();
    public static float CardIconSize => GameTheme.Config.GetValue("map_type", "card_icon_size", 56f).AsSingle();
    public static float MinLayoutViewportWidth => GameTheme.Config.GetValue("map_type", "min_layout_viewport_width", 200f).AsSingle();
    public static float CardRuleAlpha => GameTheme.Config.GetValue("map_type", "card_rule_alpha", 0.55f).AsSingle();
    public static int CardTitleSeparation => GameTheme.Config.GetValue("map_type", "card_title_separation", 3).AsInt32();
    public static int CardTitleFontSize => GameTheme.Config.GetValue("map_type", "card_title_font_size", 34).AsInt32();
    public static int CardSubtitleFontSize => GameTheme.Config.GetValue("map_type", "card_subtitle_font_size", 12).AsInt32();
    public static int CardDescFontSize => GameTheme.Config.GetValue("map_type", "card_desc_font_size", 15).AsInt32();
    public static int CardActionFontSize => GameTheme.Config.GetValue("map_type", "card_action_font_size", 19).AsInt32();
    public static float CardSpacerHeight => GameTheme.Config.GetValue("map_type", "card_spacer_height", 4f).AsSingle();
    public static float ActionBarHeight => GameTheme.Config.GetValue("map_type", "action_bar_height", 50f).AsSingle();
    public static float CardCornerRadius => GameTheme.Config.GetValue("map_type", "card_corner_radius", 18f).AsSingle();
    public static float ActionBarCornerRadius => GameTheme.Config.GetValue("map_type", "action_bar_corner_radius", 20f).AsSingle();
    public static float CardBorderWidth => GameTheme.Config.GetValue("map_type", "card_border_width", 2f).AsSingle();
    public static float RuleHeight => GameTheme.Config.GetValue("map_type", "rule_height", 2f).AsSingle();
    public static Color BarFeaturedNormal => GameTheme.Config.GetValue("map_type", "bar_featured_normal", new Color(0.83f, 0.64f, 0.22f, 1f)).AsColor();
    public static Color BarFeaturedHover => GameTheme.Config.GetValue("map_type", "bar_featured_hover", new Color(0.88f, 0.69f, 0.26f, 1f)).AsColor();
    public static Color BarPlainNormal => GameTheme.Config.GetValue("map_type", "bar_plain_normal", new Color(0.08f, 0.11f, 0.16f, 0.95f)).AsColor();
    public static Color BarPlainHover => GameTheme.Config.GetValue("map_type", "bar_plain_hover", new Color(0.12f, 0.16f, 0.23f, 0.98f)).AsColor();
    public static Color BarPressed => GameTheme.Config.GetValue("map_type", "bar_pressed", new Color(0.70f, 0.53f, 0.18f, 1f)).AsColor();
    public static Color BarFeaturedBorder => GameTheme.Config.GetValue("map_type", "bar_featured_border", new Color(0.98f, 0.82f, 0.42f, 1f)).AsColor();
    public static Color BarFeaturedText => GameTheme.Config.GetValue("map_type", "bar_featured_text", new Color(0.09f, 0.07f, 0.02f)).AsColor();
    public static float DefaultCut => GameTheme.Config.GetValue("map_type", "default_cut", 16f).AsSingle();
    public static float DefaultBorderWidth => GameTheme.Config.GetValue("map_type", "default_border_width", 2f).AsSingle();
    public static Color DefaultBorder => GameTheme.Config.GetValue("map_type", "default_border", new Color(1f, 1f, 1f, 0.5f)).AsColor();
    public static Color DefaultBorderHover => GameTheme.Config.GetValue("map_type", "default_border_hover", new Color(1f, 1f, 1f, 0.8f)).AsColor();
    public static float IconStrokeWidth => GameTheme.Config.GetValue("map_type", "icon_stroke_width", 1.5f).AsSingle();
    public static float IconThinStrokeWidth => GameTheme.Config.GetValue("map_type", "icon_thin_stroke_width", 1.25f).AsSingle();
    public static int IconArcSegments => GameTheme.Config.GetValue("map_type", "icon_arc_segments", 48).AsInt32();
    public static int IconInnerArcSegments => GameTheme.Config.GetValue("map_type", "icon_inner_arc_segments", 32).AsInt32();
    public static float IconCenterFraction => GameTheme.Config.GetValue("map_type", "icon_center_fraction", 0.5f).AsSingle();
    public static float IconRadiusFraction => GameTheme.Config.GetValue("map_type", "icon_radius_fraction", 0.46f).AsSingle();
    public static float CompassPointReach => GameTheme.Config.GetValue("map_type", "compass_point_reach", 1.02f).AsSingle();
    public static float CompassShortPointFraction => GameTheme.Config.GetValue("map_type", "compass_short_point_fraction", 0.55f).AsSingle();
    public static float CompassDotRadius => GameTheme.Config.GetValue("map_type", "compass_dot_radius", 2.5f).AsSingle();
    public static float TargetRingFraction => GameTheme.Config.GetValue("map_type", "target_ring_fraction", 0.78f).AsSingle();
    public static float TargetInnerRingFraction => GameTheme.Config.GetValue("map_type", "target_inner_ring_fraction", 0.30f).AsSingle();
    public static float TickInnerFraction => GameTheme.Config.GetValue("map_type", "tick_inner_fraction", 0.52f).AsSingle();
    public static float TickOuterReach => GameTheme.Config.GetValue("map_type", "tick_outer_reach", 1.05f).AsSingle();
    public static float TargetDotRadius => GameTheme.Config.GetValue("map_type", "target_dot_radius", 2f).AsSingle();
  }
}
