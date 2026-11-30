using Godot;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: the opponent brains: movement AI, torso tracking,
// gunnery. Split from the single-file build (round 22 cleanup); the
// class stays one partial class - see Titans.cs for the field
// block.
//
// Free-for-all (owner, 2026-10-31): two AI opponents share this
// brain. Each picks the nearest living opponent - the player or
// the other AI - and plays the same range game against it. No
// teams, no collaboration: a foe will happily finish off the
// other foe while the player watches.
public partial class Titans
{

  private void UpdateFoeAI(float delta)
  {
    if (this._foe.Dead) { this._foe.Walker.SetDrive(this._foe.Yaw, 0f); return; }
    if (WorldConfig.IsMission)
    {
      if (!this.GuardGate(this._foe.Walker, ref this._foe.Engaged, this._foe.Alerted))
      {
        this._foeTargetW = null;
        this.PatrolMove(this._foe.Walker, this._foe.Parts, this._foe.Spec, PadWorld(2), ref this._foe.Yaw,
                    ref this._foe.Patrol, ref this._foe.PatrolT, Mathf.Min(this._foe.Spec.MaxSpeed, EnemyMaxSpeed), delta);
        return;
      }
      this._foeTargetW = this.NearestTeamWalker(this._foe.Walker.RootPos) ?? this._player;
      UpdateFoeMovement(this._foe.Walker, this._foe.Parts, this._foe.Spec,
                PaceFor(this._foe.Spec, this._foe.Walker.RootPos.DistanceTo(this._foeTargetW.RootPos)),
                ref this._foe.Yaw, ref this._foe.OrbitDir, ref this._foe.OrbitTimer, this._foeTargetW, delta);
      return;
    }
    var (target, _, _) = this.PickTarget(this._foe.Walker, this._foeTargetW, ref this._foe.ThinkT, delta);
    this._foeTargetW = target;
    float pace = target != null ? PaceFor(this._foe.Spec, this._foe.Walker.RootPos.DistanceTo(target.RootPos))
        : Mathf.Min(this._foe.Spec.MaxSpeed, EnemyMaxSpeed);
    UpdateFoeMovement(this._foe.Walker, this._foe.Parts, this._foe.Spec, pace,
            ref this._foe.Yaw, ref this._foe.OrbitDir, ref this._foe.OrbitTimer, target, delta);
  }

  private RiderWalker _foeTargetW;

  // The range game, shared by both foes: advance beyond 38u,
  // walk out inside 26u (turned away, torso still tracking),
  // orbit in the band; the torso tracks the
  // target (snapping while the head lives, lagging at 0.6 rad/s
  // once it is gone). A downed foe has a leg gone, so it limps -
  // the walker's SpeedFactor throttles its drive - and keeps
  // playing.
  private static void UpdateFoeMovement(RiderWalker w, RiderParts parts, RiderSpec spec, float pace,
      ref float yaw, ref float orbitDir, ref float orbitTimer,
      RiderWalker target, float delta)
  {
    if (target == null)
    {
      Titans.ApplyDriveCommand(w, parts, spec, RiderCommand.Neutral, delta,
          NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: false);
      return;
    }
    var toT = target.RootPos - w.RootPos;
    float dist = new Vector2(toT.X, toT.Z).Length();
    float yawTo = RiderWalker.YawOf(toT.Normalized());
    float desiredYaw, spd;
    if (dist > AdvanceRange) { desiredYaw = yawTo; spd = pace; }
    // Backing off used to be a NEGATIVE throttle on the
    // target bearing - the legs stepped backward while the
    // torso faced the target, which reads as walking
    // backward (owner, 2026-11-23). Now the legs turn away
    // and WALK out of the bubble at the same half pace; the
    // torso keeps tracking the target on its own twist.
    else if (dist < RetreatRange) { desiredYaw = yawTo + Mathf.Pi; spd = pace * RetreatSpeedFactor; }
    else
    {
      orbitTimer += delta;
      if (orbitTimer > OrbitFlipSeconds) { orbitTimer = 0f; orbitDir = -orbitDir; }
      desiredYaw = yawTo + orbitDir * Mathf.Pi / 2f;
      spd = pace * OrbitSpeedFactor;
    }
    var cmd = Titans.AiDriveCommand(desiredYaw, yaw, spd, spec.MaxSpeed, yawTo, delta);
    yaw = Titans.ApplyDriveCommand(w, parts, spec, cmd, delta,
        NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: true);
  }

  // Torso tracking: snaps to the target bearing while the head
  // (sensor suite) lives; head destroyed, the twist closes at
  // 0.6 rad/s - a visible, measurable lag.
  private static void TrackTorso(RiderWalker w, RiderParts parts, float yaw, float yawTo, float dt)
  {
    float desiredTwist = RiderWalker.WrapAngle(yawTo - yaw);
    if (parts.Alive(PartId.Head))
    {
      w.TorsoTwist = desiredTwist;
    }
    else
    {
      float cur = w.TorsoTwist;
      float step = Mathf.Clamp(RiderWalker.WrapAngle(desiredTwist - cur),
          -HeadlessTorsoRate * dt, HeadlessTorsoRate * dt);
      w.TorsoTwist = cur + step;
    }
  }

