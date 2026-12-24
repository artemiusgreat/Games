using Godot;
using System;
using System.Threading;
using System.Threading.Tasks;
using Titans.Definitions;

namespace Titans;

// Titans module: capture pipeline and the proof/live camera modes.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void QueueCapture(string path, string tag, CamMode camMode, Action after = null)
  {
    if (this.PendingPath != null || this.Capturing)
    {
      return;
    }

    this.PendingPath = path; this.PendingTag = tag; this.CamMode = camMode;
    this.AfterCapture = after;
  }

  // Captures write under res://proof/, which is not tracked in git;
  // create the folder on demand so a fresh clone can capture.
  private static void EnsureSaveDir(string path)
  {
    var dir = ProjectSettings.GlobalizePath(path.GetBaseDir());
    if (dir.Length > 0)
    {
      DirAccess.MakeDirRecursiveAbsolute(dir);
    }
  }

  private async Task DoCapture()
  {
    this.Capturing = true;
    this.Frozen = true;
    string path = this.PendingPath, tag = this.PendingTag;
    this.PendingPath = null;
    this.UpdateCamera(0f);
    await this.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    var img = this.GetViewport().GetTexture().GetImage();
    EnsureSaveDir(path);
    var err = img.SavePng(path);
    Dbg.Print($"DUEL captured {path} ({tag}) size={img.GetSize()} err={err}");
    this.Frozen = false;
    this.Capturing = false;
    var after = this.AfterCapture;
    this.AfterCapture = null;
    after?.Invoke();
    if (this.Phase == DuelPhase.Captures && tag == CaptureTags.Rider)
    {
      Dbg.Print($"DUEL DONE playerSteps={this.Player.Steps} enemySteps={this.Enemy.Steps} enemyMaxSlide={this.Enemy.MaxSlide:F4}"
        + $" playerMaxSlide={this.Player.MaxSlide:F4}");
      // One frame from the interactive chase camera (the player's
      // actual view) before quitting - framing proof for cam changes.
      this.QueueCapture(DuelChaseCapture, CaptureTags.Chase, CamMode.Chase);
    }
    else if (tag == CaptureTags.Chase)
    {
      this.GetTree().Quit();
    }
  }

  private bool UpdateCaptureCamera()
  {
    if (this.CamMode == CamMode.MissionBase)
    {
      var pad = Main.SpawnPads[0];
      var c = new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y);
      this.Cam.GlobalPosition = c + MissionBaseCamOffset;
      this.Cam.LookAt(c + MissionBaseLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.MissionVista)
    {
      var pad = Main.SpawnPads[0];
      float gy = Main.HeightAt(pad.X, pad.Y);
      this.Cam.GlobalPosition = new Vector3(pad.X + MissionVistaOffsetX, gy + MissionVistaHeight, pad.Y + MissionVistaOffsetZ);
      this.Cam.LookAt(new Vector3(MissionVistaLookX, Main.HeightAt(MissionVistaLookX, MissionVistaLookZ) + MissionVistaLookHeight, MissionVistaLookZ),
        Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.SlopeVista)
    {
      // Grazing view across the center relief (dome flank
      // + ridge line): the owner's streaked-mountains
      // screenshot staged head-on (--slope-shot).
      this.Cam.GlobalPosition = new Vector3(SlopeVistaCamX, Main.HeightAt(SlopeVistaCamX, SlopeVistaCamZ) + SlopeVistaCamHeight, SlopeVistaCamZ);
      this.Cam.LookAt(new Vector3(SlopeVistaLookX, Main.HeightAt(SlopeVistaLookX, SlopeVistaLookZ) + SlopeVistaLookHeight, SlopeVistaLookZ), Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.ApronVista)
    {
      // Outward across the backdrop apron (owner,
      // 2026-12-12): clamped splat edge rows streaked
      // here as long dark tracks.
      this.Cam.GlobalPosition = new Vector3(ApronCamX, Main.HeightAt(ApronCamX, ApronCamZ) + ApronCamHeight, ApronCamZ);
      this.Cam.LookAt(new Vector3(ApronLookX, ApronLookY, ApronLookZ), Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.SkyZenith)
    {
      this.PlaceSkyZenithCamera();
      return true;
    }

    else if (this.CamMode == CamMode.Stone)
    {
      // The mountain-stone check (--stone-shot): the
      // probe picks a broad steep face and parks the
      // camera off it, looking at the face.
      this.Cam.GlobalPosition = this.StoneCamPos;
      this.Cam.LookAt(this.StoneCamTarget, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.SlopeClose)
    {
      // Low on the dome flank, looking up it: planar-UV
      // stretch and normal streaks show here if anywhere.
      this.Cam.GlobalPosition = new Vector3(SlopeCloseCamX, Main.HeightAt(SlopeCloseCamX, SlopeCloseCamZ) + SlopeCloseCamHeight, SlopeCloseCamZ);
      this.Cam.LookAt(new Vector3(SlopeCloseLookX, Main.HeightAt(SlopeCloseLookX, SlopeCloseLookZ) + SlopeCloseLookHeight, SlopeCloseLookZ), Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.CanyonVista)
    {
      // From above the home valley's east side, looking
      // northwest across the bowl to the pad-1 pass: the
      // rim ring and the road notch through it should
      // fill the middle distance (AOT_TERRATEST=10).
      var pad = Main.SpawnPads[0];
      this.Cam.GlobalPosition = new Vector3(pad.X + CanyonVistaOffsetX, CanyonVistaCamHeight, pad.Y + CanyonVistaOffsetZ);
      this.Cam.LookAt(CanyonVistaLookPos, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.BlockedCam)
    {
      // Beside the blocked-walk test rider, at hip
      // height: the marching pose reads here - feet
      // under the body, normal cycle (AOT_TERRATEST=12).
      var p = this.Player.RootPos;
      this.Cam.GlobalPosition = p + BlockedCamOffset;
      this.Cam.LookAt(p + BlockedCamLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.Homecam)
    {
      // High south-west of the HOME pad, looking across
      // its valley: since round 3 the home valley must
      // read as a FLAT ground-level city - no platforms,
      // ramps or island (AOT_TERRATEST=11).
      var hp = Main.SpawnPads[0];
      this.Cam.GlobalPosition = new Vector3(hp.X + HomecamOffsetX, HomecamHeight, hp.Y + HomecamOffsetZ);
      this.Cam.LookAt(new Vector3(hp.X + HomecamLookOffsetX, HomecamLookHeight, hp.Y + HomecamLookOffsetZ), Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.Passcam)
    {
      // On the road at the home->pad2 saddle, rider
      // height, looking along the road through the arch
      // (owner round 7: the pass floor must not wear
      // the mountain's grass/stone mix - the mix ends
      // where the slope meets the ground).
      var a = Main.SpawnPads[0]; var b = Main.SpawnPads[1];
      var mid = (a + b) * 0.5f;
      var dirv = new Vector3(b.X - a.X, 0f, b.Y - a.Y).Normalized();
      var eye = new Vector3(mid.X, Main.HeightAt(mid.X, mid.Y), mid.Y) - dirv * PasscamBackDistance + Vector3.Up * PasscamEyeHeight;
      this.Cam.GlobalPosition = eye;
      this.Cam.LookAt(eye + dirv * PasscamLookDistance + Vector3.Up * PasscamLookHeight, Vector3.Up);
      return true;
    }

    return false;
  }

  // Straight up (owner, 2026-12-24): the skybox pole
  // pinch spot staged head-on. LookAt cannot aim at the
  // vertical (up-vector singularity), so the basis is set
  // directly: camera -Z (forward) is world +Y, camera +X
  // stays world +X, camera +Y is world +Z.
  private void PlaceSkyZenithCamera()
  {
    var pos = new Vector3(SlopeVistaCamX, Main.HeightAt(SlopeVistaCamX, SlopeVistaCamZ) + SkyZenithCamHeight, SlopeVistaCamZ);
    this.Cam.GlobalTransform = new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), pos);
  }

  private bool UpdateDetailCamera()
  {
    if (this.CamMode == CamMode.Gatesky)
    {
      // Gate City sky check (owner: 'Saturn ring still
      // broken'): from the home base, pitched up at the
      // ringed planet's azimuth - the planet rides ~124
      // degrees clockwise from panorama centre; in the
      // mission world that bearing lands past pad 2, so
      // aim from pad 0 toward pad 2 and tilt up.
      var pad = Main.SpawnPads[0];
      var to = Main.SpawnPads[2] - pad;
      var dirv = new Vector3(to.X, 0f, to.Y).Normalized();
      var eye = new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y) + GateskyEyeHeight, pad.Y);
      this.Cam.GlobalPosition = eye;
      this.Cam.LookAt(eye + dirv * GateskyLookDistance + Vector3.Up * GateskyLookHeight, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.EnemyFront)
    {
      // In front of the enemy, on its line of advance: the
      // frontal view (knee stance reads here, not from the side).
      var p = this.Enemy.RootPos;
      var toPlayer = new Vector3(this.Player.RootPos.X - p.X, 0f, this.Player.RootPos.Z - p.Z).Normalized();
      this.Cam.GlobalPosition = p + toPlayer * EnemyFrontDistance + EnemyFrontCamOffset;
      this.Cam.LookAt(p + EnemyFrontLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.EnemySide)
    {
      var p = this.Enemy.RootPos;
      this.Cam.GlobalPosition = p + EnemySideCamOffset;
      this.Cam.LookAt(p + EnemySideLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.Wide)
    {
      var mid = (this.Player.RootPos + this.Enemy.RootPos) / 2f;
      this.Cam.GlobalPosition = mid + WideCamOffset;
      this.Cam.LookAt(mid + WideLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.Twist)
    {
      var p = this.Player.RootPos;
      this.Cam.GlobalPosition = p + TwistCamOffset;
      this.Cam.LookAt(p + TwistLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.Prop)
    {
      var mid = (this.Player.RootPos + PropSpotOffset) / 2f;
      this.Cam.GlobalPosition = mid + PropCamOffset;
      this.Cam.LookAt(mid + PropLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.WpnSide || this.CamMode == CamMode.WpnRockets)
    {
      var mid = (this.Player.RootPos + this.Enemy.RootPos) / 2f;
      float h = this.CamMode == CamMode.WpnRockets ? WpnRocketsCamHeight : WpnSideCamHeight;
      this.Cam.GlobalPosition = mid + new Vector3(WpnSideCamOffsetX, h, WpnSideCamOffsetZ);
      this.Cam.LookAt(mid + WpnSideLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.WpnBlocked)
    {
      this.Cam.GlobalPosition = WpnBlockedCamPos;
      this.Cam.LookAt(WpnBlockedLookPos, Vector3.Up);
      return true;
    }

    return false;
  }

  private bool UpdateVistaCamera()
  {
    if (this.CamMode == CamMode.WpnDead)
    {
      // From the player's side (sunlit front), pulled well back.
      var p = this.Enemy.RootPos;
      this.Cam.GlobalPosition = p + WpnDeadCamOffset;
      this.Cam.LookAt(p + WpnDeadLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.WpnHud)
    {
      // Rear three-quarter: player rider in frame, Demeter visible past it.
      var torsoYaw = this.Player.TorsoYawWorld;
      var fwd = RiderWalker.HeadingVec(torsoYaw);
      var right = new Vector3(-fwd.Z, 0f, fwd.X);
      this.Cam.GlobalPosition = this.Player.RootPos - fwd * WpnHudBackDistance + right * WpnHudSideOffset + Vector3.Up * WpnHudCamHeight;
      this.Cam.LookAt(this.Player.RootPos + Vector3.Up * WpnHudLookHeight + fwd * WpnHudLookForward, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.RiderSide)
    {
      var mid = (this.Player.RootPos + this.Enemy.RootPos) / 2f;
      this.Cam.GlobalPosition = mid + RiderSideCamOffset;
      this.Cam.LookAt(mid + RiderSideLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.BrkPlayer)
    {
      var p = this.Player.RootPos;
      this.Cam.GlobalPosition = p + BrkPlayerCamOffset;
      this.Cam.LookAt(p + BrkPlayerLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.BrkTarget)
    {
      var p = this.Enemy.RootPos;
      this.Cam.GlobalPosition = p + BrkTargetCamOffset;
      this.Cam.LookAt(p + BrkTargetLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.BrkDebris)
    {
      this.Cam.GlobalPosition = this.CamFocus + BrkDebrisCamOffset;
      this.Cam.LookAt(this.CamFocus + Vector3.Up * BrkDebrisLookHeight, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.DetailBuilding)
    {
      // Close on the (22,8) building: brick courses + glass panes.
      var bp = new Vector3(DetailBuildingX, Main.HeightAt(DetailBuildingX, DetailBuildingZ), DetailBuildingZ);
      this.Cam.GlobalPosition = bp + DetailBuildingCamOffset;
      this.Cam.LookAt(bp + DetailBuildingLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.DetailTree)
    {
      // Close on the hand-placed tree at (-12,-8): branches + leaves.
      var tp = new Vector3(DetailTreeX, Main.HeightAt(DetailTreeX, DetailTreeZ), DetailTreeZ);
      this.Cam.GlobalPosition = tp + DetailTreeCamOffset;
      this.Cam.LookAt(tp + DetailTreeLookOffset, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.Vista)
    {
      this.Cam.GlobalPosition = VistaCamPos;
      this.Cam.LookAt(VistaLookPos, Vector3.Up);
      return true;
    }

    return false;
  }

  private bool UpdateGroundCamera()
  {
    if (this.CamMode == CamMode.PhotoOver)
    {
      // Photoreal probe money shot: elevated over the arena,
      // both riders in frame, mountains behind.
      this.Cam.GlobalPosition = PhotoOverCamPos;
      this.Cam.LookAt(PhotoOverLookPos, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.PhotoTuft)
    {
      // Debug: one tuft cluster at arm's length.
      this.Cam.GlobalPosition = new Vector3(PhotoTuftCamX, Main.HeightAt(PhotoTuftCamX, PhotoTuftCamZ) + PhotoTuftCamHeight, PhotoTuftCamZ);
      this.Cam.LookAt(new Vector3(PhotoTuftLookX, Main.HeightAt(PhotoTuftLookX, PhotoTuftLookZ) + PhotoTuftLookHeight, PhotoTuftLookZ), Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.GrassClose)
    {
      this.Cam.GlobalPosition = this.GrassPos + GrassCloseCamOffset;
      this.Cam.LookAt(this.GrassPos + Vector3.Up * GrassCloseLookHeight, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.GrassTop)
    {
      this.Cam.GlobalPosition = this.GrassPos + GrassTopCamOffset;
      this.Cam.LookAt(this.GrassPos, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.GrassField)
    {
      this.Cam.GlobalPosition = this.GrassPos + GrassFieldCamOffset;
      this.Cam.LookAt(this.GrassPos, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.PhotoGround)
    {
      // Ground level by the hand-placed trees, looking across
      // the road at the enemy.
      var tp = new Vector3(PhotoGroundX, Main.HeightAt(PhotoGroundX, PhotoGroundSampleZ) + PhotoGroundEyeHeight, PhotoGroundZ);
      this.Cam.GlobalPosition = tp;
      this.Cam.LookAt(this.Player.RootPos + Vector3.Up * PhotoGroundLookHeight, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.SlopeSide)
    {
      var p = this.Player.RootPos;
      var fwd = RiderWalker.HeadingVec(this.Player.LegsYaw);
      var right = new Vector3(-fwd.Z, 0f, fwd.X);
      this.Cam.GlobalPosition = p - right * SlopeSideDistance + Vector3.Up * SlopeSideCamHeight;
      this.Cam.LookAt(p + Vector3.Up * SlopeSideLookHeight, Vector3.Up);
      return true;
    }

    else if (this.CamMode == CamMode.GroundDuel)
    {
      var p = this.Player.RootPos;
      var fwd = RiderWalker.HeadingVec(this.Player.LegsYaw);
      this.Cam.GlobalPosition = p - fwd * GroundDuelDistance + Vector3.Up * GroundDuelCamHeight;
      this.Cam.LookAt(this.Enemy.RootPos + Vector3.Up * GroundDuelLookHeight, Vector3.Up);
      return true;
    }

    return false;
  }

}
