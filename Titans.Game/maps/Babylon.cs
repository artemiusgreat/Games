using Godot;
using System;
using Titans.Definitions;

namespace Titans;

// Babylon (New York, Suffolk): the authored FBX map
// (owner, 2026-12-05). His Maps-Hills export
// (assets/babylon_hills.fbx) IS the mission's ground now:
// snowy hills carrying four built camps - the Citadel on
// the north-west summit, OutpostA in the south-west,
// OutpostB and OutpostC in the east - and a Spawn marker
// in the south-centre where the player's team appears.
// The defenders muster ONLY at the four camps (his word);
// there are no other defended places.
//
// Scale (his word, 2026-12-05): every object in the FBX
// was rescaled by ONE uniform factor of 6, applied in
// Blender with the world transforms baked into the
// exported scene. An earlier pass matched the camps'
// average height to the riders' (x1.4736) and the land
// stayed diorama-small around them; his correction was
// that the map grows so the riders read small on it -
// at x6 the camps stand fortress-sized (the Citadel
// ~63u tall against a ~13u rider), the relief reaches
// ~292u, and the map spans ~1200u inside this map's
// own 1280u world (BabylonMap below).
//
// This file is the map's DEFINITION - the camp table,
// the spawn and the height recipe. The height grid was
// baked from the rescaled FBX terrain mesh into
// assets/hills/babylon_hills_height.bin (512x512 floats
// over this map's 1280u world),
// so the ground the riders walk on is the ground the
// FBX shows. The builders (Main's heightfield, the
// Titans.Babylon dressing, the guard spawner) all read
// THIS table, so the ground, the dressing and the
// defenders can never disagree about where a camp is.
// (This map replaces the 2026-11-20 Ascent valley and
// its 2026-11-22 OBJ heightfield wholesale.)
public static class Babylon
{
  public readonly struct Site
  {
    public Vector2 C { get; }
    public float R { get; }
    public int Guards { get; }
    public float BlockR { get; } // the building's solid footprint radius (rider push-out)
    public float BldH { get; }   // the building's height over its pad (push-out's roof line)
    public Site(float x, float z, float r, int guards, float blockR, float bldH)
    {
      this.C = new Vector2(x, z);
      this.R = r;
      this.Guards = guards;
      this.BlockR = blockR;
      this.BldH = bldH;
    }
  }

  // The enemy camps (his word, 2026-12-05), centres
  // measured off the rescaled FBX scene in the engine
  // (geometry bounds, not the objects' bound boxes).
  // Guard counts keep the old campaign's total of 29:
  // the Citadel fields 8 (the old summit's count),
  // each outpost 7. R is the camp's ground radius: the
  // building's footprint plus room to stand - the ground
  // flattens toward the camp's centre height inside R,
  // and the guard ring musters ON R, clear of the
  // building. BlockR/BldH are the building's own solid
  // footprint and height (half the measured geometry
  // span, its measured height): riders collide with
  // the BlockR circle up to the pad + BldH roof line.
  public static readonly Site[] Camps =
  {
        new(-441.4f, -440.6f, 200f, 8, 127f, 63f),
        new(-500.0f, 423.1f, 100f, 7, 55f, 50f),
        new(559.0f, 71.7f, 98f, 7, 53f, 38f),
        new(520.8f, 340.4f, 80f, 7, 38f, 63f),
    };

  // The player's team appears here (his word, 2026-12-05:
  // the FBX's Spawn marker, rescaled with the map).
  public static readonly Vector2 Spawn = new(32.7f, 292.7f);

  // World pads for a Babylon mission: the player's spawn,
  // then the two enemy seats on the Citadel's plateau
  // edge (the old summit seats' role: the mission's named
  // opponents start at the main enemy base, with its
  // guards - never beside the player). The seat offset
  // (98, 171) stands 197 from the camp centre: inside
  // the flattened ground (R 200), just inside the guard
  // ring, clear of the building (BlockR 127).
  public static readonly Vector2[] Pads =
  {
        Spawn,
        Camps[0].C + new Vector2(-98f, 171f),
        Camps[0].C + new Vector2(98f, 171f),
    };

  // The height grid: 512x512 floats stretched over the
  // map's 1280u world (2.5u a cell). Since the 2026-12-05
  // detalization the terrain mesh is a smoothed resample
  // ON this grid's own nodes (see the prep scripts), so
  // the grid and the visible ground are one surface to
  // within a fraction of a unit. Height samples it in
  // place of any analytic recipe; the camp and spawn
  // flattening below applies on top, so the camps stand
  // level.
  private const int GridSize = 512; // the baked grid is 512x512 floats
  private const float GridMaxCoord = 510.999f; // last bilinear sample coordinate (grid size - 1.001)
  private const float WorldSpan = 1280f; // the grid stretches over this map's own world (BabylonMap.WorldSize)
  private static float[] Grid;
  private static bool GridTried;

