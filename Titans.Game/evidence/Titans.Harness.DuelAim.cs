using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void DuelAim(float delta)
  {
    // round-27 model): pitch and twist steer
    // TorsoAimPoint, and the crosshair is the screen
    // center the axis projects to.
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.PhaseT > AimTimeoutSeconds) { Dbg.Err("DUEL FAIL: aim phase timeout"); this.GetTree().Quit(1); }
    if (this.CurrentAimStep == AimStep.InitialChecks && this.PhaseT > AimStepGateSeconds)
    {
      this.AimInitialChecks();
    }
    else if (this.CurrentAimStep == AimStep.RenderedPitchUp && this.PhaseT - this.AimT0 > AimRenderWaitSeconds)
    {
      this.AimRenderedPitchUp();
    }
    else if (this.CurrentAimStep == AimStep.RenderedPitchDown && this.PhaseT - this.AimT0 > AimRenderWaitSeconds)
    {
      this.AimRenderedPitchDown();
    }
    else if (this.CurrentAimStep == AimStep.RocketLob)
    {
      this.AimRocketLob();
    }
    else if (this.CurrentAimStep == AimStep.TorsoIndependence)
    {
      this.AimTorsoIndependence(delta);
    }
  }

  private void AimInitialChecks()
  {
    this.ResetDuel();
    this.Player.Teleport(TestMarkPlayer, 0f);
    this.Enemy.Teleport(TestMarkEnemy, Mathf.Pi);
    this.PlayerYaw = 0f; this.EnemyYaw = Mathf.Pi;
    this.PlayerVel = Vector3.Zero;
    this.PrevPlayerRoot = this.Player.RootPos;
    this.CamMode = CamMode.Chase;
    // Project through the camera the capture will use:
    // run one camera update now, otherwise the reticle
    // measurements use last phase's camera pose.
    this.UpdateCamera(0f);
    this.Player.TorsoTwist = 0f;
    this.Player.TorsoPitch = AimPitchUp;
    var aimUp = this.TorsoAimPoint();
    this.Player.TorsoPitch = AimPitchDown;
    var aimDown = this.TorsoAimPoint();
    if (aimUp.Y < aimDown.Y + AimPitchHeightGap)
    { Dbg.Err($"DUEL FAIL: torso pitch does not steer the aim (up Y={aimUp.Y:F1} down Y={aimDown.Y:F1})"); this.GetTree().Quit(1); return; }
    this.Player.TorsoPitch = 0f;
    var aimC = this.TorsoAimPoint();
    this.Player.TorsoTwist = AimTwistAngle;
    var aimT = this.TorsoAimPoint();
    float dxz = new Vector2(aimT.X - aimC.X, aimT.Z - aimC.Z).Length();
    if (dxz < AimTwistSteerMin)
    { Dbg.Err($"DUEL FAIL: torso twist does not steer the aim (dxz={dxz:F2})"); this.GetTree().Quit(1); return; }
    // WIDE AIM (round 13, round-27 form): the mouse
    // target is not bound by the torso clamp - with
    // AimPitchWide driven to -1.05 the convergence
    // must land on the ground right in front of the
    // feet, under the center crosshair (the aim
    // point rides the camera axis now, so it
    // projects to the center), while the torso's
    // own pitch stays clamped at -0.32.
    this.Player.TorsoTwist = 0f;
    this.Player.TorsoPitch = 0f;
    this.Player.AimPitchWide = AimWideStagedPitch;
    this.UpdateCamera(0f); // a real frame runs the camera before the aim is read
    var aimWide = this.TorsoAimPoint();
    var scrW = this.Cam.UnprojectPosition(aimWide);
    var vpW = this.GetViewport().GetVisibleRect().Size;
    if (this.AimTarget != Roles.Terrain || aimWide.DistanceTo(this.Player.RootPos) > AimWideReachMax
      || scrW.DistanceTo(vpW * 0.5f) > AimWideCenterTolerance)
    {
      Dbg.Err($"DUEL FAIL: wide aim cannot reach the feet (target='{this.AimTarget}' dist={aimWide.DistanceTo(this.Player.RootPos):F1} scr=({scrW.X:F0}"
      + $",{scrW.Y:F0}) center=({vpW.X * 0.5f:F0},{vpW.Y * 0.5f:F0})"); this.GetTree().Quit(1); return;
    }
    if (this.Player.TorsoPitch < TorsoPitchClampThreshold)
    { Dbg.Err("DUEL FAIL: torso pitch escaped its clamp"); this.GetTree().Quit(1); return; }
    this.Player.AimPitchWide = float.NaN;
    Dbg.Print($"DUEL WIDEAIM PASS free mouse pitch reaches the ground in front of the feet, on the crosshair "
      + $"(dist {aimWide.DistanceTo(this.Player.RootPos):F1}u); torso pitch stays clamped");
    // Reticle TRUTH (round 27): at every pitch the
    // crosshair must BE the screen center, and the
    // convergence point (what the weapons converge
    // on) must project onto that same center - the
    // camera axis is the aim, so cursor and impact
    // can never disagree. (The round-8 contract,
    // restated for center-crosshair aiming.)
    this.Player.TorsoTwist = 0f;
    var vpAim = this.GetViewport().GetVisibleRect().Size;
    var ctrAim = vpAim * 0.5f;
    for (int i = 0; i <= ReticleSweepSteps; i++)
    {
      this.Player.TorsoPitch = ReticlePitchStart + i * ReticlePitchStep;
      this.UpdateCamera(0f);
      this.AimPoint = this.TorsoAimPoint();
      this.UpdateReticle();
      if (this.Cross.ReticlePos.DistanceTo(ctrAim) > ReticleCenterTolerance)
      {
        Dbg.Err($"DUEL FAIL: crosshair is not at screen center (step {i}: got {this.Cross.ReticlePos}, center {ctrAim}"
        + $")"); this.CurrentAimStep = AimStep.Failed; this.GetTree().Quit(1); return;
      }
      var proj = this.Cam.UnprojectPosition(this.ReticlePoint);
      if (proj.DistanceTo(ctrAim) > ReticleProjectionTolerance)
      {
        Dbg.Err($"DUEL FAIL: convergence point off the crosshair (step {i}: proj ({proj.X:F0},{proj.Y:F0}), center ({ctrAim.X:F0},{ctrAim.Y:F0}"
        + $"))"); this.CurrentAimStep = AimStep.Failed; this.GetTree().Quit(1); return;
      }
    }
    if (this.CurrentAimStep == AimStep.Failed)
    {
      return; // sweep failed above; Quit(1) already queued
    }
    // The synthesis contract, tested through the REAL
    // weapon: cursor low on the Hector => the laser
    // HITS him; cursor raised above him => it MISSES
    this.AimPitchSweep();
    this.AimBeamEndCheck(aimDown, aimUp, dxz);
    // Rendered-pitch check next (steps 1-2): the AIM
    // math above is property-based; these read the
    // skeleton's actual facing after a StepWalker ran.
    this.Player.TorsoTwist = 0f;
    this.Player.TorsoPitch = RenderedPitchUp;
    this.AimT0 = this.PhaseT;
    this.CurrentAimStep = AimStep.RenderedPitchUp;
  }

  private void AimPitchSweep()
  {
    // (the guns fire along their own lines through
    // the cursor's point, so the pointer and the
    // shots agree).
    this.EnemyDmgEvents = 0;
    this.CdLaser = 0f;
    // Round 27: hunt the pitch that puts the center
    // crosshair on the Hector, the way a player
    // does - the fixed -0.10 fixture belonged to
    // the old free-reticle geometry.
    bool onFoe = false;
    for (float tp = PitchSweepStart; tp >= PitchSweepEnd; tp -= PitchSweepStep)
    {
      this.Player.TorsoPitch = tp;
      this.UpdateCamera(0f);
      this.AimPoint = this.TorsoAimPoint();
      if (this.AimTarget == Roles.Enemy) { onFoe = true; break; }
    }
    if (!onFoe)
    { Dbg.Err("DUEL FAIL: no pitch puts the crosshair on the Hector"); this.GetTree().Quit(1); return; }
    this.FireLaser(this.AimPoint);
    if (this.EnemyDmgEvents < 1)
    { Dbg.Err("DUEL FAIL: cursor low on the Hector but the laser missed him"); this.GetTree().Quit(1); return; }
    int evAfterHit = this.EnemyDmgEvents;
    this.CdLaser = 0f;
    // 1.0 rad, not the old 0.30: on the domed map
    // (round 25) the test pair stands on the center
    // hill, and the crest behind the Hector is higher
    // than his head - a 0.30 line to the crest point
    // legitimately clips his torso box on the way.
    // The phase's contract is "cursor clearly above
    // him => a miss", so the fixture aims clearly
    // above: sky, not crest.
    this.Player.TorsoPitch = AimSkyPitch;
    this.AimPoint = this.TorsoAimPoint();
    this.FireLaser(this.AimPoint);
    if (this.EnemyDmgEvents > evAfterHit)
    { Dbg.Err("DUEL FAIL: cursor above the Hector but a shot still hit him"); this.GetTree().Quit(1); }
    // Beam length on a miss (owner, 2026-11-25,
  }

  private void AimBeamEndCheck(Vector3 aimDown, Vector3 aimUp, float dxz)
  {
    // physical beams): the beam runs its gun's
    // full range along its own line, PAST the
    // cursor's point - the round-20 rule that it
    // stops at the cursor is retired.
    float beamLen = -1f;
    for (int i = this.Fx.Count - 1; i >= 0; i--)
    {
      if (this.Fx[i].Node is MeshInstance3D bmi && bmi.Mesh is QuadMesh quad) { beamLen = quad.Size.Y; break; }
    }

    float wantLen = this.GunsEnergy[this.GunsEnergy.Count - 1].Def.Range;
    if (beamLen < 0f || Mathf.Abs(beamLen - wantLen) > BeamLengthTolerance)
    { Dbg.Err($"DUEL FAIL: sky-shot beam runs {beamLen:F1}u but the firing gun's range is {wantLen:F1}u"); this.GetTree().Quit(1); return; }
    Dbg.Print($"DUEL BEAMEND PASS sky-shot beam runs its gun's full range ({beamLen:F1}u) past the cursor point");
    // Torso twist is UNCLAMPED (owner, 2026-10-29):
    // a 195° command must stick - the torso rotates
    // the full 360°, fully backward included.
    this.Player.TorsoTwist = TwistExtremeAngle;
    if (this.Player.TorsoTwist < TwistUnclampedThreshold)
    {
      Dbg.Err($"DUEL FAIL: torso twist {Mathf.RadToDeg(this.Player.TorsoTwist):F0}"
      + $"deg was clamped (full 360 required)"); this.CurrentAimStep = AimStep.Failed; this.GetTree().Quit(1); return;
    }
    this.Player.TorsoTwist = -TwistExtremeAngle;
    if (this.Player.TorsoTwist > -TwistUnclampedThreshold)
    {
      Dbg.Err($"DUEL FAIL: torso twist {Mathf.RadToDeg(this.Player.TorsoTwist):F0}"
      + $"deg was clamped (full 360 required)"); this.CurrentAimStep = AimStep.Failed; this.GetTree().Quit(1); return;
    }
    this.Player.TorsoTwist = 0f;
    Dbg.Print($"DUEL AIM PASS pitch aimY {aimDown.Y:F1} -> {aimUp.Y:F1}, twist dxz={dxz:F1}"
      + $", crosshair IS the convergence point: laser hits low, misses high; twist unclamped (full 360)");
  }

  private void AimRenderedPitchUp()
  {
    var fUp = this.Player.EngineTorsoFacing();
    if (fUp.Y < AimFrameUpMinY)
    { Dbg.Err($"DUEL FAIL: rendered torso does not pitch UP with +pitch (facingY={fUp.Y:F3})"); this.GetTree().Quit(1); return; }
    this.AimUpY = fUp.Y;
    this.Player.TorsoPitch = RenderedPitchDown;
    this.AimT0 = this.PhaseT;
    this.CurrentAimStep = AimStep.RenderedPitchDown;
  }

  private void AimRenderedPitchDown()
  {
    var fDn = this.Player.EngineTorsoFacing();
    if (fDn.Y > AimFrameDownMaxY)
    { Dbg.Err($"DUEL FAIL: rendered torso does not pitch DOWN with -pitch (facingY={fDn.Y:F3})"); this.GetTree().Quit(1); return; }
    Dbg.Print($"DUEL AIM RENDER PASS rendered torso follows the pitch: up facingY={this.AimUpY:F3}, down facingY={fDn.Y:F3}");
    // Rocket-lob check (round 7): pitch up at the sky
    // over the Hector and loose a salvo - the first
    // rocket's launch elevation must track the
    // pointer (bounded lob), not mortar vertically.
    this.Player.TorsoTwist = 0f;
    this.Player.TorsoPitch = RocketLobPitch;
    this.CdLrm = 0f;
    this.AimProj0 = this.Shots.Count;
    this.FireLrmSalvo(this.TorsoAimPoint());
    this.AimT0 = this.PhaseT;
    this.CurrentAimStep = AimStep.RocketLob;
  }

  private void AimRocketLob()
  {
    if (this.Shots.Count > this.AimProj0)
    {
      var pr = this.Shots[this.Shots.Count - 1];
      float elev = Mathf.Asin(Mathf.Clamp(pr.Vel.Y / Mathf.Max(pr.Vel.Length(), 0.01f), -1f, 1f));
      if (elev > RocketElevMax)
      { Dbg.Err($"DUEL FAIL: sky-aim rocket mortared at elevation {elev:F2} rad (pointer was 0.30)"); this.GetTree().Quit(1); return; }
      if (elev < RocketElevMin)
      { Dbg.Err($"DUEL FAIL: sky-aim rocket barely rose (elevation {elev:F2})"); this.GetTree().Quit(1); return; }
      Dbg.Print($"DUEL AIM ROCKET PASS sky-aim launch elevation={elev:F2} rad vs pointer 0.30 - the lob is bounded");
      // Torso-independence setup (round 7): anchor
      // the mouse bearing here, then spin the LEGS
      // for a second - the torso's world bearing
      // must not follow them.
      this.TorsoWorldYaw = this.Player.TorsoYawWorld;
      this.AimWorld0 = this.Player.TorsoYawWorld;
      this.AimLegs0 = this.PlayerYaw;
      this.AimT0 = this.PhaseT;
      this.CurrentAimStep = AimStep.TorsoIndependence;
    }
    else if (this.PhaseT - this.AimT0 > AimSalvoTimeoutSeconds) { Dbg.Err("DUEL FAIL: sky-aim salvo never launched"); this.GetTree().Quit(1); }
  }

  private void AimTorsoIndependence(float delta)
  {
    // Legs rotate at the A/D rate for ~1s while the
    // mouse bearing stays put: MaintainTorsoWorldYaw
    // (the live path's own method) must hold the
    // torso's world yaw steady throughout.
    this.PlayerYaw += CaptureOrbitRate * delta;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    this.MaintainTorsoWorldYaw();
    if (this.PhaseT - this.AimT0 > AimTorsoCheckSeconds)
    {
      float legsTurned = this.PlayerYaw - this.AimLegs0;
      float torsoDrift = Mathf.Abs(RiderWalker.WrapAngle(this.Player.TorsoYawWorld - this.AimWorld0));
      if (legsTurned < AimLegTurnMin)
      { Dbg.Err($"DUEL FAIL: torso-indep setup only turned the legs {legsTurned:F2} rad"); this.GetTree().Quit(1); return; }
      if (torsoDrift > AimTorsoDriftMax)
      { Dbg.Err($"DUEL FAIL: legs dragged the torso by {torsoDrift:F3} rad (mouse must own the bearing)"); this.GetTree().Quit(1); return; }
      Dbg.Print($"DUEL AIM TORSO-INDEP PASS legs turned {legsTurned:F2} rad under a fixed mouse bearing; torso drift {torsoDrift:F3} rad");
      // Restore the original facing for the proof
      // frame (the spin left the legs yawed away).
      this.PlayerYaw = this.AimLegs0;
      this.Player.SetDrive(this.PlayerYaw, 0f);
      // Proof frame: torso pitched up - the reticle
      // sits on the true aim point above the Hector.
      this.Player.TorsoTwist = 0f;
      this.Player.TorsoPitch = CaptureProofPitch;
      this.AimPoint = this.TorsoAimPoint();
      this.UpdateReticle();
      this.CurrentAimStep = AimStep.ProofFrame;
      this.QueueCapture(ProofDir + "duel_aim.png", CaptureTags.Aim, CamMode.Chase, () =>
                  {
                    this.QueueCapture(ProofDir + "duel_collision_rider.png", CaptureTags.Rider, CamMode.RiderSide);
                    this.SetPhase(DuelPhase.Shield);
                  });
    }
  }

}
