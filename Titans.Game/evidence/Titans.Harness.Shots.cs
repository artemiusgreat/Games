using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{




  private void UpdateFlipbookTest(float dt)
  {
    this.AimPoint = this.TorsoAimPoint();
    this.FlipT += dt;
    if (this.CurrentFlipStage < FlipStage.StageFireballs)
    {
      this.CurrentFlipStage = FlipStage.StageFireballs;
      this.FlipT = 0f;
      this.StageFlatsTrio();
      this.Player.SetDrive(0f, 0f);
      this.Player.TorsoTwist = 0f;
      this.Player.AimPitchWide = 0f;
      this.Player.TorsoPitch = 0f;
      this.HpPlayer = InvulnerableHp;
      float gy = Main.HeightAt(0f, FlipRocketZ);
      this.SpawnFlipbookFireball(new Vector3(FlipRocketX, gy + FlipRocketHeight, FlipRocketZ), FlipRocketRadius, FlipRocketLife);
      this.SpawnFlipbookFireball(new Vector3(FlipDeathX, gy + FlipDeathHeight, FlipDeathZ), FlipDeathRadius, FlipDeathLife);
      Dbg.Print("FLIPBOOK staged: rocket + death fireballs ahead of the player");
      return;
    }
    if (this.PendingPath != null || this.Capturing)
    {
      return;
    }

    if (this.CurrentFlipStage == FlipStage.StageFireballs && this.FlipT >= FlipMidSeconds)
    {
      this.CurrentFlipStage = FlipStage.MidCapture;
      this.UpdateCamera(0f);
      this.QueueCapture(ProofDir + "flipbook_mid.png", CaptureTags.FlipMid, CamMode.Chase);
    }
    else if (this.CurrentFlipStage == FlipStage.MidCapture && this.FlipT >= FlipLateSeconds)
    {
      this.CurrentFlipStage = FlipStage.LateCapture;
      this.UpdateCamera(0f);
      this.QueueCapture(ProofDir + "flipbook_late.png", CaptureTags.FlipLate, CamMode.Chase, () => this.GetTree().Quit());
    }
  }

  private void UpdateLagCheck(float dt)
  {
    this.LagT += dt;
    if (this.CurrentLagStage < LagStage.Setup)
    {
      this.CurrentLagStage = LagStage.Setup;
      this.LagT = 0f;
      this.StageFlatsTrio();
      this.Player.SetDrive(0f, 0f);
      this.Player.TorsoTwist = 0f;
      this.Player.TorsoPitch = 0f;
      this.Player.AimPitchWide = 0f;
      this.PlayerYaw = 0f;
      this.TorsoWorldYaw = 0f;
      this.HpPlayer = InvulnerableHp;
      this.UpdateCamera(0f); // settle exactly on the current boom target
      this.TorsoWorldYaw = LagFlickYaw;
      this.MaintainTorsoWorldYaw();
      this.Player.AimPitchWide = LagFlickPitch;
      this.Player.TorsoPitch = LagFlickPitch;
      this.UpdateCamera(SimulatedFrameDelta); // ONE frame after the flick
      var posA = this.Cam.GlobalPosition;
      this.UpdateCamera(0f);       // the exact target, by construction
      var posB = this.Cam.GlobalPosition;
      float lag0 = posA.DistanceTo(posB);
      this.Cam.GlobalPosition = posA;
      int settle = 0;
      while (settle < LagSettleFrameCap && this.Cam.GlobalPosition.DistanceTo(posB) > LagSettleTolerance)
      {
        this.UpdateCamera(SimulatedFrameDelta);
        settle++;
      }
      Dbg.Print($"LAGCHECK cameraLag={lag0:F2}u one frame after a 1.2rad yaw + 0.8rad pitch flick; "
        + $"settleFrames={settle} to within 0.05u (0 = camera exact every frame)");
      // The rock stage is gone with the rocks (owner,
      // 2026-11-20) and the prop circles with the
      // buildings (2026-11-27): the tree stomp verdict
      // stages directly from Setup now.
      this.CurrentLagStage = LagStage.TreeRun;
      this.LagT = 0f;
      this.LagTree = null;
      foreach (var d in this.Destructibles)
      {
        if (d.Kind == DestrKind.Tree && d.State == DestrState.Intact && d.Center.Y < LagTreeMaxCenterY) { this.LagTree = d; break; }
      }

      if (this.LagTree != null)
      {
        float off = this.Player.CollisionRadius + this.LagTree.Radius + LagTreeStageGap;
        var sp = new Vector3(this.LagTree.Center.X + off, 0f, this.LagTree.Center.Z);
        sp.Y = Main.HeightAt(sp.X, sp.Z);
        this.Player.Teleport(sp, 0f);
        this.Player.SetDrive(0f, 0f);
        Dbg.Print($"LAGCHECK tree at ({this.LagTree.Center.X:F0},{this.LagTree.Center.Z:F0}) trunkR={this.LagTree.Radius:F2} stagedDist={off:F2}"
          + $" oldTrigger={this.Player.CollisionRadius + LagOldTriggerMargin:F2} bodyReach={this.Player.CollisionRadius + this.LagTree.Radius:F2}");
      }
      else
      {
        Dbg.Print("LAGCHECK no tree candidate found");
      }

      return;
    }
    if (this.CurrentLagStage == LagStage.TreeRun && this.LagT > LagTreeVerdictSeconds)
    {
      this.CurrentLagStage = LagStage.TreeVerdict;
      var lagTreeVerdict = this.LagTree.State != DestrState.Intact ? "STOMPED at the staged distance" : "still standing";
      Dbg.Print(this.LagTree != null
          ? $"LAGCHECK TREE state={this.LagTree.State} {lagTreeVerdict}"
          : "LAGCHECK TREE skipped");
      Dbg.Print("LAGCHECK DONE");
      this.GetTree().Quit();
    }
  }



  // ---------- Beam shot ----------
  // Owner (2026-11-24): lasers yellow, the PPC a white
  // lightning bolt. Stage it: swap the player to Demeter
  // (his rack carries the PPC) by the lab ritual, park
  // the enemy 70u ahead, fire one PPC volley and one
  // laser volley, and save the frame after each.
  private enum BeamPhase { Stage, PpcFire, PpcFrame, LaserFrameAndLongStage, LongFire, LongFrame, SkyFire, SkyFrame }
  private const double BsStageSeconds = 1.2;
  private const double BsFireSeconds = 0.4;
  private const double BsFrameSeconds = 0.05;
  private const double BsLongFireSeconds = 0.5;
  private const float BsEnemyAhead = 70f;
  private const float BsAimHeight = 8f;
  private const float BsLongDistance = 500f;
  private const int BsScanBearings = 24;
  private const int BsScanSteps = 20;
  private const float BsClearance = 1f;
  private const float BsSkyPitch = 0.85f; // sky-fire pitch, well past the torso clamp
  private BeamPhase BsPhase;
  private double BsT;

  // ---------- Beam track probe ----------
  // Owner (2026-12-17): moving and shooting, the laser
  // starts where the rider was ~1s ago. Stage Ares at a
  // run, fire the handgun lasers, keep running, then
  // measure each live beam's start against the CURRENT
  // muzzle and capture the frame.
  private enum BeamTrackPhase { Stage, Drive, Fired, Done }
  private const double BtStageSeconds = 1.2;
  private const double BtDriveSeconds = 3.0;
  private const double BtMeasureSeconds = 0.09;
  private const float BtEnemyAhead = 70f;
  private const float BtAimHeight = 8f;
  private BeamTrackPhase BtPhase;
  private double BtT;
  private Vector3 BtRootAtFire;



  // ---------- Controls popup capture ----------
  private const float CsDialogSeconds = 1.5f;
  private const float CsCaptureSeconds = 2.6f;
  private double CsT;


  // ---------- Slope shot ----------
  // Owner (2026-11-23): "I still don't see any stones in
  // the mountains." The slope-rock mix in the snow shader
  // was never frame-verified (the Babylon vista capture
  // times out on this VM). Stage the player at the foot of
  // the steepest HIGH slope on the real gameplay surface
  // and take the standard chase capture facing uphill.
  private enum StoneShotPhase { Search, Captured }
  private const float SsStageSeconds = 1.2f;
  private const float StoneScanBound = 860f;
  private const float StoneScanStep = 8f;
  private const float StoneMinHeight = 300f;
  private const float StoneMinSlope = 0.6f;
  private const float StoneSlopeProbeOffset = 6f;
  private const float StoneNeighborhoodOffset = 24f;
  private const float StoneCamBack = 260f;
  private const float StoneCamSide = 90f;
  private const float StoneCamUp = 40f;
  private const float StoneCamGroundClearance = 10f;
  private const float StoneCamTargetUp = 10f;
  private StoneShotPhase SsPhase;
  private double SsT;



}
