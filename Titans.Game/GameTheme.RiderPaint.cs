using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [rider_paint] in theme.ini - the house paints (owner,
// 2026-12-20): Scorpions navy/cyan, Hounds off-white/navy
// and Shadows charcoal/gold, all as Voronoi circuit lines
// (owner, 2026-12-21, replacing the straight traces;
// defaults below match the owner's pulled tunings).
// Harpies (bright red/white) and Dragons (bright green/
// pale mint) joined the same system 2026-12-21, replacing
// the red/green camo authored in their blends; their
// background colours are sampled from that camo (dark =
// composite mean, light = bright-area mean, see below).
// Only Cover-material surfaces carry the lines;
// Camo-material surfaces wear the same house background
// without lines (owner item 5, 2026-12-20, superseding the
// 2026-12-19 Ares arrangement).
// Scales are per world unit (the walker normalises every
// model to its spec height, so a world-unit scale reads the
// same on a 1-unit and a 13-unit model file); the values
// pattern_scale is Voronoi cells per world unit and
// line_width a world-unit width, so spacing and thickness
// read the same on every rider. Colours are sRGB,
// matching how the shader's source_color uniforms
// read them.
public static partial class GameTheme
{
  public static class RiderPaint
  {
    // One house's paint values, read from its prefixed
    // keys in [rider_paint] (harpies_*, scorpions_*,
    // hounds_*, shadows_*, dragons_*); the defaults match
    // theme.ini.
    public sealed class Palette
    {
      public Color BackgroundDark { get; set; }
      public Color BackgroundLight { get; set; }
      public Color LineColor { get; set; }
      public Color EmissionColor { get; set; }
      public float EmissionEnergy { get; set; }
      public float LineWidth { get; set; }
      public float Roughness { get; set; }
    }

    private static Color PaintColor(string key, Color fallback) =>
      GameTheme.Config.GetValue("rider_paint", key, fallback).AsColor();

    private static float PaintValue(string key, float fallback) =>
      GameTheme.Config.GetValue("rider_paint", key, fallback).AsSingle();

    // Shared pattern geometry, same for every painted house.
    public static float PatternScale => PaintValue("pattern_scale", 1.2f);
    public static float PanelScale => PaintValue("panel_scale", 0.16f);
    public static Palette ForHouse(House house) => house switch
    {
      House.Scorpions => new Palette
      {
        BackgroundDark = PaintColor("scorpions_background_dark", new Color(0.10f, 0.14f, 0.25f)),
        BackgroundLight = PaintColor("scorpions_background_light", new Color(0.19f, 0.29f, 0.45f)),
        LineColor = PaintColor("scorpions_line_color", new Color(0.0f, 0.70f, 0.96f)),
        EmissionColor = PaintColor("scorpions_emission_color", new Color(0.0f, 0.77f, 1.0f)),
        EmissionEnergy = PaintValue("scorpions_emission_energy", 2.5f),
        LineWidth = PaintValue("scorpions_line_width", 0.01f),
        Roughness = PaintValue("scorpions_roughness", 0.38f),
      },
      House.Hounds => new Palette
      {
        BackgroundDark = PaintColor("hounds_background_dark", new Color(0.79f, 0.78f, 0.74f)),
        BackgroundLight = PaintColor("hounds_background_light", new Color(0.94f, 0.93f, 0.90f)),
        LineColor = PaintColor("hounds_line_color", new Color(0.10f, 0.14f, 0.25f)),
        EmissionColor = PaintColor("hounds_emission_color", new Color(0.10f, 0.14f, 0.25f)),
        EmissionEnergy = PaintValue("hounds_emission_energy", 2.5f),
        LineWidth = PaintValue("hounds_line_width", 0.05f),
        Roughness = PaintValue("hounds_roughness", 0.15f),
      },
      House.Shadows => new Palette
      {
        BackgroundDark = PaintColor("shadows_background_dark", new Color(0.14f, 0.16f, 0.17f)),
        BackgroundLight = PaintColor("shadows_background_light", new Color(0.24f, 0.26f, 0.27f)),
        LineColor = PaintColor("shadows_line_color", new Color(0.81f, 0.58f, 0.23f)),
        EmissionColor = PaintColor("shadows_emission_color", new Color(1.0f, 0.75f, 0.35f)),
        EmissionEnergy = PaintValue("shadows_emission_energy", 2.5f),
        LineWidth = PaintValue("shadows_line_width", 0.01f),
        Roughness = PaintValue("shadows_roughness", 0.38f),
      },
      // Harpies: bright red sampled from the Enyo.blend red
      // camo composite (mean 127/35/29, bright-area mean
      // 199/60/51), white lines (owner, 2026-12-21). White
      // emission energy stays moderate: white albedo is
      // already full-bright when lit, so the other houses'
      // 2.5 would clip the traces to a blown-out glare.
      House.Harpies => new Palette
      {
        BackgroundDark = PaintColor("harpies_background_dark", new Color(0.50f, 0.14f, 0.11f)),
        BackgroundLight = PaintColor("harpies_background_light", new Color(0.78f, 0.24f, 0.20f)),
        LineColor = PaintColor("harpies_line_color", new Color(1.0f, 1.0f, 1.0f)),
        EmissionColor = PaintColor("harpies_emission_color", new Color(1.0f, 1.0f, 1.0f)),
        EmissionEnergy = PaintValue("harpies_emission_energy", 0.5f),
        LineWidth = PaintValue("harpies_line_width", 0.02f),
        Roughness = PaintValue("harpies_roughness", 0.38f),
      },
      // Dragons: bright green sampled from the Demeter.blend
      // green camo composite (mean 38/91/35, bright-area
      // mean 65/145/61), pale mint lines (owner asked for
      // black #000 or a better schema, 2026-12-21: black
      // reads on the light panels but sinks into the dark
      // ones and cannot emit, mint keeps contrast on both
      // and glows like the other lined houses).
      House.Dragons => new Palette
      {
        BackgroundDark = PaintColor("dragons_background_dark", new Color(0.15f, 0.36f, 0.14f)),
        BackgroundLight = PaintColor("dragons_background_light", new Color(0.26f, 0.57f, 0.24f)),
        LineColor = PaintColor("dragons_line_color", new Color(0.85f, 1.0f, 0.88f)),
        EmissionColor = PaintColor("dragons_emission_color", new Color(0.85f, 1.0f, 0.88f)),
        EmissionEnergy = PaintValue("dragons_emission_energy", 0.8f),
        LineWidth = PaintValue("dragons_line_width", 0.02f),
        Roughness = PaintValue("dragons_roughness", 0.38f),
      },
      _ => null,
    };
  }
}
