using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// the target info-section ([target], bottom-right: enemy
// icon header and readouts) - its own fonts, colours,
// shadows and panel/border values, independent of [hud]
// and [team].
public static partial class GameTheme
{
  public static class Target
  {
    public static Color PanelAccent => GameTheme.Config.GetValue("target", "panel_accent", new Color(1.0f, 0.35f, 0.22f, 1f)).AsColor();
    public static Color LabelShadowColor => GameTheme.Config.GetValue("target", "label_shadow_color", new Color(0.0f, 0.0f, 0.0f, 0.35f)).AsColor();
    public static int LabelShadowBlur => GameTheme.Config.GetValue("target", "label_shadow_blur", 10).AsInt32();
    public static Color BarTrack => GameTheme.Config.GetValue("target", "bar_track", new Color(0.03f, 0.05f, 0.08f, 0.9f)).AsColor();
    public static Color BarBorder => GameTheme.Config.GetValue("target", "bar_border", new Color(0f, 0f, 0f, 0f)).AsColor();
    public static int BarBorderWidth => GameTheme.Config.GetValue("target", "bar_border_width", 1).AsInt32();
    public static Color BarShadow => GameTheme.Config.GetValue("target", "bar_shadow", new Color(0.0f, 0.0f, 0.0f, 0.05f)).AsColor();
    public static float BarShadowSpread => GameTheme.Config.GetValue("target", "bar_shadow_spread", 5.0f).AsSingle();
    public static Color PanelFill => GameTheme.Config.GetValue("target", "panel_fill", new Color(0.015f, 0.03f, 0.07f, 0.0f)).AsColor();
    public static Color TargetPanelFill => GameTheme.Config.GetValue("target", "target_panel_fill", new Color(0.0f, 0.0f, 0.0f, 0.4f)).AsColor();
    public static float TargetPanelPaddingX => GameTheme.Config.GetValue("target", "target_panel_padding_x", 7.0f).AsSingle();
    public static float TargetPanelPaddingY => GameTheme.Config.GetValue("target", "target_panel_padding_y", 5.0f).AsSingle();
    public static int TargetPanelCornerRadius => GameTheme.Config.GetValue("target", "target_panel_corner_radius", 4).AsInt32();
    public static Color PanelFillTransparent => GameTheme.Config.GetValue("target", "panel_fill_transparent", new Color(0.0f, 0.0f, 0.0f, 0.0f)).AsColor();
    public static float PanelAccentBorderAlpha => GameTheme.Config.GetValue("target", "panel_accent_border_alpha", 0.0f).AsSingle();
    public static float PanelBorderWidth => GameTheme.Config.GetValue("target", "panel_border_width", 1.0f).AsSingle();
    public static Color EnemyText => GameTheme.Config.GetValue("target", "enemy_text", new Color(1.0f, 1.0f, 1.0f, 1f)).AsColor();
    public static int MainHealthFontSize => GameTheme.Config.GetValue("target", "main_health_font_size", 16).AsInt32();
    public static Color EnemyBarFill => GameTheme.Config.GetValue("target", "enemy_bar_fill", new Color(0.88f, 0.3f, 0.24f, 1f)).AsColor();
    public static Color ShieldFill => GameTheme.Config.GetValue("target", "shield_fill", new Color(0.1f, 0.5f, 1.0f, 1f)).AsColor();
    public static Color FoeBarFill => GameTheme.Config.GetValue("target", "foe_bar_fill", new Color(0.88f, 0.45f, 0.24f, 1f)).AsColor();
    public static float RiderIconWidth => GameTheme.Config.GetValue("target", "rider_icon_width", 44.0f).AsSingle();
    public static float RiderIconHeight => GameTheme.Config.GetValue("target", "rider_icon_height", 45.0f).AsSingle();
    public static float RiderIconGap => GameTheme.Config.GetValue("target", "rider_icon_gap", 8.0f).AsSingle();
    public static Color RiderIconBackground => GameTheme.Config.GetValue("target", "rider_icon_background", new Color(0.0f, 0.0f, 0.0f, 0.6f)).AsColor();
    public static Color RiderIconFrameColor => GameTheme.Config.GetValue("target", "rider_icon_frame_color", new Color(0.85f, 0.4f, 0.3f, 1f)).AsColor();
    public static int RiderIconFrameWidth => GameTheme.Config.GetValue("target", "rider_icon_frame_width", 1).AsInt32();
    public static int RiderIconCornerRadius => GameTheme.Config.GetValue("target", "rider_icon_corner_radius", 4).AsInt32();
    public static Color RiderIconTint => GameTheme.Config.GetValue("target", "rider_icon_tint", new Color(0.32f, 0.75f, 0.82f, 1f)).AsColor();
    public static Color RiderIconDamagedTint => GameTheme.Config.GetValue("target", "rider_icon_damaged_tint", new Color(1.0f, 0.45f, 0.1f, 1f)).AsColor();
    public static Color RiderIconDestroyedTint =>
      GameTheme.Config.GetValue("target", "rider_icon_destroyed_tint", new Color(0.35f, 0.12f, 0.1f, 0.55f)).AsColor();
    public static Color ReadoutText => GameTheme.Config.GetValue("target", "readout_text", new Color(1.0f, 1.0f, 1.0f, 1f)).AsColor();
    public static int ReadoutFontSize => GameTheme.Config.GetValue("target", "readout_font_size", 13).AsInt32();
    public static float FoeBarHeight => GameTheme.Config.GetValue("target", "foe_bar_height", 8.0f).AsSingle();
    public static float RunIndicatorMinSpeed => GameTheme.Config.GetValue("target", "run_indicator_min_speed", 0.5f).AsSingle();
    public static float TargetFramePad => GameTheme.Config.GetValue("target", "target_frame_pad", 6.0f).AsSingle();
    public static float TargetFrameScreenMargin => GameTheme.Config.GetValue("target", "target_frame_screen_margin", 2.0f).AsSingle();
    public static float TargetFrameTopMargin => GameTheme.Config.GetValue("target", "target_frame_top_margin", 16.0f).AsSingle();
    public static float OffscreenMargin => GameTheme.Config.GetValue("target", "offscreen_margin", 40.0f).AsSingle();
    public static Color TargetFrameFrameColor => GameTheme.Config.GetValue("target", "target_frame_frame_color", new Color(1f, 0.30f, 0.22f, 0.95f)).AsColor();
    public static Color TargetFrameNeutralFrameColor =>
      GameTheme.Config.GetValue("target", "target_frame_neutral_frame_color", new Color(1f, 1f, 1f, 0.95f)).AsColor();
    public static float TargetFrameBracketMaxLength => GameTheme.Config.GetValue("target", "target_frame_bracket_max_length", 20.0f).AsSingle();
    public static float TargetFrameBracketLengthFraction => GameTheme.Config.GetValue("target", "target_frame_bracket_length_fraction", 0.3f).AsSingle();
    public static float TargetFrameFrameLineWidth => GameTheme.Config.GetValue("target", "target_frame_frame_line_width", 2.0f).AsSingle();
  }
}
