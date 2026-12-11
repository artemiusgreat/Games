using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// the in-game HUD. Split into partial files 2026-12-11 so
// each section stays under the file-length cap as the
// theme rollout reaches every area.
public static partial class GameTheme
{
  // The in-game HUD (owner, 2026-12-10): panel, text,
  // bar and popup colours. Same pattern as Radar.
  public static class Hud
  {
    public static Color HudCyan => GameTheme.Config.GetValue("hud", "hud_cyan", new Color(0.30f, 0.80f, 0.95f)).AsColor();
    public static Color HudRed => GameTheme.Config.GetValue("hud", "hud_red", new Color(1.0f, 0.35f, 0.22f)).AsColor();
    public static Color LabelShadow => GameTheme.Config.GetValue("hud", "label_shadow", new Color(0f, 0f, 0f, 0.9f)).AsColor();
    public static Color PanelFillTransparent => GameTheme.Config.GetValue("hud", "panel_fill_transparent", new Color(0, 0, 0, 0)).AsColor();
    public static Color FeedText => GameTheme.Config.GetValue("hud", "feed_text", new Color(0.98f, 0.88f, 0.62f)).AsColor();
    public static Color HeaderText => GameTheme.Config.GetValue("hud", "header_text", new Color(0.90f, 0.96f, 1.0f)).AsColor();
    public static Color HealthText => GameTheme.Config.GetValue("hud", "health_text", new Color(0.85f, 0.95f, 0.85f)).AsColor();
    public static Color HealthFill => GameTheme.Config.GetValue("hud", "health_fill", new Color(0.3f, 0.85f, 0.32f)).AsColor();
    public static Color ShieldFill => GameTheme.Config.GetValue("hud", "shield_fill", new Color(0.45f, 0.7f, 1f)).AsColor();
    public static Color PartText => GameTheme.Config.GetValue("hud", "part_text", new Color(0.75f, 0.8f, 0.85f)).AsColor();
    public static Color PartFill => GameTheme.Config.GetValue("hud", "part_fill", new Color(0.45f, 0.75f, 0.5f)).AsColor();
    public static Color GroupText => GameTheme.Config.GetValue("hud", "group_text", new Color(0.62f, 0.85f, 0.95f)).AsColor();
    public static Color EnemyText => GameTheme.Config.GetValue("hud", "enemy_text", new Color(0.98f, 0.85f, 0.8f)).AsColor();
    public static Color ReadoutText => GameTheme.Config.GetValue("hud", "readout_text", new Color(0.85f, 0.88f, 0.9f)).AsColor();
    public static Color MarkerText => GameTheme.Config.GetValue("hud", "marker_text", new Color(1f, 0.95f, 0.6f)).AsColor();
    public static Color SelectedText => GameTheme.Config.GetValue("hud", "selected_text", new Color(1f, 0.85f, 0.3f)).AsColor();
    public static Color ThrusterReady => GameTheme.Config.GetValue("hud", "thruster_ready", new Color(0.35f, 0.9f, 0.75f)).AsColor();
    public static Color PartWarningFill => GameTheme.Config.GetValue("hud", "part_warning_fill", new Color(0.9f, 0.45f, 0.2f)).AsColor();
    public static Color OverlayDim => GameTheme.Config.GetValue("hud", "overlay_dim", new Color(0f, 0f, 0f, 0.93f)).AsColor();
    public static Color PopupPanel => GameTheme.Config.GetValue("hud", "popup_panel", new Color(0.015f, 0.03f, 0.07f, 0.85f)).AsColor();
    public static Color PopupPanelColorDense => GameTheme.Config.GetValue("hud", "popup_panel_color_dense", new Color(0.015f, 0.03f, 0.07f, 0.88f)).AsColor();
    public static Color PopupBorder => GameTheme.Config.GetValue("hud", "popup_border", new Color(1f, 1f, 1f, 0.18f)).AsColor();
    public static Color PopupGold => GameTheme.Config.GetValue("hud", "popup_gold", new Color(0.98f, 0.80f, 0.35f)).AsColor();
    public static Color PopupInk => GameTheme.Config.GetValue("hud", "popup_ink", new Color(0.92f, 0.94f, 0.96f)).AsColor();
    public static Color PopupSteel => GameTheme.Config.GetValue("hud", "popup_steel", new Color(0.5f, 0.56f, 0.62f, 0.65f)).AsColor();
    public static Color PopupMutedText => GameTheme.Config.GetValue("hud", "popup_muted_text", new Color(0.55f, 0.58f, 0.62f)).AsColor();
    public static Color PopupFace => GameTheme.Config.GetValue("hud", "popup_face", new Color(0.08f, 0.11f, 0.17f, 0.95f)).AsColor();
    public static Color CornerBracket => GameTheme.Config.GetValue("hud", "corner_bracket", new Color(1f, 1f, 1f, 0.9f)).AsColor();
    public static Color WeaponStatus => GameTheme.Config.GetValue("hud", "weapon_status", new Color(1f, 0.42f, 0.32f)).AsColor();
    public static Color EnemyBarFill => GameTheme.Config.GetValue("hud", "enemy_bar_fill", new Color(0.88f, 0.3f, 0.24f)).AsColor();
    public static Color FoeBarFill => GameTheme.Config.GetValue("hud", "foe_bar_fill", new Color(0.88f, 0.45f, 0.24f)).AsColor();
    public static Color BannerSubText => GameTheme.Config.GetValue("hud", "banner_sub_text", new Color(0.9f, 0.9f, 0.9f)).AsColor();
  }
}
