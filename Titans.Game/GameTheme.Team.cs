using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// the status/team info-section ([team], bottom-left) - its
// own fonts, colours, shadows and panel/border values,
// independent of [hud] and [target].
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
    public static Color PanelFillTransparent => GameTheme.Config.GetValue("team", "panel_fill_transparent", new Color(0.0f, 0.0f, 0.0f, 0.0f)).AsColor();
    public static float PanelAccentBorderAlpha => GameTheme.Config.GetValue("team", "panel_accent_border_alpha", 0.0f).AsSingle();
    public static float PanelBorderWidth => GameTheme.Config.GetValue("team", "panel_border_width", 1.0f).AsSingle();
    public static Color HealthText => GameTheme.Config.GetValue("team", "health_text", new Color(1.0f, 1.0f, 1.0f, 1f)).AsColor();
    public static int MainHealthFontSize => GameTheme.Config.GetValue("team", "main_health_font_size", 16).AsInt32();
    public static Color HealthFill => GameTheme.Config.GetValue("team", "health_fill", new Color(1.0f, 0.15f, 0.1f, 1f)).AsColor();
    public static Color TeamHullFill => GameTheme.Config.GetValue("team", "team_hull_fill", new Color(1.0f, 0.15f, 0.1f, 1f)).AsColor();
    public static Color ShieldFill => GameTheme.Config.GetValue("team", "shield_fill", new Color(0.1f, 0.5f, 1.0f, 1f)).AsColor();
    public static int TeamHpFontSize => GameTheme.Config.GetValue("team", "team_hp_font_size", 13).AsInt32();
    public static Color PartText => GameTheme.Config.GetValue("team", "part_text", new Color(1.0f, 1.0f, 1.0f, 1f)).AsColor();
    public static int PartLabelFontSize => GameTheme.Config.GetValue("team", "part_label_font_size", 10).AsInt32();
    public static Color PartFill => GameTheme.Config.GetValue("team", "part_fill", new Color(1.0f, 0.15f, 0.1f, 1f)).AsColor();
    public static Color PartWarningFill => GameTheme.Config.GetValue("team", "part_warning_fill", new Color(0.9f, 0.45f, 0.2f, 1f)).AsColor();
    public static Color ThrusterReady => GameTheme.Config.GetValue("team", "thruster_ready", new Color(0.65f, 0.35f, 1.0f, 1f)).AsColor();
    public static Color ThrusterCharging => GameTheme.Config.GetValue("team", "thruster_charging", new Color(1.0f, 0.15f, 0.1f, 1f)).AsColor();
    public static Color ThrusterLabelText => GameTheme.Config.GetValue("team", "thruster_label_text", new Color(1.0f, 1.0f, 1.0f, 1f)).AsColor();
    public static Color DeadFill => GameTheme.Config.GetValue("team", "dead_fill", new Color(0.5f, 0.2f, 0.18f, 1f)).AsColor();
    public static Color DeadLabelText => GameTheme.Config.GetValue("team", "dead_label_text", new Color(1f, 0.4f, 0.32f, 1f)).AsColor();
    public static Color PodPanelFill => GameTheme.Config.GetValue("team", "pod_panel_fill", new Color(0.0f, 0.0f, 0.0f, 0.4f)).AsColor();
    public static float PodPanelPaddingX => GameTheme.Config.GetValue("team", "pod_panel_padding_x", 8.0f).AsSingle();
    public static float PodPanelPaddingY => GameTheme.Config.GetValue("team", "pod_panel_padding_y", 6.0f).AsSingle();
    public static int PodPanelCornerRadius => GameTheme.Config.GetValue("team", "pod_panel_corner_radius", 4).AsInt32();
    public static float PartLabelWidth => GameTheme.Config.GetValue("team", "part_label_width", 76.0f).AsSingle();
    public static float PartBarWidth => GameTheme.Config.GetValue("team", "part_bar_width", 67.0f).AsSingle();
    public static float PartBarHeight => GameTheme.Config.GetValue("team", "part_bar_height", 8.0f).AsSingle();
    public static float TeamBarHeight => GameTheme.Config.GetValue("team", "team_bar_height", 8.0f).AsSingle();
    public static float ThrusterBarHeight => GameTheme.Config.GetValue("team", "thruster_bar_height", 8.0f).AsSingle();
    public static int PartRowSeparation => GameTheme.Config.GetValue("team", "part_row_separation", 8).AsInt32();
    public static int MaxTeamHpRows => GameTheme.Config.GetValue("team", "max_team_hp_rows", 3).AsInt32();
    public static float PartLowHealthFraction => GameTheme.Config.GetValue("team", "part_low_health_fraction", 0.35f).AsSingle();
    public static float ThrusterFullChargeFraction => GameTheme.Config.GetValue("team", "thruster_full_charge_fraction", 0.999f).AsSingle();
  }
}
