using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  // Trees planted between staged-build yields (owner,
  // 2026-12-11: the scatter froze the loading ripple for
  // its whole pass). A detailed tree is dozens of branch
  // and leaf nodes; a small batch per frame keeps each
  // chunk short while the cover animates.
  private const int ScatterYieldEveryTrees = 8;

  private async Task ScatterNatureMission(Func<Task> nextFrame)
  {
    var rng = new Random(ScatterSeed);
    var zones = new List<(Vector2 C, float R, int Trees)>();
    foreach (var pad in Main.SpawnPads)
    {
      zones.Add((pad, GameTheme.World.PadGroveRadius, GameTheme.World.PadGroveTrees));
    }

    zones.Add((Vector2.Zero, GameTheme.World.WildGroveRadius, GameTheme.World.WildGroveTrees)); // wild, centered
    var ztMul = WorldConfig.Biome switch
    {
      WorldConfig.BiomeKind.Desert => GameTheme.World.DesertTreeMul,
      WorldConfig.BiomeKind.City => GameTheme.World.CityTreeMul,
      _ => 1f
    };
    foreach (var (c, rad, treeN0) in zones)
    {
      int treeN = (int)(treeN0 * ztMul);
      int trees = 0, tries = 0;
      while (trees < treeN && tries++ < GameTheme.World.ScatterMaxTriesMission)
      {
        float ang = (float)rng.NextDouble() * Mathf.Tau;
        float rr = GameTheme.World.ScatterTreeMinRadius + (rad - GameTheme.World.ScatterTreeMinRadius) * Mathf.Sqrt((float)rng.NextDouble());
        var p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr;
        if (Mathf.Abs(p.X) > GameTheme.World.ScatterBoundMission || Mathf.Abs(p.Y) > GameTheme.World.ScatterBoundMission)
        {
          continue;
        }

        float sc = GameTheme.World.ScatterTreeScaleBase + (float)rng.NextDouble() * GameTheme.World.ScatterTreeScaleRange;
        if (!ScatterFree(p, TreeRadiusFactor * sc + GameTheme.World.ScatterTreeClearance))
        {
          continue;
        }

        if (TerrainGrade(p.X, p.Y) > GameTheme.World.ScatterTreeGradeMax)
        {
          continue;
        }

        if (Main.HeightAt(p.X, p.Y) > GameTheme.World.ScatterTreeHeightMax)
        {
          continue;
        }

        this.AddTreeV(new Vector3(p.X, 0f, p.Y), rng.Next(3), sc, (float)rng.NextDouble());
        trees++;
        if (trees % ScatterYieldEveryTrees == 0)
        {
          await nextFrame();
        }
      }
    }
  }

  private void AddTree(Vector3 pos) => this.AddTreeV(pos, 0, 1f, 0f);

  // Sets a fade-out visibility range on every geometry
  // instance under a holder (see AddTreeV).
  private static void ApplyVisibilityRange(Node root, float end, float margin)
  {
    if (root is GeometryInstance3D gi)
    {
      gi.VisibilityRangeEnd = end;
      gi.VisibilityRangeEndMargin = margin;
      gi.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self;
    }
    foreach (var child in root.GetChildren())
    {
      ApplyVisibilityRange(child, end, margin);
    }
  }

  // Tree varieties: 0 classic, 1 pine, 2 broadleaf. Detail pass
  // (owner): a tapered trunk, real branches reaching out of it, and a
  // canopy of separate leaf clusters in varied greens instead of one
  // smooth blob. Branch/blob placement is seeded from the tree's
  // position, so the forest is stable between runs. Collision circle
  // + hit-model cylinder are unchanged, and the whole tree still
  // burns and evaporates as one destructible node.
  private static readonly CylinderMesh BranchMesh = new()
  {
    TopRadius = GameTheme.World.BranchTopRadius,
    BottomRadius = GameTheme.World.BranchBottomRadius,
    Height = 1f,
    RadialSegments =
    GameTheme.World.BranchRadialSegments
  };
  private static readonly SphereMesh LeafMesh = new()
  { Radius = 1f, Height = 2f, RadialSegments = GameTheme.World.LeafRadialSegments, Rings = GameTheme.World.LeafRings };

  private static MeshInstance3D Branch(Vector3 from, Vector3 to, Material mat)
  {
    var dir = to - from;
    float len = dir.Length();
    var mi = new MeshInstance3D { Mesh = BranchMesh, MaterialOverride = mat };
    var q = new Quaternion(Vector3.Up, dir / len);
    mi.Transform = new Transform3D(new Basis(q).Scaled(new Vector3(1f, len, 1f)),
        (from + to) / 2f);
    return mi;
  }

  private static MeshInstance3D LeafBlob(Vector3 c, float r, Vector3 squash, Material mat)
  {
    return new MeshInstance3D
    {
      Mesh = LeafMesh,
      MaterialOverride = mat,
      Position = c,
      Scale = new Vector3(r, r * squash.Y, r)
    };
  }

  // World-build sizes and event light intensities (owner,
  // 2026-11-25: named constants for the bare values).

  // Scatter and city conventions shared by the mission
  // and arena passes (Stage B naming pass, 2026-11-27:
  // names only - every value is EXACTLY what the bare
  // literal was, so the generated worlds do not change
  // by a single float).

  // Nature scatter, tree factory and mission-base values
  // (naming pass, 2026-11-27: names only - every value is
  // EXACTLY what the bare literal was).
  private const float TerrainChunkStreamRadius = 1150f; // streamed unload distance for Ascent terrain chunks
  private const float TreeRadiusFactor = 0.7f;     // trunk/hit radius as a fraction of tree scale
  private const float TreeHp = 15f;
  private void AddTreeV(Vector3 pos, int variety, float scale, float tint)
  {
    pos.Y = Main.HeightAt(pos.X, pos.Z);
    var tree = new Node3D { Position = pos, Scale = Vector3.One * scale };
    var rng = new RandomNumberGenerator
    { Seed = (ulong)(pos.X * GameTheme.World.TreeSeedWeightX + pos.Z * GameTheme.World.TreeSeedWeightZ + GameTheme.World.TreeSeedOffset) };
    var trunkMat = new StandardMaterial3D { AlbedoColor = GameTheme.World.TrunkColor, Roughness = GameTheme.World.TrunkRoughness };
    var leafMats = new[]
    {
            new StandardMaterial3D { AlbedoColor = new Color(GameTheme.World.CrownColorA.R + tint * GameTheme.World.CrownTintWeightA,
              GameTheme.World.CrownColorA.G, GameTheme.World.CrownColorA.B),
              Roughness = GameTheme.World.CrownRoughness },
            new StandardMaterial3D { AlbedoColor = new Color(GameTheme.World.CrownColorB.R + tint * GameTheme.World.CrownTintWeightB,
              GameTheme.World.CrownColorB.G, GameTheme.World.CrownColorB.B),
              Roughness = GameTheme.World.CrownRoughness },
            new StandardMaterial3D { AlbedoColor = new Color(GameTheme.World.CrownColorC.R + tint * GameTheme.World.CrownTintWeightC,
              GameTheme.World.CrownColorC.G, GameTheme.World.CrownColorC.B),
              Roughness = GameTheme.World.CrownRoughness }
        };
    float totalH;
    if (this.Photo || WorldConfig.Photoreal)
    {
      // Photoreal probe: a scanned tree model replaces the
      // procedural parts; cylinders + registration below are
      // unchanged, so the tree collides and burns as before.
      // Photoreal contracts share the treatment
      // (owner, 2026-11-20, consolidated on Babylon).
      PhotoEnv.AddTreeModel(tree, variety, rng);
      totalH = variety == 1 ? GameTheme.World.PineTotalHeight : GameTheme.World.PhotoTreeHeight;
    }
    else
    {
      // Tapered trunk, common to all varieties.
      float trunkH = variety == 1 ? GameTheme.World.TrunkHeightTall : GameTheme.World.TrunkHeightLow;
      var trunk = new MeshInstance3D
      {
        Mesh = new CylinderMesh
        {
          TopRadius = GameTheme.World.TrunkTopRadius,
          BottomRadius = GameTheme.World.TrunkBottomRadius,
          Height = trunkH,
          RadialSegments = GameTheme.World.TrunkRadialSegments
        },
        MaterialOverride = trunkMat,
        Position = new Vector3(0f, trunkH / 2f, 0f)
      };
      tree.AddChild(trunk);
      if (variety == 1)
      {
        // Pine: three shrinking cone tiers over short branch stubs.
        var coneMat = leafMats[2];
        for (int i = 0; i < 4; i++)
        {
          float a = rng.RandfRange(0f, Mathf.Tau);
          var from = new Vector3(0f, GameTheme.World.PineBranchBaseY + i * GameTheme.World.PineBranchStepY, 0f);
          tree.AddChild(Branch(from,
              from + new Vector3(Mathf.Cos(a) * GameTheme.World.PineBranchReach, GameTheme.World.PineBranchRise,
                Mathf.Sin(a) * GameTheme.World.PineBranchReach), trunkMat));
        }
        foreach (var (ty, tr, th) in PineTiers)
        {
          var cone = new MeshInstance3D
          {
            Mesh = new CylinderMesh
            {
              TopRadius = GameTheme.World.ConeTopRadius,
              BottomRadius = tr,
              Height = th,
              RadialSegments =
              GameTheme.World.ConeRadialSegments
            },
            MaterialOverride = coneMat,
            Position = new Vector3(0f, ty + th / 2f - GameTheme.World.ConeSink, 0f)
          };
          tree.AddChild(cone);
        }
        totalH = GameTheme.World.PineTotalHeight;
      }
      else
      {
        // Classic / broadleaf: 5-6 branches fanning up and out of the
        // trunk top, a leaf cluster at each branch tip, plus two
        // clusters crowning the center.
        int branches = variety == 2 ? GameTheme.World.BroadleafBranchCount : GameTheme.World.ClassicBranchCount;
        float reach = variety == 2 ? GameTheme.World.BroadleafReach : GameTheme.World.ClassicReach;
        var tips = new List<Vector3>();
        for (int i = 0; i < branches; i++)
        {
          float a = i * Mathf.Tau / branches + rng.RandfRange(-GameTheme.World.BranchAngleJitter, GameTheme.World.BranchAngleJitter);
          float rr = reach * rng.RandfRange(GameTheme.World.BranchReachFactorMin, GameTheme.World.BranchReachFactorMax);
          var from = new Vector3(0f, trunkH * rng.RandfRange(GameTheme.World.BranchBaseFractionMin, GameTheme.World.BranchBaseFractionMax), 0f);
          var to = new Vector3(Mathf.Cos(a) * rr, trunkH + rng.RandfRange(GameTheme.World.BranchRiseMin, GameTheme.World.BranchRiseMax), Mathf.Sin(a) * rr);
          tree.AddChild(Branch(from, to, trunkMat));
          tips.Add(to);
        }
        foreach (var tip in tips)
        {
          tree.AddChild(LeafBlob(tip + new Vector3(0f, GameTheme.World.LeafTipLift, 0f),
                    rng.RandfRange(GameTheme.World.LeafBlobRadiusMin, GameTheme.World.LeafBlobRadiusMax), new Vector3(1f,
                      rng.RandfRange(GameTheme.World.LeafSquashMin, GameTheme.World.LeafSquashMax), 1f),
                    leafMats[rng.RandiRange(0, 2)]));
        }

        tree.AddChild(LeafBlob(new Vector3(0f, trunkH + 1.35f, 0f), 1.35f,
                new Vector3(1f, 0.8f, 1f), leafMats[rng.RandiRange(0, 2)]));
        tree.AddChild(LeafBlob(new Vector3(0.5f, trunkH + 0.9f, -0.4f), 1.0f,
            new Vector3(1f, 0.75f, 1f), leafMats[rng.RandiRange(0, 2)]));
        totalH = trunkH + GameTheme.World.TreeCanopyExtra;
      }
    }
    this.Map.AddChild(tree);
    this.RegisterTree(tree, pos, scale, totalH);
  }
  private static bool ScatterFree(Vector2 p, float clearR)
  {
    // The lanes and pads (maps/Arena.cs) are TOURNAMENT test
    // choreography around the arena origin. In Mission mode
    // they are meaningless - the riders spawn 620u out - and
    // they sat exactly on the city district, silently eating
    // a third of its plots (measured: 13 plots + 46 block
    // slots rejected). Mission keeps only the prop spacing.
    if (!WorldConfig.IsMission)
    {
      // The lanes and pads are the arena map's own data
      // (maps/Arena.cs, owner, 2026-11-27).
      foreach (var lane in Arena.ScatterLanes)
      {
        if (p.X > lane.X0 && p.X < lane.X1 && p.Y > lane.Z0 && p.Y < lane.Z1)
        {
          return false;
        }
      }

      foreach (var pad in Arena.ScatterPads)
      {
        if (p.DistanceTo(new Vector2(pad.X, pad.Z)) < pad.R + clearR)
        {
          return false;
        }
      }
    }
    return true;
  }

  // A plot can pass the grade check and still sit in a bowl:
  // the grade samples the center, but if the ground around
  // the footprint climbs well above the base, the building
  // reads as sunk into the terrain (owner's screenshot).
  // Reject bowls, and cliff edges where the far side falls
  // away beyond what the sink can cover.
  private static bool TerrainPit(Vector2 p, float r)
  {
    float h = Main.HeightAt(p.X, p.Y);
    for (int k = 0; k < 8; k++)
    {
      float a = k * Mathf.Pi / 4f;
      float rh = Main.HeightAt(p.X + Mathf.Cos(a) * r, p.Y + Mathf.Sin(a) * r);
      if (rh - h > PitRiseMax)
      {
        return true;
      }

      if (h - rh > PitDropMax)
      {
        return true;
      }
    }
    return false;
  }

  // Central-difference half-step for the slope estimate
  // below: HeightAt is sampled this far either side of the
  // point. Wide enough to average out the heightfield's
  // grid steps, narrow enough to follow a real grade.

  private static float TerrainGrade(float x, float z)
  {
    float gx = (Main.HeightAt(x + GameTheme.World.GradeStep, z) - Main.HeightAt(x - GameTheme.World.GradeStep, z)) / (2f * GameTheme.World.GradeStep);
    float gz = (Main.HeightAt(x, z + GameTheme.World.GradeStep) - Main.HeightAt(x, z - GameTheme.World.GradeStep)) / (2f * GameTheme.World.GradeStep);
    return Mathf.Sqrt(gx * gx + gz * gz);
  }

  // Seeded nature scatter: ~33 more trees (40 total) and 25
  // rocks. Placement respects the test choreography:
  // duel/weapons/breakable lanes and every spawn/teleport pad
  // stay clear, props keep spacing, trees stay off steep/high
  // ground.
  private async Task ScatterNature(Func<Task> nextFrame)
  {
    if (WorldConfig.IsMission) { await this.ScatterNatureMission(nextFrame); return; }
    var rng = new Random(ScatterSeed);
    var treeMul = WorldConfig.Biome switch
    {
      WorldConfig.BiomeKind.Desert => GameTheme.World.DesertTreeMul,
      WorldConfig.BiomeKind.City => GameTheme.World.CityTreeMul,
      // Forest thinned (owner, 2026-11-14: "too dense"):
      // 33 trees / 25 rocks in a 260u disc put a
      // shot-blocking crown on every line of fire.
      WorldConfig.BiomeKind.Forest => GameTheme.World.ForestTreeMul,
      _ => 1f
    };
    int treeTarget = (int)(GameTheme.World.ScatterTreeBaseCount * treeMul);
    int trees = 0, tries = 0;
    while (trees < treeTarget && tries++ < GameTheme.World.ScatterMaxTriesArena)
    {
      float ang = (float)rng.NextDouble() * Mathf.Tau;
      float rad = GameTheme.World.ScatterArenaTreeRadiusBase + GameTheme.World.ScatterArenaTreeRadiusRange * Mathf.Sqrt((float)rng.NextDouble());
      var p = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
      float sc = GameTheme.World.ScatterTreeScaleBase + (float)rng.NextDouble() * GameTheme.World.ScatterTreeScaleRange;
      if (!ScatterFree(p, TreeRadiusFactor * sc + GameTheme.World.ScatterTreeClearance))
      {
        continue;
      }

      if (TerrainGrade(p.X, p.Y) > GameTheme.World.ScatterTreeGradeMax)
      {
        continue;
      }

      if (Main.HeightAt(p.X, p.Y) > GameTheme.World.ScatterTreeHeightMax)
      {
        continue;
      }

      this.AddTreeV(new Vector3(p.X, 0f, p.Y), rng.Next(3), sc, (float)rng.NextDouble());
      trees++;
      if (trees % ScatterYieldEveryTrees == 0)
      {
        await nextFrame();
      }
    }
    Dbg.Print($"DUEL scatter trees+={trees}");
  }

  private const float FlyoverHeight = 12f;         // jump height at which riders pass over each other
  private const float SteeringBrakeMargin = 0.5f;  // extra separation the steering brake demands
  private const float SteeringBrakeDot = 0.3f;     // heading alignment above which a rider ahead brakes steering
  private const float StompMaxJumpHeight = 3f;     // above this a rider flies over the canopy instead of stomping
  private const float StompReachMargin = 0.9f;
  private const float PropHitReach = 0.35f;          // hit attribution slack around a prop cylinder
  private const float PropHitBandMargin = 0.6f;      // hit attribution slack above/below a prop cylinder
                                                     // Two centres this close count as coincident: the
                                                     // separation direction between them is undefined, so the
                                                     // guards in ResolvePair / RiderBlocks substitute a fixed
                                                     // one instead of dividing by ~0. The value is NOT a
                                                     // precision epsilon: a float near 100u of world scale
                                                     // resolves only ~1e-5, so a tighter guard (1e-8) could
                                                     // never be trusted to trigger - 1e-4 sits safely above
                                                     // that noise and far below anything visible (0.1mm).
  private const float CoincidentDist = 1e-4f;

  // Every rider on the field, whatever roster it came
  // from (owner, 2026-11-27: one term for all of them in
  // the collision code - the foe/ally split lives in the
  // rosters that own those riders, not in the physics).
  // Rebuilt by the collision pass and the steering brake,
  // the two consumers; walkers only, in roster order.
  private readonly List<RiderWalker> FieldRiders = new();



  private void RegisterTree(Node3D tree, Vector3 pos, float scale, float totalH)
  {
    // Visibility range (owner, 2026-11-20, optimization
    // pass): a tree is clutter, not cover - fade it out
    // well before the horizon instead of drawing its
    // ~13 mesh nodes to the edge of the world. Covers
    // the procedural parts and the scanned models alike
    // (both hang under this holder). Collision and the
    // stomp/burn registration below are analytic and
    // unaffected.
    ApplyVisibilityRange(tree, GameTheme.World.TreeFadeEnd, GameTheme.World.TreeFadeMargin);
    float r = TreeRadiusFactor * scale;
    // Owner's rule: trees do NOT block movement - a rider that walks
    // into one stomps it flat (see StompCheck). Nothing keeps
    // movement circles any more (the buildings and rocks are
    // gone). The hit cylinder stays, so trees still block
    // shots and can be shot/burned.
    var treeCyl = new HitModel.PropCyl { P = new Vector2(pos.X, pos.Z), R = r, BaseY = pos.Y, Height = totalH * scale };
    this.Hit.Props.Add(treeCyl);
    // The canopy is a collider too (owner, three reports): the
    // visible crown spans ~+-2u (branches + leaf blobs) but only
    // the 0.7u trunk collided, so shots through the leaves -
    // aimed at the tree's visible center - passed through
    // nothing. A tree now collides as it looks.
    var canopyCyl = new HitModel.PropCyl
    {
      P = new Vector2(pos.X, pos.Z),
      R = GameTheme.World.CanopyRadiusFactor * scale,
      BaseY = pos.Y + totalH * scale * GameTheme.World.CanopyBaseFraction,
      Height = totalH * scale * GameTheme.World.CanopyHeightFraction
    };
    this.Hit.Props.Add(canopyCyl);
    var td = new Destructible
    {
      Kind = DestrKind.Tree,
      Node = tree,
      Center = new Vector3(pos.X, pos.Y, pos.Z),
      Radius = r,
      Height = totalH * scale,
      Hp = TreeHp,
      StartScale = scale
    };
    td.Cyls.Add(treeCyl);
    td.Cyls.Add(canopyCyl);
    this.Destructibles.Add(td);
  }

  // Grass tufts REMOVED (round 28, owner report 2026-11-01:
  // "square grass wasn't removed"): the ~2,400 crossed-quad
  // tufts that used to be built here read as dark filled
  // squares from above - the same crossed-plane technique the
  // owner rejected in the photo scene in round 25 (that round
  // removed PhotoEnv's own blade cards; this base-scene system
  // ran in BOTH scenes and was missed). Measured by the
  // --grass-shot probe: the squares are these tufts (0.72u
  // crossed quads, solid vertex gradient); the photo scene's
  // scanned hero clumps are ~0.1u fragments and stay as the
  // photo scene's only grass.

}
