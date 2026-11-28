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
        this.WpnSettle();
        break;
      case WeaponsPhase.Laser: // laser x3 at a stationary Hector: 3 x 12 = 36 exactly
        this.WpnLaser();
        break;
      case WeaponsPhase.Autocannon: // autocannon x2: 2 x 26 = 52 exactly. ROUTING DELTA
        this.WpnAutocannon();
        break;
      case WeaponsPhase.Lrm: // LRM salvo: count rockets that damage the Hector (of 8)
        this.WpnLrm();
        break;
      case WeaponsPhase.Blocked: // laser with a tree on the line, 9u in front of the enemy: zero damage
        this.WpnBlocked();
        break;
      case WeaponsPhase.ReturnFire: // Hector return fire vs a strafing player.
        this.WpnReturnFire(dt);
        break;
      case WeaponsPhase.Kill: // sustained fire -> Hector destroyed, banner, slump frame
        this.WpnKill();
        break;
      case WeaponsPhase.PlayerDeath: // player death banner + R reset restores everything
        this.WpnPlayerDeath();
        break;
      case WeaponsPhase.Environment: // ENV: destructible trees (owner, 2026-11-27: the building half went with the buildings)
        this.WpnEnvironment();
        break;
    }
  }

  private void WpnSettle()
  {
    this._player.SetDrive(0f, 0f);
    this._enemy.SetDrive(Mathf.Pi, 0f);
    if (this._wPhaseT > WSettleSeconds)
    {
      this.SetWPhase(WeaponsPhase.Laser);
    }
  }

  private void WpnLaser()
  {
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
  }

  private void WpnAutocannon()
  {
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
  }

  private void WpnLrm()
  {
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
  }

  private void WpnBlocked()
  {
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
  }


  private void WpnKill()
  {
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
  }

  private void WpnPlayerDeath()
  {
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