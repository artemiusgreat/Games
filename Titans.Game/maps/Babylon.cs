using Godot;
using System;
using System.Threading.Tasks;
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
public static partial class Babylon
{
  public readonly struct Site
  {
    public Vector2 C { get; }
    public float R { get; }
    public int Guards { get; }
    public float BlockR { get; } // the camp's single-disc solid footprint radius (rider push-out)
    public float BldH { get; }   // the camp's single-disc height over its pad (push-out's roof line)
    // The camp's house affiliation (owner, 2026-12-09;
    // phase 3b): the outpost's faction. House.None is a
    // rogue / independent outpost - it takes anyone.
    public House House { get; }
    // The mission objective (owner, 2026-12-09; phase 3b):
    // the camp the contract is fought to take. Its guards
    // are always hostile, whatever the standing - the
    // contract is to take it. Other camps' guards follow
    // reputation.
    public bool Objective { get; }
    // One building's own solid footprint (owner,
    // 2026-12-10: colliders sit on the buildings, not the
    // area - a camp whose buildings are listed here pushes
    // riders out of each building's box, so the gaps
    // between buildings stay walkable). A camp with no
    // list keeps the single BlockR disc above. C is the
    // box centre, Hx/Hz its half-extents, Roof its roof
    // line as an absolute height.
    public Building[] Buildings { get; }
    // Display name and description for the outpost map
    // and selector (owner, 2027-01-01). Names/descriptions
    // are picks until the owner renames them.
    public string Name { get; }
    public string Description { get; }
    public Site(float x, float z, float r, int guards, float blockR, float bldH, House house, bool objective, Building[] buildings,
      string name = "", string description = "")
    {
      this.C = new Vector2(x, z);
      this.R = r;
      this.Guards = guards;
      this.BlockR = blockR;
      this.BldH = bldH;
      this.House = house;
      this.Objective = objective;
      this.Buildings = buildings;
      this.Name = name;
      this.Description = description;
    }
  }

  // One building's solid footprint: an axis-aligned box
  // in the map's XZ plane, solid from the pad up to Roof
  // (absolute height). The boxes below are measured off
  // the FBX scene, never guessed: each camp mesh was
  // dumped from the imported scene (node AABBs) and its
  // rider-height band (pad to pad + 13, the riders' 12-14
  // height) rasterized at 1u, so a box covers what a
  // walking rider can actually hit. Box edges sit within
  // 1u of the measured footprint - under a rider's 2-2.5
  // radius, so no rider clips a visible wall - and the
  // roofs are the measured mesh tops, rounded up.
  public readonly struct Building
  {
    public Vector2 C { get; }
    public float Hx { get; }
    public float Hz { get; }
    public float Roof { get; }
    public Building(float x, float z, float hx, float hz, float roof)
    {
      this.C = new Vector2(x, z);
      this.Hx = hx;
      this.Hz = hz;
      this.Roof = roof;
    }
  }

