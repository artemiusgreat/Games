using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [rider_paint] in theme.ini - the house paints. Only
// Harpies, Scorpions and Shadows wear Voronoi circuit
// lines (owner, 2026-12-21); Hounds and Dragons wear the
// original camo from their blend files, so ForHouse
// returns null for them and their authored materials
// render untouched. Defaults below match the owner's
// pulled tunings (8a05e21). Harpies bright red is sampled
// from the Enyo.blend red camo (dark = composite mean,
// light = bright-area mean); the owner retuned their
// lines from white to gold in 8a05e21.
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
    public static float PatternScale => PaintValue("pattern_scale", 1.0f);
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
      // 199/60/51); gold lines, emission energy 0.5 and
      // width 0.01 are the owner's 8a05e21 tunings.
      House.Harpies => new Palette
      {
        BackgroundDark = PaintColor("harpies_background_dark", new Color(0.50f, 0.14f, 0.11f)),
        BackgroundLight = PaintColor("harpies_background_light", new Color(0.78f, 0.24f, 0.20f)),
        LineColor = PaintColor("harpies_line_color", new Color(0.81f, 0.58f, 0.23f)),
        EmissionColor = PaintColor("harpies_emission_color", new Color(0.81f, 0.58f, 0.23f)),
        EmissionEnergy = PaintValue("harpies_emission_energy", 0.5f),
        LineWidth = PaintValue("harpies_line_width", 0.01f),
        Roughness = PaintValue("harpies_roughness", 0.38f),
      },
      // Hounds and Dragons wear the original camo from
      // their blend files (owner, 2026-12-21): no palette,
      // so KindFor returns None and the authored Camo/
      // Cover materials render untouched. Their hounds_*/
      // dragons_* theme.ini keys are kept (owner tunings)
      // in case the owner switches them back to lines.
      _ => null,
    };
  }
}
