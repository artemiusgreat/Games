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
    foreach (var d in this.Destructibles)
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

    if (d.Kind == DestrKind.Tree) { this.DestroyTree(d, GameTheme.World.HitSmokeSeconds); }
  }

  private void RemovePropColliders(Destructible d)
  {
    foreach (var c in d.Cyls)
    {
      this.Hit.Props.Remove(c);
    }
  }

  // Destruction FX recipes (naming pass, 2026-11-27:
  // names only, exact values) - the tree-death bursts,
  // flashes, lights and chunks.
  private static readonly Vector3 FireBurstGravity = new(0f, -6f, 0f); // shared by the collapse and tree fire bursts
  // The pine's cone tiers (base height, radius, height) -
  // the tree builder's own recipe, shared by every map
  // that scatters pines (owner, 2026-11-27: named table).
  private static readonly (float Y, float R, float H)[] PineTiers = { (3.1f, 1.8f, 3.0f), (4.6f, 1.35f, 2.6f), (5.9f, 0.9f, 2.2f) };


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
    var top = d.Center + Vector3.Up * d.Height * GameTheme.World.TreeBurstHeightFraction;
    // Destruction FX (round 7): a fire flash, an ember burst and
    // wooden splinters that scatter and settle - a hit tree goes
    // out with a burst of sparks, then smokes out.
    this.EnvFxEvents++;
    this.SpawnFlash(top, GameTheme.World.TreeFlashColor, GameTheme.World.TreeFlashRadius, GameTheme.World.TreeFlashLife);
    this.SpawnSparks(top, GameTheme.World.TreeSparkColor, GameTheme.World.TreeSparkCount, GameTheme.World.TreeSparkSpeed);
    this.FxSparkBursts--; // tree embers are not a laser burst; keep the counters honest
    this.SpawnImpactLight(top, GameTheme.World.TreeLightColor, GameTheme.World.TreeLightEnergy, GameTheme.World.TreeLightRange, GameTheme.World.TreeLightLife);
    this.PlaySfx(this.SfxTree, d.Center, 0f);
    this.SpawnChunks(top, GameTheme.World.SplinterCount, GameTheme.World.SplinterSizeMin, GameTheme.World.SplinterSizeMax, SplinterMat,
      GameTheme.World.SplinterUpMin, GameTheme.World.SplinterUpMax);
    this.SpawnBurst(top, FireParticleMat, GameTheme.World.TreeFireCount, GameTheme.World.TreeFireLifetime, GameTheme.World.TreeFireVelMin,
      GameTheme.World.TreeFireVelMax, FireBurstGravity, GameTheme.World.TreeFireMeshRadius,
      GameTheme.World.TreeFireScaleMin, GameTheme.World.TreeFireScaleMax);
    this.SpawnBurnEmitter(d.Center + Vector3.Up * GameTheme.World.TreeBurnEmitterHeight, GameTheme.World.TreeBurnSeconds);
    for (int i = 0; i < GameTheme.World.TreePuffCount; i++)
    {
      var puff = WeaponFx.MakeTrailPuff(d.Center + Vector3.Up * (GameTheme.World.TreePuffBaseHeight + i * GameTheme.World.TreePuffStepHeight));
      this.AddChild(puff);
      this.Puffs.Add((puff, GameTheme.World.TreePuffLife));
    }
    Dbg.Print($"ENV tree at ({d.Center.X:F0},{d.Center.Z:F0}) DESTROYED");
  }

  private void UpdateDestructibles(float dt)
  {
    foreach (var d in this.Destructibles)
    {
      if (d.State == DestrState.SmokingOut) // tree destroyed: smoking out
      {
        d.Timer -= dt;
        float u = Mathf.Clamp(d.Timer / d.PhaseLen, 0f, 1f);
        d.Node.Scale = Vector3.One * d.StartScale * (GameTheme.World.TreeSmokeMinScale + GameTheme.World.TreeSmokeScaleRange * u);
        d.PuffAcc += dt;
        if (d.PuffAcc > GameTheme.World.TreeSmokePuffInterval)
        {
          d.PuffAcc = 0f;
          var puff = WeaponFx.MakeTrailPuff(d.Center + Vector3.Up * (GameTheme.World.TreeSmokePuffBase
            + d.Height * GameTheme.World.TreeSmokePuffHeightFraction * u));
          puff.Scale = Vector3.One * this.FxRng.RandfRange(GameTheme.World.TreeSmokePuffSizeMin, GameTheme.World.TreeSmokePuffSizeMax);
          this.AddChild(puff);
          this.Puffs.Add((puff, GameTheme.World.TreeSmokePuffLife));
        }
        d.FxAcc += dt;
        if (d.FxAcc > GameTheme.World.TreeSmokeFlashInterval)
        {
          d.FxAcc = 0f;
          this.SpawnFlash(d.Center + Vector3.Up * (GameTheme.World.TreeSmokeFlashBase + d.Height * GameTheme.World.TreeSmokeFlashHeightFraction * u),
                        GameTheme.World.TreeSmokeFlashColor, GameTheme.World.TreeSmokeFlashRadius,
                          GameTheme.World.TreeSmokeFlashLife); // the fire still burning as it smokes out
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
