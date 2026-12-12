using Godot;
using System;
using System.Threading.Tasks;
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
//
// The build is async (owner, 2026-12-11: 'loading screen
// still hangs for couple of seconds'): measured on the
// staged build, this dressing was one synchronous block -
// the FBX scene load, the splat bake inside the terrain
// material, and the BVH build over 809k triangles. The
// scene now loads on Godot's loader thread, the splat
// bakes and the BVH builds on background threads, and
// nextFrame yields between waits so the loading ripple
// keeps sweeping through all of it.
public partial class Titans
{
  internal async Task BuildBabylonWorld(Func<Task> nextFrame)
  {
    var scene = await LoadSceneThreaded(Paths.BabylonHillsScene, nextFrame);
    this.LoadMark("babylon-scene-load");
    if (scene == null)
    {
      Dbg.Err($"BABYLON: authored map scene failed to load: {Paths.BabylonHillsScene}");
      return;
    }

    var inst = scene.Instantiate<Node3D>();
    inst.Name = "BabylonHills";
    this.Map.AddChild(inst);
    this.LoadMark("babylon-instantiate");
    foreach (var ch in inst.GetChildren())
    {
      if (ch is MeshInstance3D mi && mi.Name == "Terrain")
      {
        mi.MaterialOverride = await PhotoEnv.TerrainMaterialAsync(nextFrame);
      }
    }

    this.LoadMark("babylon-terrain-material");
    var tris = MeshRaycast.CollectTris(inst);
    this.LoadMark("babylon-collect");
    var bvh = Task.Run(() => MeshRaycast.BuildFromTris(tris));
    while (!bvh.IsCompleted)
    {
      await nextFrame();
    }

    Maps.Active.SetWorldMesh(await bvh);
    this.LoadMark("babylon-bvh");
    Dbg.Print("BABYLON world built: authored FBX map (terrain + Citadel/OutpostA/OutpostB/OutpostC)");
  }

  // Threaded scene load for the staged build: the loader
  // thread does the file and resource work while
  // nextFrame keeps the loading cover animating. Falls
  // back to the synchronous load if the threaded request
  // is refused or fails, so a load problem degrades to
  // the old behaviour instead of a missing world.
  private static async Task<PackedScene> LoadSceneThreaded(string path, Func<Task> nextFrame)
  {
    if (ResourceLoader.LoadThreadedRequest(path) != Error.Ok)
    {
      return GD.Load<PackedScene>(path);
    }

    var progress = new Godot.Collections.Array();
    while (true)
    {
      var st = ResourceLoader.LoadThreadedGetStatus(path, progress);
      if (st == ResourceLoader.ThreadLoadStatus.Loaded)
      {
        return (PackedScene)ResourceLoader.LoadThreadedGet(path);
      }

      if (st == ResourceLoader.ThreadLoadStatus.Failed ||
          st == ResourceLoader.ThreadLoadStatus.InvalidResource)
      {
        return GD.Load<PackedScene>(path);
      }

      await nextFrame();
    }
  }
}
