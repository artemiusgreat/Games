using Godot;
using System.Text;
using Titans.Definitions;

namespace Titans;

// Shared look + procedural art for the front-end flow screens.
// Palette: deep navy panels, steel borders, champagne-gold headers -
// the storefront of the game, matching the RiderLab console.
public static partial class FlowUi
{

  public static float RiderSliderMin()
  {
    var probe = NavHeading("", RiderSelectorFontSize, Gold, HorizontalAlignment.Center);
    var font = probe.GetThemeFont("font");
    float w = 0f;
    foreach (var s in RiderSpecs.AvailableRiders)
    {
      var t = $"{NameCase(s.Name)} - {s.Tonnage:F0}T - {NameCase(s.ClassLabel)} - Active";
      w = Mathf.Max(w, font.GetStringSize(t, HorizontalAlignment.Left, -1f, RiderSelectorFontSize).X);
    }
    return w + RiderSliderExtraWidth;
  }

  // A description on a desk monitor: bezel, dark screen,
  // scanlines. The bezel fits BOTH children to its rect
  // directly (a PanelContainer fits every child): the screen,
  // then the scanlines over it - no intermediate plain
  // Control (it silently zeroes the chain's minimum size).
  public static Control Monitor(Control inner)
  {
    var bezel = new PanelContainer();
    bezel.AddThemeStyleboxOverride("panel", MonitorBezel());
    var screen = new PanelContainer();
    screen.AddThemeStyleboxOverride("panel", MonitorScreen());
    bezel.AddChild(screen);
    screen.AddChild(inner);
    var scan = new TextureRect
    {
      Texture = ScanlineTexture(),
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.Scale,
      MouseFilter = Control.MouseFilterEnum.Ignore
    };
    bezel.AddChild(scan);
    return bezel;
  }

  // Keep a monitor label exactly as wide as its scroll
  // viewport (minus the scrollbar), so the text reflows to
  // the full screen width whenever the window changes size.
  public const float ScrollbarAllowance = 14f;
  public const float MinFitTextWidth = 40f;

  public static void FitTextWidth(ScrollContainer scroll, Label label)
  {
    if (scroll == null || label == null)
    {
      return;
    }

    float w = scroll.Size.X - ScrollbarAllowance;
    if (w > MinFitTextWidth)
    {
      label.CustomMinimumSize = new Vector2(w, label.CustomMinimumSize.Y);
    }
  }

  public static string ThreatPips(int threat)
  {
    var sb = new StringBuilder();
    for (int i = 0; i < ThreatPipCount; i++)
    {
      sb.Append(i < threat ? "●" : "○");
    }

    return sb.ToString();
  }

  // ---------- procedural textures ----------

  // The backdrop's noise is the shared sin-hash value noise
  public static readonly Color CloudColor = new(0.95f, 0.97f, 1.0f);

  // A shaded planet disc: fbm continents over a deep base, polar
  // caps, and a baked terminator (light from the upper left), so
  // the flat texture reads as a globe on the orbital screen.
  public const int PlanetTextureSize = 512;

