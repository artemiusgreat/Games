using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  // Destructible environment (owner): buildings take weapon damage
  // and collapse into rubble; trees burn and smoke away.
  // (owner, 2026-11-27: the state is an enum, not magic
  // numbers. Value 1 was a retired separate burn phase -
  // a felled tree now goes straight to SmokingOut.)
  private enum DestrState { Intact = 0, Collapsing = 2, SmokingOut = 3, Gone = 4 }

  // What a destructible IS (owner, 2026-11-27: an enum,
  // not a string). Trees are the only kind left since the
  // buildings were removed; the seam stays for the day a
  // new kind is added.
  private enum DestrKind { Tree }

  private sealed class Destructible
  {
    public DestrKind Kind;
    public Node3D Node;
    public Vector3 Center;      // base center (Y = ground)
    public float Radius;        // hit-attribution radius (XZ)
    public float Height;
    public float Hp;
    public DestrState State;
    public float Timer;
    public float PhaseLen;
    public float PuffAcc;
    public float FxAcc;
    public float StartScale = 1f;
    public readonly List<HitModel.PropCyl> Cyls = new();
  }
  private readonly List<Destructible> Destructibles = new();

  // Rubble chunks thrown by a destruction (round 7): simple ballistic
  // boxes that tumble, bounce once and settle as permanent rubble.
  private sealed class EnvChunk
  {
    public MeshInstance3D Node;
    public Vector3 Vel;
    public Vector3 AngAxis = Vector3.Right;
    public float AngSpeed;
    public float Radius;
    public bool Settled;
    public float Life = -1f; // >0: seconds until the piece dissolves into dust (buildings); -1 = permanent (tree splinters)
  }
  private readonly List<EnvChunk> EnvChunks = new();
  private int EnvFxEvents; // destruction-FX firings (harness-visible)
  private static readonly Color SplinterColor = new(0.23f, 0.16f, 0.09f);
  private const float SplinterRoughness = 1f;
  private static readonly StandardMaterial3D SplinterMat = new StandardMaterial3D
  { AlbedoColor = SplinterColor, Roughness = SplinterRoughness };
  // Environment chunk spawn recipe and physics (the
  // destruction debris of trees and buildings).
  private const float ChunkSquashMin = 0.5f, ChunkSquashMax = 0.9f;   // chunk height as a fraction of its size
  private const float ChunkSpawnRadius = 1.2f;
  private const float ChunkSpawnHeightMin = 0.5f, ChunkSpawnHeightMax = 2.2f;
  private const float ChunkSpeedMin = 1.2f, ChunkSpeedMax = 3.8f;
  private const float ChunkAngSpeedMin = 2f, ChunkAngSpeedMax = 5.5f;
  private const float ChunkRadiusFactor = 0.55f;  // resting radius as a fraction of size
  private const float ChunkLifeJitterMin = 0.8f, ChunkLifeJitterMax = 1.25f;
  private const float ChunkGravity = 20f;
  private const float ChunkSubstepSeconds = 1f / 120f;
  private const float ChunkMinAngSpeed = 0.02f;
  private const float ChunkBounceMinSpeed = 1.6f;
  private const float ChunkRestitution = 0.22f;
  private const float ChunkBounceFriction = 0.55f, ChunkBounceAngDamp = 0.45f;
  private const float PitRiseMax = 4f;            // ground climbing more than this around a plot reads as a bowl
  private const float PitDropMax = 9f;            // ...and ground falling more than this reads as a cliff edge
                                                  // Procedural tree materials.
  private static readonly Color TrunkColor = new(0.36f, 0.23f, 0.12f);
  private const float TrunkRoughness = 0.95f;
  private static readonly Color CrownColorA = new(0.13f, 0.42f, 0.14f);
  private static readonly Color CrownColorB = new(0.20f, 0.50f, 0.16f);
  private static readonly Color CrownColorC = new(0.09f, 0.34f, 0.11f);
  private const float CrownTintWeightA = 0.05f, CrownTintWeightB = 0.05f, CrownTintWeightC = 0.04f; // per-tree tint added to the red channel
  private const float CrownRoughness = 0.9f;
  // Building factory materials: glass panes, detail
  // trim, plain walls/roofs and signs.

  private void SpawnChunks(Vector3 center, int count, float sizeMin, float sizeMax,
      Material mat, float upMin, float upMax, float life = -1f)
  {
    for (int i = 0; i < count; i++)
    {
      float size = this.FxRng.RandfRange(sizeMin, sizeMax);
      var mi = new MeshInstance3D
      {
        Mesh = new BoxMesh { Size = new Vector3(size, size * this.FxRng.RandfRange(ChunkSquashMin, ChunkSquashMax), size) },
        MaterialOverride = mat,
      };
      float ang = this.FxRng.RandfRange(0f, Mathf.Tau);
      mi.GlobalPosition = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * this.FxRng.RandfRange(0f, ChunkSpawnRadius)
             + Vector3.Up * this.FxRng.RandfRange(ChunkSpawnHeightMin, ChunkSpawnHeightMax);
      this.Map.AddChild(mi);
      var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
      this.EnvChunks.Add(new EnvChunk
      {
        Node = mi,
        Vel = dir * this.FxRng.RandfRange(ChunkSpeedMin, ChunkSpeedMax) + Vector3.Up * this.FxRng.RandfRange(upMin, upMax),
        AngAxis = new Vector3(this.FxRng.RandfRange(-1f, 1f), this.FxRng.RandfRange(-1f, 1f), this.FxRng.RandfRange(-1f, 1f)).Normalized(),
        AngSpeed = this.FxRng.RandfRange(ChunkAngSpeedMin, ChunkAngSpeedMax),
        Radius = size * ChunkRadiusFactor,
        Life = life > 0f ? life * this.FxRng.RandfRange(ChunkLifeJitterMin, ChunkLifeJitterMax) : -1f,
      });
    }
  }

  private void StepEnvChunks(float dt)
  {
    if (this.EnvChunks.Count == 0 || dt <= 0f)
    {
      return;
    }
    // Timed pieces (building debris) are freed at end of life.
    for (int i = this.EnvChunks.Count - 1; i >= 0; i--)
    {
      var c = this.EnvChunks[i];
      if (c.Life <= 0f)
      {
        continue;
      }

      c.Life -= dt;
      if (c.Life > 0f)
      {
        continue;
      }

      c.Node.QueueFree(); // no dust dissolve (owner, 2026-11-20: no smoke bubbles)
      this.EnvChunks.RemoveAt(i);
    }
    if (this.EnvChunks.Count == 0)
    {
      return;
    }

    int n = Mathf.Max(1, Mathf.CeilToInt(dt / ChunkSubstepSeconds));
    float h = dt / n;
    for (int step = 0; step < n; step++)
    {
      foreach (var c in this.EnvChunks)
      {
        if (c.Settled)
        {
          continue;
        }

        c.Vel.Y -= ChunkGravity * h;
        c.Node.GlobalPosition += c.Vel * h;
        if (c.AngSpeed > ChunkMinAngSpeed)
        {
          var gt = c.Node.GlobalTransform;
          var nb = new Basis(new Quaternion(c.AngAxis, c.AngSpeed * h)) * gt.Basis;
          c.Node.GlobalTransform = new Transform3D(nb, gt.Origin);
        }
        var pos = c.Node.GlobalPosition;
        float groundY = Main.HeightAt(pos.X, pos.Z) + c.Radius;
        if (pos.Y <= groundY)
        {
          c.Node.GlobalPosition = new Vector3(pos.X, groundY, pos.Z);
          if (c.Vel.Y < -ChunkBounceMinSpeed)
          {
            c.Vel = new Vector3(c.Vel.X * ChunkBounceFriction, -c.Vel.Y * ChunkRestitution, c.Vel.Z * ChunkBounceFriction);
            c.AngSpeed *= ChunkBounceAngDamp;
          }
          else { c.Settled = true; c.Vel = Vector3.Zero; c.AngSpeed = 0f; }
        }
      }
    }
  }

  // ---------- world ----------

  private MeshInstance3D BuildTerrainMesh()
  {
    int chunks = Maps.Active.TerrainChunks;
    if (chunks == 0)
    {
      // The map supplies its own ground mesh (built with
      // its dressing): no generated terrain at all.
      return null;
    }

    if (chunks > 1)
    {
      // A chunked map's ground is built in windows over
      // the same grid, so the streaming pass can unload
      // the far end of the world (owner, 2026-11-20).
      MeshInstance3D first = null;
      int chunk = Main.TerrainSegs / chunks;
      for (int cj = 0; cj < chunks; cj++)
      {
        for (int ci = 0; ci < chunks; ci++)
        {
          var cmi = new MeshInstance3D
          {
            Mesh = Main.CreateTerrainMeshRange(
                  ci * chunk, (ci + 1) * chunk, cj * chunk, (cj + 1) * chunk)
          };
          this.Map.AddChild(cmi);
          this.TerrainChunks.Add(cmi);
          float cx = -Main.TerrainSize / 2f + (ci + 0.5f) * (Main.TerrainSize / chunks);
          float cz = -Main.TerrainSize / 2f + (cj + 0.5f) * (Main.TerrainSize / chunks);
          this.Map.RegisterStreamed(cmi, new Vector2(cx, cz), TerrainChunkStreamRadius);
          if (first == null)
          {
            first = cmi;
          }
        }
      }

      return first;
    }
    // Shared heightfield mesh (vertices on grid nodes = HeightAt).
    var mi = new MeshInstance3D { Mesh = Main.CreateTerrainMesh() };
    this.Map.AddChild(mi);
    return mi;
  }

  // The photo skin is its own build step (the splat bake is
  // a 1024x1024 per-pixel pass): _Ready yields a frame
  // between the mesh and the skin so neither stall swallows
  // the loading ripple whole (owner, 2026-11-15).
  private void SkinTerrain(MeshInstance3D mi)
  {
    // A map that supplies its own ground (Babylon's FBX)
    // has no generated mesh to skin.
    if (mi == null)
    {
      return;
    }

    // A Photoreal contract gets the photo splat in the
    // standard scene too (owner, 2026-11-20, consol-
    // idated on Babylon) - scanned rock/dirt/grass sets
    // blended by the baked splat instead of the flat
    // vertex-colour ground.
    if (this.Photo || WorldConfig.Photoreal)
    {
      var mat = PhotoEnv.TerrainMaterial();
      mi.MaterialOverride = mat;
      foreach (var c in this.TerrainChunks)
      {
        c.MaterialOverride = mat;
      }
    }
  }

  // Mission scatter: groves and rock fields cluster around the
  // bases (cover where fights happen) with sparse wild growth
  // across the front, so the open country still reads empty.
  // Mission grove zones (owner, 2026-11-27: constants, not
  // literals at the Add call): a grove around each spawn
  // pad, plus the sparse wild growth across the front.
  private const float PadGroveRadius = 250f;
  private const int PadGroveTrees = 12;
  private const float WildGroveRadius = 700f;
  private const int WildGroveTrees = 26;

  // One seed for every nature scatter (mission and arena
  // alike): the layouts are deterministic, and both passes
  // draw from the same stream start, so a seed edit moves
  // both instead of silently drifting apart.
  private const int ScatterSeed = 0x5EED;
}
