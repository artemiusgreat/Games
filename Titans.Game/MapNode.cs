using Godot;
using System.Collections.Generic;

namespace Titans;

// The map composition shell (step 3, phase 5): a plain
// Node3D that owns everything the world build creates for
// the ACTIVE map - the terrain chunks, the map's own
// dressing (Babylon's river, the groves, the scatter)
// and settled debris. The light rig and the environment
// stay on the world root with the riders, cameras, the
// HUD and play-time effects: the map is the ground and
// its dressing, nothing that fights or flies - and a
// sun nested under the shell renders no light (probed
// 2026-11-30), so the rig is scene infrastructure. What a map contains is
// still decided by its MapDef (maps/); this node is
// where it lives, and the streaming registry enumerates
// its children.
public partial class MapNode : Node3D
{
  // The world's heightfield (step 3, phase 5): assigned
  // by the build that creates the shell. Main.HeightAt
  // samples the same object through its static facade.
  public Heightfield Heightfield { get; set; }

  // ---- Sector streaming (owner, 2026-11-20) ----
  // Every static the map owns, registered with its
  // centre; a node renders only while the player is
  // within its range. State is never touched - collision
  // circles, destructible hit points and damage all live
  // outside visibility, so a hidden prop still blocks
  // shots and still burns.
  private readonly List<(Node3D Node, Vector2 Centre, float Range)> _streamed = new();
  private const float StaticStreamBaseRange = 750f;  // a static renders within this + its size margin
  private const float StaticStreamSizeFactor = 0.75f; // size margin per unit of half-diagonal

  public int StreamedCount => this._streamed.Count;

  // Register one node directly (the terrain chunks
  // register at build time, before the statics pass).
  public void RegisterStreamed(Node3D node, Vector2 centre, float range)
      => this._streamed.Add((node, centre, range));

  // Register every static child (called once at the end
  // of the ascent build): terrain chunks are already
  // registered by their builder, so they are skipped.
  // Returns the statics count.
  public int RegisterStatics(List<MeshInstance3D> terrainChunks)
  {
    int statics = 0;
    foreach (var child in this.GetChildren())
    {
      if (child is not Node3D n3)
      {
        continue;
      }

      if (child is MeshInstance3D cmi0 && terrainChunks.Contains(cmi0))
      {
        continue;
      }

      var box = WorldAabb(child);
      if (box.Size == Vector3.Zero)
      {
        continue;
      }

      var centre = new Vector2(box.GetCenter().X, box.GetCenter().Z);
      float halfDiag = 0.5f * new Vector2(box.Size.X, box.Size.Z).Length();
      this._streamed.Add((n3, centre, StaticStreamBaseRange + StaticStreamSizeFactor * halfDiag));
      statics++;
    }

    return statics;
  }

  // The visibility pass: show each registered node while
  // the player is within its range; destroyed props
  // (the gone set) stay hidden for good.
  public void StepVisibility(Vector2 playerFlat, HashSet<Node3D> gone)
  {
    foreach (var (node, centre, range) in this._streamed)
    {
      if (!GodotObject.IsInstanceValid(node))
      {
        continue;
      }

      if (gone != null && gone.Contains(node)) { node.Visible = false; continue; }
      node.Visible = playerFlat.DistanceTo(centre) <= range;
    }
  }

  private static Aabb WorldAabb(Node n)
  {
    var box = new Aabb();
    bool any = false;
    void Grow(Node m)
    {
      if (m is MeshInstance3D mi && mi.Mesh != null)
      {
        var b = mi.GlobalTransform * mi.GetAabb();
        box = any ? box.Merge(b) : b;
        any = true;
      }
      foreach (var c in m.GetChildren())
      {
        Grow(c);
      }
    }
    Grow(n);
    return box;
  }
}
