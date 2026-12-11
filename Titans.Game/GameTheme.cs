using Godot;
using Titans.Definitions;

namespace Titans;

// The look-and-feel theme (owner, 2026-12-09): every
// colour, size and spacing the UI draws lives in one
// res://theme.ini (Godot ConfigFile, INI) instead of
// scattered constants, so the look can be tuned in a
// text file - edit a value, relaunch, see it, no code,
// no rebuild. Each value falls back to the constant
// the code used before the theme existed, so a missing
// key never changes the look and the file can hold just
// the values being tuned. Radar is the pilot section;
// more sections follow the same pattern (one nested
// class per instrument, one key per value).
public static class GameTheme
{
  private static ConfigFile Loaded;

  // The shared theme file, loaded once. A missing or
  // unreadable file is not an error - every value has
  // a built-in default, so the game draws exactly as
  // before and the file can be created later.
  private static ConfigFile Config
  {
    get
    {
      if (Loaded != null)
      {
        return Loaded;
      }

      Loaded = new ConfigFile();
      if (Loaded.Load(Paths.Theme) != Error.Ok)
      {
        Dbg.Print("THEME theme.ini not found or unreadable; using built-in defaults");
        Loaded = new ConfigFile();
      }

      return Loaded;
    }
  }

  // The cockpit radar (pilot section, owner, 2026-12-09).
  public static class Radar
  {
    public static Color ScopeInk => GameTheme.Config.GetValue("radar", "scope_ink", new Color(0.45f, 0.9f, 0.95f)).AsColor();
    public static Color Panel => GameTheme.Config.GetValue("radar", "panel", new Color(0.03f, 0.06f, 0.09f, 0.5f)).AsColor();
    public static Color EnemyContact => GameTheme.Config.GetValue("radar", "enemy_contact", new Color(Colors.OrangeRed, 0.95f)).AsColor();
    public static Color NeutralContact => GameTheme.Config.GetValue("radar", "neutral_contact", new Color(Colors.White, 0.95f)).AsColor();
    public static Color Friendly => GameTheme.Config.GetValue("radar", "friendly", new Color(Colors.Blue, 0.95f)).AsColor();
    public static Color HeightDeep => GameTheme.Config.GetValue("radar", "height_deep", new Color(0.05f, 0.10f, 0.13f)).AsColor();
    public static Color HeightMid => GameTheme.Config.GetValue("radar", "height_mid", new Color(0.13f, 0.23f, 0.22f)).AsColor();
    public static Color HeightCrest => GameTheme.Config.GetValue("radar", "height_crest", new Color(0.42f, 0.48f, 0.42f)).AsColor();
    public static Color HeightTint => GameTheme.Config.GetValue("radar", "height_tint", new Color(1f, 1f, 1f, 0.75f)).AsColor();
    public static float ContactRadius => GameTheme.Config.GetValue("radar", "contact_radius", 4.5f).AsSingle();
    public static float ContactRimInset => GameTheme.Config.GetValue("radar", "contact_rim_inset", 6f).AsSingle();
    public static float ScopeInset => GameTheme.Config.GetValue("radar", "scope_inset", 10f).AsSingle();
    public static int HeightFanSegments => GameTheme.Config.GetValue("radar", "height_fan_segments", 48).AsInt32();
    public static float GridDivisions => GameTheme.Config.GetValue("radar", "grid_divisions", 12f).AsSingle();
    public static float GridMinorAlpha => GameTheme.Config.GetValue("radar", "grid_minor_alpha", 0.10f).AsSingle();
    public static float GridMajorAlpha => GameTheme.Config.GetValue("radar", "grid_major_alpha", 0.20f).AsSingle();
    public static int RingCount => GameTheme.Config.GetValue("radar", "ring_count", 3).AsInt32();
    public static int RingSegments => GameTheme.Config.GetValue("radar", "ring_segments", 96).AsInt32();
    public static float RingAlpha => GameTheme.Config.GetValue("radar", "ring_alpha", 0.28f).AsSingle();
    public static float RimRingAlpha => GameTheme.Config.GetValue("radar", "rim_ring_alpha", 0.4f).AsSingle();
    public static float RimAlpha => GameTheme.Config.GetValue("radar", "rim_alpha", 0.55f).AsSingle();
    public static int TickStepDeg => GameTheme.Config.GetValue("radar", "tick_step_deg", 10).AsInt32();
    public static int MajorTickDeg => GameTheme.Config.GetValue("radar", "major_tick_deg", 30).AsInt32();
    public static float TickLength => GameTheme.Config.GetValue("radar", "tick_length", 5f).AsSingle();
    public static float MajorTickLength => GameTheme.Config.GetValue("radar", "major_tick_length", 9f).AsSingle();
    public static float TickAlpha => GameTheme.Config.GetValue("radar", "tick_alpha", 0.5f).AsSingle();
    public static float MajorTickAlpha => GameTheme.Config.GetValue("radar", "major_tick_alpha", 0.85f).AsSingle();
    public static float MajorTickWidth => GameTheme.Config.GetValue("radar", "major_tick_width", 1.5f).AsSingle();
    public static float MinNorthDirSq => GameTheme.Config.GetValue("radar", "min_north_dir_sq", 0.001f).AsSingle();
    public static float CardinalLabelInset => GameTheme.Config.GetValue("radar", "cardinal_label_inset", 11f).AsSingle();
    public static int CardinalLabelFontSize => GameTheme.Config.GetValue("radar", "cardinal_label_font_size", 10).AsInt32();
    public static float CardinalLabelAlpha => GameTheme.Config.GetValue("radar", "cardinal_label_alpha", 0.95f).AsSingle();
    public static float CardinalLabelBoxWidth => GameTheme.Config.GetValue("radar", "cardinal_label_box_width", 12f).AsSingle();
    public static float OuterRingGap => GameTheme.Config.GetValue("radar", "outer_ring_gap", 6f).AsSingle();
    public static float OuterRingAlpha => GameTheme.Config.GetValue("radar", "outer_ring_alpha", 0.30f).AsSingle();
    public static float CornerBracketInset => GameTheme.Config.GetValue("radar", "corner_bracket_inset", 5f).AsSingle();
    public static float CornerBracketLength => GameTheme.Config.GetValue("radar", "corner_bracket_length", 12f).AsSingle();
    public static float CornerBracketAlpha => GameTheme.Config.GetValue("radar", "corner_bracket_alpha", 0.45f).AsSingle();
  }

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

