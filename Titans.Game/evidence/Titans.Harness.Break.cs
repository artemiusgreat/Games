using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void SetBStep(BreakStep s)
  {
    this.CurrentBStep = s;
    this.BT0 = this.BPhaseT;
    this.BFlag1 = false;
    this.BCount1 = 0;
  }

  private void BFail(string msg)
  {
    Dbg.Err($"BRKTEST FAIL: {msg}");
    this.GetTree().Quit(1);
  }

  private void BSetup(Vector3 pPos, Vector3 ePos)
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
    this.EnemyMayFire = false;
  }

  // Harness damage through the real ApplyDamage path (attribution runs
  // on the part's own largest-volume center - a point guaranteed to
  // sit inside the part). Same precedent as the weapons test's crafted
  // player-death hit.
  private void CraftHit(RiderWalker target, PartId partId, float dmg)
  {
    // Crafted hits judge PARTS, not shields (2026-12-07): the
    // target's shield starts dead - and a dead shield never
    // regenerates, so it stays out of the whole break test.
    if (target == this.Player) { this.ShieldPlayer = 0f; } else { this.ShieldEnemy = 0f; }
    var parts = target == this.Player ? this.PartsPlayer : this.PartsEnemy;
    var hit = new HitModel.Result
    {
      Hit = true,
      Target = target == this.Player ? Roles.Player : Roles.Enemy,
      Zone = HitZone.Torso,
      Point = parts.PartAimPoint(partId)
    };
    this.ApplyDamage(target, dmg, hit, target == this.Player ? Roles.Enemy : Roles.Player);
  }

  // Craft via a real HitModel ray: needed for the TW head, whose
  // volume interior is shadowed by the torso core's AABB (an interior
  // point attributes torso; a surface hit attributes head, exactly as
  // real aimed fire does). The head ray comes in angled onto the
  // canopy face: a purely vertical drop races the capsule's flat top
  // disc in the same column (sub-decimeter, decided by the root tilt
  // the terrain happens to give), while the angled ray meets the
  // head box where it protrudes past the capsule, like a real shot.
  private void CraftRayHit(RiderWalker target, PartId partId, float dmg)
  {
    var parts = target == this.Player ? this.PartsPlayer : this.PartsEnemy;
    var aim = parts.PartAimPoint(partId);
    Vector3 from;
    if (partId == PartId.Head)
    {
      var fwd = RiderWalker.HeadingVec(target.TorsoYawWorld);
      from = aim + Vector3.Up * CraftRayHeadUp + fwd * CraftRayHeadForward;
    }
    else if (partId is PartId.GunL or PartId.GunR)
    {
      // Chest cannons face forward, embedded in the chest:
      // aim at the protruding barrel, not the part centre
      // behind the chest plate, so the frontal ray meets
      // the cannon box first, like real aimed fire.
      var fwd = RiderWalker.HeadingVec(target.TorsoYawWorld);
      aim += fwd * CraftRayBarrelForward;
      from = aim + fwd * CraftRayHeadForward;
    }
    else
    {
      from = aim + Vector3.Up * CraftRayDropHeight;
    }

    if (target == this.Player) { this.ShieldPlayer = 0f; } else { this.ShieldEnemy = 0f; }
    var res = this.Hit.Ray(from, (aim - from).Normalized(), CraftRayLength, target == this.Player ? Roles.Enemy : Roles.Player);
    Dbg.Print($"BRK CRAFTRAY {partId} hit={res.Hit} target={res.Target} part={res.Part} point={res.Point}");
    if (!res.Hit || res.Part != partId)
    {
      this.BFail($"craft ray for {partId} attributed '{res.Part}'");
      return;
    }
    this.ApplyDamage(target, dmg, res, target == this.Player ? Roles.Enemy : Roles.Player);
  }

  private void UpdateBreakTest(float dt)
  {
    this.BPhaseT += dt;
    if (this.BPhaseT > BPhaseTimeoutSeconds) { this.BFail($"phase {(int)this.BPhase} timeout"); return; }

    switch (this.BPhase)
    {
      case BreakPhase.Settle: // settle on the lane: TW (0,18) vs Demeter (0,-12)
        this.BreakSettle();
        break;
      case BreakPhase.Pod: // POD: part HP depletes per hit, breaks at <= 0, debris
        this.BreakPod();
        break;
      case BreakPhase.Salvo: // SALVO: one pod gone -> 4 rockets; both gone -> denied
        this.BreakSalvo();
        break;
      case BreakPhase.Gun: // GUN (Demeter): real AC fire breaks the waist gun; its cannons stop
        this.BreakGun();
        break;
      case BreakPhase.PlayerArm: // PLAYER ARM: arm-break gate first, then laser denied; HUD frame
        this.BreakPlayerArm();
        break;
      case BreakPhase.Leg: // LEG (Demeter): baseline speed, break leg_L, then the
        this.BreakLeg();
        break;
      case BreakPhase.BothLegs: // BOTH LEGS WRECKED: crawl at 25% - alive, upright, attached
        this.BreakBothLegs();
        break;
      case BreakPhase.Head: // HEAD (Demeter): pool rule + tracking lag; player reticle stays centred
        this.BreakHead(dt);
        break;
      case BreakPhase.Reset: // RESET: everything restored, salvo back to 8, rebind real
        this.BreakReset();
        break;
      case BreakPhase.LegRule: // LEG RULE (owner, current): impacts never fell; legs wreck, never detach, never fell
        this.BreakLegRule();
        break;
    }
  }

  private void BreakSettle()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.BPhaseT > BSettleSeconds)
    {
      this.SetBPhase(BreakPhase.Pod);
    }
  }

  private void BreakPod()
  {
    // settles, then stays behind while the rider walks away
    this.Player.SetDrive(0f, this.CurrentBStep >= BreakStep.Fourth ? BrkWalkDriveSpeed : 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.CurrentBStep == BreakStep.First && this.BPhaseT > BPodFirstHitSeconds)
    {
      this.CraftHit(this.Player, PartId.PodL, BPodHitDamage);
      if (Mathf.Abs(this.PartsPlayer.HpOf(PartId.PodL) - BPodHpAfterHit) > BTolerance)
      {
        this.BFail($"pod hp after 26 dmg = {this.PartsPlayer.HpOf(PartId.PodL):F1} (want 19)");
      }

      Dbg.Print("BRKTEST PODHP PASS part HP 45 -> 19 after one 26 hit");
      this.SetBStep(BreakStep.Second);
    }
    else if (this.CurrentBStep == BreakStep.Second && this.BStepT > BPodSecondHitSeconds)
    {
      this.CraftHit(this.Player, PartId.PodL, BPodHitDamage);
      if (this.PartsPlayer.Alive(PartId.PodL))
      {
        this.BFail("pod_L alive after 52 total damage");
      }

      if (this.PartsPlayer.DebrisOf(PartId.PodL) == null)
      {
        this.BFail("pod_L debris missing");
      }

      Dbg.Print("BRKTEST PODBREAK PASS pod_L broke at <= 0 HP, debris spawned");
      // Paired chest cannons (Ares, owner 2026-12-17): the
      // left cannon group breaks off alone, the right one
      // stays alive - only the existing group falls.
      if (this.PartsPlayer.Has(PartId.GunL))
      {
        this.CraftRayHit(this.Player, PartId.GunL, BPodHitDamage);
        this.CraftRayHit(this.Player, PartId.GunL, BPodHitDamage);
        if (this.PartsPlayer.Alive(PartId.GunL) || !this.PartsPlayer.Alive(PartId.GunR)
          || this.PartsPlayer.DebrisOf(PartId.GunL) == null)
        {
          this.BFail("left chest cannon did not break off alone");
        }

        Dbg.Print("BRKTEST CHESTCANNON PASS left chest cannon broke off, right chest cannon alive");
      }

      this.SetBStep(BreakStep.Third);
    }
    else if (this.CurrentBStep == BreakStep.Third)
    {
      // Mid-fall frame at ~0.3s of debris age (the piece
      // leaves at +2.8 u/s up, then falls ~11u: at 0.3s it
      // is visibly airborne and clear of the torso).
      if (!this.BFlag1 && this.BStepT > BPodDebrisSeconds)
      {
        this.BFlag1 = true;
        this.QueueCapture(ProofDir + "break_pod_fall.png", CaptureTags.BPodFall, CamMode.BrkPlayer);
      }
      var d = this.PartsPlayer.DebrisOf(PartId.PodL);
      if (d != null && d.Settled)
      {
        if (!this.PartsPlayer.DebrisRestOk(PartId.PodL, BrkDebrisRestTolerance, out float minY, out float gY))
        {
          this.BFail($"pod debris rest off: lowestCornerY={minY:F3} terrainThere={gY:F3}");
        }

        Dbg.Print($"BRKTEST DEBRISREST PASS pod_L lowest corner on terrain (y={minY:F3} vs {gY:F3})");
        this.BVec1 = d.Node.GlobalPosition;
        this.BV1 = this.Player.RootPos.DistanceTo(this.BVec1);
        this.CamFocus = this.BVec1;
        this.SetBStep(BreakStep.Fourth);
      }
      else if (this.BStepT > BPodDebrisTimeoutSeconds)
      {
        this.BFail("pod debris never settled");
      }
    }
    else if (this.CurrentBStep == BreakStep.Fourth && this.BStepT > BPodWalkSeconds)
    {
      this.Player.SetDrive(0f, 0f);
      var d = this.PartsPlayer.DebrisOf(PartId.PodL);
      float drift = d.Node.GlobalPosition.DistanceTo(this.BVec1);
      float away = this.Player.RootPos.DistanceTo(d.Node.GlobalPosition) - this.BV1;
      if (drift > BDebrisDriftMax)
      {
        this.BFail($"debris moved with the rider: drift={drift:F3}");
      }

      if (away < BDebrisWalkAwayMin)
      {
        this.BFail($"rider did not walk away from debris: delta={away:F2}");
      }

      Dbg.Print($"BRKTEST DETACH PASS debris static (drift={drift:F3}) while rider walked {away:F1}u away");
      this.QueueCapture(ProofDir + "break_debris_rest.png", CaptureTags.BDebris, CamMode.BrkDebris);
      this.SetBPhase(BreakPhase.Salvo);
    }
  }

  private void BreakSalvo()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.CurrentBStep == BreakStep.First)
    {
      this.SetBStep(BreakStep.Second);
      this.BCount1 = this.RocketsLaunched;
      this.FireLrmSalvo(this.EnemyAim());
    }
    else if (this.CurrentBStep == BreakStep.Second && this.BStepT > BSalvoVerdictSeconds)
    {
      int n = this.RocketsLaunched - this.BCount1;
      if (n != 4)
      {
        this.BFail($"salvo with pod_L gone = {n} rockets (want 4)");
      }

      Dbg.Print("BRKTEST SALVO4 PASS one pod lost -> 4 rockets");
      this.CraftHit(this.Player, PartId.PodR, BPodHitDamage);
      this.CraftHit(this.Player, PartId.PodR, BPodHitDamage);
      if (this.PartsPlayer.Alive(PartId.PodR))
      {
        this.BFail("pod_R alive after 52 damage");
      }

      this.SetBStep(BreakStep.Third);
      this.BCount1 = this.RocketsLaunched;
      this.LastDenied = DenyKind.None;
      this.FireLrmSalvo(this.EnemyAim());
      if (this.LastDenied != DenyKind.Lrm)
      {
        this.BFail("LRM not denied with both pods gone");
      }
    }
    else if (this.CurrentBStep == BreakStep.Third && this.BStepT > BDenyCheckSeconds)
    {
      if (this.RocketsLaunched != this.BCount1)
      {
        this.BFail("denied LRM still launched rockets");
      }

      Dbg.Print("BRKTEST SALVODENIED PASS both pods gone -> LRM denied, 0 rockets");
      this.ResetDuel();
      this.BSetup(new Vector3(0f, Main.HeightAt(0f, BGunPlayerZ), BGunPlayerZ), new Vector3(0f, Main.HeightAt(0f, BGunEnemyZ), BGunEnemyZ));
      // The gun break judges the part, not the shield
      // (2026-12-07): a live shield eats every shell and
      // the part can never break under real fire.
      this.ShieldEnemy = 0f;
      this.SetBPhase(BreakPhase.Gun);
    }
  }

  private void BreakGun()
  {
    this.Player.SetDrive(0f, 0f);
    if (this.CurrentBStep == BreakStep.First)
    {
      this.EnemyMayFire = true;
      this.Enemy.SetDrive(Mathf.Pi, 0f);
      if (this.EnemyShots >= 2)
      {
        this.SetBStep(BreakStep.Second);
      }
      else if (this.BPhaseT > BGunPreBreakSeconds)
      {
        this.BFail($"demeter fired only {this.EnemyShots} shots pre-break");
      }
    }
    else if (this.CurrentBStep == BreakStep.Second)
    {
      this.Enemy.SetDrive(Mathf.Pi, 0f);
      if (this.CdAc <= 0f)
      {
        this.FireAutocannon(this.PartsEnemy.PartAimPoint(PartId.Gun));
      }

      if (!this.PartsEnemy.Alive(PartId.Gun))
      {
        Dbg.Print($"BRKTEST GUNBREAK PASS demeter waist gun destroyed by real AC fire (partHp logs above), demeterShots so far={this.EnemyShots}");
        this.SetBStep(BreakStep.Third);
        this.BCount1 = this.EnemyShots;
      }
      else if (this.BStepT > BGunBreakTimeoutSeconds)
      {
        this.BFail("demeter waist gun never broke under AC fire");
      }
    }
    else if (this.CurrentBStep == BreakStep.Third)
    {
      this.Enemy.SetDrive(Mathf.Pi, BGunEnemyDriveSpeed);
      if (this.BStepT > BGunSilenceStageSeconds && !this.BFlag1)
      {
        this.BFlag1 = true;
        this.QueueCapture(ProofDir + "break_demeter_nogun.png", CaptureTags.BNoGun, CamMode.BrkTarget);
      }
      if (this.BStepT > BGunSilenceSeconds)
      {
        if (this.EnemyShots != this.BCount1)
        {
          this.BFail($"demeter waist gun fired after its loss: {this.BCount1} -> {this.EnemyShots}");
        }

        Dbg.Print($"BRKTEST GUNPASS PASS demeter waist gun silent for 5.5s after its loss (shots flat at {this.EnemyShots})");
        this.EnemyMayFire = false;
        this.ResetDuel();
        this.BSetup(TestMarkPlayer, TestMarkEnemy);
        this.SetBPhase(BreakPhase.PlayerArm);
      }
    }
  }








  private void TFail(string msg)
  {
    Dbg.Err($"TERRAINTEST FAIL: {msg}");
    this.GetTree().Quit(1);
  }

  // ---------- breakable-test choreography ----------

  private enum BreakPhase { Settle, Pod, Salvo, Gun, PlayerArm, Leg, BothLegs, Head, Reset, LegRule }
  private enum BreakStep { First, Second, Third, Fourth }

  // Break-test timers, tolerances and damage fixtures (exact values).
  private const double BPhaseTimeoutSeconds = 90;
  private const double BSettleSeconds = 1.0;
  private const float BTolerance = 0.01f;
  private const float BPodHpAfterHit = 19f;
  private const float BArmGateHp = 1f;
  private const float BPodFullHp = 45f;
  private const float BHeadFullHp = 50f;
  // Break-suite staging values (owner, 2026-11-27).
  private const float BrkWalkDriveSpeed = 2.4f;   // the player's drive during the pod-fall walk step
  private const float BrkDebrisRestTolerance = 0.15f; // DebrisRestOk slack for the pod debris check
  private const float BGunPlayerZ = 20f;          // gun phase staging line
  private const float BGunEnemyZ = -10f;
  private const float BGunEnemyDriveSpeed = 1.6f; // the gun phase's enemy approach
  private const float BLegPlayerX = -38f;         // leg phase staging
  private const float BLegPlayerZ = 38f;
  private const float BLegEnemyZ = 24f;
  private const float BLegDriveSpeed = 2.2f;      // ONE drive for the baseline and the limp run - the ratio compares them
  private const float BrkPoolStageMargin = 0.01f; // the arm-gate staging sits this far under the game's arm-break pool fraction
  private const float BCrossSetMinX = -100f;      // a recorded crosshair centre is a real screen coord; the unset sentinel sits far below
  private const float CraftRayHeadUp = 5f;        // the head craft-ray starts this far above the aim point
  private const float CraftRayHeadForward = 7f;   // ... and this far ahead of it (angled onto the canopy face)
  private const float CraftRayDropHeight = 15f;   // non-head craft-rays drop from this height
  private const float CraftRayLength = 40f;
  private const float CraftRayBarrelForward = 0.8f; // chest-cannon aim sits this far ahead of the part centre, on the barrel
  private const float BLegFullHp = 90f;
  private const float BLimpBaselineMinSpeed = 0.1f;
  private const float BCrawlFactorExpected = 0.25f;
  private const float BFullSpeedFactor = 1f;
  private const float BPodHitDamage = 26f; // one autocannon hit, crafted
  private const float BLegHitDamage = 30f;
  private const float BHeadHitDamage = 25f;
  private const float BTorsoHitDamage = 12f; // one laser hit, crafted
  private const double BPodFirstHitSeconds = 0.2;
  private const float BPodSecondHitSeconds = 0.3f;
  private const float BPodDebrisSeconds = 0.30f;
  private const float BPodDebrisTimeoutSeconds = 7f;
  private const float BPodWalkSeconds = 3.0f;
  private const float BDebrisDriftMax = 0.05f;
  private const float BDebrisWalkAwayMin = 3f;
  private const float BSalvoVerdictSeconds = 1.6f;
  private const float BDenyCheckSeconds = 0.8f;
  private const double BGunPreBreakSeconds = 20;
  private const float BGunBreakTimeoutSeconds = 15f;
  private const float BGunSilenceStageSeconds = 1.2f;
  private const float BGunSilenceSeconds = 5.5f;
  private const float BSpeedStageSeconds = 1.0f;
  private const float BSpeedCaptureSeconds = 1.0f;
  private const float BSpeedBaselineSeconds = 3.0f;
  private const float BSpeedBreakCheckSeconds = 1.2f;
  private const float BBaselineSpeedMin = 1.2f;
  private const float BLimpCount1Seconds = 1.0f;
  private const float BLimpCount2Seconds = 2.0f;
  private const float BLimpCount3Seconds = 3.0f;
  private const float BLimpRatioMin = 0.35f;
  private const float BLimpRatioMax = 0.78f;
  private const float BDisabledCaptureSeconds = 2.0f;
  private const float BHeadFlankX = 20f;
  private const float BHeadFlankZ = 2f;
  private const float BHeadLagSeconds = 0.5f;
  private const float BHeadDesiredMin = 0.7f;
  private const float BHeadLagTwistMax = 0.37f;
  private const float BHeadCatchUpSeconds = 2.2f;
  private const float BHeadCatchUpErrMax = 0.08f;
  private const float BHeadStillSeconds = 1.2f;
  private const float BReticleDevMax = 1f;
  private const float BResetSalvoSeconds = 1.6f;
  private const float BLegRuleSettleSeconds = 0.6f;
  private const float BLegRuleWreckSeconds = 0.8f;

  private void SetBPhase(BreakPhase p)
  {
    this.BPhase = p;
    this.BPhaseT = 0;
    this.CurrentBStep = BreakStep.First;
    this.BT0 = 0;
    this.BFlag1 = false;
    Dbg.Print($"BRKTEST phase={(int)p} t={this.SimT:F2}");
  }


  private float BStepT => (float)(this.BPhaseT - this.BT0);







}
