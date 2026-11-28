using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: capture pipeline and the proof/live camera modes.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void QueueCapture(string path, string tag, CamMode camMode, System.Action after = null)
  {
    if (this._pendingPath != null || this._capturing)
    {
      return;
    }

    this._pendingPath = path; this._pendingTag = tag; this._camMode = camMode;
    this._afterCapture = after;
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

  private async System.Threading.Tasks.Task DoCapture()
  {
    this._capturing = true;
    this._frozen = true;
    string path = this._pendingPath, tag = this._pendingTag;
    this._pendingPath = null;
    this.UpdateCamera(0f);
    await this.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    var img = this.GetViewport().GetTexture().GetImage();
    EnsureSaveDir(path);
    var err = img.SavePng(path);
    Dbg.Print($"DUEL captured {path} ({tag}) size={img.GetSize()} err={err}");
    this._frozen = false;
    this._capturing = false;
    var after = this._afterCapture;
    this._afterCapture = null;
    after?.Invoke();
    if (this._phase == DuelPhase.Captures && tag == CaptureTags.Rider)
    {
      Dbg.Print($"DUEL DONE playerSteps={this._player.Steps} enemySteps={this._enemy.Steps} enemyMaxSlide={this._enemy.MaxSlide:F4}"
        + $" playerMaxSlide={this._player.MaxSlide:F4}");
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
    if (this._camMode == CamMode.MissionBase)
    {
      var pad = Main.SpawnPads[0];
      var c = new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y);
      this._cam.GlobalPosition = c + MissionBaseCamOffset;
      this._cam.LookAt(c + MissionBaseLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.MissionVista)
    {
      var pad = Main.SpawnPads[0];
      float gy = Main.HeightAt(pad.X, pad.Y);
      this._cam.GlobalPosition = new Vector3(pad.X + MissionVistaOffsetX, gy + MissionVistaHeight, pad.Y + MissionVistaOffsetZ);
      this._cam.LookAt(new Vector3(MissionVistaLookX, Main.HeightAt(MissionVistaLookX, MissionVistaLookZ) + MissionVistaLookHeight, MissionVistaLookZ),
        Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.SlopeVista)
    {
      // Grazing view across the center relief (dome flank
      // + ridge line): the owner's streaked-mountains
      // screenshot staged head-on (--slope-shot).
      this._cam.GlobalPosition = new Vector3(SlopeVistaCamX, Main.HeightAt(SlopeVistaCamX, SlopeVistaCamZ) + SlopeVistaCamHeight, SlopeVistaCamZ);
      this._cam.LookAt(new Vector3(SlopeVistaLookX, Main.HeightAt(SlopeVistaLookX, SlopeVistaLookZ) + SlopeVistaLookHeight, SlopeVistaLookZ), Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.Stone)
    {
      // The mountain-stone check (--stone-shot): the
      // probe picks a broad steep face and parks the
      // camera off it, looking at the face.
      this._cam.GlobalPosition = this._stoneCamPos;
      this._cam.LookAt(this._stoneCamTarget, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.SlopeClose)
    {
      // Low on the dome flank, looking up it: planar-UV
      // stretch and normal streaks show here if anywhere.
      this._cam.GlobalPosition = new Vector3(SlopeCloseCamX, Main.HeightAt(SlopeCloseCamX, SlopeCloseCamZ) + SlopeCloseCamHeight, SlopeCloseCamZ);
      this._cam.LookAt(new Vector3(SlopeCloseLookX, Main.HeightAt(SlopeCloseLookX, SlopeCloseLookZ) + SlopeCloseLookHeight, SlopeCloseLookZ), Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.CanyonVista)
    {
      // From above the home valley's east side, looking
      // northwest across the bowl to the pad-1 pass: the
      // rim ring and the road notch through it should
      // fill the middle distance (AOT_TERRATEST=10).
      var pad = Main.SpawnPads[0];
      this._cam.GlobalPosition = new Vector3(pad.X + CanyonVistaOffsetX, CanyonVistaCamHeight, pad.Y + CanyonVistaOffsetZ);
      this._cam.LookAt(CanyonVistaLookPos, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.BlockedCam)
    {
      // Beside the blocked-walk test rider, at hip
      // height: the marching pose reads here - feet
      // under the body, normal cycle (AOT_TERRATEST=12).
      var p = this._player.RootPos;
      this._cam.GlobalPosition = p + BlockedCamOffset;
      this._cam.LookAt(p + BlockedCamLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.Homecam)
    {
      // High south-west of the HOME pad, looking across
      // its valley: since round 3 the home valley must
      // read as a FLAT ground-level city - no platforms,
      // ramps or island (AOT_TERRATEST=11).
      var hp = Main.SpawnPads[0];
      this._cam.GlobalPosition = new Vector3(hp.X + HomecamOffsetX, HomecamHeight, hp.Y + HomecamOffsetZ);
      this._cam.LookAt(new Vector3(hp.X + HomecamLookOffsetX, HomecamLookHeight, hp.Y + HomecamLookOffsetZ), Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.Passcam)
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
      this._cam.GlobalPosition = eye;
      this._cam.LookAt(eye + dirv * PasscamLookDistance + Vector3.Up * PasscamLookHeight, Vector3.Up);
      return true;
    }

    return false;
  }

  private bool UpdateDetailCamera()
  {
    if (this._camMode == CamMode.Gatesky)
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
      this._cam.GlobalPosition = eye;
      this._cam.LookAt(eye + dirv * GateskyLookDistance + Vector3.Up * GateskyLookHeight, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.EnemyFront)
    {
      // In front of the enemy, on its line of advance: the
      // frontal view (knee stance reads here, not from the side).
      var p = this._enemy.RootPos;
      var toPlayer = new Vector3(this._player.RootPos.X - p.X, 0f, this._player.RootPos.Z - p.Z).Normalized();
      this._cam.GlobalPosition = p + toPlayer * EnemyFrontDistance + EnemyFrontCamOffset;
      this._cam.LookAt(p + EnemyFrontLookOffset, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.EnemySide)
    {
      var p = this._enemy.RootPos;
      this._cam.GlobalPosition = p + EnemySideCamOffset;
      this._cam.LookAt(p + EnemySideLookOffset, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.Wide)
    {
      var mid = (this._player.RootPos + this._enemy.RootPos) / 2f;
      this._cam.GlobalPosition = mid + WideCamOffset;
      this._cam.LookAt(mid + WideLookOffset, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.Twist)
    {
      var p = this._player.RootPos;
      this._cam.GlobalPosition = p + TwistCamOffset;
      this._cam.LookAt(p + TwistLookOffset, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.Prop)
    {
      var mid = (this._player.RootPos + PropSpotOffset) / 2f;
      this._cam.GlobalPosition = mid + PropCamOffset;
      this._cam.LookAt(mid + PropLookOffset, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.WpnSide || this._camMode == CamMode.WpnRockets)
    {
      var mid = (this._player.RootPos + this._enemy.RootPos) / 2f;
      float h = this._camMode == CamMode.WpnRockets ? WpnRocketsCamHeight : WpnSideCamHeight;
      this._cam.GlobalPosition = mid + new Vector3(WpnSideCamOffsetX, h, WpnSideCamOffsetZ);
      this._cam.LookAt(mid + WpnSideLookOffset, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.WpnBlocked)
    {
      this._cam.GlobalPosition = WpnBlockedCamPos;
      this._cam.LookAt(WpnBlockedLookPos, Vector3.Up);
      return true;
      return true;
    }

    return false;
  }

  private bool UpdateVistaCamera()
  {
    if (this._camMode == CamMode.WpnDead)
    {
      // From the player's side (sunlit front), pulled well back.
      var p = this._enemy.RootPos;
      this._cam.GlobalPosition = p + WpnDeadCamOffset;
      this._cam.LookAt(p + WpnDeadLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.WpnHud)
    {
      // Rear three-quarter: player rider in frame, Hector visible past it.
      var torsoYaw = this._player.TorsoYawWorld;
      var fwd = RiderWalker.HeadingVec(torsoYaw);
      var right = new Vector3(-fwd.Z, 0f, fwd.X);
      this._cam.GlobalPosition = this._player.RootPos - fwd * WpnHudBackDistance + right * WpnHudSideOffset + Vector3.Up * WpnHudCamHeight;
      this._cam.LookAt(this._player.RootPos + Vector3.Up * WpnHudLookHeight + fwd * WpnHudLookForward, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.RiderSide)
    {
      var mid = (this._player.RootPos + this._enemy.RootPos) / 2f;
      this._cam.GlobalPosition = mid + RiderSideCamOffset;
      this._cam.LookAt(mid + RiderSideLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.BrkPlayer)
    {
      var p = this._player.RootPos;
      this._cam.GlobalPosition = p + BrkPlayerCamOffset;
      this._cam.LookAt(p + BrkPlayerLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.BrkTarget)
    {
      var p = this._enemy.RootPos;
      this._cam.GlobalPosition = p + BrkTargetCamOffset;
      this._cam.LookAt(p + BrkTargetLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.BrkDebris)
    {
      this._cam.GlobalPosition = this._camFocus + BrkDebrisCamOffset;
      this._cam.LookAt(this._camFocus + Vector3.Up * BrkDebrisLookHeight, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.DetailBuilding)
    {
      // Close on the (22,8) building: brick courses + glass panes.
      var bp = new Vector3(DetailBuildingX, Main.HeightAt(DetailBuildingX, DetailBuildingZ), DetailBuildingZ);
      this._cam.GlobalPosition = bp + DetailBuildingCamOffset;
      this._cam.LookAt(bp + DetailBuildingLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.DetailTree)
    {
      // Close on the hand-placed tree at (-12,-8): branches + leaves.
      var tp = new Vector3(DetailTreeX, Main.HeightAt(DetailTreeX, DetailTreeZ), DetailTreeZ);
      this._cam.GlobalPosition = tp + DetailTreeCamOffset;
      this._cam.LookAt(tp + DetailTreeLookOffset, Vector3.Up);
      return true;
    }

    else if (this._camMode == CamMode.Vista)
    {
      this._cam.GlobalPosition = VistaCamPos;
      this._cam.LookAt(VistaLookPos, Vector3.Up);
      return true;
    }

    return false;
  }

  private bool UpdateGroundCamera()
  {
    if (this._camMode == CamMode.PhotoOver)
    {
      // Photoreal probe money shot: elevated over the arena,
      // both riders in frame, mountains behind.
      this._cam.GlobalPosition = PhotoOverCamPos;
      this._cam.LookAt(PhotoOverLookPos, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.PhotoTuft)
    {
      // Debug: one tuft cluster at arm's length.
      this._cam.GlobalPosition = new Vector3(PhotoTuftCamX, Main.HeightAt(PhotoTuftCamX, PhotoTuftCamZ) + PhotoTuftCamHeight, PhotoTuftCamZ);
      this._cam.LookAt(new Vector3(PhotoTuftLookX, Main.HeightAt(PhotoTuftLookX, PhotoTuftLookZ) + PhotoTuftLookHeight, PhotoTuftLookZ), Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.GrassClose)
    {
      this._cam.GlobalPosition = this._grassPos + GrassCloseCamOffset;
      this._cam.LookAt(this._grassPos + Vector3.Up * GrassCloseLookHeight, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.GrassTop)
    {
      this._cam.GlobalPosition = this._grassPos + GrassTopCamOffset;
      this._cam.LookAt(this._grassPos, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.GrassField)
    {
      this._cam.GlobalPosition = this._grassPos + GrassFieldCamOffset;
      this._cam.LookAt(this._grassPos, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.PhotoGround)
    {
      // Ground level by the hand-placed trees, looking across
      // the road at the enemy.
      var tp = new Vector3(PhotoGroundX, Main.HeightAt(PhotoGroundX, PhotoGroundSampleZ) + PhotoGroundEyeHeight, PhotoGroundZ);
      this._cam.GlobalPosition = tp;
      this._cam.LookAt(this._player.RootPos + Vector3.Up * PhotoGroundLookHeight, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.SlopeSide)
    {
      var p = this._player.RootPos;
      var fwd = RiderWalker.HeadingVec(this._player.LegsYaw);
      var right = new Vector3(-fwd.Z, 0f, fwd.X);
      this._cam.GlobalPosition = p - right * SlopeSideDistance + Vector3.Up * SlopeSideCamHeight;
      this._cam.LookAt(p + Vector3.Up * SlopeSideLookHeight, Vector3.Up);
      return true;
      return true;
    }

    else if (this._camMode == CamMode.GroundDuel)
    {
      var p = this._player.RootPos;
      var fwd = RiderWalker.HeadingVec(this._player.LegsYaw);
      this._cam.GlobalPosition = p - fwd * GroundDuelDistance + Vector3.Up * GroundDuelCamHeight;
      this._cam.LookAt(this._enemy.RootPos + Vector3.Up * GroundDuelLookHeight, Vector3.Up);
      return true;
      return true;
    }

    return false;
  }

}