using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void ScatterNatureMission()
  {
    var rng = new System.Random(ScatterSeed);
    var zones = new System.Collections.Generic.List<(Vector2 C, float R, int Trees)>();
    foreach (var pad in Main.SpawnPads)
    {
      zones.Add((pad, PadGroveRadius, PadGroveTrees));
    }

    zones.Add((Vector2.Zero, WildGroveRadius, WildGroveTrees)); // wild, centered
    var ztMul = WorldConfig.Biome switch
    {
      WorldConfig.BiomeKind.Desert => DesertTreeMul,
      WorldConfig.BiomeKind.City => CityTreeMul,
      _ => 1f
    };
    foreach (var (c, rad, treeN0) in zones)
    {
      int treeN = (int)(treeN0 * ztMul);
      int trees = 0, tries = 0;
      while (trees < treeN && tries++ < ScatterMaxTriesMission)
      {
        float ang = (float)rng.NextDouble() * Mathf.Tau;
        float rr = ScatterTreeMinRadius + (rad - ScatterTreeMinRadius) * Mathf.Sqrt((float)rng.NextDouble());
        var p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rr;
        if (Mathf.Abs(p.X) > ScatterBoundMission || Mathf.Abs(p.Y) > ScatterBoundMission)
        {
          continue;
        }

        float sc = ScatterTreeScaleBase + (float)rng.NextDouble() * ScatterTreeScaleRange;
        if (!ScatterFree(p, TreeRadiusFactor * sc + ScatterTreeClearance))
        {
          continue;
        }

        if (TerrainGrade(p.X, p.Y) > ScatterTreeGradeMax)
        {
          continue;
        }

        if (Main.HeightAt(p.X, p.Y) > ScatterTreeHeightMax)
        {
          continue;
        }

        this.AddTreeV(new Vector3(p.X, 0f, p.Y), rng.Next(3), sc, (float)rng.NextDouble());
        trees++;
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
  { TopRadius = BranchTopRadius, BottomRadius = BranchBottomRadius, Height = 1f, RadialSegments = BranchRadialSegments };
  private static readonly SphereMesh LeafMesh = new()
  { Radius = 1f, Height = 2f, RadialSegments = LeafRadialSegments, Rings = LeafRings };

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
  private const float TrunkHeightLow = 3f;    // most varieties
  private const float TrunkHeightTall = 3.5f; // variety 1 (the pair is a range: round the range, not each number - owner)

  // Scatter and city conventions shared by the mission
  // and arena passes (Stage B naming pass, 2026-11-27:
  // names only - every value is EXACTLY what the bare
  // literal was, so the generated worlds do not change
  // by a single float).
  private const int ScatterMaxTriesMission = 600;
  private const int ScatterMaxTriesArena = 900;
  private const float ScatterBoundMission = 880f;
  private const float ScatterTreeScaleBase = 0.85f;
  private const float ScatterTreeScaleRange = 0.75f;
  private const float ScatterTreeGradeMax = 0.5f;
  private const float ScatterTreeHeightMax = 12.5f;
  private const float PineTotalHeight = 7.6f;
  private static readonly Color NightHazeColor = new(0.10f, 0.14f, 0.24f);

  // Nature scatter, tree factory and mission-base values
  // (naming pass, 2026-11-27: names only - every value is
  // EXACTLY what the bare literal was).
  private const float TerrainChunkStreamRadius = 1150f; // streamed unload distance for Ascent terrain chunks
  private const float DesertTreeMul = 0.15f;   // biome scatter multipliers
  private const float CityTreeMul = 0.30f;
  private const float ForestTreeMul = 0.61f;
  private const float ScatterTreeMinRadius = 42f;  // mission scatter keeps this far from a zone centre
  private const float TreeRadiusFactor = 0.7f;     // trunk/hit radius as a fraction of tree scale
  private const float ScatterTreeClearance = 0.6f; // extra clear radius demanded around a scattered tree
  private const int ScatterTreeBaseCount = 33; // arena scatter counts before biome multipliers
  private const float ScatterArenaTreeRadiusBase = 12f, ScatterArenaTreeRadiusRange = 68f;
  private const float TreeSeedWeightX = 131.7f, TreeSeedWeightZ = 57.3f, TreeSeedOffset = 9001f; // per-tree rng seed hash
  private const float PhotoTreeHeight = 5.9f;      // scanned-tree total height (non-pine varieties)
  private const float TrunkTopRadius = 0.16f, TrunkBottomRadius = 0.32f;
  private const int TrunkRadialSegments = 8;
  private const float BranchTopRadius = 0.045f, BranchBottomRadius = 0.085f;
  private const int BranchRadialSegments = 6;
  private const int LeafRadialSegments = 8, LeafRings = 5;
  private const float PineBranchBaseY = 1.6f, PineBranchStepY = 0.45f;
  private const float PineBranchReach = 0.95f, PineBranchRise = 0.34f;
  private const float ConeTopRadius = 0.04f, ConeSink = 0.4f;
  private const int ConeRadialSegments = 9;
  private const int ClassicBranchCount = 5, BroadleafBranchCount = 6;
  private const float ClassicReach = 1.55f, BroadleafReach = 1.9f;
  private const float BranchAngleJitter = 0.3f;
  private const float BranchReachFactorMin = 0.8f, BranchReachFactorMax = 1.1f;
  private const float BranchBaseFractionMin = 0.62f, BranchBaseFractionMax = 0.85f;
  private const float BranchRiseMin = 0.8f, BranchRiseMax = 1.5f;
  private const float LeafTipLift = 0.35f;
  private const float LeafBlobRadiusMin = 0.85f, LeafBlobRadiusMax = 1.25f;
  private const float LeafSquashMin = 0.72f, LeafSquashMax = 0.9f;
  private const float TreeCanopyExtra = 2.9f;      // classic/broadleaf height over the trunk (NOT BuildingFloorStep - different meaning, same value)
  private const float TreeFadeEnd = 1000f, TreeFadeMargin = 200f;
  private const float CanopyRadiusFactor = 2.0f;
  private const float CanopyBaseFraction = 0.38f, CanopyHeightFraction = 0.62f;
  private const float TreeHp = 15f;
  private void AddTreeV(Vector3 pos, int variety, float scale, float tint)
  {
    pos.Y = Main.HeightAt(pos.X, pos.Z);
    var tree = new Node3D { Position = pos, Scale = Vector3.One * scale };
    var rng = new RandomNumberGenerator
    { Seed = (ulong)(pos.X * TreeSeedWeightX + pos.Z * TreeSeedWeightZ + TreeSeedOffset) };
    var trunkMat = new StandardMaterial3D { AlbedoColor = TrunkColor, Roughness = TrunkRoughness };
    var leafMats = new[]
    {
            new StandardMaterial3D { AlbedoColor = new Color(CrownColorA.R + tint * CrownTintWeightA, CrownColorA.G, CrownColorA.B),
              Roughness = CrownRoughness },
            new StandardMaterial3D { AlbedoColor = new Color(CrownColorB.R + tint * CrownTintWeightB, CrownColorB.G, CrownColorB.B),
              Roughness = CrownRoughness },
            new StandardMaterial3D { AlbedoColor = new Color(CrownColorC.R + tint * CrownTintWeightC, CrownColorC.G, CrownColorC.B),
              Roughness = CrownRoughness }
        };
    float totalH;
    if (this._photo || WorldConfig.Photoreal)
    {
      // Photoreal probe: a scanned tree model replaces the
      // procedural parts; cylinders + registration below are
      // unchanged, so the tree collides and burns as before.
      // Photoreal contracts share the treatment
      // (owner, 2026-11-20, consolidated on Babylon).
      PhotoEnv.AddTreeModel(tree, variety, rng);
      totalH = variety == 1 ? PineTotalHeight : PhotoTreeHeight;
    }
    else
    {
      // Tapered trunk, common to all varieties.
      float trunkH = variety == 1 ? TrunkHeightTall : TrunkHeightLow;
      var trunk = new MeshInstance3D
      {
        Mesh = new CylinderMesh { TopRadius = TrunkTopRadius, BottomRadius = TrunkBottomRadius, Height = trunkH, RadialSegments = TrunkRadialSegments },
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
          var from = new Vector3(0f, PineBranchBaseY + i * PineBranchStepY, 0f);
          tree.AddChild(Branch(from,
              from + new Vector3(Mathf.Cos(a) * PineBranchReach, PineBranchRise, Mathf.Sin(a) * PineBranchReach), trunkMat));
        }
        foreach (var (ty, tr, th) in PineTiers)
        {
          var cone = new MeshInstance3D
          {
            Mesh = new CylinderMesh { TopRadius = ConeTopRadius, BottomRadius = tr, Height = th, RadialSegments = ConeRadialSegments },
            MaterialOverride = coneMat,
            Position = new Vector3(0f, ty + th / 2f - ConeSink, 0f)
          };
          tree.AddChild(cone);
        }
        totalH = PineTotalHeight;
      }
      else
      {
        // Classic / broadleaf: 5-6 branches fanning up and out of the
        // trunk top, a leaf cluster at each branch tip, plus two
        // clusters crowning the center.
        int branches = variety == 2 ? BroadleafBranchCount : ClassicBranchCount;
        float reach = variety == 2 ? BroadleafReach : ClassicReach;
        var tips = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i < branches; i++)
        {
          float a = i * Mathf.Tau / branches + rng.RandfRange(-BranchAngleJitter, BranchAngleJitter);
          float rr = reach * rng.RandfRange(BranchReachFactorMin, BranchReachFactorMax);
          var from = new Vector3(0f, trunkH * rng.RandfRange(BranchBaseFractionMin, BranchBaseFractionMax), 0f);
          var to = new Vector3(Mathf.Cos(a) * rr, trunkH + rng.RandfRange(BranchRiseMin, BranchRiseMax), Mathf.Sin(a) * rr);
          tree.AddChild(Branch(from, to, trunkMat));
          tips.Add(to);
        }
        foreach (var tip in tips)
        {
          tree.AddChild(LeafBlob(tip + new Vector3(0f, LeafTipLift, 0f),
                    rng.RandfRange(LeafBlobRadiusMin, LeafBlobRadiusMax), new Vector3(1f, rng.RandfRange(LeafSquashMin, LeafSquashMax), 1f),
                    leafMats[rng.RandiRange(0, 2)]));
        }

        tree.AddChild(LeafBlob(new Vector3(0f, trunkH + 1.35f, 0f), 1.35f,
                new Vector3(1f, 0.8f, 1f), leafMats[rng.RandiRange(0, 2)]));
        tree.AddChild(LeafBlob(new Vector3(0.5f, trunkH + 0.9f, -0.4f), 1.0f,
            new Vector3(1f, 0.75f, 1f), leafMats[rng.RandiRange(0, 2)]));
        totalH = trunkH + TreeCanopyExtra;
      }
    }
    this._map.AddChild(tree);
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
  private const float GradeStep = 0.7f;

  private static float TerrainGrade(float x, float z)
  {
    float gx = (Main.HeightAt(x + GradeStep, z) - Main.HeightAt(x - GradeStep, z)) / (2f * GradeStep);
    float gz = (Main.HeightAt(x, z + GradeStep) - Main.HeightAt(x, z - GradeStep)) / (2f * GradeStep);
    return Mathf.Sqrt(gx * gx + gz * gz);
  }

  // Seeded nature scatter: ~33 more trees (40 total) and 25
  // rocks. Placement respects the test choreography:
  // duel/weapons/breakable lanes and every spawn/teleport pad
  // stay clear, props keep spacing, trees stay off steep/high
  // ground.
  private void ScatterNature()
  {
    if (WorldConfig.IsMission) { this.ScatterNatureMission(); return; }
    var rng = new System.Random(ScatterSeed);
    var treeMul = WorldConfig.Biome switch
    {
      WorldConfig.BiomeKind.Desert => DesertTreeMul,
      WorldConfig.BiomeKind.City => CityTreeMul,
      // Forest thinned (owner, 2026-11-14: "too dense"):
      // 33 trees / 25 rocks in a 260u disc put a
      // shot-blocking crown on every line of fire.
      WorldConfig.BiomeKind.Forest => ForestTreeMul,
      _ => 1f
    };
    int treeTarget = (int)(ScatterTreeBaseCount * treeMul);
    int trees = 0, tries = 0;
    while (trees < treeTarget && tries++ < ScatterMaxTriesArena)
    {
      float ang = (float)rng.NextDouble() * Mathf.Tau;
      float rad = ScatterArenaTreeRadiusBase + ScatterArenaTreeRadiusRange * Mathf.Sqrt((float)rng.NextDouble());
      var p = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
      float sc = ScatterTreeScaleBase + (float)rng.NextDouble() * ScatterTreeScaleRange;
      if (!ScatterFree(p, TreeRadiusFactor * sc + ScatterTreeClearance))
      {
        continue;
      }

      if (TerrainGrade(p.X, p.Y) > ScatterTreeGradeMax)
      {
        continue;
      }

      if (Main.HeightAt(p.X, p.Y) > ScatterTreeHeightMax)
      {
        continue;
      }

      this.AddTreeV(new Vector3(p.X, 0f, p.Y), rng.Next(3), sc, (float)rng.NextDouble());
      trees++;
    }
    Dbg.Print($"DUEL scatter trees+={trees}");
  }

  private const float FlyoverHeight = 12f;         // jump height at which riders pass over each other
  private const float SteeringBrakeMargin = 0.5f;  // extra separation the steering brake demands
  private const float SteeringBrakeDot = 0.3f;     // heading alignment above which a rider ahead brakes steering
  private const float StompMaxJumpHeight = 3f;     // above this a rider flies over the canopy instead of stomping
  private const float StompReachMargin = 0.9f;
  private const float StompSmokeSeconds = 0.8f;    // stomped trees take the fast evaporation path
  private const float StompShake = 0.18f;
  private const float PropHitReach = 0.35f;          // hit attribution slack around a prop cylinder
  private const float PropHitBandMargin = 0.6f;      // hit attribution slack above/below a prop cylinder
  private const float HitSmokeSeconds = 1.0f;        // shot trees smoke out over this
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
  private readonly System.Collections.Generic.List<RiderWalker> _fieldRiders = new();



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
    ApplyVisibilityRange(tree, TreeFadeEnd, TreeFadeMargin);
    float r = TreeRadiusFactor * scale;
    // Owner's rule: trees do NOT block movement - a rider that walks
    // into one stomps it flat (see StompCheck). Nothing keeps
    // movement circles any more (the buildings and rocks are
    // gone). The hit cylinder stays, so trees still block
    // shots and can be shot/burned.
    var treeCyl = new HitModel.PropCyl { P = new Vector2(pos.X, pos.Z), R = r, BaseY = pos.Y, Height = totalH * scale };
    this._hit.Props.Add(treeCyl);
    // The canopy is a collider too (owner, three reports): the
    // visible crown spans ~+-2u (branches + leaf blobs) but only
    // the 0.7u trunk collided, so shots through the leaves -
    // aimed at the tree's visible center - passed through
    // nothing. A tree now collides as it looks.
    var canopyCyl = new HitModel.PropCyl
    {
      P = new Vector2(pos.X, pos.Z),
      R = CanopyRadiusFactor * scale,
      BaseY = pos.Y + totalH * scale * CanopyBaseFraction,
      Height = totalH * scale * CanopyHeightFraction
    };
    this._hit.Props.Add(canopyCyl);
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
    this._destructibles.Add(td);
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
