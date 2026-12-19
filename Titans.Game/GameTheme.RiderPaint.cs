using Godot;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [rider_paint] in theme.ini - the navy/cyan procedural
// line paint worn by surfaces whose model material is
// named Camo, and the same dark navy without lines on
// Cover surfaces (owner, 2026-12-19: Ares lines style
// #1, Voronoi circuit seams on Camo meshes only). Colours are
// the preview's linear values written as sRGB, matching
// how the shader's source_color uniforms read them.
public static partial class GameTheme
{
  public static class RiderPaint
  {
    public static Color NavyDark => GameTheme.Config.GetValue("rider_paint", "navy_dark", new Color(0.10f, 0.14f, 0.25f)).AsColor();
    public static Color NavyLight => GameTheme.Config.GetValue("rider_paint", "navy_light", new Color(0.19f, 0.29f, 0.45f)).AsColor();
    public static Color LineColor => GameTheme.Config.GetValue("rider_paint", "line_color", new Color(0.0f, 0.70f, 0.96f)).AsColor();
    public static Color EmissionColor => GameTheme.Config.GetValue("rider_paint", "emission_color", new Color(0.0f, 0.77f, 1.0f)).AsColor();
    public static float EmissionEnergy => GameTheme.Config.GetValue("rider_paint", "emission_energy", 2.0f).AsSingle();
    public static float PatternScale => GameTheme.Config.GetValue("rider_paint", "pattern_scale", 6.5f).AsSingle();
    public static float LineWidth => GameTheme.Config.GetValue("rider_paint", "line_width", 0.02f).AsSingle();
    public static float Roughness => GameTheme.Config.GetValue("rider_paint", "roughness", 0.38f).AsSingle();
  }
}
