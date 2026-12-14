using Godot;
using System;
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
    if (this.Foe0.Dead) { this.Foe0.Walker.SetDrive(this.Foe0.Yaw, 0f); return; }
    if (WorldConfig.IsMission)
    {
      if (!this.GuardGate(this.Foe0.Walker, ref this.Foe0.Engaged, this.Foe0.Alerted))
      {
        this.FoeTargetW = null;
        this.PatrolMove(this.Foe0.Walker, this.Foe0.Parts, this.Foe0.Spec, PadWorld(2), ref this.Foe0.Yaw,
                    ref this.Foe0.Patrol, ref this.Foe0.PatrolT, ref this.Foe0.Detour, Mathf.Min(this.Foe0.Spec.MaxSpeed, EnemyMaxSpeed), delta);
        return;
      }
      this.FoeTargetW = this.NearestTeamWalker(this.Foe0.Walker.RootPos) ?? this.Player;
      UpdateFoeMovement(this.Foe0.Walker, this.Foe0.Parts, this.Foe0.Spec,
                PaceFor(this.Foe0.Spec, this.Foe0.Walker.RootPos.DistanceTo(this.FoeTargetW.RootPos)),
                ref this.Foe0.Yaw, ref this.Foe0.OrbitDir, ref this.Foe0.OrbitTimer, ref this.Foe0.Detour, this.FoeTargetW, delta);
      return;
    }
    var (target, _, _) = this.PickTarget(this.Foe0.Walker, this.FoeTargetW, ref this.Foe0.ThinkT, delta);
    this.FoeTargetW = target;
    float pace = target != null ? PaceFor(this.Foe0.Spec, this.Foe0.Walker.RootPos.DistanceTo(target.RootPos))
        : Mathf.Min(this.Foe0.Spec.MaxSpeed, EnemyMaxSpeed);
    UpdateFoeMovement(this.Foe0.Walker, this.Foe0.Parts, this.Foe0.Spec, pace,
            ref this.Foe0.Yaw, ref this.Foe0.OrbitDir, ref this.Foe0.OrbitTimer, ref this.Foe0.Detour, target, delta);
  }

  private RiderWalker FoeTargetW;

  // The range game, shared by both foes: advance beyond 38u,
  // walk out inside 26u (turned away, torso still tracking),
  // orbit in the band; the torso tracks the
  // target (snapping while the head lives, lagging at 0.6 rad/s
  // once it is gone). A downed foe has a leg gone, so it limps -
  // the walker's SpeedFactor throttles its drive - and keeps
  // playing.
  private void UpdateFoeMovement(RiderWalker w, RiderParts parts, RiderSpec spec, float pace,
      ref float yaw, ref float orbitDir, ref float orbitTimer, ref DetourState detour,
      RiderWalker target, float delta, bool runAdvance = false)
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
    // The ordered advance runs (owner, 2026-12-06, the
    // team-orders rule): a teammate closing on its ordered
    // target travels at the run gait until it reaches the
    // range game; the orbit and retreat bands keep their
    // tactical paces. Foes and guards pass runAdvance
    // false - the rule is the leader's orders only.
    bool run = runAdvance && dist > AdvanceRange;
    if (run) { spd = spec.MaxSpeed; }
    // Building detour (owner bug, 2026-12-14): a blocked
    // straight line counts as advance whatever band the
    // range game is in - steer around the solid first,
    // fight from the other side.
    if (Titans.TryDetourYaw(w, spec, target.RootPos, ref detour, delta, out float detourYaw))
    {
      desiredYaw = detourYaw;
      spd = pace;
      run = runAdvance;
      if (run) { spd = spec.MaxSpeed; }
    }
    // Hold the universal separation (owner, 2026-11-15):
    // the range game steered straight at its target with
    // no RiderAhead check at all - patrol and formation
    // both brake for it, this brain did not - so an ally
    // engaging a foe past the leader drove into the
    // leader, and the collision pass shoved it back out
    // every frame: pinned on the leader's flank for the
    // whole fight, "stuck to the player". Same
    // sidestep-or-halt as MoveToward: try around the
    // rider at the boundary, else stand (the torso still
    // tracks the target - only the legs hold).
    float turnedYaw = yaw + DriveMath.TurnStep(
        DriveMath.TurnAxisToward(desiredYaw, yaw, NpcTurnRate, delta), NpcTurnRate, 1f, delta);
    if (this.RiderAhead(w, turnedYaw))
    {
      if (!this.RiderAhead(w, turnedYaw + SidestepAngle)) { desiredYaw += SidestepAngle; }
      else if (!this.RiderAhead(w, turnedYaw - SidestepAngle)) { desiredYaw -= SidestepAngle; }
      else { spd = 0f; run = false; }
    }
    var cmd = Titans.AiDriveCommand(desiredYaw, yaw, spd, spec.MaxSpeed, yawTo, delta, run);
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
      TrackTorso(this.Enemy, this.PartsEnemy, this.EnemyYaw, yawTo, dt);

  private void UpdateEnemyGunnery()
  {
    if (this.EnemyDead)
    {
      return;
    }

    if (WorldConfig.IsMission && !this.Foe0Engaged)
    {
      return;
    }

    if (this.CdEnemy > 0f || (this.EnemyWeapon != null && !this.EnemyWeapon.Ready))
    {
      return;
    }
    // Missions: gunnery shoots what the movement brain is
    // fighting - the nearest team rider (the guard gate's
    // pick). The Arena keeps the free-for-all re-pick.
    RiderWalker target; Vector3 vel; string tag;
    if (WorldConfig.IsMission)
    {
      target = this.Foe0TargetW;
      if (target == null || this.IsDead(target))
      {
        return;
      }

      vel = this.VelOf(target); tag = this.TagOf(target);
    }
    else
    {
      var t = this.PickTarget(this.Enemy, this.Foe0TargetW, ref this.Foe0ThinkT, 0f);
      if (t.W == null)
      {
        return;
      }

      (target, vel, tag) = t;
    }
    this.UpdateFoeGunnery(this.Enemy, this.PartsEnemy, this.DefEnemyBallistic, this.EnemyBallisticSlot,
            Roles.Enemy, tag, target, vel, this.EnemyWeapon?.Class ?? this.EnemySpec.Class, () =>
            {
              if (this.EnemyWeapon != null) { this.EnemyWeapon.StartCooldown(); }
              else { this.CdEnemy = NpcFallbackCooldown; }

              this.EnemyShots++;
            });
  }

  private void UpdateFoeGunnery()
  {
    if (this.Foe0.Dead || (this.Foe0.Weapon != null && !this.Foe0.Weapon.Ready))
    {
      return;
    }

    if (WorldConfig.IsMission && !this.Foe0.Engaged)
    {
      return;
    }

    if (!EnsureBallistic(this.Foe0))
    {
      return;
    }

    RiderWalker target; Vector3 vel; string tag;
    if (WorldConfig.IsMission)
    {
      target = this.FoeTargetW;
      if (target == null || this.IsDead(target))
      {
        return;
      }

      vel = this.VelOf(target); tag = this.TagOf(target);
    }
    else
    {
      var t = this.PickTarget(this.Foe0.Walker, this.FoeTargetW, ref this.Foe0.ThinkT, 0f);
      if (t.W == null)
      {
        return;
      }

      (target, vel, tag) = t;
    }
    this.UpdateFoeGunnery(this.Foe0.Walker, this.Foe0.Parts, this.Foe0.DefBallistic, this.Foe0.BallisticSlot,
            Roles.Foe, tag, target, vel, this.Foe0.Weapon?.Class ?? this.Foe0.Spec.Class, () => { this.Foe0.Weapon?.StartCooldown(); this.FoeShots++; });
  }

  // Cannon gunnery, shared: gated on the FITTED WEAPON's
  // own reach plus line of sight, leads the target's
  // velocity at time-of-flight, seeded inaccuracy cone
  // (1.2° with sensors, 3.6° once the head is gone). Shell
  // speed follows the weapon def (MuzzleSpeed), as the
  // player's does. The reach gate used to be one fixed
  // 75u cap for every NPC (owner, 2026-12-11: "When enemy
  // detects me or team, they should start shooting as
  // soon as they come within a reach of their weapon.
  // Right now, shooting seems to start only within
  // specific range.") - an autocannon guard (750u reach)
  // held fire until 75u. Now the weapon decides:
  // autocannon/heavy cannon 750, machine gun 250.
  // Detection (500) and the leash (560) still govern
  // whether a guard engages and pursues; an alerted
  // guard, engaged at any distance, fires out to its
  // weapon's full reach.
  private void UpdateFoeGunnery(RiderWalker w, RiderParts parts, WeaponDef def, PartId? slot,
      string tag, string targetTag, RiderWalker target, Vector3 targetVel,
      int weaponClass, Action onFired)
  {
    if (parts == null || !parts.Alive(slot ?? PartId.ArmR))
    {
      return; // the mount is gone with its part
    }

    var muzzle = MuzzleFor(w, parts, slot ?? PartId.ArmR);
    var tp = target.RootPos + Vector3.Up * GunneryAimHeight;
    float dist = muzzle.DistanceTo(tp);
    if (dist > (def?.Range ?? NpcGunneryFallbackRange))
    {
      return;
    }

    var los = this.Hit.Ray(muzzle, (tp - muzzle).Normalized(), dist, tag);
    if (los.Hit && los.Target != targetTag)
    {
      return; // blocked: building/terrain
    }

    float speed = def?.MuzzleSpeed ?? FallbackMuzzleSpeed;
    float tof = dist / speed;
    var aim = tp + targetVel * tof;
    var dir = this.ApplyInaccuracy((aim - muzzle).Normalized(),
        parts.Alive(PartId.Head) ? InaccuracySensedDeg : InaccuracyHeadlessDeg);
    float dmg = def == null ? FallbackShellDamage : CombatMath.ShotDamage(def.VolleyFamily, weaponClass, def.Cooldown, 1);
    var shell = this.SpawnProjectile(muzzle, dir * speed, 0f, dmg, 0f, tag, rocket: false,
      def?.Type ?? WeaponSlotType.Ballistic, weaponWeight: def?.Weight ?? FallbackShellWeight); // shells fly straight (owner)
    w.Recoil(); // torso pullback on the shot (owner, 2026-12-10) - the firing rider, player or NPC alike
    if (def != null && speed > 0f)
    {
      shell.Life = def.Range / speed; // and burn out at the weapon's range
    }

    this.PlaySfx(this.SfxCannon, muzzle, 0f, NpcCannonSfxRate);
    this.SpawnFlash(muzzle, GameTheme.Weapons.CannonMuzzleColor, NpcCannonFlashSize,
      NpcCannonFlashLife); // the player's cannon flash colour - same shot, same look
    onFired?.Invoke();
    Dbg.Print($"WPN FOEFIRE {tag} dist={dist:F1} tof={tof:F2} targetVel={targetVel.Length():F1}");
  }
}
