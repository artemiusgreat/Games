using Godot;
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

  private void ProcessLrmQueue(float dt)
  {
    for (int i = this._lrmQueue.Count - 1; i >= 0; i--)
    {
      var q = this._lrmQueue[i];
      q.Delay -= dt;
      if (q.Delay <= 0f) { this._lrmQueue.RemoveAt(i); this.LaunchRocket(q.Aim, q.Left, q.Def, q.Lock); }
      else
      {
        this._lrmQueue[i] = q;
      }
    }
  }

  private void FireLrmSalvo(Vector3 aimPoint, RiderWalker lockTarget = null)
  {
    if (this._playerDead)
    {
      return;
    }

    bool podL = this._podGunsL.Count > 0 && this._partsPlayer.Alive(this._podGunsL[0].Slot);
    bool podR = this._podGunsR.Count > 0 && this._partsPlayer.Alive(this._podGunsR[0].Slot);
    if (!podL && !podR) { this.DenyWeapon(DenyKind.Lrm); return; }
    if (this._cdLrm > 0f)
    {
      return;
    }

    this._cdLrm = 0f;
    foreach (var g in this._podGunsL)
    {
      this._cdLrm = Mathf.Max(this._cdLrm, g.Def.Cooldown);
    }

    foreach (var g in this._podGunsR)
    {
      this._cdLrm = Mathf.Max(this._cdLrm, g.Def.Cooldown);
    }

    this.FireSalvoVolley(aimPoint,
            podL ? this._podGunsL : new System.Collections.Generic.List<(PartId Slot, WeaponDef Def)>(),
            podR ? this._podGunsR : new System.Collections.Generic.List<(PartId Slot, WeaponDef Def)>(),
            lockTarget);
  }

  private void FireSalvoVolley(Vector3 aimPoint,
      System.Collections.Generic.List<(PartId Slot, WeaponDef Def)> podLGuns,
      System.Collections.Generic.List<(PartId Slot, WeaponDef Def)> podRGuns,
      RiderWalker lockTarget = null)
  {
    // Past the close cast, the salvo solves onto the point
    // the crosshair actually rests on (the far cast's point);
    // LaunchRocket clamps it to each pack's own Range.
    if (this._aimParallel)
    {
      aimPoint = this._cam.GlobalPosition + this._aimDir * this._farConverge;
    }

    bool podL = podLGuns.Count > 0, podR = podRGuns.Count > 0;
    // Each pod fires every pack fitted in it (multi-fit);
    // pods interleave.
    var left = new System.Collections.Generic.List<WeaponDef>();
    var right = new System.Collections.Generic.List<WeaponDef>();
    foreach (var (_, def) in podLGuns)
    {
      for (int i = 0; i < def.Rockets; i++)
      {
        left.Add(def);
      }
    }

    foreach (var (_, def) in podRGuns)
    {
      for (int i = 0; i < def.Rockets; i++)
      {
        right.Add(def);
      }
    }

    var ordered = new System.Collections.Generic.List<(bool Left, WeaponDef Def)>();
    int li = 0, ri = 0;
    while (li < left.Count || ri < right.Count)
    {
      if (li < left.Count)
      {
        ordered.Add((true, left[li++]));
      }

      if (ri < right.Count)
      {
        ordered.Add((false, right[ri++]));
      }
    }
    for (int i = 0; i < ordered.Count; i++)
    {
      this._lrmQueue.Add((i * SalvoStagger, ordered[i].Left, aimPoint, ordered[i].Def, lockTarget));
    }

    this.PlaySfx(this._sfxRocket, this.PodMuzzle(podL), RocketLaunchVolumeDb);
    Dbg.Print($"WPN LRM salvo queued ({ordered.Count} rockets, pods L={podL} R={podR})");
  }

  private Vector3 PodMuzzle(bool left)
  {
    // Rig-true: rockets leave from the pod part's actual center -
    // a chassis may carry a single rack, on either shoulder.
    PartId id = left ? PartId.PodL : PartId.PodR;
    // A part with no volumes has no centre of its own:
    // PartCenterWorld falls back to the rider's ROOT - the
    // ground at its feet - and rockets spawned there die on
    // the first rise of ground (owner, 2026-11-23: a Hector,
    // whose pod_L is folded into the shoulder mesh, salvoed
    // into the slope at its own feet). The torso-bone
    // fallback below is the sane shoulder spot for such pods.
    if (this._partsPlayer != null && this._partsPlayer.PartHasVolumes(id))
    {
      return this._partsPlayer.PartCenterWorld(id) + Vector3.Up * PodMuzzleLift;
    }

    var torso = this._player.BoneWorldPos(Bones.Torso);
    var fwd = RiderWalker.HeadingVec(this._player.TorsoYawWorld);
    var right = new Vector3(-fwd.Z, 0f, fwd.X);
    return torso + right * (left ? -PodFallbackSide : PodFallbackSide) + Vector3.Up * PodFallbackUp + fwd * PodFallbackForward;
  }

  // Shared shot spread (player rockets and foe gunnery):
  // a random cone perturbation, sqrt-distributed so most
  // shots land near the center of the cone.
  private Vector3 ApplyInaccuracy(Vector3 dir, float maxDeg)
  {
    float theta = Mathf.DegToRad(maxDeg) * Mathf.Sqrt((float)this._rng.NextDouble());
    float phi = (float)(this._rng.NextDouble() * Mathf.Tau);
    var side = dir.Cross(Mathf.Abs(dir.Y) < SpreadUpDotLimit ? Vector3.Up : Vector3.Right).Normalized();
    var up2 = side.Cross(dir).Normalized();
    var axis = (side * Mathf.Cos(phi) + up2 * Mathf.Sin(phi)).Normalized();
    return dir.Rotated(axis, theta).Normalized();
  }


  // Is this walker still in the fight? (For the LRM
  // lock's tracking closure.)
  private bool WalkerAlive(RiderWalker w)
  {
    if (w == this._player) { return !this._playerDead; }
    if (w == this._enemy) { return !this._enemyDead; }
    if (this._foe != null && w == this._foe.Walker) { return !this._foe.Dead; }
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
    var w = this.LockWalkerForRole(this._aimTarget);
    if (w != null)
    {
      return w;
    }
    // LRM reach (owner, 2026-11-25: "LRM don't seem to
    // follow the target after it's moved"): the cast
    // that fills _aimTarget (TorsoAimPoint) only reaches
    // Aim.ConvergenceRange = 220u, so at real LRM ranges
    // no lock was EVER acquired in live play - the
    // batch-22 probe passed the lock in directly and
    // never tested acquisition. The lock gets its own
    // cast at full FarRange along the live aim, with a
    // small inflate so "reticle on the enemy" stays
    // achievable by hand at 1000u+. First hit wins:
    // terrain or a teammate in the line blocks the lock
    // exactly as it blocks the shot (AimRay's team rule).
    var hit = this.AimRay(this._cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange, LockCastInflate);
    return this.LockWalkerForRole(hit.Hit ? hit.Target : "");
  }

  private RiderWalker LockWalkerForRole(string role)
  {
    RiderWalker w = null;
    if (role == Roles.Enemy) { w = this._enemy; }
    else if (role == Roles.Foe && this._foe != null) { w = this._foe.Walker; }
    else { w = this.AllyByRole(role)?.Walker; }
    return w != null && this.TeamOf(w) > 0 ? w : null;
  }


}
