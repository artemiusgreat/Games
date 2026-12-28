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
    this.SsT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    if (this.SsPhase == StoneShotPhase.Search && this.SsT > SsStageSeconds)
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

      this.StoneCamPos = camPos;
      this.StoneCamTarget = best + up * StoneCamTargetUp;
      Dbg.Print($"STONESHOT point={best} h={bh:F0} weakest-slope={Mathf.RadToDeg(Mathf.Atan(bs)):F1}deg cam={camPos}");
      this.QueueCapture(ProofDir + "stone.png", "stone", CamMode.Stone, () => this.GetTree().Quit());
      this.SsPhase = StoneShotPhase.Captured;
    }
  }

  private void UpdateBoomShot(float dt)
  {
    this.AimPoint = this.TorsoAimPoint();
    this.BoomT += dt;
    if (this.CurrentBoomStage < BoomStage.Flats)
    {
      this.CurrentBoomStage = BoomStage.Flats;
      this.BoomT = 0f;
      this.BoomPitch = BoomShotPitchStart;
      this.StageFlatsTrio();
      this.Player.SetDrive(0f, 0f);
      this.Player.TorsoTwist = 0f;
      this.HpPlayer = InvulnerableHp;
      Dbg.Print("BOOMSHOT staged: sweep on the flats (0,85), then the skirt (0,45)");
      return;
    }
    if (this.PendingPath != null || this.Capturing)
    {
      return;
    }

    if (this.CurrentBoomStage <= BoomStage.Skirt)
    {
      if (this.BoomT < BoomShotGateSeconds)
      {
        return;
      }

      this.BoomT = 0f;
      this.Player.AimPitchWide = this.BoomPitch;
      this.Player.TorsoPitch = this.BoomPitch;
      this.UpdateCamera(0f);
      var vp = this.GetViewport().GetVisibleRect().Size;
      var head = this.Cam.UnprojectPosition(this.Player.RootPos + Vector3.Up * this.PlayerSpec.Height);
      var feet = this.Cam.UnprojectPosition(this.Player.RootPos);
      bool headIn = head.X > 0f && head.X < vp.X && head.Y > 0f && head.Y < vp.Y
        && !this.Cam.IsPositionBehind(this.Player.RootPos + Vector3.Up * this.PlayerSpec.Height);
      bool feetIn = feet.X > 0f && feet.X < vp.X && feet.Y > 0f && feet.Y < vp.Y && !this.Cam.IsPositionBehind(this.Player.RootPos);
      Dbg.Print($"BOOMSWEEP stand={(this.CurrentBoomStage == BoomStage.Flats ? "flats" : "skirt")} pitch={this.BoomPitch:F2} head=({head.X:F0},{head.Y:F0}"
        + $") feet=({feet.X:F0},{feet.Y:F0}) headIn={headIn} feetIn={feetIn} camPos={this.Cam.GlobalPosition}");
      if (this.CurrentBoomStage == BoomStage.Flats)
      {
        string cap = null;
        if (Mathf.Abs(this.BoomPitch + BoomShotCapPitch) < BoomShotCapTolerance) { cap = "down"; }
        else if (Mathf.Abs(this.BoomPitch) < BoomShotCapTolerance) { cap = "level"; }
        else if (Mathf.Abs(this.BoomPitch - BoomShotCapPitch) < BoomShotCapTolerance) { cap = "up"; }
        if (cap != null)
        {
          this.QueueCapture($"{ProofDir}boom_{cap}.png", $"{CaptureTags.Boom}{cap}", CamMode.Chase);
        }
      }
      this.BoomPitch += BoomShotPitchStep;
      if (this.BoomPitch > BoomShotPitchEnd)
      {
        this.CurrentBoomStage++;
        this.BoomPitch = BoomShotPitchStart;
        if (this.CurrentBoomStage == BoomStage.Skirt)
        {
          this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, BoomShotSkirtZ), BoomShotSkirtZ), 0f);
          this.Player.SetDrive(0f, 0f);
          this.Player.TorsoTwist = 0f;
        }
        else { Dbg.Print("BOOMSHOT DONE"); this.GetTree().Quit(); }
      }
    }
  }

  private void UpdateViewShot(float dt)
  {
    this.AimPoint = this.TorsoAimPoint(); // live play refreshes the aim every frame; the staging must too
    this.ViewT += dt;
    if (this.CurrentViewStage < ViewStage.Stage)
    {
      this.CurrentViewStage = ViewStage.Stage;
      this.ViewT = 0f;
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, ViewPlayerZ), ViewPlayerZ), 0f);
      this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ViewEnemyZ), ViewEnemyZ), 0f);
      this.Player.SetDrive(0f, 0f);
      this.Player.TorsoTwist = 0f;
      this.Player.TorsoPitch = 0f;
      this.Player.AimPitchWide = 0f; // looking level: the crosshair rests on the flats
      this.HpPlayer = InvulnerableHp;
      Dbg.Print("VIEWSHOT staged: player at the mesa foot, foe on the top, view level");
      return;
    }
    if (this.PendingPath != null || this.Capturing)
    {
      return;
    }

    var chest = this.Enemy.RootPos + Vector3.Up * (this.EnemySpec.Height * ViewChestHeightFactor);
    var vp = this.GetViewport().GetVisibleRect().Size;
    var ctr = vp * 0.5f;
    if (this.CurrentViewStage == ViewStage.Stage && this.ViewT > ViewStageSeconds)
    {
      this.CurrentViewStage = ViewStage.BeforeCapture;
      var scr = this.Cam.UnprojectPosition(chest);
      Dbg.Print($"VIEWSHOT BEFORE foe chest screen=({scr.X:F0},{scr.Y:F0}) center=({ctr.X:F0},{ctr.Y:F0})");
      this.QueueCapture(ProofDir + "view_hilltop_before.png", CaptureTags.VBefore, CamMode.Chase, () =>
            {
              this.ViewPitch = ViewPitchStart;
              this.ViewBest = ViewBestUnmeasured;
              this.ViewBestPitch = 0f;
              this.CurrentViewStage = ViewStage.Sweep;
              this.ViewT = 0f;
            });
    }
    else if (this.CurrentViewStage == ViewStage.Sweep)
    {
      // The mouse sweeps its full travel: the foe's chest
      // must cross the screen center (the crosshair) at some
      // pitch - the round-27 acceptance for the owner's
      // hilltop case.
      this.Player.AimPitchWide = this.ViewPitch;
      this.Player.TorsoPitch = this.ViewPitch;
      if (!this.Cam.IsPositionBehind(chest))
      {
        float d = (this.Cam.UnprojectPosition(chest) - ctr).Length();
        if (d < this.ViewBest) { this.ViewBest = d; this.ViewBestPitch = this.ViewPitch; }
      }
      this.ViewPitch += ViewPitchStep;
      if (this.ViewPitch > ViewPitchEnd)
      {
        this.CurrentViewStage = ViewStage.HoldBest;
        this.ViewT = 0f;
        this.Player.AimPitchWide = this.ViewBestPitch;
        this.Player.TorsoPitch = this.ViewBestPitch;
        Dbg.Print($"VIEWSHOT SWEEP bestCenterMiss={this.ViewBest:F0}px at pitch {this.ViewBestPitch:F2}");
        Dbg.Print(this.ViewBest <= ViewReachableTolerance
            ? "VIEWSHOT PASS the hilltop foe crosses the center crosshair"
            : "VIEWSHOT FAIL the hilltop foe never reaches the crosshair");
      }
    }
    else if (this.CurrentViewStage == ViewStage.HoldBest && this.ViewT > ViewAfterSeconds)
    {
      this.CurrentViewStage = ViewStage.CaptureAfter;
      this.QueueCapture(ProofDir + "view_hilltop.png", CaptureTags.VAfter, CamMode.Chase, () => this.GetTree().Quit());
    }
  }

  private void UpdateBeamShot(float dt)
  {
    this.BsT += dt;
    if (this.BsPhase == BeamPhase.Stage && this.BsT > BsStageSeconds)
    {
      this.SetRiderSelection(this.PlayerRiderFlag ?? RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      // A --player-rider already selected at boot leaves the
      // boot rider's loadout in place (no change, no reset);
      // the volley must be this rider's factory fit.
      this.Loadout = LoadoutState.DefaultFor(this.PlayerSpec);
      this.ApplyLoadout();
      if (this.Lab != null) { this.Lab.QueueFree(); this.Lab = null; }
      this.LabOpen = false;
      if (this.LabLight != null)
      {
        this.LabLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); if (this.Radar != null)
      {
        this.Radar.Visible = true;
      }

      var ahead = this.Player.RootPos + RiderWalker.HeadingVec(this.Player.TorsoYawWorld) * BsEnemyAhead;
      ahead.Y = Main.HeightAt(ahead.X, ahead.Z);
      this.Enemy.Teleport(ahead, this.Player.TorsoYawWorld + Mathf.Pi);
      this.BsPhase = this.BeamSkyOnly ? BeamPhase.SkyFire : BeamPhase.PpcFire; this.BsT = 0;
    }
    else if (this.BsPhase == BeamPhase.PpcFire && this.BsT > BsFireSeconds)
    {
      var aim = this.Enemy.RootPos + Vector3.Up * BsAimHeight;
      var ppc = this.GunsEnergy.FindAll(g => g.Def.Beam == BeamKind.Ppc);
      Dbg.Print($"BEAMSHOT ppc guns={ppc.Count} energy guns={this.GunsEnergy.Count}");
      if (ppc.Count > 0)
      {
        this.FireLaserVolley(aim, ppc);
      }

      this.BsPhase = BeamPhase.PpcFrame; this.BsT = 0;
    }
    else if (this.BsPhase == BeamPhase.PpcFrame && this.BsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_ppc.png");
      var aim = this.Enemy.RootPos + Vector3.Up * BsAimHeight;
      var las = this.GunsEnergy.FindAll(g => g.Def.Beam != BeamKind.Ppc);
      if (las.Count > 0)
      {
        this.FireLaserVolley(aim, las);
      }

      this.BsPhase = BeamPhase.LaserFrameAndLongStage; this.BsT = 0;
    }
    else if (this.BsPhase == BeamPhase.LaserFrameAndLongStage && this.BsT > BsFrameSeconds)
    {
      this.BeamLaserFrame();
    }
    else if (this.BsPhase == BeamPhase.LongFire && this.BsT > BsLongFireSeconds)
    {
      // Reproduce TorsoAimPoint's parallel state
      // exactly as the input loop hands it to the
      // volley: aim point = the 220u point on the axis,
      // FarConverge = where the crosshair really rests.
      var chest = this.Enemy.RootPos + Vector3.Up * (this.Enemy.Height * LockTrackHeightFraction);
      var camPos = this.Cam.GlobalPosition;
      this.AimDir = (chest - camPos).Normalized();
      this.FarConverge = camPos.DistanceTo(chest);
      this.AimParallel = true;
      float hpBefore = this.HpEnemy + this.ShieldEnemy; // combined pool (2026-12-07)
      // ARM guns only: their muzzles sit ~4.5u off the
      // axis, so the pre-fix volley straddles the target
      // at this range (the owner's repro exactly) while
      // a torso gun rides the axis and hits either way.
      var arm = this.GunsEnergy.FindAll(g => g.Slot == PartId.ArmL || g.Slot == PartId.ArmR);
      this.FireLaserVolley(camPos + this.AimDir * Aim.ConvergenceRange, arm);
      Dbg.Print($"BEAMSHOT LONG range={this.FarConverge:F0} rootDist={this.Player.RootPos.DistanceTo(this.Enemy.RootPos):F0} "
        + $"armGuns={arm.Count} hp {hpBefore:F0} -> {this.HpEnemy + this.ShieldEnemy:F0} {(this.HpEnemy + this.ShieldEnemy < hpBefore ? "HIT" : "MISS")}");
      this.AimParallel = false;
      this.BsPhase = BeamPhase.LongFrame; this.BsT = 0;
    }
    else if (this.BsPhase == BeamPhase.LongFrame && this.BsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_long.png");
      this.BsPhase = BeamPhase.SkyFire; this.BsT = 0;
    }
    else if (this.BsPhase == BeamPhase.SkyFire && this.BsT > BsFireSeconds)
    {
      // Sky fire (owner, 2026-12-27: lasers can't shoot
      // in the sky - muzzle flashes show, no rays). Pitch
      // past the torso clamp through the live chase-camera
      // aim path, exactly as a player sky shot runs, fire
      // every energy gun and log the rendered beam state.
      this.CamMode = CamMode.Chase;
      this.Player.AimPitchWide = BsSkyPitch;
      this.Player.TorsoPitch = BsSkyPitch;
      this.UpdateCamera(0f);
      var aim = this.TorsoAimPoint();
      int before = this.BeamsSpawned;
      this.FireLaserVolley(aim, this.GunsEnergy);
      Dbg.Print($"BEAMSHOT SKY parallel={this.AimParallel} farConverge={this.FarConverge:F0} aimDir={this.AimDir} "
        + $"guns={this.GunsEnergy.Count} beamsSpawned={this.BeamsSpawned - before} live={this.LiveBeams.Count} "
        + $"cam={this.Cam.GlobalPosition} skySphere={(this.SkySphere != null)}");
      foreach (var live in this.LiveBeams)
      {
        var mi = live.Node;
        Dbg.Print($"BEAMSHOT SKY beam slot={live.Slot} origin={mi.GlobalTransform.Origin} end={live.End} "
          + $"basisY={mi.GlobalTransform.Basis.Y} visible={mi.IsVisibleInTree()} aabb={mi.GetAabb()} "
          + $"camDist={this.Cam.GlobalPosition.DistanceTo(mi.GlobalTransform.Origin):F0}");
      }
      this.BsPhase = BeamPhase.SkyFrame; this.BsT = 0;
    }
    else if (this.BsPhase == BeamPhase.SkyFrame && this.BsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_sky.png");
      Dbg.Print("BEAMSHOT DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateBeamTrackProbe(float dt)
  {
    this.BtT += dt;
    if (this.BtPhase == BeamTrackPhase.Stage && this.BtT > BtStageSeconds)
    {
      this.SetRiderSelection(RiderId.Ares, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this.Lab != null) { this.Lab.QueueFree(); this.Lab = null; }
      this.LabOpen = false;
      if (this.LabLight != null)
      {
        this.LabLight.Visible = false;
      }
      this.SetHudPanelsVisible(true); if (this.Radar != null)
      {
        this.Radar.Visible = true;
      }
      var ahead = this.Player.RootPos + RiderWalker.HeadingVec(this.Player.TorsoYawWorld) * BtEnemyAhead;
      ahead.Y = Main.HeightAt(ahead.X, ahead.Z);
      this.Enemy.Teleport(ahead, this.Player.TorsoYawWorld + Mathf.Pi);
      this.BtPhase = BeamTrackPhase.Drive; this.BtT = 0;
    }
    else if (this.BtPhase == BeamTrackPhase.Drive)
    {
      this.Player.SetDrive(this.Player.LegsYaw, this.PlayerSpec.MaxSpeed * RunFactor);
      if (this.BtT > BtDriveSeconds)
      {
        var aim = this.Enemy.RootPos + Vector3.Up * BtAimHeight;
        var las = this.GunsEnergy.FindAll(g => g.Def.Beam != BeamKind.Ppc);
        this.BtRootAtFire = this.Player.RootPos;
        Dbg.Print($"BEAMTRACK fire speed={this.Player.Speed:F2} root={this.Player.RootPos} guns={las.Count}");
        this.FireLaserVolley(aim, las);
        this.BtPhase = BeamTrackPhase.Fired; this.BtT = 0;
      }
    }
    else if (this.BtPhase == BeamTrackPhase.Fired)
    {
      this.Player.SetDrive(this.Player.LegsYaw, this.PlayerSpec.MaxSpeed * RunFactor);
      if (this.BtT > BtMeasureSeconds)
      {
        float worst = 0f;
        int beams = 0;
        foreach (var live in this.LiveBeams)
        {
          if (live.Node is MeshInstance3D mi && mi.Mesh is QuadMesh quad)
          {
            var start = mi.GlobalTransform.Origin - mi.GlobalTransform.Basis.Y * (quad.Size.Y * 0.5f);
            float best = float.MaxValue;
            foreach (var slot in new[] { PartId.ArmL, PartId.ArmR })
            {
              best = Mathf.Min(best, start.DistanceTo(this.MuzzleForSlot(slot)));
            }
            worst = Mathf.Max(worst, best);
            beams++;
            Dbg.Print($"BEAMTRACK beam start={start} muzzleOffset={best:F2}");
          }
        }
        float moved = this.Player.RootPos.DistanceTo(this.BtRootAtFire);
        Dbg.Print($"BEAMTRACK beams={beams} worstOffset={worst:F2} rootMoved={moved:F2} speed={this.Player.Speed:F2} "
          + (beams > 0 && worst < 0.5f ? "PASS" : "FAIL"));
        this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_track.png");
        this.BtPhase = BeamTrackPhase.Done;
        this.GetTree().Quit(0);
      }
    }
  }

  private void BeamLaserFrame()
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
    var origin = this.Player.RootPos + Vector3.Up * (this.Player.Height * LockTrackHeightFraction);
    for (int k = 0; k < BsScanBearings && stageDir == Vector3.Zero; k++)
    {
      var d = RiderWalker.HeadingVec(k / (float)BsScanBearings * Mathf.Tau);
      var fp = this.Player.RootPos + d * BsLongDistance;
      var dest = new Vector3(fp.X, Main.HeightAt(fp.X, fp.Z) + this.Enemy.Height * LockTrackHeightFraction, fp.Z);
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
      this.BsPhase = BeamPhase.LongFrame; this.BsT = 0;
      return;
    }
    this.Player.Teleport(this.Player.RootPos, RiderWalker.YawOf(stageDir));
    far.Y = Main.HeightAt(far.X, far.Z);
    this.Enemy.Teleport(far, RiderWalker.YawOf(-stageDir));
    this.BsPhase = BeamPhase.LongFire; this.BsT = 0;
  }

  private void UpdateControlsShot(float dt)
  {
    this.CsT += dt;
    if (this.CsT > CsDialogSeconds && this.CsT <= CsDialogSeconds + dt && this.ControlsDialog != null)
    {
      this.ControlsDialog.Open();
    }

    if (this.CsT > CsCaptureSeconds)
    {
      var img = this.GetViewport().GetTexture().GetImage();
      img.SavePng(ProofDir + "controls.png");
      Dbg.Print("CONTROLSSHOT saved");
      this.GetTree().Quit(0);
    }
  }

}
