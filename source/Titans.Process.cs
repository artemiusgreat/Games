using Godot;
using Titans.Definitions;

namespace Titans;

// Titans: two-rider duel - a PLAYER rider vs an ENEMY rider, each
// fielding a chassis chosen in the RiderLab (the chassis
// live in Data/RiderSpec.cs; code names the ROLES,
// the specs name the machines). W/S throttle along the legs
// heading, A/D turn the legs, mouse twists/pitches the torso
// (full 360), chase camera on the torso facing, crosshair.
// The enemy brain advances when far, backs off when close and
// orbits in the mid band; its torso tracks the player.
// Collisions are kinematic circles resolved in code (no physics
// bodies); terrain height stays with Main.HeightAt.
//
// This class is split into partial modules (round 22):
//   Titans.cs            fields, _Ready, _Process, combat stepper, reset
//   Titans.Player.cs     input            Titans.Enemy.cs    AI + gunnery
//   Titans.Weapons.cs    aim/fire/damage  Titans.Fx.cs       particles/feedback
//   Titans.Audio.cs      sound            Titans.Environment.cs world + props
//   Titans.Lab.cs        lab/construction Titans.Hud.cs      cockpit panel
//   Titans.Camera.cs     captures/camera  Titans.Harness.cs  test drivers
// The duel scene (Duel.tscn, the project's main
// scene) runs this same class with the photo dressing on.
// Verification: --duel-test / --weapons-test / --breakable-test /
// --terrain-test / --photo-test run scripted choreographies and
// capture proof frames.

public partial class Titans : Node3D
{

  private void ProcessProbesAndLab(double delta)
  {
    if (this._pointTest && this._pointHectorFirst && !this._pointSwapDone && this._player != null && this._player.IsReady)
    {
      // Select Hector the way the owner does - in the lab,
      // before the duel starts (hectorcam's ritual). A
      // MID-RUN swap is invalid measurement: a stale scorch
      // entry from the old walker makes UpdateCombat throw
      // every frame and freezes the reticle/camera updates
      // downstream of it (found by this probe, 2026-11-01).
      this._pointSwapDone = true;
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this._lab != null) { this._lab.QueueFree(); this._lab = null; }
      this._labOpen = false;
      if (this._labLight != null)
      {
        this._labLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); this._radar.Visible = true;
      if (this._feedLabel != null)
      {
        this._feedLabel.Visible = true;
      }

      this._pointHector = true;
      Dbg.Print("POINTTEST selected Hector at start (lab path)");
    }
    if (this._leaveShot && !this._leaveShotDone && this._player != null && this._player.IsReady)
    {
      // Frame the exit popup over the live duel (proof only;
      // the pause itself is the Esc path's business).
      this._leaveShotDone = true;
      this.SetHudPanelsVisible(true); this._radar.Visible = true;
      if (this._feedLabel != null)
      {
        this._feedLabel.Visible = true;
      }

      this._leaveDialog.Open();
    }
    if (this._leaveShot && this._leaveShotDone && !this._leaveShotSaved)
    {
      this._leaveShotT += (float)delta;
      if (this._leaveShotT > 0.6f)
      {
        this._leaveShotSaved = true;
        this.GetViewport().GetTexture().GetImage().SavePng("/tmp/leave_popup.png");
        Dbg.Print("LEAVESHOT saved");
        this.GetTree().Quit();
      }
    }
    if (this._hectorCam && !this._hectorCamDone && this._player != null && this._player.IsReady)
    {
      this._hectorCamDone = true;
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this._lab != null) { this._lab.QueueFree(); this._lab = null; }
      this._labOpen = false;
      if (this._labLight != null)
      {
        this._labLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); this._radar.Visible = true;
      if (this._feedLabel != null)
      {
        this._feedLabel.Visible = true;
      }