  // The enemy camps (his word, 2026-12-05), centres
  // measured off the rescaled FBX scene in the engine
  // (geometry bounds, not the objects' bound boxes).
  // Guard counts are the owner's (2026-12-05 round 4):
  // the Citadel 5, OutpostA 2, OutpostB 1, OutpostC 3 -
  // 11 defenders in all. R is the camp's ground radius: the
  // building's footprint plus room to stand - the guard
  // ring musters ON R, clear of the building. (The camp
  // pads themselves are terraced level in the baked grid
  // under each building's footprint - see the prep
  // pipeline.) BlockR/BldH are the camp's single-disc
  // solid footprint and height (half the measured geometry
  // span, its measured height): the Citadel still rides
  // that disc (see below), the outposts list their
  // buildings instead and ignore it.
  //
  // The outposts' buildings (measured 2026-12-10 off the
  // imported FBX scene: node AABBs, then the rider-height
  // band rasterized at 1u - see the Building comment):
  // OutpostA is one big block with an east annex - the
  // 10u slot between them stays open, sealed at both ends
  // by the block's own south step and a north connector.
  // OutpostB is eight separate buildings - the towers
  // B1/B2 stand 19u apart, the blocks leave 6-11u lanes.
  // OutpostC is a U - two legs, a chamfered north end and
  // a south building around a 19x46u courtyard. The
  // Citadel keeps the disc: its band shows a walled
  // fortress (a continuous outer ring, no gate at rider
  // height, 49 separate pieces, wall radius 60-144u) whose
  // wall lines do not reduce to a few boxes from the
  // available data - the disc over-blocks its corners
  // rather than ever letting a rider through a visible
  // wall, so it stays until the author supplies the wall
  // centrelines.
  private static readonly Building[] OutpostABuildings =
  {
    // North part of the main block, east annex, south
    // step (the block widens east below z 412), and the
    // connector sealing the slot's north end.
    new(-510f, 443f, 45f, 31f, 178f),
    new(-503f, 392f, 53f, 21f, 178f),
    new(-451f, 439f, 6f, 27f, 165f),
    new(-461f, 462f, 4f, 6f, 164f),
  };

  private static readonly Building[] OutpostBBuildings =
  {
    // Main block, the two thin towers, the long block,
    // and the three south blocks plus the east block.
    new(560f, 41f, 12f, 17f, 48f),
    new(510f, 42f, 4f, 3f, 61f),
    new(537f, 42f, 4f, 3f, 57f),
    new(585f, 73f, 27f, 9f, 54f),
    new(567f, 106f, 11f, 16f, 43f),
    new(547f, 105f, 6f, 14f, 39f),
    new(597f, 106f, 15f, 14f, 41f),
    new(596f, 39f, 15f, 14f, 42f),
  };

  private static readonly Building[] OutpostCBuildings =
  {
    // West and east legs, the chamfered north end (two
    // boxes), and the south building. The courtyard
    // between them is open ground.
    new(504f, 345f, 10f, 25f, 88f),
    new(540f, 342f, 7f, 28f, 74f),
    new(511f, 315f, 13f, 7f, 63f),
    new(527f, 308f, 12f, 5f, 61f),
    new(525f, 373f, 20f, 5f, 60f),
  };