  // Planet recipe (owner, 2026-11-27): the continent/detail
  // noise scales and seed decorrelators, the land/polar/cloud
  // blend thresholds and gains, and the sphere shading.
  private static readonly Vector2 PlanetLightVector = new(-0.55f, -0.62f); // normalized at use
  private const float PlanetContinentScale = 3.1f;
  private const float PlanetContinentSeedX = 13.7f;
  private const float PlanetContinentSeedZ = 7.3f;
  private const int PlanetContinentOctaves = 5;
  private const float PlanetDetailScale = 9f;
  private const float PlanetDetailSeedX = 3f;
  private const float PlanetDetailSeedZ = 5f;
  private const int PlanetDetailOctaves = 4;
  private const float PlanetLandThreshold = 0.52f;
  private const float PlanetPolarBlendBase = 0.55f;
  private const float PlanetPolarBlendGain = 1.6f;
  private const float PlanetPolarBlendMax = 0.45f;
  private const float PlanetBaseBlendBase = 0.30f;
  private const float PlanetBaseBlendGain = 1.4f;
  private const float PlanetBaseBlendMax = 0.55f;
  private const float PlanetCapStart = 0.72f;
  private const float PlanetCapFull = 0.92f;
  private const float PlanetCapDetailWobble = 0.14f;
  private const float PlanetCapStrength = 0.85f;
  private const float PlanetCloudScaleU = 2.2f;
  private const float PlanetCloudScaleV = 6.5f;
  private const float PlanetCloudOffset = 40f;
  private const int PlanetCloudOctaves = 3;
  private const float PlanetCloudThreshold = 0.60f;
  private const float PlanetCloudGain = 1.5f;
  private const float PlanetCloudMax = 0.4f;
  private const float PlanetDiffuseFlat = 0.5f;
  private const float PlanetDiffuseHeight = 0.85f;
  private const float PlanetDiffuseMin = 0.06f;
  private const float PlanetDiffuseMax = 1.12f;
  private const float PlanetLimbBase = 0.72f;
  private const float PlanetLimbGain = 0.28f;

