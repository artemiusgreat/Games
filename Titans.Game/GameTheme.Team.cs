using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// the team info-section ([team], bottom-left: the active
// rider's block on top, teammate blocks under it, damage
// icons for all) - its own fonts, colours, shadows and
// panel/border values, independent of [hud] and [target].
public static partial class GameTheme
{
  public static class Team
  {
    public static Color PanelAccent => GameTheme.Config.GetValue("team", "panel_accent", new Color(0.3f, 0.8f, 0.95f, 1f)).AsColor();
    public static Color LabelShadowColor => GameTheme.Config.GetValue("team", "label_shadow_color", new Color(0.0f, 0.0f, 0.0f, 0.35f)).AsColor();
    public static int LabelShadowBlur => GameTheme.Config.GetValue("team", "label_shadow_blur", 10).AsInt32();
    public static Color BarTrack => GameTheme.Config.GetValue("team", "bar_track", new Color(0.03f, 0.05f, 0.08f, 0.9f)).AsColor();
    public static Color BarBorder => GameTheme.Config.GetValue("team", "bar_border", new Color(0f, 0f, 0f, 0f)).AsColor();
    public static int BarBorderWidth => GameTheme.Config.GetValue("team", "bar_border_width", 1).AsInt32();
    public static Color BarShadow => GameTheme.Config.GetValue("team", "bar_shadow", new Color(0.0f, 0.0f, 0.0f, 0.05f)).AsColor();
    public static float BarShadowSpread => GameTheme.Config.GetValue("team", "bar_shadow_spread", 5.0f).AsSingle();
    public static Color PanelFill => GameTheme.Config.GetValue("team", "panel_fill", new Color(0.015f, 0.03f, 0.07f, 0.0f)).AsColor();
    public static Color RiderPanelFill => GameTheme.Config.GetValue("team", "rider_panel_fill", new Color(0.0f, 0.0f, 0.0f, 0.4f)).AsColor();
    public static float RiderPanelPaddingX => GameTheme.Config.GetValue("team", "rider_panel_padding_x", 7.0f).AsSingle();
    public static float RiderPanelPaddingY => GameTheme.Config.GetValue("team", "rider_panel_padding_y", 5.0f).AsSingle();
    public static int RiderPanelCornerRadius => GameTheme.Config.GetValue("team", "rider_panel_corner_radius", 4).AsInt32();
    public static int RiderPanelSeparation => GameTheme.Config.GetValue("team", "rider_panel_separation", 8).AsInt32();
    public static Color PanelFillTransparent => GameTheme.Config.GetValue("team", "panel_fill_transparent", new Color(0.0f, 0.0f, 0.0f, 0.0f)).AsColor();
    public static float PanelAccentBorderAlpha => GameTheme.Config.GetValue("team", "panel_accent_border_alpha", 0.0f).AsSingle();
    public static float PanelBorderWidth => GameTheme.Config.GetValue("team", "panel_border_width", 1.0f).AsSingle();
    public static Color HealthText => GameTheme.Config.GetValue("team", "health_text", new Color(1.0f, 1.0f, 1.0f, 1f)).AsColor();
    public static Color TeamHullFill => GameTheme.Config.GetValue("team", "team_hull_fill", new Color(1.0f, 0.15f, 0.1f, 1f)).AsColor();
    public static Color ShieldFill => GameTheme.Config.GetValue("team", "shield_fill", new Color(0.1f, 0.5f, 1.0f, 1f)).AsColor();
    public static int TeamHpFontSize => GameTheme.Config.GetValue("team", "team_hp_font_size", 13).AsInt32();
    public static Color DeadFill => GameTheme.Config.GetValue("team", "dead_fill", new Color(0.5f, 0.2f, 0.18f, 1f)).AsColor();
    public static Color DeadLabelText => GameTheme.Config.GetValue("team", "dead_label_text", new Color(1f, 0.4f, 0.32f, 1f)).AsColor();
    public static float TeamBarHeight => GameTheme.Config.GetValue("team", "team_bar_height", 8.0f).AsSingle();
    public static int MaxTeamHpRows => GameTheme.Config.GetValue("team", "max_team_hp_rows", 3).AsInt32();
    public static int MainHealthFontSize => GameTheme.Config.GetValue("team", "main_health_font_size", 16).AsInt32();
    public static float RiderIconWidth => GameTheme.Config.GetValue("team", "rider_icon_width", 44.0f).AsSingle();
    public static float RiderIconHeight => GameTheme.Config.GetValue("team", "rider_icon_height", 45.0f).AsSingle();
    public static float TeamIconWidth => GameTheme.Config.GetValue("team", "team_icon_width", 44.0f).AsSingle();
    public static float TeamIconHeight => GameTheme.Config.GetValue("team", "team_icon_height", 44.0f).AsSingle();
    public static float RiderIconGap => GameTheme.Config.GetValue("team", "rider_icon_gap", 8.0f).AsSingle();
    public static Color RiderIconBackground => GameTheme.Config.GetValue("team", "rider_icon_background", new Color(0.0f, 0.0f, 0.0f, 0.6f)).AsColor();
    public static Color RiderIconFrameColor => GameTheme.Config.GetValue("team", "rider_icon_frame_color", new Color(0.25f, 0.65f, 0.72f, 1f)).AsColor();
    public static int RiderIconFrameWidth => GameTheme.Config.GetValue("team", "rider_icon_frame_width", 1).AsInt32();
    public static int RiderIconCornerRadius => GameTheme.Config.GetValue("team", "rider_icon_corner_radius", 4).AsInt32();
    public static Color RiderIconTint => GameTheme.Config.GetValue("team", "rider_icon_tint", new Color(0.32f, 0.75f, 0.82f, 1f)).AsColor();
    public static Color RiderIconDamagedTint => GameTheme.Config.GetValue("team", "rider_icon_damaged_tint", new Color(1.0f, 0.45f, 0.1f, 1f)).AsColor();
    public static Color RiderIconDestroyedTint =>
      GameTheme.Config.GetValue("team", "rider_icon_destroyed_tint", new Color(0.35f, 0.12f, 0.1f, 0.55f)).AsColor();
  }
}
