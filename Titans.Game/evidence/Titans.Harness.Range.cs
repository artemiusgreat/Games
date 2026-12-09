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
    this.RgT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    var chest = this.Enemy.RootPos + Vector3.Up * RgChestAimHeight;
    if (this.RgPhase == RangePhase.FarLaser && this.RgT > RgFarSeconds)
    {
      this.CamMode = CamMode.Chase;
      float d0 = this.Player.RootPos.DistanceTo(this.Enemy.RootPos);
      this.AimAxisAt(chest);
      this.RgHp0 = this.HpEnemy + this.ShieldEnemy; // combined pool (shield + hull) since 2026-12-07
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"RANGE A fired: dist={d0:F0} enemyHp={this.RgHp0:F0} (Large Laser range 750 - must NOT reach)");
      this.RgPhase = RangePhase.CheckFar; this.RgT = 0f;
    }
    else if (this.RgPhase == RangePhase.CheckFar && this.RgT > RgCheckFarSeconds)
    {
      if (this.EnemyPoolNow < this.RgHp0 - RgHpEpsilon)
      { Dbg.Err($"RANGE FAIL A: laser damaged the enemy past its range ({this.RgHp0:F0} -> {this.EnemyPoolNow:F0})"); this.GetTree().Quit(1); return; }
      Dbg.Print("RANGE A PASS: no damage beyond range");
      var home = PadWorld(0);
      var dirIn = (home - this.Enemy.RootPos); dirIn.Y = 0f; dirIn = dirIn.Normalized();
      var spot = this.Enemy.RootPos + dirIn * RgFarSpotDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this.Player.Teleport(spot, RiderWalker.YawOf(-dirIn));
      this.RgPhase = RangePhase.StageNear; this.RgT = 0f;
    }
    else if (this.RgPhase == RangePhase.StageNear && this.RgT > RgStageNearSeconds)
    {
      // Stage B on open ground: buildings and trees block
      // lanes at random in the mission world, so teleport
      // the enemy around a fan of spots 180u out until the
      // game's own cast (at the weapon's own 600 reach)
      // confirms a clear line to it, then fire.
      float ang = this.RgTry * Mathf.DegToRad(RgNearAngleStepDeg);
      var dirE = (this.Enemy.RootPos - this.Player.RootPos); dirE.Y = 0f; dirE = dirE.Normalized();
      var spot = this.Player.RootPos + dirE.Rotated(Vector3.Up, ang) * RgNearSpotDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this.Enemy.Teleport(spot, RiderWalker.YawOf(-dirE.Rotated(Vector3.Up, ang)));
      this.AimAxisAt(this.Enemy.RootPos + Vector3.Up * RgChestAimHeight);
      var los = this.Hit.Ray(this.Cam.GlobalPosition, this.AimDirWorld(), RgLosRayLength, Roles.Player);
      if (!los.Hit || los.Target != Roles.Enemy)
      {
        if (++this.RgTry > 10) { Dbg.Err("RANGE FAIL B: no clear lane found for staging"); this.GetTree().Quit(1); }
        this.RgT = 0f;
        return;
      }
      this.RgHp0 = this.HpEnemy + this.ShieldEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"RANGE B fired at 180u (lane try {this.RgTry}), enemyHp={this.RgHp0:F0} (must drop)");
      this.RgPhase = RangePhase.CheckNear; this.RgT = 0f;
    }
    else if (this.RgPhase == RangePhase.CheckNear && this.RgT > RgCheckNearSeconds)
    {
      if (this.EnemyPoolNow > this.RgHp0 - RgHpEpsilon) { Dbg.Err("RANGE FAIL B: laser did no damage inside its range"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE B PASS: hp {this.RgHp0:F0} -> {this.EnemyPoolNow:F0}");
      this.RgHp0 = this.HpEnemy + this.ShieldEnemy;
      // Re-stage base-to-base (1074u) for the missile
      // reach: the LRM's shipped range is 1500u (spec
      // 1.5 km), so from the home pad the salvo MUST
      // arrive - the old "range 1000" fall-short premise
      // was stale against the data, and no fall-short is
      // demonstrable on this map (max separation ~1074u
      // < 1500u). The range cap itself is covered by
      // phase D's shell burnout and the LaunchRocket clamp.
      var homeC = PadWorld(0); homeC.Y = Main.HeightAt(homeC.X, homeC.Z);
      var baseC = PadWorld(1); baseC.Y = Main.HeightAt(baseC.X, baseC.Z);
      var dirC = (baseC - homeC); dirC.Y = 0f; dirC = dirC.Normalized();
      this.Player.Teleport(homeC, RiderWalker.YawOf(dirC));
      this.Enemy.Teleport(baseC, RiderWalker.YawOf(-dirC));
      this.AimAxisAt(this.Enemy.RootPos + Vector3.Up * RgChestAimHeight);
      this.FireLrmSalvo(this.TorsoAimPoint());
      Dbg.Print("RANGE C salvo fired base-to-base at 1074u (LRM range 1500 - must reach)");
      this.RgPhase = RangePhase.MissileCheck; this.RgT = 0f;
    }
    else if (this.RgPhase == RangePhase.MissileCheck && this.RgT > RgMissileSeconds)
    {
      if (this.EnemyPoolNow > this.RgHp0 - RgHpEpsilon) { Dbg.Err("RANGE FAIL C: LRM salvo did not reach inside its range"); this.GetTree().Quit(1); return; }
      if (this.RocketsLaunched == 0) { Dbg.Err("RANGE FAIL C: no rockets launched"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE C PASS: {this.RocketsLaunched} rockets reached at 1074u (LRM range 1500), pool {this.RgHp0:F0} -> {this.EnemyPoolNow:F0}");
      this.Player.AimPitchWide = RgMissilePitch; // climbs clear of the proven laser lane - only the range cap may end this flight
      this.UpdateCamera(0f);
      int before = this.Shots.Count;
      this.FireAutocannon(this.TorsoAimPoint());
      if (this.Shots.Count <= before) { Dbg.Err("RANGE FAIL D: no shell"); this.GetTree().Quit(1); return; }
      // The volley also fires the rider's machine guns
      // (85 u/s - an early run tracked one of those by
      // mistake and watched IT burn out at its own cap).
      // Track the fast shell: the autocannon's.
      this.RgShell = null;
      for (int i = before; i < this.Shots.Count; i++)
      {
        if (this.Shots[i].Vel.Length() > RgShellMinSpeed)
        {
          this.RgShell = this.Shots[i];
        }
      }

      if (this.RgShell == null) { Dbg.Err("RANGE FAIL D: no autocannon shell in the volley"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE D tracking the autocannon shell (speed {this.RgShell.Vel.Length():F0})");
      this.RgOrigin = this.Cam.GlobalPosition; this.RgDir = this.AimDir;
      this.RgPhase = RangePhase.TrackShell; this.RgT = 0f;
    }
    else if (this.RgPhase == RangePhase.TrackShell)
    {
      this.RangeTrackShell();
    }
    if (this.RgT > RgPhaseTimeoutSeconds && this.RgPhase < RangePhase.TrackShell) { Dbg.Err("RANGE FAIL: phase timeout"); this.GetTree().Quit(1); }
  }

  private void RangeTrackShell()
  {
    // The shared step removes a dead shell the same frame
    // it dies, so track the last live along-axis reading
    // and judge the burnout from it.
    bool gone = this.RgShell == null || this.RgShell.Dead || !this.Shots.Contains(this.RgShell);
    if (!gone)
    {
      this.RgLastAlong = (this.RgShell.GlobalPosition - this.RgOrigin).Dot(this.RgDir);
      if (this.RgT > RgTrackTimeoutSeconds) { Dbg.Err("RANGE FAIL D: timeout"); this.GetTree().Quit(1); }
    }
    else
    {
      Dbg.Print($"RANGE D: shell end along={this.RgLastAlong:F0}u (autocannon range 600)");
      if (this.RgLastAlong < RgBurnoutMinAlong
        || this.RgLastAlong > RgBurnoutMaxAlong) { Dbg.Err("RANGE FAIL D: burnout off the weapon's range"); this.GetTree().Quit(1); return; }
      Dbg.Print("RANGE TEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateLongshotTest(float dt)
  {
    this.LsT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    if (this.LsPhase == LongshotPhase.Stage && this.LsT > LsStageSeconds)
    {
      var toEnemy = this.Enemy.RootPos - this.Player.RootPos; toEnemy.Y = 0f;
      this.PlayerYaw = RiderWalker.YawOf(toEnemy);
      this.Player.TorsoTwist = 0f;
      this.Player.AimPitchWide = LsStagePitch;
      this.CamMode = CamMode.Chase;
      Dbg.Print($"LONGSHOT staged: distToEnemy={toEnemy.Length():F0}u pitch=2deg");
      this.LsPhase = LongshotPhase.Fire; this.LsT = 0f;
    }
    else if (this.LsPhase == LongshotPhase.Fire && this.LsT > LsFireSeconds)
    {
      this.UpdateCamera(0f);
      var ap = this.TorsoAimPoint();
      if (!this.AimParallel && this.Player.AimPitchWide < LsParallelPitchMax)
      {
        // Something pokes into the cast - raise the line
        // once and retry, the case under test is the
        // no-hit one.
        this.Player.AimPitchWide = LsRetryPitch; this.LsT = 0f;
        Dbg.Print("LONGSHOT retrying with a higher line (cast was blocked)");
        return;
      }
      int before = this.Shots.Count;
      this.FireAutocannon(ap);
      if (this.Shots.Count <= before) { Dbg.Err("LONGSHOT FAIL: no shell spawned"); this.GetTree().Quit(1); return; }
      // Track the autocannon shell, not the volley's last
      // shell: the same slot also fires the rider's machine
      // guns, whose shells (85 u/s) burn out at their own
      // 200u range - tracking one of those reads as a
      // vanish at ~200u. (The range test learned this first.)
      this.LsProj = null;
      for (int i = before; i < this.Shots.Count; i++)
      {
        if (this.Shots[i].Vel.Length() > LsShellMinSpeed)
        {
          this.LsProj = this.Shots[i];
        }
      }

      if (this.LsProj == null) { Dbg.Err("LONGSHOT FAIL: no autocannon shell in the volley"); this.GetTree().Quit(1); return; }
      this.LsOrigin = this.Cam.GlobalPosition;
      this.LsDir = this.AimDir;
      var rel0 = this.LsProj.GlobalPosition - this.LsOrigin;
      float perp0 = (rel0 - this.LsDir * rel0.Dot(this.LsDir)).Length();
      Dbg.Print($"LONGSHOT fired: parallel={this.AimParallel} muzzlePerp={perp0:F2}u");
      this.LsPhase = LongshotPhase.Track; this.LsT = 0f;
    }
    else if (this.LsPhase == LongshotPhase.Track)
    {
      // The shell now burns out at its 600u range (owner's
      // per-weapon caps), and under llvmpipe a frame can
      // step ~100u of flight - the shell may die between
      // the last sub-600 sample and the next. Judge from
      // the last live sample projected to burnout: death
      // along = along + speed x remaining life (straight
      // flight), perp from that same sample.
      bool gone = this.LsProj == null || this.LsProj.Dead || !this.Shots.Contains(this.LsProj);
      if (!gone)
      {
        var rel = this.LsProj.GlobalPosition - this.LsOrigin;
        this.LsLastAlong = rel.Dot(this.LsDir);
        this.LsLastPerp = (rel - this.LsDir * this.LsLastAlong).Length();
        this.LsDeathAlong = this.LsLastAlong + this.LsProj.Vel.Length() * this.LsProj.Life;
      }
      if ((!gone && this.LsLastAlong >= LsJudgeDistance) || (gone && this.LsDeathAlong >= LsJudgeDistance))
      {
        Dbg.Print($"LONGSHOT RESULT along={this.LsLastAlong:F0}u (burnout {(this.LsDeathAlong):F0}u) perp={this.LsLastPerp:F2}u");
        if (this.LsLastPerp > LsMaxPerp) { Dbg.Err("LONGSHOT FAIL: shell off the sight line"); this.GetTree().Quit(1); return; }
        Dbg.Print("LONGSHOT TEST DONE");
        this.GetTree().Quit(0);
      }
      if (gone) { Dbg.Err($"LONGSHOT FAIL: shell died at {this.LsDeathAlong:F0}u, before 600u"); this.GetTree().Quit(1); return; }
      if (this.LsT > LsTimeoutSeconds) { Dbg.Err("LONGSHOT FAIL: timeout"); this.GetTree().Quit(1); }
    }
  }

  private void UpdateFreezeTest(float dt)
  {
    if (!this.FzStaged)
    {
      this.FzStaged = true;
      this.FzSteps0 = -1; this.FzStepsFrozen = 0; this.FzMaxH = 0f; this.FzMaxY = 0f; this.FzWasAir = false;
      var hp = Main.SpawnPads[0];
      this.Player.Teleport(new Vector3(hp.X, 0f, hp.Y - FreezeBackOff), 0f);
    }
    this.FzT += dt;
    // Cycle timeline (9s each): walk 1.5s, burn to empty
    // (~2.2s), coast/fall the rest.
    float ct = this.FzT % FreezeCycleSeconds;
    int cyc = (int)(this.FzT / FreezeCycleSeconds);
    this.Player.SetDrive(1f, 0f);
    this.Player.SetThrust(ct >= FreezeWalkSeconds && ct < FreezeBurnEndSeconds);
    bool air = this.Player.Airborne;
    if (air && !this.FzWasAir && cyc == 0 && this.FzSteps0 < 0)
    {
      this.FzSteps0 = this.Player.Steps;
    }

    if (air && this.FzSteps0 >= 0)
    {
      this.FzStepsFrozen = Mathf.Max(this.FzStepsFrozen, this.Player.Steps - this.FzSteps0);
    }

    this.FzWasAir = air;
    this.FzMaxH = Mathf.Max(this.FzMaxH, this.Player.JumpHeight);
    this.FzMaxY = Mathf.Max(this.FzMaxY, this.Player.RootPos.Y);
    if (this.FzT > FreezeTotalSeconds)
    {
      Dbg.Print($"FREEZE stepsDuringFlight={this.FzStepsFrozen} maxJumpH={this.FzMaxH:F1} maxRootY={this.FzMaxY:F1} settleY={this.Player.RootPos.Y:F1}"
        + $" settleSole={this.Player.SoleLevel:F1}");
      // Settled = on the ground HERE, not at an absolute
      // height: the original staging plaza was the flat
      // Harbor floor at 0; on the standard terrain the
      // rider ends wherever the cycles carried it, so the
      // settle term reads the ground under its feet.
      float groundY = Main.HeightAt(this.Player.RootPos.X, this.Player.RootPos.Z);
      if (this.FzSteps0 >= 0 && this.FzStepsFrozen == 0 && this.FzMaxH > FreezeMinJumpHeight && this.FzMaxY < FreezeMaxRootY && !this.Player.Airborne
        && this.Player.RootPos.Y <= groundY + FreezeSettleMaxY)
      { Dbg.Print("FREEZE PASS: no steps in flight, no altitude ratchet, lands every cycle"); this.GetTree().Quit(0); return; }
      Dbg.Err("FREEZE FAIL"); this.GetTree().Quit(1);
    }
  }

  private void UpdateMissionTest(float dt)
  {
    this.MPhaseT += dt;
    if (this.MPhase == MissionPhase.WorldAudit && this.MPhaseT > MAuditSeconds)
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
      this.MDistE0 = this.Enemy.RootPos.DistanceTo(this.Player.RootPos);
      this.MDistF0 = this.Foe0 != null ? this.Foe0.Walker.RootPos.DistanceTo(this.Player.RootPos) : 0f;
      this.MEnemyStart = this.Enemy.RootPos; this.MFoeStart = this.Foe0?.Walker.RootPos ?? Vector3.Zero;
      Dbg.Print($"MISSION PATROL start: enemy distToPlayer={this.MDistE0:F0} foe distToPlayer={this.MDistF0:F0}");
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
              this.MPhase = MissionPhase.Patrol; this.MPhaseT = 0f;
            })));
      this.MPhase = MissionPhase.CapturesPending;
    }
    else if (this.MPhase == MissionPhase.Patrol)
    {
      // Patrol phase: the player holds at home, 1074u away.
      // Both defenders must MOVE (patrol) yet STAY at their
      // own bases - the old march assertion is inverted.
      this.Player.SetDrive(this.PlayerYaw, 0f);
      this.UpdateEnemyAI(dt);                 // test branches drive the AI themselves (cf. FFA test)
      if (this.Foe0 != null)
      {
        this.UpdateFoeAI(dt);
      }
      // Ground-contact audit (owner, 2026-11-15: patrolling
      // riders' legs "don't touch the ground"): planted feet
      // must read toe AND heel at ~0; swing feet show their
      // clearance and the patrol speed for context.
      this.MDumpT += dt;
      if (this.MDumpT > MDumpIntervalSeconds)
      {
        this.MDumpT = 0f;
        AuditPatrol("ENEMY", this.Enemy, this.PartsEnemy);
        if (this.Foe0 != null)
        {
          AuditPatrol("FOE", this.Foe0.Walker, this.Foe0.Parts);
        }
      }
      this.MMaxDisp = Mathf.Max(this.MMaxDisp, this.Enemy.RootPos.DistanceTo(this.MEnemyStart));
      this.MMaxHome = Mathf.Max(this.MMaxHome, this.Enemy.RootPos.DistanceTo(PadWorld(1)));
      if (this.Foe0 != null)
      {
        this.MMaxHomeF = Mathf.Max(this.MMaxHomeF, this.Foe0.Walker.RootPos.DistanceTo(PadWorld(2)));
      }

      if (this.MPhaseT > MPatrolSeconds)
      {
        Dbg.Print($"MISSION PATROL end: enemy maxDisp={this.MMaxDisp:F0}u maxDistFromHome={this.MMaxHome:F0}u; foe maxDistFromHome={this.MMaxHomeF:F0}u");
        if (this.MMaxDisp < MPatrolMinDisplacement) { Dbg.Err("MISSION FAIL: enemy did not patrol"); this.GetTree().Quit(1); return; }
        if (this.MMaxHome > MBaseLeashRadius
          || this.MMaxHomeF > MBaseLeashRadius) { Dbg.Err("MISSION FAIL: a defender left its base"); this.GetTree().Quit(1); return; }
        // Aggro phase: put the player 190u from the enemy
        // base - inside the 260u aggro ring - and watch the
        // defender come out to fight.
        var home = PadWorld(1);
        var dirIn = (Vector3.Zero - home); dirIn.Y = 0f; dirIn = dirIn.Normalized();
        var spot = home + dirIn * MAggroTeleportDistance;
        spot.Y = Main.HeightAt(spot.X, spot.Z);
        this.Player.Teleport(spot, RiderWalker.YawOf(-dirIn));
        this.MAggroD0 = this.Enemy.RootPos.DistanceTo(this.Player.RootPos);
        Dbg.Print($"MISSION AGGRO start: player teleported, enemy distToPlayer={this.MAggroD0:F0}");
        this.MPhase = MissionPhase.Aggro; this.MPhaseT = 0f;
      }
    }
    else if (this.MPhase == MissionPhase.Aggro)
    {
      this.Player.SetDrive(this.PlayerYaw, 0f);
      this.UpdateEnemyAI(dt);
      if (this.Foe0 != null)
      {
        this.UpdateFoeAI(dt);
      }

      if (this.MPhaseT > MAggroSeconds)
      {
        float dE = this.Enemy.RootPos.DistanceTo(this.Player.RootPos);
        Dbg.Print($"MISSION AGGRO end: enemy distToPlayer {this.MAggroD0:F0}->{dE:F0}");
        if (dE > this.MAggroD0 - MAggroMinApproach) { Dbg.Err("MISSION FAIL: defender did not engage the player"); this.GetTree().Quit(1); return; }
        Dbg.Print("MISSION TEST DONE");
        this.GetTree().Quit(0);
      }
    }
    if (this.MPhaseT > MTimeoutSeconds && this.MPhase != MissionPhase.CapturesPending) { Dbg.Err("MISSION FAIL: timeout"); this.GetTree().Quit(1); }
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
    this.AimPoint = this.TorsoAimPoint();
    this.PointT += dt;
    if (this.PointStage == PointStageNone)
    {
      if (this.PointNext >= this.ActivePointRanges.Length)
      {
        Dbg.Print("POINTTEST DONE");
        this.GetTree().Quit(0);
        this.PointStage = PointStageDone;
        return;
      }
      int idx = this.PointNext;
      this.PointStage = idx;
      float r = this.ActivePointRanges[idx];
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, r), r), 0f); // yaw 0 faces -Z (the mesa) directly - no staging turn to pollute the early samples
      float foeZ = PointFoeOffsetZ;
      if (this.PointClose) { foeZ = PointFoeCloseZ; }
      else if (this.PointCenter) { foeZ = 0f; }
      this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, foeZ), foeZ), 0f);
      this.Player.SetDrive(0f, 0f);
      this.Player.TorsoTwist = 0f;
      this.HpPlayer = InvulnerableHp; this.HpEnemy = InvulnerableHp;
      // round 27: sweep the FULL wide travel - under center-crosshair aiming a close top-edge target is crossed at NEGATIVE pitch (the camera hovers above its
      // chest)
      this.PointPitch = PointPitchStart;
      this.PointDbgNext = PointPitchDbgStart;
      this.PointBest = PointBestUnmeasured;
      this.PointBestPitch = 0f;
      this.PointT = 0f;
      Dbg.Print($"POINTTEST staged {(this.PointHector ? RiderSpecs.AvailableRiders[1].Id : RiderSpecs.AvailableRiders[0].Id)} r={r:F0} labOpen={this.LabOpen}"
        + $" camMode={this.CamMode} frozen={this.Frozen} playerSpec={this.PlayerSpec.Id}");
      return;
    }
    if (this.PointStage >= 0)
    {
      if (this.PointT < PointSettleSeconds)
      {
        return; // settle after the teleport
      }

      if (this.PointPitch <= PointSweepStartPitch)
      {
        Dbg.Print($"POINTSWEEP start stage={this.PointStage} walk={this.PointWalk} dbgNext={this.PointDbgNext:F2}");
      }

      if (this.PointWalk)
      {
        this.Player.SetDrive(0f, PointWalkDriveSpeed); // yaw 0 faces -Z: toward the mesa from the +Z stands (HeadingVec = (-sin, -cos))
      }

      this.Player.AimPitchWide = this.PointPitch;
      this.Player.TorsoPitch = this.PointPitch;
      var chest = this.Enemy.RootPos + Vector3.Up * (this.EnemySpec.Height * PointChestHeightFactor);
      bool chestBehind = this.Cam.IsPositionBehind(chest);
      var fs = this.Cam.UnprojectPosition(chest);
      var ctrP = this.GetViewport().GetVisibleRect().Size * 0.5f;
      if ((this.PointStage == 0 || this.PointStage == this.ActivePointRanges.Length - 1) && this.PointPitch >= this.PointDbgNext)
      {
        this.PointDbgNext += PointPitchDbgStep;
        Dbg.Print($"POINTDBG w={this.PointWalk} p={this.PointPitch:F2} behind={chestBehind} ctr=({ctrP.X:F0},{ctrP.Y:F0}) "
          + $"chest=({fs.X:F0},{fs.Y:F0}) legsYaw={this.Player.LegsYaw:F2} torsoYaw={this.Player.TorsoYawWorld:F2} "
          + $"root={this.Player.RootPos} spd={this.Player.Speed:F1} camPos={this.Cam.GlobalPosition} retPt={this.ReticlePoint}");
      }
      if (!chestBehind)
      {
        float d = (fs - ctrP).Length();
        if (d < this.PointBest) { this.PointBest = d; this.PointBestPitch = this.PointPitch; }
      }
      this.PointPitch += PointPitchStep;
      if (this.PointPitch > PointPitchEnd)
      {
        int idx = this.PointStage;
        float r = this.ActivePointRanges[idx];
        Dbg.Print($"POINTTEST {(this.PointHector ? RiderSpecs.AvailableRiders[1].Id : RiderSpecs.AvailableRiders[0].Id)} stand r={r:F0}"
          + $" bestCenterMiss={this.PointBest:F0}px at pitch {this.PointBestPitch:F2} " +
            (this.PointBest <= PointReachableTolerance ? "REACHABLE" : "UNREACHABLE - the crosshair never lands on the hilltop chest"));
        this.PointNext = idx + 1;
        this.PointStage = PointStageNone;
      }
    }
  }

}
