using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: terrain, props, destructibles, debris chunks, collisions.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private Destructible PropAt(Vector3 point, float extraReach = 0f)
  {
    // Attribution by the destructible's OWN hit cylinders: a hit
    // point belongs to a prop when it lands on (or within reach
    // of) one of its cylinders, in that cylinder's height band.
    // (Center-distance attribution broke twice - the laser's
    // inflated entry point, then the tree canopy's edge.)
    Destructible best = null;
    float bestD = float.MaxValue;
    foreach (var d in this._destructibles)
    {
      if (d.State != DestrState.Intact)
      {
        continue;
      }

      foreach (var c in d.Cyls)
      {
        float dxz = new Vector2(point.X - c.P.X, point.Z - c.P.Y).Length();
        float over = dxz - c.R;
        if (over > PropHitReach + extraReach)
        {
          continue;
        }

        if (point.Y < c.BaseY - PropHitBandMargin || point.Y > c.BaseY + c.Height + PropHitBandMargin)
        {
          continue;
        }

        if (over < bestD) { bestD = over; best = d; }
      }
    }
    return best;
  }

  private void DamageProp(Vector3 point, float extraReach = 0f)
  {
    var d = this.PropAt(point, extraReach);
    if (d == null)
    {
      return;
    }

    if (d.Kind == DestrKind.Tree) { this.DestroyTree(d, HitSmokeSeconds); }
  }

  private void RemovePropColliders(Destructible d)
  {
    foreach (var c in d.Cyls)
    {
      this._hit.Props.Remove(c);
    }
  }

  // Destruction FX recipes (naming pass, 2026-11-27:
  // names only, exact values) - the tree-death bursts,
  // flashes, lights and chunks.
  private static readonly Vector3 FireBurstGravity = new(0f, -6f, 0f); // shared by the collapse and tree fire bursts
  private const float TreeBurstHeightFraction = 0.7f;
  private static readonly Color TreeFlashColor = new(1f, 0.5f, 0.16f);
  private const float TreeFlashRadius = 1.1f, TreeFlashLife = 0.24f;
  private static readonly Color TreeSparkColor = new(1f, 0.6f, 0.22f);
  private const int TreeSparkCount = 9;
  private const float TreeSparkSpeed = 4.4f;
  private static readonly Color TreeLightColor = new(1f, 0.55f, 0.2f);
  private const float TreeLightEnergy = 2.6f, TreeLightRange = 11f, TreeLightLife = 0.55f;
  private const int SplinterCount = 5;
  private const float SplinterSizeMin = 0.45f, SplinterSizeMax = 0.95f;
  private const float SplinterUpMin = 2.5f, SplinterUpMax = 5f;
  private const int TreeFireCount = 48;
  private const float TreeFireLifetime = 1.25f;
  private const float TreeFireVelMin = 4f, TreeFireVelMax = 8.5f;
  private const float TreeFireMeshRadius = 0.22f;
  private const float TreeFireScaleMin = 0.9f, TreeFireScaleMax = 1.9f;
  private const float TreeBurnSeconds = 5f, TreeBurnEmitterHeight = 0.5f;
  private const int TreePuffCount = 3;
  private const float TreePuffBaseHeight = 0.8f, TreePuffStepHeight = 0.9f, TreePuffLife = 0.8f;
  private const float TreeSmokeMinScale = 0.15f, TreeSmokeScaleRange = 0.85f;
  private const float TreeSmokePuffInterval = 0.2f;
  private const float TreeSmokePuffBase = 1f, TreeSmokePuffHeightFraction = 0.4f;
  private const float TreeSmokePuffSizeMin = 6f, TreeSmokePuffSizeMax = 9f, TreeSmokePuffLife = 1.3f;
  // The pine's cone tiers (base height, radius, height) -
  // the tree builder's own recipe, shared by every map
  // that scatters pines (owner, 2026-11-27: named table).
  private static readonly (float Y, float R, float H)[] PineTiers = { (3.1f, 1.8f, 3.0f), (4.6f, 1.35f, 2.6f), (5.9f, 0.9f, 2.2f) };

  private const float TreeSmokeFlashInterval = 0.34f;
  private const float TreeSmokeFlashBase = 0.8f, TreeSmokeFlashHeightFraction = 0.3f;
  private static readonly Color TreeSmokeFlashColor = new(1f, 0.5f, 0.15f);
  private const float TreeSmokeFlashRadius = 0.9f, TreeSmokeFlashLife = 0.22f;

  private void DestroyTree(Destructible d, float smokeLen)
  {
    if (d.State != DestrState.Intact)
    {
      return;
    }

    d.State = DestrState.SmokingOut;
    d.PhaseLen = smokeLen;
    d.Timer = smokeLen;
    this.RemovePropColliders(d);
    var top = d.Center + Vector3.Up * d.Height * TreeBurstHeightFraction;
    // Destruction FX (round 7): a fire flash, an ember burst and
    // wooden splinters that scatter and settle - a hit tree goes
    // out with a burst of sparks, then smokes out.
    this._envFxEvents++;
    this.SpawnFlash(top, TreeFlashColor, TreeFlashRadius, TreeFlashLife);
    this.SpawnSparks(top, TreeSparkColor, TreeSparkCount, TreeSparkSpeed);
    this._fxSparkBursts--; // tree embers are not a laser burst; keep the counters honest
    this.SpawnImpactLight(top, TreeLightColor, TreeLightEnergy, TreeLightRange, TreeLightLife);
    this.PlaySfx(this._sfxTree, d.Center, 0f);
    this.SpawnChunks(top, SplinterCount, SplinterSizeMin, SplinterSizeMax, SplinterMat, SplinterUpMin, SplinterUpMax);
    this.SpawnBurst(top, FireParticleMat, TreeFireCount, TreeFireLifetime, TreeFireVelMin, TreeFireVelMax, FireBurstGravity, TreeFireMeshRadius,
      TreeFireScaleMin, TreeFireScaleMax);
    this.SpawnBurnEmitter(d.Center + Vector3.Up * TreeBurnEmitterHeight, TreeBurnSeconds);
    for (int i = 0; i < TreePuffCount; i++)
    {
      var puff = WeaponFx.MakeTrailPuff(d.Center + Vector3.Up * (TreePuffBaseHeight + i * TreePuffStepHeight));
      this.AddChild(puff);
      this._puffs.Add((puff, TreePuffLife));
    }
    Dbg.Print($"ENV tree at ({d.Center.X:F0},{d.Center.Z:F0}) DESTROYED");
  }

  private void UpdateDestructibles(float dt)
  {
    foreach (var d in this._destructibles)
    {
      if (d.State == DestrState.SmokingOut) // tree destroyed: smoking out
      {
        d.Timer -= dt;
        float u = Mathf.Clamp(d.Timer / d.PhaseLen, 0f, 1f);
        d.Node.Scale = Vector3.One * d.StartScale * (TreeSmokeMinScale + TreeSmokeScaleRange * u);
        d.PuffAcc += dt;
        if (d.PuffAcc > TreeSmokePuffInterval)
        {
          d.PuffAcc = 0f;
          var puff = WeaponFx.MakeTrailPuff(d.Center + Vector3.Up * (TreeSmokePuffBase + d.Height * TreeSmokePuffHeightFraction * u));
          puff.Scale = Vector3.One * this._fxRng.RandfRange(TreeSmokePuffSizeMin, TreeSmokePuffSizeMax);
          this.AddChild(puff);
          this._puffs.Add((puff, TreeSmokePuffLife));
        }
        d.FxAcc += dt;
        if (d.FxAcc > TreeSmokeFlashInterval)
        {
          d.FxAcc = 0f;
          this.SpawnFlash(d.Center + Vector3.Up * (TreeSmokeFlashBase + d.Height * TreeSmokeFlashHeightFraction * u),
                        TreeSmokeFlashColor, TreeSmokeFlashRadius, TreeSmokeFlashLife); // the fire still burning as it smokes out
        }
        if (d.Timer <= 0f)
        {
          d.State = DestrState.Gone;
          this.RemovePropColliders(d);
          d.Node.QueueFree();
          Dbg.Print($"ENV tree at ({d.Center.X:F0},{d.Center.Z:F0}) GONE");
        }
      }
    }
  }

  // A map's painted sky (owner: supplied images on City maps,
  // the darker/colder ones). WorldConfig.SkyTex names an
  // equirect texture; it replaces the procedural sky, and the
  // light follows the painting: a dim blue "sun" (moonlight
  // energy), sky-sourced ambient off the panorama itself, and
  // dark blue haze so the city sits IN the night instead of
  // under it. No SkyTex = the standing day setup, untouched.

}
