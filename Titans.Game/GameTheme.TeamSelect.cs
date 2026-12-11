using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [team_select] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class TeamSelect
  {
    public static Color SelectedTeamFill => GameTheme.Config.GetValue("team_select", "selected_team_fill", new Color(0.14f, 0.13f, 0.05f, 0.95f)).AsColor();
    public static Color TeamRowHoverFill => GameTheme.Config.GetValue("team_select", "team_row_hover_fill", new Color(0.16f, 0.20f, 0.28f, 0.35f)).AsColor();
    public static float TeamsPanelStretchRatio => GameTheme.Config.GetValue("team_select", "teams_panel_stretch_ratio", 0.85f).AsSingle();
    public static float RidersPanelStretchRatio => GameTheme.Config.GetValue("team_select", "riders_panel_stretch_ratio", 1.15f).AsSingle();
    public static float TeamRowHeight => GameTheme.Config.GetValue("team_select", "team_row_height", 46f).AsSingle();
    public static float TeamRowBorderWidth => GameTheme.Config.GetValue("team_select", "team_row_border_width", 0.95f).AsSingle();
    public static int TeamRowMarginLeft => GameTheme.Config.GetValue("team_select", "team_row_margin_left", 14).AsInt32();
    public static int TeamRowMarginRight => GameTheme.Config.GetValue("team_select", "team_row_margin_right", 6).AsInt32();
    public static int TeamRowMarginVertical => GameTheme.Config.GetValue("team_select", "team_row_margin_vertical", 4).AsInt32();
    public static int TeamRowFontSize => GameTheme.Config.GetValue("team_select", "team_row_font_size", 15).AsInt32();
    public static int TeamRemoveFontSize => GameTheme.Config.GetValue("team_select", "team_remove_font_size", 16).AsInt32();
  }
}
