using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: the Babylon campaign world's dressing
// (owner, 2026-12-05) - the authored FBX map itself: his
// Maps-Hills scene (the terrain and the four camps)
// instanced under the map node, where the streaming pass
// registers it as the world's statics. All positions and
// the scale were baked into the scene at import;
// maps/Babylon.cs holds the matching data table (camp
// centres, the spawn, the height grid), so the dressing
// and the gameplay ground can never disagree.
//
// Two physical registrations ride along (owner, 2026-
// 12-05): the terrain wears the game's own photoreal
// terrain material (the FBX's authored texture is a
// printed topographic map - contour lines and elevation
// labels included - and has no place in the world), and
// the whole scene gets a MeshRaycast the hit model and
// the guards' sight lines test against, so shots and
// eyes meet the same walls the player sees.
public partial class Titans
{
  internal void BuildBabylonWorld()
  {
    var scene = GD.Load<PackedScene>(Paths.BabylonHillsScene);
    if (scene == null)
    {
      Dbg.Err($"BABYLON: authored map scene failed to load: {Paths.BabylonHillsScene}");
      return;
    }

    var inst = scene.Instantiate<Node3D>();
    inst.Name = "BabylonHills";
    this.Map.AddChild(inst);
    foreach (var ch in inst.GetChildren())
    {
      if (ch is MeshInstance3D mi && mi.Name == "Terrain")
      {
        mi.MaterialOverride = PhotoEnv.TerrainMaterial();
      }
    }

    Maps.Active.SetWorldMesh(MeshRaycast.Build(inst));
    Dbg.Print("BABYLON world built: authored FBX map (terrain + Citadel/OutpostA/OutpostB/OutpostC)");
  }
}

