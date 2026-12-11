using Godot;
using Titans.Definitions;

namespace Titans;

public partial class Main : Node3D
{
  // World size: a map that fixes its own span (Babylon)
  // wins; otherwise the front-end flow's (WorldConfig):
  // the 260u Tournament arena, or the 1900u Mission front.
  public static int TerrainSize => Maps.Active.WorldSize > 0 ? Maps.Active.WorldSize : WorldConfig.WorldSize;
  public static int TerrainSegs => WorldConfig.TerrainSegs;

  // The three spawn pads / Mission bases, 120 degrees apart.
  // Tournament: r=80 (pairwise ~139u - far beyond first-sight
  // range). Mission: the base triangle at r=620 (~1075u apart).
  // The active map's recipe flattens the ground at each.
  // Index 0 is the player's.
  public static Vector2[] SpawnPads => Maps.Active.Pads;

  // ---- Heightfield terrain (roadmap step 4) ----
  // The world is ONE heightfield grid, generated once from a seeded
  // value-noise stack. HeightAt is a bilinear sample of that grid, so
  // the terrain mesh, the gait/IK, the hit model, collisions and
  // debris settling all read the same ground by construction.
  // Layout: multi-octave rolling hills everywhere; a craggy ridge in
  // the NW; a shallow valley in the SE; mountain ring at the edges.
  // Amplitude is modulated by radius so the central arena (r < ~36)
  // keeps gentle duel-playable slopes while the rim rises properly.
  // The standard terrain's noise seed (owner: one seed for
  // the whole seeded-noise family - Main's relief and the
  // map definitions built on the same fields, e.g. the
  // Harbor Stacks canyon country).
  public const uint NoiseSeed = 20261027u;
  // The active world's heightfield (step 3, phase 5):
  // built lazily on first use - the flow sets
  // WorldConfig.Mode before the duel scene loads - and
  // keyed on the world generation like Maps.Active, so a
  // new match in the same process rebuilds it (a stale
  // field also carries the previous world's size and
  // segment count). The world build hands this same
  // object to the MapNode; this facade is how the gait,
  // the hit model and the debris sim reach it.
  private static Heightfield Heightfield;
  private static int HeightfieldGeneration = -1;

  internal static Heightfield ActiveHeightfield
  {
    get
    {
      if (Heightfield == null || HeightfieldGeneration != WorldConfig.WorldGeneration)
      {
        Heightfield = new Heightfield(Maps.Active, TerrainSize, TerrainSegs);
        HeightfieldGeneration = WorldConfig.WorldGeneration;
      }

      return Heightfield;
    }
  }

  // Terrain height: bilinear sample of the heightfield
  // grid (constant outside the world, clamped to the
  // rim). Called constantly by the gait, the hit model
  // and the debris sim - keep it allocation-free.
  public static float HeightAt(float x, float z) => ActiveHeightfield.Sample(x, z);

  // Verification hook: the stored analytic height at a grid node.
  public static float GridHeightAt(int i, int j) => ActiveHeightfield.NodeHeight(i, j);

  // The terrain palette (owner: look-and-feel values live in
  // named fields, not inline at the lerp sites).
  // Terrain material factory values (the scanned rock
  // detail set's response on the standard terrain).

  // Ground color without any texture image: grass tones varied by two
  // noise fields (patchiness + fine breakup), dirt on mid slopes, rock
  // on steep faces, pale summits up high.
  // The terrain colour recipe (owner, 2026-11-27: every
  // blend value named, and the recipe rounded to tidy steps
  // - the bands and gains below are the whole recipe; the
  // two noise fields' offsets are decorrelation shifts).

