using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: firing, projectiles, damage and part consequences.
// (Aiming - the aim ray and reticle - lives in Combat/Titans.Aiming.cs;
// this file is part of the Combat folder: everything that aims or shoots.)
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void LaunchRocket(Vector3 aimPoint, bool left, WeaponDef def, float damage, RiderWalker lockTarget = null)
  {
    this.RocketsLaunched++;
    var muzzle = this.PodMuzzle(left);
    var toAim = aimPoint - muzzle;
    // The pack reaches its own Range and no further: a
    // farther aim point solves onto the max-range point on
    // the same line (the salvo falls short, honestly).
    if (toAim.Length() > def.Range)
    {
      toAim = toAim.Normalized() * def.Range;
    }
    // The lob is solved for the TRUE aim point at any range -
    // what is capped now is the TIME OF FLIGHT, not the range.
    // History: round 7 capped the solved range at 75u because
    // solving for a 200u hillside point mortared the rockets
    // vertically (the up-compensation grows with the solved
    // tof). But the range cap silently broke every longer
    // shot: measured by --lrm-probe (2026-10-31), a 110u shot
    // from the mesa landed 16/16 rockets on terrain, on
    // average 12u short and 9u BELOW the aim point - the
    // owner's "rockets land lower than the cursor from the
    // hill". Capping tof bounds the lob AND the flight time
    // (long shots simply fly faster past ~79u), and the solve
    // stays exact: the rocket passes through the aim point.
    (float baseSpeed, float grav, float tofMax) = (def.RocketBaseSpeed, def.RocketGravity, def.RocketTofMax);
    // Axis-converged solve (owner's Atlantis lip, 2026-11-13):
    // the crosshair is CAMERA truth, but the pod hangs below
    // and behind that line, so a salvo solved from the pod
    // flies the pod's shallower line and clips terrace lips
    // the crosshair clears by metres. The arc is therefore
    // solved from a VIRTUAL MUZZLE - the pod's projection onto
    // the aim axis - and the rocket, still spawned at the pod,
    // opens with guidance (Projectile.Step) that bends it onto
    // that arc within the first fraction of a second; after
    // that it flies the exact solution and passes through the
    // aim point as before. Engages only when the pod sits
    // meaningfully off the axis and the target is well past
    // the rider; close shots and on-axis pods keep the plain
    // pod solve (solveFrom == muzzle, identical numbers).
    var axisOrigin = (this.CamMode == CamMode.Chase && this.Cam != null) ? this.Cam.GlobalPosition : this.AimFrom;
    var axisDir = this.AimDir;
    Vector3 solveFrom = muzzle;
    bool guided = false;
    if (axisDir.LengthSquared() > MinAxisLengthSq)
    {
      float tPod = (muzzle - axisOrigin).Dot(axisDir);
      float tAim = (muzzle + toAim - axisOrigin).Dot(axisDir);
      var onAxis = axisOrigin + axisDir * tPod;
      if ((muzzle - onAxis).Length() > GuidanceOffAxisMin && tAim > tPod + GuidanceMinRange)
      {
        solveFrom = onAxis;
        guided = true;
      }
    }
    // The solve is the Core fire model (step 3, phase 3b):
    // time of flight capped, the arc exact through the aim
    // point (see Ballistics in Titans.Core).
    var arc = Ballistics.Solve(CoreVec.ToCore(solveFrom), CoreVec.ToCore(muzzle + toAim), baseSpeed, grav, tofMax, 1f);
    float tof = arc.TimeOfFlight;
    // Per-pack dispersion (owner, 2026-11-23 + 2026-11-25):
    // both packs converge on the reticle - spread 0, every
    // rocket flies the exact solve - strictly inside its
    // Range (the clamp above).
    var toSolve = (muzzle + toAim) - solveFrom;
    var vel = def.RocketSpread > 0f
      ? CoreVec.ToGodot(arc.VelocityAlong(CoreVec.ToCore(this.ApplyInaccuracy(toSolve.Normalized(), def.RocketSpread))))
      : CoreVec.ToGodot(arc.Velocity);
    var proj = this.SpawnProjectile(muzzle, vel, grav, damage, def.Splash, Roles.Player, rocket: true, def.Type, weaponWeight: def.PerRocketWeight);
    this.Player.Recoil(); // torso pullback on the launch (owner, 2026-12-10)
    if (guided)
    {
      proj.GuideActive = true;
      proj.GuideOrigin = solveFrom;
      proj.GuideStart = muzzle;
      // Converge AT the reticle, not out of the tubes
      // (owner, 2026-11-23) and not halfway there
      // (owner, 2026-12-10): the blend used to finish in
      // 0.55 s, so the salvo merged into a single file
      // almost at the muzzle and flew most of the way as
      // one dotted line; the 80% window that replaced it
      // still merged the pods onto the one solved arc
      // with a fifth of the flight to go. The blend now
      // runs the whole flight - the rockets ride their
      // own offset paths and meet only at the aim point
      // (the blend completes on arrival).
      proj.GuideDur = Guidance.InitialDuration(tof);
      proj.GuideVel0 = vel;
      proj.GuideTime = 0f;
    }
    // LRM lock (owner, 2026-11-25): the salvo was fired
    // with the reticle on an enemy - the rockets home on
    // THAT rider, re-solving at his live chest (the
    // Projectile.Step GuideTrack branch), instead of the
    // fixed point. An unguided launch gets the guidance
    // frame switched on with the pod's own solve, so the
    // re-solve has an arc to steer. If the target dies
    // mid-flight the tracking stops and the salvo
    // finishes at his last position.
    if (lockTarget != null && def.Id == WeaponId.Lrm)
    {
      if (!guided)
      {
        proj.GuideActive = true;
        proj.GuideOrigin = muzzle;
        proj.GuideStart = muzzle;
        proj.GuideVel0 = vel;
        proj.GuideTime = 0f;
        proj.GuideDur = Guidance.InitialDuration(tof);
      }
      proj.GuideEnd = muzzle + toAim;
      proj.GuideBaseSpeed = baseSpeed;
      proj.GuideTofMax = tofMax;
      var lt = lockTarget;
      proj.GuideTrack = () => this.WalkerAlive(lt) ? lt.RootPos + Vector3.Up * (lt.Height * LockTrackHeightFraction) : (Vector3?)null;
      Dbg.Print($"LRM LOCK on rider at {lt.RootPos}");
    }
    this.SpawnFlash(muzzle, GameTheme.Weapons.RocketColor, GameTheme.Weapons.MuzzleFlashSize, GameTheme.Weapons.MuzzleFlashLife);
  }

  private void OnRocketStep(Projectile p)
  {
    if (this.LastPuff.TryGetValue(p, out var last) && last.DistanceSquaredTo(p.GlobalPosition) < GameTheme.Weapons.PuffSpacingSq)
    {
      return;
    }

    this.LastPuff[p] = p.GlobalPosition;
    var puff = WeaponFx.MakeTrailPuff(p.GlobalPosition);
    this.AddChild(puff);
    this.Puffs.Add((puff, GameTheme.Weapons.PuffLife));
  }

  private void ExplodeSplash(HitModel.Result hit, Projectile p)
  {
    RiderWalker direct = null;
    if (hit.Target == Roles.Player) { direct = this.Player; }
    else if (hit.Target == Roles.Foe && this.Foe0 != null) { direct = this.Foe0.Walker; }
    else if (hit.Target == Roles.Enemy) { direct = this.Enemy; }
    else { direct = this.AllyByRole(hit.Target)?.Walker; }
    if (direct != null)
    {
      this.ApplyDamage(direct, p.Damage, hit, p.OwnerId, HitKinds.Rocket, p.Type);
    }

    var roster = new List<(RiderWalker, string)> { (this.Player, Roles.Player), (this.Enemy, Roles.Enemy) };
    if (this.Foe0 != null)
    {
      roster.Add((this.Foe0.Walker, Roles.Foe));
    }

    foreach (var a in this.Allies)
    {
      roster.Add((a.Walker, a.Role));
    }

    foreach (var (w, id) in roster)
    {
      if (w == direct)
      {
        continue;
      }

      float d = this.Hit.DistanceToRiderSurface(hit.Point, id);
      if (d < p.SplashRadius)
      {
        var splashHit = hit;
        splashHit.Target = id;
        splashHit.Zone = HitZone.Splash;
        this.ApplyDamage(w, p.Damage * (1f - d / p.SplashRadius), splashHit, p.OwnerId, HitKinds.Rocket, p.Type);
      }
    }
  }

  private Projectile SpawnProjectile(Vector3 pos, Vector3 vel, float gravity, float dmg,
      float splash, string owner, bool rocket, WeaponSlotType type, float weaponWeight = 0f)
  {
    var p = new Projectile
    {
      Vel = vel,
      Gravity = gravity,
      Damage = dmg,
      SplashRadius = splash,
      OwnerId = owner,
      WeaponWeight = weaponWeight,
      Type = type
    };
    var vis = rocket ? WeaponFx.MakeRocket() : WeaponFx.MakeTracer();
    vis.Scale = Vector3.One * GameTheme.Weapons.ProjectileScale; // owner: projectiles slightly larger, one scale for both kinds (2026-11-25)
    p.AddChild(vis);
    this.AddChild(p);
    p.GlobalPosition = pos;
    if (vel.LengthSquared() > GameTheme.Weapons.MinOrientSpeedSq)
    {
      p.LookAt(pos + vel, Vector3.Up);
    }

    p.OnHit = this.OnProjectileHit;
    if (rocket)
    {
      p.OnStep = this.OnRocketStep;
    }

    this.Shots.Add(p);
    return p;
  }

  private void OnProjectileHit(HitModel.Result hit, Projectile p)
  {
    Dbg.Print($"WPN PROJ owner={p.OwnerId} hit={hit.Target} zone={hit.Zone} part={hit.Part} t={hit.T:F1} point={hit.Point}");
    if (this.LrmProbe)
    {
      this.LrmImpacts.Add((hit.Target, hit.Point));
    }

    if (p.SplashRadius > 0f)
    {
      this.SpawnExplosionFx(hit.Point); // rockets: mini-explosion
      // No SpawnFlash here (owner, 2026-12-10): the rocket
      // impact flash sphere was the third solid disc in the
      // missile explosion - 46c4d69 removed the two inside
      // SpawnExplosionFx but missed this one at the same
      // point (SplashFlashColor, radius 1.5). The fireballs
      // carry the explosion on their own now, with the
      // sparks, burst and light below.
      this.SpawnImpactLight(hit.Point, GameTheme.Weapons.RocketColor, GameTheme.Weapons.SplashLightIntensity, GameTheme.Weapons.RocketImpactLightRange,
        GameTheme.Weapons.RocketImpactLightLife);
      this.SpawnBurst(hit.Point, FireParticleMat, GameTheme.Weapons.RocketImpactBurstCount, GameTheme.Weapons.RocketImpactBurstLife,
        GameTheme.Weapons.RocketImpactBurstVelMin, GameTheme.Weapons.RocketImpactBurstVelMax,
        new Vector3(0f, GameTheme.Weapons.RocketImpactBurstGravityY, 0f), GameTheme.Weapons.RocketImpactBurstMeshRadius,
          GameTheme.Weapons.RocketImpactBurstScaleMin, GameTheme.Weapons.RocketImpactBurstScaleMax);
      this.ExplodeSplash(hit, p);
      if (hit.Target == Roles.Prop)
      {
        this.DamageProp(hit.Point);
      }

      return;
    }
    this.SpawnExplosionFx(hit.Point, GameTheme.Weapons.ImpactExplosionScale); // cannon: the missile explosion at half size, not a flash sphere
    this.FxBooms--; // a cannon impact is not a rocket hit; keep the counters honest
    this.SpawnSparks(hit.Point, GameTheme.Weapons.CannonSparkColor, GameTheme.Weapons.CannonImpactSparkCount, GameTheme.Weapons.CannonImpactSparkSpeed);
    this.FxSparkBursts--; // cannon impact sparks are not a laser burst
    this.SpawnBurst(hit.Point, FireParticleMat, GameTheme.Weapons.CannonImpactBurstCount, GameTheme.Weapons.CannonImpactBurstLife,
      GameTheme.Weapons.CannonImpactBurstVelMin, GameTheme.Weapons.CannonImpactBurstVelMax,
      new Vector3(0f, GameTheme.Weapons.CannonImpactBurstGravityY, 0f), GameTheme.Weapons.CannonImpactBurstMeshRadius,
        GameTheme.Weapons.CannonImpactBurstScaleMin, GameTheme.Weapons.CannonImpactBurstScaleMax);
    this.SpawnImpactLight(hit.Point, GameTheme.Weapons.CannonLightColor, GameTheme.Weapons.CannonImpactLightEnergy,
      GameTheme.Weapons.CannonImpactLightRange, GameTheme.Weapons.CannonImpactLightLife);
    if (hit.Target == Roles.Prop)
    {
      this.DamageProp(hit.Point);
    }

    string kind = p.WeaponWeight >= HeavyKindWeight ? HitKinds.Cannon : HitKinds.Mg;
    if (hit.Target == Roles.Player)
    {
      this.ApplyDamage(this.Player, p.Damage, hit, p.OwnerId, kind, p.Type);
    }
    else if (hit.Target == Roles.Enemy)
    {
      this.ApplyDamage(this.Enemy, p.Damage, hit, p.OwnerId, kind, p.Type);
    }
    else if (hit.Target == Roles.Foe && this.Foe0 != null)
    {
      this.ApplyDamage(this.Foe0.Walker, p.Damage, hit, p.OwnerId, kind, p.Type);
    }
    else if (this.AllyByRole(hit.Target) is { } pa)
    {
      this.ApplyDamage(pa.Walker, p.Damage, hit, p.OwnerId, kind, p.Type);
    }
  }


}
