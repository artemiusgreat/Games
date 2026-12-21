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
      foreach (var d in this.Destructibles)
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
    this.WPhase = p;
    this.WPhaseT = 0;
    this.WShotsFired = 0;
    this.WCaptured = false;
    this.WDeadShotQueued = false;
    this.WDeathLogged = false;
    Dbg.Print($"WPNTEST phase={(int)p} t={this.SimT:F2}");
  }

  private void WFail(string msg)
  {
    Dbg.Err($"WPNTEST FAIL: {msg}");
    this.GetTree().Quit(1);
  }

  private void WSetup(Vector3 pPos, Vector3 ePos)
  {
    this.Player.Teleport(pPos, 0f);
    this.Enemy.Teleport(ePos, Mathf.Pi);
    this.Player.TorsoTwist = 0f;
    this.Player.TorsoPitch = 0f;
    this.Enemy.TorsoTwist = 0f;
    this.Enemy.TorsoPitch = 0f;
    this.PlayerYaw = 0f;
    this.EnemyYaw = Mathf.Pi;
    this.PrevPlayerRoot = this.Player.RootPos;
    this.PlayerVel = Vector3.Zero;
  }

  private void ApplyRangeFit()
  {
    this.PlayerSpec = RangeFixtureSpec;
    this.Loadout = new LoadoutState { JumpJets = true };
    this.Loadout.TryAssign(this.PlayerSpec, PartId.ArmL, WeaponCatalog.LargeLaser);
    this.Loadout.TryAssign(this.PlayerSpec, PartId.ArmR, WeaponCatalog.Autocannon);
    this.Loadout.TryAssign(this.PlayerSpec, PartId.PodL, WeaponCatalog.Lrm);
    this.Loadout.TryAssign(this.PlayerSpec, PartId.PodR, WeaponCatalog.Lrm);
    this.ApplyLoadout();
  }

  private void UpdateWeaponsTest(float dt)
  {
    this.WPhaseT += dt;
    // Demeter torso tracks the player in every phase (gunnery muzzle and
    // visuals stay honest); both walkers otherwise hold position.
    var toP = this.Player.RootPos - this.Enemy.RootPos;
    if (toP.LengthSquared() > 0.01f)
    {
      this.Enemy.TorsoTwist = RiderWalker.WrapAngle(RiderWalker.YawOf(toP.Normalized()) - this.EnemyYaw);
    }

    if (this.WPhaseT > WPhaseTimeoutSeconds) { this.WFail($"phase {(int)this.WPhase} timeout"); return; }

    if (this.WPhase == WeaponsPhase.Autocannon && this.EnemyDmgEvents > 0)
    {
      this.WJoltSeen = Mathf.Max(this.WJoltSeen, this.Enemy.JoltEnv);
    }

    if (this.WPhase == WeaponsPhase.Lrm && this.EnemyDmgEvents > 0 && !this.WHitCaptured)
    {
      // Capture a rocket impact at burst peak (round 9: effects
      // are proven by the frame, not only by counters).
      this.WHitCaptured = true;
      this.QueueCapture(ProofDir + "wpn_rocket_hit.png", CaptureTags.WpnHit, CamMode.Chase);
    }
    switch (this.WPhase)
    {
      case WeaponsPhase.Settle: // settle at the open lane: TW (0,18) vs Demeter (0,-12), 30u
        this.WpnSettle();
        break;
      case WeaponsPhase.Laser: // one laser volley at a stationary Demeter: 3 beams land, each its budget share
        this.WpnLaser();
        break;
      case WeaponsPhase.Autocannon: // autocannon x2 volleys: 2 shells, each its budget share. ROUTING DELTA
        this.WpnAutocannon();
        break;
      case WeaponsPhase.Lrm: // LRM salvo: count rockets that damage the Demeter (of 8)
        this.WpnLrm();
        break;
      case WeaponsPhase.Blocked: // laser with a tree on the line, 9u in front of the enemy: zero damage
        this.WpnBlocked();
        break;
      case WeaponsPhase.ReturnFire: // Demeter return fire vs a strafing player.
        this.WpnReturnFire(dt);
        break;
      case WeaponsPhase.Kill: // sustained fire -> Demeter destroyed, banner, slump frame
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
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.WPhaseT > WSettleSeconds)
    {
      this.SetWPhase(WeaponsPhase.Laser);
    }
  }

  private void WpnLaser()
  {
    if (this.WShotsFired == 0 && this.WPhaseT > WFirstShotSeconds)
    {
      this.WLaserPool0 = this.EnemyPoolNow;
      this.FireLaser(this.EnemyAim());
      this.WShotsFired++;
      this.QueueCapture(ProofDir + "weapons_laser.png", CaptureTags.WLaser, CamMode.WpnSide);
    }
    else if ((this.WShotsFired == 1 && this.WPhaseT > WLaserSecondShotSeconds)
        || (this.WShotsFired == 2 && this.WPhaseT > WLaserThirdShotSeconds)) { this.FireLaser(this.EnemyAim()); this.WShotsFired++; }
    else if (this.WShotsFired == 3 && this.WPhaseT > WLaserVerdictSeconds)
    {
      if (this.EnemyDmgEvents != 3 || Mathf.Abs(this.EnemyDmgTotal - this.WLaserExpectedDamage) > WTolerance)
      {
        this.WFail($"laser events={this.EnemyDmgEvents} dmg={this.EnemyDmgTotal:F1} (want 3 / {this.WLaserExpectedDamage:F2})");
      }

      // The hull alone no longer moves: the nominal
      // lands on the shield, halved by the Hounds laser
      // resistance, so the COMBINED pool drops by half.
      float wantLaserPool = this.WLaserPool0 - this.WLaserExpectedDamage * CombatMath.Multiplier(WeaponSlotType.Energy, this.EnemySpec.House);
      if (Mathf.Abs(this.EnemyPoolNow - wantLaserPool) > WTolerance)
      {
        this.WFail($"laser pool={this.EnemyPoolNow:F1} (want {wantLaserPool:F1})");
      }

      if (this.FxLights <= 0) { this.WFail("laser hit lit no impact light"); return; }
      Dbg.Print($"WPNTEST LASER PASS events=3 dmg={this.WLaserExpectedDamage:F2} pool={this.EnemyPoolNow:F0} (hit reaction: impact light)");
      this.EnemyDmgEvents = 0; this.EnemyDmgTotal = 0f;
      this.WJoltSeen = 0f;
      this.SetWPhase(WeaponsPhase.Autocannon);
    }
  }

  private void WpnAutocannon()
  {
    // (terrain step): on the old sine terrain the shells
    // dropped ~0.6u in flight and landed on the pelvis/
    // thigh junction, so leg_L absorbed the volley. On the
    // heightfield the two stand heights are near-equal,
    // the shells arrive higher and land mid-torso: the
    // pool takes the volley and leg_L stays untouched.
    // Events/total are the invariant; the routing follows
    // the terrain, as documented before.
    if ((this.WShotsFired == 0 && this.WPhaseT > WFirstShotSeconds)
        || (this.WShotsFired == 1 && this.WPhaseT > WAcSecondShotSeconds))
    {
      if (this.WShotsFired == 0) { this.WAcPool0 = this.EnemyPoolNow; }
      this.FireAutocannon(this.EnemyAim()); this.WShotsFired++;
    }
    else if (this.WShotsFired == 2 && this.WPhaseT > WAcVerdictSeconds)
    {
      if (this.EnemyDmgEvents != 2 || Mathf.Abs(this.EnemyDmgTotal - this.WAcExpectedDamage) > WTolerance)
      {
        this.WFail($"ac events={this.EnemyDmgEvents} dmg={this.EnemyDmgTotal:F1} (want 2 / {this.WAcExpectedDamage:F2})");
      }

      float wantAcPool = this.WAcPool0 - this.WAcExpectedDamage * CombatMath.Multiplier(WeaponSlotType.Ballistic, this.EnemySpec.House);
      if (Mathf.Abs(this.EnemyPoolNow - wantAcPool) > WTolerance)
      {
        this.WFail($"ac pool={this.EnemyPoolNow:F1} (want {wantAcPool:F1} pool under terrain-step routing)");
      }

      if (Mathf.Abs(this.PartsEnemy.HpOf(PartId.LegL) - WAcLegHpExpected) > WTolerance)
      {
        this.WFail($"ac legL partHp={this.PartsEnemy.HpOf(PartId.LegL):F1} (want 90 = untouched, shells routed to torso)");
      }

      if (this.WJoltSeen < WJoltMin) { this.WFail($"cannon hits barely rocked the Demeter (jolt env peak {this.WJoltSeen:F2})"); return; }
      Dbg.Print($"WPNTEST AC PASS events=2 dmg={this.WAcExpectedDamage:F2} pool={this.EnemyPoolNow:F0} legL partHp={this.PartsEnemy.HpOf(PartId.LegL):F0}"
        + $" (shells routed to torso; reaction: jolt {this.WJoltSeen:F2})");
      this.EnemyDmgEvents = 0; this.EnemyDmgTotal = 0f;
      this.SetWPhase(WeaponsPhase.Lrm);
    }
  }

  private void WpnLrm()
  {
    if (this.WShotsFired == 0 && this.WPhaseT > WFirstShotSeconds) { this.FireLrmSalvo(this.EnemyAim()); this.WShotsFired++; }
    if (!this.WCaptured && this.WPhaseT > WLrmCaptureSeconds)
    {
      this.WCaptured = true;
      this.QueueCapture(ProofDir + "weapons_rockets.png", CaptureTags.WRockets, CamMode.WpnRockets);
    }
    if (this.WPhaseT > WLrmVerdictSeconds)
    {
      if (this.EnemyDmgEvents < WLrmMinDamagingRockets)
      {
        this.WFail($"lrm damaging rockets={this.EnemyDmgEvents}/8 dmg={this.EnemyDmgTotal:F1}");
      }

      Dbg.Print($"WPNTEST LRM PASS rocketsDamaging={this.EnemyDmgEvents}/8 dmg={this.EnemyDmgTotal:F1} enemyHp={this.HpEnemy:F1}");
      this.EnemyDmgEvents = 0; this.EnemyDmgTotal = 0f;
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
      this.WHpSnapshot = this.HpEnemy;
      this.SetWPhase(WeaponsPhase.Blocked);
    }
  }

  private void WpnBlocked()
  {
    if (this.WShotsFired == 0 && this.WPhaseT > WBlockedShotSeconds)
    {
      this.FireLaser(this.Enemy.RootPos + Vector3.Up * WBlockedAimHeight);
      this.WShotsFired++;
      this.QueueCapture(ProofDir + "weapons_blocked.png", CaptureTags.WBlocked, CamMode.WpnBlocked);
    }
    if (this.WShotsFired == 1 && this.WPhaseT > WBlockedVerdictSeconds)
    {
      if (this.EnemyDmgTotal > WTolerance || Mathf.Abs(this.HpEnemy - this.WHpSnapshot) > WTolerance)
      {
        this.WFail($"blocked laser leaked dmg={this.EnemyDmgTotal:F1} hp {this.WHpSnapshot:F1}->{this.HpEnemy:F1}");
      }

      Dbg.Print("WPNTEST BLOCKED PASS tree stopped the beam, enemyHp unchanged");
      // Phase 5 engages at 45u, not 30u: at 30u the shell
      // TOF (0.6s) is shorter than the strafe reversal and
      // the lead error stays inside the part-box volume
      // (the digitigrade thighs protrude ~2.7u ahead of the
      // capsule), so return fire could not miss at all. At
      // 45u the TOF (0.9s) spans a full reversal and the
      // dodge is measurable again.
      this.WSetup(new Vector3(0f, Main.HeightAt(0f, WReturnFirePlayerZ), WReturnFirePlayerZ),
        new Vector3(0f, Main.HeightAt(0f, WReturnFireEnemyZ), WReturnFireEnemyZ));
      this.PlayerDmgEvents = 0; this.PlayerDmgTotal = 0f; this.EnemyShots = 0; this.WPrevShots = 0;
      this.EnemyMayFire = true;
      this.WStrafeT = 0; this.WStrafeDir = 1f;
      this.WKnocked = false;
      this.SetWPhase(WeaponsPhase.ReturnFire);
    }
  }


  private void WpnKill()
  {
    if (!this.EnemyDead)
    {
      this.FireLaser(this.EnemyAim());
      this.FireAutocannon(this.EnemyAim());
    }
    if (!this.WCaptured && this.WPhaseT > WKillCaptureSeconds)
    {
      this.WCaptured = true;
      this.QueueCapture(ProofDir + "weapons_hud.png", CaptureTags.WHud, CamMode.WpnHud);
    }
    if (this.EnemyDead && !this.WDeathLogged)
    {
      this.WDeathLogged = true;
      this.WDeathT = this.WPhaseT;
      Dbg.Print($"WPNTEST KILL demeter destroyed at phaseT={this.WPhaseT:F2}");
    }
    if (this.EnemyDead && this.WPhaseT > this.WDeathT + WKillVerdictDelay && !this.WDeadShotQueued)
    {
      // Death comes only from the HP pool now (owner):
      // wrecked legs limp, they never kill - so a dead
      // Demeter must show hp == 0 exactly.
      if (!Mathf.IsZeroApprox(this.HpEnemy - 0f))
      { this.WFail($"dead demeter hp={this.HpEnemy:F1} (want pool kill, hp 0)"); return; }
      if (!this.Enemy.Halted) { this.WFail("dead demeter walker not halted"); return; }
      // No centre banner for a destruction (owner,
      // round 4 - the game's current contract: the
      // wreck, the feed and the target readout
      // carry the news). The banner must stay DOWN
      // and the readout must say DESTROYED.
      if (this.Banner.Visible)
      { this.WFail($"kill raised the centre banner ('{this.Banner.Text}') - destructions must not"); return; }
      if (!this.LblRange.Text.Contains("DESTROYED"))
      { this.WFail($"target readout does not carry the kill: '{this.LblRange.Text}'"); return; }
      Dbg.Print($"WPNTEST KILL PASS death certified (hp={this.HpEnemy:F0}), walker halted, no banner, readout '{this.LblRange.Text}'");
      this.WDeadShotQueued = true;
      this.QueueCapture(ProofDir + "weapons_demeter_dead.png", CaptureTags.WDead, CamMode.WpnDead, () => this.SetWPhase(WeaponsPhase.PlayerDeath));
    }
    if (this.WPhaseT > WKillTimeoutSeconds)
    {
      this.WFail("kill sequence timeout");
    }
  }

  private void WpnPlayerDeath()
  {
    if (this.WShotsFired == 0 && this.WPhaseT > WDeathShotSeconds)
    {
      this.WShotsFired++;
      var dummy = new HitModel.Result
      {
        Hit = true,
        Target = Roles.Player,
        Zone = HitZone.Torso,
        Point = this.Player.RootPos + Vector3.Up * WDeathHitHeight
      };
      this.ApplyDamage(this.Player, WDeathDamage, dummy, Roles.Enemy);
      if (!this.PlayerDead) { this.WFail("player death flag not set"); return; }
      // Same no-banner contract for the player's
      // own death (owner, round 4): R still resets,
      // but nothing raises the centre banner.
      if (this.Banner.Visible)
      { this.WFail($"player death raised the centre banner ('{this.Banner.Text}') - it must not"); return; }
      Dbg.Print("WPNTEST PLAYERDEATH PASS death certified, no banner (round-4 contract)");
    }
    if (this.WShotsFired == 1 && this.WPhaseT > WDeathResetSeconds)
    {
      this.ResetDuel();
      if (!Mathf.IsZeroApprox(this.HpPlayer - this.PlayerSpec.MaxHp)
          || !Mathf.IsZeroApprox(this.HpEnemy - this.EnemySpec.MaxHp)
          || this.PlayerDead || this.EnemyDead || this.Banner.Visible)
      {
        this.WFail($"reset state wrong hp={this.HpPlayer}/{this.HpEnemy} dead={this.PlayerDead}/{this.EnemyDead} banner={this.Banner.Visible}");
      }

      Dbg.Print("WPNTEST RESET PASS hp pools restored, deaths and banner cleared");
      this.SetWPhase(WeaponsPhase.Environment);
    }
  }



  // ---------- weapons-test choreography ----------

  private enum WeaponsPhase { Settle, Laser, Autocannon, Lrm, Blocked, ReturnFire, Kill, PlayerDeath, Environment }
  private enum WeaponsEnvStep { Stage, TreeHit, TreeSmoke, FarTargets }

  // Weapons-test timers, tolerances and staging (exact values).
  private const double WPhaseTimeoutSeconds = 75; // above the longest legitimate phase: the class-10 kill (~46 s of fire + settle/arming) on the ladder pools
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
  // Expected volley damage on the fitted-class formula
  // (spec section 1): the laser phase lands 3 beams of the
  // staged energy family, the AC phase 2 shells of the
  // staged ballistic family - each shot carries its share
  // of the group budget (CombatMath.ShotDamage).
  private float WLaserExpectedDamage => 3f * CombatMath.ShotDamage(
    this.GunsEnergy[0].Def.VolleyFamily, this.GunsEnergy[0].Class, this.GunsEnergy[0].Def.Cooldown, this.GunsEnergy.Count);
  private float WAcExpectedDamage => 2f * CombatMath.ShotDamage(
    this.GunsBallistic[0].Def.VolleyFamily, this.GunsBallistic[0].Class, this.GunsBallistic[0].Def.Cooldown, this.GunsBallistic.Count);
  private const float WAcLegHpExpected = 90f;
  private const float WJoltMin = 0.3f;
  private const float WReturnFirePlayerZ = 20f;
  private const float WReturnFireEnemyZ = -25f;
  private const double WReturnFireStrafePeriod = 0.9;
  private const float WReturnFireStrafeSpeed = 4.2f;
  private const int WReturnFireShots = 6;
  private const double WReturnFireSettleSeconds = 1.4;
  private const int WReturnFireMinHits = 5;
  // the Heavy Cannon's damage (WeaponDef): Demeter's waist gun since the AC/20 was deleted (2026-11-25) - the 18 this held was the AC/20's
  private const double WReturnFireTimeoutSeconds = 35;
  private const double WKillCaptureSeconds = 0.9;
  private const double WKillVerdictDelay = 1.8;
  // Sized for Demeter's class-10 pool (1800 shield+hull on the
  // ladder); the old 30 s was sized for the pre-ladder 940.
  private const double WKillTimeoutSeconds = 60;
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
  // FAR HILL staging: the enemy parks at (60, 60) while the
  // player tries the candidate pads around the origin and
  // a 16-step ring around each, looking for a firing spot.
  private const float WFarHillParkX = 60f;
  private const float WFarHillParkZ = 60f;
  private const int WFarHillRingSteps = 16;
  private static readonly Vector2[] WFarHillPads =
      { new(0f, 0f), new(30f, 30f), new(-30f, 30f), new(30f, -30f), new(-30f, -30f) };



  private Vector3 EnemyAim() => this.Enemy.RootPos + Vector3.Up * EnemyAimHeight;


}
