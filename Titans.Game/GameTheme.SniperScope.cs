using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [sniper_scope] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class SniperScope
  {
    public static float ReticleRadius => GameTheme.Config.GetValue("sniper_scope", "reticle_radius", 150f).AsSingle();
    public static int ReticleQuadrants => GameTheme.Config.GetValue("sniper_scope", "reticle_quadrants", 4).AsInt32();
    public static int ArcSegments => GameTheme.Config.GetValue("sniper_scope", "arc_segments", 128).AsInt32();
    public static float InnerRingScale => GameTheme.Config.GetValue("sniper_scope", "inner_ring_scale", 0.70f).AsSingle();
    public static float TickInnerScale => GameTheme.Config.GetValue("sniper_scope", "tick_inner_scale", 0.84f).AsSingle();
    public static float CrossArmOuterScale => GameTheme.Config.GetValue("sniper_scope", "cross_arm_outer_scale", 0.66f).AsSingle();
    public static float CrossArmInner => GameTheme.Config.GetValue("sniper_scope", "cross_arm_inner", 16f).AsSingle();
    public static float MinScopeSize => GameTheme.Config.GetValue("sniper_scope", "min_scope_size", 10f).AsSingle();
    public static float RingWidth => GameTheme.Config.GetValue("sniper_scope", "ring_width", 2f).AsSingle();
    public static float InnerRingWidth => GameTheme.Config.GetValue("sniper_scope", "inner_ring_width", 1.25f).AsSingle();
    public static float TickWidth => GameTheme.Config.GetValue("sniper_scope", "tick_width", 2.5f).AsSingle();
    public static float CrossArmWidth => GameTheme.Config.GetValue("sniper_scope", "cross_arm_width", 1.25f).AsSingle();
    public static float CentreDotRadius => GameTheme.Config.GetValue("sniper_scope", "centre_dot_radius", 2.6f).AsSingle();
    public static Color ReticleCyan => GameTheme.Config.GetValue("sniper_scope", "reticle_cyan", new Color(0.45f, 0.85f, 1f, 0.55f)).AsColor();
    public static Color InnerRingRed => GameTheme.Config.GetValue("sniper_scope", "inner_ring_red", new Color(1f, 0.38f, 0.28f, 0.40f)).AsColor();
    public static Color Backdrop => GameTheme.Config.GetValue("sniper_scope", "backdrop", new Color(0.02f, 0.05f, 0.10f, 0.60f)).AsColor();
    public static Color CrossArmColour => GameTheme.Config.GetValue("sniper_scope", "cross_arm_colour", new Color(0.92f, 0.96f, 1f, 0.38f)).AsColor();
    public static Color CentreDotColour => GameTheme.Config.GetValue("sniper_scope", "centre_dot_colour", new Color(1f, 0.85f, 0.3f, 0.80f)).AsColor();
  }
}