  public static readonly Site[] Camps =
  {
        // The Citadel (Shadows) is the mission objective;
        // OutpostA is rogue / neutral, OutpostB is Harpies,
        // OutpostC is Dragons (owner, 2026-12-09; phase 3b).
        // The house assignment is provisional (owner: a
        // prototype, review later).
        new(-441.4f, -440.6f, 200f, 5, 127f, 63f, House.Shadows, true, null, "Citadel", "The contract objective."),
        new(-500.0f, 423.1f, 100f, 2, 55f, 52f, House.None, false, OutpostABuildings, "Freeport",
          "A rogue outpost in the south-west. No house claims it, so it takes anyone - repair crews, a bar, and work for riders who ask."),
        new(559.0f, 71.7f, 98f, 1, 53f, 38f, House.Harpies, false, OutpostBBuildings, "Harpies Outpost",
          "An eastern Harpies outpost. Friendly riders can repair here and hear contract offers in the bar."),
        new(520.8f, 340.4f, 80f, 3, 38f, 63f, House.Dragons, false, OutpostCBuildings, "Dragons Outpost",
          "A walled Dragons courtyard in the east. Welcome while your standing holds; the bar is where its patrons talk."),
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
    // Mesh-exact sampling (owner, 2026-12-06): the height
    // is read off the SAME triangle the visible mesh
    // draws, not bilinearly across the cell. The prep
    // pipeline triangulates every cell along the a-c
    // diagonal ((ix,iz) to (ix+1,iz+1)); the two plane
    // interpolations below are those triangles. Bilinear
    // vs the flat triangles differed by up to 0.06u
    // mid-cell - feet visibly floating or sunk by that
    // much; the triangle read agrees with the mesh to
    // float precision (~0.001u).
    float ha = Grid[iz * GridSize + ix];
    float hb = Grid[iz * GridSize + ix + 1];
    float hc = Grid[(iz + 1) * GridSize + ix + 1];
    float hd = Grid[(iz + 1) * GridSize + ix];
    return tz <= tx
        ? ha + (hb - ha) * tx + (hc - hb) * tz
        : ha + (hc - hd) * tx + (hd - ha) * tz;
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
  // here): the baked grid, exactly as the terrain mesh is
  // built from it - one ground truth. (A runtime flattening
  // toward the camp centres lived here until 2026-12-05:
  // it moved the walked ground up to 24u away from the
  // visible mesh inside the blend rings, so riders cut
  // through hills the eye could see. The camps' level pads
  // are baked into the grid itself now - see the prep
  // pipeline - where the mesh shows them too.)
  public static float Height(float x, float z) => GridSample(x, z);

  // Rider push-out against the camp buildings (owner,
  // 2026-12-05: riders walked straight through them -
  // the heightfield knows nothing of walls). A camp with
  // per-building boxes pushes the rider out of each
  // building's box up to its roof line (pad height +
  // BldH is the Citadel's disc roof line); a camp with
  // no list keeps the single BlockR disc around its
  // centre up to its roof line. A rider whose root is
  // below the roof and inside a solid is set down on
  // the solid's edge. Above the roof a rider is free
  // (thruster flight over the camps is legal).
  public static Vector3 PushOut(Vector3 pos, float radius)
  {
    for (int i = 0; i < Camps.Length; i++)
    {
      if (Camps[i].Buildings != null)
      {
        for (int b = 0; b < Camps[i].Buildings.Length; b++)
        {
          pos = PushOutBox(pos, radius, Camps[i].Buildings[b]);
        }

        continue;
      }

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

  // Push-out against one building's box: the rider is a
  // circle of radius around its root, so the box grows
  // by that radius on every side and a root inside the
  // grown box is set down on its nearest face.
  private static Vector3 PushOutBox(Vector3 pos, float radius, Building b)
  {
    if (pos.Y > b.Roof)
    {
      return pos;
    }

    float minX = b.C.X - b.Hx - radius;
    float maxX = b.C.X + b.Hx + radius;
    float minZ = b.C.Y - b.Hz - radius;
    float maxZ = b.C.Y + b.Hz + radius;
    if (pos.X < minX || pos.X > maxX || pos.Z < minZ || pos.Z > maxZ)
    {
      return pos;
    }

    float dxMin = pos.X - minX;
    float dxMax = maxX - pos.X;
    float dzMin = pos.Z - minZ;
    float dzMax = maxZ - pos.Z;
    if (dxMin <= dxMax && dxMin <= dzMin && dxMin <= dzMax)
    {
      pos.X = minX;
    }
    else if (dxMax <= dzMin && dxMax <= dzMax)
    {
      pos.X = maxX;
    }
    else if (dzMin <= dzMax)
    {
      pos.Z = minZ;
    }
    else
    {
      pos.Z = maxZ;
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
  public override Task BuildDressing(Titans world, Func<Task> nextFrame) => world.BuildBabylonWorld(nextFrame);
  public override string[] PreloadScenes => new[] { Paths.BabylonHillsScene };
  public override Task MusterGuards(Titans world, Func<Task> nextFrame) => world.MusterBabylonGuards(nextFrame);
  public override Func<Vector3, Vector3, float, float> WorldRaycast => this.Mesh == null ? null : this.Mesh.Ray;
  public override void SetWorldMesh(MeshRaycast mesh) => this.Mesh = mesh;
  public override Vector3 PushOut(Vector3 pos, float radius) => Babylon.PushOut(pos, radius);
  public override bool SegmentBlocked(Vector2 origin, Vector2 destination, float radius, Vector2 exclude, out Vector2 waypoint) =>
    Babylon.SegmentBlocked(origin, destination, radius, exclude, out waypoint);
  public override bool PointInSolid(Vector2 point, float radius) => Babylon.PointInSolid(point, radius);
}
