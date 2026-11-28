using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  // The first nudge of the wanted spot that stands clear of
  // every standing tree by WFarClearRadius (XZ), on the ground.
  private Vector3 WFarClearSpot(float x, float z)
  {
    foreach (var n in WFarSpotNudges)
    {
      float cx = x + n.X, cz = z + n.Y;
      bool clear = true;
      foreach (var d in this._destructibles)
      {
        if (d.State == DestrState.Gone)
        {
          continue;
        }

        float dx = d.Center.X - cx, dz = d.Center.Z - cz;
        if (dx * dx + dz * dz < WFarClearRadius * WFarClearRadius) { clear = false; break; }
      }
      if (clear)
      {
        return new Vector3(cx, Main.HeightAt(cx, cz), cz);
      }
    }
    return new Vector3(x, Main.HeightAt(x, z), z);
  }

  private void SetWPhase(WeaponsPhase p)
  {
    this._wPhase = p;
    this._wPhaseT = 0;
    this._wShotsFired = 0;
    this._wCaptured = false;
    this._wDeadShotQueued = false;
    this._wDeathLogged = false;
    Dbg.Print($"WPNTEST phase={(int)p} t={this._simT:F2}");
  }

  private void WFail(string msg)
  {
    Dbg.Err($"WPNTEST FAIL: {msg}");
    this.GetTree().Quit(1);
  }

  private void WSetup(Vector3 pPos, Vector3 ePos)
  {
    this._player.Teleport(pPos, 0f);
    this._enemy.Teleport(ePos, Mathf.Pi);
    this._player.TorsoTwist = 0f;
    this._player.TorsoPitch = 0f;
    this._enemy.TorsoTwist = 0f;
    this._enemy.TorsoPitch = 0f;
    this._playerYaw = 0f;
    this._enemyYaw = Mathf.Pi;
    this._prevPlayerRoot = this._player.RootPos;
    this._playerVel = Vector3.Zero;
  }

  private void ApplyRangeFit()
  {
    this._playerSpec = RangeFixtureSpec;
    this._loadout = new LoadoutState { JumpJets = true };
    this._loadout.TryAssign(this._playerSpec, PartId.ArmL, WeaponCatalog.LargeLaser);
    this._loadout.TryAssign(this._playerSpec, PartId.ArmR, WeaponCatalog.Autocannon);
    this._loadout.TryAssign(this._playerSpec, PartId.PodL, WeaponCatalog.Lrm);
    this._loadout.TryAssign(this._playerSpec, PartId.PodR, WeaponCatalog.Lrm);
    this.ApplyLoadout();
  }

  private void UpdateWeaponsTest(float dt)
  {
    this._wPhaseT += dt;
    // Hector torso tracks the player in every phase (gunnery muzzle and
    // visuals stay honest); both walkers otherwise hold position.
    var toP = this._player.RootPos - this._enemy.RootPos;
    if (toP.LengthSquared() > 0.01f)
    {
      this._enemy.TorsoTwist = RiderWalker.WrapAngle(RiderWalker.YawOf(toP.Normalized()) - this._enemyYaw);
    }

    if (this._wPhaseT > WPhaseTimeoutSeconds) { this.WFail($"phase {(int)this._wPhase} timeout"); return; }

    if (this._wPhase == WeaponsPhase.Autocannon && this._enemyDmgEvents > 0)
    {
      this._wJoltSeen = Mathf.Max(this._wJoltSeen, this._enemy.JoltEnv);
    }

    if (this._wPhase == WeaponsPhase.Lrm && this._enemyDmgEvents > 0 && !this._wHitCaptured)
    {
      // Capture a rocket impact at burst peak (round 9: effects
      // are proven by the frame, not only by counters).
      this._wHitCaptured = true;
      this.QueueCapture(ProofDir + "wpn_rocket_hit.png", CaptureTags.WpnHit, CamMode.Chase);
    }
    switch (this._wPhase)
    {
      case WeaponsPhase.Settle: // settle at the open lane: TW (0,18) vs Hector (0,-12), 30u
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._wPhaseT > WSettleSeconds)
        {
          this.SetWPhase(WeaponsPhase.Laser);
        }

        break;

      case WeaponsPhase.Laser: // laser x3 at a stationary Hector: 3 x 12 = 36 exactly
        if (this._wShotsFired == 0 && this._wPhaseT > WFirstShotSeconds)
        {
          this.FireLaser(this.EnemyAim());
          this._wShotsFired++;
          this.QueueCapture(ProofDir + "weapons_laser.png", CaptureTags.WLaser, CamMode.WpnSide);
        }
        else if ((this._wShotsFired == 1 && this._wPhaseT > WLaserSecondShotSeconds)
            || (this._wShotsFired == 2 && this._wPhaseT > WLaserThirdShotSeconds)) { this.FireLaser(this.EnemyAim()); this._wShotsFired++; }
        else if (this._wShotsFired == 3 && this._wPhaseT > WLaserVerdictSeconds)
        {
          if (this._enemyDmgEvents != 3 || Mathf.Abs(this._enemyDmgTotal - WLaserExpectedDamage) > WTolerance)
          {
            this.WFail($"laser events={this._enemyDmgEvents} dmg={this._enemyDmgTotal:F1} (want 3 / 36)");
          }

          if (Mathf.Abs(this._hpEnemy - WLaserHpExpected) > WTolerance)
          {
            this.WFail($"laser hectorHp={this._hpEnemy:F1} (want 304)");
          }

          if (this._fxLights <= 0) { this.WFail("laser hit lit no impact light"); return; }
          Dbg.Print($"WPNTEST LASER PASS events=3 dmg=36 hectorHp={this._hpEnemy:F0} (hit reaction: impact light)");
          this._enemyDmgEvents = 0; this._enemyDmgTotal = 0f;
          this._wJoltSeen = 0f;
          this.SetWPhase(WeaponsPhase.Autocannon);
        }
        break;

      case WeaponsPhase.Autocannon: // autocannon x2: 2 x 26 = 52 exactly. ROUTING DELTA
                                    // (terrain step): on the old sine terrain the shells
                                    // dropped ~0.6u in flight and landed on the pelvis/
                                    // thigh junction, so leg_L absorbed the 52. On the
                                    // heightfield the two stand heights are near-equal,
                                    // the shells arrive higher and land mid-torso: the
                                    // pool takes the 52 (304 -> 252) and leg_L stays
                                    // untouched. Events/total are the invariant; the
                                    // routing follows the terrain, as documented before.
        if ((this._wShotsFired == 0 && this._wPhaseT > WFirstShotSeconds)
            || (this._wShotsFired == 1 && this._wPhaseT > WAcSecondShotSeconds)) { this.FireAutocannon(this.EnemyAim()); this._wShotsFired++; }
        else if (this._wShotsFired == 2 && this._wPhaseT > WAcVerdictSeconds)
        {
          if (this._enemyDmgEvents != 2 || Mathf.Abs(this._enemyDmgTotal - WAcExpectedDamage) > WTolerance)
          {
            this.WFail($"ac events={this._enemyDmgEvents} dmg={this._enemyDmgTotal:F1} (want 2 / 52)");
          }

          if (Mathf.Abs(this._hpEnemy - WAcHpExpected) > WTolerance)
          {
            this.WFail($"ac hectorHp={this._hpEnemy:F1} (want 252 pool under terrain-step routing)");
          }

          if (Mathf.Abs(this._partsEnemy.HpOf(PartId.LegL) - WAcLegHpExpected) > WTolerance)
          {
            this.WFail($"ac legL partHp={this._partsEnemy.HpOf(PartId.LegL):F1} (want 90 = untouched, shells routed to torso)");
          }

          if (this._wJoltSeen < WJoltMin) { this.WFail($"cannon hits barely rocked the Hector (jolt env peak {this._wJoltSeen:F2})"); return; }
          Dbg.Print($"WPNTEST AC PASS events=2 dmg=52 hectorHp={this._hpEnemy:F0} legL partHp={this._partsEnemy.HpOf(PartId.LegL):F0}"
            + $" (shells routed to torso; reaction: jolt {this._wJoltSeen:F2})");
          this._enemyDmgEvents = 0; this._enemyDmgTotal = 0f;
          this.SetWPhase(WeaponsPhase.Lrm);
        }
        break;

      case WeaponsPhase.Lrm: // LRM salvo: count rockets that damage the Hector (of 8)
        if (this._wShotsFired == 0 && this._wPhaseT > WFirstShotSeconds) { this.FireLrmSalvo(this.EnemyAim()); this._wShotsFired++; }
        if (!this._wCaptured && this._wPhaseT > WLrmCaptureSeconds)
        {
          this._wCaptured = true;
          this.QueueCapture(ProofDir + "weapons_rockets.png", CaptureTags.WRockets, CamMode.WpnRockets);
        }
        if (this._wPhaseT > WLrmVerdictSeconds)
        {
          if (this._enemyDmgEvents < WLrmMinDamagingRockets)
          {
            this.WFail($"lrm damaging rockets={this._enemyDmgEvents}/8 dmg={this._enemyDmgTotal:F1}");
          }

          Dbg.Print($"WPNTEST LRM PASS rocketsDamaging={this._enemyDmgEvents}/8 dmg={this._enemyDmgTotal:F1} hectorHp={this._hpEnemy:F1}");
          this._enemyDmgEvents = 0; this._enemyDmgTotal = 0f;
          this.WSetup(LrmFlatPlayerPos, LrmFlatEnemyPos);
          // The blocker on the line (owner, 2026-11-27:
          // the (22,8) building this phase was written
          // against is gone with the buildings): a big
          // tree planted 9u in front of the enemy - clear
          // of his stomp reach (radius + crown + margin
          // = 7.5u at this scale), and wide enough that
          // every converging beam meets its trunk or
          // crown before the aim point.
          this.AddTreeV(new Vector3(WBlockedTreeX, Main.HeightAt(WBlockedTreeX, WBlockedTreeZ), WBlockedTreeZ), 0, WBlockedTreeScale, 0f);
          this._wHpSnapshot = this._hpEnemy;
          this.SetWPhase(WeaponsPhase.Blocked);
        }
        break;

      case WeaponsPhase.Blocked: // laser with a tree on the line, 9u in front of the enemy: zero damage
        if (this._wShotsFired == 0 && this._wPhaseT > WBlockedShotSeconds)
        {
          this.FireLaser(this._enemy.RootPos + Vector3.Up * WBlockedAimHeight);
          this._wShotsFired++;
          this.QueueCapture(ProofDir + "weapons_blocked.png", CaptureTags.WBlocked, CamMode.WpnBlocked);
        }
        if (this._wShotsFired == 1 && this._wPhaseT > WBlockedVerdictSeconds)
        {
          if (this._enemyDmgTotal > WTolerance || Mathf.Abs(this._hpEnemy - this._wHpSnapshot) > WTolerance)
          {
            this.WFail($"blocked laser leaked dmg={this._enemyDmgTotal:F1} hp {this._wHpSnapshot:F1}->{this._hpEnemy:F1}");
          }

          Dbg.Print("WPNTEST BLOCKED PASS tree stopped the beam, hectorHp unchanged");
          // Phase 5 engages at 45u, not 30u: at 30u the shell
          // TOF (0.6s) is shorter than the strafe reversal and
          // the lead error stays inside the part-box volume
          // (the digitigrade thighs protrude ~2.7u ahead of the
          // capsule), so return fire could not miss at all. At
          // 45u the TOF (0.9s) spans a full reversal and the
          // dodge is measurable again.
          this.WSetup(new Vector3(0f, Main.HeightAt(0f, WReturnFirePlayerZ), WReturnFirePlayerZ),
            new Vector3(0f, Main.HeightAt(0f, WReturnFireEnemyZ), WReturnFireEnemyZ));
          this._playerDmgEvents = 0; this._playerDmgTotal = 0f; this._enemyShots = 0; this._wPrevShots = 0;
          this._enemyMayFire = true;
          this._wStrafeT = 0; this._wStrafeDir = 1f;
          this._wKnocked = false;
          this.SetWPhase(WeaponsPhase.ReturnFire);
        }
        break;

      case WeaponsPhase.ReturnFire: // Hector return fire vs a strafing player.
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

        break;

      case WeaponsPhase.Kill: // sustained fire -> Hector destroyed, banner, slump frame
        if (!this._enemyDead)
        {
          this.FireLaser(this.EnemyAim());
          this.FireAutocannon(this.EnemyAim());
        }
        if (!this._wCaptured && this._wPhaseT > WKillCaptureSeconds)
        {
          this._wCaptured = true;
          this.QueueCapture(ProofDir + "weapons_hud.png", CaptureTags.WHud, CamMode.WpnHud);
        }
        if (this._enemyDead && !this._wDeathLogged)
        {
          this._wDeathLogged = true;
          this._wDeathT = this._wPhaseT;
          Dbg.Print($"WPNTEST KILL hector destroyed at phaseT={this._wPhaseT:F2}");
        }
        if (this._enemyDead && this._wPhaseT > this._wDeathT + WKillVerdictDelay && !this._wDeadShotQueued)
        {
          // Death comes only from the HP pool now (owner):
          // wrecked legs limp, they never kill - so a dead
          // Hector must show hp == 0 exactly.
          if (!Mathf.IsZeroApprox(this._hpEnemy - 0f))
          { this.WFail($"dead hector hp={this._hpEnemy:F1} (want pool kill, hp 0)"); return; }
          if (!this._enemy.Halted) { this.WFail("dead hector walker not halted"); return; }
          // No centre banner for a destruction (owner,
          // round 4 - the game's current contract: the
          // wreck, the feed and the target readout
          // carry the news). The banner must stay DOWN
          // and the readout must say DESTROYED.
          if (this._banner.Visible)
          { this.WFail($"kill raised the centre banner ('{this._banner.Text}') - destructions must not"); return; }
          if (!this._lblRange.Text.Contains("DESTROYED"))
          { this.WFail($"target readout does not carry the kill: '{this._lblRange.Text}'"); return; }
          Dbg.Print($"WPNTEST KILL PASS death certified (hp={this._hpEnemy:F0}), walker halted, no banner, readout '{this._lblRange.Text}'");
          this._wDeadShotQueued = true;
          this.QueueCapture(ProofDir + "weapons_hector_dead.png", CaptureTags.WDead, CamMode.WpnDead, () => this.SetWPhase(WeaponsPhase.PlayerDeath));
        }
        if (this._wPhaseT > WKillTimeoutSeconds)
        {
          this.WFail("kill sequence timeout");
        }

        break;

      case WeaponsPhase.PlayerDeath: // player death banner + R reset restores everything
        if (this._wShotsFired == 0 && this._wPhaseT > WDeathShotSeconds)
        {
          this._wShotsFired++;
          var dummy = new HitModel.Result
          {
            Hit = true,
            Target = Roles.Player,
            Zone = HitZone.Torso,
            Point = this._player.RootPos + Vector3.Up * WDeathHitHeight
          };
          this.ApplyDamage(this._player, WDeathDamage, dummy, Roles.Enemy);
          if (!this._playerDead) { this.WFail("player death flag not set"); return; }
          // Same no-banner contract for the player's
          // own death (owner, round 4): R still resets,
          // but nothing raises the centre banner.
          if (this._banner.Visible)
          { this.WFail($"player death raised the centre banner ('{this._banner.Text}') - it must not"); return; }
          Dbg.Print("WPNTEST PLAYERDEATH PASS death certified, no banner (round-4 contract)");
        }
        if (this._wShotsFired == 1 && this._wPhaseT > WDeathResetSeconds)
        {
          this.ResetDuel();
          if (!Mathf.IsZeroApprox(this._hpPlayer - this._playerSpec.MaxHp)
              || !Mathf.IsZeroApprox(this._hpEnemy - this._enemySpec.MaxHp)
              || this._playerDead || this._enemyDead || this._banner.Visible)
          {
            this.WFail($"reset state wrong hp={this._hpPlayer}/{this._hpEnemy} dead={this._playerDead}/{this._enemyDead} banner={this._banner.Visible}");
          }

          Dbg.Print("WPNTEST RESET PASS hp pools restored, deaths and banner cleared");
          this.SetWPhase(WeaponsPhase.Environment);
        }
        break;

      case WeaponsPhase.Environment: // ENV: destructible trees (owner, 2026-11-27: the building half went with the buildings)
        if (this._wEnvStep == WeaponsEnvStep.Stage)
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
        else if (this._wEnvStep == WeaponsEnvStep.TreeHit)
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
        else if (this._wEnvStep == WeaponsEnvStep.TreeSmoke)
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
        else if (this._wEnvStep == WeaponsEnvStep.FarTargets)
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
        break;
    }
  }

  // ---------- weapons-test choreography ----------

  private enum WeaponsPhase { Settle, Laser, Autocannon, Lrm, Blocked, ReturnFire, Kill, PlayerDeath, Environment }
  private enum WeaponsEnvStep { Stage, TreeHit, TreeSmoke, FarTargets }

  // Weapons-test timers, tolerances and staging (exact values).
  private const double WPhaseTimeoutSeconds = 40;
  private const double WSettleSeconds = 1.2;
  private const double WFirstShotSeconds = 0.1;
  private const double WLaserSecondShotSeconds = 0.65;
  private const double WLaserThirdShotSeconds = 1.2;
  private const double WLaserVerdictSeconds = 1.7;
  private const double WAcSecondShotSeconds = 1.05;
  private const double WAcVerdictSeconds = 2.8;
  private const double WLrmCaptureSeconds = 0.55;
  private const double WLrmVerdictSeconds = 3.4;
  private const int WLrmMinDamagingRockets = 5;
  private const double WBlockedShotSeconds = 0.3;
  private const double WBlockedVerdictSeconds = 1.2;
  private const float WBlockedAimHeight = 6.0f;
  private const float WBlockedTreeX = 22f, WBlockedTreeZ = -7f; // the planted blocker: on the LRM-flat line (x=22), 9u in front of the enemy
  private const float WBlockedTreeScale = 2.2f; // trunk radius 1.54u, crown radius 4.4u at this scale
  private const float WTolerance = 0.01f;
  private const float WLaserExpectedDamage = 36f;
  private const float WLaserHpExpected = 304f;
  private const float WAcExpectedDamage = 52f;
  private const float WAcHpExpected = 252f;
  private const float WAcLegHpExpected = 90f;
  private const float WJoltMin = 0.3f;
  private const float WReturnFirePlayerZ = 20f;
  private const float WReturnFireEnemyZ = -25f;
  private const double WReturnFireStrafePeriod = 0.9;
  private const float WReturnFireStrafeSpeed = 4.2f;
  private const int WReturnFireShots = 6;
  private const double WReturnFireSettleSeconds = 1.4;
  private const int WReturnFireMinHits = 5;
  // the Heavy Cannon's damage (WeaponDef): Hector's waist gun since the AC/20 was deleted (2026-11-25) - the 18 this held was the AC/20's
  private const float WReturnFireDamagePerHit = 40f;
  private const double WReturnFireTimeoutSeconds = 35;
  private const double WKillCaptureSeconds = 0.9;
  private const double WKillVerdictDelay = 1.8;
  private const double WKillTimeoutSeconds = 30;
  private const double WDeathShotSeconds = 0.3;
  private const double WDeathResetSeconds = 0.9;
  private const float WDeathDamage = 9999f;
  private const float WDeathHitHeight = 8f;
  private const float WEnvShotOriginHeight = 8f;
  private const float WEnvRubbleAimHeight = 2f;
  private const float WEnvRayRange = 30f;
  private const float WEnvRubbleSlack = 2f;
  private const float WEnvTreeDistance = 12f;
  private const float WEnvCrownHeightFactor = 0.6f;
  private const float WEnvCrownPitchStart = 0.15f;
  private const float WEnvCrownPitchEnd = -0.55f;
  private const float WEnvCrownPitchStep = 0.025f;
  private const float WEnvCrownTolerance = 3.5f;
  private const double WEnvSmokeTimeoutSeconds = 40;
  private const float WFarPlayerX = 77f, WFarPlayerZ = 11f;   // the far pair stands on the SE valley lane (see the FarTargets step)
                                                              // A far-lane endpoint must stand clear of the seeded tree
                                                              // scatter by this much: a muzzle inside a canopy cylinder
                                                              // starts its cast inside the prop and the shot dies at T=0
                                                              // (measured 2026-11-27: the ArmL muzzle sat inside a crown
                                                              // 2.4u off the (77,11) root). Muzzle offset ~2.4u + the
                                                              // largest crown radius ~2.6u, rounded up.
  private const float WFarClearRadius = 5.5f;
  private const int BearingSweepSteps = 72;               // the bearing search walks the full circle, 5 degrees at a time
                                                          // One bearing-sweep step, shared by every bearing
                                                          // search in this file (owner, 2026-11-27: the same
                                                          // value with the same meaning is one constant): five
                                                          // degrees - at 15 the LRM survey's best clear cast
                                                          // fell short of the true diameter.
  private const float BearingSweepStep = Mathf.Pi / 36f;
  private const float WFarSearchBound = 100f;           // search candidates stay inside this (arena bound is 115)
  private static readonly Vector2[] WFarSpotNudges =
      { Vector2.Zero, new(5, 0), new(-5, 0), new(0, 5), new(0, -5),
          new(5, 5), new(-5, -5), new(5, -5), new(-5, 5),
          new(9, 0), new(-9, 0), new(0, 9), new(0, -9) };
  private const float WFarEnemyX = 39f, WFarEnemyZ = -65f;    // 85u from the player along the valley
  private const float WFarPitchStart = 0.30f;
  private const float WFarPitchEnd = -0.30f;
  private const float WFarPitchStep = 0.01f;
  private const float WFarHillPitchStart = 0.40f;
  private const float WFarHillPitchEnd = -0.60f;
  private const float WFarHillPitchStep = 0.02f;
  private const float WFarHillMinDistance = 60f;
  private const float WFarMinDamage = 11.9f;
  // FAR HILL staging: the enemy parks at (60, 60) while the
  // player tries the candidate pads around the origin and
  // a 16-step ring around each, looking for a firing spot.
  private const float WFarHillParkX = 60f;
  private const float WFarHillParkZ = 60f;
  private const int WFarHillRingSteps = 16;
  private static readonly Vector2[] WFarHillPads =
      { new(0f, 0f), new(30f, 30f), new(-30f, 30f), new(30f, -30f), new(-30f, -30f) };



  private Vector3 EnemyAim() => this._enemy.RootPos + Vector3.Up * EnemyAimHeight;


}