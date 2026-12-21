using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [rider_paint] in theme.ini - the house paints (owner,
// 2026-12-20): Scorpions navy/cyan, Hounds off-white/orange
// and Shadows charcoal/gold, all as dashed traces (the V5
// style from the 2026-12-19 palette sheet: wave bands gated
// by noise). Only Cover-material surfaces carry the lines;
// Camo-material surfaces wear the same house background
// without lines (owner item 5, 2026-12-20, superseding the
// 2026-12-19 Ares arrangement). Harpies keep the red camo
// authored in Enyo.blend and Dragons the green camo authored
// in Demeter.blend - no shader paint for those houses.
// Scales are per world unit (the walker normalises every
// model to its spec height, so a world-unit scale reads the
// same on a 1-unit and a 13-unit model file); the values
// convert the Blender previews' model-space scales on the
// Ares file (wave 4.5, noise 3.0, panel cells 2.0 at a
// 12.76 normalisation). Colours are sRGB, matching how the
// shader's source_color uniforms read them.
public static partial class GameTheme
{
  public static class RiderPaint
  {
    // One house's paint values, read from its prefixed
    // keys in [rider_paint] (scorpions_*, hounds_*,
    // shadows_*); the defaults are the palette sheet's
    // sampled colours.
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
    public static float PatternScale => PaintValue("pattern_scale", 0.35f);
    public static float NoiseScale => PaintValue("noise_scale", 0.24f);
    public static float PanelScale => PaintValue("panel_scale", 0.16f);
    // Medea's red camo (Harpies): the Enyo.blend camo
    // composite, triplanar-sampled at this world scale.
    public static float CamoScale => PaintValue("camo_scale", 0.35f);
    public static float CamoRoughness => PaintValue("camo_roughness", 0.5f);

    public static Palette ForHouse(House house) => house switch
    {
      House.Scorpions => new Palette
      {
        BackgroundDark = PaintColor("scorpions_background_dark", new Color(0.10f, 0.14f, 0.25f)),
        BackgroundLight = PaintColor("scorpions_background_light", new Color(0.19f, 0.29f, 0.45f)),
        LineColor = PaintColor("scorpions_line_color", new Color(0.0f, 0.70f, 0.96f)),
        EmissionColor = PaintColor("scorpions_emission_color", new Color(0.0f, 0.77f, 1.0f)),
        EmissionEnergy = PaintValue("scorpions_emission_energy", 2.0f),
        LineWidth = PaintValue("scorpions_line_width", 0.06f),
        Roughness = PaintValue("scorpions_roughness", 0.38f),
      },
      House.Hounds => new Palette
      {
        BackgroundDark = PaintColor("hounds_background_dark", new Color(0.79f, 0.78f, 0.74f)),
        BackgroundLight = PaintColor("hounds_background_light", new Color(0.94f, 0.93f, 0.90f)),
        LineColor = PaintColor("hounds_line_color", new Color(0.91f, 0.55f, 0.12f)),
        EmissionColor = PaintColor("hounds_emission_color", new Color(1.0f, 0.65f, 0.20f)),
        EmissionEnergy = PaintValue("hounds_emission_energy", 0.4f),
        LineWidth = PaintValue("hounds_line_width", 0.06f),
        Roughness = PaintValue("hounds_roughness", 0.42f),
      },
      House.Shadows => new Palette
      {
        BackgroundDark = PaintColor("shadows_background_dark", new Color(0.14f, 0.16f, 0.17f)),
        BackgroundLight = PaintColor("shadows_background_light", new Color(0.24f, 0.26f, 0.27f)),
        LineColor = PaintColor("shadows_line_color", new Color(0.81f, 0.58f, 0.23f)),
        EmissionColor = PaintColor("shadows_emission_color", new Color(1.0f, 0.75f, 0.35f)),
        EmissionEnergy = PaintValue("shadows_emission_energy", 1.6f),
        LineWidth = PaintValue("shadows_line_width", 0.035f),
        Roughness = PaintValue("shadows_roughness", 0.38f),
      },
      _ => null,
    };
  }
}
