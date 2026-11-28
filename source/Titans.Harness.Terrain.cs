using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateTerrainTest(float dt)
  {
    this._tPhaseT += dt;
    if (this._tPhaseT > TPhaseTimeoutSeconds) { this.TFail($"phase {(int)this._tPhase} timeout"); return; }
    switch (this._tPhase)
    {
      case TerrainPhase.Vista: // vista over the whole valley, then move to the slope
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._tPhaseT > TVistaCaptureSeconds)
        {
          this.QueueCapture(ProofDir + "env_detail_building.png", CaptureTags.TDetB, CamMode.DetailBuilding, () =>
                    this.QueueCapture(ProofDir + "env_detail_tree.png", CaptureTags.TDetT, CamMode.DetailTree, () =>
                    this.QueueCapture(ProofDir + "terrain_vista.png", CaptureTags.TVista, CamMode.Vista, () =>
                    {
                      if (!FindSlopeSpot(out var spot, out float yaw))
                      {
                        this.TFail("no slope spot found in the arena");
                        return;
                      }
                      this._tSlopeYaw = yaw;
                      this._player.Teleport(spot, yaw);
                      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, TSlopeEnemyPosZ), TSlopeEnemyPosZ), Mathf.Pi);
                      Dbg.Print($"TERRAIN SLOPE spot={spot} grade={TerrainGrade(spot.X, spot.Z):F3} uphillYaw={Mathf.RadToDeg(yaw):F1}deg");
                      this._tPhase = TerrainPhase.SlopeClimb; this._tPhaseT = 0; this._tStrideLogged = false;
                    })));
          this._tPhase = TerrainPhase.CapturesPending; // wait for the capture callback
        }
        break;
      case TerrainPhase.SlopeClimb: // climb the slope; capture mid-stride, check contact
        this._player.SetDrive(this._tSlopeYaw, TSlopeDriveSpeed);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._tPhaseT > TSlopeCaptureSeconds && this._player.ConsumeStepMidCross() && !this._tStrideLogged)
        {
          this._tStrideLogged = true;
          Dbg.Print($"TERRAIN STRIDE analytic {this._player.FootReport(false)}");
          Dbg.Print($"TERRAIN STRIDE engine   {this._player.FootReport(true)}");
          this.QueueCapture(ProofDir + "terrain_stride.png", CaptureTags.TStride, CamMode.SlopeSide, () =>
                    {
                      float md = this._player.MaxPlantedDiff();
                      Dbg.Print($"TERRAIN STRIDE maxPlantedDiff={md:F3}");
                      if (md > TPlantedDiffMax) { this.TFail($"planted diff {md:F3} > 0.08 on arena slope"); return; }
                      // Ground-level duel shot: Hector 30u ahead of the player.
                      var fwd = RiderWalker.HeadingVec(this._player.LegsYaw);
                      var epos = this._player.RootPos + fwd * TDuelAheadDistance;
                      epos.X = Mathf.Clamp(epos.X, -TDuelClamp, TDuelClamp);
                      epos.Z = Mathf.Clamp(epos.Z, -TDuelClamp, TDuelClamp);
                      epos.Y = Main.HeightAt(epos.X, epos.Z);
                      this._enemy.Teleport(epos, RiderWalker.YawOf(-fwd));
                      this._player.SetDrive(this._player.LegsYaw, 0f);
                      this._tPhase = TerrainPhase.DuelFrame; this._tPhaseT = 0;
                    });
        }
        break;
      case TerrainPhase.DuelFrame: // settle, then the ground-level duel frame + render info
        this._player.SetDrive(this._player.LegsYaw, 0f);
        this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
        if (this._tPhaseT > TDuelSettleSeconds)
        {
          this.QueueCapture(ProofDir + "terrain_duel.png", CaptureTags.TDuel, CamMode.GroundDuel, () =>
                    {
                      var vp = this.GetViewport();
                      Dbg.Print($"TERRAIN RENDER drawCalls={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.DrawCallsInFrame)} "
                        + $"prims={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame)} "
                        + $"objects={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.ObjectsInFrame)}");
                      // RUN phase setup: back to the flat spawn, facing -Z.
                      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
                      this._tRunFrom = this._player.RootPos;
                      this._tPhase = TerrainPhase.Run; this._tPhaseT = 0;
                    });
          this._tPhase = TerrainPhase.CapturesPending;
        }
        break;
      case TerrainPhase.Run: // RUN: full run-mode speed (walk x RunFactor) - gait must hold.
                             // Speed is judged on the steady-state segment (after the
                             // 4.2 u/s^2 acceleration ramp), not the whole window.
        this._player.SetDrive(0f, this._playerSpec.MaxSpeed * RunFactor);
        this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
        // Steady segment starts once the rider is actually at
        // run speed (spec Accel varies 2.4-4.2 across the roster;
        // a fixed 2.0s mark measured the acceleration ramp of the
        // slow-Accel riders and failed them on speed alone).
        if (this._tRunMark < 0f && (this._player.Speed >= TRunReadyFraction * this._playerSpec.MaxSpeed * RunFactor
          || this._tPhaseT > TRunMarkTimeoutSeconds)) { this._tRunFrom = this._player.RootPos; this._tRunMark = (float)this._tPhaseT; }
        if (this._tRunMark >= 0f) // stance audit: how far apart do the feet get at run speed?
        {
          var j = this._player.DebugLegJoints();
          var fwdR = new Vector3(Mathf.Sin(this._player.LegsYaw), 0f, Mathf.Cos(this._player.LegsYaw));
          var rgtR = new Vector3(fwdR.Z, 0f, -fwdR.X);
          var rel = j[1].Item4 - j[0].Item4;
          this._tRunMaxSplit = Mathf.Max(this._tRunMaxSplit, Mathf.Abs(rel.Dot(fwdR)));
          this._tRunMaxLat = Mathf.Max(this._tRunMaxLat, Mathf.Abs(rel.Dot(rgtR)));
        }
        if (this._tRunMark >= 0f && this._tPhaseT - this._tRunMark > TRunSegmentSeconds)
        {
          var d = new Vector2(this._player.RootPos.X - this._tRunFrom.X, this._player.RootPos.Z - this._tRunFrom.Z).Length();
          float avg = d / ((float)this._tPhaseT - this._tRunMark);
          Dbg.Print($"RUNTEST steadySpeed={avg:F2} (cmd {this._playerSpec.MaxSpeed * RunFactor:F1}) segDist={d:F1} maxSlide={this._player.MaxSlide:F4}"
            + $" maxPlantedDiff={this._player.MaxPlantedDiff():F3} maxAnkleSplit={this._tRunMaxSplit:F2} maxAnkleLat={this._tRunMaxLat:F2}");
          if (this._tRunMaxSplit > TRunMaxSplit) { this.TFail($"run ankle split {this._tRunMaxSplit:F2} > 10 (legs spread)"); return; }
          if (avg < TRunMinSpeed) { this.TFail($"run steady speed {avg:F2} < 11.4"); return; }
          if (this._player.MaxPlantedDiff() > TPlantedDiffMax) { this.TFail($"run planted diff {this._player.MaxPlantedDiff():F3} > 0.08"); return; }
          Dbg.Print("RUNTEST PASS run-mode speed reached, gait contact holds");
          // FLY setup: flat spawn, jets fitted, tanks full.
          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
          this._player.JumpJets = true;
          this._player.JumpCharge = 1f;
          this._playerYaw = 0f;
          this._tJumpApex = 0f; this._tApex2 = 0f; this._tJumpTried = false; this._tJumpStage = FlyStage.Settle; this._tParked = false;
          this._tPhase = TerrainPhase.Fly; this._tPhaseT = 0;
        }
        break;
      case TerrainPhase.Fly: // FLY: hold-to-thrust - burn, flyover, descent, partial burn, recharge.
        if (this._tJumpStage == FlyStage.FullBurn)
        {
          this.ApplyPlayerInput(FlyInputStep, true, false, false, false, false); // W held: drive + jet push
        }
        else
        {
          this._player.SetDrive(0f, 0f);
        }

        this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
        if (this._tJumpStage >= FlyStage.FullBurn && this._tJumpStage <= FlyStage.Descend)
        {
          float hgtNow = this._player.RootPos.Y - this._tJumpGround;
          if (hgtNow > this._tJumpApex)
          {
            this._tJumpApex = hgtNow;
          }
        }
        if (this._tJumpStage == FlyStage.PartialBurn)
        {
          float hgtNow = this._player.RootPos.Y - this._tJumpGround;
          if (hgtNow > this._tApex2)
          {
            this._tApex2 = hgtNow;
          }
        }
        if (this._tPhaseT > TFlyPhaseTimeoutSeconds)
        { this.TFail($"FLYTEST timeout in stage {(int)this._tJumpStage} (charge {this._player.JumpCharge:F2}, h {this._player.JumpHeight:F1})"); return; }
        switch (this._tJumpStage)
        {
          case FlyStage.Settle: // settle; the unfitted Hector must not lift even with thrust commanded
            this._enemy.SetThrust(true);
            if (this._tPhaseT > TFlySettleSeconds)
            {
              if (this._enemy.JumpHeight > TFlyUnfittedLiftMax) { this.TFail("Hector lifted without jets"); return; }
              this._enemy.SetThrust(false);
              this._tJumpGround = this._player.RootPos.Y;
              this._tFlyStart = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
              this._player.SetThrust(true);
              this._tJumpStage = FlyStage.FullBurn;
            }
            break;
          case FlyStage.FullBurn: // full burn, W held - climb past enemy height while the jets push forward
            if (!this._tParked && this._player.JumpHeight > TFlyParkHeight)
            {
              this._tJumpXZ = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
              this._enemy.Teleport(new Vector3(this._tJumpXZ.X, Main.HeightAt(this._tJumpXZ.X, this._tJumpXZ.Y), this._tJumpXZ.Y), 0f);
              this._tJumpMarkT = (float)this._tPhaseT; this._tParked = true;
            }
            if (this._tParked && this._tPhaseT > this._tJumpMarkT + TFlyParkDelaySeconds && this._enemy.RootPos.X > TFlyParkMinX)
            {
              var nowXZ = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
              // forward flight moves the rider; the flyover check is LATERAL push only
              if (Mathf.Abs(nowXZ.X - this._tJumpXZ.X) > TFlyLateralTolerance) { this.TFail("flyover pushed the flying rider sideways"); return; }
              this._enemy.Teleport(new Vector3(TFlyParkPos, Main.HeightAt(TFlyParkPos, TFlyParkPos), TFlyParkPos), 0f);
            }
            if (this._player.JumpCharge <= 0f)
            {
              this._tBurnDist = new Vector2(this._player.RootPos.X - this._tFlyStart.X, this._player.RootPos.Z - this._tFlyStart.Y).Length();
              this._tBurnSpeed = this._player.Speed;
              this._player.SetThrust(false);
              this._tJumpStage = FlyStage.Descend;
            }
            break;
          case FlyStage.Descend: // tanks empty: gravity takes it back down
            if (this._player.JumpHeight <= 0f && this._tPhaseT > TFlyDescendSeconds)
            {
              Dbg.Print($"FLYTEST burn apex={this._tJumpApex:F1} burnDist={this._tBurnDist:F1} burnEndSpeed={this._tBurnSpeed:F1}");
              if (this._tJumpApex < TFlyMinApex) { this.TFail($"full-burn apex {this._tJumpApex:F1} < 14 - cannot clear an enemy"); return; }
              // The push is judged on SPEED at burn end:
              // walk alone caps at 4.2; jets+W must read
              // ~7.2 (the accel ramp eats the distance
              // signal: 9.1u with push vs ~7.1 without).
              if (this._tBurnSpeed < TFlyMinBurnSpeed)
              { this.TFail($"burn-end speed {this._tBurnSpeed:F1} < 6.5 - thrusters did not push the rider forward"); return; }
              if (this._tBurnDist < TFlyMinBurnDistance) { this.TFail($"burn travel {this._tBurnDist:F1} < 8.5"); return; }
              this._tJumpStage = FlyStage.PartialRecharge;
            }
            break;
          case FlyStage.PartialRecharge: // partial recharge -> a shorter, lower flight
            if (this._player.JumpCharge >= TFlyPartialCharge) { this._player.SetThrust(true); this._tJumpStage = FlyStage.PartialBurn; }
            break;
          case FlyStage.PartialBurn: // partial burn spent -> descend and land
            if (this._tApex2 > TFlyPartialSeenMin && this._player.JumpHeight <= 0f)
            {
              this._player.SetThrust(false);
              Dbg.Print($"FLYTEST partial apex={this._tApex2:F1} (full {this._tJumpApex:F1})");
              if (this._tApex2 < TFlyPartialMinApex) { this.TFail($"partial-charge flight too low ({this._tApex2:F1})"); return; }
              if (this._tApex2 > this._tJumpApex - TFlyPartialMargin)
              { this.TFail($"partial flight ({this._tApex2:F1}) not lower than full ({this._tJumpApex:F1})"); return; }
              this._tJumpStage = FlyStage.FullRecharge;
            }
            break;
          case FlyStage.FullRecharge: // full recharge on the ground completes the contract
            if (this._player.JumpCharge >= TFlyFullCharge)
            {
              Dbg.Print("FLYTEST PASS hold-to-fly: full burn clears enemy height with forward push and no flyover shove, "
                + "empty tanks descend, partial charge flies lower, ground recharge refills");
              Dbg.Print("TERRAINTEST DONE");
              this.GetTree().Quit(0);
              this._tPhase = TerrainPhase.CapturesPending;
            }
            break;
        }
        break;
    }
  }

  private static void TerrainSelfCheck()
  {
    // HeightAt at every grid node must reproduce the stored grid
    // height exactly (bilinear weights are 1/0 at nodes).
    float maxDiff = 0f;
    float half = Main.TerrainSize / 2f;
    float step = (float)Main.TerrainSize / Main.TerrainSegs;
    for (int j = 0; j <= Main.TerrainSegs; j++)
    {
      for (int i = 0; i <= Main.TerrainSegs; i++)
      {
        float d = Mathf.Abs(Main.HeightAt(-half + i * step, -half + j * step)
                          - Main.GridHeightAt(i, j));
        if (d > maxDiff)
        {
          maxDiff = d;
        }
      }
    }

    Dbg.Print($"TERRAIN SELFCHECK nodes={(Main.TerrainSegs + 1) * (Main.TerrainSegs + 1)} maxNodeDiff={maxDiff:F5}");
    // Arena grade scan (the duel-playable core).
    float maxG = 0f; Vector2 atG = Vector2.Zero;
    for (float x = -TtArenaScanExtent; x <= TtArenaScanExtent; x += TtArenaScanStep)
    {
      for (float z = -TtArenaScanExtent; z <= TtArenaScanExtent; z += TtArenaScanStep)
      {
        if (new Vector2(x, z).Length() > TtArenaScanExtent)
        {
          continue;
        }

        float g = TerrainGrade(x, z);
        if (g > maxG) { maxG = g; atG = new Vector2(x, z); }
      }
    }

    Dbg.Print($"TERRAIN ARENA maxGrade={maxG:F3} ({Mathf.RadToDeg(Mathf.Atan(maxG)):F1} deg) at {atG}");
    float hMin = HeightScanInit, hMax = -HeightScanInit;
    for (int j = 0; j <= Main.TerrainSegs; j += 4)
    {
      for (int i = 0; i <= Main.TerrainSegs; i += 4)
      {
        float h = Main.GridHeightAt(i, j);
        hMin = Mathf.Min(hMin, h); hMax = Mathf.Max(hMax, h);
      }
    }

    Dbg.Print($"TERRAIN RANGE min={hMin:F1} max={hMax:F1}");
  }

  private static bool FindSlopeSpot(out Vector3 spot, out float uphillYaw)
  {
    spot = Vector3.Zero; uphillYaw = 0f;
    float bestG = SlopeMinGrade;
    bool found = false;
    for (float rad = SlopeRingOuter; rad >= SlopeRingInner; rad -= SlopeRingStep)
    {
      for (int a = 0; a < SlopeRingSteps; a++)
      {
        float ang = a * Mathf.Tau / SlopeRingSteps;
        var p = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
        float g = TerrainGrade(p.X, p.Y);
        if (g <= bestG || g > SlopeMaxGrade)
        {
          continue;
        }

        if (!ScatterFree(p, SlopeClearance))
        {
          continue;
        }

        float gx = (Main.HeightAt(p.X + GradeStep, p.Y) - Main.HeightAt(p.X - GradeStep, p.Y)) / (2f * GradeStep);
        float gz = (Main.HeightAt(p.X, p.Y + GradeStep) - Main.HeightAt(p.X, p.Y - GradeStep)) / (2f * GradeStep);
        uphillYaw = RiderWalker.YawOf(new Vector3(gx, 0f, gz).Normalized());
        spot = new Vector3(p.X, Main.HeightAt(p.X, p.Y), p.Y);
        bestG = g;
        found = true;
      }
    }

    return found;
  }







  // ---------- terrain-test choreography ----------


  private const float HeightScanInit = 1e9f; // min/max scan seed, far outside any terrain height
  private const float TtArenaScanExtent = 36f; // the arena grade scan covers the playable core out to this radius
  private const float TtArenaScanStep = 1.5f;  // ... on this grid pitch


  // The clearest steep spot the arena offers (the arena is gentle by
  // design - max grade ~0.08 - so take the best clear candidate).
  private const float SlopeMinGrade = 0.045f;
  private const float SlopeMaxGrade = 0.35f;
  private const float SlopeClearance = 6.5f;
  // The slope hunt walks rings inward from the outer
  // radius, this many bearings per ring.
  private const float SlopeRingOuter = 34f;
  private const float SlopeRingInner = 14f;
  private const float SlopeRingStep = 2f;
  private const int SlopeRingSteps = 48;


  private enum MissionPhase { WorldAudit, Patrol, Aggro, CapturesPending = 99 }
  private const float MAuditSeconds = 1.2f;
  private const float MBaseFlatTolerance = 0.05f;
  private const float MBaseRingRadius = 20f;
  private const int MBaseRingSteps = 16; // flatness samples around each pad
  private const float MPatrolMinDisplacement = 10f;
  private const float MBaseLeashRadius = 130f;
  private const float MAggroTeleportDistance = 190f;
  private const float MAggroMinApproach = 12f;
  private const float MDumpIntervalSeconds = 0.25f;
  private const float MPatrolSeconds = 25f;
  private const float MAggroSeconds = 15f;
  private const float MTimeoutSeconds = 90f;
  private MissionPhase _mPhase;
  private float _mPhaseT, _mDistE0, _mDistF0, _mDumpT;
  private Vector3 _mEnemyStart, _mFoeStart;
  private float _mMaxDisp, _mMaxHome, _mMaxHomeF, _mAggroD0;

  // Mission front smoke: world facts (size, pad plateau flatness,
  // base buildings), base + vista captures, then 50 s of AI march
  // - both foes must close real distance toward their targets.
  // --longshot-test: the owner's 500u+ repro, staged exactly.
  // The player holds at the home base and fires ONE ballistic
  // volley along the chase axis (pitched up 2 degrees, nothing
  // within the 220u convergence cast - the far-target case).
  // The shell's perpendicular distance to the SIGHT LINE is
  // measured when its along-axis distance reaches 600u: with
  // convergence on the 220u far point it must read the muzzle
  // offset amplified ~2.7x (the sail-over); with parallel fire
  // it reads the bare muzzle offset.
  private enum LongshotPhase { Stage, Fire, Track }
  private const float LsStageSeconds = 1.2f;
  private const float LsFireSeconds = 0.4f;
  private const float LsTimeoutSeconds = 30f;
  private const float LsStagePitch = 0.035f;
  private const float LsRetryPitch = 0.09f;
  private const float LsParallelPitchMax = 0.1f;
  private const float LsShellMinSpeed = 200f;
  private const float LsJudgeDistance = 600f;
  private const float LsMaxPerp = 7f;
  private float _lsT; private LongshotPhase _lsPhase;
  private Projectile _lsProj; private Vector3 _lsOrigin, _lsDir;
  private float _lsLastAlong, _lsLastPerp, _lsDeathAlong;

  // --range-test: per-weapon Range enforcement (owner's rule:
  // a weapon reaches its catalog Range and no further), staged
  // in the Mission world against the stock default loadout with
  // the Sarna MW4 ranges (Large Laser 600, Autocannon 600,
  // LRM 1000):
  //   A: laser at the enemy 1074u away - no damage (600 < 1074)
  //   B: laser at 180u - damage lands (180 < 600)
  //   C: LRM salvo base-to-base at 1074u - clamps to 1000
  //   D: autocannon at the sky - the shell dies at ~600u along
  // Aiming: the chase axis is iterated onto the enemy's chest
  // from the settled camera (3 passes), so the ray is exact.
  private enum RangePhase { FarLaser, CheckFar, StageNear, CheckNear, MissileCheck, TrackShell }
  private const float RgFarSeconds = 1.2f;
  private const float RgChestAimHeight = 7.6f;  // the suite aims at the enemy's chest, this high over his root
  private const float RgHpEpsilon = 0.01f;      // an hp change smaller than this counts as no change in the range verdicts
  private const float RgFarSpotDistance = 600f; // the far staging: the enemy re-spots this far along the home line
  private const float RgNearSpotDistance = 180f; // the near staging distance from the player
  private const float RgNearAngleStepDeg = 15f; // the near search rotates the spot by this per try
  private const float RgLosRayLength = 600f;    // the camera LOS verdict ray
  private const float RgMissilePitch = 0.16f;   // the missile check's staged pitch (clears the laser lane; only the range cap may end the flight)
  private const float RgShellMinSpeed = 200f;   // a shell is the tracked one once it moves faster than this
  private const float RgCheckFarSeconds = 0.6f;
  private const float RgStageNearSeconds = 0.3f;
  private const float RgCheckNearSeconds = 0.6f;
  private const float RgMissileSeconds = 6f;
  private const float RgTrackTimeoutSeconds = 20f;
  private const float RgPhaseTimeoutSeconds = 120f;
  private const float RgBurnoutMinAlong = 540f;
  private const float RgBurnoutMaxAlong = 700f;
  private float _rgT; private RangePhase _rgPhase;
  private float _rgHp0; private Projectile _rgShell; private Vector3 _rgOrigin, _rgDir;
  private float _rgLastAlong; private int _rgTry;
  private bool AimAxisAt(Vector3 p)
  {
    // Yaw is set by teleport (instant, exact - the walker's
    // turn rate would lag a SetDrive target); pitch is then
    // iterated from the settled chase camera, whose boom
    // rides the aim axis, so three passes converge the axis
    // onto the point.
    var pp = this._player.RootPos;
    var flat = new Vector3(p.X - pp.X, 0f, p.Z - pp.Z);
    this._player.Teleport(pp, RiderWalker.YawOf(flat));
    this._playerYaw = RiderWalker.YawOf(flat);
    this._player.TorsoTwist = 0f;
    for (int i = 0; i < 3; i++)
    {
      this.UpdateCamera(0f);
      var d = p - this._cam.GlobalPosition;
      this._player.AimPitchWide = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length());
    }
    this.UpdateCamera(0f);
    this.TorsoAimPoint();
    return true;
  }


  // Thruster leg freeze test (AOT_TERRATEST=14, staged on
  // the open home plaza - no terrace hooks; it outlived the
  // terraced-city removal as its own probe because what it
  // verifies, no steps completing in flight, is generic
  // walker machinery): walk 1.5s, burn to empty, coast and
  // fall, on a 9s cycle. No step may complete from burn
  // start to touchdown, and the rider lands every cycle.
  private int _fzSteps0, _fzStepsFrozen; private float _fzMaxH, _fzMaxY; private bool _fzWasAir;
  private float _fzT; private bool _fzStaged;
  private const float FreezeBackOff = 25f;
  private const float FreezeCycleSeconds = 9f;
  private const float FreezeWalkSeconds = 1.5f;
  private const float FreezeBurnEndSeconds = 4.5f;
  private const float FreezeTotalSeconds = 27.5f;
  private const float FreezeMinJumpHeight = 3f;
  private const float FreezeMaxRootY = 55f;
  private const float FreezeSettleMaxY = 0.7f;




  private enum TerrainPhase { Vista, SlopeClimb, DuelFrame, Run, Fly, CapturesPending = 99 }
  private const float FlyInputStep = 0.016f; // the fixed input frame the fly test feeds ApplyPlayerInput
  private enum FlyStage { Settle, FullBurn, Descend, PartialRecharge, PartialBurn, FullRecharge }

  private const int TPhaseTimeoutSeconds = 45;
  private const float TVistaCaptureSeconds = 0.8f;
  private const float TSlopeCaptureSeconds = 0.8f;
  private const float TSlopeDriveSpeed = 2.2f;
  private const float TSlopeEnemyPosZ = -16f;
  private const float TPlantedDiffMax = 0.08f;
  private const float TDuelAheadDistance = 30f;
  private const float TDuelClamp = 60f;
  private const float TDuelSettleSeconds = 1.2f;
  private const float TSpawnZ = 34f;
  private const float TRunReadyFraction = 0.95f;
  private const float TRunMarkTimeoutSeconds = 5.5f;
  private const float TRunSegmentSeconds = 2.2f;
  private const float TRunMinSpeed = 11.4f;
  private const float TRunMaxSplit = 10f;
  private const double TFlyPhaseTimeoutSeconds = 26.0;
  private const float TFlySettleSeconds = 0.6f;
  private const float TFlyUnfittedLiftMax = 0.05f;
  private const float TFlyParkHeight = 12f;
  private const double TFlyParkDelaySeconds = 0.3;
  private const float TFlyLateralTolerance = 0.05f;
  private const float TFlyParkPos = 60f;
  private const float TFlyParkMinX = -50f;
  private const float TFlyDescendSeconds = 3.4f;
  private const float TFlyMinApex = 14f;
  private const float TFlyMinBurnSpeed = 6.5f;
  private const float TFlyMinBurnDistance = 8.5f;
  private const float TFlyPartialCharge = 0.45f;
  private const float TFlyPartialSeenMin = 0.5f;
  private const float TFlyPartialMinApex = 3f;
  private const float TFlyPartialMargin = 4f;
  private const float TFlyFullCharge = 0.999f;
  private const float GrassSettleSeconds = 2.0f;
  private const int GrassMinInstances = 100;
  private const float PhotoFpsWarmupSeconds = 0.5f;
  private const float PhotoSettleSeconds = 2.5f;
  private const float GaitDumpStartSeconds = 0.6f;
  private const float GaitDumpIntervalSeconds = 0.25f;
  private const float GaitCaptureSeconds = 1.9f;



}