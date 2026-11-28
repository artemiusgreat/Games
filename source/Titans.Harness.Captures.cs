using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateStoneShot(float dt)
  {
    this._ssT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._ssPhase == StoneShotPhase.Search && this._ssT > SsStageSeconds)
    {
      // A BROAD face, not the single steepest cell: the
      // first staging picked a 76-degree needle remnant
      // and the rider slid off it. Score each candidate
      // by the WEAKEST slope in its +-24u neighbourhood -
      // the winner is steep everywhere around it.
      static float SlopeAt(float x, float z)
      {
        float gx = (Main.HeightAt(x + StoneSlopeProbeOffset, z) - Main.HeightAt(x - StoneSlopeProbeOffset, z)) / (2f * StoneSlopeProbeOffset);
        float gz = (Main.HeightAt(x, z + StoneSlopeProbeOffset) - Main.HeightAt(x, z - StoneSlopeProbeOffset)) / (2f * StoneSlopeProbeOffset);
        return Mathf.Sqrt(gx * gx + gz * gz);
      }
      Vector3 best = Vector3.Zero, bgrad = Vector3.Zero;
      float bs = 0f, bh = 0f;
      for (float x = -StoneScanBound; x <= StoneScanBound; x += StoneScanStep)
      {
        for (float z = -StoneScanBound; z <= StoneScanBound; z += StoneScanStep)
        {
          float h = Main.HeightAt(x, z);
          if (h < StoneMinHeight)
          {
            continue; // high faces only - no river banks or site rims
          }

          float s0 = SlopeAt(x, z);
          if (s0 < StoneMinSlope)
          {
            continue; // ~31 deg at the centre, minimum
          }

          float sMin = Mathf.Min(Mathf.Min(SlopeAt(x - StoneNeighborhoodOffset, z), SlopeAt(x + StoneNeighborhoodOffset, z)),
                                       Mathf.Min(SlopeAt(x, z - StoneNeighborhoodOffset), SlopeAt(x, z + StoneNeighborhoodOffset)));
          float score = Mathf.Min(s0, sMin);
          if (score > bs)
          {
            bs = score;
            best = new Vector3(x, h, z); bh = h;
            float gx = (Main.HeightAt(x + StoneSlopeProbeOffset, z) - Main.HeightAt(x - StoneSlopeProbeOffset, z)) / (2f * StoneSlopeProbeOffset);
            float gz = (Main.HeightAt(x, z + StoneSlopeProbeOffset) - Main.HeightAt(x, z - StoneSlopeProbeOffset)) / (2f * StoneSlopeProbeOffset);
            bgrad = new Vector3(gx, 0f, gz);
          }
        }
      }

      var up = bgrad.Normalized();
      // Park the camera off the face (the chase boom
      // buries itself in a 50-degree hillside): downhill
      // and to the side, above its own ground, looking
      // at the face point and a little up it.
      var side = new Vector3(-up.Z, 0f, up.X);
      // ~280u out (owner's flat-mountains verdict, 2026-11-23):
      // his screenshots are gameplay-distance views, and the
      // terrain shader fades its detail with range - a 60u
      // park never exercised the fade and certified a look
      // he never sees. Frame from the distance he plays at.
      var camPos = best - up * StoneCamBack + side * StoneCamSide + Vector3.Up * StoneCamUp;
      float camGround = Main.HeightAt(camPos.X, camPos.Z) + StoneCamGroundClearance;
      if (camPos.Y < camGround)
      {
        camPos.Y = camGround;
      }

      this._stoneCamPos = camPos;
      this._stoneCamTarget = best + up * StoneCamTargetUp;
      Dbg.Print($"STONESHOT point={best} h={bh:F0} weakest-slope={Mathf.RadToDeg(Mathf.Atan(bs)):F1}deg cam={camPos}");
      this.QueueCapture(ProofDir + "stone.png", "stone", CamMode.Stone, () => this.GetTree().Quit());
      this._ssPhase = StoneShotPhase.Captured;
    }
  }

  private void UpdateBoomShot(float dt)
  {
    this._aimPoint = this.TorsoAimPoint();
    this._boomT += dt;
    if (this._boomStage < BoomStage.Flats)
    {
      this._boomStage = BoomStage.Flats;
      this._boomT = 0f;
      this._boomPitch = BoomShotPitchStart;
      this.StageFlatsTrio();
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._hpPlayer = InvulnerableHp;
      Dbg.Print("BOOMSHOT staged: sweep on the flats (0,85), then the skirt (0,45)");
      return;
    }
    if (this._pendingPath != null || this._capturing)
    {
      return;
    }

    if (this._boomStage <= BoomStage.Skirt)
    {
      if (this._boomT < BoomShotGateSeconds)
      {
        return;
      }

      this._boomT = 0f;
      this._player.AimPitchWide = this._boomPitch;
      this._player.TorsoPitch = this._boomPitch;
      this.UpdateCamera(0f);
      var vp = this.GetViewport().GetVisibleRect().Size;
      var head = this._cam.UnprojectPosition(this._player.RootPos + Vector3.Up * this._playerSpec.Height);
      var feet = this._cam.UnprojectPosition(this._player.RootPos);
      bool headIn = head.X > 0f && head.X < vp.X && head.Y > 0f && head.Y < vp.Y
        && !this._cam.IsPositionBehind(this._player.RootPos + Vector3.Up * this._playerSpec.Height);
      bool feetIn = feet.X > 0f && feet.X < vp.X && feet.Y > 0f && feet.Y < vp.Y && !this._cam.IsPositionBehind(this._player.RootPos);
      Dbg.Print($"BOOMSWEEP stand={(this._boomStage == BoomStage.Flats ? "flats" : "skirt")} pitch={this._boomPitch:F2} head=({head.X:F0},{head.Y:F0}"
        + $") feet=({feet.X:F0},{feet.Y:F0}) headIn={headIn} feetIn={feetIn} camPos={this._cam.GlobalPosition}");
      if (this._boomStage == BoomStage.Flats)
      {
        string cap = null;
        if (Mathf.Abs(this._boomPitch + BoomShotCapPitch) < BoomShotCapTolerance) { cap = "down"; }
        else if (Mathf.Abs(this._boomPitch) < BoomShotCapTolerance) { cap = "level"; }
        else if (Mathf.Abs(this._boomPitch - BoomShotCapPitch) < BoomShotCapTolerance) { cap = "up"; }
        if (cap != null)
        {
          this.QueueCapture($"{ProofDir}boom_{cap}.png", $"{CaptureTags.Boom}{cap}", CamMode.Chase);
        }
      }
      this._boomPitch += BoomShotPitchStep;
      if (this._boomPitch > BoomShotPitchEnd)
      {
        this._boomStage++;
        this._boomPitch = BoomShotPitchStart;
        if (this._boomStage == BoomStage.Skirt)
        {
          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, BoomShotSkirtZ), BoomShotSkirtZ), 0f);
          this._player.SetDrive(0f, 0f);
          this._player.TorsoTwist = 0f;
        }
        else { Dbg.Print("BOOMSHOT DONE"); this.GetTree().Quit(); }
      }
    }
  }

  private void UpdateViewShot(float dt)
  {
    this._aimPoint = this.TorsoAimPoint(); // live play refreshes the aim every frame; the staging must too
    this._viewT += dt;
    if (this._viewStage < ViewStage.Stage)
    {
      this._viewStage = ViewStage.Stage;
      this._viewT = 0f;
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, ViewPlayerZ), ViewPlayerZ), 0f);
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ViewEnemyZ), ViewEnemyZ), 0f);
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._player.TorsoPitch = 0f;
      this._player.AimPitchWide = 0f; // looking level: the crosshair rests on the flats
      this._hpPlayer = InvulnerableHp;
      Dbg.Print("VIEWSHOT staged: player at the mesa foot, foe on the top, view level");
      return;
    }
    if (this._pendingPath != null || this._capturing)
    {
      return;
    }

    var chest = this._enemy.RootPos + Vector3.Up * (this._enemySpec.Height * ViewChestHeightFactor);
    var vp = this.GetViewport().GetVisibleRect().Size;
    var ctr = vp * 0.5f;
    if (this._viewStage == ViewStage.Stage && this._viewT > ViewStageSeconds)
    {
      this._viewStage = ViewStage.BeforeCapture;
      var scr = this._cam.UnprojectPosition(chest);
      Dbg.Print($"VIEWSHOT BEFORE foe chest screen=({scr.X:F0},{scr.Y:F0}) center=({ctr.X:F0},{ctr.Y:F0})");
      this.QueueCapture(ProofDir + "view_hilltop_before.png", CaptureTags.VBefore, CamMode.Chase, () =>
            {
              this._viewPitch = ViewPitchStart;
              this._viewBest = ViewBestUnmeasured;
              this._viewBestPitch = 0f;
              this._viewStage = ViewStage.Sweep;
              this._viewT = 0f;
            });
    }
    else if (this._viewStage == ViewStage.Sweep)
    {
      // The mouse sweeps its full travel: the foe's chest
      // must cross the screen center (the crosshair) at some
      // pitch - the round-27 acceptance for the owner's
      // hilltop case.
      this._player.AimPitchWide = this._viewPitch;
      this._player.TorsoPitch = this._viewPitch;
      if (!this._cam.IsPositionBehind(chest))
      {
        float d = (this._cam.UnprojectPosition(chest) - ctr).Length();
        if (d < this._viewBest) { this._viewBest = d; this._viewBestPitch = this._viewPitch; }
      }
      this._viewPitch += ViewPitchStep;
      if (this._viewPitch > ViewPitchEnd)
      {
        this._viewStage = ViewStage.HoldBest;
        this._viewT = 0f;
        this._player.AimPitchWide = this._viewBestPitch;
        this._player.TorsoPitch = this._viewBestPitch;
        Dbg.Print($"VIEWSHOT SWEEP bestCenterMiss={this._viewBest:F0}px at pitch {this._viewBestPitch:F2}");
        Dbg.Print(this._viewBest <= ViewReachableTolerance
            ? "VIEWSHOT PASS the hilltop foe crosses the center crosshair"
            : "VIEWSHOT FAIL the hilltop foe never reaches the crosshair");
      }
    }
    else if (this._viewStage == ViewStage.HoldBest && this._viewT > ViewAfterSeconds)
    {
      this._viewStage = ViewStage.CaptureAfter;
      this.QueueCapture(ProofDir + "view_hilltop.png", CaptureTags.VAfter, CamMode.Chase, () => this.GetTree().Quit());
    }
  }

  private void UpdateBeamShot(float dt)
  {
    this._bsT += dt;
    if (this._bsPhase == BeamPhase.Stage && this._bsT > BsStageSeconds)
    {
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this._lab != null) { this._lab.QueueFree(); this._lab = null; }
      this._labOpen = false;
      if (this._labLight != null)
      {
        this._labLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); if (this._radar != null)
      {
        this._radar.Visible = true;
      }

      var ahead = this._player.RootPos + RiderWalker.HeadingVec(this._player.TorsoYawWorld) * BsEnemyAhead;
      ahead.Y = Main.HeightAt(ahead.X, ahead.Z);
      this._enemy.Teleport(ahead, this._player.TorsoYawWorld + Mathf.Pi);
      this._bsPhase = BeamPhase.PpcFire; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.PpcFire && this._bsT > BsFireSeconds)
    {
      var aim = this._enemy.RootPos + Vector3.Up * BsAimHeight;
      var ppc = this._gunsEnergy.FindAll(g => g.Def.Beam == BeamKind.Ppc);
      Dbg.Print($"BEAMSHOT ppc guns={ppc.Count} energy guns={this._gunsEnergy.Count}");
      if (ppc.Count > 0)
      {
        this.FireLaserVolley(aim, ppc);
      }

      this._bsPhase = BeamPhase.PpcFrame; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.PpcFrame && this._bsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_ppc.png");
      var aim = this._enemy.RootPos + Vector3.Up * BsAimHeight;
      var las = this._gunsEnergy.FindAll(g => g.Def.Beam != BeamKind.Ppc);
      if (las.Count > 0)
      {
        this.FireLaserVolley(aim, las);
      }

      this._bsPhase = BeamPhase.LaserFrameAndLongStage; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.LaserFrameAndLongStage && this._bsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_laser.png");
      // Long-range stage (owner's repro, 2026-11-25):
      // the enemy 500u out, past the 220u convergence
      // cast - the state where the physical beams used
      // to cross at 220u and straddle him.
      // Run with --mission-test --beam-shot: the
      // mission world (bound 915) is the only one with
      // room for a 500u sightline - the arena's 115u
      // bound clamp drags a staged rider back inside.
      // Babylon's hills block most bearings, so scan
      // for a bearing whose chest-to-chest line clears
      // the terrain along its whole length.
      var stageDir = Vector3.Zero;
      var far = Vector3.Zero;
      var origin = this._player.RootPos + Vector3.Up * (this._player.Height * LockTrackHeightFraction);
      for (int k = 0; k < BsScanBearings && stageDir == Vector3.Zero; k++)
      {
        var d = RiderWalker.HeadingVec(k / (float)BsScanBearings * Mathf.Tau);
        var fp = this._player.RootPos + d * BsLongDistance;
        var dest = new Vector3(fp.X, Main.HeightAt(fp.X, fp.Z) + this._enemy.Height * LockTrackHeightFraction, fp.Z);
        bool clear = true;
        for (int s = 1; s < BsScanSteps && clear; s++)
        {
          var p = origin.Lerp(dest, s / (float)BsScanSteps);
          if (p.Y < Main.HeightAt(p.X, p.Z) + BsClearance)
          {
            clear = false;
          }
        }
        if (clear) { stageDir = d; far = fp; }
      }
      if (stageDir == Vector3.Zero)
      {
        Dbg.Print("BEAMSHOT LONG no clear 500u sightline from spawn");
        this._bsPhase = BeamPhase.LongFrame; this._bsT = 0;
        return;
      }
      this._player.Teleport(this._player.RootPos, RiderWalker.YawOf(stageDir));
      far.Y = Main.HeightAt(far.X, far.Z);
      this._enemy.Teleport(far, RiderWalker.YawOf(-stageDir));
      this._bsPhase = BeamPhase.LongFire; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.LongFire && this._bsT > BsLongFireSeconds)
    {
      // Reproduce TorsoAimPoint's parallel state
      // exactly as the input loop hands it to the
      // volley: aim point = the 220u point on the axis,
      // _farConverge = where the crosshair really rests.
      var chest = this._enemy.RootPos + Vector3.Up * (this._enemy.Height * LockTrackHeightFraction);
      var camPos = this._cam.GlobalPosition;
      this._aimDir = (chest - camPos).Normalized();
      this._farConverge = camPos.DistanceTo(chest);
      this._aimParallel = true;
      float hpBefore = this._hpEnemy;
      // ARM guns only: their muzzles sit ~4.5u off the
      // axis, so the pre-fix volley straddles the target
      // at this range (the owner's repro exactly) while
      // a torso gun rides the axis and hits either way.
      var arm = this._gunsEnergy.FindAll(g => g.Slot == PartId.ArmL || g.Slot == PartId.ArmR);
      this.FireLaserVolley(camPos + this._aimDir * Aim.ConvergenceRange, arm);
      Dbg.Print($"BEAMSHOT LONG range={this._farConverge:F0} rootDist={this._player.RootPos.DistanceTo(this._enemy.RootPos):F0} "
        + $"armGuns={arm.Count} hp {hpBefore:F0} -> {this._hpEnemy:F0} {(this._hpEnemy < hpBefore ? "HIT" : "MISS")}");
      this._aimParallel = false;
      this._bsPhase = BeamPhase.LongFrame; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.LongFrame && this._bsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_long.png");
      Dbg.Print("BEAMSHOT DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateControlsShot(float dt)
  {
    this._csT += dt;
    if (this._csT > CsDialogSeconds && this._csT <= CsDialogSeconds + dt && this._controlsDialog != null)
    {
      this._controlsDialog.Open();
    }

    if (this._csT > CsCaptureSeconds)
    {
      var img = this.GetViewport().GetTexture().GetImage();
      img.SavePng(ProofDir + "controls.png");
      Dbg.Print("CONTROLSSHOT saved");
      this.GetTree().Quit(0);
    }
  }

}