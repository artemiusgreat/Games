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

  public static void AddTreeModel(Node3D tree, int variety, RandomNumberGenerator rng)
  {
    // No scanned pine exists at usable size (Poly Haven's are
    // 0.5-0.9 GB photogrammetry), so the third island tree
    // stands in for the pine variety in this probe.
    string id = rng.RandiRange(0, 1) == 0 ? "island_tree_01" : "island_tree_02";
    if (variety == 1) { id = "island_tree_03"; }
    float targetH = variety == 1 ? GameTheme.PhotoEnv.PineStandInHeight : GameTheme.PhotoEnv.IslandTreeHeight;
    var inst = Scene(id).Instantiate<Node3D>();
    var box = LocalAabb(inst);
    float s = targetH / Mathf.Max(box.Size.Y, 0.01f);
    inst.Scale = Vector3.One * s;
    inst.Position = new Vector3(
        -box.GetCenter().X * s, -box.Position.Y * s, -box.GetCenter().Z * s);
    inst.Rotation = new Vector3(0f, rng.RandfRange(0f, Mathf.Tau), 0f);
    tree.AddChild(inst);
  }

  public static Node3D MakeRock(Vector3 scl)
  {
    var inst = Scene("coast_rocks_01").Instantiate<Node3D>();
    var box = LocalAabb(inst);
    var holder = new Node3D();
    inst.Scale = new Vector3(
        2f * scl.X / Mathf.Max(box.Size.X, 0.01f),
        2f * scl.Y / Mathf.Max(box.Size.Y, 0.01f),
        2f * scl.Z / Mathf.Max(box.Size.Z, 0.01f));
    inst.Position = new Vector3(
        -box.GetCenter().X * inst.Scale.X,
        -box.Position.Y * inst.Scale.Y,
        -box.GetCenter().Z * inst.Scale.Z);
    holder.AddChild(inst);
    return holder;
  }

  // Photographic wall sets (Poly Haven, CC0): one per
  public static void AddGrassField(Node3D parent,
      List<(Vector2 P, float R)> props)
  {
    // Scanned hero clumps ONLY (the full grass patch, 24.7k
    // tris, used sparingly - 320 instances ≈ 8M tris). The
    // blade-card layer (60k crossed-quad tufts) was REMOVED
    // at the owner's word (2026-10-31): the crossed quads
    // read as intersecting flat planes, worst of all where
    // they stood in the water. The naive all-scanned version
    // (42k patches) was 1.04 BILLION triangles/frame: that is
    // the single most important budget fact this probe
    // produced.
    var spots = new List<(Vector3 Pos, float Yaw, float S)>();
    var rng = new RandomNumberGenerator { Seed = 424242 };
    int attempts = 0;
    while (spots.Count < GameTheme.PhotoEnv.GrassSpotTarget && attempts++ < GameTheme.PhotoEnv.GrassScatterMaxAttempts)
    {
      float x = rng.RandfRange(-GameTheme.PhotoEnv.GrassScatterBound, GameTheme.PhotoEnv.GrassScatterBound), z =
        rng.RandfRange(-GameTheme.PhotoEnv.GrassScatterBound, GameTheme.PhotoEnv.GrassScatterBound);
      if (Maps.Active.RoadDistance(x, z) < GameTheme.PhotoEnv.GrassRoadClearance)
      {
        continue;
      }

      float h = Main.HeightAt(x, z);
      if (h > GameTheme.PhotoEnv.GrassMaxHeight)
      {
        continue;
      }

      if (h < GameTheme.PhotoEnv.GrassMinHeight)
      {
        continue; // dry land only: scatter stood in the sea/lake shallows (owner)
      }

      float e = GameTheme.PhotoEnv.GrassSlopeSampleStep;
      float slope = Mathf.Max(
          Mathf.Abs(Main.HeightAt(x + e, z) - h),
          Mathf.Abs(Main.HeightAt(x, z + e) - h)) / e;
      if (slope > GameTheme.PhotoEnv.GrassMaxSlope)
      {
        continue;
      }

      bool bad = false;
      foreach (var (cp, cr) in props)
      {
        if (new Vector2(x, z).DistanceTo(cp) < cr + GameTheme.PhotoEnv.GrassPropClearanceMargin) { bad = true; break; }
      }

      if (bad)
      {
        continue;
      }

      spots.Add((new Vector3(x, h - GameTheme.PhotoEnv.GrassSpotSink, z),
                rng.RandfRange(0f, Mathf.Tau), rng.RandfRange(GameTheme.PhotoEnv.GrassSpotScaleMin, GameTheme.PhotoEnv.GrassSpotScaleMax)));
    }

    // Hero clumps from the scanned patch.
    var probe = Scene("grass_medium_01").Instantiate<Node3D>();
    Mesh heroMesh = null;
    var stack = new Stack<Node>();
    stack.Push(probe);
    while (stack.Count > 0)
    {
      var n = stack.Pop();
      if (n is MeshInstance3D mi && mi.Mesh != null) { heroMesh = mi.Mesh; break; }
      foreach (var c in n.GetChildren())
      {
        stack.Push(c);
      }
    }
    probe.QueueFree();
    if (heroMesh != null)
    {
      int heroes = Mathf.Min(GameTheme.PhotoEnv.HeroClumpCap, spots.Count);
      var hmm = new MultiMesh
      {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        Mesh = heroMesh,
        InstanceCount = heroes
      };
      for (int i = 0; i < heroes; i++)
      {
        var (pos, yaw, _) = spots[i * GameTheme.PhotoEnv.HeroSpotStride % spots.Count];
        float sc = rng.RandfRange(GameTheme.PhotoEnv.HeroClumpScaleMin, GameTheme.PhotoEnv.HeroClumpScaleMax);
        hmm.SetInstanceTransform(i, new Transform3D(
            new Basis(Vector3.Up, yaw).Scaled(new Vector3(sc, sc, sc)), pos));
      }
      parent.AddChild(new MultiMeshInstance3D
      {
        Multimesh = hmm,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
      });
      Dbg.Print($"PHOTO grass: {heroes} scanned hero clumps over {spots.Count} dry-land spots (blade cards removed - owner)");
    }
  }

  // ---- Backdrop: ground apron + biome rim rings (forest trees,
  // desert rocks). The procedural peak ring was removed entirely
  // (owner, 2026-11-19: the cone mountains read fake on every map).


}
