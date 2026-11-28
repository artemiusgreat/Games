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
    this._phase = p;
    this._phaseT = 0;
    this._stallTimer = 0f;
    Dbg.Print($"DUEL phase={(int)p} t={this._simT:F2}");
  }

  private void UpdateTest(float delta)
  {
    this._phaseT += delta;
    switch (this._phase)
    {
      case DuelPhase.Settle: // settle
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (!this._labChecked)
        {
          this._labChecked = true;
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
          if (this._playerSpec.Id != RiderSpecs.AvailableRiders[1].Id || this._enemySpec.Id != RiderSpecs.AvailableRiders[0].Id
              || !Mathf.IsZeroApprox(this._hpPlayer - RiderSpecs.AvailableRiders[1].MaxHp)
              || !Mathf.IsZeroApprox(this._hpEnemy - RiderSpecs.AvailableRiders[0].MaxHp)
              || this._defBallistic?.Id != WeaponId.HeavyCannon
              || !this._partsEnemy.Alive(PartId.PodL))
          { Dbg.Err($"DUEL FAIL: rider selection swap wrong (hp {this._hpPlayer}/{this._hpEnemy}, def {this._defBallistic?.Id}"
            + $")"); this.GetTree().Quit(1); return; }
          this._selStage = SelectionStage.HoldingSwap; this._selHoldT = 0f;
          Dbg.Print("LABTEST SELECTION swapped to Hector player; holding across live frames (HUD must survive a pod-less chassis)");
        }
        // Keep the swapped chassis deployed across many real
        // frames before restoring: swapping forth and back
        // inside one call never lets UpdateHud run against
        // the Hector parts - which is exactly how the pod_L
        // KeyNotFound crash shipped (it froze the player's
        // camera in the live game while this test stayed
        // green). If UpdateHud throws now, the frame aborts
        // before UpdateTest and this hold never completes.
        if (this._selStage == SelectionStage.HoldingSwap)
        {
          this._selHoldT += delta;
          if (this._selHoldT > SelHoldSeconds)
          {
            this.SetRiderSelection(RiderSpecs.AvailableRiders[0].Id, RiderSpecs.AvailableRiders[1].Id);
            if (this._playerSpec.Id != RiderSpecs.AvailableRiders[0].Id || this._enemySpec.Id != RiderSpecs.AvailableRiders[1].Id
                || !Mathf.IsZeroApprox(this._hpPlayer - RiderSpecs.AvailableRiders[0].MaxHp)
                || !Mathf.IsZeroApprox(this._hpEnemy - RiderSpecs.AvailableRiders[1].MaxHp)
                || this._defEnergy?.Id != WeaponId.LargeLaser)
            { Dbg.Err("DUEL FAIL: rider selection restore wrong"); this.GetTree().Quit(1); return; }
            this._selStage = SelectionStage.Restored;
            Dbg.Print("LABTEST SELECTION PASS chassis swap rebuilds walkers, parts, pools and defs; Hector player survived 1.2s of live HUD frames; defaults "
              + "restored");
          }
        }
        if (this._phaseT > SettlePhaseSeconds && this._selStage != SelectionStage.HoldingSwap)
        {
          this.SetPhase(DuelPhase.EnemyWalk);
        }

        break;
      case DuelPhase.EnemyWalk: // the enemy walks at the player; grab stride + wide frames
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, DuelWalkSpeed);
        if (this._enemy.ConsumeStepMidCross() && this._phaseT > StrideGateSeconds)
        {
          if (this._strideShot == StrideShot.None)
          {
            this._strideShot = StrideShot.Contact;
            Dbg.Print($"DUEL {this._enemySpec.Name} CONTACT analytic {this._enemy.FootReport(false)}");
            Dbg.Print($"DUEL {this._enemySpec.Name} CONTACT engine   {this._enemy.FootReport(true)}");
            this.QueueCapture(ProofDir + "duel_hector_stride.png", CaptureTags.Stride, CamMode.EnemySide);
          }
          else if (this._strideShot == StrideShot.Contact)
          {
            this._strideShot = StrideShot.Main;
            this.QueueCapture(ProofDir + "duel_main.png", CaptureTags.Main, CamMode.Wide, () =>
                        {
                          this.SetPhase(DuelPhase.Twist);
                          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, DuelStartLineZ), DuelStartLineZ), 0f);
                          this._player.TorsoTwist = TwistStagedAngle;
                        });
          }
        }
        if (this._phaseT > StrideTimeoutSeconds) { Dbg.Err("DUEL FAIL: enemy stride shots missing"); this.GetTree().Quit(1); }
        break;
      case DuelPhase.Twist: // torso twist: legs walk -Z, torso twisted +66 deg
        this._player.SetDrive(0f, DuelWalkSpeed);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._phaseT > TwistLogSeconds && !this._twistLogged)
        {
          this._twistLogged = true;
          float legs = this._player.LegsYaw;
          float torso = this._player.EngineTorsoYaw();
          float rel = Mathf.RadToDeg(RiderWalker.WrapAngle(torso - legs));
          Dbg.Print($"DUEL TWIST legsYaw={Mathf.RadToDeg(legs):F1}deg torsoWorldYaw(engine)={Mathf.RadToDeg(torso):F1}deg relative={rel:F1}"
            + $"deg twistCmd={Mathf.RadToDeg(this._player.TorsoTwist):F1}deg");
          this.QueueCapture(ProofDir + "duel_torso_twist.png", "twist", CamMode.Twist, () =>
                    {
                      this.SetPhase(DuelPhase.Stomp);
                      this._player.TorsoTwist = 0f;
                      this._player.Teleport(new Vector3(StompTreeX, Main.HeightAt(StompTreeX, StompPlayerStartZ), StompPlayerStartZ), 0f);
                      this._minTreeSep = UnmeasuredSeparation;
                      this._lastPlayerPos = this._player.RootPos;
                    });
        }
        break;
      case DuelPhase.Stomp: // STOMP: drive straight at the tree at (6,16) - it must NOT stop the rider; the rider crushes it and walks through
        this._player.SetDrive(0f, StompChargeSpeed);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        {
          float sep = new Vector2(this._player.RootPos.X - StompTreeX, this._player.RootPos.Z - StompTreeZ).Length();
          this._minTreeSep = Mathf.Min(this._minTreeSep, sep);
          Destructible treeD = null;
          foreach (var d in this._destructibles)
          {
            if (d.Kind == DestrKind.Tree && Mathf.Abs(d.Center.X - StompTreeX) < StompTreeMatchTolerance
              && Mathf.Abs(d.Center.Z - StompTreeZ) < StompTreeMatchTolerance)
            {
              treeD = d;
            }
          }

          if (treeD != null && treeD.State != DestrState.Intact && this._minTreeSep < StompCrushSeparation)
          {
            Dbg.Print($"DUEL STOMP PASS tree crushed underfoot (minSep={this._minTreeSep:F2}), rider walks through");
            this.QueueCapture(ProofDir + "duel_collision_prop.png", "prop", CamMode.Prop, () =>
                        {
                          this.SetPhase(DuelPhase.HeadOn);
                          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, HeadOnPlayerStartZ), HeadOnPlayerStartZ), 0f);
                          this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, HeadOnEnemyStartZ), HeadOnEnemyStartZ), Mathf.Pi);
                          this._minRiderSep = UnmeasuredSeparation;
                        });
          }
          if (this._player.RootPos.Z < StompTreeApproachZ && (treeD == null || treeD.State == DestrState.Intact))
          { Dbg.Err("DUEL FAIL: player passed the tree without stomping it"); this.GetTree().Quit(1); }
          if (this._phaseT > StompTimeoutSeconds) { Dbg.Err("DUEL FAIL: stomp phase timeout"); this.GetTree().Quit(1); }
        }
        break;
      case DuelPhase.HeadOn: // riders driven at each other
        this._player.SetDrive(0f, HeadOnPlayerSpeed);
        this._enemy.SetDrive(Mathf.Pi, DuelWalkSpeed);
        {
          float dist = new Vector2(this._player.RootPos.X - this._enemy.RootPos.X,
                                   this._player.RootPos.Z - this._enemy.RootPos.Z).Length();
          this._minRiderSep = Mathf.Min(this._minRiderSep, dist);
          if (this._phaseT > HeadOnSettleSeconds)
          {
            if (Mathf.Abs(dist - this._minRiderSep) < HeadOnSepDriftTolerance && dist <= this._player.CollisionRadius + this._enemy.CollisionRadius
              + RiderBody.Gap + HeadOnContactSlack)
            {
              this._stallTimer += delta;
            }
            else
            {
              this._stallTimer = 0f;
            }

            if (this._stallTimer > HeadOnStallSeconds)
            {
              Dbg.Print($"DUEL RIDER minSep={this._minRiderSep:F3} finalSep={dist:F3} sumRadii={this._player.CollisionRadius
                + this._enemy.CollisionRadius:F2}");
              this.QueueCapture(ProofDir + "duel_collision_rider.png", CaptureTags.Rider, CamMode.RiderSide);
              this.SetPhase(DuelPhase.PlayerLimp);
            }
          }
          if (this._phaseT > HeadOnTimeoutSeconds) { Dbg.Err("DUEL FAIL: rider stall never detected"); this.GetTree().Quit(1); }
        }
        break;
      case DuelPhase.PlayerLimp: // PLAYERLIMP: wreck the PLAYER's leg_L, then drive
                                 // through the real input path (ApplyPlayerInput):
                                 // forward, reverse and turning must all still answer
                                 // at limp throttle. Regression for the retired
                                 // legsOk gate that left the player permanently stuck.
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._phaseT > PlayerLimpTimeoutSeconds) { Dbg.Err("DUEL FAIL: playerlimp phase timeout"); this.GetTree().Quit(1); }
        if (this._pLimpStep == PlayerLimpStep.Wreck && this._phaseT > LimpWreckGateSeconds)
        {
          this.ResetDuel();
          this._partsPlayer.DamagePart(PartId.LegL, LimpWreckDamage);
          if (this._partsPlayer.Alive(PartId.LegL)) { Dbg.Err("DUEL FAIL: player leg_L not wrecked"); this.GetTree().Quit(1); break; }
          if (Mathf.Abs(this._player.SpeedFactor - LimpFactorExpected) > LimpFactorTolerance)
          { Dbg.Err($"DUEL FAIL: limp factor {this._player.SpeedFactor:F2} != 0.55"); this.GetTree().Quit(1); break; }
          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, DuelStartLineZ), DuelStartLineZ), 0f);
          this._enemy.Teleport(new Vector3(LimpEnemyTeleportX, Main.HeightAt(LimpEnemyTeleportX, LimpEnemyTeleportZ), LimpEnemyTeleportZ), Mathf.Pi);
          this._playerYaw = 0f; this._enemyYaw = Mathf.Pi;
          this._pLimpStart = this._player.RootPos;
          this._pLimpT0 = this._phaseT;
          this._pLimpStep = PlayerLimpStep.Forward;
        }
        else if (this._pLimpStep == PlayerLimpStep.Forward)
        {
          this.ApplyPlayerInput(delta, true, false, false, false, false);
          if (this._phaseT - this._pLimpT0 > LimpMeasureSeconds)
          {
            float fwd = this._pLimpStart.Z - this._player.RootPos.Z;
            float spdNow = this._player.Speed;
            if (fwd < LimpForwardMin || spdNow < LimpSpeedMin || spdNow > LimpSpeedMax)
            { Dbg.Err($"DUEL FAIL: limping player barely moved fwd={fwd:F2} spd={spdNow:F2}"); this.GetTree().Quit(1); break; }
            Dbg.Print($"DUEL PLAYERLIMP FWD fwd={fwd:F2} over {LimpMeasureSeconds:F0}s at spd={spdNow:F2} (limp 0.55x)");
            this._pLimpStart = this._player.RootPos;
            this._pLimpT0 = this._phaseT;
            this._pLimpStep = PlayerLimpStep.Reverse;
          }
        }
        else if (this._pLimpStep == PlayerLimpStep.Reverse)
        {
          this.ApplyPlayerInput(delta, false, true, false, false, false);
          if (this._phaseT - this._pLimpT0 > LimpReverseSeconds)
          {
            // Net displacement is small because the step
            // starts at full forward speed: the walker first
            // coasts ~1u forward while decelerating through
            // zero. The crisp signals: net backward travel
            // AND a live negative drive speed at the end.
            float rev = this._player.RootPos.Z - this._pLimpStart.Z;
            if (rev < LimpReverseMin || this._player.Speed > LimpReverseSpeed)
            { Dbg.Err($"DUEL FAIL: limping player cannot reverse rev={rev:F2} spd={this._player.Speed:F2}"); this.GetTree().Quit(1); break; }
            Dbg.Print($"DUEL PLAYERLIMP REV rev={rev:F2} net over 2.2s (after the forward coast), spd={this._player.Speed:F2}");
            this._pLimpYaw0 = this._playerYaw;
            this._pLimpT0 = this._phaseT;
            this._pLimpStep = PlayerLimpStep.Turn;
          }
        }
        else if (this._pLimpStep == PlayerLimpStep.Turn)
        {
          this.ApplyPlayerInput(delta, false, false, true, false, false);
          if (this._phaseT - this._pLimpT0 > LimpTurnSeconds)
          {
            float gain = this._playerYaw - this._pLimpYaw0;
            if (gain < LimpTurnGainMin)
            { Dbg.Err($"DUEL FAIL: limping player cannot turn gain={gain:F3}"); this.GetTree().Quit(1); break; }
            Dbg.Print($"DUEL PLAYERLIMP PASS fwd+rev+turn all answer with leg_L wrecked (turn gain={gain:F3} in 0.6s)");
            this._pLimpStep = PlayerLimpStep.Done;
            this.ResetDuel();
            this.SetPhase(DuelPhase.Aim);
          }
        }
        break;
      case DuelPhase.Aim: // AIM: the aim follows the CAMERA AXIS (owner's
                          // round-27 model): pitch and twist steer
                          // TorsoAimPoint, and the crosshair is the screen
                          // center the axis projects to.
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._phaseT > AimTimeoutSeconds) { Dbg.Err("DUEL FAIL: aim phase timeout"); this.GetTree().Quit(1); }
        if (this._aimStep == AimStep.InitialChecks && this._phaseT > AimStepGateSeconds)
        {
          this.ResetDuel();
          this._player.Teleport(TestMarkPlayer, 0f);
          this._enemy.Teleport(TestMarkEnemy, Mathf.Pi);
          this._playerYaw = 0f; this._enemyYaw = Mathf.Pi;
          this._playerVel = Vector3.Zero;
          this._prevPlayerRoot = this._player.RootPos;
          this._camMode = CamMode.Chase;
          // Project through the camera the capture will use:
          // run one camera update now, otherwise the reticle
          // measurements use last phase's camera pose.
          this.UpdateCamera(0f);
          this._player.TorsoTwist = 0f;
          this._player.TorsoPitch = AimPitchUp;
          var aimUp = this.TorsoAimPoint();
          this._player.TorsoPitch = AimPitchDown;
          var aimDown = this.TorsoAimPoint();
          if (aimUp.Y < aimDown.Y + AimPitchHeightGap)
          { Dbg.Err($"DUEL FAIL: torso pitch does not steer the aim (up Y={aimUp.Y:F1} down Y={aimDown.Y:F1})"); this.GetTree().Quit(1); break; }
          this._player.TorsoPitch = 0f;
          var aimC = this.TorsoAimPoint();
          this._player.TorsoTwist = AimTwistAngle;
          var aimT = this.TorsoAimPoint();
          float dxz = new Vector2(aimT.X - aimC.X, aimT.Z - aimC.Z).Length();
          if (dxz < AimTwistSteerMin)
          { Dbg.Err($"DUEL FAIL: torso twist does not steer the aim (dxz={dxz:F2})"); this.GetTree().Quit(1); break; }
          // WIDE AIM (round 13, round-27 form): the mouse
          // target is not bound by the torso clamp - with
          // AimPitchWide driven to -1.05 the convergence
          // must land on the ground right in front of the
          // feet, under the center crosshair (the aim
          // point rides the camera axis now, so it
          // projects to the center), while the torso's
          // own pitch stays clamped at -0.32.
          this._player.TorsoTwist = 0f;
          this._player.TorsoPitch = 0f;
          this._player.AimPitchWide = AimWideStagedPitch;
          this.UpdateCamera(0f); // a real frame runs the camera before the aim is read
          var aimWide = this.TorsoAimPoint();
          var scrW = this._cam.UnprojectPosition(aimWide);
          var vpW = this.GetViewport().GetVisibleRect().Size;
          if (this._aimTarget != Roles.Terrain || aimWide.DistanceTo(this._player.RootPos) > AimWideReachMax
            || scrW.DistanceTo(vpW * 0.5f) > AimWideCenterTolerance)
          { Dbg.Err($"DUEL FAIL: wide aim cannot reach the feet (target='{this._aimTarget}' dist={aimWide.DistanceTo(this._player.RootPos):F1} scr=({scrW.X:F0}"
            + $",{scrW.Y:F0}) center=({vpW.X * 0.5f:F0},{vpW.Y * 0.5f:F0})"); this.GetTree().Quit(1); break; }
          if (this._player.TorsoPitch < TorsoPitchClampThreshold)
          { Dbg.Err("DUEL FAIL: torso pitch escaped its clamp"); this.GetTree().Quit(1); break; }
          this._player.AimPitchWide = float.NaN;
          Dbg.Print($"DUEL WIDEAIM PASS free mouse pitch reaches the ground in front of the feet, on the crosshair "
            + $"(dist {aimWide.DistanceTo(this._player.RootPos):F1}u); torso pitch stays clamped");
          // Reticle TRUTH (round 27): at every pitch the
          // crosshair must BE the screen center, and the
          // convergence point (what the weapons converge
          // on) must project onto that same center - the
          // camera axis is the aim, so cursor and impact
          // can never disagree. (The round-8 contract,
          // restated for center-crosshair aiming.)
          this._player.TorsoTwist = 0f;
          var vpAim = this.GetViewport().GetVisibleRect().Size;
          var ctrAim = vpAim * 0.5f;
          for (int i = 0; i <= ReticleSweepSteps; i++)
          {
            this._player.TorsoPitch = ReticlePitchStart + i * ReticlePitchStep;
            this.UpdateCamera(0f);
            this._aimPoint = this.TorsoAimPoint();
            this.UpdateReticle();
            if (this._cross.ReticlePos.DistanceTo(ctrAim) > ReticleCenterTolerance)
            { Dbg.Err($"DUEL FAIL: crosshair is not at screen center (step {i}: got {this._cross.ReticlePos}, center {ctrAim}"
              + $")"); this._aimStep = AimStep.Failed; this.GetTree().Quit(1); break; }
            var proj = this._cam.UnprojectPosition(this._reticlePoint);
            if (proj.DistanceTo(ctrAim) > ReticleProjectionTolerance)
            { Dbg.Err($"DUEL FAIL: convergence point off the crosshair (step {i}: proj ({proj.X:F0},{proj.Y:F0}), center ({ctrAim.X:F0},{ctrAim.Y:F0}"
              + $"))"); this._aimStep = AimStep.Failed; this.GetTree().Quit(1); break; }
          }
          if (this._aimStep == AimStep.Failed)
          {
            break; // sweep failed above; Quit(1) already queued
          }
          // The synthesis contract, tested through the REAL
          // weapon: cursor low on the Hector => the laser
          // HITS him; cursor raised above him => it MISSES
          // (the guns fire along their own lines through
          // the cursor's point, so the pointer and the
          // shots agree).
          this._enemyDmgEvents = 0;
          this._cdLaser = 0f;
          // Round 27: hunt the pitch that puts the center
          // crosshair on the Hector, the way a player
          // does - the fixed -0.10 fixture belonged to
          // the old free-reticle geometry.
          bool onFoe = false;
          for (float tp = PitchSweepStart; tp >= PitchSweepEnd; tp -= PitchSweepStep)
          {
            this._player.TorsoPitch = tp;
            this.UpdateCamera(0f);
            this._aimPoint = this.TorsoAimPoint();
            if (this._aimTarget == Roles.Enemy) { onFoe = true; break; }
          }
          if (!onFoe)
          { Dbg.Err("DUEL FAIL: no pitch puts the crosshair on the Hector"); this.GetTree().Quit(1); break; }
          this.FireLaser(this._aimPoint);
          if (this._enemyDmgEvents < 1)
          { Dbg.Err("DUEL FAIL: cursor low on the Hector but the laser missed him"); this.GetTree().Quit(1); break; }
          int evAfterHit = this._enemyDmgEvents;
          this._cdLaser = 0f;
          // 1.0 rad, not the old 0.30: on the domed map
          // (round 25) the test pair stands on the center
          // hill, and the crest behind the Hector is higher
          // than his head - a 0.30 line to the crest point
          // legitimately clips his torso box on the way.
          // The phase's contract is "cursor clearly above
          // him => a miss", so the fixture aims clearly
          // above: sky, not crest.
          this._player.TorsoPitch = AimSkyPitch;
          this._aimPoint = this.TorsoAimPoint();
          this.FireLaser(this._aimPoint);
          if (this._enemyDmgEvents > evAfterHit)
          { Dbg.Err("DUEL FAIL: cursor above the Hector but a shot still hit him"); this.GetTree().Quit(1); break; }
          // Beam length on a miss (owner, 2026-11-25,
          // physical beams): the beam runs its gun's
          // full range along its own line, PAST the
          // cursor's point - the round-20 rule that it
          // stops at the cursor is retired.
          float beamLen = -1f;
          for (int i = this._fx.Count - 1; i >= 0; i--)
          {
            if (this._fx[i].Node is MeshInstance3D bmi && bmi.Mesh is BoxMesh bxm) { beamLen = bxm.Size.Z; break; }
          }

          float wantLen = this._gunsEnergy[this._gunsEnergy.Count - 1].Def.Range;
          if (beamLen < 0f || Mathf.Abs(beamLen - wantLen) > BeamLengthTolerance)
          { Dbg.Err($"DUEL FAIL: sky-shot beam runs {beamLen:F1}u but the firing gun's range is {wantLen:F1}u"); this.GetTree().Quit(1); break; }
          Dbg.Print($"DUEL BEAMEND PASS sky-shot beam runs its gun's full range ({beamLen:F1}u) past the cursor point");
          // Torso twist is UNCLAMPED (owner, 2026-10-29):
          // a 195° command must stick - the torso rotates
          // the full 360°, fully backward included.
          this._player.TorsoTwist = TwistExtremeAngle;
          if (this._player.TorsoTwist < TwistUnclampedThreshold)
          { Dbg.Err($"DUEL FAIL: torso twist {Mathf.RadToDeg(this._player.TorsoTwist):F0}"
            + $"deg was clamped (full 360 required)"); this._aimStep = AimStep.Failed; this.GetTree().Quit(1); break; }
          this._player.TorsoTwist = -TwistExtremeAngle;
          if (this._player.TorsoTwist > -TwistUnclampedThreshold)
          { Dbg.Err($"DUEL FAIL: torso twist {Mathf.RadToDeg(this._player.TorsoTwist):F0}"
            + $"deg was clamped (full 360 required)"); this._aimStep = AimStep.Failed; this.GetTree().Quit(1); break; }
          this._player.TorsoTwist = 0f;
          Dbg.Print($"DUEL AIM PASS pitch aimY {aimDown.Y:F1} -> {aimUp.Y:F1}, twist dxz={dxz:F1}"
            + $", crosshair IS the convergence point: laser hits low, misses high; twist unclamped (full 360)");
          // Rendered-pitch check next (steps 1-2): the AIM
          // math above is property-based; these read the
          // skeleton's actual facing after a StepWalker ran.
          this._player.TorsoTwist = 0f;
          this._player.TorsoPitch = RenderedPitchUp;
          this._aimT0 = this._phaseT;
          this._aimStep = AimStep.RenderedPitchUp;
        }
        else if (this._aimStep == AimStep.RenderedPitchUp && this._phaseT - this._aimT0 > AimRenderWaitSeconds)
        {
          var fUp = this._player.EngineTorsoFacing();
          if (fUp.Y < AimFrameUpMinY)
          { Dbg.Err($"DUEL FAIL: rendered torso does not pitch UP with +pitch (facingY={fUp.Y:F3})"); this.GetTree().Quit(1); break; }
          this._aimUpY = fUp.Y;
          this._player.TorsoPitch = RenderedPitchDown;
          this._aimT0 = this._phaseT;
          this._aimStep = AimStep.RenderedPitchDown;
        }
        else if (this._aimStep == AimStep.RenderedPitchDown && this._phaseT - this._aimT0 > AimRenderWaitSeconds)
        {
          var fDn = this._player.EngineTorsoFacing();
          if (fDn.Y > AimFrameDownMaxY)
          { Dbg.Err($"DUEL FAIL: rendered torso does not pitch DOWN with -pitch (facingY={fDn.Y:F3})"); this.GetTree().Quit(1); break; }
          Dbg.Print($"DUEL AIM RENDER PASS rendered torso follows the pitch: up facingY={this._aimUpY:F3}, down facingY={fDn.Y:F3}");
          // Rocket-lob check (round 7): pitch up at the sky
          // over the Hector and loose a salvo - the first
          // rocket's launch elevation must track the
          // pointer (bounded lob), not mortar vertically.
          this._player.TorsoTwist = 0f;
          this._player.TorsoPitch = RocketLobPitch;
          this._cdLrm = 0f;
          this._aimProj0 = this._shots.Count;
          this.FireLrmSalvo(this.TorsoAimPoint());
          this._aimT0 = this._phaseT;
          this._aimStep = AimStep.RocketLob;
        }
        else if (this._aimStep == AimStep.RocketLob)
        {
          if (this._shots.Count > this._aimProj0)
          {
            var pr = this._shots[this._shots.Count - 1];
            float elev = Mathf.Asin(Mathf.Clamp(pr.Vel.Y / Mathf.Max(pr.Vel.Length(), 0.01f), -1f, 1f));
            if (elev > RocketElevMax)
            { Dbg.Err($"DUEL FAIL: sky-aim rocket mortared at elevation {elev:F2} rad (pointer was 0.30)"); this.GetTree().Quit(1); break; }
            if (elev < RocketElevMin)
            { Dbg.Err($"DUEL FAIL: sky-aim rocket barely rose (elevation {elev:F2})"); this.GetTree().Quit(1); break; }
            Dbg.Print($"DUEL AIM ROCKET PASS sky-aim launch elevation={elev:F2} rad vs pointer 0.30 - the lob is bounded");
            // Torso-independence setup (round 7): anchor
            // the mouse bearing here, then spin the LEGS
            // for a second - the torso's world bearing
            // must not follow them.
            this._torsoWorldYaw = this._player.TorsoYawWorld;
            this._aimWorld0 = this._player.TorsoYawWorld;
            this._aimLegs0 = this._playerYaw;
            this._aimT0 = this._phaseT;
            this._aimStep = AimStep.TorsoIndependence;
          }
          else if (this._phaseT - this._aimT0 > AimSalvoTimeoutSeconds) { Dbg.Err("DUEL FAIL: sky-aim salvo never launched"); this.GetTree().Quit(1); }
        }
        else if (this._aimStep == AimStep.TorsoIndependence)
        {
          // Legs rotate at the A/D rate for ~1s while the
          // mouse bearing stays put: MaintainTorsoWorldYaw
          // (the live path's own method) must hold the
          // torso's world yaw steady throughout.
          this._playerYaw += CaptureOrbitRate * delta;
          this._player.SetDrive(this._playerYaw, 0f);
          this.MaintainTorsoWorldYaw();
          if (this._phaseT - this._aimT0 > AimTorsoCheckSeconds)
          {
            float legsTurned = this._playerYaw - this._aimLegs0;
            float torsoDrift = Mathf.Abs(RiderWalker.WrapAngle(this._player.TorsoYawWorld - this._aimWorld0));
            if (legsTurned < AimLegTurnMin)
            { Dbg.Err($"DUEL FAIL: torso-indep setup only turned the legs {legsTurned:F2} rad"); this.GetTree().Quit(1); break; }
            if (torsoDrift > AimTorsoDriftMax)
            { Dbg.Err($"DUEL FAIL: legs dragged the torso by {torsoDrift:F3} rad (mouse must own the bearing)"); this.GetTree().Quit(1); break; }
            Dbg.Print($"DUEL AIM TORSO-INDEP PASS legs turned {legsTurned:F2} rad under a fixed mouse bearing; torso drift {torsoDrift:F3} rad");
            // Restore the original facing for the proof
            // frame (the spin left the legs yawed away).
            this._playerYaw = this._aimLegs0;
            this._player.SetDrive(this._playerYaw, 0f);
            // Proof frame: torso pitched up - the reticle
            // sits on the true aim point above the Hector.
            this._player.TorsoTwist = 0f;
            this._player.TorsoPitch = CaptureProofPitch;
            this._aimPoint = this.TorsoAimPoint();
            this.UpdateReticle();
            this._aimStep = AimStep.ProofFrame;
            this.QueueCapture(ProofDir + "duel_aim.png", CaptureTags.Aim, CamMode.Chase, () =>
                        {
                          this.QueueCapture(ProofDir + "duel_collision_rider.png", CaptureTags.Rider, CamMode.RiderSide);
                          this.SetPhase(DuelPhase.Captures);
                        });
          }
        }
        break;
    }
  }


}