  // Legacy entry for the break suite, which drives foe 0's
  // tracking directly to measure the head-loss lag.
  private void TrackEnemyTorso(float dt, float yawTo) =>
      TrackTorso(this._enemy, this._partsEnemy, this._enemyYaw, yawTo, dt);

  private void UpdateEnemyGunnery()
  {
    if (this._enemyDead)
    {
      return;
    }

    if (WorldConfig.IsMission && !this._foe0Engaged)
    {
      return;
    }

    if (this._cdEnemy > 0f || (this._enemyWeapon != null && !this._enemyWeapon.Ready))
    {
      return;
    }
    // Missions: gunnery shoots what the movement brain is
    // fighting - the nearest team rider (the guard gate's
    // pick). The Arena keeps the free-for-all re-pick.
    RiderWalker target; Vector3 vel; string tag;
    if (WorldConfig.IsMission)
    {
      target = this._foe0TargetW;
      if (target == null || this.IsDead(target))
      {
        return;
      }

      vel = this.VelOf(target); tag = this.TagOf(target);
    }
    else
    {
      var t = this.PickTarget(this._enemy, this._foe0TargetW, ref this._foe0ThinkT, 0f);
      if (t.W == null)
      {
        return;
      }

      (target, vel, tag) = t;
    }
    this.UpdateFoeGunnery(this._enemy, this._partsEnemy, this._defEnemyBallistic, this._enemyBallisticSlot,
            Roles.Enemy, tag, target, vel, () =>
            {
              if (this._enemyWeapon != null) { this._enemyWeapon.StartCooldown(); }
              else { this._cdEnemy = NpcFallbackCooldown; }

              this._enemyShots++;
            });
  }

  private void UpdateFoeGunnery()
  {
    if (this._foe.Dead || (this._foe.Weapon != null && !this._foe.Weapon.Ready))
    {
      return;
    }

    if (WorldConfig.IsMission && !this._foe.Engaged)
    {
      return;
    }

    if (!EnsureBallistic(this._foe))
    {
      return;
    }

    RiderWalker target; Vector3 vel; string tag;
    if (WorldConfig.IsMission)
    {
      target = this._foeTargetW;
      if (target == null || this.IsDead(target))
      {
        return;
      }

      vel = this.VelOf(target); tag = this.TagOf(target);
    }
    else
    {
      var t = this.PickTarget(this._foe.Walker, this._foeTargetW, ref this._foe.ThinkT, 0f);
      if (t.W == null)
      {
        return;
      }

      (target, vel, tag) = t;
    }
    this.UpdateFoeGunnery(this._foe.Walker, this._foe.Parts, this._foe.DefBallistic, this._foe.BallisticSlot,
            Roles.Foe, tag, target, vel, () => { this._foe.Weapon?.StartCooldown(); this._foeShots++; });
  }

  // Cannon gunnery, shared: range + line-of-sight gated, leads
  // the target's velocity at time-of-flight, seeded inaccuracy
  // cone (1.2° with sensors, 3.6° once the head is gone). Shell
  // speed follows the weapon def (MuzzleSpeed), as the
  // player's does.
  private void UpdateFoeGunnery(RiderWalker w, RiderParts parts, WeaponDef def, PartId? slot,
      string tag, string targetTag, RiderWalker target, Vector3 targetVel,
      System.Action onFired)
  {
    if (parts == null || !parts.Alive(slot ?? PartId.ArmR))
    {
      return; // the mount is gone with its part
    }

    var muzzle = MuzzleFor(w, slot ?? PartId.ArmR);
    var tp = target.RootPos + Vector3.Up * GunneryAimHeight;
    float dist = muzzle.DistanceTo(tp);
    if (dist > NpcGunneryRange)
    {
      return;
    }

    var los = this._hit.Ray(muzzle, (tp - muzzle).Normalized(), dist, tag);
    if (los.Hit && los.Target != targetTag)
    {
      return; // blocked: building/terrain
    }

    float speed = def?.MuzzleSpeed ?? FallbackMuzzleSpeed;
    float tof = dist / speed;
    var aim = tp + targetVel * tof;
    var dir = this.ApplyInaccuracy((aim - muzzle).Normalized(),
        parts.Alive(PartId.Head) ? InaccuracySensedDeg : InaccuracyHeadlessDeg);
    var shell = this.SpawnProjectile(muzzle, dir * speed, 0f, def?.Damage ?? FallbackShellDamage, 0f, tag, rocket: false,
      weaponWeight: def?.Weight ?? FallbackShellWeight); // shells fly straight (owner)
    if (def != null && speed > 0f)
    {
      shell.Life = def.Range / speed; // and burn out at the weapon's range
    }

    this.PlaySfx(this._sfxCannon, muzzle, 0f, NpcCannonSfxRate);
    this.SpawnFlash(muzzle, CannonMuzzleColor, NpcCannonFlashSize, NpcCannonFlashLife); // the player's cannon flash colour - same shot, same look
    onFired?.Invoke();
    Dbg.Print($"WPN FOEFIRE {tag} dist={dist:F1} tof={tof:F2} targetVel={targetVel.Length():F1}");
  }
}
