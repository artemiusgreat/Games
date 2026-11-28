using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void BStep(BreakStep s)
  {
    this._bStep = s;
    this._bT0 = this._bPhaseT;
    this._bFlag1 = false;
    this._bCount1 = 0;
  }

  private void BFail(string msg)
  {
    Dbg.Err($"BRKTEST FAIL: {msg}");
    this.GetTree().Quit(1);
  }

  private void BSetup(Vector3 pPos, Vector3 ePos)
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
    this._enemyMayFire = false;
  }

  // Harness damage through the real ApplyDamage path (attribution runs
  // on the part's own largest-volume center - a point guaranteed to
  // sit inside the part). Same precedent as the weapons test's crafted
  // player-death hit.
  private void CraftHit(RiderWalker target, PartId partId, float dmg)
  {
    var parts = target == this._player ? this._partsPlayer : this._partsEnemy;
    var hit = new HitModel.Result
    {
      Hit = true,
      Target = target == this._player ? Roles.Player : Roles.Enemy,
      Zone = HitZone.Torso,
      Point = parts.PartAimPoint(partId)
    };
    this.ApplyDamage(target, dmg, hit, target == this._player ? Roles.Enemy : Roles.Player);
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
    var parts = target == this._player ? this._partsPlayer : this._partsEnemy;
    var aim = parts.PartAimPoint(partId);
    Vector3 from;
    if (partId == PartId.Head)
    {
      var fwd = RiderWalker.HeadingVec(target.TorsoYawWorld);
      from = aim + Vector3.Up * CraftRayHeadUp + fwd * CraftRayHeadForward;
    }
    else
    {
      from = aim + Vector3.Up * CraftRayDropHeight;
    }

    var res = this._hit.Ray(from, (aim - from).Normalized(), CraftRayLength, target == this._player ? Roles.Enemy : Roles.Player);
    Dbg.Print($"BRK CRAFTRAY {partId} hit={res.Hit} target={res.Target} part={res.Part} point={res.Point}");
    if (!res.Hit || res.Part != partId)
    {
      this.BFail($"craft ray for {partId} attributed '{res.Part}'");
      return;
    }
    this.ApplyDamage(target, dmg, res, target == this._player ? Roles.Enemy : Roles.Player);
  }

  private void UpdateBreakTest(float dt)
  {
    this._bPhaseT += dt;
    if (this._bPhaseT > BPhaseTimeoutSeconds) { this.BFail($"phase {(int)this._bPhase} timeout"); return; }

    switch (this._bPhase)
    {
      case BreakPhase.Settle: // settle on the lane: TW (0,18) vs Hector (0,-12)
        this.BreakSettle();
        break;
      case BreakPhase.Pod: // POD: part HP depletes per hit, breaks at <= 0, debris
        this.BreakPod();
        break;
      case BreakPhase.Salvo: // SALVO: one pod gone -> 4 rockets; both gone -> denied
        this.BreakSalvo();
        break;
      case BreakPhase.Gun: // GUN (Hector): real AC fire breaks the waist gun; its cannons stop
        this.BreakGun();
        break;
      case BreakPhase.PlayerArm: // PLAYER ARM: arm-break gate first, then laser denied; HUD frame
        this.BreakPlayerArm();
        break;
      case BreakPhase.Leg: // LEG (Hector): baseline speed, break leg_L, then the
        this.BreakLeg();
        break;
      case BreakPhase.BothLegs: // BOTH LEGS WRECKED: crawl at 25% - alive, upright, attached
        this.BreakBothLegs();
        break;
      case BreakPhase.Head: // HEAD (Hector): pool rule + tracking lag; player reticle stays centred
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
    this._player.SetDrive(0f, 0f);
    this._enemy.SetDrive(Mathf.Pi, 0f);
    if (this._bPhaseT > BSettleSeconds)
    {
      this.SetBPhase(BreakPhase.Pod);
    }
  }

  private void BreakPod()
  {
                       // settles, then stays behind while the rider walks away
    this._player.SetDrive(0f, this._bStep >= BreakStep.Fourth ? BrkWalkDriveSpeed : 0f);
    this._enemy.SetDrive(Mathf.Pi, 0f);
    if (this._bStep == BreakStep.First && this._bPhaseT > BPodFirstHitSeconds)
    {
      this.CraftHit(this._player, PartId.PodL, BPodHitDamage);
      if (Mathf.Abs(this._partsPlayer.HpOf(PartId.PodL) - BPodHpAfterHit) > BTolerance)
      {
        this.BFail($"pod hp after 26 dmg = {this._partsPlayer.HpOf(PartId.PodL):F1} (want 19)");
      }

      Dbg.Print("BRKTEST PODHP PASS part HP 45 -> 19 after one 26 hit");
      this.BStep(BreakStep.Second);
    }
    else if (this._bStep == BreakStep.Second && this.BStepT > BPodSecondHitSeconds)
    {
      this.CraftHit(this._player, PartId.PodL, BPodHitDamage);
      if (this._partsPlayer.Alive(PartId.PodL))
      {
        this.BFail("pod_L alive after 52 total damage");
      }

      if (this._partsPlayer.DebrisOf(PartId.PodL) == null)
      {
        this.BFail("pod_L debris missing");
      }

      Dbg.Print("BRKTEST PODBREAK PASS pod_L broke at <= 0 HP, debris spawned");
      this.BStep(BreakStep.Third);
    }
    else if (this._bStep == BreakStep.Third)
    {
      // Mid-fall frame at ~0.3s of debris age (the piece
      // leaves at +2.8 u/s up, then falls ~11u: at 0.3s it
      // is visibly airborne and clear of the torso).
      if (!this._bFlag1 && this.BStepT > BPodDebrisSeconds)
      {
        this._bFlag1 = true;
        this.QueueCapture(ProofDir + "break_pod_fall.png", CaptureTags.BPodFall, CamMode.BrkPlayer);
      }
      var d = this._partsPlayer.DebrisOf(PartId.PodL);
      if (d != null && d.Settled)
      {
        if (!this._partsPlayer.DebrisRestOk(PartId.PodL, BrkDebrisRestTolerance, out float minY, out float gY))
        {
          this.BFail($"pod debris rest off: lowestCornerY={minY:F3} terrainThere={gY:F3}");
        }

        Dbg.Print($"BRKTEST DEBRISREST PASS pod_L lowest corner on terrain (y={minY:F3} vs {gY:F3})");
        this._bVec1 = d.Node.GlobalPosition;
        this._bV1 = this._player.RootPos.DistanceTo(this._bVec1);
        this._camFocus = this._bVec1;
        this.BStep(BreakStep.Fourth);
      }
      else if (this.BStepT > BPodDebrisTimeoutSeconds)
      {
        this.BFail("pod debris never settled");
      }
    }
    else if (this._bStep == BreakStep.Fourth && this.BStepT > BPodWalkSeconds)
    {
      this._player.SetDrive(0f, 0f);
      var d = this._partsPlayer.DebrisOf(PartId.PodL);
      float drift = d.Node.GlobalPosition.DistanceTo(this._bVec1);
      float away = this._player.RootPos.DistanceTo(d.Node.GlobalPosition) - this._bV1;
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
    this._player.SetDrive(0f, 0f);
    this._enemy.SetDrive(Mathf.Pi, 0f);
    if (this._bStep == BreakStep.First)
    {
      this.BStep(BreakStep.Second);
      this._bCount1 = this._rocketsLaunched;
      this.FireLrmSalvo(this.EnemyAim());
    }
    else if (this._bStep == BreakStep.Second && this.BStepT > BSalvoVerdictSeconds)
    {
      int n = this._rocketsLaunched - this._bCount1;
      if (n != 4)
      {
        this.BFail($"salvo with pod_L gone = {n} rockets (want 4)");
      }

      Dbg.Print("BRKTEST SALVO4 PASS one pod lost -> 4 rockets");
      this.CraftHit(this._player, PartId.PodR, BPodHitDamage);
      this.CraftHit(this._player, PartId.PodR, BPodHitDamage);
      if (this._partsPlayer.Alive(PartId.PodR))
      {
        this.BFail("pod_R alive after 52 damage");
      }

      this.BStep(BreakStep.Third);
      this._bCount1 = this._rocketsLaunched;
      this._lastDenied = DenyKind.None;
      this.FireLrmSalvo(this.EnemyAim());
      if (this._lastDenied != DenyKind.Lrm)
      {
        this.BFail("LRM not denied with both pods gone");
      }
    }
    else if (this._bStep == BreakStep.Third && this.BStepT > BDenyCheckSeconds)
    {
      if (this._rocketsLaunched != this._bCount1)
      {
        this.BFail("denied LRM still launched rockets");
      }

      Dbg.Print("BRKTEST SALVODENIED PASS both pods gone -> LRM denied, 0 rockets");
      this.ResetDuel();
      this.BSetup(new Vector3(0f, Main.HeightAt(0f, BGunPlayerZ), BGunPlayerZ), new Vector3(0f, Main.HeightAt(0f, BGunEnemyZ), BGunEnemyZ));
      this.SetBPhase(BreakPhase.Gun);
    }
  }

  private void BreakGun()
  {
    this._player.SetDrive(0f, 0f);
    if (this._bStep == BreakStep.First)
    {
      this._enemyMayFire = true;
      this._enemy.SetDrive(Mathf.Pi, 0f);
      if (this._enemyShots >= 2)
      {
        this.BStep(BreakStep.Second);
      }
      else if (this._bPhaseT > BGunPreBreakSeconds)
      {
        this.BFail($"hector fired only {this._enemyShots} shots pre-break");
      }
    }
    else if (this._bStep == BreakStep.Second)
    {
      this._enemy.SetDrive(Mathf.Pi, 0f);
      if (this._cdAc <= 0f)
      {
        this.FireAutocannon(this._partsEnemy.PartAimPoint(PartId.Gun));
      }

      if (!this._partsEnemy.Alive(PartId.Gun))
      {
        Dbg.Print($"BRKTEST GUNBREAK PASS hector waist gun destroyed by real AC fire (partHp logs above), hectorShots so far={this._enemyShots}");
        this.BStep(BreakStep.Third);
        this._bCount1 = this._enemyShots;
      }
      else if (this.BStepT > BGunBreakTimeoutSeconds)
      {
        this.BFail("hector waist gun never broke under AC fire");
      }
    }
    else if (this._bStep == BreakStep.Third)
    {
      this._enemy.SetDrive(Mathf.Pi, BGunEnemyDriveSpeed);
      if (this.BStepT > BGunSilenceStageSeconds && !this._bFlag1)
      {
        this._bFlag1 = true;
        this.QueueCapture(ProofDir + "break_hector_nogun.png", CaptureTags.BNoGun, CamMode.BrkTarget);
      }
      if (this.BStepT > BGunSilenceSeconds)
      {
        if (this._enemyShots != this._bCount1)
        {
          this.BFail($"hector waist gun fired after its loss: {this._bCount1} -> {this._enemyShots}");
        }

        Dbg.Print($"BRKTEST GUNPASS PASS hector waist gun silent for 5.5s after its loss (shots flat at {this._enemyShots})");
        this._enemyMayFire = false;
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
  private const float BLegFullHp = 90f;
  private const float BHeadPoolAfterHits = 290f;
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
    this._bPhase = p;
    this._bPhaseT = 0;
    this._bStep = BreakStep.First;
    this._bT0 = 0;
    this._bFlag1 = false;
    Dbg.Print($"BRKTEST phase={(int)p} t={this._simT:F2}");
  }


  private float BStepT => (float)(this._bPhaseT - this._bT0);







}