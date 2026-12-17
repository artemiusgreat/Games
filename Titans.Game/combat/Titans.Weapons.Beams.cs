using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Titans.Definitions;

namespace Titans;

// Titans module: firing, projectiles, damage and part consequences.
// (Aiming - the aim ray and reticle - lives in Combat/Titans.Aiming.cs;
// this file is part of the Combat folder: everything that aims or shoots.)
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void SpawnBeam(Vector3 a, Vector3 b, Color col, float width, float life, PartId slot)
  {
    // A point-blank hit (the muzzle inside the surface it
    // struck) leaves no beam to draw: MakeBeam's orientation
    // math throws on a zero-length direction, and the throw
    // aborted the whole volley mid-loop (found by the
    // weapons suite's far-target step, 2026-11-27). The
    // impact FX still fire; only the beam quad is skipped.
    if (a.DistanceSquaredTo(b) < GameTheme.Weapons.BeamMinDrawLength * GameTheme.Weapons.BeamMinDrawLength)
    {
      return;
    }

    this.BeamsSpawned++;
    // Halo only (owner, 2026-12-10): the bright core ray
    // is gone - the beam is one soft glow, no solid
    // centre line. The strip faces the camera around its
    // axis (owner, 2026-12-11: no sharp tape edges).
    var camPos = this.Cam != null ? this.Cam.GlobalPosition : a + Vector3.Up;
    var beam = WeaponFx.MakeBeam(a, b, new Color(col.R, col.G, col.B, GameTheme.Weapons.BeamGlowAlpha),
        width * GameTheme.Weapons.BeamGlowWidthScale, camPos);
    this.AddChild(beam);
    this.LiveBeams.Add((beam, slot, b, width * GameTheme.Weapons.BeamGlowWidthScale, life, 0));
  }

  // The muzzle a tracked beam/flash rides: pod slots read
  // the pod muzzle, every other slot its hardpoint.
  private Vector3 TrackedMuzzle(PartId slot) => slot switch
  {
    PartId.PodL => this.PodMuzzle(true),
    PartId.PodR => this.PodMuzzle(false),
    _ => this.MuzzleForSlot(slot),
  };

  // Step the muzzle-tracked FX after the walkers moved
  // (UpdateCombat runs after StepWalker): re-aim each
  // beam from the CURRENT muzzle to its fixed hit point
  // and pin each flash on its muzzle, so neither lags
  // behind a moving rider. Expiry matches the Fx rule:
  // life in seconds, at least FxMinFrames rendered.
  private void StepLiveBeams(float dt)
  {
    var camPos = this.Cam != null ? this.Cam.GlobalPosition : this.Player.RootPos + Vector3.Up;
    for (int i = this.LiveBeams.Count - 1; i >= 0; i--)
    {
      var beam = this.LiveBeams[i];
      float life = beam.Life - dt;
      int frames = beam.Frames + 1;
      if (life <= 0f && frames >= GameTheme.World.FxMinFrames)
      {
        beam.Node.QueueFree();
        this.LiveBeams.RemoveAt(i);
        continue;
      }
      if (beam.Slot != PartId.None)
      {
        WeaponFx.OrientBeam(beam.Node, this.TrackedMuzzle(beam.Slot), beam.End, beam.Width, camPos);
      }
      this.LiveBeams[i] = (beam.Node, beam.Slot, beam.End, beam.Width, life, frames);
    }
    for (int i = this.LiveMuzzleFlashes.Count - 1; i >= 0; i--)
    {
      var flash = this.LiveMuzzleFlashes[i];
      float life = flash.Life - dt;
      int frames = flash.Frames + 1;
      if (life <= 0f && frames >= GameTheme.World.FxMinFrames)
      {
        flash.Node.QueueFree();
        this.LiveMuzzleFlashes.RemoveAt(i);
        continue;
      }
      flash.Node.GlobalPosition = this.TrackedMuzzle(flash.Slot);
      this.LiveMuzzleFlashes[i] = (flash.Node, flash.Slot, life, frames);
    }
  }

  // Legacy type volleys (FireLaser / FireAutocannon /
  // FireLrmSalvo) keep their signatures for the test
  // harnesses; live play fires the player's lab groups
  // through FireSelected, which runs the same volley bodies
  // per group subset.
  private void FireLaser(Vector3 aimPoint)
  {
    if (this.PlayerDead)
    {
      return;
    }

    var fired = this.GunsEnergy.FindAll(g => this.PartsPlayer.Alive(g.Slot));
    if (fired.Count == 0) { this.DenyWeapon(DenyKind.Laser); return; }
    if (this.CdLaser > 0f)
    {
      return;
    }

    this.CdLaser = 0f; foreach (var g in fired)
    {
      this.CdLaser = Mathf.Max(this.CdLaser, g.Def.Cooldown);
    }

    this.FireLaserVolley(aimPoint, fired);
  }

  private void FireLaserVolley(Vector3 aimPoint, List<(PartId Slot, WeaponDef Def, int Class)> fired, int familySize = 0)
  {
    int family = familySize > 0 ? familySize : fired.Count;
    // Physical beams (owner, 2026-11-25): every gun casts
    // from its OWN muzzle along its line through the aim
    // point and hits the first surface within its own
    // range - the same honesty as a cannon shell. A sky
    // aim sends the beam past the reticle point out to
    // its range. This replaces the round-20 camera-truth
    // model and everything that grew on it (the camera
    // verdict, the test rescue, the centre-line
    // obstruction pass, the per-beam clip): the owner
    // accepted beams striking a crest the reticle clears
    // in exchange for deleting that machinery. One cast
    // per gun is the whole model now.
    // Past the close cast, the converge point is the FAR
    // point - the same rule shells and rockets apply
    // (FireCannonVolley / FireSalvoVolley). Converging on
    // the 220u point instead makes the beams cross there
    // and diverge beyond it: at 500u+ the volley straddles
    // the rider under the reticle and can only hit things
    // behind him (owner's repro, 2026-11-25 - the beam
    // rewrite dropped this rule; the other volleys kept
    // it, which is why only energy weapons missed).
    if (this.AimParallel)
    {
      aimPoint = this.Cam.GlobalPosition + this.AimDir * this.FarConverge;
    }
    bool anyPpc = false;
    foreach (var g in fired)
    {
      if (g.Def.Beam == BeamKind.Ppc) { anyPpc = true; break; }
    }

    var fxPoints = new List<Vector3>();
    bool anyHit = false;
    for (int i = 0; i < fired.Count; i++)
    {
      var mz = this.MuzzleForSlot(fired[i].Slot);
      bool ppc = fired[i].Def.Beam == BeamKind.Ppc;
      var toAim = aimPoint - mz;
      var dir = toAim.Length() > MinAimDirLength ? toAim.Normalized() : RiderWalker.HeadingVec(this.Player.TorsoYawWorld);
      var hit = this.AimRay(mz, dir, fired[i].Def.Range, LaserHitThickness);
      var beamEnd = hit.Hit ? hit.Point : mz + dir * fired[i].Def.Range;
      // Beam colours (owner, 2026-11-24; PPC reworked
      // 2026-11-25): ALL lasers are yellow; the PPC is
      // the same beam in white.
      if (ppc)
      {
        this.SpawnBeam(mz, beamEnd, GameTheme.Weapons.PpcBeamColor, GameTheme.Weapons.BeamWidth, GameTheme.Weapons.BeamLife, fired[i].Slot);
      }
      else
      {
        this.SpawnBeam(mz, beamEnd, GameTheme.Weapons.LaserBeamColor, GameTheme.Weapons.BeamWidth, GameTheme.Weapons.BeamLife, fired[i].Slot);
      }

      if (i == 0)
      {
        this.PlaySfx(ppc ? this.SfxPpc : this.SfxLaser, mz, 0f, 1f); // the owner's recordings play at natural pitch; PPC has its own (2026-11-22)
      }

      this.SpawnMuzzleFlash(mz, ppc ? GameTheme.Weapons.PpcBeamColor : GameTheme.Weapons.LaserMuzzleColor, GameTheme.Weapons.MuzzleFlashSize, fired[i].Slot);
      if (!hit.Hit)
      {
        continue;
      }

      anyHit = true;
      // Impact FX once per distinct hit point (a
      // volley's guns converge, so most share one);
      // damage is per gun, on its own hit. Impact tint
      // follows the volley (owner, 2026-11-24):
      // electric blue-white when a PPC is in it, warm
      // yellow for a pure laser volley.
      bool fresh = true;
      foreach (var pt in fxPoints)
      {
        if (pt.DistanceTo(hit.Point) < GameTheme.Weapons.ImpactFxMergeRadius) { fresh = false; break; }
      }

      if (fresh)
      {
        fxPoints.Add(hit.Point);
        // Explosion only, no sparkles (owner, 2026-12-12:
        // "I see sparkles everywhere - laser, cannon,
        // missiles. Remove them, keep only explosion").
        this.SpawnExplosionFx(hit.Point, GameTheme.Weapons.ImpactExplosionScale); // laser: the missile explosion at half size, not a flash sphere
        this.FxBooms--; // a laser impact is not a rocket hit; keep the counters honest
        this.SpawnImpactLight(hit.Point, anyPpc ? GameTheme.Weapons.PpcLightColor : GameTheme.Weapons.LaserLightColor,
          GameTheme.Weapons.LaserImpactLightEnergy, GameTheme.Weapons.LaserImpactLightRange, GameTheme.Weapons.LaserImpactLightLife);
      }
      Dbg.Print($"WPN LASER hit={hit.Target} t={hit.T:F1} zone={hit.Zone} part={hit.Part} point={hit.Point}");
      float dmg = CombatMath.ShotDamage(fired[i].Def.VolleyFamily, fired[i].Class, fired[i].Def.Cooldown, family);
      if (hit.Target == Roles.Enemy)
      {
        this.ApplyDamage(this.Enemy, dmg, hit, Roles.Player, HitKinds.Laser, fired[i].Def.Type);
      }
      else if (hit.Target == Roles.Foe && this.Foe0 != null)
      {
        this.ApplyDamage(this.Foe0.Walker, dmg, hit, Roles.Player, HitKinds.Laser, fired[i].Def.Type);
      }
      else if (this.AllyByRole(hit.Target) is { } la)
      {
        this.ApplyDamage(la.Walker, dmg, hit, Roles.Player, HitKinds.Laser, fired[i].Def.Type);
      }
      else if (hit.Target == Roles.Prop)
      {
        this.DamageProp(hit.Point, LaserHitThickness); // laser attribution reaches as far as its hit thickness
      }
    }
    if (!anyHit)
    {
      Dbg.Print("WPN LASER hit=none");
    }
    this.Player.Recoil(); // torso pullback on the volley (owner, 2026-12-10)
  }

  // Player projectiles converge at most this far (round 7). Aiming
  // over a target puts the aim ray's hit on a hillside up to 200u
  // out; solving ballistics for THAT point made rockets mortar
  // almost vertically (their up-compensation grows with the solved
  // range) while flat cannon shells still crossed the enemy on the
  // line - the owner's screenshot. Capping the solution range
  // keeps every weapon's launch angle proportional to where the
  // pointer actually is. Real duel ranges are 15-60u: unaffected.

  private void FireAutocannon(Vector3 aimPoint)
  {
    if (this.PlayerDead)
    {
      return;
    }

    var fired = this.GunsBallistic.FindAll(g => this.PartsPlayer.Alive(g.Slot));
    if (fired.Count == 0) { this.DenyWeapon(DenyKind.Autocannon); return; }
    if (this.CdAc > 0f)
    {
      return;
    }

    this.CdAc = 0f; foreach (var g in fired)
    {
      this.CdAc = Mathf.Max(this.CdAc, g.Def.Cooldown);
    }

    this.FireCannonVolley(aimPoint, fired);
  }

  private void FireCannonVolley(Vector3 aimPoint, List<(PartId Slot, WeaponDef Def, int Class)> fired, int familySize = 0)
  {
    int family = familySize > 0 ? familySize : fired.Count;
    // Every fitted cannon fires (multi-fit volley), each from
    // its own hardpoint on the pointer line. No clamp needed:
    // the cannon fires the line directly with no range
    // compensation, so a far aim point changes nothing but
    // parallax. (Rockets were the mortar case - LaunchRocket.)
    foreach (var (slot, def, cls) in fired)
    {
      var muzzle = this.MuzzleForSlot(slot);
      var toAim = aimPoint - muzzle;
      // Converge on the aim point when the crosshair has
      // one within reach. When it rests beyond the cast
      // (AimParallel), converge on the point where it
      // actually rests (the long cast's distance, 1500u
      // for sky) instead of the 220u far point - shells
      // then land on the crosshair at any range instead
      // of crossing the sight line at 220u and sailing
      // over far targets.
      var fallbackDir = toAim.Length() > MinAimDirLength ? toAim.Normalized() : RiderWalker.HeadingVec(this.Player.TorsoYawWorld);
      var dir = this.AimParallel
          ? (this.Cam.GlobalPosition + this.AimDir * this.FarConverge - muzzle).Normalized()
          : fallbackDir;
      // Shell speed lives on the weapon def (WeaponDef.cs:
      // MuzzleSpeed) - one place to tune it for every
      // cannon, player and AI alike. Ballistic shells fly
      // STRAIGHT (owner): no gravity, no drop - the line
      // the crosshair draws is the line the shell flies.
      // (Rockets keep their solved arcs.)
      (float spd, float grav) = (def.MuzzleSpeed, 0f);
      float dmg = CombatMath.ShotDamage(def.VolleyFamily, cls, def.Cooldown, family);
      var shell = this.SpawnProjectile(muzzle, dir * spd, grav, dmg, 0f, Roles.Player, rocket: false, def.Type, weaponWeight: def.Weight);
      shell.Life = def.Range / spd; // burns out at the weapon's range (owner)
      this.PlaySfx(this.SfxCannon, muzzle, def.SfxPitch, def.SfxRate);
      this.SpawnMuzzleFlash(muzzle, GameTheme.Weapons.CannonMuzzleColor, GameTheme.Weapons.CannonMuzzleFlashSize, slot);
      Dbg.Print($"WPN AC fired {def.Id} dir={dir}");
    }
    this.Player.Recoil(); // torso pullback on the volley (owner, 2026-12-10)
  }

  // LRM salvo: rockets staggered SalvoStagger apart, alternating ear pods.
  // Each rocket is dumb ballistics: velocity solved to land on the aim
  // point (up-compensated for gravity), seeded spread, 7 damage with
  // 3.0u splash falloff on impact. A lost pod removes its 4 rockets;
  // both pods gone = the LRM is offline.
  // The salvo's staggered launch queue (0.07s between
  // rockets): FireLrmSalvo fills it, the frame step drains it.
  private readonly List<(float Delay, bool Left, Vector3 Aim, WeaponDef Def, RiderWalker Lock, float Dmg)> LrmQueue = new();


}