  public static ImageTexture PlanetTexture(PlanetDef p, int size = PlanetTextureSize, float seed = 0f)
  {
    var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
    var light = PlanetLightVector.Normalized();
    for (int j = 0; j < size; j++)
    {
      for (int i = 0; i < size; i++)
      {
        float u = (i / (float)(size - 1)) * 2f - 1f;
        float v = (j / (float)(size - 1)) * 2f - 1f;
        float r2 = u * u + v * v;
        if (r2 > 1f) { img.SetPixel(i, j, Transparent); continue; }
        float nz = Mathf.Sqrt(1f - r2);
        float n = TerrainMath.FbmSin(u * PlanetContinentScale + seed * PlanetContinentSeedX, v * PlanetContinentScale - seed * PlanetContinentSeedZ,
          PlanetContinentOctaves);
        float detail = TerrainMath.FbmSin(u * PlanetDetailScale - seed * PlanetDetailSeedX, v * PlanetDetailScale + seed * PlanetDetailSeedZ,
          PlanetDetailOctaves);
        Color col = n > PlanetLandThreshold
            ? p.LandColor.Lerp(p.PolarColor, Mathf.Clamp((detail - PlanetPolarBlendBase) * PlanetPolarBlendGain, 0f, PlanetPolarBlendMax))
            : p.BaseColor.Lerp(p.LandColor, Mathf.Clamp((n - PlanetBaseBlendBase) * PlanetBaseBlendGain, 0f, PlanetBaseBlendMax));
        // Polar caps.
        float cap = Mathf.SmoothStep(PlanetCapStart, PlanetCapFull, Mathf.Abs(v) + (detail - 0.5f) * PlanetCapDetailWobble);
        col = col.Lerp(p.PolarColor, cap * PlanetCapStrength);
        // Wispy cloud bands.
        float cloud = TerrainMath.FbmSin(u * PlanetCloudScaleU + PlanetCloudOffset + seed, v * PlanetCloudScaleV, PlanetCloudOctaves);
        col = col.Lerp(CloudColor, Mathf.Clamp((cloud - PlanetCloudThreshold) * PlanetCloudGain, 0f, PlanetCloudMax));
        // Sphere shading: diffuse from the light dir + limb darkening.
        float diff = Mathf.Clamp(new Vector2(u, v).Dot(light) * PlanetDiffuseFlat + nz * PlanetDiffuseHeight, PlanetDiffuseMin, PlanetDiffuseMax);
        float limb = PlanetLimbBase + PlanetLimbGain * nz;
        col = new Color(col.R * diff * limb, col.G * diff * limb, col.B * diff * limb, 1f);
        img.SetPixel(i, j, col);
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  // Stylized top-down of the tournament arena for the map card:
  // dry-grass mottling, the flat mesa disc at the center, and the
  // three spawn pads on their triangle.
  public const int ArenaTextureSize = 512;
  public const float ArenaWorldHalfExtent = 130f;
  public static readonly Color PadSurfaceColor = new(0.72f, 0.74f, 0.78f);
  public static readonly Color PadRingColor = new(0.20f, 0.21f, 0.24f);

  // Arena-card palettes per biome (0 desert, 1 forest,
  // 2 city - the same indices the card caller passes).
  private static readonly Color DesertGrass = new(0.72f, 0.58f, 0.34f);
  private static readonly Color ForestGrass = new(0.42f, 0.40f, 0.22f);
  private static readonly Color CityGrass = new(0.33f, 0.34f, 0.36f);
  private static readonly Color DesertDry = new(0.79f, 0.65f, 0.40f);
  private static readonly Color ForestDry = new(0.55f, 0.47f, 0.28f);
  private static readonly Color CityDry = new(0.40f, 0.40f, 0.42f);
  private static readonly Color ArenaRock = new(0.48f, 0.40f, 0.33f);
  private static readonly Color CityRock = new(0.44f, 0.44f, 0.46f);
  private static readonly Color DesertMesaTop = new(0.82f, 0.68f, 0.45f);
  private static readonly Color ForestMesaTop = new(0.62f, 0.54f, 0.42f);
  private static readonly Color CityMesaTop = new(0.50f, 0.50f, 0.52f);
  // Arena-card recipe: mottle noise, the city street grid,
  // the rim hills, the mesa, the pads and the vignette.
  private const float ArenaNoiseScale = 0.045f;
  private const float ArenaNoiseOffset = 7f;
  private const int ArenaNoiseOctaves = 4;
  private const float ArenaDryBlendBase = 0.3f;
  private const float ArenaDryBlendGain = 1.8f;
  private const float StreetGridPeriod = 26f;
  private const float StreetGridHalf = 13f;
  private const float StreetBlockMin = 11.4f;
  private const float StreetDarken = 0.35f;
  private const float RimStartRadius = 96f;
  private const float RimFullRadius = 128f;
  private const float RimNoiseWobble = 22f;
  private const float MesaWallOuter = 15.5f;
  private const float MesaTopRadius = 13.5f;
  private const float PadSurfaceRadius = 5.5f;
  private const float PadRingRadius = 7.5f;
  private const float VignetteStrength = 0.25f;
  private const float VignetteStart = 90f;
  private const float VignetteFull = 130f;

  public static ImageTexture ArenaTexture(int size = ArenaTextureSize, int biome = 1)
  {
    var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
    var grass = ForestGrass;
    if (biome == 0) { grass = DesertGrass; }
    else if (biome == 2) { grass = CityGrass; }
    var dry = ForestDry;
    if (biome == 0) { dry = DesertDry; }
    else if (biome == 2) { dry = CityDry; }
    var rock = biome == 2 ? CityRock : ArenaRock;
    var mesaTop = ForestMesaTop;
    if (biome == 0) { mesaTop = DesertMesaTop; }
    else if (biome == 2) { mesaTop = CityMesaTop; }
    float half = size / 2f;
    var pads = new[]
    {
            new Vector2(0f, 80f), new Vector2(-69.3f, -40f), new Vector2(69.3f, -40f)
        };
    for (int j = 0; j < size; j++)
    {
      for (int i = 0; i < size; i++)
      {
        float wx = (i - half) / half * ArenaWorldHalfExtent;
        float wz = (j - half) / half * ArenaWorldHalfExtent;
        float r = Mathf.Sqrt(wx * wx + wz * wz);
        float n = TerrainMath.FbmSin(wx * ArenaNoiseScale + ArenaNoiseOffset, wz * ArenaNoiseScale, ArenaNoiseOctaves);
        Color col = grass.Lerp(dry, Mathf.Clamp((n - ArenaDryBlendBase) * ArenaDryBlendGain, 0f, 1f));
        if (biome == 2)
        {
          // City: a street grid over the blocks.
          float gx = Mathf.Abs(((wx + StreetGridHalf) % StreetGridPeriod + StreetGridPeriod) % StreetGridPeriod - StreetGridHalf);
          float gz = Mathf.Abs(((wz + StreetGridHalf) % StreetGridPeriod + StreetGridPeriod) % StreetGridPeriod - StreetGridHalf);
          if (Mathf.Min(gx, gz) > StreetBlockMin)
          {
            col = col.Darkened(StreetDarken);
          }
        }
        if (r > RimStartRadius)
        {
          col = col.Lerp(rock, Mathf.SmoothStep(RimStartRadius, RimFullRadius, r + (n - 0.5f) * RimNoiseWobble)); // rim hills
        }

        if (r < MesaWallOuter)
        {
          col = col.Lerp(rock, Mathf.SmoothStep(MesaWallOuter, MesaTopRadius, r));                 // mesa wall
        }

        if (r < MesaTopRadius)
        {
          col = mesaTop;                                                          // mesa top
        }

        foreach (var p in pads)
        {
          float d = new Vector2(wx - p.X, wz - p.Y).Length();
          if (d < PadSurfaceRadius)
          {
            col = PadSurfaceColor;
          }
          else if (d < PadRingRadius)
          {
            col = PadRingColor;
          }
        }
        float vig = 1f - VignetteStrength * Mathf.SmoothStep(VignetteStart, VignetteFull, r);
        img.SetPixel(i, j, new Color(col.R * vig, col.G * vig, col.B * vig, 1f));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  // Deep-space panorama for the flow backdrop: near-black gradient,
  // star field, two faint nebula washes.
  public const int StarTextureWidth = 1024;
  public const int StarTextureHeight = 512;
  public const int StarCount = 1500;
  public static readonly Color SpaceTopColor = new(0.012f, 0.018f, 0.035f);
  public static readonly Color SpaceBottomColor = new(0.03f, 0.045f, 0.08f);
  public static readonly Color NebulaBlueColor = new(0.10f, 0.13f, 0.22f);
  public static readonly Color NebulaBrownColor = new(0.16f, 0.09f, 0.05f);
  public static readonly Color StarWarmColor = new(1f, 0.85f, 0.65f);
  public static readonly Color StarCoolColor = new(0.85f, 0.92f, 1f);

  // Starfield recipe: the two nebula washes (scale,
  // threshold, gain) and the star brightness rules.
  private const float NebulaBlueScale = 0.006f;
  private const float NebulaBlueThreshold = 0.58f;
  private const float NebulaBlueGain = 1.2f;
  private const float NebulaBrownScale = 0.004f;
  private const float NebulaBrownOffset = 31f;
  private const float NebulaBrownThreshold = 0.62f;
  private const float NebulaBrownGain = 0.9f;
  private const int NebulaOctaves = 3;
  private const float StarBrightnessMin = 0.35f;
  private const float StarBrightnessMax = 1f;
  private const float StarWarmChance = 0.12f;
  private const float StarBrightThreshold = 0.9f;
  private const float StarNeighborDim = 0.5f;

  public static ImageTexture StarTexture(int w = StarTextureWidth, int h = StarTextureHeight, ulong seed = 4242)
  {
    var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
    var rng = new RandomNumberGenerator { Seed = seed };
    for (int j = 0; j < h; j++)
    {
      for (int i = 0; i < w; i++)
      {
        float t = j / (float)h;
        var col = SpaceTopColor.Lerp(SpaceBottomColor, 1f - t);
        float neb = TerrainMath.FbmSin(i * NebulaBlueScale, j * NebulaBlueScale, NebulaOctaves);
        if (neb > NebulaBlueThreshold)
        {
          col = col.Lerp(NebulaBlueColor, (neb - NebulaBlueThreshold) * NebulaBlueGain);
        }

        float neb2 = TerrainMath.FbmSin(i * NebulaBrownScale + NebulaBrownOffset, j * NebulaBrownScale, NebulaOctaves);
        if (neb2 > NebulaBrownThreshold)
        {
          col = col.Lerp(NebulaBrownColor, (neb2 - NebulaBrownThreshold) * NebulaBrownGain);
        }

        img.SetPixel(i, j, col);
      }
    }

    for (int s = 0; s < StarCount; s++)
    {
      int x = rng.RandiRange(0, w - 1), y = rng.RandiRange(0, h - 1);
      float b = rng.RandfRange(StarBrightnessMin, StarBrightnessMax);
      var tint = rng.Randf() < StarWarmChance ? StarWarmColor : StarCoolColor;
      img.SetPixel(x, y, tint * b);
      if (b > StarBrightThreshold && x + 1 < w)
      {
        img.SetPixel(x + 1, y, tint * b * StarNeighborDim);
      }
    }
    return ImageTexture.CreateFromImage(img);
  }

  private static Texture2D LoadingTex;

  // The ONE loading background colour (owner, 2026-11-11
  // round 5: 'make sure screen and loader background are
  // the same color'): sampled from the art's own edge
  // pixels, used OPAQUELY by every loading cover, so the
  // art's ground and the screen's ground are the same
  // colour by construction - no seam, at any window size.
  public static readonly Color LoadingBg = new(4f / 255f, 5f / 255f, 9f / 255f, 1f);

  // The loading screen (owner, round 5): his targeting-
  // reticle rider art, plain - no white corner brackets,
  // no blinking - over a LoadingBg rect. Under the art, an
  // animated ripple bar instead of a 'Loading...' line
  // (owner, 2026-11-13). Every loading cover in the game
  // builds this.
  // Loading-art placement: the reticle art's anchor box
  // and the ripple bar's anchor line and half-extents.
  private const float LoadingArtAnchorLeft = 0.06f, LoadingArtAnchorTop = 0.04f;
  private const float LoadingArtAnchorRight = 0.94f, LoadingArtAnchorBottom = 0.87f;
  private const float LoadingBarAnchorY = 0.90f;
  private const float LoadingBarHalfWidth = 230f, LoadingBarHalfHeight = 11f;

  public static Control MakeLoadingArt()
  {
    LoadingTex ??= GD.Load<Texture2D>(Paths.LoadingTarget);
    var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
    root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    var arc = new AspectRatioContainer { Ratio = 1f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit };
    arc.AnchorLeft = LoadingArtAnchorLeft; arc.AnchorTop = LoadingArtAnchorTop;
    arc.AnchorRight = LoadingArtAnchorRight; arc.AnchorBottom = LoadingArtAnchorBottom;
    arc.OffsetLeft = 0f; arc.OffsetTop = 0f; arc.OffsetRight = 0f; arc.OffsetBottom = 0f;
    arc.MouseFilter = Control.MouseFilterEnum.Ignore;
    root.AddChild(arc);
    arc.AddChild(new TextureRect
    {
      Texture = LoadingTex,
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    });
    var bar = new RippleBar();
    bar.AnchorLeft = 0.5f; bar.AnchorRight = 0.5f;
    bar.AnchorTop = LoadingBarAnchorY; bar.AnchorBottom = LoadingBarAnchorY;
    bar.OffsetLeft = -LoadingBarHalfWidth; bar.OffsetRight = LoadingBarHalfWidth;
    bar.OffsetTop = -LoadingBarHalfHeight; bar.OffsetBottom = LoadingBarHalfHeight;
    root.AddChild(bar);
    return root;
  }

}