  public static Color TerrainColor(float x, float z, float h, Vector3 n)
  {
    float slope = 1f - n.Y; // 0 flat, grows with gradient
    float patch = TerrainMath.Fbm(x / GameTheme.Main.PatchFieldScale - 47f, z / GameTheme.Main.PatchFieldScale + 5f, GameTheme.Main.ColorFieldOctaves,
      NoiseSeed) * 0.5f + 0.5f;
    float grain = TerrainMath.Fbm(x / GameTheme.Main.GrainFieldScale + 31f, z / GameTheme.Main.GrainFieldScale - 11f, GameTheme.Main.ColorFieldOctaves,
      NoiseSeed) * 0.5f + 0.5f;
    // Biome palettes (owner's map types): Forest keeps the
    // original greens; Desert runs sand; City runs urban
    // concrete. The city tint varies SMOOTHLY (the patch
    // field): the old per-block quantised tint - Floor(x/26)
    // hashed per 26u block - read as a checkerboard over
    // every city floor, worst where no buildings cover it
    // (owner, 2026-11-11 round 5: 'checkerboard needs to
    // be removed everywhere').
    bool desert = WorldConfig.Biome == WorldConfig.BiomeKind.Desert;
    bool city = WorldConfig.Biome == WorldConfig.BiomeKind.City;
    var groundLow = GameTheme.Main.ForestGroundLow;
    var groundHigh = GameTheme.Main.ForestGroundHigh;
    if (desert) { groundLow = GameTheme.Main.DesertGroundLow; groundHigh = GameTheme.Main.DesertGroundHigh; }
    else if (city) { groundLow = GameTheme.Main.CityGroundLow; groundHigh = GameTheme.Main.CityGroundHigh; }
    var col = groundLow.Lerp(groundHigh, patch);
    if (!desert && !city)
    {
      col = col.Lerp(GameTheme.Main.DryPatchColor, Mathf.Clamp((patch - GameTheme.Main.DryPatchThreshold) * GameTheme.Main.DryPatchGain, 0f,
        GameTheme.Main.DryPatchMax)); // dry patches
    }

    float l = GameTheme.Main.GrainLightBase + GameTheme.Main.GrainLightAmp * grain;
    col = new Color(col.R * l, col.G * l, col.B * l);
    float dirtW = TerrainMath.Smooth(GameTheme.Main.DirtSlopeStart, GameTheme.Main.DirtSlopeEnd, slope + (grain - 0.5f) * GameTheme.Main.DirtGrainWobble);
    var dirtC = GameTheme.Main.ForestDirtColor;
    if (desert) { dirtC = GameTheme.Main.DesertDirtColor; }
    else if (city) { dirtC = GameTheme.Main.CityDirtColor; }
    col = col.Lerp(dirtC, dirtW * GameTheme.Main.DirtBlend);
    float rockW = TerrainMath.Smooth(GameTheme.Main.RockSlopeStart, GameTheme.Main.RockSlopeEnd, slope + (grain - 0.5f) * GameTheme.Main.RockGrainWobble);
    var rock = GameTheme.Main.RockBaseColor;
    float rl = GameTheme.Main.RockLightBase + GameTheme.Main.RockLightAmp * grain;
    col = col.Lerp(new Color(rock.R * rl, rock.G * rl, rock.B * rl), rockW);
    float peakW = TerrainMath.Smooth(GameTheme.Main.PeakHeightStart, GameTheme.Main.PeakHeightEnd, h + (grain - 0.5f) * GameTheme.Main.PeakGrainWobble);
    col = col.Lerp(desert ? GameTheme.Main.DesertPeakColor : GameTheme.Main.PeakColor, peakW * GameTheme.Main.PeakBlend);
    // Asphalt on the roads, blended over a soft shoulder.
    float roadD = Maps.Active.RoadDistance(x, z);
    if (roadD < GameTheme.Main.RoadPaintDistance)
    {
      float rw = 1f - TerrainMath.Smooth(GameTheme.Main.RoadShoulderStart, GameTheme.Main.RoadPaintDistance, roadD);
      float al = GameTheme.Main.AsphaltLightBase + GameTheme.Main.AsphaltLightAmp * grain;
      var asphaltBase = GameTheme.Main.ForestAsphaltColor;
      if (desert) { asphaltBase = GameTheme.Main.DesertAsphaltColor; }
      else if (city) { asphaltBase = GameTheme.Main.CityAsphaltColor; }
      var asphalt = new Color(asphaltBase.R * al, asphaltBase.G * al, asphaltBase.B * al);
      if (roadD > GameTheme.Main.RoadEdgeStart && roadD < GameTheme.Main.RoadEdgeEnd)
      {
        asphalt = asphalt.Lerp(desert ? GameTheme.Main.DesertRoadEdgeColor : GameTheme.Main.RoadEdgeColor, GameTheme.Main.RoadEdgeBlend); // worn edge line
      }

      col = col.Lerp(asphalt, rw * GameTheme.Main.AsphaltBlend);
    }
    // No district street darkening (owner, 2026-11-11
    // round 5: checkerboard removed everywhere): the grid
    // lanes used to darken against the plots, which read
    // as a checkerboard on open district ground. The
    // pad-to-pad roads above keep their asphalt.
    return col;
  }

