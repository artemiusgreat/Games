using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: capture pipeline and the proof/live camera modes.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  // Sniper view state (RMB toggles; see the chase branch of
  // UpdateCamera and the mouse-look scaling in Player input).
  private bool Sniper;
  private ShaderMaterial SkySphereMaterial; // sphere sky material, cached for the per-frame horizon dip update
  private float SkyHorizonDip; // last dip sent to the shader (radians); resent only when it moves
  private const float SniperFov = 16f;
  private const string DuelChaseCapture = "res://proof/duel_chase.png"; // harness capture output
  private const float BaseFov = 70f;               // the chase camera's normal field of view
  private const float HeroLightHeight = 15f;       // hero light offset above the player
  private const float BoomLength = 26f;            // chase boom at chassis scale 1 (x k in code)
  private const float BoomMinLength = 8f;          // steep-pitch boom floor (x k)
  private const float CameraFloorClearance = 1.3f; // the boom/floor clamps keep the camera this far off the ground
  private const float AnchorHeightFactor = 1.15f;  // boom anchor height, in chassis heights
  private const float AnchorPitchLiftFactor = 0.22f; // extra anchor lift at the pitch cap
  private const float AimPitchCapSin = 0.9757f;    // sin of the +-1.35 rad aim pitch cap
  private const float FovEaseRate = 11f;           // sniper zoom ease
  private const float ShakeAmplitude = 0.3f;       // camera shake offset scale
  private const float ReferenceChassisHeight = 13f; // boom distances scale with chassis height over this reference
  private const float BoomShortenPitchMin = 0.05f; // aim pitch (dir Y) past which the boom may shorten
  private const float ShakeMinAmplitude = 0.002f;  // shake below this is not worth jittering the camera
  private const float ShakeVerticalJitter = 0.6f;  // vertical shake offset range (+/- this)
  private const float MinLookStepSq = 0.0001f;     // squared-distance guard: the look target must differ from the camera

  // Proof-camera staging (owner, 2026-11-27): each capture
  // mode's offset from the rider/pad/point it frames and
  // its look offset, named per mode. Absolute world
  // positions in the vista modes stay inline - they are
  // placement coordinates, not offsets.
  private static readonly Vector3 MissionBaseCamOffset = new(46f, 17f, 46f);
  private static readonly Vector3 MissionBaseLookOffset = new(0f, 7f, 0f);
  private const float MissionVistaOffsetX = 30f, MissionVistaHeight = 60f, MissionVistaOffsetZ = 95f;
  private const float MissionVistaLookHeight = 16f; // look target's height over the far terrain sample
  private const float SlopeVistaCamHeight = 30f, SlopeVistaLookHeight = 4f; // heights over the sampled terrain
  private const float SlopeCloseCamHeight = 6f, SlopeCloseLookHeight = 16f;
  private const float CanyonVistaOffsetX = 150f, CanyonVistaCamHeight = 82f, CanyonVistaOffsetZ = -60f;
  private static readonly Vector3 BlockedCamOffset = new(-21f, 9f, 17f);
  private static readonly Vector3 BlockedCamLookOffset = new(0f, 6.5f, 0f);
  private const float HomecamOffsetX = -150f, HomecamHeight = 62f, HomecamOffsetZ = 150f;
  private const float HomecamLookOffsetX = 30f, HomecamLookHeight = 8f, HomecamLookOffsetZ = -10f;
  private const float PasscamBackDistance = 55f, PasscamEyeHeight = 9f;
  private const float PasscamLookDistance = 10f, PasscamLookHeight = 1.5f;
  private const float GateskyEyeHeight = 10f, GateskyLookDistance = 100f, GateskyLookHeight = 42f;
  private const float EnemyFrontDistance = 16f;
  private static readonly Vector3 EnemyFrontCamOffset = new(0f, 5.5f, 0f);
  private static readonly Vector3 EnemyFrontLookOffset = new(0f, 6.5f, 0f);
  private static readonly Vector3 EnemySideCamOffset = new(-17.5f, 5.5f, -3f);
  private static readonly Vector3 EnemySideLookOffset = new(0f, 6.8f, 0f);
  private static readonly Vector3 WideCamOffset = new(-27f, 15f, -27f);
  private static readonly Vector3 WideLookOffset = new(0f, 5f, 0f);
  private static readonly Vector3 TwistCamOffset = new(-11f, 7f, -11f);
  private static readonly Vector3 TwistLookOffset = new(0f, 8f, 0f);
  private static readonly Vector3 PropSpotOffset = new(6f, 0f, 16f); // the staged prop's offset from the player
  private static readonly Vector3 PropCamOffset = new(11f, 5f, 11f);
  private static readonly Vector3 PropLookOffset = new(0f, 3.5f, 0f);
  private const float WpnSideCamHeight = 6.0f, WpnRocketsCamHeight = 10.5f;
  private const float WpnSideCamOffsetX = -26f, WpnSideCamOffsetZ = 3f;
  private static readonly Vector3 WpnSideLookOffset = new(0f, 6.5f, 0f);
  private static readonly Vector3 WpnDeadCamOffset = new(16f, 7f, 13f);
  private static readonly Vector3 WpnDeadLookOffset = new(0f, 6.5f, 0f);
  private const float WpnHudBackDistance = 27f, WpnHudSideOffset = 8.5f, WpnHudCamHeight = 11f;
  private const float WpnHudLookHeight = 6f, WpnHudLookForward = 9f;
  private static readonly Vector3 RiderSideCamOffset = new(-18f, 6.5f, 0f);
  private static readonly Vector3 RiderSideLookOffset = new(0f, 6f, 0f);
  private static readonly Vector3 BrkPlayerCamOffset = new(-15f, 5.5f, 5f);
  private static readonly Vector3 BrkPlayerLookOffset = new(0f, 6.5f, 0f);
  private static readonly Vector3 BrkTargetCamOffset = new(14.5f, 6.5f, -5f);
  private static readonly Vector3 BrkTargetLookOffset = new(0f, 6.5f, 0f);
  private static readonly Vector3 BrkDebrisCamOffset = new(-8.5f, 3.4f, 6.5f);
  private const float BrkDebrisLookHeight = 0.4f;
  private static readonly Vector3 DetailBuildingCamOffset = new(-10.5f, 4.6f, 10.5f);
  private static readonly Vector3 DetailBuildingLookOffset = new(0f, 3.4f, 0f);
  private static readonly Vector3 DetailTreeCamOffset = new(5.2f, 3.1f, 5.2f);
  private static readonly Vector3 DetailTreeLookOffset = new(0f, 3.4f, 0f);
  private const float PhotoTuftCamHeight = 0.55f, PhotoTuftLookHeight = 0.30f; // heights over the sampled terrain
  private static readonly Vector3 GrassCloseCamOffset = new(2.4f, 1.5f, 2.4f);
  private const float GrassCloseLookHeight = 0.25f;
  private static readonly Vector3 GrassTopCamOffset = new(0.01f, 8f, 0.01f); // near-vertical: the 0.01 keeps the look off the singularity
  private static readonly Vector3 GrassFieldCamOffset = new(-17f, 14f, 17f);
  private const float PhotoGroundEyeHeight = 2.1f, PhotoGroundLookHeight = 5.5f;
  private const float SlopeSideDistance = 15f, SlopeSideCamHeight = 4.2f, SlopeSideLookHeight = 5.5f;
  private const float GroundDuelDistance = 11f, GroundDuelCamHeight = 3.4f, GroundDuelLookHeight = 6.5f;
  // Fixed world positions of the staged vista framings.
  private const float MissionVistaLookX = 0f, MissionVistaLookZ = 240f;
  private const float SlopeVistaCamX = 120f, SlopeVistaCamZ = -120f, SlopeVistaLookX = -40f, SlopeVistaLookZ = 40f;
  private const float SlopeCloseCamX = 58f, SlopeCloseCamZ = -14f, SlopeCloseLookX = 0f, SlopeCloseLookZ = 0f;
  // Apron vista (owner, 2026-12-12): high inside the
  // north rim looking outward across the backdrop
  // apron - the tracks screenshot staged head-on.
  private const float ApronCamX = 0f, ApronCamZ = -500f, ApronCamHeight = 70f;
  // Sky zenith (owner, 2026-12-24): straight up from the
  // slope vista's camera spot - the panorama pole pinch
  // staged head-on, same spot the horizon frames use.
  private const float SkyZenithCamHeight = 30f; // over the sampled terrain, matching SlopeVistaCamHeight
  private const float ApronLookX = 0f, ApronLookY = -3f, ApronLookZ = -950f;
  private static readonly Vector3 CanyonVistaLookPos = new(-268f, 26f, 155f);
  private static readonly Vector3 WpnBlockedCamPos = new(43f, 9.5f, 17f), WpnBlockedLookPos = new(22f, 5.5f, 3f);
  private const float DetailBuildingX = 22f, DetailBuildingZ = 8f;   // the (22,8) building
  private const float DetailTreeX = -12f, DetailTreeZ = -8f;          // the hand-placed tree
  private static readonly Vector3 VistaCamPos = new(-88f, 44f, 90f), VistaLookPos = new(12f, 0f, -12f);
  private static readonly Vector3 PhotoOverCamPos = new(58f, 34f, 64f), PhotoOverLookPos = new(-6f, 0f, -6f);
  private const float PhotoTuftCamX = -18.6f, PhotoTuftCamZ = 2.2f, PhotoTuftLookX = -21.5f, PhotoTuftLookZ = -1.5f;
  private const float PhotoGroundX = -21f, PhotoGroundZ = -1f, PhotoGroundSampleZ = 0f; // the eye stands at Z, its ground is sampled at SampleZ

  // Capture tags (owner, 2026-11-27: the tag is a state
  // key - DoCapture compares it to decide when a suite
  // ends - so the literals live once, here, as constants,
  // never inline at a call site).
  private static class CaptureTags
  {
    public const string Chase = "chase";
    public const string SlopeVista = "slopeVista";
    public const string SlopeClose = "slopeClose";
    public const string ApronVista = "apronVista";
    public const string SkyZenith = "skyZenith";
    public const string Stride = "stride";
    public const string Main = "main";
    public const string Rider = "rider";
    public const string Aim = "aim";
    public const string Debris = "debris";
    public const string Boom = "boom";
    public const string FlipMid = "flipmid";
    public const string FlipLate = "fliplate";
    public const string VBefore = "vbefore";
    public const string VAfter = "vafter";
    public const string TeamFight = "teamfight";
    public const string TeamScreen = "teamscreen";
    public const string WpnHit = "wpnHit";
    public const string WLaser = "wlaser";
    public const string WRockets = "wrockets";
    public const string WBlocked = "wblocked";
    public const string WHud = "whud";
    public const string WDead = "wdead";
    public const string EnvTreeDown = "envTreeDown";
    public const string BPodFall = "bpodfall";
    public const string BDebris = "bdebris";
    public const string BNoGun = "bnogun";
    public const string BHud = "bhud";
    public const string BLimp = "blimp";
    public const string BDisabled = "bdisabled";
    public const string BHead = "bhead";
    public const string BrkKnock = "brkKnock";
    public const string Gait = "gait";
    public const string GaitF = "gaitf";
    public const string GClose = "gclose";
    public const string GField = "gfield";
    public const string GSky = "gsky";
    public const string GTop = "gtop";
    public const string MBase = "mbase";
    public const string MVista = "mvista";
    public const string PGround = "pground";
    public const string POver = "pover";
    public const string PTuft = "ptuft";
    public const string TDetB = "tdetB";
    public const string TDetT = "tdetT";
    public const string TDuel = "tduel";
    public const string TStride = "tstride";
    public const string TVista = "tvista";
  }




  private void UpdateCamera(float delta)
  {
    // The hero light rides over the player rider so it
    // reads in any shadow (owner, 2026-11-11).
    if (this.HeroLight != null && this.Player != null)
    {
      this.HeroLight.GlobalPosition = this.Player.RootPos + new Vector3(0f, HeroLightHeight, 0f);
    }

    // The lab owns the camera while it is open (owner's
    // reports, 2026-11-28: the rider showed his back and
    // the stand read tilted): _Process runs the lab frame
    // first and this update last, so the chase camera used
    // to overwrite the showroom camera every frame - the
    // lab's view angle, pan and deck alignment were all
    // computed for a camera nobody saw through, and the
    // deck, aligned to that phantom basis, sloped against
    // the chase view that was actually rendered.
    if (this.LabOpen)
    {
      this.FollowSkySphere();
      return;
    }

    if (this.UpdateCaptureCamera() || this.UpdateDetailCamera() || this.UpdateVistaCamera() || this.UpdateGroundCamera())
    {
      this.FollowSkySphere();
      return;
    }

    this.UpdateChaseCamera(delta);
    this.FollowSkySphere();
  }

  // The sphere sky container (Babylon) centres on the
  // camera every frame, whichever camera path placed it,
  // so the panorama has no parallax and never clips the
  // far plane. No rotation: the shader samples by local
  // direction, which must stay world-aligned.
  private static readonly StringName HorizonDipParam = new("horizon_dip");
  private const float HorizonDipEpsilon = 0.0001f; // resend the dip only when it moves this much (radians)
  private const float HorizonEdgeMinDistance = 500f; // dip geometry floor: never treat the apron edge as closer

  private void FollowSkySphere()
  {
    if (this.SkySphere != null && this.Cam != null)
    {
      this.SkySphere.GlobalPosition = this.Cam.GlobalPosition;
      // Horizon gradient anchor (owner, 2026-12-25): the
      // visible snowline is the backdrop apron edge, which
      // sits below eye level by the dip angle - camera
      // height over the apron plane over the edge
      // distance. The shader starts the linear haze
      // gradient at that line, so the band is the whole
      // gradient height above the snowline and shrinking
      // it compresses the gradient instead of cutting it
      // off above a flat plateau. Edge distance is the
      // apron half extent less the camera's offset from
      // the centre (nearest edge), capped at the far
      // plane where the apron clips anyway.
      if (this.SkySphereMaterial != null)
      {
        Vector3 camPos = this.Cam.GlobalPosition;
        float apronHalf = GameTheme.PhotoEnv.BackdropPlaneSize
            * (Main.TerrainSize / GameTheme.PhotoEnv.BackdropArenaReference) * 0.5f;
        float camOffset = Mathf.Sqrt(camPos.X * camPos.X + camPos.Z * camPos.Z);
        float edgeDistance = Mathf.Clamp(apronHalf - camOffset, Titans.HorizonEdgeMinDistance, this.Cam.Far);
        float height = Mathf.Max(camPos.Y + GameTheme.PhotoEnv.ApronDrop, 0f);
        float dip = Mathf.Atan(height / edgeDistance);
        if (Mathf.Abs(dip - this.SkyHorizonDip) > Titans.HorizonDipEpsilon)
        {
          this.SkyHorizonDip = dip;
          this.SkySphereMaterial.SetShaderParameter(Titans.HorizonDipParam, dip);
        }
      }
    }
  }



  private void UpdateChaseCamera(float delta)
  {
    // Boom framing (round 28, owner: "the player's rider
    // should be always visible"): the camera rides a boom
    // ON the aim axis - anchored above the rider's head,
    // positioned behind the anchor along the aim direction.
    // The boom rotates rigidly with the aim pitch, so the
    // rider's framing is the same at EVERY pitch: it hangs
    // below the anchor in the lower-center of the frame,
    // head clear of the crosshair, and can never leave the
    // frame. (Round 27's fixed high perch pitched the view
    // along the mouse but left the camera in place, so
    // looking up dropped the rider out of the bottom of
    // the frame - the owner's report.) Centered, no
    // sideways offset (owner, round 12); distances scale
    // with the chassis height, as before.
    float k = this.PlayerSpec.Height / ReferenceChassisHeight;
    var aimDir = this.AimDirWorld();
    // The anchor rides higher as |pitch| grows (up to
    // +0.22 heights at the +-1.35 cap): the torso pitches
    // with the aim, and at the extremes its head would
    // otherwise crowd the crosshair the boom is centered
    // on. Level framing (ramp ~0) is untouched.
    float upRamp = Mathf.Abs(aimDir.Y) / AimPitchCapSin;
    var anchor = this.Player.RootPos + Vector3.Up * (this.PlayerSpec.Height * (AnchorHeightFactor + AnchorPitchLiftFactor * upRamp));
    // Boom length: the full 26k while it fits. A steep
    // up-pitch swings the boom down behind the rider;
    // where the full boom would sink it into the ground,
    // shorten the boom instead of lifting the camera off
    // the axis - the camera stays ON the aim line (the
    // rider centered on it, seen from below) down to the
    // last length that keeps it above the terrain under
    // the anchor. The floor clamp below stays as a
    // backstop for sloping ground behind the rider.
    float boom = BoomLength * k;
    if (aimDir.Y > BoomShortenPitchMin)
    {
      float clearance = anchor.Y - (Main.HeightAt(anchor.X, anchor.Z) + CameraFloorClearance);
      boom = Mathf.Min(boom, Mathf.Max(BoomMinLength * k, clearance / aimDir.Y));
    }
    // NOTHING blocks the camera (owner, 2026-11-15, two
    // rulings the same evening): the camera tracks only
    // the player's rider on a fixed boom. First riders
    // stopped counting as blockers (a teammate crossing
    // behind collapsed the boom to first person); then
    // buildings too - walking the Atlantis pass arch
    // pulled the boom in the same way. The occlusion
    // pull-in/lift that used to live here is REMOVED, not
    // bypassed: no ray moves this camera. What remains is
    // pure geometry - the steep-pitch shortening above
    // and the floor clamp below, which only keeps the
    // camera out of the ground at its own position. A
    // building or arch on the boom line is simply passed
    // through; single-sided geometry renders see-through
    // from inside, so the rider stays in frame.
    var target = anchor - aimDir * boom;
    float floorY = Main.HeightAt(target.X, target.Z) + CameraFloorClearance;
    if (target.Y < floorY)
    {
      target.Y = floorY;
    }
    // No position smoothing (owner, round 29): the
    // camera sits exactly on the boom target every
    // frame. The exponential glide this replaces (rate
    // 6/s) trailed every mouse flick - measured by
    // --lag-check on the old code: one frame after a
    // hard flick the camera was still 24.6u short of
    // its target and needed 62 frames (~1s) to settle,
    // so the world kept panning after the mouse had
    // stopped, which read as the (fixed) crosshair
    // still moving - jittery aim. The aim state is set
    // directly by the input events; the camera now
    // is too.
    this.Cam.GlobalPosition = target;
    // Center-crosshair aiming (owner's pick, round 27):
    // the camera looks along the aim direction itself
    // (AimDirWorld - the mouse's yaw/pitch), so the fixed
    // center crosshair, the rendered view and the weapons'
    // convergence ray are one and the same line at every
    // range and angle. This replaces the reticle servo of
    // rounds 25-26: with no free reticle point to chase,
    // nothing pins, saturates or inverts, and the
    // close-steep parallax dead zone measured after round
    // 26 (a top-edge target unpointable inside ~18u)
    // cannot occur. Pitch is capped at +-1.35 rad, well
    // clear of the vertical LookAt singularity.
    var lookTarget = this.Cam.GlobalPosition + aimDir;
    if (this.Cam.GlobalPosition.DistanceSquaredTo(lookTarget) > MinLookStepSq)
    {
      this.Cam.LookAt(lookTarget, Vector3.Up);
    }
    // Sniper view (owner, 2026-11-22, MechWarrior-style):
    // RMB toggles a narrow 16-degree FOV on the same boom -
    // the aim line is FOV-independent, so the crosshair
    // stays true; the ease keeps the zoom from snapping.
    if (delta > 0f)
    {
      float fovT = this.Sniper ? SniperFov : BaseFov;
      this.Cam.Fov = Mathf.Lerp(this.Cam.Fov, fovT, 1f - Mathf.Exp(-FovEaseRate * delta));
    }
    if (delta > 0f && this.Shake > ShakeMinAmplitude)
    {
      this.Cam.GlobalPosition += new Vector3(
                  (float)this.Rng.NextDouble() * 2f - 1f,
                  (float)this.Rng.NextDouble() * (ShakeVerticalJitter * 2f) - ShakeVerticalJitter,
                  (float)this.Rng.NextDouble() * 2f - 1f) * (this.Shake * ShakeAmplitude);
    }
  }

  // First-person sniper (owner, 2026-12-06): while the
  // scope is up, the player's own rider is not drawn -
  // the view reads as first person. Ballistics stay
  // physical (his word the same day); only the model
  // subtree hides. The walker, its skeleton and every
  // muzzle keep tracking while hidden - hiding a node
  // stops its rendering, not its pose updates
  // (probe-verified: muzzles track teleports and live
  // fire works with the model hidden). Called from the
  // HUD update, which runs in every mode, next to the
  // scope overlay's own toggle.
  //
  // Sniper switch (owner, 2026-12-10): the hide is
  // re-derived for the WHOLE team every frame, not just
  // the driven rider - the old code only ever wrote the
  // current Player's model, so a leader switched away
  // from while scoped kept his hidden model after the
  // scope came down (only a later switch back to him
  // re-showed him). The driven rider hides while scoped;
  // every teammate always shows. Guards ride in Allies
  // too and are never driven, so they always show - the
  // loop covers them for the same reason.
  private void UpdateSniperModelVisibility()
  {
    bool hide = this.Sniper && !this.LabOpen;
    SetModelVisible(this.Player, !hide);
    foreach (var a in this.Allies)
    {
      SetModelVisible(a.Walker, true);
    }
  }

  // One rider's model subtree on or off; a missing model
  // root (rider not built yet) is a no-op, never a crash.
  private static void SetModelVisible(RiderWalker walker, bool visible)
  {
    if (walker != null && walker.ModelRoot != null)
    {
      walker.ModelRoot.Visible = visible;
    }
  }

  // Substep the walkers so their 0.1s accumulator clamp never drops
  // simulation time on slow frames (llvmpipe renders this scene at a
  // few FPS): gait, projectiles and cooldowns then share one clock at
  // any frame rate. At 60 FPS this is a single call, unchanged.
}
