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
    if (this.PointTest && this.PointHectorFirst && !this.PointSwapDone && this.Player != null && this.Player.IsReady)
    {
      // Select Hector the way the owner does - in the lab,
      // before the duel starts (hectorcam's ritual). A
      // MID-RUN swap is invalid measurement: a stale scorch
      // entry from the old walker makes UpdateCombat throw
      // every frame and freezes the reticle/camera updates
      // downstream of it (found by this probe, 2026-11-01).
      this.PointSwapDone = true;
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this.Lab != null) { this.Lab.QueueFree(); this.Lab = null; }
      this.LabOpen = false;
      if (this.LabLight != null)
      {
        this.LabLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); this.Radar.Visible = true;
      if (this.FeedLabel != null)
      {
        this.FeedLabel.Visible = true;
      }

      this.PointHector = true;
      Dbg.Print("POINTTEST selected Hector at start (lab path)");
    }
    if (this.LeaveShot && !this.LeaveShotDone && this.Player != null && this.Player.IsReady)
    {
      // Frame the exit popup over the live duel (proof only;
      // the pause itself is the Esc path's business).
      this.LeaveShotDone = true;
      this.SetHudPanelsVisible(true); this.Radar.Visible = true;
      if (this.FeedLabel != null)
      {
        this.FeedLabel.Visible = true;
      }

      this.LeaveDialog.Open();
    }
    if (this.LeaveShot && this.LeaveShotDone && !this.LeaveShotSaved)
    {
      this.LeaveShotT += (float)delta;
      if (this.LeaveShotT > 0.6f)
      {
        this.LeaveShotSaved = true;
        this.GetViewport().GetTexture().GetImage().SavePng("/tmp/leave_popup.png");
        Dbg.Print("LEAVESHOT saved");
        this.GetTree().Quit();
      }
    }
    if (this.HectorCam && !this.HectorCamDone && this.Player != null && this.Player.IsReady)
    {
      this.HectorCamDone = true;
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this.Lab != null) { this.Lab.QueueFree(); this.Lab = null; }
      this.LabOpen = false;
      if (this.LabLight != null)
      {
        this.LabLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); this.Radar.Visible = true;
      if (this.FeedLabel != null)
      {
        this.FeedLabel.Visible = true;
      }

      Dbg.Print("HECTORCAM swapped player to Hector and deployed");
    }
    if (this.HectorCam && this.HectorCamDone && !this.LabOpen)
    {
      this.HectorCamT += (float)delta;
      if (!this.HectorCamFired && this.HectorCamT > 1.2f)
      {
        this.HectorCamFired = true;
        Dbg.Print($"HECTORCAM defs energy={this.DefEnergy?.Id} ballistic={this.DefBallistic?.Id} podL={this.DefPodL?.Id} podR={this.DefPodR?.Id}");
        this.FireLaser(this.Enemy.RootPos + Vector3.Up * 6f);
        this.FireLrmSalvo(this.Enemy.RootPos);
      }
      if (this.HectorCamT > 2.5f && this.CamMode == CamMode.Chase)
      {
        var back = -RiderWalker.HeadingVec(this.Player.TorsoYawWorld);
        var camRel = this.Cam.GlobalPosition - this.Player.RootPos;
        Dbg.Print($"HECTORCAM legsYaw={this.Player.LegsYaw:F2} torsoWorld={this.Player.TorsoYawWorld:F2} engineTorso={this.Player.EngineTorsoYaw():F2}"
          + $" camBehind={camRel.Dot(back):F2} camSide={camRel.Dot(new Vector3(-back.Z, 0f, back.X)):F2}");
        this.QueueCapture(HectorChaseCapture, "hectorP", CamMode.Chase, () => this.GetTree().Quit());
        this.HectorCamT = -999f;
      }
    }

    this.ProcessLabShots();
    this.ProcessLabFrame(delta);
  }





  private void ProcessLabShots()
  {
    if (this.HectorLab && this.LabOpen && this.Lab != null)
    {
      this.HectorLab = false;
      this.SetRiderSelection(RiderId.Hector, this.EnemySpec.Id);
      Dbg.Print("HECTORLAB lab reopened on the Hector");
    }

    if (this.LabRiderId != null && this.LabOpen && this.Lab != null)
    {
      var id = this.LabRiderId.Value;
      this.LabRiderId = null;
      this.SetRiderSelection(id, this.EnemySpec.Id);
      Dbg.Print($"LABRIDER lab reopened on {id}");
    }

    if (this.MultiShot && this.LabOpen && this.Lab != null)
    {
      this.MultiShot = false;
      this.Loadout.TryAssign(this.PlayerSpec, PartId.ArmL, WeaponCatalog.MediumLaser); // LL 5 + ML 3 = 8t = arm cap exactly
      this.Loadout.TryAssign(this.PlayerSpec, PartId.PodL, WeaponCatalog.Srm);          // LRM 10 + SRM 4 in one pod
      this.Loadout.TryAssign(this.PlayerSpec, PartId.ArmR, WeaponCatalog.HeavyCannon);  // AC 12 + HC 16 = 28 > 25 cap: must refuse
      var err = this.Loadout.Check(this.PlayerSpec, PartId.ArmR, WeaponCatalog.HeavyCannon);
      this.Lab.Refresh();
      Dbg.Print($"MULTISHOT fitted arm_L={string.Join(",", this.Loadout.WeaponsIn(PartId.ArmL))} "
        + $"pod_L={string.Join(",", this.Loadout.WeaponsIn(PartId.PodL))} arm_R refused: {err}");
    }

    // The capture waits for BOTH wall time and a frame
    // count: on a software rasterizer the first frame alone
    // can take ~19s (shader compilation), so a wall-clock-only
    // trigger photographed frame 1 - before the recreated
    // lab's first _Process had run its live layout even once.
    if (this.SplatDump)
    {
      this.UpdateSplatDump();
    }

    if (this.SlopeShot)
    {
      this.UpdateSlopeShot();
    }

    if (this.StandTest)
    {
      this.UpdateStandTest();
    }

    if (this.LabShot)
    {
      this.LabShotFrames++;
    }

    if (this.LabShot && this.Lab != null && Time.GetTicksMsec() > 19500 && this.LabShotFrames > 45 && !this.LayoutDumped)
    {
      this.LayoutDumped = true;
      if (this.LabEquipTab)
      {
        this.Lab.OpenOnEquipmentTab();
      }

      if (this.LabShieldsTab)
      {
        this.Lab.OpenOnShieldsTab();
      }

      if (this.LabShieldClass > 0)
      {
        this.Lab.FitShieldClass(this.LabShieldClass);
      }

      if (this.LabThrusterClass > 0)
      {
        this.Lab.FitThrusterClass(this.LabThrusterClass);
      }

      if (this.LabRightTab != null)
      {
        this.Lab.OpenOnInfoTab(this.LabRightTab);
      }

      if (this.LabWeaponClass > 0)
      {
        this.Lab.OpenOnWeaponClass(this.LabWeaponClass);
      }

      Dbg.Print(this.Lab.DumpLayout());
      // Dev measurement: where the rider's centre lands
      // on screen against the centre column's centre -
      // the centring proof for captures (owner,
      // 2026-12-12).
      float labK = this.PlayerSpec.Height / ReferenceChassisHeight;
      var riderCentre = this.Player.RootPos + Vector3.Up * (GameTheme.World.LabCamCenterHeight * labK);
      var riderScreen = this.Cam.UnprojectPosition(riderCentre);
      var toCam = this.Cam.GlobalPosition - this.Player.RootPos;
      toCam.Y = 0f;
      float facingDeg = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(
        RiderWalker.HeadingVec(this.Player.DisplayYaw).Dot(toCam.Normalized()), -1f, 1f)));
      Dbg.Print($"LABLAYOUT riderScreenX={riderScreen.X:F0}"
        + $" columnCentreX={this.Lab.CentreColumnRect.GetCenter().X:F0}"
        + $" facingDeg={facingDeg:F1} displayYawOffsetDeg={Mathf.RadToDeg(this.Player.DisplayYawOffset):F1}"
        + $" legsYaw={this.Player.LegsYaw:F2} viewport={this.GetViewport().GetVisibleRect().Size}");
    }

    if (this.LabShot && Time.GetTicksMsec() > 20000 && this.LabShotFrames > 50)
    {
      this.LabShot = false;
      this.GetViewport().GetTexture().GetImage().SavePng("/tmp/lab_live.png");
      Dbg.Print("LABSHOT saved");
      this.GetTree().Quit();
    }

  }

  private void ProcessLabFrame(double delta)
  {
    if (this.Player == null || !this.Player.IsReady || this.Enemy == null || !this.Enemy.IsReady)
    {
      return;
    }


    if (this.LabOpen)
    {
      this.ProcessLabOpen(delta);
    }
    else
    {
      if (this.LabKeyLight != null)
      {
        this.LabKeyLight.Visible = false;
      }

      if (!Mathf.IsZeroApprox(this.Player.DisplayYawOffset))
      {
        // Any non-deploy lab exit also restores the
        // mission facing; the offset is lab-only.
        this.Player.SetDisplayYawOffset(0f);
      }
    }
  }

  // The second lab-only light (owner, 2026-12-12): a
  // warm key offset from the camera basis toward the
  // screen-left/front, so dark-painted riders read in
  // the showroom. Mission lighting never sees it.
  private void UpdateLabKeyLight()
  {
    if (this.LabKeyLight == null)
    {
      return;
    }

    this.LabKeyLight.Visible = true;
    this.LabKeyLight.GlobalBasis = new Basis(Vector3.Up, GameTheme.RiderLab.LabKeyLightYaw)
      * this.Cam.GlobalBasis
      * Basis.Identity.Rotated(Vector3.Right, GameTheme.RiderLab.LabKeyLightPitch);
  }

  private void ProcessLabOpen(double delta)
  {
    // The loading cover stays up until the warmup sweep
    // has run (owner): the lab is revealed only in its
    // settled showroom framing, never mid-sweep.
    if (this.LabLoad != null)
    {
      this.ProcessLabCover();
    }

    if (this.LabLoad != null && this.LabLoad.Visible)
    {
      this.LabLoadT += delta;
    }
    // The duel waits behind the RiderLab: a showroom view
    // (owner, MW4-style) - the rider stands front three-
    // quarter in the centre column, lit by a lab fill,
    // behind the static slot panels. A fixed angle
    // replaces the orbit (the slow sway it once carried
    // is gone, owner 2026-11-25).
    this.LabLight.Visible = true;
    if (this.Photo && this.CurrentWarmPose < WarmPose.Done)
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
      if (this.WarmStart == 0)
      {
        this.WarmStart = Time.GetTicksMsec();
      }

      this.WarmPoseFrames++;
      ulong warmEl = Time.GetTicksMsec() - this.WarmStart;
      var wc = this.Player.RootPos + Vector3.Up * GameTheme.World.LabCamCenterHeight;
      this.ProcessLabWarmPose(wc);
      this.LabLight.GlobalRotation = this.Cam.GlobalRotation;
      this.UpdateLabKeyLight();
      if (!this.WarmFx && this.CurrentWarmPose >= WarmPose.Ground)
      {
        this.WarmFx = true;
        var under = new Vector3(0f, -60f, 0f);
        this.SpawnBeam(under, under + new Vector3(6f, 2f, 0f), new Color(1f, 0.2f, 0.15f), 0.15f, 0.4f);
        this.SpawnExplosionFx(under + new Vector3(4f, 0f, 4f));
        this.SpawnImpactLight(under, new Color(1f, 0.6f, 0.3f), 3f, 12f, 0.4f);
        Dbg.Print("PHOTO warmup: camera sweep + underground FX burst");
      }
      ulong sliceEnd = this.CurrentWarmPose switch
      {
        WarmPose.Overhead => WarmOverheadSliceEndMs,
        WarmPose.Ground => WarmGroundSliceEndMs,
        WarmPose.Vista => WarmVistaSliceEndMs,
        _ => WarmLabSliceEndMs
      };
      if (warmEl > sliceEnd && this.WarmPoseFrames >= WarmMinFramesPerPose)
      {
        this.CurrentWarmPose = (WarmPose)((int)this.CurrentWarmPose
        + 1); this.WarmPoseFrames = 0;
      }
      return;
    }
    float labK = this.PlayerSpec.Height / ReferenceChassisHeight; // showroom framing scales with the chassis, like the chase cam
    var center = this.Player.RootPos + Vector3.Up * (GameTheme.World.LabCamCenterHeight * labK);
    var fwd = new Vector3(Mathf.Sin(this.Player.LegsYaw), 0f, Mathf.Cos(this.Player.LegsYaw));
    // Static showroom camera (owner, 2026-11-25): the
    // slow sinusoidal sway that used to ride this angle
    // is gone - the frame is fixed, straight and level
    // with the horizon (LookAt on world Up, no roll).
    var viewDir = fwd.Rotated(Vector3.Up, GameTheme.World.LabCamViewAngle); // mostly in front of the rider, slightly to its side
    this.Cam.GlobalPosition = center + viewDir * (GameTheme.World.LabCamDistance * labK) + Vector3.Up * (GameTheme.World.LabCamHeight * labK);
    this.Cam.LookAt(center, Vector3.Up);
    // Pan as a yaw around WORLD Up, premultiplied onto the
    // LookAt basis (owner's report, 2026-11-28: the stand
    // read tilted against the horizon): a local RotateY
    // here rolled the pitched camera - its right vector
    // left the horizontal plane, so the whole stand read
    // rotated on screen. A world yaw keeps the right
    // vector exactly level.
    // The pan angle is computed, not fixed (owner,
    // 2026-12-12: rider not centred): the three-column
    // lab's centre column sits right of screen centre by
    // an amount that changes with window width, and a
    // fixed angle also shifts further as the aspect
    // narrows, so the old constant left the rider well
    // right of the column on a wide window. Solve for
    // the yaw that projects the rider onto the centre
    // column's centre: tan(pan) = ndcX * tan(hfov/2),
    // with hfov from the vertical fov and the aspect.
    float pan = GameTheme.World.LabCamPanTrim;
    var viewport = this.GetViewport().GetVisibleRect().Size;
    var column = this.Lab?.CentreColumnRect ?? new Rect2();
    if (column.Size.X > 0f && viewport.X > 0f && viewport.Y > 0f)
    {
      float ndcX = column.GetCenter().X / viewport.X * 2f - 1f;
      float tanHalfHfov = Mathf.Tan(Mathf.DegToRad(this.Cam.Fov) * 0.5f) * viewport.X / viewport.Y;
      pan += Mathf.Atan(ndcX * tanHalfHfov);
    }
    var camBasis = new Basis(Vector3.Up, pan) * this.Cam.GlobalBasis;
    this.Cam.GlobalBasis = camBasis;
    // Deck alignment (owner, 2026-11-25): the lab stand's
    // plate grid keeps its local X parallel to the camera's
    // right vector - the transverse seams are then level
    // with the horizon BY CONSTRUCTION, on every entry path
    // and rider. The yaw comes from the same basis value
    // just assigned, not a re-read of the camera node.
    if (this.LabDeck != null)
    {
      var r = camBasis.X;
      this.LabDeck.Rotation = new Vector3(0f, Mathf.Atan2(-r.Z, r.X), 0f);
    }
    this.LabLight.GlobalRotation = this.Cam.GlobalRotation;
    this.UpdateLabKeyLight();
  }


  private void ProcessLabWarmPose(Vector3 wc)
  {
    // The poses ride on the player's position (owner:
    // "riders are not visible in the lab"): framed on
    // the arena origin, in a mission world they stared
    // at empty terrain 620u from the rider for the
    // whole sweep, and the lab read as broken. The
    // rider is in frame at every pose now.
    var pp = this.Player.RootPos;
    switch (this.CurrentWarmPose)
    {
      case WarmPose.Overhead:
        this.Cam.GlobalPosition = pp + WarmOverheadOffset;
        this.Cam.LookAt(pp + Vector3.Up * WarmLookHeight, Vector3.Up);
        break;
      case WarmPose.Ground:
        var low = pp + WarmGroundOffset;
        low.Y = Main.HeightAt(low.X, low.Z) + WarmGroundEyeHeight;
        this.Cam.GlobalPosition = low;
        this.Cam.LookAt(pp + Vector3.Up * WarmGroundLookHeight, Vector3.Up);
        break;
      case WarmPose.Vista:
        this.Cam.GlobalPosition = pp + WarmVistaOffset;
        this.Cam.LookAt(pp + Vector3.Up * WarmLookHeight, Vector3.Up);
        break;
      default:
        this.Cam.GlobalPosition = wc + WarmLabOffset;
        this.Cam.LookAt(wc, Vector3.Up);
        break;
    }
  }
  private void ProcessLabCover()
  {
    this.LabLoad.Visible = this.Photo && this.CurrentWarmPose < WarmPose.Done;
  }
}
