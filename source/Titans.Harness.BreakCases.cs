using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void BreakLeg()
  {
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
  }

  private void BreakHead(float dt)
  {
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
  }

  private void BreakBothLegs()
  {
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
  }

  private void BreakReset()
  {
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
  }

  private void BreakLegRule()
  {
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
  }

  private void BreakPlayerArm()
  {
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
  }

}