  // Shared terrain mesh: an indexed grid whose vertices sit exactly on
  // heightfield nodes, so the rendered surface and HeightAt agree by
  // construction. One material, vertex-color albedo, no textures.
  public static Mesh CreateTerrainMesh()
      => CreateTerrainMeshRange(0, TerrainSegs, 0, TerrainSegs);

  // One window of the heightfield as its own mesh (same
  // grid data, world-space vertices, vertex colours) -
  // a chunked map (MapDef.TerrainChunks) builds the ground
  // in windows so far chunks can be unloaded from the
  // renderer (owner, 2026-11-20: dynamic loading on the
  // big map).
  public static Mesh CreateTerrainMeshRange(int i0, int i1, int j0, int j1)
  {
    var hf = ActiveHeightfield;
    float half = TerrainSize / 2f;
    float step = (float)TerrainSize / TerrainSegs;
    int w = i1 - i0 + 1, dpt = j1 - j0 + 1;
    var verts = new Vector3[w * dpt];
    var normals = new Vector3[w * dpt];
    var colors = new Color[w * dpt];
    for (int j = j0; j <= j1; j++)
    {
      for (int i = i0; i <= i1; i++)
      {
        float x = -half + i * step, z = -half + j * step;
        float h = hf.NodeHeight(i, j);
        int k = (j - j0) * w + (i - i0);
        verts[k] = new Vector3(x, h, z);
        normals[k] = hf.NodeNormal(i, j, step);
        colors[k] = TerrainColor(x, z, h, normals[k]);
      }
    }

    var idx = new int[(i1 - i0) * (j1 - j0) * 6];
    int t = 0;
    for (int j = 0; j < j1 - j0; j++)
    {
      for (int i = 0; i < i1 - i0; i++)
      {
        int a = j * w + i, b = a + 1, c = a + w, dd = c + 1;
        idx[t++] = a; idx[t++] = b; idx[t++] = c;
        idx[t++] = b; idx[t++] = dd; idx[t++] = c;
      }
    }

    var arrays = new Godot.Collections.Array();
    arrays.Resize((int)Mesh.ArrayType.Max);
    arrays[(int)Mesh.ArrayType.Vertex] = verts;
    arrays[(int)Mesh.ArrayType.Normal] = normals;
    arrays[(int)Mesh.ArrayType.Color] = colors;
    arrays[(int)Mesh.ArrayType.Index] = idx;
    var mesh = new ArrayMesh { ResourceName = "Terrain" };
    mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    EnsureDetailMaps();
    var tmat = new StandardMaterial3D
    {
      VertexColorUseAsAlbedo = true,
      Roughness = GameTheme.Main.TerrainRoughness,
      Uv1Triplanar = true,
      Uv1WorldTriplanar = true,
      Uv1Scale = new Vector3(GameTheme.Main.TerrainUvScale, GameTheme.Main.TerrainUvScale, GameTheme.Main.TerrainUvScale),
    };
    if (RockNor != null)
    {
      tmat.NormalTexture = RockNor;
      tmat.NormalScale = GameTheme.Main.TerrainNormalScale;
    }
    if (RockArm != null)
    {
      tmat.RoughnessTexture = RockArm;
      tmat.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
      tmat.Roughness = 1.0f;
    }
    mesh.SurfaceSetMaterial(0, tmat);
    return mesh;
  }

  // PBR detail for the ground (owner, 2026-11-20): the
  // first attempt generated a synthetic noise normal +
  // roughness pair - it read flat, then tiled in a visible
  // grid, then (domain-warped) showed swirl and diamond-
  // quilt artifacts of its own; dumped and inspected, the
  // texture itself was the defect. Replaced with the real
  // scanned rock set the photo scene already ships
  // (aerial_rocks_02: normal + ARM), sampled world-
  // triplanar so the detail is continuous across the
  // terrain chunks. Vertex colours stay the albedo;
  // the maps only carry the light response.
  private static Texture2D RockNor, RockArm;

  private static void EnsureDetailMaps()
  {
    if (RockNor != null)
    {
      return;
    }

    RockNor = ResourceLoader.Load<Texture2D>(
            Paths.TerrainNormal);
    RockArm = ResourceLoader.Load<Texture2D>(
        Paths.TerrainArm);
  }
}
