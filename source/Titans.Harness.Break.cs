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
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._bPhaseT > BSettleSeconds)
        {
          this.SetBPhase(BreakPhase.Pod);
        }

        break;

      case BreakPhase.Pod: // POD: part HP depletes per hit, breaks at <= 0, debris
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
        break;

      case BreakPhase.Salvo: // SALVO: one pod gone -> 4 rockets; both gone -> denied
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
        break;

      case BreakPhase.Gun: // GUN (Hector): real AC fire breaks the waist gun; its cannons stop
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
        break;

      case BreakPhase.PlayerArm: // PLAYER ARM: arm-break gate first, then laser denied; HUD frame
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._bStep == BreakStep.First)
        {
          // Arm-break gate (owner, 2026-11-12): at a
          // FULL pool, four 26-dmg arm hits must NOT
          // break the arm - damage caps at 1 HP left.
          this._hpPlayer = this._playerSpec.MaxHp;
          for (int i = 0; i < 4; i++)
          {
            this.CraftHit(this._player, PartId.ArmL, BPodHitDamage);
          }

          if (!this._partsPlayer.Alive(PartId.ArmL))
          {
            this.BFail("arm_L broke at full pool - gate not holding");
          }

          if (Mathf.Abs(this._partsPlayer.HpOf(PartId.ArmL) - BArmGateHp) > BTolerance)
          {
            this.BFail($"arm_L hp after gated hits = {this._partsPlayer.HpOf(PartId.ArmL):F1} (want exactly 1)");
          }

          Dbg.Print($"BRKTEST ARMGATE PASS arm capped at 1 HP while pool healthy (pool {this._hpPlayer:F0}/{this._playerSpec.MaxHp:F0})");
          this.BStep(BreakStep.Second);
        }
        else if (this._bStep == BreakStep.Second)
        {
          // Pool critical (19%): the gate lifts and
          // one more hit takes the arm off.
          this._hpPlayer = this._playerSpec.MaxHp * (PartRules.ArmBreakPoolFraction - BrkPoolStageMargin);
          this.CraftHit(this._player, PartId.ArmL, BPodHitDamage);
          if (this._partsPlayer.Alive(PartId.ArmL))
          {
            this.BFail("arm_L survived at 19% pool - gate did not lift");
          }

          if (this._partsPlayer.DebrisOf(PartId.ArmL) == null)
          {
            this.BFail("arm_L debris missing after gated break");
          }

          Dbg.Print("BRKTEST ARMGATE-OPEN PASS arm breaks once the pool is critical");
          this._bCount1 = this._beamsSpawned;
          this._lastDenied = DenyKind.None;
          this.FireLaser(this.EnemyAim());
          if (this._lastDenied != DenyKind.Laser)
          {
            this.BFail("laser not denied after arm_L loss");
          }

          if (this._beamsSpawned != this._bCount1)
          {
            this.BFail("denied laser still spawned a beam");
          }

          Dbg.Print("BRKTEST LASERDENIED PASS arm_L lost -> laser denied, 0 beams");
          this.QueueCapture(ProofDir + "break_hud_destroyed.png", CaptureTags.BHud, CamMode.WpnHud);
          this.BStep(BreakStep.Third);
        }
        else if (this._bStep == BreakStep.Third && this.BStepT > BDenyCheckSeconds)
        {
          this.ResetDuel();
          this.BSetup(new Vector3(BLegPlayerX, Main.HeightAt(BLegPlayerX, BLegPlayerZ), BLegPlayerZ),
            new Vector3(0f, Main.HeightAt(0f, BLegEnemyZ), BLegEnemyZ));
          this._bDragMax = 0f;
          this.SetBPhase(BreakPhase.Leg);
        }
        break;

      case BreakPhase.Leg: // LEG (Hector): baseline speed, break leg_L, then the
                           // rider limps at the 0.55 factor with the wrecked leg
                           // still stepping (round 7: no rigid drag)
        this._player.SetDrive(0f, 0f);
        if (this._bStep == BreakStep.First)
        {
          this._enemy.SetDrive(Mathf.Pi, 0f);
          if (this.BStepT > BSpeedStageSeconds)
          {
            this.BStep(BreakStep.Second);
          }
        }
        else if (this._bStep == BreakStep.Second)
        {
          this._enemy.SetDrive(Mathf.Pi, BLegDriveSpeed);
          if (!this._bFlag1 && this.BStepT > BSpeedCaptureSeconds)
          {
            this._bFlag1 = true;
            this._bVec1 = this._enemy.RootPos;
            this._bT0 = this._bPhaseT;
          }
          else if (this._bFlag1 && this.BStepT > BSpeedBaselineSeconds)
          {
            var d = new Vector2(this._enemy.RootPos.X - this._bVec1.X, this._enemy.RootPos.Z - this._bVec1.Z).Length();
            this._bV1 = d / this.BStepT;
            Dbg.Print($"BRKTEST BASESPEED hector baseline={this._bV1:F2} u/s (cmd 2.2; unified clock - the walker now covers the full commanded speed)");
            if (this._bV1 < BBaselineSpeedMin)
            {
              this.BFail($"baseline speed implausible: {this._bV1:F2}");
            }

            this.BStep(BreakStep.Third);
          }
        }
        else if (this._bStep == BreakStep.Third)
        {
          this._enemy.SetDrive(Mathf.Pi, 0f);
          if (this.BStepT > BSpeedBreakCheckSeconds)
          {
            this.CraftHit(this._enemy, PartId.LegL, BLegHitDamage);
            this.CraftHit(this._enemy, PartId.LegL, BLegHitDamage);
            this.CraftHit(this._enemy, PartId.LegL, BLegHitDamage);
            if (this._partsEnemy.Alive(PartId.LegL))
            {
              this.BFail("hector leg_L alive after 90 damage");
            }

            if (!this._enemy.LegDisabled(true))
            {
              this.BFail("walker leg_L not disabled");
            }

            var legPart = this._partsEnemy.GetPart(PartId.LegL);
            if (!legPart.Wrecked)
            {
              this.BFail("leg_L not in wrecked state");
            }

            foreach (var rec in legPart.Meshes)
            {
              if (rec.Detached)
              {
                this.BFail("leg_L mesh DETACHED - legs must never fall off");
              }
            }

            if (this._enemy.IsKnockedDown)
            {
              this.BFail("leg wreck felled the rider (retired fall rule)");
            }

            if (Mathf.Abs(this._enemy.SpeedFactor - LimpFactorExpected) > LimpFactorTolerance)
            {
              this.BFail($"speed factor {this._enemy.SpeedFactor:F2} != 0.55 (limp)");
            }

            Dbg.Print("BRKTEST LEGWRECK PASS leg_L destroyed but ATTACHED (wrecked), rider upright, limp factor 0.55");
            this._bSawWreckSwing = false;
            this.BStep(BreakStep.Fourth);
          }
        }
        else if (this._bStep == BreakStep.Fourth)
        {
          // Full drive on the wrecked leg: the rider must MOVE
          // (it limps, it is not immobile) at roughly the 0.55
          // limp factor of its measured baseline speed.
          this._enemy.SetDrive(Mathf.Pi, BLegDriveSpeed);
          if (!this._enemy.LegPlanted(true))
          {
            this._bSawWreckSwing = true;
          }

          if (this._bCount1 == 0 && this.BStepT > BLimpCount1Seconds)
          {
            this._bVec1 = this._enemy.RootPos;
            this._bT0 = this._bPhaseT; // BStepT now measures the sample window
            this._bCount1 = 1;
          }
          else if (this._bCount1 == 1 && this.BStepT > BLimpCount2Seconds)
          {
            this.QueueCapture(ProofDir + "break_immobile.png", CaptureTags.BLimp, CamMode.BrkTarget);
            this._bCount1 = 2;
          }
          else if (this._bCount1 == 2 && this.BStepT > BLimpCount3Seconds)
          {
            var d = new Vector2(this._enemy.RootPos.X - this._bVec1.X, this._enemy.RootPos.Z - this._bVec1.Z).Length();
            float v2 = d / this.BStepT;
            float ratio = this._bV1 > BLimpBaselineMinSpeed ? v2 / this._bV1 : 0f;
            Dbg.Print($"BRKTEST LIMP hector limpSpeed={v2:F2} baseline={this._bV1:F2} ratio={ratio:F2}");
            if (ratio < BLimpRatioMin || ratio > BLimpRatioMax) { this.BFail($"limp speed ratio {ratio:F2} (want ~0.55 of baseline)"); return; }
            if (!this._bSawWreckSwing) { this.BFail("wrecked leg never left the ground while limping - it must keep stepping, not drag"); return; }
            Dbg.Print("BRKTEST LIMP PASS wrecked leg -> rider keeps walking at ~55% speed, leg attached AND still stepping");
            this.SetBPhase(BreakPhase.BothLegs);
          }
        }
        break;

      case BreakPhase.BothLegs: // BOTH LEGS WRECKED: crawl at 25% - alive, upright, attached
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._bStep == BreakStep.First)
        {
          this.CraftHit(this._enemy, PartId.LegR, BLegHitDamage);
          this.CraftHit(this._enemy, PartId.LegR, BLegHitDamage);
          this.CraftHit(this._enemy, PartId.LegR, BLegHitDamage);
          if (this._enemyDead)
          {
            this.BFail("hector DIED from leg damage - legs never kill (owner)");
          }

          if (this._enemy.Halted)
          {
            this.BFail("hector walker halted by leg damage");
          }

          if (this._banner.Visible)
          {
            this.BFail($"banner shown for a leg-wrecked rider: '{this._banner.Text}'");
          }

          if (this._enemy.IsKnockedDown)
          {
            this.BFail("both-legs wreck felled the rider");
          }

          var lr = this._partsEnemy.GetPart(PartId.LegR);
          if (!lr.Wrecked)
          {
            this.BFail("leg_R not wrecked");
          }

          foreach (var rec in lr.Meshes)
          {
            if (rec.Detached)
            {
              this.BFail("leg_R mesh DETACHED");
            }
          }

          if (Mathf.Abs(this._enemy.SpeedFactor - BCrawlFactorExpected) > BTolerance)
          {
            this.BFail($"speed factor {this._enemy.SpeedFactor:F2} != 0.25 (crawl)");
          }

          if (this._hpEnemy <= 0f)
          {
            this.BFail("pool hp drained by leg hits");
          }

          Dbg.Print($"BRKTEST BOTHLEGS PASS both legs wrecked -> CRAWL 0.25x, rider alive (pool hp={this._hpEnemy:F0}), upright, legs attached");
          this.BStep(BreakStep.Second);
        }
        else if (this._bStep == BreakStep.Second && this.BStepT > BDisabledCaptureSeconds)
        {
          this.QueueCapture(ProofDir + "break_hector_disabled.png", CaptureTags.BDisabled, CamMode.BrkTarget);
          this.BStep(BreakStep.Third);
        }
        else if (this._bStep == BreakStep.Third && this._pendingPath == null && !this._capturing)
        {
          this.ResetDuel();
          this.BSetup(TestMarkPlayer, TestMarkEnemy);
          this.SetBPhase(BreakPhase.Head);
        }
        break;

      case BreakPhase.Head: // HEAD (Hector): pool rule + tracking lag; player reticle stays centred
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        // The angled head ray races a sub-decimetre margin at
        // the cylinder rim (see CraftRayHit); the margin rides
        // on the model's AABB-centred placement in
        // RiderWalker.Init, so a model whose AABB grows (e.g.
        // a baked pose change) can flip it without any code
        // change here.
        if (this._bStep == BreakStep.First)
        {
          this.CraftRayHit(this._enemy, PartId.Head, BHeadHitDamage);
          this.CraftRayHit(this._enemy, PartId.Head, BHeadHitDamage);
          if (this._partsEnemy.Alive(PartId.Head))
          {
            this.BFail("hector head alive after 50 damage");
          }

          if (Mathf.Abs(this._hpEnemy - BHeadPoolAfterHits) > BTolerance)
          {
            this.BFail($"head->pool rule: hectorHp={this._hpEnemy:F1} (want 290 = 340 - 50)");
          }

          Dbg.Print("BRKTEST HEADPOOL PASS head hits burned head HP and pool (340 -> 290)");
          // Proof frame: the wrecked head must stay ON the
          // neck, charred and lolled in place (owner,
          // 2026-11-15: pieces sank/floated when the wreck
          // deformation pivoted on the model origin).
          this.QueueCapture(ProofDir + "break_hector_head.png", CaptureTags.BHead, CamMode.BrkTarget);
          // Move the player to the Hector's flank: desired twist ~1 rad.
          this._player.Teleport(new Vector3(BHeadFlankX, Main.HeightAt(BHeadFlankX, BHeadFlankZ), BHeadFlankZ), 0f);
          this.BStep(BreakStep.Second);
        }
        else if (this._bStep == BreakStep.Second)
        {
          var toP = this._player.RootPos - this._enemy.RootPos;
          float yawTo = RiderWalker.YawOf(toP.Normalized());
          this.TrackEnemyTorso(dt, yawTo);
          float desired = Mathf.Abs(RiderWalker.WrapAngle(yawTo - this._enemyYaw));
          if (this.BStepT > BHeadLagSeconds)
          {
            float twist = Mathf.Abs(this._enemy.TorsoTwist);
            Dbg.Print($"BRKTEST HEADLAG desired={desired:F2} rad, twist after 0.5s={twist:F2} (lag cap 0.30 + eps)");
            if (desired < BHeadDesiredMin)
            {
              this.BFail($"flank geometry wrong: desired twist {desired:F2}");
            }

            if (twist > BHeadLagTwistMax)
            {
              this.BFail($"headless tracking did not lag: twist {twist:F2} in 0.5s");
            }

            this.BStep(BreakStep.Third);
          }
        }
        else if (this._bStep == BreakStep.Third)
        {
          var toP = this._player.RootPos - this._enemy.RootPos;
          float yawTo = RiderWalker.YawOf(toP.Normalized());
          this.TrackEnemyTorso(dt, yawTo);
          if (this.BStepT > BHeadCatchUpSeconds)
          {
            float err = Mathf.Abs(RiderWalker.WrapAngle(
                RiderWalker.WrapAngle(yawTo - this._enemyYaw) - this._enemy.TorsoTwist));
            if (err > BHeadCatchUpErrMax)
            {
              this.BFail($"headless tracking never caught up: err {err:F2}");
            }

            Dbg.Print($"BRKTEST HEADLAG PASS lag proven at 0.5s, caught up by 2.2s (err {err:F3})");
            this.CraftRayHit(this._player, PartId.Head, BHeadHitDamage);
            this.CraftRayHit(this._player, PartId.Head, BHeadHitDamage);
            if (this._partsPlayer.Alive(PartId.Head)) { this.BFail("player head alive after 50 damage"); return; }
            this._bDragMax = 0f;
            this.BStep(BreakStep.Fourth);
          }
        }
        else if (this._bStep == BreakStep.Fourth)
        {
          // Owner (2026-11-15): no crosshair sway - with
          // the player's head gone the reticle must stay
          // exactly on screen centre.
          if (this._cross.LastCentre.X > BCrossSetMinX)
          {
            float dev = (this._cross.LastCentre - this._cross.GetViewportRect().Size * 0.5f).Length();
            if (dev > this._bDragMax)
            {
              this._bDragMax = dev;
            }
          }
          if (this.BStepT > BHeadStillSeconds)
          {
            if (this._bDragMax > BReticleDevMax)
            {
              this.BFail($"reticle wandered {this._bDragMax:F1}px with the head gone (owner: no sway)");
            }

            Dbg.Print($"BRKTEST HEADSTILL PASS player head lost -> reticle stays centred (max dev {this._bDragMax:F2}px)");
            this.ResetDuel();
            this.BSetup(TestMarkPlayer, TestMarkEnemy);
            this.SetBPhase(BreakPhase.Reset);
          }
        }
        break;

      case BreakPhase.Reset: // RESET: everything restored, salvo back to 8, rebind real
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._bStep == BreakStep.First)
        {
          foreach (var p in this._partsPlayer.AllParts)
          {
            if (p.Destroyed)
            {
              this.BFail($"player part {p.Id} still destroyed after reset");
            }
          }

          foreach (var p in this._partsEnemy.AllParts)
          {
            if (p.Destroyed)
            {
              this.BFail($"hector part {p.Id} still destroyed after reset");
            }
          }

          if (this._partsPlayer.DebrisList.Count != 0 || this._partsEnemy.DebrisList.Count != 0)
          {
            this.BFail("debris remains after reset");
          }

          if (Mathf.Abs(this._partsPlayer.HpOf(PartId.PodL) - BPodFullHp) > BTolerance ||
                        Mathf.Abs(this._partsEnemy.HpOf(PartId.LegL) - BLegFullHp) > BTolerance ||
                        Mathf.Abs(this._partsEnemy.HpOf(PartId.Head) - BHeadFullHp) > BTolerance)
          {
            this.BFail("part HP not refilled after reset");
          }

          if (this._enemy.LegDisabled(true) || this._player.LegDisabled(false) ||
                        Mathf.Abs(this._enemy.SpeedFactor - BFullSpeedFactor) > BTolerance)
          {
            this.BFail("walker leg state not cleared after reset");
          }

          var rec = this._partsPlayer.GetPart(PartId.PodL).Meshes[0];
          if (rec.Detached || rec.Mi.Skin == null || !(rec.Mi.GetParent() is Skeleton3D))
          {
            this.BFail("pod_L mesh not rebound to the skeleton after reset");
          }

          Dbg.Print("BRKTEST RESTORE PASS parts alive, HP full, debris freed, meshes rebound, walker state cleared");
          this.BStep(BreakStep.Second);
          this._bCount1 = this._rocketsLaunched;
          this.FireLrmSalvo(this.EnemyAim());
        }
        else if (this._bStep == BreakStep.Second && this.BStepT > BResetSalvoSeconds)
        {
          int n = this._rocketsLaunched - this._bCount1;
          if (n != 8)
          {
            this.BFail($"post-reset salvo = {n} rockets (want 8)");
          }

          Dbg.Print("BRKTEST SALVO8 PASS salvo restored to 8 after reset");
          this.SetBPhase(BreakPhase.LegRule);
        }
        break;
      case BreakPhase.LegRule: // LEG RULE (owner, current): impacts never fell; legs wreck, never detach, never fell
        if (this._bStep == BreakStep.First)
        {
          this.ResetDuel();
          this.BSetup(TestMarkPlayer, TestMarkEnemy);
          // 36t of autocannon impacts - far past every retired
          // knockdown threshold. Legs intact.
          this.CraftHit(this._enemy, PartId.Torso, BTorsoHitDamage);
          this.CraftHit(this._enemy, PartId.Torso, BTorsoHitDamage);
          this.CraftHit(this._enemy, PartId.Torso, BTorsoHitDamage);
          this.BStep(BreakStep.Second);
        }
        else if (this._bStep == BreakStep.Second && this.BStepT > BLegRuleSettleSeconds)
        {
          if (this._enemy.IsKnockedDown)
          {
            this.BFail("weapon impacts toppled a rider (retired knockdown)");
          }

          Dbg.Print("KNOCKTEST NO-TOPPLE PASS 36t of impacts - the Hector stands (no knockdown rule remains)");
          this._partsEnemy.DamagePart(PartId.LegR, LimpWreckDamage);
          this.BStep(BreakStep.Third);
        }
        else if (this._bStep == BreakStep.Third && this.BStepT > BLegRuleWreckSeconds)
        {
          if (this._enemy.IsKnockedDown || this._enemy.FallAmount > BTolerance)
          { this.BFail("leg wreck felled the rider (retired fall rule)"); return; }
          var lr = this._partsEnemy.GetPart(PartId.LegR);
          if (!lr.Wrecked) { this.BFail("leg_R not wrecked"); return; }
          foreach (var rec in lr.Meshes)
          {
            if (rec.Detached) { this.BFail("leg_R mesh DETACHED - legs never fall off"); return; }
          }

          if (Mathf.Abs(this._enemy.SpeedFactor - LimpFactorExpected) > LimpFactorTolerance)
          { this.BFail($"speed factor {this._enemy.SpeedFactor:F2} != 0.55 after leg wreck"); return; }
          Dbg.Print("LEGRULE PASS leg wrecked: attached + darkened, rider upright, limping at 0.55x");
          this.QueueCapture(ProofDir + "break_knockdown.png", CaptureTags.BrkKnock, CamMode.BrkTarget);
          this.ResetDuel();
          if (this._partsEnemy.GetPart(PartId.LegR).Wrecked || !this._partsEnemy.Alive(PartId.LegR))
          { this.BFail("reset did not un-wreck leg_R"); return; }
          if (Mathf.Abs(this._enemy.SpeedFactor - BFullSpeedFactor) > BTolerance)
          { this.BFail("reset did not restore full speed"); return; }
          Dbg.Print("LEGRULE RESET PASS R reset un-wrecks the leg and restores speed");
          Dbg.Print("BRKTEST DONE");
          this.GetTree().Quit(0);
        }
        break;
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