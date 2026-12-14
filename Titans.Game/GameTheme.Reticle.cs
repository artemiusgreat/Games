using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// the centre reticle.
public static partial class GameTheme
{
  // The centre reticle (owner, 2026-12-11; plain cross
  // 2026-12-12, dark orange 2026-12-13 with cyan
  // surroundings; regular mode more transparent): the
  // regular cross stays clearly visible at alpha 0.8
  // while its surroundings sit at 0.25; the sniper
  // reticle keeps the solid centre and stronger border.
  // over a faint dark border so it reads on light and
  // dark ground, sparse ticks floating clear of the
  // lines they decorate.
  // Same pattern as Radar/Hud.
  public static class Reticle
  {
    public static Color Centre => GameTheme.Config.GetValue("reticle", "centre", new Color(0.85f, 0.45f, 0.1f)).AsColor();
    public static Color Surround => GameTheme.Config.GetValue("reticle", "surround", new Color(0.2f, 0.7f, 1f, 0.25f)).AsColor();
    public static Color Tip => GameTheme.Config.GetValue("reticle", "tip", new Color(1f, 1f, 1f, 0.35f)).AsColor();
    public static Color RegularCentre => GameTheme.Config.GetValue("reticle", "regular_centre", new Color(0.85f, 0.45f, 0.1f, 0.8f)).AsColor();
    public static Color RegularBorder => GameTheme.Config.GetValue("reticle", "regular_border", new Color(0f, 0f, 0f, 0.2f)).AsColor();
    public static Color Border => GameTheme.Config.GetValue("reticle", "border", new Color(0f, 0f, 0f, 0.3f)).AsColor();
    public static Color Hitmark => GameTheme.Config.GetValue("reticle", "hitmark", new Color(1f, 1f, 1f)).AsColor();
    public static Color Shadow => GameTheme.Config.GetValue("reticle", "shadow", new Color(0f, 0f, 0f, 0.45f)).AsColor();
    public static float ShadowSpread => GameTheme.Config.GetValue("reticle", "shadow_spread", 4f).AsSingle();
    public static float LineWidth => GameTheme.Config.GetValue("reticle", "line_width", 1.5f).AsSingle();
    public static float CentreWidth => GameTheme.Config.GetValue("reticle", "centre_width", 1f).AsSingle();
    public static float BorderWidth => GameTheme.Config.GetValue("reticle", "border_width", 0.25f).AsSingle();
    public static float CentreHalf => GameTheme.Config.GetValue("reticle", "centre_half", 6f).AsSingle();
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
    public static float HitmarkFadeSeconds => GameTheme.Config.GetValue("reticle", "hitmark_fade_seconds", 0.22f).AsSingle();
    public static int InnerArcPoints => GameTheme.Config.GetValue("reticle", "inner_arc_points", 48).AsInt32();
    public static int BracketArcPoints => GameTheme.Config.GetValue("reticle", "bracket_arc_points", 64).AsInt32();
    public static Color SniperSurround => GameTheme.Config.GetValue("reticle", "sniper_surround", new Color(0.2f, 0.7f, 1f, 0.6f)).AsColor();
    public static Color SniperTip => GameTheme.Config.GetValue("reticle", "sniper_tip", new Color(1f, 1f, 1f, 0.6f)).AsColor();
    public static float SniperLineWidth => GameTheme.Config.GetValue("reticle", "sniper_line_width", 0.5f).AsSingle();
    public static float SniperCentreWidth => GameTheme.Config.GetValue("reticle", "sniper_centre_width", 0.6f).AsSingle();
    public static int SniperInnerArcPoints => GameTheme.Config.GetValue("reticle", "sniper_inner_arc_points", 24).AsInt32();
    public static int SniperBracketArcPoints => GameTheme.Config.GetValue("reticle", "sniper_bracket_arc_points", 32).AsInt32();
  }
}
