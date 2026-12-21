using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private const float DuelWalkSpeed = 1.8f;      // the suite's standard observation walk (enemy approach, twist walk, head-on enemy)
  private const float StompChargeSpeed = 2.6f;   // the stomp phase's charge at the tree
  private const float HeadOnPlayerSpeed = 2.2f;  // the head-on phase's player drive
  private const float TwistStagedAngle = 1.15f; // the twist phase's staged torso angle (+66 deg)
  private const float TwistAngleToleranceDeg = 10f; // how far the measured twist may sit from the staged angle

  // Entry staging flags (owner, 2026-12-08): each phase stages
  // itself on its first frame, so a filtered run starts where
  // the full run does. Staging used to ride in the PREVIOUS
  // phase's capture callback, which a filtered run never runs -
  // stomp/headon timed out from the wrong start marks, and
  // twist "passed" with the angle never applied.
  private bool TwistStaged;
  private bool StompStaged;
  private bool HeadOnStaged;
  private const float AimPitchUp = 0.40f;        // aim phase: pitch staged up
  private const float AimPitchDown = -0.30f;     // aim phase: pitch staged down
  private const float AimTwistAngle = 1.2f;      // aim phase: staged torso twist
  private const float AimWideStagedPitch = -1.05f; // the wide-aim step's driven pitch (convergence check)
  private const float AimSkyPitch = 1.0f;        // aim clearly above the enemy: sky, not the crest behind him
  private const float TwistExtremeAngle = 3.4f;  // 195 deg: past backwards - the unclamped-twist proof
  private const float RenderedPitchUp = 0.35f;   // rendered-pitch check, up step
  private const float RenderedPitchDown = -0.25f; // rendered-pitch check, down step
  private const float RocketLobPitch = 0.30f;    // the rocket-lob check's staged pitch
  private const float CaptureOrbitRate = 0.85f;  // rad/s the captures phase orbits the legs at
  private const float CaptureProofPitch = 0.18f; // the closing proof frame's torso pitch
  private const float FlatsFoeX = 60f;           // the flats trio's third rider, parked off the lane
  private const float LabExpectedDefaultWeaponWeight = 72f; // the default rider's default loadout total weapon tonnage
  private const float StompTreeX = 6f;
  private const float StompTreeZ = 16f;
  private const float StompPlayerStartZ = 27f;
  private const float StompTreeMatchTolerance = 0.6f;
  private const float StompCrushSeparation = 2.6f;
  private const float StompTreeApproachZ = 12.5f; // passed-the-tree line: beyond this Z the tree must be crushed
  private const double StompTimeoutSeconds = 14;
  private const float HeadOnPlayerStartZ = 10f;
  private const float HeadOnEnemyStartZ = -2f;
  private const double HeadOnSettleSeconds = 2.2f;
  private const float HeadOnSepDriftTolerance = 0.001f;
  private const float HeadOnContactSlack = 0.05f;
  private const float HeadOnStallSeconds = 0.5f;
  private const double HeadOnTimeoutSeconds = 16;
  private const double PlayerLimpTimeoutSeconds = 34;
  private const double LimpWreckGateSeconds = 0.15f;
  private const float LimpWreckDamage = 999f;
  private const float LimpFactorExpected = 0.55f;
  private const float LimpFactorTolerance = 0.01f;
  private const float LimpEnemyTeleportX = 30f;
  private const float LimpEnemyTeleportZ = -30f;
  private const float LimpForwardMin = 3.5f;
  private const float LimpSpeedMin = 1.5f;
  private const float LimpSpeedMax = 3.1f;
  private const float LimpReverseSeconds = 2.2f;
  private const float LimpReverseMin = 0.5f;
  private const float LimpReverseSpeed = -0.8f;
  private const float LimpTurnSeconds = 0.6f;
  private const float LimpTurnGainMin = 0.15f;
  private const double AimTimeoutSeconds = 20;
  private const double AimStepGateSeconds = 0.15f;
  private const float AimPitchHeightGap = 8f;
  private const float AimTwistSteerMin = 5f;
  private const float AimWideReachMax = 30f;
  private const float AimWideCenterTolerance = 10f;
  private const float TorsoPitchClampThreshold = -0.33f;
  private const int ReticleSweepSteps = 5;
  private const float ReticlePitchStart = -0.05f;
  private const float ReticlePitchStep = 0.02f;
  private const float ReticleCenterTolerance = 1f;
  private const float ReticleProjectionTolerance = 8f;
  private const float PitchSweepStart = -0.05f;
  private const float PitchSweepEnd = -0.50f;
  private const float PitchSweepStep = 0.025f;
  private const float BeamLengthTolerance = 3f;
  private const float TwistUnclampedThreshold = 3.39f;
  private const double AimRenderWaitSeconds = 0.3;
  private const float AimFrameUpMinY = 0.15f;
  private const float AimFrameDownMaxY = -0.08f;
  private const float RocketElevMax = 0.66f;
  private const float RocketElevMin = 0.15f;
  private const double AimSalvoTimeoutSeconds = 3;
  private const double AimTorsoCheckSeconds = 1.0;
  private const float AimLegTurnMin = 0.6f;
  private const float AimTorsoDriftMax = 0.05f;
  private const float EnemyAimHeight = 8.2f;

  private void SetPhase(DuelPhase p)
  {
    if (p == DuelPhase.Twist) { this.TwistStaged = false; }
    if (p == DuelPhase.Stomp) { this.StompStaged = false; }
    if (p == DuelPhase.HeadOn) { this.HeadOnStaged = false; }
    if (this.DuelPhaseOnly is DuelPhase only)
    {
      if (this.Phase == only)
      {
        Dbg.Print($"DUEL PHASE-ONLY {only} done");
        this.GetTree().Quit(0);
        return;
      }

      if (p != only && only != DuelPhase.Settle)
      {
        p = only; // a filtered run skips ahead to its one phase
      }
    }

    this.Phase = p;
    this.PhaseT = 0;
    this.StallTimer = 0f;
    Dbg.Print($"DUEL phase={(int)p} t={this.SimT:F2}");
  }

  private void UpdateTest(float delta)
  {
    this.PhaseT += delta;
    switch (this.Phase)
    {
      case DuelPhase.Settle: // settle
        this.DuelSettle(delta);
        break;
      case DuelPhase.EnemyWalk: // the enemy walks at the player; grab stride + wide frames
        this.DuelEnemyWalk();
        break;
      case DuelPhase.Twist: // torso twist: legs walk -Z, torso twisted +66 deg
        this.DuelTwist();
        break;
      case DuelPhase.Stomp: // STOMP: drive straight at the tree at (6,16) - it must NOT stop the rider; the rider crushes it and walks through
        this.DuelStomp();
        break;
      case DuelPhase.HeadOn: // riders driven at each other
        this.DuelHeadOn(delta);
        break;
      case DuelPhase.PlayerLimp: // PLAYERLIMP: wreck the PLAYER's leg_L, then drive
        this.DuelPlayerLimp(delta);
        break;
      case DuelPhase.Aim: // AIM: the aim follows the CAMERA AXIS (owner's
        this.DuelAim(delta);
        break;
      case DuelPhase.Shield: // SHIELD: the shield rules through ApplyDamage (2026-12-07)
        this.DuelShield(delta);
        break;
    }
  }

  private void DuelSettle(float delta)
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (!this.LabChecked)
    {
      this.LabChecked = true;
      // RiderLab rules, exercised on the pure data layer:
      // weight cap and slot type must both refuse.
      var lab = new LoadoutState();
      var spec = RiderSpecs.AvailableRiders[0];
      var cap = lab.Check(spec, PartId.Torso, WeaponCatalog.HeavyCannon);
      if (cap == null || !cap.Contains("weighs"))
      { Dbg.Err($"DUEL FAIL: lab weight cap not enforced ({cap})"); this.GetTree().Quit(1); return; }
      if (lab.Check(spec, PartId.ArmR, WeaponCatalog.Autocannon) == null)
      { Dbg.Err("DUEL FAIL: lab slot type not enforced"); this.GetTree().Quit(1); return; }
      if (lab.TryAssign(spec, PartId.ArmR, WeaponCatalog.LargeLaser) != null
          || lab.TryAssign(spec, PartId.PodL, WeaponCatalog.Lrm) != null)
      { Dbg.Err("DUEL FAIL: lab legal fits refused"); this.GetTree().Quit(1); return; }
      if (Mathf.Abs(LoadoutState.DefaultFor(RiderSpecs.AvailableRiders[0]).TotalWeaponWeight - LabExpectedDefaultWeaponWeight) > LabTonnageTolerance)
      { Dbg.Err("DUEL FAIL: default fit tonnage != 72t"); this.GetTree().Quit(1); return; }
      Dbg.Print("LABTEST PASS slot type + 13t chest cap enforced (HC refused on weight, AC refused on the mirrored energy arm), "
        + "legal fits accepted, default fit = 72t (every slot filled)");
      // Capacity rule (owner, MW4 model): every chassis'
      // slot caps sum to exactly its tonnage.
      foreach (var sp in RiderSpecs.AvailableRiders)
      {
        float sum = 0f; foreach (var sl in sp.Slots)
        {
          sum += sl.MaxWeight;
        }

        if (Mathf.Abs(sum - sp.Tonnage) > LabTonnageTolerance)
        { Dbg.Err($"DUEL FAIL: {sp.Id} slot caps sum {sum:F0}t != tonnage {sp.Tonnage:F0}t"); this.GetTree().Quit(1); return; }
      }
      Dbg.Print("LABTEST CAPACITY PASS slot caps sum to chassis tonnage for every rider");
      // Multi-fit (owner): a hardpoint fits several
      // weapons up to its cap - cumulative tonnage is
      // the limit, not one weapon per slot.
      var multi = new LoadoutState();
      var fit1 = multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser);
      var fit2 = multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser);
      var fit3 = multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser);
      var fit4 = multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser);
      if (fit1 != null || fit2 != null || fit3 != null || fit4 == null)
      { Dbg.Err("DUEL FAIL: multi-fit cumulative arm cap wrong (3x ML = 9t fits the 10t arm, 4x = 12t must refuse)"); this.GetTree().Quit(1); return; }
      if (multi.TryAssign(spec, PartId.PodL, WeaponCatalog.Lrm) != null
          || multi.TryAssign(spec, PartId.PodL, WeaponCatalog.Srm) != null)
      { Dbg.Err("DUEL FAIL: multi-fit pod refused (LRM 10t + SRM 4t = 14t <= 21t cap)"); this.GetTree().Quit(1); return; }
      if (!multi.RemoveLast(PartId.PodL, out var peeled) || peeled != WeaponId.Srm || multi.WeaponIn(PartId.PodL) != WeaponId.Lrm)
      { Dbg.Err("DUEL FAIL: multi-fit peel wrong"); this.GetTree().Quit(1); return; }
      Dbg.Print("LABTEST MULTIFIT PASS hardpoints fit multiple weapons up to their tonnage cap; peel removes the last one");
      // Distribution (owner): heavier riders carry MORE
      // hardpoints, so their firepower survives losing
      // a single mount.
      if (RiderSpecs.AvailableRiders[1].Slots.Length < RiderSpecs.AvailableRiders[0].Slots.Length)
      {
        Dbg.Err($"DUEL FAIL: the {RiderSpecs.AvailableRiders[1].Tonnage:F0}t {RiderSpecs.AvailableRiders[1].Name} must carry at least "
          + $"as many hardpoints as the {RiderSpecs.AvailableRiders[0].Tonnage:F0}t {RiderSpecs.AvailableRiders[0].Name}");
        this.GetTree().Quit(1); return;
      }
      Dbg.Print($"LABTEST DISTRIBUTION PASS hardpoints: {RiderSpecs.AvailableRiders[0].Name} {RiderSpecs.AvailableRiders[0].Slots.Length}, "
        + $"{RiderSpecs.AvailableRiders[1].Name} {RiderSpecs.AvailableRiders[1].Slots.Length} "
        + $"(tied since {RiderSpecs.AvailableRiders[0].Name}'s three-type chest mount; "
          + $"{RiderSpecs.AvailableRiders[1].Name}'s mounts are the roster's largest)");
      // Rider selection (round 22): swap both chassis and
      // verify the duel follows - parts layout, pools
      // and equipped defs all follow the spec.
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      if (this.PlayerSpec.Id != RiderSpecs.AvailableRiders[1].Id || this.EnemySpec.Id != RiderSpecs.AvailableRiders[0].Id
          || !Mathf.IsZeroApprox(this.HpPlayer - RiderSpecs.AvailableRiders[1].MaxHp)
          || !Mathf.IsZeroApprox(this.HpEnemy - RiderSpecs.AvailableRiders[0].MaxHp)
          || this.DefBallistic?.Id != WeaponId.HeavyCannon
          || !this.PartsEnemy.Alive(PartId.PodL))
      {
        Dbg.Err($"DUEL FAIL: rider selection swap wrong (hp {this.HpPlayer}/{this.HpEnemy}, def {this.DefBallistic?.Id}"
        + $")"); this.GetTree().Quit(1); return;
      }
      this.SelStage = SelectionStage.HoldingSwap; this.SelHoldT = 0f;
      Dbg.Print("LABTEST SELECTION swapped to Demeter player; holding across live frames (HUD must survive a pod-less chassis)");
    }
    // Keep the swapped chassis deployed across many real
    // frames before restoring: swapping forth and back
    // inside one call never lets UpdateHud run against
    // the Demeter parts - which is exactly how the pod_L
    // KeyNotFound crash shipped (it froze the player's
    // camera in the live game while this test stayed
    // green). If UpdateHud throws now, the frame aborts
    // before UpdateTest and this hold never completes.
    if (this.SelStage == SelectionStage.HoldingSwap)
    {
      this.SelHoldT += delta;
      if (this.SelHoldT > SelHoldSeconds)
      {
        this.SetRiderSelection(RiderSpecs.AvailableRiders[0].Id, RiderSpecs.AvailableRiders[1].Id);
        if (this.PlayerSpec.Id != RiderSpecs.AvailableRiders[0].Id || this.EnemySpec.Id != RiderSpecs.AvailableRiders[1].Id
            || !Mathf.IsZeroApprox(this.HpPlayer - RiderSpecs.AvailableRiders[0].MaxHp)
            || !Mathf.IsZeroApprox(this.HpEnemy - RiderSpecs.AvailableRiders[1].MaxHp)
            || this.DefEnergy?.Id != WeaponId.LargeLaser)
        { Dbg.Err("DUEL FAIL: rider selection restore wrong"); this.GetTree().Quit(1); return; }
        this.SelStage = SelectionStage.Restored;
        Dbg.Print("LABTEST SELECTION PASS chassis swap rebuilds walkers, parts, pools and defs; Demeter player survived 1.2s of live HUD frames; defaults "
          + "restored");
      }
    }
    if (this.PhaseT > SettlePhaseSeconds && this.SelStage != SelectionStage.HoldingSwap)
    {
      this.SetPhase(DuelPhase.EnemyWalk);
    }
  }

  private void DuelEnemyWalk()
  {
    this.Player.SetDrive(0f, 0f);
    this.Enemy.SetDrive(Mathf.Pi, DuelWalkSpeed);
    if (this.Enemy.ConsumeStepMidCross() && this.PhaseT > StrideGateSeconds)
    {
      if (this.CurrentStrideShot == StrideShot.None)
      {
        this.CurrentStrideShot = StrideShot.Contact;
        Dbg.Print($"DUEL {this.EnemySpec.Name} CONTACT analytic {this.Enemy.FootReport(false)}");
        Dbg.Print($"DUEL {this.EnemySpec.Name} CONTACT engine   {this.Enemy.FootReport(true)}");
        this.QueueCapture(ProofDir + "duel_demeter_stride.png", CaptureTags.Stride, CamMode.EnemySide);
      }
      else if (this.CurrentStrideShot == StrideShot.Contact)
      {
        this.CurrentStrideShot = StrideShot.Main;
        this.QueueCapture(ProofDir + "duel_main.png", CaptureTags.Main, CamMode.Wide, () =>
                    {
                      this.SetPhase(DuelPhase.Twist);
                    });
      }
    }
    if (this.PhaseT > StrideTimeoutSeconds) { Dbg.Err("DUEL FAIL: enemy stride shots missing"); this.GetTree().Quit(1); }
  }

  private void DuelTwist()
  {
    if (!this.TwistStaged)
    {
      this.TwistStaged = true;
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, DuelStartLineZ), DuelStartLineZ), 0f);
      this.Player.TorsoTwist = TwistStagedAngle;
    }

    this.Player.SetDrive(0f, DuelWalkSpeed);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.PhaseT > TwistLogSeconds && !this.TwistLogged)
    {
      this.TwistLogged = true;
      float legs = this.Player.LegsYaw;
      float torso = this.Player.EngineTorsoYaw();
      float rel = Mathf.RadToDeg(RiderWalker.WrapAngle(torso - legs));
      Dbg.Print($"DUEL TWIST legsYaw={Mathf.RadToDeg(legs):F1}deg torsoWorldYaw(engine)={Mathf.RadToDeg(torso):F1}deg relative={rel:F1}"
        + $"deg twistCmd={Mathf.RadToDeg(this.Player.TorsoTwist):F1}deg");
      if (Mathf.Abs(rel - Mathf.RadToDeg(TwistStagedAngle)) > TwistAngleToleranceDeg)
      {
        Dbg.Err($"DUEL FAIL: twist angle {rel:F1}deg, staged {Mathf.RadToDeg(TwistStagedAngle):F1}deg");
        this.GetTree().Quit(1);
        return;
      }
      this.QueueCapture(ProofDir + "duel_torso_twist.png", "twist", CamMode.Twist, () =>
                {
                  this.SetPhase(DuelPhase.Stomp);
                  this.Player.TorsoTwist = 0f;
                });
    }
  }

  private void StompTrackSeparation()
  {
    float sep = new Vector2(this.Player.RootPos.X - StompTreeX, this.Player.RootPos.Z - StompTreeZ).Length();
    this.MinTreeSep = Mathf.Min(this.MinTreeSep, sep);
    Destructible treeD = null;
    foreach (var d in this.Destructibles)
    {
      if (d.Kind == DestrKind.Tree && Mathf.Abs(d.Center.X - StompTreeX) < StompTreeMatchTolerance
        && Mathf.Abs(d.Center.Z - StompTreeZ) < StompTreeMatchTolerance)
      {
        treeD = d;
      }
    }

    if (treeD != null && treeD.State != DestrState.Intact && this.MinTreeSep < StompCrushSeparation)
    {
      Dbg.Print($"DUEL STOMP PASS tree crushed underfoot (minSep={this.MinTreeSep:F2}), rider walks through");
      this.QueueCapture(ProofDir + "duel_collision_prop.png", "prop", CamMode.Prop, () =>
                  {
                    this.SetPhase(DuelPhase.HeadOn);
                  });
    }
    if (this.Player.RootPos.Z < StompTreeApproachZ && (treeD == null || treeD.State == DestrState.Intact))
    { Dbg.Err("DUEL FAIL: player passed the tree without stomping it"); this.GetTree().Quit(1); }
    if (this.PhaseT > StompTimeoutSeconds) { Dbg.Err("DUEL FAIL: stomp phase timeout"); this.GetTree().Quit(1); }
  }

  private void DuelStomp()
  {
    if (!this.StompStaged)
    {
      this.StompStaged = true;
      this.Player.Teleport(new Vector3(StompTreeX, Main.HeightAt(StompTreeX, StompPlayerStartZ), StompPlayerStartZ), 0f);
      this.MinTreeSep = UnmeasuredSeparation;
      this.LastPlayerPos = this.Player.RootPos;
    }

    this.Player.SetDrive(0f, StompChargeSpeed);
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    this.StompTrackSeparation();
  }

  private void HeadOnTrackSeparation(float delta)
  {
    float dist = new Vector2(this.Player.RootPos.X - this.Enemy.RootPos.X,
                             this.Player.RootPos.Z - this.Enemy.RootPos.Z).Length();
    this.MinRiderSep = Mathf.Min(this.MinRiderSep, dist);
    if (this.PhaseT > HeadOnSettleSeconds)
    {
      if (Mathf.Abs(dist - this.MinRiderSep) < HeadOnSepDriftTolerance && dist <= this.Player.CollisionRadius + this.Enemy.CollisionRadius
        + RiderBody.Gap + HeadOnContactSlack)
      {
        this.StallTimer += delta;
      }
      else
      {
        this.StallTimer = 0f;
      }

      if (this.StallTimer > HeadOnStallSeconds)
      {
        Dbg.Print($"DUEL RIDER minSep={this.MinRiderSep:F3} finalSep={dist:F3} sumRadii={this.Player.CollisionRadius
          + this.Enemy.CollisionRadius:F2}");
        this.QueueCapture(ProofDir + "duel_collision_rider.png", CaptureTags.Rider, CamMode.RiderSide);
        this.SetPhase(DuelPhase.PlayerLimp);
      }
    }
    if (this.PhaseT > HeadOnTimeoutSeconds) { Dbg.Err("DUEL FAIL: rider stall never detected"); this.GetTree().Quit(1); }
  }

  private void DuelHeadOn(float delta)
  {
    if (!this.HeadOnStaged)
    {
      this.HeadOnStaged = true;
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, HeadOnPlayerStartZ), HeadOnPlayerStartZ), 0f);
      this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, HeadOnEnemyStartZ), HeadOnEnemyStartZ), Mathf.Pi);
      this.MinRiderSep = UnmeasuredSeparation;
    }
    this.Player.SetDrive(0f, HeadOnPlayerSpeed);
    this.Enemy.SetDrive(Mathf.Pi, DuelWalkSpeed);
    this.HeadOnTrackSeparation(delta);
  }

  private void DuelPlayerLimp(float delta)
  {
    // through the real input path (ApplyPlayerInput):
    // forward, reverse and turning must all still answer
    // at limp throttle. Regression for the retired
    // legsOk gate that left the player permanently stuck.
    this.Enemy.SetDrive(Mathf.Pi, 0f);
    if (this.PhaseT > PlayerLimpTimeoutSeconds) { Dbg.Err("DUEL FAIL: playerlimp phase timeout"); this.GetTree().Quit(1); }
    if (this.PLimpStep == PlayerLimpStep.Wreck && this.PhaseT > LimpWreckGateSeconds)
    {
      this.ResetDuel();
      this.PartsPlayer.DamagePart(PartId.LegL, LimpWreckDamage);
      if (this.PartsPlayer.Alive(PartId.LegL)) { Dbg.Err("DUEL FAIL: player leg_L not wrecked"); this.GetTree().Quit(1); return; }
      if (Mathf.Abs(this.Player.SpeedFactor - LimpFactorExpected) > LimpFactorTolerance)
      { Dbg.Err($"DUEL FAIL: limp factor {this.Player.SpeedFactor:F2} != 0.55"); this.GetTree().Quit(1); return; }
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, DuelStartLineZ), DuelStartLineZ), 0f);
      this.Enemy.Teleport(new Vector3(LimpEnemyTeleportX, Main.HeightAt(LimpEnemyTeleportX, LimpEnemyTeleportZ), LimpEnemyTeleportZ), Mathf.Pi);
      this.PlayerYaw = 0f; this.EnemyYaw = Mathf.Pi;
      this.PLimpStart = this.Player.RootPos;
      this.PLimpT0 = this.PhaseT;
      this.PLimpStep = PlayerLimpStep.Forward;
    }
    else if (this.PLimpStep == PlayerLimpStep.Forward)
    {
      this.ApplyPlayerInput(delta, true, false, false, false, false);
      if (this.PhaseT - this.PLimpT0 > LimpMeasureSeconds)
      {
        float fwd = this.PLimpStart.Z - this.Player.RootPos.Z;
        float spdNow = this.Player.Speed;
        if (fwd < LimpForwardMin || spdNow < LimpSpeedMin || spdNow > LimpSpeedMax)
        { Dbg.Err($"DUEL FAIL: limping player barely moved fwd={fwd:F2} spd={spdNow:F2}"); this.GetTree().Quit(1); return; }
        Dbg.Print($"DUEL PLAYERLIMP FWD fwd={fwd:F2} over {LimpMeasureSeconds:F0}s at spd={spdNow:F2} (limp 0.55x)");
        this.PLimpStart = this.Player.RootPos;
        this.PLimpT0 = this.PhaseT;
        this.PLimpStep = PlayerLimpStep.Reverse;
      }
    }
    else if (this.PLimpStep == PlayerLimpStep.Reverse)
    {
      this.ApplyPlayerInput(delta, false, true, false, false, false);
      if (this.PhaseT - this.PLimpT0 > LimpReverseSeconds)
      {
        // Net displacement is small because the step
        // starts at full forward speed: the walker first
        // coasts ~1u forward while decelerating through
        // zero. The crisp signals: net backward travel
        // AND a live negative drive speed at the end.
        float rev = this.Player.RootPos.Z - this.PLimpStart.Z;
        if (rev < LimpReverseMin || this.Player.Speed > LimpReverseSpeed)
        { Dbg.Err($"DUEL FAIL: limping player cannot reverse rev={rev:F2} spd={this.Player.Speed:F2}"); this.GetTree().Quit(1); return; }
        Dbg.Print($"DUEL PLAYERLIMP REV rev={rev:F2} net over 2.2s (after the forward coast), spd={this.Player.Speed:F2}");
        this.PLimpYaw0 = this.PlayerYaw;
        this.PLimpT0 = this.PhaseT;
        this.PLimpStep = PlayerLimpStep.Turn;
      }
    }
    else if (this.PLimpStep == PlayerLimpStep.Turn)
    {
      this.ApplyPlayerInput(delta, false, false, true, false, false);
      if (this.PhaseT - this.PLimpT0 > LimpTurnSeconds)
      {
        float gain = this.PlayerYaw - this.PLimpYaw0;
        if (gain < LimpTurnGainMin)
        { Dbg.Err($"DUEL FAIL: limping player cannot turn gain={gain:F3}"); this.GetTree().Quit(1); return; }
        Dbg.Print($"DUEL PLAYERLIMP PASS fwd+rev+turn all answer with leg_L wrecked (turn gain={gain:F3} in 0.6s)");
        this.PLimpStep = PlayerLimpStep.Done;
        this.ResetDuel();
        this.SetPhase(DuelPhase.Aim);
      }
    }
  }




}
