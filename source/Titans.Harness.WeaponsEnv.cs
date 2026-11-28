using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void WpnEnvironment()
  {
    if (this._wEnvStep == WeaponsEnvStep.Stage)
    {
      this.WpnEnvStage();
    }
    else if (this._wEnvStep == WeaponsEnvStep.TreeHit)
    {
      this.WpnEnvTreeHit();
    }
    else if (this._wEnvStep == WeaponsEnvStep.TreeSmoke)
    {
      this.WpnEnvTreeSmoke();
    }
    else if (this._wEnvStep == WeaponsEnvStep.FarTargets)
    {
      this.WpnEnvFarTargets();
    }
  }

  private void WpnEnvStage()
  {
    this.ResetDuel();
    this._wEnvT = null;
    foreach (var d in this._destructibles)
    {
      if (d.Kind == DestrKind.Tree && d.State == DestrState.Intact && this._wEnvT == null)
      {
        this._wEnvT = d;
      }
    }

    if (this._wEnvT == null) { this.WFail("no intact tree for the env phase"); return; }
    this._wEnvFx0 = this._envFxEvents; this._wEnvChunks0 = this._envChunks.Count; this._wEnvParticles0 = this._fxParticles;
    // Firing position: toward the arena center from the tree.
    var tc0 = this._wEnvT.Center;
    var toC0 = (Vector3.Zero - tc0); toC0.Y = 0f;
    var fp0 = tc0 + toC0.Normalized() * WEnvTreeDistance;
    fp0.Y = Main.HeightAt(fp0.X, fp0.Z);
    this._player.Teleport(fp0, RiderWalker.YawOf((tc0 - fp0).Normalized()));
    this._playerYaw = this._player.LegsYaw;
    this._wEnvStep = WeaponsEnvStep.TreeHit;
  }

  private void WpnEnvTreeHit()
  {
    // ONE hit of any kind destroys the tree, and its
    // shot-blocking cylinder is gone from that same
    // frame (owner's rule).
    var tc = this._wEnvT.Center;
    // The owner's live scenario, scripted - twice
    // over. He aims at the tree's VISIBLE center: the
    // crown, ~1.5u off the trunk axis at 0.75 height.
    // Round 11 converged on the trunk but the crown
    // had no collider at all, so the shot still went
    // through the leaves. Now the canopy collides:
    // the chest ray must catch it, convergence must
    // land on it, and one hit must drop the tree.
    this._player.TorsoTwist = 0f;
    // Aim the way the player does: hunt the pitch
    // until the RETICLE sits on the crown - the
    // camera-ray convergence reports the prop. With
    // the high camera that pitch is steeper than the
    // torso-to-crown line (the round-12 offset the
    // owner reported: cursor on target, hits low).
    this._cdLaser = 0f;
    Vector3 conv = Vector3.Zero; bool onCrown = false;
    var crownCtr = new Vector3(tc.X, tc.Y + this._wEnvT.Height * WEnvCrownHeightFactor, tc.Z);
    for (float pp = WEnvCrownPitchStart; pp >= WEnvCrownPitchEnd; pp -= WEnvCrownPitchStep)
    {
      this._player.TorsoPitch = pp;
      conv = this.TorsoAimPoint();
      // Any PROP along the view line is not enough -
      // the convergence must be ON this tree's crown.
      if (this._aimTarget == Roles.Prop && conv.DistanceTo(crownCtr) < WEnvCrownTolerance) { onCrown = true; break; }
    }
    if (!onCrown) { this.WFail("no pitch puts the cursor on the crown"); return; }
    this._wEnvChunks0 = this._envChunks.Count; // re-baseline at the shot so the splinter delta is the tree's alone
    this.FireLaser(conv);
    if (this._wEnvT.State != DestrState.SmokingOut) { this.WFail($"one hit did not destroy the tree (state={this._wEnvT.State})"); return; }
    var fromT = this._player.RootPos + Vector3.Up * WEnvShotOriginHeight;
    var aimT = new Vector3(tc.X, tc.Y + WEnvRubbleAimHeight, tc.Z);
    var rayT = this._hit.Ray(fromT, (aimT - fromT).Normalized(), WEnvRayRange, Roles.Player);
    if (rayT.Target == Roles.Prop && rayT.T < fromT.DistanceTo(aimT) + WEnvRubbleSlack) { this.WFail("destroyed tree still blocks shots"); return; }
    if (this._envFxEvents <= this._wEnvFx0) { this.WFail("tree died with NO destruction FX"); return; }
    int splinters = this._envChunks.Count - this._wEnvChunks0;
    if (splinters < 5) { this.WFail($"tree threw only {splinters} splinters (want 5)"); return; }
    int tp = this._fxParticles - this._wEnvParticles0;
    if (tp < 3) { this.WFail($"tree death spawned only {tp} particle systems (want fire burst + burning wreck)"); return; }
    Dbg.Print($"ENVTEST TREE-HIT PASS laser aimed at the visible crown (1.5u off-axis) converged on it and destroyed the tree in one hit, "
      + $"colliders removed at once, FX fired (+{splinters} splinters, {tp} particle systems)");
    this._wEnvStep = WeaponsEnvStep.TreeSmoke;
  }

  private void WpnEnvTreeSmoke()
  {
    if (!this._wCaptured) { this._wCaptured = true; this.QueueCapture(ProofDir + "env_tree_destroyed.png", CaptureTags.EnvTreeDown, CamMode.Chase); }
    if (this._wPhaseT > WEnvSmokeTimeoutSeconds) { this.WFail("destroyed tree never finished smoking out"); return; }
    if (this._wEnvT.State == DestrState.Gone)
    {
      if (GodotObject.IsInstanceValid(this._wEnvT.Node)) { this.WFail("destroyed tree node still alive"); return; }
      Dbg.Print("ENVTEST TREE PASS destroyed on one hit, smoked out in ~1s, node freed");
      Dbg.Print($"WPNTEST FX sparks={this._fxSparkBursts} booms={this._fxBooms}");
      if (this._fxSparkBursts <= 0)
      {
        this.WFail("no laser spark bursts spawned");
      }

      if (this._fxBooms <= 0)
      {
        this.WFail("no rocket explosions spawned");
      }

      if (this._fxParticles <= 0)
      {
        this.WFail("no particle systems spawned");
      }

      Dbg.Print("WPNTEST FX PASS laser sparks and rocket explosions fired");
      this._wEnvStep = WeaponsEnvStep.FarTargets; this._wPhaseT = 0f;
    }
  }

  private void WpnEnvFarTargets()
  {
    // The weapons suite's captures leave _camMode on
    // a proof pose, which disables TorsoAimPoint's
    // camera-ray branch - every ENV hunt before this
    // line silently ran on the chest fallback (the
    // far Hector passed through it, masking the fact).
    // Live play is always chase; restore it here.
    this._camMode = CamMode.Chase;
    // FAR TARGET (owner, round 13): at 85u the old
    // 60u convergence cap rejected the cursor's hit
    // and shots fell back to the free point - in the
    // sky. Hunt the pitch until the cursor sits on
    // the Hector, then require exact laser damage.
    // The bearing search starts on the SE valley
    // lane: the old z-line crosses the centre dome, and since
    // the per-gun beam model (2026-11-25) the
    // muzzles - lower than the camera - strike its
    // skirt while the cursor clears it (the owner's
    // accepted crest trade-off), so that line can
    // no longer certify convergence. The endpoints
    // are nudged clear of the tree scatter first
    // (WFarClearSpot): a muzzle that starts inside
    // a canopy cylinder loses its shot at T=0.
    this._hpEnemy = this._enemySpec.MaxHp;
    var farE = this.WFarClearSpot(WFarEnemyX, WFarEnemyZ);
    float farR = new Vector2(WFarPlayerX - farE.X, WFarPlayerZ - farE.Z).Length();
    float farBaseAng = Mathf.Atan2(WFarPlayerZ - farE.Z, WFarPlayerX - farE.X);
    Vector3 convF = Vector3.Zero; bool onFar = false;
    // Per-gun beams (owner, 2026-11-25): the
    // cursor's convergence no longer certifies a
    // hit by itself - a muzzle sits lower than the
    // camera and offset from it, so a crest (or a
    // tree at the muzzle) can eat the volley while
    // the cursor sits on the target; that is the
    // owner's accepted trade-off of the physical-
    // beam model. The far shot is certified the way
    // live play works: a bearing and pitch where
    // the cursor is on the Hector AND at least one
    // gun's own cast reaches him. The valley lane
    // is tried first; if its muzzle line is crest-
    // eaten the search walks the whole 85u circle
    // around the Hector and keeps the first clear
    // bearing - the same searched staging the FAR
    // HILL step below runs for its hillside.
    for (int k = 0; k < BearingSweepSteps && !onFar; k++)
    {
      float ang = farBaseAng + k * BearingSweepStep;
      var cand = new Vector2(farE.X + farR * Mathf.Cos(ang), farE.Z + farR * Mathf.Sin(ang));
      if (Mathf.Abs(cand.X) > WFarSearchBound || Mathf.Abs(cand.Y) > WFarSearchBound)
      {
        continue;
      }

      var farP = this.WFarClearSpot(cand.X, cand.Y);
      float farYawP = RiderWalker.YawOf(farE - farP);
      float farYawE = RiderWalker.YawOf(farP - farE);
      this._player.Teleport(farP, farYawP);
      this._enemy.Teleport(farE, farYawE);
      this._playerYaw = farYawP; this._enemyYaw = farYawE;
      this._player.SetDrive(farYawP, 0f); this._enemy.SetDrive(farYawE, 0f);
      this._player.TorsoTwist = 0f;
      this._playerVel = Vector3.Zero; this._prevPlayerRoot = this._player.RootPos;
      this.UpdateCamera(0f);
      for (float pp = WFarPitchStart; pp >= WFarPitchEnd && !onFar; pp -= WFarPitchStep)
      {
        this._player.TorsoPitch = pp;
        var conv = this.TorsoAimPoint();
        if (this._aimTarget != Roles.Enemy)
        {
          continue;
        }

        foreach (var g in this._gunsEnergy)
        {
          if (!this._partsPlayer.Alive(g.Slot))
          {
            continue;
          }

          var mz = this.MuzzleForSlot(g.Slot);
          var toC = conv - mz;
          if (toC.Length() < MinAimDirLength)
          {
            continue;
          }

          var cast = this.AimRay(mz, toC.Normalized(), g.Def.Range, LaserHitThickness);
          if (cast.Hit && cast.Target == Roles.Enemy) { convF = conv; onFar = true; break; }
        }
      }
    }
    if (!onFar) { this.WFail("no bearing on the 85u circle gives the cursor and a gun a clear line to the far Hector"); return; }
    this._cdLaser = 0f;
    this.FireLaser(convF);
    if (this._enemySpec.MaxHp - this._hpEnemy < WFarMinDamage)
    { this.WFail($"far cursor shot did not damage the Hector (hp={this._hpEnemy:F0})"); return; }
    Dbg.Print($"ENVTEST FAR-TARGET PASS cursor convergence at 85u: laser hit the enemy for {this._enemySpec.MaxHp - this._hpEnemy:F0}");
    // FAR HILL (owner, round 13): the cursor on a
    // distant hillside with a clear line must
    // converge on the hill itself, not the sky. The
    // Hector steps aside. Staging is searched, not
    // assumed, so the harness tries pads x facings
    // with the game's own aim math and keeps the
    // first setup where a pitch hunt finds a far
    // TERRAIN convergence - the same search a player
    // does when he turns toward a slope. Round 27:
    this.WpnFarHillHunt();
  }


  private void WpnReturnFire(float dt)
  {
                                // The player reverses every 0.9s at full speed. At the
                                // original 50 u/s shell the 0.9s flight let a reversal
                                // land inside the lead window - strafing genuinely
                                // dodged. Since 2026-10-29 enemy shells fly at the unified cannon speed
                                // (owner: Hector matches the player's cannon changes,
                                // symmetric rules), flight is ~0.3s, the strafe
                                // displaces ~1.2u - inside the target's own radius -
                                // so return fire is RELIABLE now, by design. The
                                // owner flagged this as provisional: if Hector feels
                                // unfair in his visual test, the speed reverts.
    this._wStrafeT += dt;
    if (this._player.IsKnockedDown)
    {
      this._wKnocked = true;
    }

    if (this._wStrafeT > WReturnFireStrafePeriod) { this._wStrafeT = 0; this._wStrafeDir = -this._wStrafeDir; }
    float strafeYaw = this._wStrafeDir > 0 ? -Mathf.Pi / 2f : Mathf.Pi / 2f;
    this._player.SetDrive(strafeYaw, WReturnFireStrafeSpeed);
    this._player.TorsoTwist = -strafeYaw;
    this._enemy.SetDrive(Mathf.Pi, 0f);
    if (this._enemyShots != this._wPrevShots) { this._wPrevShots = this._enemyShots; this._wLastShotT = this._wPhaseT; }
    if (this._enemyShots >= WReturnFireShots && this._wPhaseT > this._wLastShotT + WReturnFireSettleSeconds)
    {
      int hits = this._playerDmgEvents;
      int misses = this._enemyShots - hits;
      if (hits < 1)
      {
        this.WFail($"hector return fire: 0 hits in {this._enemyShots} shots");
      }
      // Pass band at 150 u/s: 5..6 hits of 6. The one
      // allowed miss is the seeded ±1.2° cone at long
      // range plus pacing luck in the reversal cycle;
      // anything less means return fire broke. The old
      // 2..5 dodge band (measured at 50 u/s, verify21..26)
      // died with the dodge window itself. The sharp
      // assertion stays the exact damage total below
      // (hits x 40, no tolerance games there).
      if (hits < WReturnFireMinHits)
      {
        this.WFail($"hector return fire unreliable at matched speed: {hits} hits in {this._enemyShots} shots");
      }

      if (Mathf.Abs(this._playerDmgTotal - hits * WReturnFireDamagePerHit) > WTolerance)
      {
        this.WFail($"hector dmg total={this._playerDmgTotal:F1} != hits*40 ({hits * 40})");
      }

      Dbg.Print($"WPNTEST HECTORFIRE PASS shots={this._enemyShots} hits={hits} misses={misses} playerHp={this._hpPlayer:F0}");
      this._enemyMayFire = false;
      this._player.TorsoTwist = 0f;
      this.ResetDuel();
      this.WSetup(TestMarkPlayer, TestMarkEnemy);
      this.SetWPhase(WeaponsPhase.Kill);
    }
    if (this._wPhaseT > WReturnFireTimeoutSeconds)
    {
      this.WFail($"hector return fire timeout shots={this._enemyShots}");
    }
  }


  private void WpnFarHillHunt()
  {
    // the hunt band extends to -0.60 - the old
    // free-reticle ray descended by parallax inside
    // the old band, while the center axis is level
    // at pitch 0, so far slopes are met lower.
    this._enemy.Teleport(new Vector3(WFarHillParkX, Main.HeightAt(WFarHillParkX, WFarHillParkZ), WFarHillParkZ), Mathf.Pi);
    Vector3 convH = Vector3.Zero; bool onHill = false;
    var hillPads = WFarHillPads;
    foreach (var pad in hillPads)
    {
      if (onHill)
      {
        break;
      }

      this._player.Teleport(new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y), 0f);
      this._playerVel = Vector3.Zero; this._prevPlayerRoot = this._player.RootPos;
      for (int k = 0; k < 16 && !onHill; k++)
      {
        float a = k * Mathf.Tau / WFarHillRingSteps;
        // Teleport applies the yaw NOW; SetDrive
        // would only take effect on the next
        // walker step - the first search swept one
        // lane sixteen times (measured: no far
        // convergence anywhere, because every
        // 'facing' was still yaw 0).
        this._player.Teleport(new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y), a);
        this._playerYaw = a;
        this._player.TorsoTwist = 0f;
        this.UpdateCamera(0f);
        for (float pp = WFarHillPitchStart; pp >= WFarHillPitchEnd; pp -= WFarHillPitchStep)
        {
          this._player.TorsoPitch = pp;
          convH = this.TorsoAimPoint();
          if (this._aimTarget == Roles.Terrain && convH.DistanceTo(this._player.RootPos) > WFarHillMinDistance) { onHill = true; break; }
        }
      }
    }
    if (!onHill) { this.WFail("no pad/facing puts the cursor on a far hillside"); return; }
    Dbg.Print($"ENVTEST FAR-HILL PASS cursor converges on the hillside at {convH.DistanceTo(this._player.RootPos):F0}u with a clear line");
    Dbg.Print("WPNTEST DONE");
    this.GetTree().Quit(0);
  }
  }