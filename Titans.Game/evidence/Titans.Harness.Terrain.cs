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
    this.TPhaseT += dt;
    if (this.TPhaseT > TPhaseTimeoutSeconds) { this.TFail($"phase {(int)this.TPhase} timeout"); return; }
    switch (this.TPhase)
    {
      case TerrainPhase.Vista: // vista over the whole valley, then move to the slope
        this.TerrainVista();
        break;
      case TerrainPhase.SlopeClimb: // climb the slope; capture mid-stride, check contact
        this.TerrainSlopeClimb();
        break;
      case TerrainPhase.DuelFrame: // settle, then the ground-level duel frame + render info
        this.TerrainDuelFrame();
        break;
      case TerrainPhase.Run: // RUN: full run-mode speed (walk x RunFactor) - gait must hold.
        this.TerrainRun();
        break;
      case TerrainPhase.Fly: // FLY: hold-to-thrust - burn, flyover, descent, partial burn, recharge.
        this.TerrainFly();
        break;
    }
  }

  private void TerrainVista()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.TPhaseT > TVistaCaptureSeconds)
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
                  this.TSlopeYaw = yaw;
                  this.Player.Teleport(spot, yaw);
                  this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, TSlopeEnemyPosZ), TSlopeEnemyPosZ), Mathf.Pi);
                  Dbg.Print($"TERRAIN SLOPE spot={spot} grade={TerrainGrade(spot.X, spot.Z):F3} uphillYaw={Mathf.RadToDeg(yaw):F1}deg");
                  this.TPhase = TerrainPhase.SlopeClimb; this.TPhaseT = 0; this.TStrideLogged = false;
                })));
      this.TPhase = TerrainPhase.CapturesPending; // wait for the capture callback
    }
  }

  private void TerrainSlopeClimb()
  {
    this.Player.SetDrive(this.TSlopeYaw, TSlopeDriveSpeed);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.TPhaseT > TSlopeCaptureSeconds && this.Player.ConsumeStepMidCross() && !this.TStrideLogged)
    {
      this.TStrideLogged = true;
      Dbg.Print($"TERRAIN STRIDE analytic {this.Player.FootReport(false)}");
      Dbg.Print($"TERRAIN STRIDE engine   {this.Player.FootReport(true)}");
      this.QueueCapture(ProofDir + "terrain_stride.png", CaptureTags.TStride, CamMode.SlopeSide, () =>
                {
                  float md = this.Player.MaxPlantedDiff();
                  Dbg.Print($"TERRAIN STRIDE maxPlantedDiff={md:F3}");
                  if (md > TPlantedDiffMax) { this.TFail($"planted diff {md:F3} > 0.08 on arena slope"); return; }
                  // Ground-level duel shot: Demeter 30u ahead of the player.
                  var fwd = RiderWalker.HeadingVec(this.Player.LegsYaw);
                  var epos = this.Player.RootPos + fwd * TDuelAheadDistance;
                  epos.X = Mathf.Clamp(epos.X, -TDuelClamp, TDuelClamp);
                  epos.Z = Mathf.Clamp(epos.Z, -TDuelClamp, TDuelClamp);
                  epos.Y = Main.HeightAt(epos.X, epos.Z);
                  this.Enemy.Teleport(epos, RiderWalker.YawOf(-fwd));
                  this.Player.SetDrive(this.Player.LegsYaw, 0f);
                  this.TPhase = TerrainPhase.DuelFrame; this.TPhaseT = 0;
                });
    }
  }

  private void TerrainDuelFrame()
  {
    this.Player.SetDrive(this.Player.LegsYaw, 0f);
    this.Enemy.SetDrive(this.Enemy.LegsYaw, 0f);
    if (this.TPhaseT > TDuelSettleSeconds)
    {
      this.QueueCapture(ProofDir + "terrain_duel.png", CaptureTags.TDuel, CamMode.GroundDuel, () =>
                {
                  var vp = this.GetViewport();
                  Dbg.Print($"TERRAIN RENDER drawCalls={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.DrawCallsInFrame)} "
                    + $"prims={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame)} "
                    + $"objects={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.ObjectsInFrame)}");
                  // RUN phase setup: back to the flat spawn, facing -Z.
                  this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
                  this.TRunFrom = this.Player.RootPos;
                  this.TPhase = TerrainPhase.Run; this.TPhaseT = 0;
                });
      this.TPhase = TerrainPhase.CapturesPending;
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

        float gx = (Main.HeightAt(p.X + GameTheme.World.GradeStep, p.Y) - Main.HeightAt(p.X - GameTheme.World.GradeStep,
          p.Y)) / (2f * GameTheme.World.GradeStep);
        float gz = (Main.HeightAt(p.X, p.Y + GameTheme.World.GradeStep) - Main.HeightAt(p.X,
          p.Y - GameTheme.World.GradeStep)) / (2f * GameTheme.World.GradeStep);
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
  private MissionPhase MPhase;
  private float MPhaseT, MDistE0, MDistF0, MDumpT;
  private Vector3 MEnemyStart, MFoeStart;
  private float MMaxDisp, MMaxHome, MMaxHomeF, MAggroD0;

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
  private float LsT; private LongshotPhase LsPhase;
  private Projectile LsProj; private Vector3 LsOrigin, LsDir;
  private float LsLastAlong, LsLastPerp, LsDeathAlong;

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
  private float RgT; private RangePhase RgPhase;
  private float RgHp0; private Projectile RgShell; private Vector3 RgOrigin, RgDir;
  private float RgLastAlong; private int RgTry;
  private bool AimAxisAt(Vector3 p)
  {
    // Yaw is set by teleport (instant, exact - the walker's
    // turn rate would lag a SetDrive target); pitch is then
    // iterated from the settled chase camera, whose boom
    // rides the aim axis, so three passes converge the axis
    // onto the point.
    var pp = this.Player.RootPos;
    var flat = new Vector3(p.X - pp.X, 0f, p.Z - pp.Z);
    this.Player.Teleport(pp, RiderWalker.YawOf(flat));
    this.PlayerYaw = RiderWalker.YawOf(flat);
    this.Player.TorsoTwist = 0f;
    for (int i = 0; i < 3; i++)
    {
      this.UpdateCamera(0f);
      var d = p - this.Cam.GlobalPosition;
      this.Player.AimPitchWide = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length());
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
  private int FzSteps0, FzStepsFrozen; private float FzMaxH, FzMaxY; private bool FzWasAir;
  private float FzT; private bool FzStaged;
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
