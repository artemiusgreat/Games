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

  private static ImageTexture BuildSplat()
  {
    const int N = 1024;
    var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
    for (int j = 0; j < N; j++)
    {
      for (int i = 0; i < N; i++)
      {
        float x = (i / (float)(N - 1) - 0.5f) * Main.TerrainSize;
        float z = (j / (float)(N - 1) - 0.5f) * Main.TerrainSize;
        float h = Main.HeightAt(x, z);
        float e = 0.35f;
        float slope = Mathf.Max(
            Mathf.Abs(Main.HeightAt(x + e, z) - h),
            Mathf.Abs(Main.HeightAt(x, z + e) - h)) / e; // rise per unit
                                                         // Blurry-cloud variation (owner, 2026-11-12):
                                                         // the ground must carry NO obvious shapes - no
                                                         // blotches, no stripes, no rims. Every weight
                                                         // below therefore crosses a WIDE smoothstep at
                                                         // reduced strength, so the recipe drifts like
                                                         // cloud shadows instead of swapping at an edge.
                                                         // (The old patch field's fine 0.23 octave and
                                                         // the narrow dirt/street/road bands drew the
                                                         // shapes in his screenshot.)
        float patch = TerrainMath.SinValueNoise(x * 0.032f, z * 0.032f) * 0.85f
                    + TerrainMath.SinValueNoise(x * 0.09f, z * 0.09f) * 0.15f;
        // Rock is a SLOPE material only (owner,
        // 2026-11-11 round 7: 'ground should not
        // look the same as mountains - the grass/
        // stone mix should end where the mountain
        // goes into the ground'). The old height
        // term (+0.7 above h=13) dragged stone onto
        // every elevated flat - the pass floors wore
        // the mountain's face. Steep faces keep it.
        float rock = Mathf.SmoothStep(0.30f, 0.62f, slope);
        float dirt = Mathf.SmoothStep(0.30f, 0.85f, patch) * 0.6f * (1f - rock);
        float grass = Mathf.Max(0f, 1f - rock - dirt);
        // No full-strength core on the road either
        // (splat audit, 2026-11-12: the +-1.4u plateau
        // still drew a bright stripe down its middle) -
        // a pure gradient from a 0.65 peak, gone by
        // 7.5u. The district streets drop to a faint
        // wash: at full strength their grid lattice IS
        // the checkerboard the owner keeps reporting.
        float road = (1f - Mathf.SmoothStep(0f, 7.5f, Maps.Active.RoadDistance(x, z))) * 0.65f;
        float street = (1f - Mathf.SmoothStep(2f, 16f, Maps.Active.StreetDistance(x, z))) * 0.3f;
        // Plaza carve (splat audit round 2): the open
        // ground around a pad - the patrol plaza where
        // fights happen - carries no street wash at
        // all; the lattice there was the last crisp
        // pattern left in the weights. Streets fade
        // back in between 58u and 92u from a pad.
        float padD = float.MaxValue;
        foreach (var pad in Main.SpawnPads)
        {
          float pdx = x - pad.X, pdz = z - pad.Y;
          padD = Mathf.Min(padD, Mathf.Sqrt(pdx * pdx + pdz * pdz));
        }
        street *= Mathf.SmoothStep(58f, 92f, padD);
        road = Mathf.Max(road, street);
        // Biome weights (owner's map types): the desert
        // runs sand (dirt channel, tinted) with only a
        // scrub of grass; the city paves its blocks -
        // asphalt spreads by coarse blocks over flat
        // ground, grass all but vanishes.
        if (WorldConfig.Biome == WorldConfig.BiomeKind.Desert)
        {
          dirt = Mathf.SmoothStep(0.15f, 0.80f, patch) * (1f - rock);
          grass = Mathf.Max(0f, 1f - rock - dirt) * 0.35f;
        }
        else if (WorldConfig.Biome == WorldConfig.BiomeKind.City)
        {
          float blocks = TerrainMath.SinValueNoise(x * 0.021f + 9f, z * 0.021f + 3f);
          float paved = Mathf.SmoothStep(0.05f, 0.95f, blocks) * (1f - Mathf.SmoothStep(0.5f, 0.8f, slope));
          road = Mathf.Max(road, paved * 0.45f);
          grass *= 0.12f;
          dirt *= 0.5f;
        }
        // City district ground stays UNIFORM (owner,
        // 2026-11-11 round 5: the checkerboard comes
        // out everywhere): the old plot/lane split -
        // dirt plots against asphalt lanes on the 32u
        // grid - read as a crisp checkerboard wherever
        // no buildings covered it, worst across the
        // emptied home valley. No district term: the
        // ground flows on the smooth patch field like
        // everywhere else; the buildings themselves
        // define the lanes.
        img.SetPixel(i, j, new Color(
            Mathf.Clamp(rock, 0f, 1f), grass,
            Mathf.Clamp(dirt, 0f, 1f), road));
      }
    }
    // Mipmaps (owner, 2026-11-13): without them the splat and
    // the detail textures minify by picking single texels, so
    // distant slopes render as per-pixel dither. The four
    // scanned sets' .import files generate mipmaps too now.
    img.GenerateMipmaps();
    return ImageTexture.CreateFromImage(img);
  }

  // Harness hook (phase 18): the baked splat weights as
  // an image, so ground-material complaints can be
  // diagnosed channel by channel instead of by eye.
  internal static Image SplatImage() => BuildSplat().GetImage();


}