  // The centre reticle (owner, 2026-12-11): solid-white
  // centre cross with a tiny box, faint semi-transparent
  // cyan hairlines around it over a faint dark border so
  // it reads on light and dark ground, sparse ticks
  // floating clear of the lines they decorate.
  // Same pattern as Radar/Hud.
  public static class Reticle
  {
    public static Color Centre => GameTheme.Config.GetValue("reticle", "centre", new Color(1f, 1f, 1f)).AsColor();
    public static Color Surround => GameTheme.Config.GetValue("reticle", "surround", new Color(0.2f, 0.7f, 1f, 0.35f)).AsColor();
    public static Color Tip => GameTheme.Config.GetValue("reticle", "tip", new Color(1f, 1f, 1f, 0.35f)).AsColor();
    public static Color Border => GameTheme.Config.GetValue("reticle", "border", new Color(0f, 0f, 0f, 0.3f)).AsColor();
    public static Color Hitmark => GameTheme.Config.GetValue("reticle", "hitmark", new Color(1f, 1f, 1f)).AsColor();
    public static float LineWidth => GameTheme.Config.GetValue("reticle", "line_width", 0.5f).AsSingle();
    public static float CentreWidth => GameTheme.Config.GetValue("reticle", "centre_width", 1f).AsSingle();
    public static float BorderWidth => GameTheme.Config.GetValue("reticle", "border_width", 0.25f).AsSingle();
    public static float CentreHalf => GameTheme.Config.GetValue("reticle", "centre_half", 6f).AsSingle();
    public static float CentreBoxHalf => GameTheme.Config.GetValue("reticle", "centre_box_half", 2f).AsSingle();
    public static float InnerArcRadius => GameTheme.Config.GetValue("reticle", "inner_arc_radius", 23f).AsSingle();
    public static float InnerArcSpanDeg => GameTheme.Config.GetValue("reticle", "inner_arc_span_deg", 60f).AsSingle();
    public static float TickInnerRadius => GameTheme.Config.GetValue("reticle", "tick_inner_radius", 28f).AsSingle();
    public static float TickOuterRadius => GameTheme.Config.GetValue("reticle", "tick_outer_radius", 31f).AsSingle();
    public static float TickStepDeg => GameTheme.Config.GetValue("reticle", "tick_step_deg", 22.5f).AsSingle();
    public static float DashInnerRadius => GameTheme.Config.GetValue("reticle", "dash_inner_radius", 33f).AsSingle();
    public static float DashOuterRadius => GameTheme.Config.GetValue("reticle", "dash_outer_radius", 36f).AsSingle();
    public static float BracketRadius => GameTheme.Config.GetValue("reticle", "bracket_radius", 45f).AsSingle();
    public static float BracketHalfSpanDeg => GameTheme.Config.GetValue("reticle", "bracket_half_span_deg", 35f).AsSingle();
    public static float BracketTickGap => GameTheme.Config.GetValue("reticle", "bracket_tick_gap", 2f).AsSingle();
    public static float BracketTickLength => GameTheme.Config.GetValue("reticle", "bracket_tick_length", 2f).AsSingle();
    public static float BracketTickStepDeg => GameTheme.Config.GetValue("reticle", "bracket_tick_step_deg", 10f).AsSingle();
    public static float LineInnerRadius => GameTheme.Config.GetValue("reticle", "line_inner_radius", 38f).AsSingle();
    public static float TipOuterRadius => GameTheme.Config.GetValue("reticle", "tip_outer_radius", 42f).AsSingle();
    public static float HitmarkOuter => GameTheme.Config.GetValue("reticle", "hitmark_outer", 22f).AsSingle();
    public static float HitmarkInner => GameTheme.Config.GetValue("reticle", "hitmark_inner", 12f).AsSingle();
    public static float HitmarkWidth => GameTheme.Config.GetValue("reticle", "hitmark_width", 3.5f).AsSingle();
  }
}