      Dbg.Print("HECTORCAM swapped player to Hector and deployed");
    }
    if (this._hectorCam && this._hectorCamDone && !this._labOpen)
    {
      this._hectorCamT += (float)delta;
      if (!this._hectorCamFired && this._hectorCamT > 1.2f)
      {
        this._hectorCamFired = true;
        Dbg.Print($"HECTORCAM defs energy={this._defEnergy?.Id} ballistic={this._defBallistic?.Id} podL={this._defPodL?.Id} podR={this._defPodR?.Id}");
        this.FireLaser(this._enemy.RootPos + Vector3.Up * 6f);
        this.FireLrmSalvo(this._enemy.RootPos);
      }
      if (this._hectorCamT > 2.5f && this._camMode == CamMode.Chase)
      {
        var back = -RiderWalker.HeadingVec(this._player.TorsoYawWorld);
        var camRel = this._cam.GlobalPosition - this._player.RootPos;
        Dbg.Print($"HECTORCAM legsYaw={this._player.LegsYaw:F2} torsoWorld={this._player.TorsoYawWorld:F2} engineTorso={this._player.EngineTorsoYaw():F2}"
          + $" camBehind={camRel.Dot(back):F2} camSide={camRel.Dot(new Vector3(-back.Z, 0f, back.X)):F2}");
        this.QueueCapture(HectorChaseCapture, "hectorP", CamMode.Chase, () => this.GetTree().Quit());
        this._hectorCamT = -999f;
      }
    }

    this.ProcessLabShots();
    this.ProcessLabFrame(delta);
  }

  private void ProcessTests(float dt)
  {
    if (this._viewShot)
    {
      this.UpdateViewShot(dt);
      return;
    }

    if (this._pointTest)
    {
      this.UpdatePointTest(dt);
      return;
    }

    if (this._brakeTest)
    {
      this.UpdateBrakeTest(dt);
      return;
    }

    if (this.ProcessProbeTests(dt) || this.ProcessShotTests(dt))
    {
      return;
    }

    if (this._test)
    {
      this.UpdateTest(dt);
      return;
    }

    if (this._gaitShot)
    {
      this.UpdateGaitShot(dt); // dev capture rides the live branch (AI walks the enemy)
    }

    this.UpdateStreaming(dt);
    this.PassCommandIfNeeded();
    this.UpdatePlayerInput(dt);
    this.MaintainTorsoWorldYaw();
    if (this.TickReady(this._enemy))
    {
      this.UpdateEnemyAI(this.TickDt(this._enemy, dt));
    }

    if (this._foe != null && this.TickReady(this._foe.Walker))
    {
      this.UpdateFoeAI(this.TickDt(this._foe.Walker, dt));
    }

    this.UpdateAlliesAI(dt);
    this.UpdateBracketAI(dt);
    this.UpdateGuardAI(dt);
    this._aimPoint = this.TorsoAimPoint();
    if (Input.MouseMode == Input.MouseModeEnum.Captured && !this._playerDead)
    {
      // One trigger: the left mouse button fires the SELECTED
      // weapon (1/2/3 or wheel to switch - see the panel).
      var aim = this._aimPoint;
      if (Input.IsMouseButtonPressed(MouseButton.Left))
      {
        this.FireSelected(aim);
      }
    }

  }

  private bool ProcessProbeTests(float dt)
  {
    if (this._lrmProbe)
    {
      this.UpdateLrmProbe(dt);
      return true;
    }

    else if (this._boneProbe)
    {
      this.UpdateBoneProbe(dt);
      return true;
    }

    else if (this._ppcProbe)
    {
      this.UpdatePpcProbe(dt);
      return true;
    }

    else if (this._debrisProbe)
    {
      this.UpdateDebrisProbe(dt);
      return true;
    }

    else if (this._guardProbe)
    {
      this.UpdateGuardProbe(dt);
      return true;
    }

    else if (this._ffProbe)
    {
      this.UpdateFfProbe(dt);
      return true;
    }

    else if (this._sfxProbe)
    {
      this.UpdateSfxProbe(dt);
      return true;
    }

    else if (this._targetProbe)
    {
      this.UpdateTargetProbe(dt);
      return true;
    }

    else if (this._feedProbe)
    {
      this.UpdateFeedProbe(dt);
      return true;
    }

    else if (this._ambientProbe)
    {
      this.UpdateAmbientProbe(dt);
      return true;
    }

    else if (this._beamShot)
    {
      this.UpdateBeamShot(dt);
      return true;
    }

    else if (this._bindingsProbe)
    {
      this.UpdateBindingsProbe(dt);
      return true;
    }

    else if (this._stoneShot)
    {
      this.UpdateStoneShot(dt);
      return true;
    }

    else if (this._controlsShot)
    {
      this.UpdateControlsShot(dt);
      return true;
    }

    else if (this._ffaTest)
    {
      this.UpdateFfaTest(dt);
      return true;
    }

    return false;
  }

  private bool ProcessShotTests(float dt)
  {
    if (this._teamTest)
    {
      this.UpdateTeamTest(dt);
      return true;
    }

    else if (this._bracketTest)
    {
      this.UpdateBracketTest(dt);
      return true;
    }

    else if (this._deployTest)
    {
      this.UpdateDeployTest(dt);
      return true;
    }

    else if (this._freezeTest)
    {
      this.UpdateFreezeTest(dt);
      return true;
    }

    else if (this._missionTest)
    {
      this.UpdateMissionTest(dt);
      return true;
    }

    else if (this._longshotTest)
    {
      this.UpdateLongshotTest(dt);
      return true;
    }

    else if (this._rangeTest)
    {
      this.UpdateRangeTest(dt);
      return true;
    }

    else if (this._breakTest)
    {
      this.UpdateBreakTest(dt);
      return true;
    }

    else if (this._weaponsTest)
    {
      this.UpdateWeaponsTest(dt);
      return true;
    }

    else if (this._terrainTest)
    {
      this.UpdateTerrainTest(dt);
      return true;
    }

    else if (this._photoTest)
    {
      this.UpdatePhotoTest(dt);
      return true;
    }

    else if (this._grassShot)
    {
      this.UpdateGrassShot(dt);
      return true;
    }

    else if (this._boomShot)
    {
      this.UpdateBoomShot(dt);
      return true;
    }

    else if (this._flipbookTest)
    {
      this.UpdateFlipbookTest(dt);
      return true;
    }

    else if (this._lagCheck)
    {
      this.UpdateLagCheck(dt);
      return true;
    }

    return false;
  }


  private void ProcessLabShots()
  {
    if (this._hectorLab && this._labOpen && this._lab != null)
    {
      this._hectorLab = false;
      this.SetRiderSelection(RiderId.Hector, this._enemySpec.Id);
      Dbg.Print("HECTORLAB lab reopened on the Hector");
    }

    if (this._labRiderId != null && this._labOpen && this._lab != null)
    {
      var id = this._labRiderId.Value;
      this._labRiderId = null;
      this.SetRiderSelection(id, this._enemySpec.Id);
      Dbg.Print($"LABRIDER lab reopened on {id}");
    }

    if (this._multiShot && this._labOpen && this._lab != null)
    {
      this._multiShot = false;
      this._loadout.TryAssign(this._playerSpec, PartId.ArmL, WeaponCatalog.MediumLaser); // LL 5 + ML 3 = 8t = arm cap exactly
      this._loadout.TryAssign(this._playerSpec, PartId.PodL, WeaponCatalog.Srm);          // LRM 10 + SRM 4 in one pod
      this._loadout.TryAssign(this._playerSpec, PartId.ArmR, WeaponCatalog.HeavyCannon);  // AC 12 + HC 16 = 28 > 25 cap: must refuse
      var err = this._loadout.Check(this._playerSpec, PartId.ArmR, WeaponCatalog.HeavyCannon);
      this._lab.Refresh();
      Dbg.Print($"MULTISHOT fitted arm_L={string.Join(",", this._loadout.WeaponsIn(PartId.ArmL))} "
        + $"pod_L={string.Join(",", this._loadout.WeaponsIn(PartId.PodL))} arm_R refused: {err}");
    }

    // The capture waits for BOTH wall time and a frame
    // count: on a software rasterizer the first frame alone
    // can take ~19s (shader compilation), so a wall-clock-only
    // trigger photographed frame 1 - before the recreated
    // lab's first _Process had run its live layout even once.
    if (this._splatDump)
    {
      this.UpdateSplatDump();
    }

    if (this._slopeShot)
    {
      this.UpdateSlopeShot();
    }

    if (this._standTest)
    {
      this.UpdateStandTest();
    }

    if (this._labShot)
    {
      this._labShotFrames++;
    }

    if (this._labShot && this._lab != null && Time.GetTicksMsec() > 19500 && this._labShotFrames > 45 && !this._layoutDumped)
    {
      this._layoutDumped = true;
      if (this._labEquipTab)
      {
        this._lab.OpenOnEquipmentTab();
      }

      Dbg.Print(this._lab.DumpLayout());
    }

    if (this._labShot && Time.GetTicksMsec() > 20000 && this._labShotFrames > 50)
    {
      this._labShot = false;
      this.GetViewport().GetTexture().GetImage().SavePng("/tmp/lab_live.png");
      Dbg.Print("LABSHOT saved");
      this.GetTree().Quit();
    }

  }

  private void ProcessLabFrame(double delta)
  {
    if (this._player == null || !this._player.IsReady || this._enemy == null || !this._enemy.IsReady)
    {
      return;
    }


    if (this._labOpen)
    {
      this.ProcessLabOpen(delta);
    }
  }

  private void ProcessLabOpen(double delta)
  {
    // The loading cover stays up until the warmup sweep
    // has run (owner): the lab is revealed only in its
    // settled showroom framing, never mid-sweep.
    if (this._labLoad != null)
    {
      this._labLoad.Visible = this._photo && this._warmPose < WarmPose.Done;
    }

    if (this._labLoad != null && this._labLoad.Visible)
    {
      this._labLoadT += delta;
    }
    // The duel waits behind the RiderLab: a showroom view
    // (owner, MW4-style) - the rider stands front three-
    // quarter in the paperdoll area, lit by a lab fill, so
    // the slot panels sit ON the machine. A fixed angle
    // replaces the orbit (the slow sway it once carried
    // is gone, owner 2026-11-25): the paperdoll mapping
    // only makes sense from the front.
    this._labLight.Visible = true;
    if (this._photo && this._warmPose < WarmPose.Done)
    {
      // Shader warmup (#6, photo mode only): while the lab
      // is up, sweep the camera through the duel's
      // viewpoints and fire one underground FX burst, so
      // every pipeline - splat terrain, foliage, fog,
      // beams, particles - compiles BEFORE the duel
      // instead of hitching mid-fight. Timing is
      // wall-clock with a 2-frame minimum per pose, so the
      // sweep completes on any hardware (a raw delta sum
      // was skipped entirely by llvmpipe's giant first
      // frames).
      if (this._warmStart == 0)
      {
        this._warmStart = Time.GetTicksMsec();
      }

      this._warmPoseFrames++;
      ulong warmEl = Time.GetTicksMsec() - this._warmStart;
      var wc = this._player.RootPos + Vector3.Up * LabCamCenterHeight;
      // The poses ride on the player's position (owner:
      // "riders are not visible in the lab"): framed on
      // the arena origin, in a mission world they stared
      // at empty terrain 620u from the rider for the
      // whole sweep, and the lab read as broken. The
      // rider is in frame at every pose now.
      var pp = this._player.RootPos;
      switch (this._warmPose)
      {
        case WarmPose.Overhead:
          this._cam.GlobalPosition = pp + WarmOverheadOffset;
          this._cam.LookAt(pp + Vector3.Up * WarmLookHeight, Vector3.Up);
          break;
        case WarmPose.Ground:
          var low = pp + WarmGroundOffset;
          low.Y = Main.HeightAt(low.X, low.Z) + WarmGroundEyeHeight;
          this._cam.GlobalPosition = low;
          this._cam.LookAt(pp + Vector3.Up * WarmGroundLookHeight, Vector3.Up);
          break;
        case WarmPose.Vista:
          this._cam.GlobalPosition = pp + WarmVistaOffset;
          this._cam.LookAt(pp + Vector3.Up * WarmLookHeight, Vector3.Up);
          break;
        default:
          this._cam.GlobalPosition = wc + WarmLabOffset;
          this._cam.LookAt(wc, Vector3.Up);
          break;
      }
      this._labLight.GlobalRotation = this._cam.GlobalRotation;
      if (!this._warmFx && this._warmPose >= WarmPose.Ground)
      {
        this._warmFx = true;
        var under = new Vector3(0f, -60f, 0f);
        this.SpawnBeam(under, under + new Vector3(6f, 2f, 0f), new Color(1f, 0.2f, 0.15f), 0.15f, 0.4f);
        this.SpawnExplosionFx(under + new Vector3(4f, 0f, 4f));
        this.SpawnImpactLight(under, new Color(1f, 0.6f, 0.3f), 3f, 12f, 0.4f);
        Dbg.Print("PHOTO warmup: camera sweep + underground FX burst");
      }
      ulong sliceEnd = this._warmPose switch { WarmPose.Overhead => WarmOverheadSliceEndMs, WarmPose.Ground => WarmGroundSliceEndMs,
        WarmPose.Vista => WarmVistaSliceEndMs, _ => WarmLabSliceEndMs };
      if (warmEl > sliceEnd && this._warmPoseFrames >= WarmMinFramesPerPose) { this._warmPose = (WarmPose)((int)this._warmPose
        + 1); this._warmPoseFrames = 0; }
      return;
    }
    float labK = this._playerSpec.Height / ReferenceChassisHeight; // showroom framing scales with the chassis, like the chase cam
    var center = this._player.RootPos + Vector3.Up * (LabCamCenterHeight * labK);
    var fwd = new Vector3(Mathf.Sin(this._player.LegsYaw), 0f, Mathf.Cos(this._player.LegsYaw));
    // Static showroom camera (owner, 2026-11-25): the
    // slow sinusoidal sway that used to ride this angle
    // is gone - the frame is fixed, straight and level
    // with the horizon (LookAt on world Up, no roll).
    var viewDir = fwd.Rotated(Vector3.Up, LabCamViewAngle); // mostly in front of the rider, slightly to its side
    this._cam.GlobalPosition = center + viewDir * (LabCamDistance * labK) + Vector3.Up * (LabCamHeight * labK);
    this._cam.LookAt(center, Vector3.Up);
    this._cam.RotateY(LabCamPanAngle); // pan in camera space: rider right, centered under its slot panels (owner, adjusted twice at his word)
                                       // Deck alignment (owner, 2026-11-25): the lab
                                       // stand's plate grid keeps its local X parallel
                                       // to the camera's right vector - the transverse
                                       // seams are then level with the horizon BY
                                       // CONSTRUCTION, on every entry path and rider.
                                       // (The camera itself was measured level - right
                                       // vector Y = 0.0000; an earlier deck yaw computed
                                       // from the rider's facing in OpenLab still read
                                       // rotated in the owner's play.)
    if (this._labDeck != null)
    {
      var r = this._cam.GlobalBasis.X;
      this._labDeck.Rotation = new Vector3(0f, Mathf.Atan2(-r.Z, r.X), 0f);
    }
    this._labLight.GlobalRotation = this._cam.GlobalRotation;
  }
  }