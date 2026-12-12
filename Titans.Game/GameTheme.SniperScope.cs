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
    public static float ReticleScale => GameTheme.Config.GetValue("sniper_scope", "reticle_scale", 2.5f).AsSingle();
    public static int ArcSegments => GameTheme.Config.GetValue("sniper_scope", "arc_segments", 128).AsInt32();
    public static float MinScopeSize => GameTheme.Config.GetValue("sniper_scope", "min_scope_size", 10f).AsSingle();
    public static float RingWidth => GameTheme.Config.GetValue("sniper_scope", "ring_width", 2f).AsSingle();
    public static Color ReticleCyan => GameTheme.Config.GetValue("sniper_scope", "reticle_cyan", new Color(0.45f, 0.85f, 1f, 0.55f)).AsColor();
    public static Color Backdrop => GameTheme.Config.GetValue("sniper_scope", "backdrop", new Color(0.02f, 0.05f, 0.10f, 0.60f)).AsColor();
  }
}
