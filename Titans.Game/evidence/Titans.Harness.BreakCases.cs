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
    this.Player.SetDrive(0f, 0f);
    if (this.CurrentBStep == BreakStep.First)
    {
      this.Enemy.SetDrive(Mathf.Pi, 0f);
      if (this.BStepT > BSpeedStageSeconds)
      {
        this.SetBStep(BreakStep.Second);
      }
    }
    else if (this.CurrentBStep == BreakStep.Second)
    {
      this.Enemy.SetDrive(Mathf.Pi, BLegDriveSpeed);
      if (!this.BFlag1 && this.BStepT > BSpeedCaptureSeconds)
      {
        this.BFlag1 = true;
        this.BVec1 = this.Enemy.RootPos;
        this.BT0 = this.BPhaseT;
      }
      else if (this.BFlag1 && this.BStepT > BSpeedBaselineSeconds)
      {
        var d = new Vector2(this.Enemy.RootPos.X - this.BVec1.X, this.Enemy.RootPos.Z - this.BVec1.Z).Length();
        this.BV1 = d / this.BStepT;
        Dbg.Print($"BRKTEST BASESPEED demeter baseline={this.BV1:F2} u/s (cmd 2.2; unified clock - the walker now covers the full commanded speed)");
        if (this.BV1 < BBaselineSpeedMin)
        {
          this.BFail($"baseline speed implausible: {this.BV1:F2}");
        }

        this.SetBStep(BreakStep.Third);
      }
    }
    else if (this.CurrentBStep == BreakStep.Third)
    {
      this.Enemy.SetDrive(Mathf.Pi, 0f);
      if (this.BStepT > BSpeedBreakCheckSeconds)
      {
        this.CraftHit(this.Enemy, PartId.LegL, BLegHitDamage);
        this.CraftHit(this.Enemy, PartId.LegL, BLegHitDamage);
        this.CraftHit(this.Enemy, PartId.LegL, BLegHitDamage);
        if (this.PartsEnemy.Alive(PartId.LegL))
        {
          this.BFail("demeter leg_L alive after 90 damage");
        }

        if (!this.Enemy.LegDisabled(true))
        {
          this.BFail("walker leg_L not disabled");
        }

        var legPart = this.PartsEnemy.GetPart(PartId.LegL);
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

        if (this.Enemy.IsKnockedDown)
        {
          this.BFail("leg wreck felled the rider (retired fall rule)");
        }

        if (Mathf.Abs(this.Enemy.SpeedFactor - LimpFactorExpected) > LimpFactorTolerance)
        {
          this.BFail($"speed factor {this.Enemy.SpeedFactor:F2} != 0.55 (limp)");
        }

        Dbg.Print("BRKTEST LEGWRECK PASS leg_L destroyed but ATTACHED (wrecked), rider upright, limp factor 0.55");
        this.BSawWreckSwing = false;
        this.SetBStep(BreakStep.Fourth);
      }
    }
    else if (this.CurrentBStep == BreakStep.Fourth)
    {
      // Full drive on the wrecked leg: the rider must MOVE
      // (it limps, it is not immobile) at roughly the 0.55
      // limp factor of its measured baseline speed.
      this.Enemy.SetDrive(Mathf.Pi, BLegDriveSpeed);
      if (!this.Enemy.LegPlanted(true))
      {
        this.BSawWreckSwing = true;
      }

      if (this.BCount1 == 0 && this.BStepT > BLimpCount1Seconds)
      {
        this.BVec1 = this.Enemy.RootPos;
        this.BT0 = this.BPhaseT; // BStepT now measures the sample window
        this.BCount1 = 1;
      }
      else if (this.BCount1 == 1 && this.BStepT > BLimpCount2Seconds)
      {
        this.QueueCapture(ProofDir + "break_immobile.png", CaptureTags.BLimp, CamMode.BrkTarget);
        this.BCount1 = 2;
      }
      else if (this.BCount1 == 2 && this.BStepT > BLimpCount3Seconds)
      {
        var d = new Vector2(this.Enemy.RootPos.X - this.BVec1.X, this.Enemy.RootPos.Z - this.BVec1.Z).Length();
        float v2 = d / this.BStepT;
        float ratio = this.BV1 > BLimpBaselineMinSpeed ? v2 / this.BV1 : 0f;
        Dbg.Print($"BRKTEST LIMP demeter limpSpeed={v2:F2} baseline={this.BV1:F2} ratio={ratio:F2}");
        if (ratio < BLimpRatioMin || ratio > BLimpRatioMax) { this.BFail($"limp speed ratio {ratio:F2} (want ~0.55 of baseline)"); return; }
        if (!this.BSawWreckSwing) { this.BFail("wrecked leg never left the ground while limping - it must keep stepping, not drag"); return; }
        Dbg.Print("BRKTEST LIMP PASS wrecked leg -> rider keeps walking at ~55% speed, leg attached AND still stepping");
        this.SetBPhase(BreakPhase.BothLegs);
      }
    }
  }

  private void BreakHead(float dt)
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    // The angled head ray races a sub-decimetre margin at
    // the cylinder rim (see CraftRayHit); the margin rides
    // on the model's AABB-centred placement in
    // RiderWalker.Init, so a model whose AABB grows (e.g.
    // a baked pose change) can flip it without any code
    // change here.
    if (this.CurrentBStep == BreakStep.First)
    {
      this.CraftRayHit(this.Enemy, PartId.Head, BHeadHitDamage);
      this.CraftRayHit(this.Enemy, PartId.Head, BHeadHitDamage);
      if (this.PartsEnemy.Alive(PartId.Head))
      {
        this.BFail("demeter head alive after 50 damage");
      }

      float headPoolWant = this.EnemySpec.MaxHp - 2f * BHeadHitDamage;
      if (Mathf.Abs(this.HpEnemy - headPoolWant) > BTolerance)
      {
        this.BFail($"head->pool rule: enemyHp={this.HpEnemy:F1} (want {headPoolWant:F1} = {this.EnemySpec.MaxHp:F0} - {2f * BHeadHitDamage:F0})");
      }

      Dbg.Print($"BRKTEST HEADPOOL PASS head hits burned head HP and pool ({this.EnemySpec.MaxHp:F0} -> {headPoolWant:F0})");
      // Proof frame: the wrecked head must stay ON the
      // neck, charred and lolled in place (owner,
      // 2026-11-15: pieces sank/floated when the wreck
      // deformation pivoted on the model origin).
      this.QueueCapture(ProofDir + "break_demeter_head.png", CaptureTags.BHead, CamMode.BrkTarget);
      // Move the player to the Demeter's flank: desired twist ~1 rad.
      this.Player.Teleport(new Vector3(BHeadFlankX, Main.HeightAt(BHeadFlankX, BHeadFlankZ), BHeadFlankZ), 0f);
      this.SetBStep(BreakStep.Second);
    }
    else if (this.CurrentBStep == BreakStep.Second)
    {
      var toP = this.Player.RootPos - this.Enemy.RootPos;
      float yawTo = RiderWalker.YawOf(toP.Normalized());
      this.TrackEnemyTorso(dt, yawTo);
      float desired = Mathf.Abs(RiderWalker.WrapAngle(yawTo - this.EnemyYaw));
      if (this.BStepT > BHeadLagSeconds)
      {
        float twist = Mathf.Abs(this.Enemy.TorsoTwist);
        Dbg.Print($"BRKTEST HEADLAG desired={desired:F2} rad, twist after 0.5s={twist:F2} (lag cap 0.30 + eps)");
        if (desired < BHeadDesiredMin)
        {
          this.BFail($"flank geometry wrong: desired twist {desired:F2}");
        }

        if (twist > BHeadLagTwistMax)
        {
          this.BFail($"headless tracking did not lag: twist {twist:F2} in 0.5s");
        }

        this.SetBStep(BreakStep.Third);
      }
    }
    else if (this.CurrentBStep == BreakStep.Third)
    {
      var toP = this.Player.RootPos - this.Enemy.RootPos;
      float yawTo = RiderWalker.YawOf(toP.Normalized());
      this.TrackEnemyTorso(dt, yawTo);
      if (this.BStepT > BHeadCatchUpSeconds)
      {
        float err = Mathf.Abs(RiderWalker.WrapAngle(
            RiderWalker.WrapAngle(yawTo - this.EnemyYaw) - this.Enemy.TorsoTwist));
        if (err > BHeadCatchUpErrMax)
        {
          this.BFail($"headless tracking never caught up: err {err:F2}");
        }

        Dbg.Print($"BRKTEST HEADLAG PASS lag proven at 0.5s, caught up by 2.2s (err {err:F3})");
        this.CraftRayHit(this.Player, PartId.Head, BHeadHitDamage);
        this.CraftRayHit(this.Player, PartId.Head, BHeadHitDamage);
        if (this.PartsPlayer.Alive(PartId.Head)) { this.BFail("player head alive after 50 damage"); return; }
        this.BDragMax = 0f;
        this.SetBStep(BreakStep.Fourth);
      }
    }
    else if (this.CurrentBStep == BreakStep.Fourth)
    {
      // Owner (2026-11-15): no crosshair sway - with
      // the player's head gone the reticle must stay
      // exactly on screen centre.
      if (this.Cross.LastCentre.X > BCrossSetMinX)
      {
        float dev = (this.Cross.LastCentre - this.Cross.GetViewportRect().Size * 0.5f).Length();
        if (dev > this.BDragMax)
        {
          this.BDragMax = dev;
        }
      }
      if (this.BStepT > BHeadStillSeconds)
      {
        if (this.BDragMax > BReticleDevMax)
        {
          this.BFail($"reticle wandered {this.BDragMax:F1}px with the head gone (owner: no sway)");
        }

        Dbg.Print($"BRKTEST HEADSTILL PASS player head lost -> reticle stays centred (max dev {this.BDragMax:F2}px)");
        this.ResetDuel();
        this.BSetup(TestMarkPlayer, TestMarkEnemy);
        this.SetBPhase(BreakPhase.Reset);
      }
    }
  }

  private void BreakBothLegs()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.CurrentBStep == BreakStep.First)
    {
      this.CraftHit(this.Enemy, PartId.LegR, BLegHitDamage);
      this.CraftHit(this.Enemy, PartId.LegR, BLegHitDamage);
      this.CraftHit(this.Enemy, PartId.LegR, BLegHitDamage);
      if (this.EnemyDead)
      {
        this.BFail("demeter DIED from leg damage - legs never kill (owner)");
      }

      if (this.Enemy.Halted)
      {
        this.BFail("demeter walker halted by leg damage");
      }

      if (this.Banner.Visible)
      {
        this.BFail($"banner shown for a leg-wrecked rider: '{this.Banner.Text}'");
      }

      if (this.Enemy.IsKnockedDown)
      {
        this.BFail("both-legs wreck felled the rider");
      }

      var lr = this.PartsEnemy.GetPart(PartId.LegR);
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

      if (Mathf.Abs(this.Enemy.SpeedFactor - BCrawlFactorExpected) > BTolerance)
      {
        this.BFail($"speed factor {this.Enemy.SpeedFactor:F2} != 0.25 (crawl)");
      }

      if (this.HpEnemy <= 0f)
      {
        this.BFail("pool hp drained by leg hits");
      }

      Dbg.Print($"BRKTEST BOTHLEGS PASS both legs wrecked -> CRAWL 0.25x, rider alive (pool hp={this.HpEnemy:F0}), upright, legs attached");
      this.SetBStep(BreakStep.Second);
    }
    else if (this.CurrentBStep == BreakStep.Second && this.BStepT > BDisabledCaptureSeconds)
    {
      this.QueueCapture(ProofDir + "break_demeter_disabled.png", CaptureTags.BDisabled, CamMode.BrkTarget);
      this.SetBStep(BreakStep.Third);
    }
    else if (this.CurrentBStep == BreakStep.Third && this.PendingPath == null && !this.Capturing)
    {
      this.ResetDuel();
      this.BSetup(TestMarkPlayer, TestMarkEnemy);
      this.SetBPhase(BreakPhase.Head);
    }
  }

  private void BreakReset()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.CurrentBStep == BreakStep.First)
    {
      foreach (var p in this.PartsPlayer.AllParts)
      {
        if (p.Destroyed)
        {
          this.BFail($"player part {p.Id} still destroyed after reset");
        }
      }

      foreach (var p in this.PartsEnemy.AllParts)
      {
        if (p.Destroyed)
        {
          this.BFail($"demeter part {p.Id} still destroyed after reset");
        }
      }

      if (this.PartsPlayer.DebrisList.Count != 0 || this.PartsEnemy.DebrisList.Count != 0)
      {
        this.BFail("debris remains after reset");
      }

      if (Mathf.Abs(this.PartsPlayer.HpOf(PartId.PodL) - BPodFullHp) > BTolerance ||
                    Mathf.Abs(this.PartsEnemy.HpOf(PartId.LegL) - BLegFullHp) > BTolerance ||
                    Mathf.Abs(this.PartsEnemy.HpOf(PartId.Head) - BHeadFullHp) > BTolerance)
      {
        this.BFail("part HP not refilled after reset");
      }

      if (this.Enemy.LegDisabled(true) || this.Player.LegDisabled(false) ||
                    Mathf.Abs(this.Enemy.SpeedFactor - BFullSpeedFactor) > BTolerance)
      {
        this.BFail("walker leg state not cleared after reset");
      }

      var rec = this.PartsPlayer.GetPart(PartId.PodL).Meshes[0];
      if (rec.Detached || rec.Mi.Skin == null || !(rec.Mi.GetParent() is Skeleton3D))
      {
        this.BFail("pod_L mesh not rebound to the skeleton after reset");
      }

      Dbg.Print("BRKTEST RESTORE PASS parts alive, HP full, debris freed, meshes rebound, walker state cleared");
      this.SetBStep(BreakStep.Second);
      this.BCount1 = this.RocketsLaunched;
      this.FireLrmSalvo(this.EnemyAim());
    }
    else if (this.CurrentBStep == BreakStep.Second && this.BStepT > BResetSalvoSeconds)
    {
      int n = this.RocketsLaunched - this.BCount1;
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
    if (this.CurrentBStep == BreakStep.First)
    {
      this.ResetDuel();
      this.BSetup(TestMarkPlayer, TestMarkEnemy);
      // 36t of autocannon impacts - far past every retired
      // knockdown threshold. Legs intact.
      this.CraftHit(this.Enemy, PartId.Torso, BTorsoHitDamage);
      this.CraftHit(this.Enemy, PartId.Torso, BTorsoHitDamage);
      this.CraftHit(this.Enemy, PartId.Torso, BTorsoHitDamage);
      this.SetBStep(BreakStep.Second);
    }
    else if (this.CurrentBStep == BreakStep.Second && this.BStepT > BLegRuleSettleSeconds)
    {
      if (this.Enemy.IsKnockedDown)
      {
        this.BFail("weapon impacts toppled a rider (retired knockdown)");
      }

      Dbg.Print("KNOCKTEST NO-TOPPLE PASS 36t of impacts - the Demeter stands (no knockdown rule remains)");
      this.PartsEnemy.DamagePart(PartId.LegR, LimpWreckDamage);
      this.SetBStep(BreakStep.Third);
    }
    else if (this.CurrentBStep == BreakStep.Third && this.BStepT > BLegRuleWreckSeconds)
    {
      if (this.Enemy.IsKnockedDown || this.Enemy.FallAmount > BTolerance)
      { this.BFail("leg wreck felled the rider (retired fall rule)"); return; }
      var lr = this.PartsEnemy.GetPart(PartId.LegR);
      if (!lr.Wrecked) { this.BFail("leg_R not wrecked"); return; }
      foreach (var rec in lr.Meshes)
      {
        if (rec.Detached) { this.BFail("leg_R mesh DETACHED - legs never fall off"); return; }
      }

      if (Mathf.Abs(this.Enemy.SpeedFactor - LimpFactorExpected) > LimpFactorTolerance)
      { this.BFail($"speed factor {this.Enemy.SpeedFactor:F2} != 0.55 after leg wreck"); return; }
      Dbg.Print("LEGRULE PASS leg wrecked: attached + darkened, rider upright, limping at 0.55x");
      this.QueueCapture(ProofDir + "break_knockdown.png", CaptureTags.BrkKnock, CamMode.BrkTarget);
      this.ResetDuel();
      if (this.PartsEnemy.GetPart(PartId.LegR).Wrecked || !this.PartsEnemy.Alive(PartId.LegR))
      { this.BFail("reset did not un-wreck leg_R"); return; }
      if (Mathf.Abs(this.Enemy.SpeedFactor - BFullSpeedFactor) > BTolerance)
      { this.BFail("reset did not restore full speed"); return; }
      Dbg.Print("LEGRULE RESET PASS R reset un-wrecks the leg and restores speed");
      Dbg.Print("BRKTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void BreakPlayerArm()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.CurrentBStep == BreakStep.First)
    {
      // Arm-break gate (owner, 2026-11-12): at a
      // FULL pool, four 26-dmg arm hits must NOT
      // break the arm - damage caps at 1 HP left.
      this.HpPlayer = this.PlayerSpec.MaxHp;
      for (int i = 0; i < 4; i++)
      {
        this.CraftHit(this.Player, PartId.ArmL, BPodHitDamage);
      }

      if (!this.PartsPlayer.Alive(PartId.ArmL))
      {
        this.BFail("arm_L broke at full pool - gate not holding");
      }

      if (Mathf.Abs(this.PartsPlayer.HpOf(PartId.ArmL) - BArmGateHp) > BTolerance)
      {
        this.BFail($"arm_L hp after gated hits = {this.PartsPlayer.HpOf(PartId.ArmL):F1} (want exactly 1)");
      }

      Dbg.Print($"BRKTEST ARMGATE PASS arm capped at 1 HP while pool healthy (pool {this.HpPlayer:F0}/{this.PlayerSpec.MaxHp:F0})");
      this.SetBStep(BreakStep.Second);
    }
    else if (this.CurrentBStep == BreakStep.Second)
    {
      // Pool critical (19%): the gate lifts and
      // one more hit takes the arm off.
      this.HpPlayer = this.PlayerSpec.MaxHp * (PartRules.ArmBreakPoolFraction - BrkPoolStageMargin);
      this.CraftHit(this.Player, PartId.ArmL, BPodHitDamage);
      if (this.PartsPlayer.Alive(PartId.ArmL))
      {
        this.BFail("arm_L survived at 19% pool - gate did not lift");
      }

      if (this.PartsPlayer.DebrisOf(PartId.ArmL) == null)
      {
        this.BFail("arm_L debris missing after gated break");
      }

      Dbg.Print("BRKTEST ARMGATE-OPEN PASS arm breaks once the pool is critical");
      this.BCount1 = this.BeamsSpawned;
      this.LastDenied = DenyKind.None;
      this.FireLaser(this.EnemyAim());
      if (this.LastDenied != DenyKind.Laser)
      {
        this.BFail("laser not denied after arm_L loss");
      }

      if (this.BeamsSpawned != this.BCount1)
      {
        this.BFail("denied laser still spawned a beam");
      }

      Dbg.Print("BRKTEST LASERDENIED PASS arm_L lost -> laser denied, 0 beams");
      this.QueueCapture(ProofDir + "break_hud_destroyed.png", CaptureTags.BHud, CamMode.WpnHud);
      this.SetBStep(BreakStep.Third);
    }
    else if (this.CurrentBStep == BreakStep.Third && this.BStepT > BDenyCheckSeconds)
    {
      this.ResetDuel();
      this.BSetup(new Vector3(BLegPlayerX, Main.HeightAt(BLegPlayerX, BLegPlayerZ), BLegPlayerZ),
        new Vector3(0f, Main.HeightAt(0f, BLegEnemyZ), BLegEnemyZ));
      this.BDragMax = 0f;
      this.SetBPhase(BreakPhase.Leg);
    }
  }

}
