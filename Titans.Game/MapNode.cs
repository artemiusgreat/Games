using Godot;

namespace Titans;

// The map composition shell (step 3, phase 5): a plain
// Node3D that owns everything the world build creates for
// the ACTIVE map - the terrain chunks, the sky and light
// rig, the map's own dressing (Babylon's river, the
// groves, the scatter) and settled debris. Riders,
// cameras, the HUD and play-time effects stay on the
// world root: the map is the ground and its dressing,
// nothing that fights or flies. What a map contains is
// still decided by its MapDef (maps/); this node is
// where it lives, and the streaming registry enumerates
// its children.
public partial class MapNode : Node3D
{
  // The world's heightfield (step 3, phase 5): assigned
  // by the build that creates the shell. Main.HeightAt
  // samples the same object through its static facade.
  public Heightfield Heightfield { get; set; }
}
