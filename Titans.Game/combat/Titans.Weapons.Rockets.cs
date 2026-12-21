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

  private void ProcessLrmQueue(float dt)
  {
    for (int i = this.LrmQueue.Count - 1; i >= 0; i--)
    {
      var q = this.LrmQueue[i];
      q.Delay -= dt;
      if (q.Delay <= 0f) { this.LrmQueue.RemoveAt(i); this.LaunchRocket(q.Aim, q.Left, q.Def, q.Dmg, q.Lock); }
      else
      {
        this.LrmQueue[i] = q;
      }
    }
  }

  private void FireLrmSalvo(Vector3 aimPoint, RiderWalker lockTarget = null)
  {
    if (this.PlayerDead)
    {
      return;
    }

    bool podL = this.PodGunsL.Count > 0 && this.PartsPlayer.Alive(this.PodGunsL[0].Slot);
    bool podR = this.PodGunsR.Count > 0 && this.PartsPlayer.Alive(this.PodGunsR[0].Slot);
    if (!podL && !podR) { this.DenyWeapon(DenyKind.Lrm); return; }
    if (this.CdLrm > 0f)
    {
      return;
    }

    this.CdLrm = 0f;
    foreach (var g in this.PodGunsL)
    {
      this.CdLrm = Mathf.Max(this.CdLrm, g.Def.Cooldown);
    }

    foreach (var g in this.PodGunsR)
    {
      this.CdLrm = Mathf.Max(this.CdLrm, g.Def.Cooldown);
    }

    int family = 0;
    foreach (var g in this.PodGunsL) { if (this.PartsPlayer.Alive(g.Slot)) { family++; } }
    foreach (var g in this.PodGunsR) { if (this.PartsPlayer.Alive(g.Slot)) { family++; } }
    this.FireSalvoVolley(aimPoint,
            podL ? this.PodGunsL : new List<(PartId Slot, WeaponDef Def, int Class)>(),
            podR ? this.PodGunsR : new List<(PartId Slot, WeaponDef Def, int Class)>(),
            lockTarget, family);
  }

  private void FireSalvoVolley(Vector3 aimPoint,
      List<(PartId Slot, WeaponDef Def, int Class)> podLGuns,
      List<(PartId Slot, WeaponDef Def, int Class)> podRGuns,
      RiderWalker lockTarget = null,
      int familySize = 0)
  {
    int family = familySize > 0 ? familySize : podLGuns.Count + podRGuns.Count;
    // Past the close cast, the salvo solves onto the point
    // the crosshair actually rests on (the far cast's point);
    // LaunchRocket clamps it to each pack's own Range.
    if (this.AimParallel)
    {
      aimPoint = this.Cam.GlobalPosition + this.AimDir * this.FarConverge;
    }

    bool podL = podLGuns.Count > 0, podR = podRGuns.Count > 0;
    // The plan is the Core fire model (step 3, phase 3b):
    // each pod fires every pack fitted in it (multi-fit),
    // the pods interleave and the launches stagger.
    var leftDefs = new List<WeaponDef>();
    var leftDmg = new List<float>();
    foreach (var (_, def, cls) in podLGuns)
    {
      leftDefs.Add(def);
      float perRocket = CombatMath.ShotDamage(def.VolleyFamily, cls, def.Cooldown, family) / def.Rockets;
      for (int i = 0; i < def.Rockets; i++)
      {
        leftDmg.Add(perRocket);
      }
    }

    var rightDefs = new List<WeaponDef>();
    var rightDmg = new List<float>();
    foreach (var (_, def, cls) in podRGuns)
    {
      rightDefs.Add(def);
      float perRocket = CombatMath.ShotDamage(def.VolleyFamily, cls, def.Cooldown, family) / def.Rockets;
      for (int i = 0; i < def.Rockets; i++)
      {
        rightDmg.Add(perRocket);
      }
    }

    var plan = SalvoPlan.Order(leftDefs, rightDefs, SalvoStagger);
    int li = 0, ri = 0;
    foreach (var shot in plan)
    {
      float dmg = shot.Left ? leftDmg[li++] : rightDmg[ri++];
      this.LrmQueue.Add((shot.Delay, shot.Left, aimPoint, shot.Def, lockTarget, dmg));
    }

    this.PlaySfx(this.SfxRocket, this.PodMuzzle(podL), GameTheme.Weapons.RocketLaunchVolumeDb);
    Dbg.Print($"WPN LRM salvo queued ({plan.Count} rockets, pods L={podL} R={podR})");
  }

  private Vector3 PodMuzzle(bool left)
  {
    // Rig-true: rockets leave from the pod part's actual center -
    // a chassis may carry a single rack, on either shoulder.
    PartId id = left ? PartId.PodL : PartId.PodR;
    // A part with no volumes has no centre of its own:
    // PartCenterWorld falls back to the rider's ROOT - the
    // ground at its feet - and rockets spawned there die on
    // the first rise of ground (owner, 2026-11-23: a Demeter,
    // whose pod_L is folded into the shoulder mesh, salvoed
    // into the slope at its own feet). The torso-bone
    // fallback below is the sane shoulder spot for such pods.
    var podSlot = this.PlayerSpec.Slot(id);
    if (this.PartsPlayer != null && podSlot != null && podSlot.HasAnchorOffset)
    {
      return this.PartsPlayer.SlotAnchorWorld(podSlot) + Vector3.Up * PodMuzzleLift;
    }

    if (this.PartsPlayer != null && this.PartsPlayer.PartHasVolumes(id))
    {
      return this.PartsPlayer.PartCenterWorld(id) + Vector3.Up * PodMuzzleLift;
    }

    var torso = this.Player.BoneWorldPos(Bones.Torso);
    var fwd = RiderWalker.HeadingVec(this.Player.TorsoYawWorld);
    var right = new Vector3(-fwd.Z, 0f, fwd.X);
    return torso + right * (left ? -PodFallbackSide : PodFallbackSide) + Vector3.Up * PodFallbackUp + fwd * PodFallbackForward;
  }

  // Shared shot spread (player rockets and foe gunnery):
  // a random cone perturbation, sqrt-distributed so most
  // shots land near the center of the cone.
  private Vector3 ApplyInaccuracy(Vector3 dir, float maxDeg)
  {
    float theta = Mathf.DegToRad(maxDeg) * Mathf.Sqrt((float)this.Rng.NextDouble());
    float phi = (float)(this.Rng.NextDouble() * Mathf.Tau);
    var side = dir.Cross(Mathf.Abs(dir.Y) < SpreadUpDotLimit ? Vector3.Up : Vector3.Right).Normalized();
    var up2 = side.Cross(dir).Normalized();
    var axis = (side * Mathf.Cos(phi) + up2 * Mathf.Sin(phi)).Normalized();
    return dir.Rotated(axis, theta).Normalized();
  }


  // Is this walker still in the fight? (For the LRM
  // lock's tracking closure.)
  private bool WalkerAlive(RiderWalker w)
  {
    if (w == this.Player) { return !this.PlayerDead; }
    if (w == this.Enemy) { return !this.EnemyDead; }
    if (this.Foe0 != null && w == this.Foe0.Walker) { return !this.Foe0.Dead; }
    if (this.AllyOf(w) is { } a) { return !a.Dead; }
    return false;
  }

  // The rider under the reticle right now, if it is an
  // ENEMY - the LRM lock candidate (owner, 2026-11-25).
  // A teammate under the reticle never locks: the aim
  // rests on him, but the salvo stays a reticle salvo.
  private RiderWalker AimLockWalker()
  {
    // Fast path: the rider the reticle already names.
    var w = this.LockWalkerForRole(this.AimTarget);
    if (w != null)
    {
      return w;
    }
    // LRM reach (owner, 2026-11-25: "LRM don't seem to
    // follow the target after it's moved"): the cast
    // that fills AimTarget (TorsoAimPoint) only reaches
    // Aim.ConvergenceRange = 220u, so at real LRM ranges
    // no lock was EVER acquired in live play - the
    // batch-22 probe passed the lock in directly and
    // never tested acquisition. The lock gets its own
    // cast at full FarRange along the live aim, with a
    // small inflate so "reticle on the enemy" stays
    // achievable by hand at 1000u+. First hit wins:
    // terrain or a teammate in the line blocks the lock
    // exactly as it blocks the shot (AimRay's team rule).
    var hit = this.AimRay(this.Cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange, LockCastInflate);
    return this.LockWalkerForRole(hit.Hit ? hit.Target : "");
  }

  private RiderWalker LockWalkerForRole(string role)
  {
    RiderWalker w = null;
    if (role == Roles.Enemy) { w = this.Enemy; }
    else if (role == Roles.Foe && this.Foe0 != null) { w = this.Foe0.Walker; }
    else { w = this.AllyByRole(role)?.Walker; }
    return w != null && this.TeamOf(w) > 0 ? w : null;
  }


}
