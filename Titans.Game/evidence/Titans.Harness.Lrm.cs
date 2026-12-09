using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateLrmProbe(float dt)
  {
    this.LrmT += dt;
    if (this.CurrentLrmCase < LrmCase.FlatControl)
    {
      this.CurrentLrmCase = LrmCase.FlatControl;
      // AOT_HECTOR=1: run the same cases with a Hector
      // player - its pod_L is folded into the shoulder
      // mesh (no volumes of its own), the case that
      // salvoed into its own feet (owner, 2026-11-23).
      if (EnvVars.IsSet(EnvVars.Hector))
      { this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout(); }
      this.LrmStage(LrmCase.FlatControl);
      return;
    }
    if (this.LrmT < (this.CurrentLrmCase == LrmCase.Acquisition ? LrmAcquisitionSettleSeconds : LrmSettleSeconds))
    {
      return; // settle after teleport (case 6 waits longer: the chase camera needs real frames to swing behind the player before the aim is staged from it)
    }

    if (!this.LrmFired)
    {
      this.LrmFire();
    }
    bool homingStage = this.CurrentLrmCase == LrmCase.HomingLocked || this.CurrentLrmCase == LrmCase.HomingControl
      || this.CurrentLrmCase == LrmCase.Acquisition;
    if (homingStage && this.LrmFired)
    {
      // 3.5 u/s over the ~2.1 s flight = ~7.4u of drift:
      // far outside the stale point's capsule + splash
      // for the control, well inside what tracking must
      // correct for the locked salvo.
      var ep = this.Enemy.RootPos + new Vector3(dt * LrmTargetWalkSpeed, 0f, 0f);
      ep.Y = Main.HeightAt(ep.X, ep.Z);
      this.Enemy.Teleport(ep, 0f);
    }
    int launched = this.RocketsLaunched - this.LrmLaunched0;
    int mine = this.LrmImpacts.Count - this.LrmImpactBase;
    // The queue must be EMPTY too: an early impact (a
    // rocket clipping the slope in its first steps) used
    // to complete the case at launched=1 while 15 rockets
    // were still queued, and they spilled into the next
    // case's counts (seen 2026-11-25, case 2 -> 3).
    if ((mine >= launched && launched > 0 && this.LrmQueue.Count == 0) || this.LrmT > LrmCaseTimeoutSeconds)
    {
      this.LrmVerdict(mine, launched);
    }
  }

  private void LrmVerdict(int mine, int launched)
  {
    int onTarget = 0, onTerrain = 0, other = 0;
    float horiz = 0f, vert = 0f;
    for (int ix = this.LrmImpactBase; ix < this.LrmImpacts.Count; ix++)
    {
      var (target, point) = this.LrmImpacts[ix];
      if (target == Roles.Enemy)
      {
        onTarget++;
      }
      else if (target == Roles.Terrain)
      {
        onTerrain++;
        horiz += new Vector2(point.X - this.LrmAim.X, point.Z - this.LrmAim.Z).Length();
        vert += this.LrmAim.Y - point.Y;
      }
      else
      {
        other++;
      }
    }
    Dbg.Print($"LRMPROBE case={(int)this.CurrentLrmCase} launched={launched} impacts={mine} enemy={onTarget} terrain={onTerrain} other={other}" +
        (onTerrain > 0 ? $" terrainHitsMeanShort={horiz / onTerrain:F1}u meanBelowAim={vert / onTerrain:F1}u" : "") +
        $" aim={this.LrmAim} playerPos={this.Player.RootPos} enemyPos={this.Enemy.RootPos}");
    if (this.CurrentLrmCase == LrmCase.HomingLocked && onTarget < launched / 2)
    { Dbg.Err($"LRMPROBE FAIL homing: locked salvo hit the moved enemy only {onTarget}/{launched}"); this.GetTree().Quit(1); return; }
    if (this.CurrentLrmCase == LrmCase.HomingControl && onTarget > 0)
    {
      Dbg.Err($"LRMPROBE FAIL homing control: UNLOCKED salvo hit the moved enemy {onTarget}"
      + $"x - the aim point was stale, so any hit means the control is broken"); this.GetTree().Quit(1); return;
    }
    if (this.CurrentLrmCase == LrmCase.Acquisition && onTarget < launched / 2)
    { Dbg.Err($"LRMPROBE FAIL acquisition-homing: reticle-acquired salvo hit the moved enemy only {onTarget}/{launched}"); this.GetTree().Quit(1); return; }
    this.CurrentLrmCase++;
    if (this.CurrentLrmCase > LrmCase.Acquisition) { Dbg.Print("LRMPROBE DONE"); this.GetTree().Quit(0); return; }
    this.LrmStage(this.CurrentLrmCase);
  }

  private void LrmFire()
  {
    this.LrmFired = true;
    this.LrmImpactBase = this.LrmImpacts.Count; // return-fire impacts don't count
    this.LrmAim = this.EnemyAim();
    this.CdLrm = 0f;
    Dbg.Print($"LRMPROBE muzzleL={this.PodMuzzle(true)} muzzleR={this.PodMuzzle(false)} root={this.Player.RootPos}");
    // Homing cases (owner, 2026-11-25): case 4 fires
    // with a lock on the enemy, case 5 without - in
    // both the enemy then walks sideways out of the
    // aim point, so only the locked salvo can hit.
    if (this.CurrentLrmCase == LrmCase.Acquisition)
    {
      this.LrmFireAcquisition();
    }
    this.FireLrmSalvo(this.LrmAim, this.CurrentLrmCase == LrmCase.HomingLocked ? this.Enemy : null);
  }

  private void LrmFireAcquisition()
  {
    // Acquisition case: the lock must come from
    // the REAL path - chase camera updated, torso
    // aimed at the enemy 226u away, AimLockWalker
    // asked. (Cases 4/5 hand the lock in, which is
    // how the 220u acquisition cap shipped
    // unnoticed in batch 22.)
    this.CamMode = CamMode.Chase;
    // Survey first: this arena's plain undulates
    // +-15u and the mesa stands in the middle, so
    // most 226u chords have no line of sight at
    // all (measured: three fixed chords, three
    // honest TERRAIN blocks). Rotate the enemy
    // around the player on the 226u ring (clamped
    // inside the world bound) and keep the first
    // bearing where the far cast actually reaches
    // him - the same thing a player does when he
    // picks a target he can see. The two-pass aim
    // (aim from the rider, let the boom place the
    // camera, re-aim from the camera) is how live
    // play converges; AimDirWorld's heading is
    // the NEGATED HeadingVec, so the aiming yaw
    // is atan2 of the negated offset.
    // Survey ALL bearings and keep the LONGEST
    // clear cast that locks: the rim-side bearings
    // clamp short (a 122u clear one was found
    // first and proves nothing about the old cap).
    RiderWalker lk6 = null;
    float castT6 = 0f;
    Vector3 best6 = Vector3.Zero;
    for (int step = 0; step < LrmSurveySteps; step++)
    {
      // The enemy rides the bound RIM (r=110),
      // not a ring around the player: from a
      // rim-side player, ring points overshoot
      // the disc and radial clamping dragged
      // them along the rim, shortening every
      // chord (longest found: 205u). Rim bearings
      // reach the true antipode, ~220u away. The
      // step is 5 degrees: at 15 the best clear
      // cast measured 218.4u - the exact diameter
      // is mesa-blocked, and the line that clears
      // the shoulder past the 220u cap is narrow.
      float ang = step * BearingSweepStep;
      var ePos = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * LrmSurveyRingRadius;
      ePos.Y = Main.HeightAt(ePos.X, ePos.Z);
      this.Enemy.Teleport(ePos, 0f);
      var chest6 = this.Enemy.RootPos + Vector3.Up * LrmSurveyChestHeight;
      for (int pass = 0; pass < 2; pass++)
      {
        var origin6 = pass == 0 ? this.Player.RootPos + Vector3.Up * LrmSurveyOriginHeight : this.Cam.GlobalPosition;
        var from6 = chest6 - origin6;
        this.Player.AimPitchWide = Mathf.Atan2(from6.Y, new Vector2(from6.X, from6.Z).Length());
        this.Player.TorsoTwist = Mathf.Atan2(-from6.X, -from6.Z) - this.Player.LegsYaw;
        this.UpdateCamera(0f);
      }
      this.TorsoAimPoint();
      var cast6 = this.AimRay(this.Cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange, LrmSurveyCastRadius);
      if (cast6.Hit && cast6.Target == Roles.Enemy && cast6.T > castT6)
      {
        var lkTry = this.AimLockWalker();
        if (lkTry == this.Enemy) { castT6 = cast6.T; best6 = ePos; lk6 = lkTry; }
        var lockName = "other";
        if (lkTry == this.Enemy) { lockName = "ENEMY"; }
        else if (lkTry == null) { lockName = "none"; }
        Dbg.Print($"LRMPROBE case=6 survey step={step} enemy={ePos} castT={cast6.T:F1} "
          + $"lock={lockName}");
      }
    }
    if (lk6 != this.Enemy)
    { Dbg.Err("LRMPROBE FAIL acquisition: no clear sightline in the arena survey locked the enemy"); this.GetTree().Quit(1); return; }
    // The arena's longest clear cast measures
    // 218.4u (survey, 5-degree steps): the exact
    // diameter is mesa-blocked and the shoulder
    // lines cap just under the old 220u
    // ConvergenceRange, so this case proves
    // acquisition through the real path at the
    // longest sightline the arena offers. The far
    // branch's extra reach is the rangefinder's
    // own FarRange cast - the same AimRay call
    // TorsoAimPoint already runs at 1500u every
    // frame - so the untested delta is the range
    // argument, not new machinery.
    Dbg.Print($"LRMPROBE case=6 note: longest arena sightline castT={castT6:F1}u (old cap 220u)");
    // Re-stage the winning bearing and fire on it.
    this.Enemy.Teleport(best6, 0f);
    this.LrmAim = this.EnemyAim();
    var chest6w = this.Enemy.RootPos + Vector3.Up * LrmSurveyChestHeight;
    for (int pass = 0; pass < 2; pass++)
    {
      var origin6 = pass == 0 ? this.Player.RootPos + Vector3.Up * LrmSurveyOriginHeight : this.Cam.GlobalPosition;
      var from6 = chest6w - origin6;
      this.Player.AimPitchWide = Mathf.Atan2(from6.Y, new Vector2(from6.X, from6.Z).Length());
      this.Player.TorsoTwist = Mathf.Atan2(-from6.X, -from6.Z) - this.Player.LegsYaw;
      this.UpdateCamera(0f);
    }
    this.TorsoAimPoint();
    lk6 = this.AimLockWalker();
    var fireLockName = "other";
    if (lk6 == this.Enemy) { fireLockName = "ENEMY"; }
    else if (lk6 == null) { fireLockName = "none"; }
    Dbg.Print($"LRMPROBE case=6 firing: enemy={best6} castT={castT6:F1} "
      + $"lock={fireLockName}");
    if (lk6 != this.Enemy)
    { Dbg.Err("LRMPROBE FAIL acquisition: the lock did not take on the re-staged winning bearing"); this.GetTree().Quit(1); return; }
    this.FireLrmSalvo(this.LrmAim, lk6);
  }

  private void LrmStage(LrmCase c)
  {
    this.LrmT = 0f;
    this.LrmFired = false;
    this.LrmQueue.Clear(); // a staged case never inherits a previous salvo's tail
    this.LrmImpacts.Clear();
    this.LrmLaunched0 = this.RocketsLaunched;
    (Vector3 pp, Vector3 ep) = c switch
    {
      LrmCase.FlatControl => (LrmFlatPlayerPos, LrmFlatEnemyPos),   // flat control, 40u
      LrmCase.MesaEdge => (LrmMesaPlayerPos, LrmMesaEdgeEnemyPos),      // mesa edge -> foot, 68u
      LrmCase.MesaSetback => (LrmSetbackPlayerPos, LrmSetbackEnemyPos),        // mesa setback -> slope foot, 48u
      LrmCase.HomingLocked => (LrmFlatPlayerPos, LrmHomingEnemyPos),  // homing: locked, target walks off (76u, flat line east of the mesa)
      LrmCase.HomingControl => (LrmFlatPlayerPos, LrmHomingEnemyPos),  // homing control: unlocked, same walk
      LrmCase.Acquisition => (LrmAcquisitionPlayerPos, LrmAcquisitionEnemyPos),
      // acquisition: lock via the REAL reticle path at 226u (past the old 220u cap; the arena's 115u world bound forbids a longer chord), target walks off
      _ => (LrmMesaPlayerPos, LrmLongEnemyPos),    // long, 110u (past the 75u solve cap)
    };
    this.Player.Teleport(pp, Mathf.Pi);
    this.Enemy.Teleport(ep, 0f);
    this.HpPlayer = InvulnerableHp; // the target shoots back (shared combat step) - keep the shooter whole
    this.PartsPlayer.RestoreAll(); // and the pods intact, so every case fires a full salvo
                                   // The target must be whole too (found 2026-11-25):
                                   // cases 0-3 deal ~400 damage, so by the homing cases
                                   // he was DEAD - and a lock correctly refuses to track
                                   // a corpse, which read as homing not working.
    this.HpEnemy = InvulnerableHp; this.EnemyDead = false;
    this.PartsEnemy.RestoreAll();
    Dbg.Print($"LRMPROBE stage case={(int)c} player={pp} enemy={ep}");
  }

  private void UpdateFfProbe(float dt)
  {
    this.FfT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    if (this.CurrentFfPhase == FfPhase.Stage && this.FfT > FfStageSeconds)
    {
      this.CamMode = CamMode.Chase;
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this.Player.Teleport(home, 0f);
      this.HpPlayer = InvulnerableHp; this.HpEnemy = InvulnerableHp;
      var eSpot = home + new Vector3(0f, 0f, FfEnemyAheadZ); eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this.Enemy.Teleport(eSpot, Mathf.Pi);
      var mSpot = home + new Vector3(0f, 0f, FfMateBehindZ); mSpot.Y = Main.HeightAt(mSpot.X, mSpot.Z);
      this.FfMate = this.MakeAlly(TeamRoster.Make(RiderSpecs.ById(RiderId.Hector)), Roles.AllyPrefix + "FF", 50, 0, mSpot, 0f, "FFMate");
      this.FfMate.Hp = InvulnerableHp;
      this.Allies.Add(this.FfMate);
      this.RefreshHitCaps(); // a hand-made ally needs its hit capsule registered, like the roster-built ones
      this.FfMateHp0 = PoolOf(this.FfMate); this.FfEnemyHp0 = this.EnemyPoolNow; // combined pools (2026-12-07)
      this.CurrentFfPhase = FfPhase.ConstructLine; this.FfT = 0f;
    }
    else if (this.CurrentFfPhase == FfPhase.ConstructLine)
    {
      // Construct the live-play geometry exactly: the
      // enemy stands on the camera->mate line, beyond
      // the mate, so aiming at the enemy means looking
      // THROUGH the teammate's chest. (Free placement
      // missed twice: the boom holds the camera ~18u up,
      // and a shallow ray to a far target passes over a
      // same-height rider's head - the bug needs the
      // steeper lines of real fights and slopes.)
      var camPos = this.Cam.GlobalPosition;
      var mateChest = this.FfMate.Walker.RootPos + Vector3.Up * FfMateChestHeight;
      var dirM = (mateChest - camPos).Normalized();
      var eSpot = camPos + dirM * FfLineEnemyDistance;
      eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this.Enemy.Teleport(eSpot, Mathf.Pi);
      var mech = this.Hit.Ray(camPos, dirM, FfMechanismCastRange, Roles.Player);
      Dbg.Print($"FFPROBE mechanism cast through mate chest: target='{mech.Target}' (mate role '{this.FfMate.Role}')");
      this.CurrentFfPhase = FfPhase.AimAndFireBehind; this.FfT = 0f;
    }
    else if (this.CurrentFfPhase == FfPhase.AimAndFireBehind)
    {
      this.AimAxisAt(this.Enemy.RootPos + Vector3.Up * FfAimHeight);
      // The harness camera parks ~18u over the player -
      // higher than the live chase boom - and from up
      // there the aim ray sails over a standing rider's
      // head. Put the camera where the boom puts it in
      // play (26u behind the torso heading, ~9.5u up)
      // before asking for the aim point.
      var hd = this.AimDirWorld(); hd.Y = 0f; hd = hd.Normalized();
      this.Cam.GlobalPosition = this.Player.RootPos - hd * FfCameraBack + Vector3.Up * FfCameraUp;
      // The enemy stands on THIS camera's line through
      // the mate's chest, 55u out - in clear view past
      // him. (The far placement from the parked harness
      // camera ended behind a crest from here.)
      var mateChest = this.FfMate.Walker.RootPos + Vector3.Up * FfMateChestHeight;
      var dirM = (mateChest - this.Cam.GlobalPosition).Normalized();
      var eSpot = this.Cam.GlobalPosition + dirM * FfFrontEnemyDistance;
      eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this.Enemy.Teleport(eSpot, Mathf.Pi);
      this.AimAxisAt(this.Enemy.RootPos + Vector3.Up * FfAimHeight);
      var aim = this.TorsoAimPoint();
      if (this.AimTarget == Roles.Enemy || this.FfT > FfAimTimeoutSeconds)
      {
        Dbg.Print($"FFPROBE aim: target='{this.AimTarget}' reticle={aim} player={this.Player.RootPos} mate={this.FfMate.Walker.RootPos}"
          + $" cam={this.Cam.GlobalPosition}");
        this.FireSalvoVolley(aim, this.PodGunsL, this.PodGunsR);
        this.CurrentFfPhase = FfPhase.ResolveBehind; this.FfT = 0f;
      }
    }
    else if (this.CurrentFfPhase == FfPhase.ResolveBehind && this.FfT > FfResolveSeconds)
    {
      bool mateSafe = PoolOf(this.FfMate) >= this.FfMateHp0 - FfHpTolerance;
      bool enemyHit = this.EnemyPoolNow < this.FfEnemyHp0 - FfHpTolerance;
      Dbg.Print($"FFPROBE mate {this.FfMateHp0:F0} -> {PoolOf(this.FfMate):F0}; enemy {this.FfEnemyHp0:F0} -> {this.EnemyPoolNow:F0}");
      Dbg.Print(mateSafe && enemyHit ? "FFPROBE PASS" : "FFPROBE FAIL");
      this.FfCase1 = mateSafe && enemyHit;
      // Case 2 (owner's follow-up, same day): the mate in
      // FRONT, in the line of fire - now he must BLOCK:
      // the salvo stops on him and the enemy stays clean.
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this.Player.Teleport(home, 0f);
      var mSpot = home + new Vector3(0f, 0f, FfMateFrontZ); mSpot.Y = Main.HeightAt(mSpot.X, mSpot.Z);
      this.FfMate.Walker.Teleport(mSpot, 0f);
      this.FfMate.Hp = InvulnerableHp; this.HpEnemy = InvulnerableHp;
      this.FfMateHp0 = this.FfMate.Hp + this.FfMate.Shield; this.FfEnemyHp0 = this.HpEnemy + this.ShieldEnemy; // combined pools (2026-12-07)
      this.CurrentFfPhase = FfPhase.AimAndFireFront; this.FfT = 0f;
    }
    else if (this.CurrentFfPhase == FfPhase.AimAndFireFront)
    {
      var hd = this.AimDirWorld(); hd.Y = 0f; hd = hd.Normalized();
      this.Cam.GlobalPosition = this.Player.RootPos - hd * FfCameraBack + Vector3.Up * FfCameraUp;
      var mateChest = this.FfMate.Walker.RootPos + Vector3.Up * FfMateChestHeight;
      var dirM = (mateChest - this.Cam.GlobalPosition).Normalized();
      var eSpot = this.Cam.GlobalPosition + dirM * FfFrontLineDistance;
      eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this.Enemy.Teleport(eSpot, Mathf.Pi);
      this.AimAxisAt(this.Enemy.RootPos + Vector3.Up * FfAimHeight);
      var aim = this.TorsoAimPoint();
      if (this.AimTarget == this.FfMate.Role || this.FfT > FfAimTimeoutSeconds)
      {
        Dbg.Print($"FFPROBE2 aim: target='{this.AimTarget}' (mate role '{this.FfMate.Role}') reticle={aim} player={this.Player.RootPos}"
          + $" mate={this.FfMate.Walker.RootPos}");
        this.FireSalvoVolley(aim, this.PodGunsL, this.PodGunsR);
        this.CurrentFfPhase = FfPhase.ResolveFront; this.FfT = 0f;
      }
    }
    else if (this.CurrentFfPhase == FfPhase.ResolveFront && this.FfT > FfResolveSeconds)
    {
      bool mateHit = PoolOf(this.FfMate) < this.FfMateHp0 - FfHpTolerance;
      bool enemyClean = this.EnemyPoolNow >= this.FfEnemyHp0 - FfHpTolerance;
      Dbg.Print($"FFPROBE2 mate {this.FfMateHp0:F0} -> {PoolOf(this.FfMate):F0}; enemy {this.FfEnemyHp0:F0} -> {this.EnemyPoolNow:F0}");
      Dbg.Print(mateHit && enemyClean ? "FFPROBE2 PASS" : "FFPROBE2 FAIL");
      this.GetTree().Quit(this.FfCase1 && mateHit && enemyClean ? 0 : 1);
    }
  }

}
