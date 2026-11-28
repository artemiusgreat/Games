using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateRangeTest(float dt)
  {
    this._rgT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    var chest = this._enemy.RootPos + Vector3.Up * RgChestAimHeight;
    if (this._rgPhase == RangePhase.FarLaser && this._rgT > RgFarSeconds)
    {
      this._camMode = CamMode.Chase;
      float d0 = this._player.RootPos.DistanceTo(this._enemy.RootPos);
      this.AimAxisAt(chest);
      this._rgHp0 = this._hpEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"RANGE A fired: dist={d0:F0} enemyHp={this._rgHp0:F0} (Large Laser range 600 - must NOT reach)");
      this._rgPhase = RangePhase.CheckFar; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.CheckFar && this._rgT > RgCheckFarSeconds)
    {
      if (this._hpEnemy < this._rgHp0 - RgHpEpsilon)
      { Dbg.Err($"RANGE FAIL A: laser damaged the enemy past its range ({this._rgHp0:F0} -> {this._hpEnemy:F0})"); this.GetTree().Quit(1); return; }
      Dbg.Print("RANGE A PASS: no damage beyond range");
      var home = PadWorld(0);
      var dirIn = (home - this._enemy.RootPos); dirIn.Y = 0f; dirIn = dirIn.Normalized();
      var spot = this._enemy.RootPos + dirIn * RgFarSpotDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._player.Teleport(spot, RiderWalker.YawOf(-dirIn));
      this._rgPhase = RangePhase.StageNear; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.StageNear && this._rgT > RgStageNearSeconds)
    {
      // Stage B on open ground: buildings and trees block
      // lanes at random in the mission world, so teleport
      // the enemy around a fan of spots 180u out until the
      // game's own cast (at the weapon's own 600 reach)
      // confirms a clear line to it, then fire.
      float ang = this._rgTry * Mathf.DegToRad(RgNearAngleStepDeg);
      var dirE = (this._enemy.RootPos - this._player.RootPos); dirE.Y = 0f; dirE = dirE.Normalized();
      var spot = this._player.RootPos + dirE.Rotated(Vector3.Up, ang) * RgNearSpotDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._enemy.Teleport(spot, RiderWalker.YawOf(-dirE.Rotated(Vector3.Up, ang)));
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * RgChestAimHeight);
      var los = this._hit.Ray(this._cam.GlobalPosition, this.AimDirWorld(), RgLosRayLength, Roles.Player);
      if (!los.Hit || los.Target != Roles.Enemy)
      {
        if (++this._rgTry > 10) { Dbg.Err("RANGE FAIL B: no clear lane found for staging"); this.GetTree().Quit(1); }
        this._rgT = 0f;
        return;
      }
      this._rgHp0 = this._hpEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"RANGE B fired at 180u (lane try {this._rgTry}), enemyHp={this._rgHp0:F0} (must drop)");
      this._rgPhase = RangePhase.CheckNear; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.CheckNear && this._rgT > RgCheckNearSeconds)
    {
      if (this._hpEnemy > this._rgHp0 - RgHpEpsilon) { Dbg.Err("RANGE FAIL B: laser did no damage inside its range"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE B PASS: hp {this._rgHp0:F0} -> {this._hpEnemy:F0}");
      this._rgHp0 = this._hpEnemy;
      // Re-stage base-to-base (1074u) for the missile
      // clamp: the LRM's Sarna range is 1000, so from the
      // home pad the salvo must fall ~74u short of the
      // enemy base. No lane search - it just must not arrive.
      var homeC = PadWorld(0); homeC.Y = Main.HeightAt(homeC.X, homeC.Z);
      var baseC = PadWorld(1); baseC.Y = Main.HeightAt(baseC.X, baseC.Z);
      var dirC = (baseC - homeC); dirC.Y = 0f; dirC = dirC.Normalized();
      this._player.Teleport(homeC, RiderWalker.YawOf(dirC));
      this._enemy.Teleport(baseC, RiderWalker.YawOf(-dirC));
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * RgChestAimHeight);
      this.FireLrmSalvo(this.TorsoAimPoint());
      Dbg.Print("RANGE C salvo fired base-to-base at 1074u (LRM range 1000 - must fall short)");
      this._rgPhase = RangePhase.MissileCheck; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.MissileCheck && this._rgT > RgMissileSeconds)
    {
      if (this._hpEnemy < this._rgHp0 - RgHpEpsilon) { Dbg.Err("RANGE FAIL C: rockets reached past their range"); this.GetTree().Quit(1); return; }
      if (this._rocketsLaunched == 0) { Dbg.Err("RANGE FAIL C: no rockets launched"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE C PASS: {this._rocketsLaunched} rockets, enemy untouched");
      this._player.AimPitchWide = RgMissilePitch; // climbs clear of the proven laser lane - only the range cap may end this flight
      this.UpdateCamera(0f);
      int before = this._shots.Count;
      this.FireAutocannon(this.TorsoAimPoint());
      if (this._shots.Count <= before) { Dbg.Err("RANGE FAIL D: no shell"); this.GetTree().Quit(1); return; }
      // The volley also fires the rider's machine guns
      // (85 u/s - an early run tracked one of those by
      // mistake and watched IT burn out at its own cap).
      // Track the fast shell: the autocannon's.
      this._rgShell = null;
      for (int i = before; i < this._shots.Count; i++)
      {
        if (this._shots[i].Vel.Length() > RgShellMinSpeed)
        {
          this._rgShell = this._shots[i];
        }
      }

      if (this._rgShell == null) { Dbg.Err("RANGE FAIL D: no autocannon shell in the volley"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE D tracking the autocannon shell (speed {this._rgShell.Vel.Length():F0})");
      this._rgOrigin = this._cam.GlobalPosition; this._rgDir = this._aimDir;
      this._rgPhase = RangePhase.TrackShell; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.TrackShell)
    {
      this.RangeTrackShell();
    }
    if (this._rgT > RgPhaseTimeoutSeconds && this._rgPhase < RangePhase.TrackShell) { Dbg.Err("RANGE FAIL: phase timeout"); this.GetTree().Quit(1); }
  }

  private void RangeTrackShell()
  {
    // The shared step removes a dead shell the same frame
    // it dies, so track the last live along-axis reading
    // and judge the burnout from it.
    bool gone = this._rgShell == null || this._rgShell.Dead || !this._shots.Contains(this._rgShell);
    if (!gone)
    {
      this._rgLastAlong = (this._rgShell.GlobalPosition - this._rgOrigin).Dot(this._rgDir);
      if (this._rgT > RgTrackTimeoutSeconds) { Dbg.Err("RANGE FAIL D: timeout"); this.GetTree().Quit(1); }
    }
    else
    {
      Dbg.Print($"RANGE D: shell end along={this._rgLastAlong:F0}u (autocannon range 600)");
      if (this._rgLastAlong < RgBurnoutMinAlong
        || this._rgLastAlong > RgBurnoutMaxAlong) { Dbg.Err("RANGE FAIL D: burnout off the weapon's range"); this.GetTree().Quit(1); return; }
      Dbg.Print("RANGE TEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateLongshotTest(float dt)
  {
    this._lsT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._lsPhase == LongshotPhase.Stage && this._lsT > LsStageSeconds)
    {
      var toEnemy = this._enemy.RootPos - this._player.RootPos; toEnemy.Y = 0f;
      this._playerYaw = RiderWalker.YawOf(toEnemy);
      this._player.TorsoTwist = 0f;
      this._player.AimPitchWide = LsStagePitch;
      this._camMode = CamMode.Chase;
      Dbg.Print($"LONGSHOT staged: distToEnemy={toEnemy.Length():F0}u pitch=2deg");
      this._lsPhase = LongshotPhase.Fire; this._lsT = 0f;
    }
    else if (this._lsPhase == LongshotPhase.Fire && this._lsT > LsFireSeconds)
    {
      this.UpdateCamera(0f);
      var ap = this.TorsoAimPoint();
      if (!this._aimParallel && this._player.AimPitchWide < LsParallelPitchMax)
      {
        // Something pokes into the cast - raise the line
        // once and retry, the case under test is the
        // no-hit one.
        this._player.AimPitchWide = LsRetryPitch; this._lsT = 0f;
        Dbg.Print("LONGSHOT retrying with a higher line (cast was blocked)");
        return;
      }
      int before = this._shots.Count;
      this.FireAutocannon(ap);
      if (this._shots.Count <= before) { Dbg.Err("LONGSHOT FAIL: no shell spawned"); this.GetTree().Quit(1); return; }
      // Track the autocannon shell, not the volley's last
      // shell: the same slot also fires the rider's machine
      // guns, whose shells (85 u/s) burn out at their own
      // 200u range - tracking one of those reads as a
      // vanish at ~200u. (The range test learned this first.)
      this._lsProj = null;
      for (int i = before; i < this._shots.Count; i++)
      {
        if (this._shots[i].Vel.Length() > LsShellMinSpeed)
        {
          this._lsProj = this._shots[i];
        }
      }

      if (this._lsProj == null) { Dbg.Err("LONGSHOT FAIL: no autocannon shell in the volley"); this.GetTree().Quit(1); return; }
      this._lsOrigin = this._cam.GlobalPosition;
      this._lsDir = this._aimDir;
      var rel0 = this._lsProj.GlobalPosition - this._lsOrigin;
      float perp0 = (rel0 - this._lsDir * rel0.Dot(this._lsDir)).Length();
      Dbg.Print($"LONGSHOT fired: parallel={this._aimParallel} muzzlePerp={perp0:F2}u");
      this._lsPhase = LongshotPhase.Track; this._lsT = 0f;
    }
    else if (this._lsPhase == LongshotPhase.Track)
    {
      // The shell now burns out at its 600u range (owner's
      // per-weapon caps), and under llvmpipe a frame can
      // step ~100u of flight - the shell may die between
      // the last sub-600 sample and the next. Judge from
      // the last live sample projected to burnout: death
      // along = along + speed x remaining life (straight
      // flight), perp from that same sample.
      bool gone = this._lsProj == null || this._lsProj.Dead || !this._shots.Contains(this._lsProj);
      if (!gone)
      {
        var rel = this._lsProj.GlobalPosition - this._lsOrigin;
        this._lsLastAlong = rel.Dot(this._lsDir);
        this._lsLastPerp = (rel - this._lsDir * this._lsLastAlong).Length();
        this._lsDeathAlong = this._lsLastAlong + this._lsProj.Vel.Length() * this._lsProj.Life;
      }
      if ((!gone && this._lsLastAlong >= LsJudgeDistance) || (gone && this._lsDeathAlong >= LsJudgeDistance))
      {
        Dbg.Print($"LONGSHOT RESULT along={this._lsLastAlong:F0}u (burnout {(this._lsDeathAlong):F0}u) perp={this._lsLastPerp:F2}u");
        if (this._lsLastPerp > LsMaxPerp) { Dbg.Err("LONGSHOT FAIL: shell off the sight line"); this.GetTree().Quit(1); return; }
        Dbg.Print("LONGSHOT TEST DONE");
        this.GetTree().Quit(0);
      }
      if (gone) { Dbg.Err($"LONGSHOT FAIL: shell died at {this._lsDeathAlong:F0}u, before 600u"); this.GetTree().Quit(1); return; }
      if (this._lsT > LsTimeoutSeconds) { Dbg.Err("LONGSHOT FAIL: timeout"); this.GetTree().Quit(1); }
    }
  }

  private void UpdateFreezeTest(float dt)
  {
    if (!this._fzStaged)
    {
      this._fzStaged = true;
      this._fzSteps0 = -1; this._fzStepsFrozen = 0; this._fzMaxH = 0f; this._fzMaxY = 0f; this._fzWasAir = false;
      var hp = Main.SpawnPads[0];
      this._player.Teleport(new Vector3(hp.X, 0f, hp.Y - FreezeBackOff), 0f);
    }
    this._fzT += dt;
    // Cycle timeline (9s each): walk 1.5s, burn to empty
    // (~2.2s), coast/fall the rest.
    float ct = this._fzT % FreezeCycleSeconds;
    int cyc = (int)(this._fzT / FreezeCycleSeconds);
    this._player.SetDrive(1f, 0f);
    this._player.SetThrust(ct >= FreezeWalkSeconds && ct < FreezeBurnEndSeconds);
    bool air = this._player.Airborne;
    if (air && !this._fzWasAir && cyc == 0 && this._fzSteps0 < 0)
    {
      this._fzSteps0 = this._player.Steps;
    }

    if (air && this._fzSteps0 >= 0)
    {
      this._fzStepsFrozen = Mathf.Max(this._fzStepsFrozen, this._player.Steps - this._fzSteps0);
    }

    this._fzWasAir = air;
    this._fzMaxH = Mathf.Max(this._fzMaxH, this._player.JumpHeight);
    this._fzMaxY = Mathf.Max(this._fzMaxY, this._player.RootPos.Y);
    if (this._fzT > FreezeTotalSeconds)
    {
      Dbg.Print($"FREEZE stepsDuringFlight={this._fzStepsFrozen} maxJumpH={this._fzMaxH:F1} maxRootY={this._fzMaxY:F1} settleY={this._player.RootPos.Y:F1}"
        + $" settleSole={this._player.SoleLevel:F1}");
      // Settled = on the ground HERE, not at an absolute
      // height: the original staging plaza was the flat
      // Harbor floor at 0; on the standard terrain the
      // rider ends wherever the cycles carried it, so the
      // settle term reads the ground under its feet.
      float groundY = Main.HeightAt(this._player.RootPos.X, this._player.RootPos.Z);
      if (this._fzSteps0 >= 0 && this._fzStepsFrozen == 0 && this._fzMaxH > FreezeMinJumpHeight && this._fzMaxY < FreezeMaxRootY && !this._player.Airborne
        && this._player.RootPos.Y <= groundY + FreezeSettleMaxY)
      { Dbg.Print("FREEZE PASS: no steps in flight, no altitude ratchet, lands every cycle"); this.GetTree().Quit(0); return; }
      Dbg.Err("FREEZE FAIL"); this.GetTree().Quit(1);
    }
  }

  private void UpdateMissionTest(float dt)
  {
    this._mPhaseT += dt;
    if (this._mPhase == MissionPhase.WorldAudit && this._mPhaseT > MAuditSeconds)
    {
      Dbg.Print($"MISSION WORLD size={Main.TerrainSize} segs={Main.TerrainSegs} bound={WorldConfig.WorldBound}");
      for (int i = 0; i < Main.SpawnPads.Length; i++)
      {
        var pad = Main.SpawnPads[i];
        float hc = Main.HeightAt(pad.X, pad.Y);
        float dev = 0f;
        for (int k = 0; k < MBaseRingSteps; k++)
        {
          float a = k / (float)MBaseRingSteps * Mathf.Tau;
          dev = Mathf.Max(dev, Mathf.Abs(Main.HeightAt(pad.X + Mathf.Cos(a) * MBaseRingRadius, pad.Y + Mathf.Sin(a) * MBaseRingRadius) - hc));
        }
        Dbg.Print($"MISSION BASE {i} pad=({pad.X:F0},{pad.Y:F0}) h={hc:F2} maxDevR20={dev:F3}");
        if (dev > MBaseFlatTolerance) { Dbg.Err("MISSION FAIL: base plateau not flat"); this.GetTree().Quit(1); return; }
      }
      this._mDistE0 = this._enemy.RootPos.DistanceTo(this._player.RootPos);
      this._mDistF0 = this._foe != null ? this._foe.Walker.RootPos.DistanceTo(this._player.RootPos) : 0f;
      this._mEnemyStart = this._enemy.RootPos; this._mFoeStart = this._foe?.Walker.RootPos ?? Vector3.Zero;
      Dbg.Print($"MISSION PATROL start: enemy distToPlayer={this._mDistE0:F0} foe distToPlayer={this._mDistF0:F0}");
      this.QueueCapture(ProofDir + "mission_base.png", CaptureTags.MBase, CamMode.MissionBase, () =>
            this.QueueCapture(ProofDir + "mission_vista.png", CaptureTags.MVista, CamMode.MissionVista, () =>
            this.QueueCapture(ProofDir + "gate_sky.png", CaptureTags.GSky, CamMode.Gatesky, () =>
            {
              // AOT_SLOPE=1: two extra staged portraits of the
              // center relief (the owner's streaked-mountains
              // screenshot), then quit - the patrol/aggro
              // phases below are not part of a portrait run.
              if (EnvVars.Flag(EnvVars.Slope))
              {
                this.QueueCapture(ProofDir + "slope_vista.png", CaptureTags.SlopeVista, CamMode.SlopeVista, () =>
                    this.QueueCapture(ProofDir + "slope_close.png", CaptureTags.SlopeClose, CamMode.SlopeClose, () =>
                    { Dbg.Print("SLOPE SHOTS DONE"); this.GetTree().Quit(0); }));
                return;
              }
              this._mPhase = MissionPhase.Patrol; this._mPhaseT = 0f;
            })));
      this._mPhase = MissionPhase.CapturesPending;
    }
    else if (this._mPhase == MissionPhase.Patrol)
    {
      // Patrol phase: the player holds at home, 1074u away.
      // Both defenders must MOVE (patrol) yet STAY at their
      // own bases - the old march assertion is inverted.
      this._player.SetDrive(this._playerYaw, 0f);
      this.UpdateEnemyAI(dt);                 // test branches drive the AI themselves (cf. FFA test)
      if (this._foe != null)
      {
        this.UpdateFoeAI(dt);
      }
      // Ground-contact audit (owner, 2026-11-15: patrolling
      // riders' legs "don't touch the ground"): planted feet
      // must read toe AND heel at ~0; swing feet show their
      // clearance and the patrol speed for context.
      this._mDumpT += dt;
      if (this._mDumpT > MDumpIntervalSeconds)
      {
        this._mDumpT = 0f;
        AuditPatrol("ENEMY", this._enemy, this._partsEnemy);
        if (this._foe != null)
        {
          AuditPatrol("FOE", this._foe.Walker, this._foe.Parts);
        }
      }
      this._mMaxDisp = Mathf.Max(this._mMaxDisp, this._enemy.RootPos.DistanceTo(this._mEnemyStart));
      this._mMaxHome = Mathf.Max(this._mMaxHome, this._enemy.RootPos.DistanceTo(PadWorld(1)));
      if (this._foe != null)
      {
        this._mMaxHomeF = Mathf.Max(this._mMaxHomeF, this._foe.Walker.RootPos.DistanceTo(PadWorld(2)));
      }

      if (this._mPhaseT > MPatrolSeconds)
      {
        Dbg.Print($"MISSION PATROL end: enemy maxDisp={this._mMaxDisp:F0}u maxDistFromHome={this._mMaxHome:F0}u; foe maxDistFromHome={this._mMaxHomeF:F0}u");
        if (this._mMaxDisp < MPatrolMinDisplacement) { Dbg.Err("MISSION FAIL: enemy did not patrol"); this.GetTree().Quit(1); return; }
        if (this._mMaxHome > MBaseLeashRadius
          || this._mMaxHomeF > MBaseLeashRadius) { Dbg.Err("MISSION FAIL: a defender left its base"); this.GetTree().Quit(1); return; }
        // Aggro phase: put the player 190u from the enemy
        // base - inside the 260u aggro ring - and watch the
        // defender come out to fight.
        var home = PadWorld(1);
        var dirIn = (Vector3.Zero - home); dirIn.Y = 0f; dirIn = dirIn.Normalized();
        var spot = home + dirIn * MAggroTeleportDistance;
        spot.Y = Main.HeightAt(spot.X, spot.Z);
        this._player.Teleport(spot, RiderWalker.YawOf(-dirIn));
        this._mAggroD0 = this._enemy.RootPos.DistanceTo(this._player.RootPos);
        Dbg.Print($"MISSION AGGRO start: player teleported, enemy distToPlayer={this._mAggroD0:F0}");
        this._mPhase = MissionPhase.Aggro; this._mPhaseT = 0f;
      }
    }
    else if (this._mPhase == MissionPhase.Aggro)
    {
      this._player.SetDrive(this._playerYaw, 0f);
      this.UpdateEnemyAI(dt);
      if (this._foe != null)
      {
        this.UpdateFoeAI(dt);
      }

      if (this._mPhaseT > MAggroSeconds)
      {
        float dE = this._enemy.RootPos.DistanceTo(this._player.RootPos);
        Dbg.Print($"MISSION AGGRO end: enemy distToPlayer {this._mAggroD0:F0}->{dE:F0}");
        if (dE > this._mAggroD0 - MAggroMinApproach) { Dbg.Err("MISSION FAIL: defender did not engage the player"); this.GetTree().Quit(1); return; }
        Dbg.Print("MISSION TEST DONE");
        this.GetTree().Quit(0);
      }
    }
    if (this._mPhaseT > MTimeoutSeconds && this._mPhase != MissionPhase.CapturesPending) { Dbg.Err("MISSION FAIL: timeout"); this.GetTree().Quit(1); }
  }

  private static void AuditPatrol(string tag, RiderWalker w, RiderParts parts)
  {
    var joints = w.DebugLegJoints();
    var fwdW = RiderWalker.HeadingVec(w.LegsYaw);
    for (int i = 0; i < 2; i++)
    {
      PartId partId = i == 0 ? PartId.LegL : PartId.LegR;
      string side = i == 0 ? "L" : "R";
      if (joints[i].Item5)
      {
        var pg = parts.FootPitchGaps(partId, joints[i].Item4, fwdW);
        Dbg.Print($"PATROL {tag} {side} PLANTED toe={pg.Toe:F3} heel={pg.Heel:F3} soleDiff={w.MaxPlantedDiff():F3} speed={w.Speed:F2}");
      }
      else
      {
        float gap = parts.FootVisualGap(partId);
        Dbg.Print($"PATROL {tag} {side} SWING clearance={gap:F3} stepT={joints[i].Item6:F2} speed={w.Speed:F2}");
      }
    }
  }

  private void UpdatePointTest(float dt)
  {
    this._aimPoint = this.TorsoAimPoint();
    this._pointT += dt;
    if (this._pointStage == PointStageNone)
    {
      if (this._pointNext >= this.ActivePointRanges.Length)
      {
        Dbg.Print("POINTTEST DONE");
        this.GetTree().Quit(0);
        this._pointStage = PointStageDone;
        return;
      }
      int idx = this._pointNext;
      this._pointStage = idx;
      float r = this.ActivePointRanges[idx];
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, r), r), 0f); // yaw 0 faces -Z (the mesa) directly - no staging turn to pollute the early samples
      float foeZ = PointFoeOffsetZ;
      if (this._pointClose) { foeZ = PointFoeCloseZ; }
      else if (this._pointCenter) { foeZ = 0f; }
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, foeZ), foeZ), 0f);
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      // round 27: sweep the FULL wide travel - under center-crosshair aiming a close top-edge target is crossed at NEGATIVE pitch (the camera hovers above its
      // chest)
      this._pointPitch = PointPitchStart;
      this._pointDbgNext = PointPitchDbgStart;
      this._pointBest = PointBestUnmeasured;
      this._pointBestPitch = 0f;
      this._pointT = 0f;
      Dbg.Print($"POINTTEST staged {(this._pointHector ? RiderSpecs.AvailableRiders[1].Id : RiderSpecs.AvailableRiders[0].Id)} r={r:F0} labOpen={this._labOpen}"
        + $" camMode={this._camMode} frozen={this._frozen} playerSpec={this._playerSpec.Id}");
      return;
    }
    if (this._pointStage >= 0)
    {
      if (this._pointT < PointSettleSeconds)
      {
        return; // settle after the teleport
      }

      if (this._pointPitch <= PointSweepStartPitch)
      {
        Dbg.Print($"POINTSWEEP start stage={this._pointStage} walk={this._pointWalk} dbgNext={this._pointDbgNext:F2}");
      }

      if (this._pointWalk)
      {
        this._player.SetDrive(0f, PointWalkDriveSpeed); // yaw 0 faces -Z: toward the mesa from the +Z stands (HeadingVec = (-sin, -cos))
      }

      this._player.AimPitchWide = this._pointPitch;
      this._player.TorsoPitch = this._pointPitch;
      var chest = this._enemy.RootPos + Vector3.Up * (this._enemySpec.Height * PointChestHeightFactor);
      bool chestBehind = this._cam.IsPositionBehind(chest);
      var fs = this._cam.UnprojectPosition(chest);
      var ctrP = this.GetViewport().GetVisibleRect().Size * 0.5f;
      if ((this._pointStage == 0 || this._pointStage == this.ActivePointRanges.Length - 1) && this._pointPitch >= this._pointDbgNext)
      {
        this._pointDbgNext += PointPitchDbgStep;
        Dbg.Print($"POINTDBG w={this._pointWalk} p={this._pointPitch:F2} behind={chestBehind} ctr=({ctrP.X:F0},{ctrP.Y:F0}) "
          + $"chest=({fs.X:F0},{fs.Y:F0}) legsYaw={this._player.LegsYaw:F2} torsoYaw={this._player.TorsoYawWorld:F2} "
          + $"root={this._player.RootPos} spd={this._player.Speed:F1} camPos={this._cam.GlobalPosition} retPt={this._reticlePoint}");
      }
      if (!chestBehind)
      {
        float d = (fs - ctrP).Length();
        if (d < this._pointBest) { this._pointBest = d; this._pointBestPitch = this._pointPitch; }
      }
      this._pointPitch += PointPitchStep;
      if (this._pointPitch > PointPitchEnd)
      {
        int idx = this._pointStage;
        float r = this.ActivePointRanges[idx];
        Dbg.Print($"POINTTEST {(this._pointHector ? RiderSpecs.AvailableRiders[1].Id : RiderSpecs.AvailableRiders[0].Id)} stand r={r:F0}"
          + $" bestCenterMiss={this._pointBest:F0}px at pitch {this._pointBestPitch:F2} " +
            (this._pointBest <= PointReachableTolerance ? "REACHABLE" : "UNREACHABLE - the crosshair never lands on the hilltop chest"));
        this._pointNext = idx + 1;
        this._pointStage = PointStageNone;
      }
    }
  }

}
