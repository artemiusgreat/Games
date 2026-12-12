using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Photoreal probe environment (owner ask, 2026-10-29): the duel's
// world rebuilt from CC0 photogrammetry - Poly Haven texture sets
// splat-blended over the SAME heightfield, scanned tree/rock models
// at the SAME prop positions, an instanced grass field, and a
// mountain backdrop. Everything here is visual only: HeightAt,
// colliders, hit cylinders and destructible registration in
// Titans are untouched, so the duel plays identically. Assets
// live in res://photo/ (see fetch_photo_assets.py and
// decimate_models.py there; Poly Haven content is CC0).
public static partial class PhotoEnv
{

  public static void AddBackdrop(Node3D parent)
  {
    bool mission = WorldConfig.IsMission;
    float bs = Main.TerrainSize / GameTheme.PhotoEnv.BackdropArenaReference; // backdrop scale vs the arena
                                                                             // Apron closing the horizon under the rim. It wears
                                                                             // the terrain's own material (owner, 2026-12-06: 'can
                                                                             // the area outside the terrain have the same color /
                                                                             // texture as the terrain?'): the old tinted grass
                                                                             // sheet read as a flat grey sea against Babylon's
                                                                             // snow, its horizon line drawn across the vista. The
                                                                             // terrain shader samples everything by world
                                                                             // position, so the apron continues the ground's own
                                                                             // character past the rim - the splat recipe
                                                                             // dissolves to plain ground past the rim (the
                                                                             // clamped edge rows streaked as tracks, owner
                                                                             // 2026-12-12), the detail tiles seamlessly by
                                                                             // world coordinates, and under snow the flat apron
                                                                             // is a snowfield, like the valley floor it extends.
    var apronMat = PhotoEnv.TerrainMaterial();
    var apron = new MeshInstance3D
    {
      Mesh = new PlaneMesh { Size = new Vector2(GameTheme.PhotoEnv.BackdropPlaneSize * bs, GameTheme.PhotoEnv.BackdropPlaneSize * bs) },
      MaterialOverride = apronMat,
      Position = new Vector3(0f, -GameTheme.PhotoEnv.ApronDrop, 0f),
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    parent.AddChild(apron);

    var rng = new RandomNumberGenerator { Seed = 90210 };

    // Backdrop ring by biome: forest keeps its tree ring
    // (visual only; on the Mission front it rings the rim).
    // The arena ring starts past the movement bound (115u)
    // plus a margin (owner, 2026-11-15): at 98u the inner
    // ring trees and rocks stood INSIDE the reachable
    // ground as ghosts - riders walked straight through
    // them while the planted trees stomp and burn.
    // the desert gets bare rock outcrops; the city gets no
    // ring (owner: no procedural buildings outside the map -
    // every city building is a gameplay building inside it).
    if (WorldConfig.Biome == WorldConfig.BiomeKind.City)
    {
      Dbg.Print("PHOTO backdrop: apron only (city - no ring)");
      return;
    }
    if (WorldConfig.Biome == WorldConfig.BiomeKind.Desert)
    {
      // The desert rock ring is gone with the rest of
      // the rocks (owner, 2026-11-20: removed
      // completely) - the apron stands bare.
      Dbg.Print("PHOTO backdrop: apron only (desert - rock ring removed)");
      return;
    }
    for (int i = 0; i < GameTheme.PhotoEnv.BackdropTreeCount; i++)
    {
      float a = rng.RandfRange(0f, Mathf.Tau);
      float half = Main.TerrainSize / 2f;
      float dist = mission ? rng.RandfRange(half + GameTheme.PhotoEnv.RingMissionInnerMargin, half
        + GameTheme.PhotoEnv.RingMissionOuterMargin) : rng.RandfRange(GameTheme.PhotoEnv.RingArenaDistMin, GameTheme.PhotoEnv.RingArenaDistMax);
      var pos = new Vector3(Mathf.Cos(a) * dist, 0f, Mathf.Sin(a) * dist);
      float cl = mission ? half - GameTheme.PhotoEnv.RingClampInset : GameTheme.PhotoEnv.RingArenaClamp;
      pos.Y = Main.HeightAt(Mathf.Clamp(pos.X, -cl, cl), Mathf.Clamp(pos.Z, -cl, cl)) - GameTheme.PhotoEnv.RingTreeSink;
      var holder = new Node3D { Position = pos };
      AddTreeModel(holder, rng.RandiRange(0, 2), rng);
      holder.Scale = Vector3.One * rng.RandfRange(GameTheme.PhotoEnv.BackdropTreeScaleMin, GameTheme.PhotoEnv.BackdropTreeScaleMax);
      parent.AddChild(holder);
    }
    Dbg.Print($"PHOTO backdrop: apron + {GameTheme.PhotoEnv.BackdropTreeCount} ring trees");
  }

  // ---- Renderer / atmosphere tuning for the probe ----

  public static void Tune(Environment env, DirectionalLight3D sun)
  {
    env.SdfgiEnabled = true;
    // Optimization #2 (owner): fewer, cheaper cascades + probe
    // occlusion; convergence cost is spread thinner, which
    // flattens frame times. Quality at arena scale is unchanged
    // in practice - 4 cascades cover 170u comfortably.
    env.SdfgiCascades = WorldConfig.IsMission ? 6 : 4;
    env.SdfgiUseOcclusion = true;
    env.SdfgiMinCellSize = GameTheme.PhotoEnv.SdfgiCellSize;
    env.SsaoEnabled = true;
    env.VolumetricFogEnabled = true;
    // Fog by biome: warm haze in the desert, a duskier
    // teal-grey in the city (lit windows and signs carry),
    // the standing blue-grey in the forest.
    var (fogC, fogD, volD, sunE) = WorldConfig.Biome switch
    {
      WorldConfig.BiomeKind.Desert => (GameTheme.PhotoEnv.DesertFogColor, WorldConfig.IsMission ? 0.00050f : 0.0019f, WorldConfig.IsMission
        ? 0.0009f : 0.0026f, 1.55f),
      WorldConfig.BiomeKind.City => (GameTheme.PhotoEnv.CityFogColor, WorldConfig.IsMission ? 0.00055f : 0.0021f, WorldConfig.IsMission
        ? 0.0010f : 0.0028f, 1.15f),
      _ => (GameTheme.PhotoEnv.ForestFogColor, WorldConfig.IsMission ? 0.00042f : 0.0016f, WorldConfig.IsMission ? 0.00075f : 0.0022f, 1.45f)
    };
    env.VolumetricFogDensity = volD;
    env.FogDensity = fogD; // distance haze; the Mission front hazes out near ~1200u
    env.GlowEnabled = true;
    env.GlowIntensity = GameTheme.PhotoEnv.GlowIntensityValue;
    env.GlowStrength = GameTheme.PhotoEnv.GlowStrengthValue;
    // Look pass (owner: fog + bright light overilluminated the
    // scene). The wash came from stacked ambient terms - sky
    // ambient 0.42 + full-strength SDFGI bounce + bright fog -
    // so the fix is to let the SUN carry the image and deepen
    // everything else: lower exposure, weaker ambient and
    // bounce, darker fog, and a gentle filmic contrast/
    // saturation adjustment on top. The haze itself stays.
    env.TonemapExposure = GameTheme.PhotoEnv.TonemapExposureValue;
    env.AmbientLightEnergy = GameTheme.PhotoEnv.AmbientEnergyValue; // raised 0.30 -> 0.50 (owner, 2026-11-11: shadows must stay readable)
    env.SdfgiEnergy = GameTheme.PhotoEnv.SdfgiEnergyValue;
    env.FogLightColor = fogC;
    env.VolumetricFogAlbedo = fogC;
    env.AdjustmentEnabled = true;
    env.AdjustmentBrightness = 1.0f;
    env.AdjustmentContrast = GameTheme.PhotoEnv.AdjustmentContrastValue;
    env.AdjustmentSaturation = GameTheme.PhotoEnv.AdjustmentSaturationValue;
    sun.LightEnergy = sunE;
    sun.ShadowOpacity = GameTheme.PhotoEnv.SunShadowOpacity; // real shade depth (owner round 6: rider's shadow was too bright)
    sun.DirectionalShadowMaxDistance = WorldConfig.IsMission ? GameTheme.PhotoEnv.MissionShadowDistance : GameTheme.PhotoEnv.ArenaShadowDistance;
    Dbg.Print("PHOTO env tuned: SDFGI(4 cascades) + SSAO + volumetric fog + glow; darker contrast look");
  }

}
