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
    if (this.WEnvStep == WeaponsEnvStep.Stage)
    {
      this.WpnEnvStage();
    }
    else if (this.WEnvStep == WeaponsEnvStep.TreeHit)
    {
      this.WpnEnvTreeHit();
    }
    else if (this.WEnvStep == WeaponsEnvStep.TreeSmoke)
    {
      this.WpnEnvTreeSmoke();
    }
    else if (this.WEnvStep == WeaponsEnvStep.FarTargets)
    {
      this.WpnEnvFarTargets();
    }
  }

  private void WpnEnvStage()
  {
    this.ResetDuel();
    this.WEnvT = null;
    foreach (var d in this.Destructibles)
    {
      if (d.Kind == DestrKind.Tree && d.State == DestrState.Intact && this.WEnvT == null)
      {
        this.WEnvT = d;
      }
    }

    if (this.WEnvT == null) { this.WFail("no intact tree for the env phase"); return; }
    this.WEnvFx0 = this.EnvFxEvents; this.WEnvChunks0 = this.EnvChunks.Count; this.WEnvParticles0 = this.FxParticles;
    // Firing position: toward the arena center from the tree.
    var tc0 = this.WEnvT.Center;
    var toC0 = (Vector3.Zero - tc0); toC0.Y = 0f;
    var fp0 = tc0 + toC0.Normalized() * WEnvTreeDistance;
    fp0.Y = Main.HeightAt(fp0.X, fp0.Z);
    this.Player.Teleport(fp0, RiderWalker.YawOf((tc0 - fp0).Normalized()));
    this.PlayerYaw = this.Player.LegsYaw;
    this.WEnvStep = WeaponsEnvStep.TreeHit;
  }

  private void WpnEnvTreeHit()
  {
    // ONE hit of any kind destroys the tree, and its
    // shot-blocking cylinder is gone from that same
    // frame (owner's rule).
    var tc = this.WEnvT.Center;
    // The owner's live scenario, scripted - twice
    // over. He aims at the tree's VISIBLE center: the
    // crown, ~1.5u off the trunk axis at 0.75 height.
    // Round 11 converged on the trunk but the crown
    // had no collider at all, so the shot still went
    // through the leaves. Now the canopy collides:
    // the chest ray must catch it, convergence must
    // land on it, and one hit must drop the tree.
    this.Player.TorsoTwist = 0f;
    // Aim the way the player does: hunt the pitch
    // until the RETICLE sits on the crown - the
    // camera-ray convergence reports the prop. With
    // the high camera that pitch is steeper than the
    // torso-to-crown line (the round-12 offset the
    // owner reported: cursor on target, hits low).
    this.CdLaser = 0f;
    Vector3 conv = Vector3.Zero; bool onCrown = false;
    var crownCtr = new Vector3(tc.X, tc.Y + this.WEnvT.Height * WEnvCrownHeightFactor, tc.Z);
    for (float pp = WEnvCrownPitchStart; pp >= WEnvCrownPitchEnd; pp -= WEnvCrownPitchStep)
    {
      this.Player.TorsoPitch = pp;
      conv = this.TorsoAimPoint();
      // Any PROP along the view line is not enough -
      // the convergence must be ON this tree's crown.
      if (this.AimTarget == Roles.Prop && conv.DistanceTo(crownCtr) < WEnvCrownTolerance) { onCrown = true; break; }
    }
    if (!onCrown) { this.WFail("no pitch puts the cursor on the crown"); return; }
    this.WEnvChunks0 = this.EnvChunks.Count; // re-baseline at the shot so the splinter delta is the tree's alone
    this.FireLaser(conv);
    if (this.WEnvT.State != DestrState.SmokingOut) { this.WFail($"one hit did not destroy the tree (state={this.WEnvT.State})"); return; }
    var fromT = this.Player.RootPos + Vector3.Up * WEnvShotOriginHeight;
    var aimT = new Vector3(tc.X, tc.Y + WEnvRubbleAimHeight, tc.Z);
    var rayT = this.Hit.Ray(fromT, (aimT - fromT).Normalized(), WEnvRayRange, Roles.Player);
    if (rayT.Target == Roles.Prop && rayT.T < fromT.DistanceTo(aimT) + WEnvRubbleSlack) { this.WFail("destroyed tree still blocks shots"); return; }
    if (this.EnvFxEvents <= this.WEnvFx0) { this.WFail("tree died with NO destruction FX"); return; }
    int splinters = this.EnvChunks.Count - this.WEnvChunks0;
    if (splinters < 5) { this.WFail($"tree threw only {splinters} splinters (want 5)"); return; }
    int tp = this.FxParticles - this.WEnvParticles0;
    if (tp < 3) { this.WFail($"tree death spawned only {tp} particle systems (want fire burst + burning wreck)"); return; }
    Dbg.Print($"ENVTEST TREE-HIT PASS laser aimed at the visible crown (1.5u off-axis) converged on it and destroyed the tree in one hit, "
      + $"colliders removed at once, FX fired (+{splinters} splinters, {tp} particle systems)");
    this.WEnvStep = WeaponsEnvStep.TreeSmoke;
  }

  private void WpnEnvTreeSmoke()
  {
    if (!this.WCaptured) { this.WCaptured = true; this.QueueCapture(ProofDir + "env_tree_destroyed.png", CaptureTags.EnvTreeDown, CamMode.Chase); }
    if (this.WPhaseT > WEnvSmokeTimeoutSeconds) { this.WFail("destroyed tree never finished smoking out"); return; }
    if (this.WEnvT.State == DestrState.Gone)
    {
      if (GodotObject.IsInstanceValid(this.WEnvT.Node)) { this.WFail("destroyed tree node still alive"); return; }
      Dbg.Print("ENVTEST TREE PASS destroyed on one hit, smoked out in ~1s, node freed");
      Dbg.Print($"WPNTEST FX sparks={this.FxSparkBursts} booms={this.FxBooms}");
      if (this.FxSparkBursts <= 0)
      {
        this.WFail("no laser spark bursts spawned");
      }

      if (this.FxBooms <= 0)
      {
        this.WFail("no rocket explosions spawned");
      }

      if (this.FxParticles <= 0)
      {
        this.WFail("no particle systems spawned");
      }

      Dbg.Print("WPNTEST FX PASS laser sparks and rocket explosions fired");
      this.WEnvStep = WeaponsEnvStep.FarTargets; this.WPhaseT = 0f;
    }
  }

  private void WpnEnvFarTargets()
  {
    // The weapons suite's captures leave CamMode on
    // a proof pose, which disables TorsoAimPoint's
    // camera-ray branch - every ENV hunt before this
    // line silently ran on the chest fallback (the
    // far Hector passed through it, masking the fact).
    // Live play is always chase; restore it here.
    this.CamMode = CamMode.Chase;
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
    this.HpEnemy = this.EnemySpec.MaxHp;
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
      this.Player.Teleport(farP, farYawP);
      this.Enemy.Teleport(farE, farYawE);
      this.PlayerYaw = farYawP; this.EnemyYaw = farYawE;
      this.Player.SetDrive(farYawP, 0f); this.Enemy.SetDrive(farYawE, 0f);
      this.Player.TorsoTwist = 0f;
      this.PlayerVel = Vector3.Zero; this.PrevPlayerRoot = this.Player.RootPos;
      this.UpdateCamera(0f);
      for (float pp = WFarPitchStart; pp >= WFarPitchEnd && !onFar; pp -= WFarPitchStep)
      {
        this.Player.TorsoPitch = pp;
        var conv = this.TorsoAimPoint();
        if (this.AimTarget != Roles.Enemy)
        {
          continue;
        }

        foreach (var g in this.GunsEnergy)
        {
          if (!this.PartsPlayer.Alive(g.Slot))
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
    this.CdLaser = 0f;
    this.FireLaser(convF);
    float farDmg = (this.EnemySpec.MaxHp - this.HpEnemy) + (this.EnemySpec.ShieldCapacity - this.ShieldEnemy);
    // The threshold is one beam's share of the group
    // budget on the fitted-class formula, scaled by the
    // matrix: a single beam landing exactly as ruled
    // must pass (more beams only add).
    float wantFarDmg = CombatMath.ShotDamage(
        WeaponCatalog.LargeLaser.VolleyFamily, this.PlayerSpec.Class, WeaponCatalog.LargeLaser.Cooldown, this.GunsEnergy.Count)
      * CombatMath.Multiplier(WeaponSlotType.Energy, this.EnemySpec.House);
    if (farDmg < wantFarDmg - WTolerance)
    { this.WFail($"far cursor shot did not damage the Hector (hp={this.HpEnemy:F0})"); return; }
    Dbg.Print($"ENVTEST FAR-TARGET PASS cursor convergence at 85u: laser hit the enemy for {farDmg:F0}");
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
    this.WStrafeT += dt;
    if (this.Player.IsKnockedDown)
    {
      this.WKnocked = true;
    }

    if (this.WStrafeT > WReturnFireStrafePeriod) { this.WStrafeT = 0; this.WStrafeDir = -this.WStrafeDir; }
    float strafeYaw = this.WStrafeDir > 0 ? -Mathf.Pi / 2f : Mathf.Pi / 2f;
    this.Player.SetDrive(strafeYaw, WReturnFireStrafeSpeed);
    this.Player.TorsoTwist = -strafeYaw;
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.EnemyShots != this.WPrevShots) { this.WPrevShots = this.EnemyShots; this.WLastShotT = this.WPhaseT; }
    if (this.EnemyShots >= WReturnFireShots && this.WPhaseT > this.WLastShotT + WReturnFireSettleSeconds)
    {
      int hits = this.PlayerDmgEvents;
      int misses = this.EnemyShots - hits;
      if (hits < 1)
      {
        this.WFail($"hector return fire: 0 hits in {this.EnemyShots} shots");
      }
      // Pass band at 150 u/s: 5..6 hits. The one
      // allowed miss is the seeded ±1.2° cone at long
      // range plus pacing luck in the reversal cycle;
      // anything less means return fire broke. The old
      // 2..5 dodge band (measured at 50 u/s, verify21..26)
      // died with the dodge window itself. The sharp
      // assertion stays the exact damage total below
      // (hits x the class-formula per-hit damage, no
      // tolerance games there).
      if (hits < WReturnFireMinHits)
      {
        this.WFail($"hector return fire unreliable at matched speed: {hits} hits in {this.EnemyShots} shots");
      }

      float perHit = CombatMath.ShotDamage(
        this.DefEnemyBallistic.VolleyFamily, this.EnemyWeapon?.Class ?? this.EnemySpec.Class, this.DefEnemyBallistic.Cooldown, 1);
      if (Mathf.Abs(this.PlayerDmgTotal - hits * perHit) > WTolerance)
      {
        this.WFail($"hector dmg total={this.PlayerDmgTotal:F1} != hits*{perHit:F1} ({hits * perHit:F1})");
      }

      Dbg.Print($"WPNTEST HECTORFIRE PASS shots={this.EnemyShots} hits={hits} misses={misses} playerHp={this.HpPlayer:F0}");
      this.EnemyMayFire = false;
      this.Player.TorsoTwist = 0f;
      this.ResetDuel();
      this.WSetup(TestMarkPlayer, TestMarkEnemy);
      this.SetWPhase(WeaponsPhase.Kill);
    }
    if (this.WPhaseT > WReturnFireTimeoutSeconds)
    {
      this.WFail($"hector return fire timeout shots={this.EnemyShots}");
    }
  }


  private void WpnFarHillHunt()
  {
    // the hunt band extends to -0.60 - the old
    // free-reticle ray descended by parallax inside
    // the old band, while the center axis is level
    // at pitch 0, so far slopes are met lower.
    this.Enemy.Teleport(new Vector3(WFarHillParkX, Main.HeightAt(WFarHillParkX, WFarHillParkZ), WFarHillParkZ), Mathf.Pi);
    Vector3 convH = Vector3.Zero; bool onHill = false;
    var hillPads = WFarHillPads;
    foreach (var pad in hillPads)
    {
      if (onHill)
      {
        break;
      }

      this.Player.Teleport(new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y), 0f);
      this.PlayerVel = Vector3.Zero; this.PrevPlayerRoot = this.Player.RootPos;
      for (int k = 0; k < 16 && !onHill; k++)
      {
        float a = k * Mathf.Tau / WFarHillRingSteps;
        // Teleport applies the yaw NOW; SetDrive
        // would only take effect on the next
        // walker step - the first search swept one
        // lane sixteen times (measured: no far
        // convergence anywhere, because every
        // 'facing' was still yaw 0).
        this.Player.Teleport(new Vector3(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y), a);
        this.PlayerYaw = a;
        this.Player.TorsoTwist = 0f;
        this.UpdateCamera(0f);
        for (float pp = WFarHillPitchStart; pp >= WFarHillPitchEnd; pp -= WFarHillPitchStep)
        {
          this.Player.TorsoPitch = pp;
          convH = this.TorsoAimPoint();
          if (this.AimTarget == Roles.Terrain && convH.DistanceTo(this.Player.RootPos) > WFarHillMinDistance) { onHill = true; break; }
        }
      }
    }
    if (!onHill) { this.WFail("no pad/facing puts the cursor on a far hillside"); return; }
    Dbg.Print($"ENVTEST FAR-HILL PASS cursor converges on the hillside at {convH.DistanceTo(this.Player.RootPos):F0}u with a clear line");
    Dbg.Print("WPNTEST DONE");
    this.GetTree().Quit(0);
  }
}
