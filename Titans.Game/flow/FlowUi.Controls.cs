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
    var probe = NavHeading("", GameTheme.FlowUi.RiderSelectorFontSize, GameTheme.FlowUi.Gold, HorizontalAlignment.Center);
    var font = probe.GetThemeFont("font");
    float w = 0f;
    foreach (var s in RiderSpecs.AvailableRiders)
    {
      var t = $"{NameCase(s.Name)} - {s.Tonnage:F0}T - {NameCase(s.ClassLabel)} - Active";
      w = Mathf.Max(w, font.GetStringSize(t, HorizontalAlignment.Left, -1f, GameTheme.FlowUi.RiderSelectorFontSize).X);
    }
    return w + GameTheme.FlowUi.RiderSliderExtraWidth;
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

  public static void FitTextWidth(ScrollContainer scroll, Label label)
  {
    if (scroll == null || label == null)
    {
      return;
    }

    float w = scroll.Size.X - GameTheme.FlowUi.ScrollbarAllowance;
    if (w > GameTheme.FlowUi.MinFitTextWidth)
    {
      label.CustomMinimumSize = new Vector2(w, label.CustomMinimumSize.Y);
    }
  }

  public static string ThreatPips(int threat)
  {
    var sb = new StringBuilder();
    for (int i = 0; i < GameTheme.FlowUi.ThreatPipCount; i++)
    {
      sb.Append(i < threat ? "●" : "○");
    }

    return sb.ToString();
  }

  // ---------- procedural textures ----------

  // The backdrop's noise is the shared sin-hash value noise

  // A shaded planet disc: fbm continents over a deep base, polar
  // caps, and a baked terminator (light from the upper left), so
  // the flat texture reads as a globe on the orbital screen.

  // Planet recipe (owner, 2026-11-27): the continent/detail
  // noise scales and seed decorrelators, the land/polar/cloud
  // blend thresholds and gains, and the sphere shading.
  private static readonly Vector2 PlanetLightVector = new(-0.55f, -0.62f); // normalized at use

  public static ImageTexture PlanetTexture(PlanetDef p, int size = 0, float seed = 0f)
  {
    size = size > 0 ? size : GameTheme.FlowUi.PlanetTextureSize;
    var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
    var light = PlanetLightVector.Normalized();
    for (int j = 0; j < size; j++)
    {
      for (int i = 0; i < size; i++)
      {
        float u = (i / (float)(size - 1)) * 2f - 1f;
        float v = (j / (float)(size - 1)) * 2f - 1f;
        float r2 = u * u + v * v;
        if (r2 > 1f) { img.SetPixel(i, j, GameTheme.FlowUi.Transparent); continue; }
        float nz = Mathf.Sqrt(1f - r2);
        float n = TerrainMath.FbmSin(u * GameTheme.FlowUi.PlanetContinentScale + seed * GameTheme.FlowUi.PlanetContinentSeedX,
          v * GameTheme.FlowUi.PlanetContinentScale - seed * GameTheme.FlowUi.PlanetContinentSeedZ,
          GameTheme.FlowUi.PlanetContinentOctaves);
        float detail = TerrainMath.FbmSin(u * GameTheme.FlowUi.PlanetDetailScale - seed * GameTheme.FlowUi.PlanetDetailSeedX,
          v * GameTheme.FlowUi.PlanetDetailScale + seed * GameTheme.FlowUi.PlanetDetailSeedZ,
          GameTheme.FlowUi.PlanetDetailOctaves);
        Color col = n > GameTheme.FlowUi.PlanetLandThreshold
            ? p.LandColor.Lerp(p.PolarColor, Mathf.Clamp((detail - GameTheme.FlowUi.PlanetPolarBlendBase) * GameTheme.FlowUi.PlanetPolarBlendGain, 0f,
              GameTheme.FlowUi.PlanetPolarBlendMax))
            : p.BaseColor.Lerp(p.LandColor, Mathf.Clamp((n - GameTheme.FlowUi.PlanetBaseBlendBase) * GameTheme.FlowUi.PlanetBaseBlendGain, 0f,
              GameTheme.FlowUi.PlanetBaseBlendMax));
        // Polar caps.
        float cap = Mathf.SmoothStep(GameTheme.FlowUi.PlanetCapStart, GameTheme.FlowUi.PlanetCapFull, Mathf.Abs(v)
          + (detail - 0.5f) * GameTheme.FlowUi.PlanetCapDetailWobble);
        col = col.Lerp(p.PolarColor, cap * GameTheme.FlowUi.PlanetCapStrength);
        // Wispy cloud bands.
        float cloud = TerrainMath.FbmSin(u * GameTheme.FlowUi.PlanetCloudScaleU + GameTheme.FlowUi.PlanetCloudOffset + seed,
          v * GameTheme.FlowUi.PlanetCloudScaleV, GameTheme.FlowUi.PlanetCloudOctaves);
        col = col.Lerp(GameTheme.FlowUi.CloudColor, Mathf.Clamp((cloud - GameTheme.FlowUi.PlanetCloudThreshold) * GameTheme.FlowUi.PlanetCloudGain, 0f,
          GameTheme.FlowUi.PlanetCloudMax));
        // Sphere shading: diffuse from the light dir + limb darkening.
        float diff = Mathf.Clamp(new Vector2(u, v).Dot(light) * GameTheme.FlowUi.PlanetDiffuseFlat + nz * GameTheme.FlowUi.PlanetDiffuseHeight,
          GameTheme.FlowUi.PlanetDiffuseMin, GameTheme.FlowUi.PlanetDiffuseMax);
        float limb = GameTheme.FlowUi.PlanetLimbBase + GameTheme.FlowUi.PlanetLimbGain * nz;
        col = new Color(col.R * diff * limb, col.G * diff * limb, col.B * diff * limb, 1f);
        img.SetPixel(i, j, col);
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  // Stylized top-down of the tournament arena for the map card:
  // dry-grass mottling, the flat mesa disc at the center, and the
  // three spawn pads on their triangle.

  // Arena-card palettes per biome (0 desert, 1 forest,
  // 2 city - the same indices the card caller passes).
  // Arena-card recipe: mottle noise, the city street grid,
  // the rim hills, the mesa, the pads and the vignette.

  public static ImageTexture ArenaTexture(int size = 0, int biome = 1)
  {
    size = size > 0 ? size : GameTheme.FlowUi.ArenaTextureSize;
    var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
    var grass = GameTheme.FlowUi.ForestGrass;
    if (biome == 0) { grass = GameTheme.FlowUi.DesertGrass; }
    else if (biome == 2) { grass = GameTheme.FlowUi.CityGrass; }
    var dry = GameTheme.FlowUi.ForestDry;
    if (biome == 0) { dry = GameTheme.FlowUi.DesertDry; }
    else if (biome == 2) { dry = GameTheme.FlowUi.CityDry; }
    var rock = biome == 2 ? GameTheme.FlowUi.CityRock : GameTheme.FlowUi.ArenaRock;
    var mesaTop = GameTheme.FlowUi.ForestMesaTop;
    if (biome == 0) { mesaTop = GameTheme.FlowUi.DesertMesaTop; }
    else if (biome == 2) { mesaTop = GameTheme.FlowUi.CityMesaTop; }
    float half = size / 2f;
    var pads = new[]
    {
            new Vector2(0f, 80f), new Vector2(-69.3f, -40f), new Vector2(69.3f, -40f)
        };
    for (int j = 0; j < size; j++)
    {
      for (int i = 0; i < size; i++)
      {
        float wx = (i - half) / half * GameTheme.FlowUi.ArenaWorldHalfExtent;
        float wz = (j - half) / half * GameTheme.FlowUi.ArenaWorldHalfExtent;
        float r = Mathf.Sqrt(wx * wx + wz * wz);
        float n = TerrainMath.FbmSin(wx * GameTheme.FlowUi.ArenaNoiseScale + GameTheme.FlowUi.ArenaNoiseOffset, wz * GameTheme.FlowUi.ArenaNoiseScale,
          GameTheme.FlowUi.ArenaNoiseOctaves);
        Color col = grass.Lerp(dry, Mathf.Clamp((n - GameTheme.FlowUi.ArenaDryBlendBase) * GameTheme.FlowUi.ArenaDryBlendGain, 0f, 1f));
        if (biome == 2)
        {
          // City: a street grid over the blocks.
          float gx = Mathf.Abs(((wx + GameTheme.FlowUi.StreetGridHalf) % GameTheme.FlowUi.StreetGridPeriod
            + GameTheme.FlowUi.StreetGridPeriod) % GameTheme.FlowUi.StreetGridPeriod - GameTheme.FlowUi.StreetGridHalf);
          float gz = Mathf.Abs(((wz + GameTheme.FlowUi.StreetGridHalf) % GameTheme.FlowUi.StreetGridPeriod
            + GameTheme.FlowUi.StreetGridPeriod) % GameTheme.FlowUi.StreetGridPeriod - GameTheme.FlowUi.StreetGridHalf);
          if (Mathf.Min(gx, gz) > GameTheme.FlowUi.StreetBlockMin)
          {
            col = col.Darkened(GameTheme.FlowUi.StreetDarken);
          }
        }
        if (r > GameTheme.FlowUi.RimStartRadius)
        {
          col = col.Lerp(rock, Mathf.SmoothStep(GameTheme.FlowUi.RimStartRadius, GameTheme.FlowUi.RimFullRadius, r
            + (n - 0.5f) * GameTheme.FlowUi.RimNoiseWobble)); // rim hills
        }

        if (r < GameTheme.FlowUi.MesaWallOuter)
        {
          col = col.Lerp(rock, Mathf.SmoothStep(GameTheme.FlowUi.MesaWallOuter, GameTheme.FlowUi.MesaTopRadius, r));                 // mesa wall
        }

        if (r < GameTheme.FlowUi.MesaTopRadius)
        {
          col = mesaTop;                                                          // mesa top
        }

        foreach (var p in pads)
        {
          float d = new Vector2(wx - p.X, wz - p.Y).Length();
          if (d < GameTheme.FlowUi.PadSurfaceRadius)
          {
            col = GameTheme.FlowUi.PadSurfaceColor;
          }
          else if (d < GameTheme.FlowUi.PadRingRadius)
          {
            col = GameTheme.FlowUi.PadRingColor;
          }
        }
        float vig = 1f - GameTheme.FlowUi.VignetteStrength * Mathf.SmoothStep(GameTheme.FlowUi.VignetteStart, GameTheme.FlowUi.VignetteFull, r);
        img.SetPixel(i, j, new Color(col.R * vig, col.G * vig, col.B * vig, 1f));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  // Deep-space panorama for the flow backdrop: near-black gradient,
  // star field, two faint nebula washes.

  // Starfield recipe: the two nebula washes (scale,
  // threshold, gain) and the star brightness rules.

  public static ImageTexture StarTexture(int w = 0, int h = 0, ulong seed = 4242)
  {
    w = w > 0 ? w : GameTheme.FlowUi.StarTextureWidth;
    h = h > 0 ? h : GameTheme.FlowUi.StarTextureHeight;
    var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
    var rng = new RandomNumberGenerator { Seed = seed };
    for (int j = 0; j < h; j++)
    {
      for (int i = 0; i < w; i++)
      {
        float t = j / (float)h;
        var col = GameTheme.FlowUi.SpaceTopColor.Lerp(GameTheme.FlowUi.SpaceBottomColor, 1f - t);
        float neb = TerrainMath.FbmSin(i * GameTheme.FlowUi.NebulaBlueScale, j * GameTheme.FlowUi.NebulaBlueScale, GameTheme.FlowUi.NebulaOctaves);
        if (neb > GameTheme.FlowUi.NebulaBlueThreshold)
        {
          col = col.Lerp(GameTheme.FlowUi.NebulaBlueColor, (neb - GameTheme.FlowUi.NebulaBlueThreshold) * GameTheme.FlowUi.NebulaBlueGain);
        }

        float neb2 = TerrainMath.FbmSin(i * GameTheme.FlowUi.NebulaBrownScale + GameTheme.FlowUi.NebulaBrownOffset, j * GameTheme.FlowUi.NebulaBrownScale,
          GameTheme.FlowUi.NebulaOctaves);
        if (neb2 > GameTheme.FlowUi.NebulaBrownThreshold)
        {
          col = col.Lerp(GameTheme.FlowUi.NebulaBrownColor, (neb2 - GameTheme.FlowUi.NebulaBrownThreshold) * GameTheme.FlowUi.NebulaBrownGain);
        }

        img.SetPixel(i, j, col);
      }
    }

    for (int s = 0; s < GameTheme.FlowUi.StarCount; s++)
    {
      int x = rng.RandiRange(0, w - 1), y = rng.RandiRange(0, h - 1);
      float b = rng.RandfRange(GameTheme.FlowUi.StarBrightnessMin, GameTheme.FlowUi.StarBrightnessMax);
      var tint = rng.Randf() < GameTheme.FlowUi.StarWarmChance ? GameTheme.FlowUi.StarWarmColor : GameTheme.FlowUi.StarCoolColor;
      img.SetPixel(x, y, tint * b);
      if (b > GameTheme.FlowUi.StarBrightThreshold && x + 1 < w)
      {
        img.SetPixel(x + 1, y, tint * b * GameTheme.FlowUi.StarNeighborDim);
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

  // The loading screen (owner, round 5): his targeting-
  // reticle rider art, plain - no white corner brackets,
  // no blinking - over a GameTheme.FlowUi.LoadingBg rect. Under the art, an
  // animated ripple bar instead of a 'Loading...' line
  // (owner, 2026-11-13). Every loading cover in the game
  // builds this.
  // Loading-art placement: the reticle art's anchor box
  // and the ripple bar's anchor line and half-extents.

  public static Control MakeLoadingArt()
  {
    LoadingTex ??= GD.Load<Texture2D>(Paths.LoadingTarget);
    var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
    root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    var arc = new AspectRatioContainer { Ratio = 1f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit };
    arc.AnchorLeft = GameTheme.FlowUi.LoadingArtAnchorLeft; arc.AnchorTop = GameTheme.FlowUi.LoadingArtAnchorTop;
    arc.AnchorRight = GameTheme.FlowUi.LoadingArtAnchorRight; arc.AnchorBottom = GameTheme.FlowUi.LoadingArtAnchorBottom;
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
    bar.AnchorTop = GameTheme.FlowUi.LoadingBarAnchorY; bar.AnchorBottom = GameTheme.FlowUi.LoadingBarAnchorY;
    bar.OffsetLeft = -GameTheme.FlowUi.LoadingBarHalfWidth; bar.OffsetRight = GameTheme.FlowUi.LoadingBarHalfWidth;
    bar.OffsetTop = -GameTheme.FlowUi.LoadingBarHalfHeight; bar.OffsetBottom = GameTheme.FlowUi.LoadingBarHalfHeight;
    root.AddChild(bar);
    return root;
  }

}