  private static float GridSample(float x, float z)
  {
    if (!GridTried)
    {
      GridTried = true;
      using var f = FileAccess.Open(Paths.BabylonHillsHeight, FileAccess.ModeFlags.Read);
      if (f != null)
      {
        var bytes = f.GetBuffer(GridSize * GridSize * 4);
        if (bytes.Length == GridSize * GridSize * 4)
        {
          Grid = new float[GridSize * GridSize];
          Buffer.BlockCopy(bytes, 0, Grid, 0, bytes.Length);
        }
      }
    }
    if (Grid == null)
    {
      return 0f;
    }
    // World -> grid: shift by half the world, scale to the
    // grid, then half a texel back so samples land on
    // texel centres.
    float fx = Mathf.Clamp((x + WorldSpan * 0.5f) / WorldSpan * GridSize - 0.5f, 0f, GridMaxCoord);
    float fz = Mathf.Clamp((z + WorldSpan * 0.5f) / WorldSpan * GridSize - 0.5f, 0f, GridMaxCoord);
    int ix = (int)fx, iz = (int)fz;
    float tx = fx - ix, tz = fz - iz;
    float top = Grid[iz * GridSize + ix] * (1f - tx) + Grid[iz * GridSize + ix + 1] * tx;
    float bot = Grid[(iz + 1) * GridSize + ix] * (1f - tx) + Grid[(iz + 1) * GridSize + ix + 1] * tx;
    return top * (1f - tz) + bot * tz;
  }

  private static readonly float[] CampH = BuildCampH();

  private static float[] BuildCampH()
  {
    var hs = new float[Camps.Length + 1];
    for (int i = 0; i < Camps.Length; i++)
    {
      hs[i] = GridSample(Camps[i].C.X, Camps[i].C.Y);
    }

    hs[Camps.Length] = GridSample(Spawn.X, Spawn.Y);
    return hs;
  }

  // The heightfield entry (BabylonMap.RawHeight routes
  // here): the baked grid with every camp and the spawn
  // flattened toward its centre height - camps and the
  // muster field stand on level ground.
  private const float SpawnFlatRadius = 120f; // the muster field flattens over this radius, fully level inside half of it
  public static float Height(float x, float z)
  {
    float h = GridSample(x, z);
    var p = new Vector2(x, z);
    for (int i = 0; i < Camps.Length; i++)
    {
      float d = p.DistanceTo(Camps[i].C);
      if (d < Camps[i].R)
      {
        h = Mathf.Lerp(h, CampH[i], TerrainMath.Smooth(Camps[i].R, Camps[i].R * 0.5f, d));
      }
    }
    float ds = p.DistanceTo(Spawn);
    if (ds < SpawnFlatRadius)
    {
      h = Mathf.Lerp(h, CampH[Camps.Length], TerrainMath.Smooth(SpawnFlatRadius, SpawnFlatRadius * 0.5f, ds));
    }

    return h;
  }

  // Rider push-out against the camp buildings (owner,
  // 2026-12-05: riders walked straight through them -
  // the heightfield knows nothing of walls). Each camp's
  // building is a solid disc of BlockR around its centre
  // up to its roof line (pad height + BldH); a rider
  // whose root is below the roof and inside the disc is
  // set down on the disc's edge. Above the roof a rider
  // is free (thruster flight over the camps is legal).
  public static Vector3 PushOut(Vector3 pos, float radius)
  {
    for (int i = 0; i < Camps.Length; i++)
    {
      if (pos.Y > CampH[i] + Camps[i].BldH)
      {
        continue;
      }

      var d = new Vector2(pos.X - Camps[i].C.X, pos.Z - Camps[i].C.Y);
      float rr = Camps[i].BlockR + radius;
      float len = d.Length();
      if (len >= rr)
      {
        continue;
      }

      var edge = len > 0.001f ? Camps[i].C + d / len * rr : Camps[i].C + new Vector2(rr, 0f);
      pos = new Vector3(edge.X, pos.Y, edge.Y);
    }

    return pos;
  }
}

// Babylon as a map (owner, 2026-11-27): the definition
// above, presented through the MapDef contract - its own
// height recipe, its own pads, its own world span (the
// authored map is ~1200u across at the x6 rescale), the
// FBX dressing, the camp guard muster, and streamed
// statics. TerrainChunks 0: the FBX scene is the ground,
// no generated terrain is built.
public sealed class BabylonMap : MapDef
{
  private MeshRaycast Mesh;

  public override Vector2[] Pads => Babylon.Pads;
  public override float RawHeight(float x, float z) => Babylon.Height(x, z);
  public override int TerrainChunks => 0;
  public override bool StreamsStatics => true;
  public override int WorldSize => 1280;
  public override float WorldBound => 570f;
  public override void BuildDressing(Titans world) => world.BuildBabylonWorld();
  public override void MusterGuards(Titans world) => world.MusterBabylonGuards();
  public override Func<Vector3, Vector3, float, float> WorldRaycast => this.Mesh == null ? null : this.Mesh.Ray;
  public override void SetWorldMesh(MeshRaycast mesh) => this.Mesh = mesh;
  public override Vector3 PushOut(Vector3 pos, float radius) => Babylon.PushOut(pos, radius);
}
