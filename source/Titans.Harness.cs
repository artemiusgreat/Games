using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  // ---------- test choreography ----------

  // Staging values shared by the probes (owner, 2026-11-25:
  // named constants, rounded per the rounding rule): the
  // speed staged walkers drive at, and the limp phase's
  // measurement window in seconds.
  private const float StagingDriveSpeed = 3f;
  private const float FlatsTrioPlayerZ = 85f; // the flats trio's player mark (was the boom probe's photo mark)
  private const string ProofDir = "res://proof/"; // every harness capture writes under here
  private const float LimpMeasureSeconds = 3f;

  // The calibrated duel marks the precision suites stage
  // on: the player at (0, 18) facing the enemy at (0, -12).
  private static Vector3 TestMarkPlayer => new(0f, Main.HeightAt(0f, 18f), 18f);
  private static Vector3 TestMarkEnemy => new(0f, Main.HeightAt(0f, -12f), -12f);

  // The flats trio several camera probes stage identically:
  // player (0, 85), enemy (0, -100), foe (60, -100), all
  // facing yaw 0 on the arena flats.
  private void StageFlatsTrio()
  {
    this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, FlatsTrioPlayerZ), FlatsTrioPlayerZ), 0f);
    this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ParkedEnemyZ), ParkedEnemyZ), 0f);
    this._foe.Walker.Teleport(new Vector3(FlatsFoeX, Main.HeightAt(FlatsFoeX, ParkedEnemyZ), ParkedEnemyZ), 0f);
  }

  // ---------- stand separation test (--stand-test) ----------
  // The owner's leak (2026-11-15): cycle riders in the open
  // lab (each cycle re-enters OpenLab), then deploy and
  // count the stands. Exactly one may exist in the lab and
  // none may survive into the game world.
  private bool _splatDump;
  private bool _slopeShot; // --slope-shot: staged close views of the center relief
  private int _slopeShotFrames; // --splat-dump: bake the terrain splat to proof/splat.png and quit
  private bool _standTest;
  private enum StandTestStage { FirstSwap, SecondSwap, Deploy, AfterDeploy }
  private const int StandFirstSwapFrame = 25;
  private const int StandSecondSwapFrame = 50;
  private const int StandDeployFrame = 75;
  private const int StandWorldBackFrame = 100;
  private StandTestStage _standTestStage;
  private int _standTestFrames;

  private int StandCount()
  {
    int n = 0;
    foreach (var ch in this.GetChildren())
    {
      if (ch.Name == "LabStand")
      {
        n++;
      }
    }

    return n;
  }

  private void UpdateSplatDump()
  {
    var simg = PhotoEnv.SplatImage();
    EnsureSaveDir(ProofDir + "splat.png");
    simg.SavePng(ProofDir + "splat.png");
    Dbg.Print($"SPLATDUMP saved {simg.GetWidth()}x{simg.GetHeight()}");
    this.GetTree().Quit(0);
  }

  private const int SlopeShotMinFrames = 4; // frames before the capture may fire
  private const int SlopeShotWallMs = 20000; // wall-ms gate (see below)
  private const int SlopeShotFiredFrames = -100000; // fire-once sentinel parked in the frame counter

  private void UpdateSlopeShot()
  {
    this._slopeShotFrames++;
    // Wall time, not a frame count: on the software
    // rasterizer the first frames cost ~19s each, so a
    // 40-frame gate outlives any sane timeout.
    if (this._slopeShotFrames < SlopeShotMinFrames || Time.GetTicksMsec() < SlopeShotWallMs)
    {
      return;
    }

    this._slopeShotFrames = SlopeShotFiredFrames; // fire once
    this.QueueCapture(ProofDir + "slope_vista.png", CaptureTags.SlopeVista, CamMode.SlopeVista, () =>
            this.QueueCapture(ProofDir + "slope_close.png", CaptureTags.SlopeClose, CamMode.SlopeClose));
  }

  private void UpdateStandTest()
  {
    this._standTestFrames++;
    switch (this._standTestStage)
    {
      case StandTestStage.FirstSwap:
        if (this._standTestFrames > StandFirstSwapFrame) { this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id,
          RiderSpecs.AvailableRiders[0].Id); this._standTestStage = StandTestStage.SecondSwap; }
        break;
      case StandTestStage.SecondSwap:
        if (this._standTestFrames > StandSecondSwapFrame) { this.SetRiderSelection(RiderSpecs.AvailableRiders[0].Id,
          RiderSpecs.AvailableRiders[1].Id); this._standTestStage = StandTestStage.Deploy; }
        break;
      case StandTestStage.Deploy:
        if (this._standTestFrames > StandDeployFrame)
        {
          int n = this.StandCount();
          Dbg.Print($"STANDTEST in-lab stands={n} (expect 1)");
          if (n != 1) { Dbg.Err("STANDTEST FAIL: stands stacked in the lab"); this.GetTree().Quit(1); return; }
          this._lab.OnStart?.Invoke();
          this._standTestStage = StandTestStage.AfterDeploy;
        }
        break;
      case StandTestStage.AfterDeploy:
        if (this._standTestFrames > StandWorldBackFrame)
        {
          int n = this.StandCount();
          bool worldBack = this._enemy != null && this._enemy.Visible;
          Dbg.Print($"STANDTEST after-deploy stands={n} (expect 0), enemy visible={worldBack}");
          if (n != 0 || !worldBack) { Dbg.Err("STANDTEST FAIL: stand leaked into the game world"); this.GetTree().Quit(1); return; }
          Dbg.Print("STANDTEST PASS one stand per lab session, none survives the deploy");
          this.GetTree().Quit(0);
        }
        break;
    }
  }

  private enum DuelPhase { Settle, EnemyWalk, Twist, Stomp, HeadOn, PlayerLimp, Aim, Captures }
  // Which stride capture the enemy-walk phase has taken
  // (owner, 2026-11-27: a counted state is an enum, not
  // a bare integer compared against literals).
  private enum StrideShot { None, Contact, Main }
  private enum SelectionStage { Idle, HoldingSwap, Restored }
  private enum PlayerLimpStep { Wreck, Forward, Reverse, Turn, Done }
  private enum AimStep { InitialChecks, RenderedPitchUp, RenderedPitchDown, RocketLob, TorsoIndependence, ProofFrame, Failed = 99 }

  // Duel gates, tolerances and staging (exact values).
  private const float LabTonnageTolerance = 0.01f;
  private const float SelHoldSeconds = 1.2f;
  private const double SettlePhaseSeconds = 1.6;
  private const double StrideGateSeconds = 0.6;
  private const double StrideTimeoutSeconds = 12;
  private const double TwistLogSeconds = 1.4;
  private const float UnmeasuredSeparation = 1e9f; // min-separation sentinel before any sample
  private const float DuelStartLineZ = 26f; // the +Z start line the twist and limp fixtures share
                                            // Duel-suite staging values (owner, 2026-11-27: a value
                                            // that drives a rider in a fixture is a constant, not a
                                            // literal at the call site).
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
          if (multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser) != null
              || multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser) != null
              || multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser) != null
              || multi.TryAssign(spec, PartId.ArmL, WeaponCatalog.MediumLaser) == null)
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
              || this._hpPlayer != RiderSpecs.AvailableRiders[1].MaxHp || this._hpEnemy != RiderSpecs.AvailableRiders[0].MaxHp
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
                || this._hpPlayer != RiderSpecs.AvailableRiders[0].MaxHp || this._hpEnemy != RiderSpecs.AvailableRiders[1].MaxHp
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

  private Vector3 EnemyAim() => this._enemy.RootPos + Vector3.Up * EnemyAimHeight;

  // ---------- LRM impact probe ----------
  // Owner report (2026-10-31): LRM rockets land LOWER than the
  // cursor when shooting from the hill. The salvo solve is
  // exact on paper, so measure the real impacts: four staged
  // geometries, full salvos at a stationary target's chest,
  // every impact logged against the aim point. Cases: flat
  // control, mesa edge, mesa setback, and a >75u long shot
  // (past the ConvergeMax solve cap).
  private enum LrmCase { NotStarted = -1, FlatControl, MesaEdge, MesaSetback, Long, HomingLocked, HomingControl, Acquisition }

  // LRM probe gates and staging (exact values).
  private const float InvulnerableHp = 100000f; // staging HP parked far above any salvo the probes trade
  private const float LrmSettleSeconds = 0.6f;
  private const float LrmAcquisitionSettleSeconds = 3.0f;
  private const float LrmCaseTimeoutSeconds = 14f;
  private const int LrmSurveySteps = 72;
  private const float LrmSurveyRingRadius = 110f;
  private const float LrmSurveyChestHeight = 7.6f;
  private const float LrmSurveyOriginHeight = 15f;
  private const float LrmSurveyCastRadius = 2.5f;
  private const float LrmTargetWalkSpeed = 3.5f;
  private static Vector3 LrmFlatPlayerPos => new(22f, Main.HeightAt(22f, 24f), 24f);
  private static Vector3 LrmFlatEnemyPos => new(22f, Main.HeightAt(22f, -16f), -16f);
  private static Vector3 LrmMesaPlayerPos => new(0f, Main.HeightAt(0f, 10f), 10f);
  private static Vector3 LrmMesaEdgeEnemyPos => new(0f, Main.HeightAt(0f, -58f), -58f);
  private static Vector3 LrmSetbackPlayerPos => new(0f, Main.HeightAt(0f, 2f), 2f);
  private static Vector3 LrmSetbackEnemyPos => new(0f, Main.HeightAt(0f, -46f), -46f);
  private static Vector3 LrmHomingEnemyPos => new(22f, Main.HeightAt(22f, -52f), -52f);
  private static Vector3 LrmAcquisitionPlayerPos => new(110f, Main.HeightAt(110f, 30f), 30f);
  private static Vector3 LrmAcquisitionEnemyPos => new(-95f, Main.HeightAt(-95f, -65f), -65f);
  private static Vector3 LrmLongEnemyPos => new(0f, Main.HeightAt(0f, -100f), -100f);
  private LrmCase _lrmCase = LrmCase.NotStarted;
  private bool _lrmFired;
  private int _lrmImpactBase;
  private double _lrmT;
  private int _lrmLaunched0;
  private Vector3 _lrmAim;

  private void UpdateLrmProbe(float dt)
  {
    this._lrmT += dt;
    if (this._lrmCase < LrmCase.FlatControl)
    {
      this._lrmCase = LrmCase.FlatControl;
      // AOT_HECTOR=1: run the same cases with a Hector
      // player - its pod_L is folded into the shoulder
      // mesh (no volumes of its own), the case that
      // salvoed into its own feet (owner, 2026-11-23).
      if (EnvVars.IsSet(EnvVars.Hector))
      { this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout(); }
      this.LrmStage(LrmCase.FlatControl);
      return;
    }
    if (this._lrmT < (this._lrmCase == LrmCase.Acquisition ? LrmAcquisitionSettleSeconds : LrmSettleSeconds))
    {
      return; // settle after teleport (case 6 waits longer: the chase camera needs real frames to swing behind the player before the aim is staged from it)
    }

    if (!this._lrmFired)
    {
      this._lrmFired = true;
      this._lrmImpactBase = this._lrmImpacts.Count; // return-fire impacts don't count
      this._lrmAim = this.EnemyAim();
      this._cdLrm = 0f;
      Dbg.Print($"LRMPROBE muzzleL={this.PodMuzzle(true)} muzzleR={this.PodMuzzle(false)} root={this._player.RootPos}");
      // Homing cases (owner, 2026-11-25): case 4 fires
      // with a lock on the enemy, case 5 without - in
      // both the enemy then walks sideways out of the
      // aim point, so only the locked salvo can hit.
      if (this._lrmCase == LrmCase.Acquisition)
      {
        // Acquisition case: the lock must come from
        // the REAL path - chase camera updated, torso
        // aimed at the enemy 226u away, AimLockWalker
        // asked. (Cases 4/5 hand the lock in, which is
        // how the 220u acquisition cap shipped
        // unnoticed in batch 22.)
        this._camMode = CamMode.Chase;
        // Survey first: this arena's plain undulates
        // +-15u and the mesa stands in the middle, so
        // most 226u chords have no line of sight at
        // all (measured: three fixed chords, three
        // honest TERRAIN blocks). Rotate the enemy
        // around the player on the 226u ring (clamped
        // inside the world bound) and keep the first
        // bearing where the far cast actually reaches
        // him - the same thing a player does when he
        // picks a target he can see. The two-pass aim
        // (aim from the rider, let the boom place the
        // camera, re-aim from the camera) is how live
        // play converges; AimDirWorld's heading is
        // the NEGATED HeadingVec, so the aiming yaw
        // is atan2 of the negated offset.
        // Survey ALL bearings and keep the LONGEST
        // clear cast that locks: the rim-side bearings
        // clamp short (a 122u clear one was found
        // first and proves nothing about the old cap).
        RiderWalker lk6 = null;
        float castT6 = 0f;
        Vector3 best6 = Vector3.Zero;
        for (int step = 0; step < LrmSurveySteps; step++)
        {
          // The enemy rides the bound RIM (r=110),
          // not a ring around the player: from a
          // rim-side player, ring points overshoot
          // the disc and radial clamping dragged
          // them along the rim, shortening every
          // chord (longest found: 205u). Rim bearings
          // reach the true antipode, ~220u away. The
          // step is 5 degrees: at 15 the best clear
          // cast measured 218.4u - the exact diameter
          // is mesa-blocked, and the line that clears
          // the shoulder past the 220u cap is narrow.
          float ang = step * BearingSweepStep;
          var ePos = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * LrmSurveyRingRadius;
          ePos.Y = Main.HeightAt(ePos.X, ePos.Z);
          this._enemy.Teleport(ePos, 0f);
          var chest6 = this._enemy.RootPos + Vector3.Up * LrmSurveyChestHeight;
          for (int pass = 0; pass < 2; pass++)
          {
            var origin6 = pass == 0 ? this._player.RootPos + Vector3.Up * LrmSurveyOriginHeight : this._cam.GlobalPosition;
            var from6 = chest6 - origin6;
            this._player.AimPitchWide = Mathf.Atan2(from6.Y, new Vector2(from6.X, from6.Z).Length());
            this._player.TorsoTwist = Mathf.Atan2(-from6.X, -from6.Z) - this._player.LegsYaw;
            this.UpdateCamera(0f);
          }
          this.TorsoAimPoint();
          var cast6 = this.AimRay(this._cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange, LrmSurveyCastRadius);
          if (cast6.Hit && cast6.Target == Roles.Enemy && cast6.T > castT6)
          {
            var lkTry = this.AimLockWalker();
            if (lkTry == this._enemy) { castT6 = cast6.T; best6 = ePos; lk6 = lkTry; }
            var lockName = lkTry == this._enemy ? "ENEMY" : lkTry == null ? "none" : "other";
            Dbg.Print($"LRMPROBE case=6 survey step={step} enemy={ePos} castT={cast6.T:F1} "
              + $"lock={lockName}");
          }
        }
        if (lk6 != this._enemy)
        { Dbg.Err("LRMPROBE FAIL acquisition: no clear sightline in the arena survey locked the enemy"); this.GetTree().Quit(1); return; }
        // The arena's longest clear cast measures
        // 218.4u (survey, 5-degree steps): the exact
        // diameter is mesa-blocked and the shoulder
        // lines cap just under the old 220u
        // ConvergenceRange, so this case proves
        // acquisition through the real path at the
        // longest sightline the arena offers. The far
        // branch's extra reach is the rangefinder's
        // own FarRange cast - the same AimRay call
        // TorsoAimPoint already runs at 1500u every
        // frame - so the untested delta is the range
        // argument, not new machinery.
        Dbg.Print($"LRMPROBE case=6 note: longest arena sightline castT={castT6:F1}u (old cap 220u)");
        // Re-stage the winning bearing and fire on it.
        this._enemy.Teleport(best6, 0f);
        this._lrmAim = this.EnemyAim();
        var chest6w = this._enemy.RootPos + Vector3.Up * LrmSurveyChestHeight;
        for (int pass = 0; pass < 2; pass++)
        {
          var origin6 = pass == 0 ? this._player.RootPos + Vector3.Up * LrmSurveyOriginHeight : this._cam.GlobalPosition;
          var from6 = chest6w - origin6;
          this._player.AimPitchWide = Mathf.Atan2(from6.Y, new Vector2(from6.X, from6.Z).Length());
          this._player.TorsoTwist = Mathf.Atan2(-from6.X, -from6.Z) - this._player.LegsYaw;
          this.UpdateCamera(0f);
        }
        this.TorsoAimPoint();
        lk6 = this.AimLockWalker();
        var lockName = lk6 == this._enemy ? "ENEMY" : lk6 == null ? "none" : "other";
        Dbg.Print($"LRMPROBE case=6 firing: enemy={best6} castT={castT6:F1} "
          + $"lock={lockName}");
        if (lk6 != this._enemy)
        { Dbg.Err("LRMPROBE FAIL acquisition: the lock did not take on the re-staged winning bearing"); this.GetTree().Quit(1); return; }
        this.FireLrmSalvo(this._lrmAim, lk6);
        return;
      }
      this.FireLrmSalvo(this._lrmAim, this._lrmCase == LrmCase.HomingLocked ? this._enemy : null);
      return;
    }
    if ((this._lrmCase == LrmCase.HomingLocked || this._lrmCase == LrmCase.HomingControl || this._lrmCase == LrmCase.Acquisition) && this._lrmFired)
    {
      // 3.5 u/s over the ~2.1 s flight = ~7.4u of drift:
      // far outside the stale point's capsule + splash
      // for the control, well inside what tracking must
      // correct for the locked salvo.
      var ep = this._enemy.RootPos + new Vector3(dt * LrmTargetWalkSpeed, 0f, 0f);
      ep.Y = Main.HeightAt(ep.X, ep.Z);
      this._enemy.Teleport(ep, 0f);
    }
    int launched = this._rocketsLaunched - this._lrmLaunched0;
    int mine = this._lrmImpacts.Count - this._lrmImpactBase;
    // The queue must be EMPTY too: an early impact (a
    // rocket clipping the slope in its first steps) used
    // to complete the case at launched=1 while 15 rockets
    // were still queued, and they spilled into the next
    // case's counts (seen 2026-11-25, case 2 -> 3).
    if ((mine >= launched && launched > 0 && this._lrmQueue.Count == 0) || this._lrmT > LrmCaseTimeoutSeconds)
    {
      int onTarget = 0, onTerrain = 0, other = 0;
      float horiz = 0f, vert = 0f;
      for (int ix = this._lrmImpactBase; ix < this._lrmImpacts.Count; ix++)
      {
        var (target, point) = this._lrmImpacts[ix];
        if (target == Roles.Enemy)
        {
          onTarget++;
        }
        else if (target == Roles.Terrain)
        {
          onTerrain++;
          horiz += new Vector2(point.X - this._lrmAim.X, point.Z - this._lrmAim.Z).Length();
          vert += this._lrmAim.Y - point.Y;
        }
        else
        {
          other++;
        }
      }
      Dbg.Print($"LRMPROBE case={(int)this._lrmCase} launched={launched} impacts={mine} enemy={onTarget} terrain={onTerrain} other={other}" +
          (onTerrain > 0 ? $" terrainHitsMeanShort={horiz / onTerrain:F1}u meanBelowAim={vert / onTerrain:F1}u" : "") +
          $" aim={this._lrmAim} playerPos={this._player.RootPos} enemyPos={this._enemy.RootPos}");
      if (this._lrmCase == LrmCase.HomingLocked && onTarget < launched / 2)
      { Dbg.Err($"LRMPROBE FAIL homing: locked salvo hit the moved enemy only {onTarget}/{launched}"); this.GetTree().Quit(1); return; }
      if (this._lrmCase == LrmCase.HomingControl && onTarget > 0)
      { Dbg.Err($"LRMPROBE FAIL homing control: UNLOCKED salvo hit the moved enemy {onTarget}"
        + $"x - the aim point was stale, so any hit means the control is broken"); this.GetTree().Quit(1); return; }
      if (this._lrmCase == LrmCase.Acquisition && onTarget < launched / 2)
      { Dbg.Err($"LRMPROBE FAIL acquisition-homing: reticle-acquired salvo hit the moved enemy only {onTarget}/{launched}"); this.GetTree().Quit(1); return; }
      this._lrmCase++;
      if (this._lrmCase > LrmCase.Acquisition) { Dbg.Print("LRMPROBE DONE"); this.GetTree().Quit(0); return; }
      this.LrmStage(this._lrmCase);
    }
  }

  private void LrmStage(LrmCase c)
  {
    this._lrmT = 0f;
    this._lrmFired = false;
    this._lrmQueue.Clear(); // a staged case never inherits a previous salvo's tail
    this._lrmImpacts.Clear();
    this._lrmLaunched0 = this._rocketsLaunched;
    (Vector3 pp, Vector3 ep) = c switch
    {
      LrmCase.FlatControl => (LrmFlatPlayerPos, LrmFlatEnemyPos),   // flat control, 40u
      LrmCase.MesaEdge => (LrmMesaPlayerPos, LrmMesaEdgeEnemyPos),      // mesa edge -> foot, 68u
      LrmCase.MesaSetback => (LrmSetbackPlayerPos, LrmSetbackEnemyPos),        // mesa setback -> slope foot, 48u
      LrmCase.HomingLocked => (LrmFlatPlayerPos, LrmHomingEnemyPos),  // homing: locked, target walks off (76u, flat line east of the mesa)
      LrmCase.HomingControl => (LrmFlatPlayerPos, LrmHomingEnemyPos),  // homing control: unlocked, same walk
      LrmCase.Acquisition => (LrmAcquisitionPlayerPos, LrmAcquisitionEnemyPos),
        // acquisition: lock via the REAL reticle path at 226u (past the old 220u cap; the arena's 115u world bound forbids a longer chord), target walks off
      _ => (LrmMesaPlayerPos, LrmLongEnemyPos),    // long, 110u (past the 75u solve cap)
    };
    this._player.Teleport(pp, Mathf.Pi);
    this._enemy.Teleport(ep, 0f);
    this._hpPlayer = InvulnerableHp; // the target shoots back (shared combat step) - keep the shooter whole
    this._partsPlayer.RestoreAll(); // and the pods intact, so every case fires a full salvo
                                    // The target must be whole too (found 2026-11-25):
                                    // cases 0-3 deal ~400 damage, so by the homing cases
                                    // he was DEAD - and a lock correctly refuses to track
                                    // a corpse, which read as homing not working.
    this._hpEnemy = InvulnerableHp; this._enemyDead = false;
    this._partsEnemy.RestoreAll();
    Dbg.Print($"LRMPROBE stage case={(int)c} player={pp} enemy={ep}");
  }





  // ---------- Friendly-fire aim probe ----------
  // Owner (2026-11-23): with a teammate close BEHIND him,
  // missiles fired the opposite way still hit the teammate.
  // Suspect: TorsoAimPoint's convergence cast excludes only
  // the player, so a teammate standing in the camera's line
  // becomes the aim surface - the reticle point lands on his
  // back, behind the pods, and the salvo solves backward
  // onto him. Stage exactly that: teammate 8u behind the
  // player on the camera axis, enemy 120u ahead; aim at the
  // enemy, fire the salvo, watch both riders' HP.
  private enum FfPhase { Stage, ConstructLine, ResolveBehind, AimAndFireBehind, AimAndFireFront, ResolveFront }
  private const float FfStageSeconds = 1.2f;
  private const float FfAimTimeoutSeconds = 2.5f;
  private const float FfResolveSeconds = 7f;
  private const float FfHpTolerance = 0.01f;
  private const float FfEnemyAheadZ = -120f;
  private const float FfMateBehindZ = 8f;
  private const float FfMateFrontZ = -25f;
  private const float FfLineEnemyDistance = 170f;
  private const float FfMechanismCastRange = 60f;
  private const float FfMateChestHeight = 7f;
  private const float FfAimHeight = 7.6f;
  private const float FfCameraBack = 26f;
  private const float FfCameraUp = 9.5f;
  private const float FfFrontEnemyDistance = 55f;
  private const float FfFrontLineDistance = 110f;
  private FfPhase _ffPhase;
  private double _ffT;
  private Ally _ffMate;
  private float _ffMateHp0, _ffEnemyHp0;
  private bool _ffCase1;

  private void UpdateFfProbe(float dt)
  {
    this._ffT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._ffPhase == FfPhase.Stage && this._ffT > FfStageSeconds)
    {
      this._camMode = CamMode.Chase;
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this._player.Teleport(home, 0f);
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      var eSpot = home + new Vector3(0f, 0f, FfEnemyAheadZ); eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this._enemy.Teleport(eSpot, Mathf.Pi);
      var mSpot = home + new Vector3(0f, 0f, FfMateBehindZ); mSpot.Y = Main.HeightAt(mSpot.X, mSpot.Z);
      this._ffMate = this.MakeAlly(TeamRoster.Make(RiderSpecs.ById(RiderId.Hector)), Roles.AllyPrefix + "FF", 50, 0, mSpot, 0f, "FFMate");
      this._ffMate.Hp = InvulnerableHp;
      this._allies.Add(this._ffMate);
      this.RefreshHitCaps(); // a hand-made ally needs its hit capsule registered, like the roster-built ones
      this._ffMateHp0 = this._ffMate.Hp; this._ffEnemyHp0 = this._hpEnemy;
      this._ffPhase = FfPhase.ConstructLine; this._ffT = 0f;
    }
    else if (this._ffPhase == FfPhase.ConstructLine)
    {
      // Construct the live-play geometry exactly: the
      // enemy stands on the camera->mate line, beyond
      // the mate, so aiming at the enemy means looking
      // THROUGH the teammate's chest. (Free placement
      // missed twice: the boom holds the camera ~18u up,
      // and a shallow ray to a far target passes over a
      // same-height rider's head - the bug needs the
      // steeper lines of real fights and slopes.)
      var camPos = this._cam.GlobalPosition;
      var mateChest = this._ffMate.Walker.RootPos + Vector3.Up * FfMateChestHeight;
      var dirM = (mateChest - camPos).Normalized();
      var eSpot = camPos + dirM * FfLineEnemyDistance;
      eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this._enemy.Teleport(eSpot, Mathf.Pi);
      var mech = this._hit.Ray(camPos, dirM, FfMechanismCastRange, Roles.Player);
      Dbg.Print($"FFPROBE mechanism cast through mate chest: target='{mech.Target}' (mate role '{this._ffMate.Role}')");
      this._ffPhase = FfPhase.AimAndFireBehind; this._ffT = 0f;
    }
    else if (this._ffPhase == FfPhase.AimAndFireBehind)
    {
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * FfAimHeight);
      // The harness camera parks ~18u over the player -
      // higher than the live chase boom - and from up
      // there the aim ray sails over a standing rider's
      // head. Put the camera where the boom puts it in
      // play (26u behind the torso heading, ~9.5u up)
      // before asking for the aim point.
      var hd = this.AimDirWorld(); hd.Y = 0f; hd = hd.Normalized();
      this._cam.GlobalPosition = this._player.RootPos - hd * FfCameraBack + Vector3.Up * FfCameraUp;
      // The enemy stands on THIS camera's line through
      // the mate's chest, 55u out - in clear view past
      // him. (The far placement from the parked harness
      // camera ended behind a crest from here.)
      var mateChest = this._ffMate.Walker.RootPos + Vector3.Up * FfMateChestHeight;
      var dirM = (mateChest - this._cam.GlobalPosition).Normalized();
      var eSpot = this._cam.GlobalPosition + dirM * FfFrontEnemyDistance;
      eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this._enemy.Teleport(eSpot, Mathf.Pi);
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * FfAimHeight);
      var aim = this.TorsoAimPoint();
      if (this._aimTarget == Roles.Enemy || this._ffT > FfAimTimeoutSeconds)
      {
        Dbg.Print($"FFPROBE aim: target='{this._aimTarget}' reticle={aim} player={this._player.RootPos} mate={this._ffMate.Walker.RootPos}"
          + $" cam={this._cam.GlobalPosition}");
        this.FireSalvoVolley(aim, this._podGunsL, this._podGunsR);
        this._ffPhase = FfPhase.ResolveBehind; this._ffT = 0f;
      }
    }
    else if (this._ffPhase == FfPhase.ResolveBehind && this._ffT > FfResolveSeconds)
    {
      bool mateSafe = this._ffMate.Hp >= this._ffMateHp0 - FfHpTolerance;
      bool enemyHit = this._hpEnemy < this._ffEnemyHp0 - FfHpTolerance;
      Dbg.Print($"FFPROBE mate {this._ffMateHp0:F0} -> {this._ffMate.Hp:F0}; enemy {this._ffEnemyHp0:F0} -> {this._hpEnemy:F0}");
      Dbg.Print(mateSafe && enemyHit ? "FFPROBE PASS" : "FFPROBE FAIL");
      this._ffCase1 = mateSafe && enemyHit;
      // Case 2 (owner's follow-up, same day): the mate in
      // FRONT, in the line of fire - now he must BLOCK:
      // the salvo stops on him and the enemy stays clean.
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this._player.Teleport(home, 0f);
      var mSpot = home + new Vector3(0f, 0f, FfMateFrontZ); mSpot.Y = Main.HeightAt(mSpot.X, mSpot.Z);
      this._ffMate.Walker.Teleport(mSpot, 0f);
      this._ffMate.Hp = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      this._ffMateHp0 = this._ffMate.Hp; this._ffEnemyHp0 = this._hpEnemy;
      this._ffPhase = FfPhase.AimAndFireFront; this._ffT = 0f;
    }
    else if (this._ffPhase == FfPhase.AimAndFireFront)
    {
      var hd = this.AimDirWorld(); hd.Y = 0f; hd = hd.Normalized();
      this._cam.GlobalPosition = this._player.RootPos - hd * FfCameraBack + Vector3.Up * FfCameraUp;
      var mateChest = this._ffMate.Walker.RootPos + Vector3.Up * FfMateChestHeight;
      var dirM = (mateChest - this._cam.GlobalPosition).Normalized();
      var eSpot = this._cam.GlobalPosition + dirM * FfFrontLineDistance;
      eSpot.Y = Main.HeightAt(eSpot.X, eSpot.Z);
      this._enemy.Teleport(eSpot, Mathf.Pi);
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * FfAimHeight);
      var aim = this.TorsoAimPoint();
      if (this._aimTarget == this._ffMate.Role || this._ffT > FfAimTimeoutSeconds)
      {
        Dbg.Print($"FFPROBE2 aim: target='{this._aimTarget}' (mate role '{this._ffMate.Role}') reticle={aim} player={this._player.RootPos}"
          + $" mate={this._ffMate.Walker.RootPos}");
        this.FireSalvoVolley(aim, this._podGunsL, this._podGunsR);
        this._ffPhase = FfPhase.ResolveFront; this._ffT = 0f;
      }
    }
    else if (this._ffPhase == FfPhase.ResolveFront && this._ffT > FfResolveSeconds)
    {
      bool mateHit = this._ffMate.Hp < this._ffMateHp0 - FfHpTolerance;
      bool enemyClean = this._hpEnemy >= this._ffEnemyHp0 - FfHpTolerance;
      Dbg.Print($"FFPROBE2 mate {this._ffMateHp0:F0} -> {this._ffMate.Hp:F0}; enemy {this._ffEnemyHp0:F0} -> {this._hpEnemy:F0}");
      Dbg.Print(mateHit && enemyClean ? "FFPROBE2 PASS" : "FFPROBE2 FAIL");
      this.GetTree().Quit(this._ffCase1 && mateHit && enemyClean ? 0 : 1);
    }
  }

  // ---------- Bone probe ----------
  // Owner (2026-11-25, Prometheus screenshot): on the
  // centre-line build a laser still appeared to cross the
  // hill and the impact sat off the reticle vertical. The
  // centre line's origin is the rider's TORSO BONE - if a
  // rig parks that bone off the body's centre axis, the
  // "centre" line is off-centre for that rider only (the
  // hill probe's default rider measures clean). This probe swaps
  // every chassis into the player seat and prints the
  // torso bone's offset in rider-local space (lateral /
  // forward / height above the root), plus each fitted
  // energy muzzle's lateral offset for scale.
  private double _boneT;
  private const float BoneSettleSeconds = 0.6f;
  private int _boneIdx = -1;
  private void UpdateBoneProbe(float dt)
  {
    this._boneT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._boneT < BoneSettleSeconds)
    {
      return;
    }

    this._boneT = 0f;
    this._boneIdx++;
    if (this._boneIdx >= RiderSpecs.AvailableRiders.Length)
    {
      Dbg.Print("BONEPROBE DONE");
      this.GetTree().Quit(0);
      return;
    }
    var spec = RiderSpecs.AvailableRiders[this._boneIdx];
    this.SetRiderSelection(spec.Id, RiderSpecs.AvailableRiders[0].Id);
    // Bone census (owner, 2026-11-25): logic names bones
    // generically (Bones constants) - EVERY rider must
    // define every one of them, or the generic code is
    // silently rider-specific. A missing bone fails here.
    foreach (var bn in Bones.All)
    {
      if (!this._player.HasBone(bn))
      { Dbg.Err($"BONEPROBE FAIL: {spec.Id} is missing bone {bn} - the shared-armature contract is broken"); this.GetTree().Quit(1); return; }
    }

    var root = this._player.RootPos;
    var h = RiderWalker.HeadingVec(this._player.LegsYaw);
    var right = new Vector3(-h.Z, 0f, h.X);
    var off = this._player.BoneWorldPos(Bones.Torso) - root;
    string muzzles = "";
    foreach (var g in this._gunsEnergy)
    {
      var mo = this.MuzzleForSlot(g.Slot, false) - root;
      muzzles += $" {g.Slot}:lat{mo.Dot(right):F2}";
    }
    Dbg.Print($"BONEPROBE {spec.Id}: torso local lat={off.Dot(right):F2} fwd={off.Dot(h):F2} h={off.Y:F2} | energy muzzles:{muzzles}");
  }

  // ---------- Bindings probe ----------
  // Owner (2026-11-23): the TAB family and the re-mapped
  // orders. Synthetic key events go through the REAL _Input
  // path (Input.ParseInputEvent), so the modifier routing
  // itself is what is on trial: CTRL+TAB cycles the active
  // companion, SHIFT+TAB locks the closest enemy, SHIFT+4
  // is Stop, SHIFT+5 is Protect-my-companion. The sniper
  // phases (added 2026-11-25) put the T -> RMB move on
  // trial the same way: RMB toggles, T must not.
  // Bindings-probe staging: the two companions stand this
  // far east of the player's home, in slot order.
  private const float BpMate1OffsetX = 15f;
  private const float BpMate2OffsetX = 30f;
  private enum BindingsPhase { Stage, CycleOne, CycleTwo, ClosestEnemy, OrderStop, OrderProtect, SniperOn, SniperTKey, SniperOff }
  private const float BpStageSeconds = 1.2f;
  private const float BpStepSeconds = 0.4f;
  private BindingsPhase _bpPhase;
  private double _bpT;
  private Ally _bpMate1, _bpMate2;

  private static void SendKey(Key code, bool shift = false, bool ctrl = false)
  {
    Input.ParseInputEvent(new InputEventKey
    {
      Keycode = code,
      Pressed = true,
      ShiftPressed = shift,
      CtrlPressed = ctrl
    });
  }

  private static void SendMouse(MouseButton btn)
  {
    Input.ParseInputEvent(new InputEventMouseButton
    {
      ButtonIndex = btn,
      Pressed = true
    });
  }

  private void UpdateBindingsProbe(float dt)
  {
    this._bpT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._bpPhase == BindingsPhase.Stage && this._bpT > BpStageSeconds)
    {
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this._player.Teleport(home, 0f);
      var s1 = home + new Vector3(BpMate1OffsetX, 0f, 0f); s1.Y = Main.HeightAt(s1.X, s1.Z);
      var s2 = home + new Vector3(BpMate2OffsetX, 0f, 0f); s2.Y = Main.HeightAt(s2.X, s2.Z);
      this._bpMate1 = this.MakeAlly(TeamRoster.Make(RiderSpecs.ById(RiderId.Hector)), Roles.AllyPrefix + "BP1", 60, 0, s1, 0f, "BPMate1");
      this._bpMate2 = this.MakeAlly(TeamRoster.Make(RiderSpecs.AvailableRiders[0]), Roles.AllyPrefix + "BP2", 61, 0, s2, 0f, "BPMate2");
      this._allies.Add(this._bpMate1); this._allies.Add(this._bpMate2);
      var living = this.CompanionList().FindAll(a => !a.Dead);
      Dbg.Print($"BINDPROBE staged: companions={living.Count} first={(living.Count > 0 ? living[0].Spec.Name : "-")}");
      SendKey(Key.Tab, ctrl: true);
      this._bpPhase = BindingsPhase.CycleOne; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.CycleOne && this._bpT > BpStepSeconds)
    {
      var living = this.CompanionList().FindAll(a => !a.Dead);
      var cur = this.ActiveCompanion();
      Dbg.Print($"BINDPROBE ctrl+tab#1 -> companion={(cur != null ? cur.Spec.Name : "null")} (expect living[1] of {living.Count})");
      if (living.Count < 2 || cur != living[1]) { Dbg.Print("BINDPROBE FAIL companion cycle 1"); this.GetTree().Quit(1); return; }
      SendKey(Key.Tab, ctrl: true);
      this._bpPhase = BindingsPhase.CycleTwo; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.CycleTwo && this._bpT > BpStepSeconds)
    {
      var living = this.CompanionList().FindAll(a => !a.Dead);
      var cur = this.ActiveCompanion();
      int expect = living.Count >= 3 ? 2 : 0;
      Dbg.Print($"BINDPROBE ctrl+tab#2 -> companion={(cur != null ? cur.Spec.Name : "null")} (expect living[{expect}])");
      if (cur != living[expect]) { Dbg.Print("BINDPROBE FAIL companion cycle 2"); this.GetTree().Quit(1); return; }
      SendKey(Key.Tab, shift: true);
      this._bpPhase = BindingsPhase.ClosestEnemy; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.ClosestEnemy && this._bpT > BpStepSeconds)
    {
      var cyc = this.OpposingTargets();
      int best = -1; float bd = float.MaxValue;
      for (int i = 0; i < cyc.Count; i++)
      {
        if (cyc[i].Dead || cyc[i].W == null)
        {
          continue;
        }

        float d = this._player.RootPos.DistanceSquaredTo(cyc[i].W.RootPos);
        if (d < bd) { bd = d; best = i; }
      }
      var tgt = this.ActiveTargetWalker();
      Dbg.Print($"BINDPROBE shift+tab -> targetIdx={this._targetIdx} expect={best} dist={(tgt != null ? this._player.RootPos.DistanceTo(tgt.RootPos) : -1f):F1}"
        + $"");
      if (best < 0 || this._targetIdx != best) { Dbg.Print("BINDPROBE FAIL closest enemy"); this.GetTree().Quit(1); return; }
      SendKey(Key.Key4, shift: true);
      this._bpPhase = BindingsPhase.OrderStop; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.OrderStop && this._bpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE shift+4 -> order={this._teamOrder} (expect Hold)");
      if (this._teamOrder != TeamOrder.Hold) { Dbg.Print("BINDPROBE FAIL order 4"); this.GetTree().Quit(1); return; }
      SendKey(Key.Key5, shift: true);
      this._bpPhase = BindingsPhase.OrderProtect; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.OrderProtect && this._bpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE shift+5 -> order={this._teamOrder} (expect ProtectCompanion); anchor={this.ProtectAnchor()}"
        + $" companion={(this.ActiveCompanion() != null ? this.ActiveCompanion().Walker.RootPos.ToString() : "null")}");
      if (this._teamOrder != TeamOrder.ProtectCompanion) { Dbg.Print("BINDPROBE FAIL order 5"); this.GetTree().Quit(1); return; }
      // Sniper view moved T -> RMB (owner, 2026-11-25):
      // RMB toggles it on, T must do nothing, RMB again
      // toggles it off - all through the real _Input.
      SendMouse(MouseButton.Right);
      this._bpPhase = BindingsPhase.SniperOn; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.SniperOn && this._bpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE rmb#1 -> sniper={this._sniper} (expect True)");
      if (!this._sniper) { Dbg.Print("BINDPROBE FAIL sniper on RMB"); this.GetTree().Quit(1); return; }
      SendKey(Key.T);
      this._bpPhase = BindingsPhase.SniperTKey; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.SniperTKey && this._bpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE T -> sniper={this._sniper} (expect True - T is unbound)");
      if (!this._sniper) { Dbg.Print("BINDPROBE FAIL T still toggles sniper"); this.GetTree().Quit(1); return; }
      SendMouse(MouseButton.Right);
      this._bpPhase = BindingsPhase.SniperOff; this._bpT = 0f;
    }
    else if (this._bpPhase == BindingsPhase.SniperOff && this._bpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE rmb#2 -> sniper={this._sniper} (expect False)");
      bool ok = !this._sniper;
      Dbg.Print(ok ? "BINDPROBE PASS" : "BINDPROBE FAIL sniper off RMB");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }

  // ---------- Slope shot ----------
  // Owner (2026-11-23): "I still don't see any stones in
  // the mountains." The slope-rock mix in the snow shader
  // was never frame-verified (the Babylon vista capture
  // times out on this VM). Stage the player at the foot of
  // the steepest HIGH slope on the real gameplay surface
  // and take the standard chase capture facing uphill.
  private enum StoneShotPhase { Search, Captured }
  private const float SsStageSeconds = 1.2f;
  private const float StoneScanBound = 860f;
  private const float StoneScanStep = 8f;
  private const float StoneMinHeight = 300f;
  private const float StoneMinSlope = 0.6f;
  private const float StoneSlopeProbeOffset = 6f;
  private const float StoneNeighborhoodOffset = 24f;
  private const float StoneCamBack = 260f;
  private const float StoneCamSide = 90f;
  private const float StoneCamUp = 40f;
  private const float StoneCamGroundClearance = 10f;
  private const float StoneCamTargetUp = 10f;
  private StoneShotPhase _ssPhase;
  private double _ssT;

  private void UpdateStoneShot(float dt)
  {
    this._ssT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._ssPhase == StoneShotPhase.Search && this._ssT > SsStageSeconds)
    {
      // A BROAD face, not the single steepest cell: the
      // first staging picked a 76-degree needle remnant
      // and the rider slid off it. Score each candidate
      // by the WEAKEST slope in its +-24u neighbourhood -
      // the winner is steep everywhere around it.
      float SlopeAt(float x, float z)
      {
        float gx = (Main.HeightAt(x + StoneSlopeProbeOffset, z) - Main.HeightAt(x - StoneSlopeProbeOffset, z)) / (2f * StoneSlopeProbeOffset);
        float gz = (Main.HeightAt(x, z + StoneSlopeProbeOffset) - Main.HeightAt(x, z - StoneSlopeProbeOffset)) / (2f * StoneSlopeProbeOffset);
        return Mathf.Sqrt(gx * gx + gz * gz);
      }
      Vector3 best = Vector3.Zero, bgrad = Vector3.Zero;
      float bs = 0f, bh = 0f;
      for (float x = -StoneScanBound; x <= StoneScanBound; x += StoneScanStep)
      {
        for (float z = -StoneScanBound; z <= StoneScanBound; z += StoneScanStep)
        {
          float h = Main.HeightAt(x, z);
          if (h < StoneMinHeight)
          {
            continue; // high faces only - no river banks or site rims
          }

          float s0 = SlopeAt(x, z);
          if (s0 < StoneMinSlope)
          {
            continue; // ~31 deg at the centre, minimum
          }

          float sMin = Mathf.Min(Mathf.Min(SlopeAt(x - StoneNeighborhoodOffset, z), SlopeAt(x + StoneNeighborhoodOffset, z)),
                                       Mathf.Min(SlopeAt(x, z - StoneNeighborhoodOffset), SlopeAt(x, z + StoneNeighborhoodOffset)));
          float score = Mathf.Min(s0, sMin);
          if (score > bs)
          {
            bs = score;
            best = new Vector3(x, h, z); bh = h;
            float gx = (Main.HeightAt(x + StoneSlopeProbeOffset, z) - Main.HeightAt(x - StoneSlopeProbeOffset, z)) / (2f * StoneSlopeProbeOffset);
            float gz = (Main.HeightAt(x, z + StoneSlopeProbeOffset) - Main.HeightAt(x, z - StoneSlopeProbeOffset)) / (2f * StoneSlopeProbeOffset);
            bgrad = new Vector3(gx, 0f, gz);
          }
        }
      }

      var up = bgrad.Normalized();
      // Park the camera off the face (the chase boom
      // buries itself in a 50-degree hillside): downhill
      // and to the side, above its own ground, looking
      // at the face point and a little up it.
      var side = new Vector3(-up.Z, 0f, up.X);
      // ~280u out (owner's flat-mountains verdict, 2026-11-23):
      // his screenshots are gameplay-distance views, and the
      // terrain shader fades its detail with range - a 60u
      // park never exercised the fade and certified a look
      // he never sees. Frame from the distance he plays at.
      var camPos = best - up * StoneCamBack + side * StoneCamSide + Vector3.Up * StoneCamUp;
      float camGround = Main.HeightAt(camPos.X, camPos.Z) + StoneCamGroundClearance;
      if (camPos.Y < camGround)
      {
        camPos.Y = camGround;
      }

      this._stoneCamPos = camPos;
      this._stoneCamTarget = best + up * StoneCamTargetUp;
      Dbg.Print($"STONESHOT point={best} h={bh:F0} weakest-slope={Mathf.RadToDeg(Mathf.Atan(bs)):F1}deg cam={camPos}");
      this.QueueCapture(ProofDir + "stone.png", "stone", CamMode.Stone, () => this.GetTree().Quit());
      this._ssPhase = StoneShotPhase.Captured;
    }
  }

  // ---------- Controls popup capture ----------
  private const float CsDialogSeconds = 1.5f;
  private const float CsCaptureSeconds = 2.6f;
  private double _csT;
  private void UpdateControlsShot(float dt)
  {
    this._csT += dt;
    if (this._csT > CsDialogSeconds && this._csT <= CsDialogSeconds + dt && this._controlsDialog != null)
    {
      this._controlsDialog.Open();
    }

    if (this._csT > CsCaptureSeconds)
    {
      var img = this.GetViewport().GetTexture().GetImage();
      img.SavePng(ProofDir + "controls.png");
      Dbg.Print("CONTROLSSHOT saved");
      this.GetTree().Quit(0);
    }
  }

  // ---------- Guard targeting probe ----------
  // Owner reports (2026-11-23): defenders walked backward
  // and ignored the team member shooting them - traced to
  // NearestTeamWalker's missing team filter (a guard's
  // nearest "team rider" was itself). Stage it: put the
  // player 30u from a village guard, read its target; then
  // put a TEAMMATE 12u from it and read again - the guard
  // must engage the player first, then the nearer teammate.
  private enum GuardPhase { Stage, PlayerTarget, MateTarget, BlockedStage, AlertCheck }
  private const float GpStageSeconds = 1.5f;
  private const float GpObserveSeconds = 4f;
  private const float GpBlockedSeconds = 3.5f;
  private const float GpAlertSeconds = 3f;
  private const float GpPlayerSpotOffsetX = 30f;
  private const float GpMateSpotOffsetX = -12f;
  private const float GpChestHeight = 8f;
  private const float GpAlertZoneFrac = 0.6f; // where in the torso zone the fabricated alert hit lands
  private const int GpSpotRingSteps = 16;
  // Ring radii (world units) the hidden-spot search tries
  // around the second guard's home, nearest first.
  private static readonly float[] GpSpotRadii = { 70f, 100f, 130f, 160f };
  private const float GpLosStepSize = 6f;
  private const float GpLosClearance = 0.75f;
  private const float GpAlertDamage = 5f;
  private const float GpAlertHitDistance = 10f;
  private GuardPhase _gpPhase;
  private double _gpT;
  private Ally _gpGuard, _gpMate, _gpGuard2;
  private int _gpShots0;

  private void UpdateGuardProbe(float dt)
  {
    // The harness dispatch replaces the live sim block, so
    // step the guard AI here (no harness ever needed it
    // before this probe existed).
    this.UpdateGuardAI(dt);
    this._gpT += dt;
    if (this._gpPhase == GuardPhase.Stage && this._gpT > GpStageSeconds)
    {
      foreach (var a in this._allies)
      {
        if (a.Guard && !a.Dead && this._gpGuard == null)
        {
          this._gpGuard = a;
        }

        if (!a.Guard && a.Team == 0 && !a.Dead && this._gpMate == null)
        {
          this._gpMate = a;
        }
      }
      if (this._gpGuard == null) { Dbg.Print("GUARDPROBE no guard staged"); this.GetTree().Quit(1); return; }
      this._hpPlayer = InvulnerableHp;
      var spot = this._gpGuard.GuardHome + new Vector3(GpPlayerSpotOffsetX, 0f, 0f);
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._player.Teleport(spot, -Mathf.Pi / 2f);
      this._gpShots0 = this._allyShots;
      Dbg.Print($"GUARDPROBE guard={this._gpGuard.Role} home={this._gpGuard.GuardHome} mate={(this._gpMate != null ? this._gpMate.Role : "none")}");
      this._gpPhase = GuardPhase.PlayerTarget; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.PlayerTarget && this._gpT > GpObserveSeconds)
    {
      var nearW = this.NearestTeamWalker(this._gpGuard.Walker.RootPos);
      Dbg.Print($"GUARDPROBE t4 target={(this._gpGuard.TargetW != null ? this.TagOf(this._gpGuard.TargetW) : "none")} "
        + $"engaged={this._gpGuard.Engaged} guardShots={this._allyShots - this._gpShots0} playerPos={this._player.RootPos} "
        + $"guardPos={this._gpGuard.Walker.RootPos} dist={this._gpGuard.Walker.RootPos.DistanceTo(this._player.RootPos):F0} "
        + $"nearTeam={(nearW != null ? this.TagOf(nearW) : "null")} tickReady={this.TickReady(this._gpGuard.Walker)} isMission={WorldConfig.IsMission}");
      if (this._gpMate != null)
      {
        var spot = this._gpGuard.GuardHome + new Vector3(GpMateSpotOffsetX, 0f, 0f);
        spot.Y = Main.HeightAt(spot.X, spot.Z);
        this._gpMate.Walker.Teleport(spot, Mathf.Pi / 2f);
      }
      this._gpPhase = GuardPhase.MateTarget; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.MateTarget && this._gpT > GpObserveSeconds)
    {
      Dbg.Print($"GUARDPROBE t8 target={(this._gpGuard.TargetW != null ? this.TagOf(this._gpGuard.TargetW) : "none")} engaged={this._gpGuard.Engaged}"
        + $" guardShots={this._allyShots - this._gpShots0}");
      // Detection phases (owner, 2026-11-25): a SECOND
      // guard, never engaged - stage the player close
      // but behind terrain and expect NO engagement;
      // then land a player hit on it and expect the
      // alert to engage it sight unseen.
      foreach (var a in this._allies)
      {
        if (a.Guard && !a.Dead && a != this._gpGuard && this._gpGuard2 == null)
        {
          this._gpGuard2 = a;
        }
      }

      if (this._gpGuard2 == null) { Dbg.Print("GUARDPROBE no second guard"); this.GetTree().Quit(1); return; }
      var home2 = this._gpGuard2.GuardHome;
      var gChest = this._gpGuard2.Walker.RootPos + Vector3.Up * GpChestHeight;
      Vector3 spot = Vector3.Zero; bool found = false;
      foreach (float r in GpSpotRadii)
      {
        for (int k = 0; k < GpSpotRingSteps && !found; k++)
        {
          float ang = k * Mathf.Tau / GpSpotRingSteps;
          var cand = home2 + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
          cand.Y = Main.HeightAt(cand.X, cand.Z);
          var pChest = cand + Vector3.Up * GpChestHeight;
          bool blocked = false;
          int steps = Mathf.Max(2, (int)(gChest.DistanceTo(pChest) / GpLosStepSize));
          for (int i = 1; i < steps; i++)
          {
            var p = gChest.Lerp(pChest, (float)i / steps);
            if (Main.HeightAt(p.X, p.Z) > p.Y - GpLosClearance) { blocked = true; break; }
          }
          if (blocked) { spot = cand; found = true; }
        }
        if (found)
        {
          break;
        }
      }
      if (!found) { Dbg.Print("GUARDPROBE no blocked spot found near guard2"); this.GetTree().Quit(1); return; }
      this._gpGuard2.Engaged = false; this._gpGuard2.Alerted = false;
      this._player.Teleport(spot, 0f);
      Dbg.Print($"GUARDPROBE los-stage guard2={this._gpGuard2.Role} spot={spot} dist={this._gpGuard2.Walker.RootPos.DistanceTo(spot):F0}"
        + $" losClear={this.HasLineOfSight(this._gpGuard2.Walker, this._player)}");
      this._gpPhase = GuardPhase.BlockedStage; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.BlockedStage && this._gpT > GpBlockedSeconds)
    {
      Dbg.Print($"GUARDPROBE los-blocked engaged={this._gpGuard2.Engaged} "
        + $"target={(this._gpGuard2.TargetW != null ? this.TagOf(this._gpGuard2.TargetW) : "none")} (expect False/none)");
      var hit = new HitModel.Result { Hit = true, T = 1f, Point = this._gpGuard2.Walker.RootPos + Vector3.Up * GpChestHeight, Target = this._gpGuard2.Role,
        Zone = HitZone.Torso, ZoneFrac = GpAlertZoneFrac, Part = PartId.None };
      this.ApplyDamage(this._gpGuard2.Walker, GpAlertDamage, hit, Roles.Player, GpAlertHitDistance, "cannon");
      Dbg.Print($"GUARDPROBE alert-applied alerted={this._gpGuard2.Alerted} (expect True)");
      this._gpPhase = GuardPhase.AlertCheck; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.AlertCheck && this._gpT > GpAlertSeconds)
    {
      Dbg.Print($"GUARDPROBE los-alerted engaged={this._gpGuard2.Engaged} "
        + $"target={(this._gpGuard2.TargetW != null ? this.TagOf(this._gpGuard2.TargetW) : "none")} (expect True/player)");
      Dbg.Print("GUARDPROBE DONE");
      this.GetTree().Quit(0);
    }
  }

  // ---------- Debris-on-a-slope probe ----------
  // Owner report (2026-11-23): after shooting a Hector's
  // leg, a chunk hung in the air beside him. Stage it: a
  // Hector on the steepest slope near the home pad, break
  // everything that detaches, wreck a leg, walk him away
  // for five seconds, then dump every debris piece's rest
  // state against the terrain under its own box and take
  // the chase frame.
  // Debris dump labels: the state at the break, then
  // after the walk-away (the t0/t5 tags the dump prints).
  private const string DumpTagAtBreak = "t0";
  private const string DumpTagAfterWalk = "t5";
  private enum DebrisPhase { FindSlope, BreakParts, WalkAway, Finish }
  private const float DbStageSeconds = 1.2f;
  private const float DbBreakSeconds = 0.5f;
  private const float DbWalkSeconds = 5f;
  private const float DbFinishSeconds = 1.5f;
  private const float DbScanBound = 900f;
  private const float DbScanStep = 25f;
  private const float DbSlopeProbeOffset = 3f;
  private const float DbBreakDamage = 100000f;
  private const float DbWalkDriveSpeed = 0.55f;
  private DebrisPhase _dbPhase;
  private double _dbT;

  private void UpdateDebrisProbe(float dt)
  {
    this._dbT += dt;
    if (this._dbPhase == DebrisPhase.FindSlope && this._dbT > DbStageSeconds)
    {
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout();
      this._camMode = CamMode.Chase;
      // Find the steepest ground on the map (the pad
      // fan only found flattened site ground, ~12 deg -
      // the slope conform never engaged there).
      Vector3 best = PadWorld(0); float bestSlope = 0f;
      for (float gx = -DbScanBound; gx <= DbScanBound; gx += DbScanStep)
      {
        for (float gz = -DbScanBound; gz <= DbScanBound; gz += DbScanStep)
        {
          float sl = Mathf.Abs(Main.HeightAt(gx + DbSlopeProbeOffset, gz) - Main.HeightAt(gx - DbSlopeProbeOffset, gz))
                   + Mathf.Abs(Main.HeightAt(gx, gz + DbSlopeProbeOffset) - Main.HeightAt(gx, gz - DbSlopeProbeOffset));
          if (sl > bestSlope) { bestSlope = sl; best = new Vector3(gx, Main.HeightAt(gx, gz), gz); }
        }
      }

      this._player.Teleport(best, 0f);
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      Dbg.Print($"DEBRISPROBE staged at {best} slopeMetric={bestSlope:F1}");
      this._dbPhase = DebrisPhase.BreakParts; this._dbT = 0f;
    }
    else if (this._dbPhase == DebrisPhase.BreakParts && this._dbT > DbBreakSeconds)
    {
      this._partsPlayer.DamagePart(PartId.ArmL, DbBreakDamage);
      if (this._partsPlayer.Has(PartId.Gun))
      {
        this._partsPlayer.DamagePart(PartId.Gun, DbBreakDamage);
      }

      this._partsPlayer.DamagePart(PartId.LegL, DbBreakDamage);
      this._partsPlayer.DumpDebris(DumpTagAtBreak);
      this._dbPhase = DebrisPhase.WalkAway; this._dbT = 0f;
    }
    else if (this._dbPhase == DebrisPhase.WalkAway)
    {
      this._player.SetDrive(0f, DbWalkDriveSpeed); // walk away from the wreck site
      if (this._dbT > DbWalkSeconds)
      {
        this._player.SetDrive(0f, 0f);
        this._partsPlayer.DumpDebris(DumpTagAfterWalk);
        this.QueueCapture(ProofDir + "debris_probe.png", CaptureTags.Debris, CamMode.Chase);
        this._dbPhase = DebrisPhase.Finish; this._dbT = 0f;
      }
    }
    else if (this._dbPhase == DebrisPhase.Finish && this._dbT > DbFinishSeconds)
    {
      Dbg.Print("DEBRISPROBE DONE");
      this.GetTree().Quit(0);
    }
  }

  // ---------- PPC long-lane probe ----------
  // Owner report (2026-11-23): a target read 0.91 km on the
  // panel and the PPC did no damage. Stage the exact geometry
  // in the mission world: the enemy 910u out on a lane the
  // game's own cast (at the PPC's 1000 reach) confirms rests
  // on the enemy, then fire the energy rack and read the HP
  // delta. PASS = the PPC damages her at that distance.
  private enum PpcPhase { StageRack, FindLane, CheckDamage }
  private const float PpcStageSeconds = 1.2f;
  private const float PpcRequiredRange = 1000f; // a rack whose longest energy reach is the PPC's 1000u
  private const float PpcLaneDistance = 910f;
  private const float PpcLaneStepDegrees = 12f;
  private const int PpcMaxTries = 24;
  private const float PpcCheckSeconds = 0.6f;
  private const float PpcHpTolerance = 0.01f;
  private const float PpcAimHeight = 7.6f;
  private PpcPhase _ppcPhase;
  private double _ppcT;
  private int _ppcTry;
  private float _ppcHp0;
  private float _ppcCastT;

  private void UpdatePpcProbe(float dt)
  {
    this._ppcT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._ppcPhase == PpcPhase.StageRack && this._ppcT > PpcStageSeconds)
    {
      this._camMode = CamMode.Chase;
      // Stage a rider whose rack HAS a PPC (the mission
      // default player's longest energy reach is the Large
      // Laser's 750 - staging his lane proved nothing).
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout();
      float rackMax = 0f; foreach (var g in this._gunsEnergy)
      {
        rackMax = Mathf.Max(rackMax, g.Def.Range);
      }

      Dbg.Print($"PPCCPROBE rack: energyMax={rackMax:F0} (PPC fitted: {rackMax >= PpcRequiredRange})");
      if (rackMax < PpcRequiredRange) { Dbg.Err("PPCCPROBE FAIL: staged rack has no PPC"); this.GetTree().Quit(1); return; }
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this._player.Teleport(home, 0f);
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      this._ppcPhase = PpcPhase.FindLane; this._ppcT = 0f; this._ppcTry = 0;
    }
    else if (this._ppcPhase == PpcPhase.FindLane)
    {
      float ang = this._ppcTry * Mathf.DegToRad(PpcLaneStepDegrees);
      var dirE = new Vector3(0f, 0f, -1f).Rotated(Vector3.Up, ang);
      var spot = this._player.RootPos + dirE * PpcLaneDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._enemy.Teleport(spot, RiderWalker.YawOf(-dirE));
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * PpcAimHeight);
      var cast = this._hit.Ray(this._cam.GlobalPosition, this.AimDirWorld(), PpcRequiredRange, Roles.Player);
      if (!cast.Hit || cast.Target != Roles.Enemy)
      {
        if (++this._ppcTry > PpcMaxTries) { Dbg.Err("PPCCPROBE FAIL: no clear 910u lane found for staging"); this.GetTree().Quit(1); }
        this._ppcT = 0f;
        return;
      }
      this._ppcCastT = cast.T;
      this._ppcHp0 = this._hpEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"PPCCPROBE fired: laneTry={this._ppcTry} castT={cast.T:F1} playerToEnemy={this._player.RootPos.DistanceTo(this._enemy.RootPos):F1}"
        + $" enemyHp={this._ppcHp0:F0}");
      this._ppcPhase = PpcPhase.CheckDamage; this._ppcT = 0f;
    }
    else if (this._ppcPhase == PpcPhase.CheckDamage && this._ppcT > PpcCheckSeconds)
    {
      if (this._hpEnemy < this._ppcHp0 - PpcHpTolerance)
      {
        Dbg.Print($"PPCCPROBE PASS: PPC damaged the enemy at castT={this._ppcCastT:F1} (hp {this._ppcHp0:F0} -> {this._hpEnemy:F0})");
      }
      else
      {
        Dbg.Err($"PPCCPROBE FAIL: no damage at castT={this._ppcCastT:F1} (hp {this._ppcHp0:F0} -> {this._hpEnemy:F0})");
      }

      this.GetTree().Quit(this._hpEnemy < this._ppcHp0 - PpcHpTolerance ? 0 : 1);
    }
  }

  // ---------- free-for-all probe ----------
  // Stages all three riders 45u apart on the mesa and lets the
  // two AIs play: PASS requires both foes to have closed with
  // someone, both to have fired, and real damage somewhere.
  private const float FfaTimeoutSeconds = 40f;
  private const float FfaMoveMin = 8f;
  private const float FfaPlayerZ = 52f;
  private const float FfaEnemyX = 52f;
  private const float FfaEnemyZ = -30f;
  private const float FfaFoeX = -52f;
  private double _ffaT;
  private bool _ffaStaged;
  private Vector3 _ffaHome0, _ffaHome1;

  // --view-shot: the owner's hilltop case - the player low at
  // the mesa foot, a foe standing on the top. Round 27 form:
  // BEFORE frame at a level view (crosshair on the flats, foe
  // above it); then the wide pitch sweeps its full travel and
  // the foe's chest must cross the screen center; AFTER frame
  // captured at the crossing pitch, crosshair on the foe.
  private float _viewT;
  private enum ViewStage { NotStarted = -1, Stage, BeforeCapture, Sweep, HoldBest, CaptureAfter }
  private const float ViewStageSeconds = 0.6f;
  private const float ViewPlayerZ = 58f; // the player stands at the mesa foot
  private const float ViewEnemyZ = 10f;  // the foe on the top
  private const float ViewPitchStart = -1.35f;
  private const float ViewPitchStep = 0.03f;
  private const float ViewPitchEnd = 1.35f;
  private const float ViewReachableTolerance = 10f;
  private const float ViewAfterSeconds = 0.4f;
  private const float ViewBestUnmeasured = 1e9f;
  private const float ViewChestHeightFactor = 0.68f;
  private ViewStage _viewStage = ViewStage.NotStarted;
  private float _viewPitch, _viewBest, _viewBestPitch;
  // --point-test (owner, 2026-11-01: "lookup is clamped - I
  // couldn't point the reticle at the top of the hill"): a
  // player simulation. The foe stands on the mesa top; the
  // player stands at a ladder of ranges on the flats and the
  // skirt, and the wide pitch sweeps its full travel through
  // the real per-frame path. For each stand, report the closest
  // the foe's chest ever gets to the SCREEN CENTER on screen:
  // under round-27 center-crosshair aiming the center IS the
  // reticle - if no pitch puts the chest on it, pointing at
  // the hilltop is impossible from there - measured, not argued.
  // (The probe originally measured the free reticle point and
  // found the close-steep dead zone that decided round 27.)
  private static readonly float[] PointRanges = { 80f, 65f, 58f, 45f, 35f, 26f };
  private static readonly float[] PointRangesClose = { 24f, 21f, 18f, 16f };
  private float[] ActivePointRanges => this._pointClose ? PointRangesClose : PointRanges;
  private const int PointStageNone = -1; // no stand staged yet / stand finished
  private const int PointStageDone = -99; // all stands measured
  private const float PointSettleSeconds = 0.25f;
  private const float PointSweepStartPitch = -1.34f;
  private const float PointPitchStart = -1.35f;
  private const float PointPitchDbgStart = -1.33f;
  private const float PointPitchDbgStep = 0.15f;
  private const float PointPitchStep = 0.03f;
  private const float PointPitchEnd = 1.35f;
  private const float PointReachableTolerance = 10f;
  private const float PointWalkDriveSpeed = 2.2f;
  private const float PointChestHeightFactor = 0.68f;
  private const float PointBestUnmeasured = 1e9f; // best-miss sentinel before any sample
  private const float PointFoeCloseZ = 11f;
  private const float PointFoeOffsetZ = 10f;
  private int _pointNext;

  private void UpdatePointTest(float dt)
  {
    this._aimPoint = this.TorsoAimPoint();
    this._pointT += dt;
    if (this._pointStage == PointStageNone)
    {
      if (this._pointNext >= this.ActivePointRanges.Length)
      {
        Dbg.Print("POINTTEST DONE");
        this.GetTree().Quit(0);
        this._pointStage = PointStageDone;
        return;
      }
      int idx = this._pointNext;
      this._pointStage = idx;
      float r = this.ActivePointRanges[idx];
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, r), r), 0f); // yaw 0 faces -Z (the mesa) directly - no staging turn to pollute the early samples
      float foeZ = PointFoeOffsetZ;
      if (this._pointClose) { foeZ = PointFoeCloseZ; }
      else if (this._pointCenter) { foeZ = 0f; }
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, foeZ), foeZ), 0f);
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      // round 27: sweep the FULL wide travel - under center-crosshair aiming a close top-edge target is crossed at NEGATIVE pitch (the camera hovers above its
      // chest)
      this._pointPitch = PointPitchStart;
      this._pointDbgNext = PointPitchDbgStart;
      this._pointBest = PointBestUnmeasured;
      this._pointBestPitch = 0f;
      this._pointT = 0f;
      Dbg.Print($"POINTTEST staged {(this._pointHector ? RiderSpecs.AvailableRiders[1].Id : RiderSpecs.AvailableRiders[0].Id)} r={r:F0} labOpen={this._labOpen}"
        + $" camMode={this._camMode} frozen={this._frozen} playerSpec={this._playerSpec.Id}");
      return;
    }
    if (this._pointStage >= 0)
    {
      if (this._pointT < PointSettleSeconds)
      {
        return; // settle after the teleport
      }

      if (this._pointPitch <= PointSweepStartPitch)
      {
        Dbg.Print($"POINTSWEEP start stage={this._pointStage} walk={this._pointWalk} dbgNext={this._pointDbgNext:F2}");
      }

      if (this._pointWalk)
      {
        this._player.SetDrive(0f, PointWalkDriveSpeed); // yaw 0 faces -Z: toward the mesa from the +Z stands (HeadingVec = (-sin, -cos))
      }

      this._player.AimPitchWide = this._pointPitch;
      this._player.TorsoPitch = this._pointPitch;
      var chest = this._enemy.RootPos + Vector3.Up * (this._enemySpec.Height * PointChestHeightFactor);
      bool chestBehind = this._cam.IsPositionBehind(chest);
      var fs = this._cam.UnprojectPosition(chest);
      var ctrP = this.GetViewport().GetVisibleRect().Size * 0.5f;
      if ((this._pointStage == 0 || this._pointStage == this.ActivePointRanges.Length - 1) && this._pointPitch >= this._pointDbgNext)
      {
        this._pointDbgNext += PointPitchDbgStep;
        Dbg.Print($"POINTDBG w={this._pointWalk} p={this._pointPitch:F2} behind={chestBehind} ctr=({ctrP.X:F0},{ctrP.Y:F0}) "
          + $"chest=({fs.X:F0},{fs.Y:F0}) legsYaw={this._player.LegsYaw:F2} torsoYaw={this._player.TorsoYawWorld:F2} "
          + $"root={this._player.RootPos} spd={this._player.Speed:F1} camPos={this._cam.GlobalPosition} retPt={this._reticlePoint}");
      }
      if (!chestBehind)
      {
        float d = (fs - ctrP).Length();
        if (d < this._pointBest) { this._pointBest = d; this._pointBestPitch = this._pointPitch; }
      }
      this._pointPitch += PointPitchStep;
      if (this._pointPitch > PointPitchEnd)
      {
        int idx = this._pointStage;
        float r = this.ActivePointRanges[idx];
        Dbg.Print($"POINTTEST {(this._pointHector ? RiderSpecs.AvailableRiders[1].Id : RiderSpecs.AvailableRiders[0].Id)} stand r={r:F0}"
          + $" bestCenterMiss={this._pointBest:F0}px at pitch {this._pointBestPitch:F2} " +
            (this._pointBest <= PointReachableTolerance ? "REACHABLE" : "UNREACHABLE - the crosshair never lands on the hilltop chest"));
        this._pointNext = idx + 1;
        this._pointStage = PointStageNone;
      }
    }
  }

  // --boom-shot (round 28, owner: "the player's rider should
  // be always visible"): sweep the full pitch travel on two
  // stands (flats, mesa skirt) and print the rider's head/feet
  // screen positions per step - the measured visibility
  // envelope of the boom camera. Captures at the extremes and
  // level on the flats.
  private enum BoomStage { NotStarted = -1, Flats, Skirt, Finished }
  private const float BoomShotGateSeconds = 0.3f;
  private const float BoomShotPitchStart = -1.35f;
  private const float BoomShotPitchStep = 0.15f;
  private const float BoomShotPitchEnd = 1.36f;
  private const float BoomShotCapPitch = 1.35f;
  private const float BoomShotCapTolerance = 0.01f;
  private const float BoomShotSkirtZ = 45f;
  private BoomStage _boomStage = BoomStage.NotStarted;
  private float _boomT, _boomPitch;
  private void UpdateBoomShot(float dt)
  {
    this._aimPoint = this.TorsoAimPoint();
    this._boomT += dt;
    if (this._boomStage < BoomStage.Flats)
    {
      this._boomStage = BoomStage.Flats;
      this._boomT = 0f;
      this._boomPitch = BoomShotPitchStart;
      this.StageFlatsTrio();
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._hpPlayer = InvulnerableHp;
      Dbg.Print("BOOMSHOT staged: sweep on the flats (0,85), then the skirt (0,45)");
      return;
    }
    if (this._pendingPath != null || this._capturing)
    {
      return;
    }

    if (this._boomStage <= BoomStage.Skirt)
    {
      if (this._boomT < BoomShotGateSeconds)
      {
        return;
      }

      this._boomT = 0f;
      this._player.AimPitchWide = this._boomPitch;
      this._player.TorsoPitch = this._boomPitch;
      this.UpdateCamera(0f);
      var vp = this.GetViewport().GetVisibleRect().Size;
      var head = this._cam.UnprojectPosition(this._player.RootPos + Vector3.Up * this._playerSpec.Height);
      var feet = this._cam.UnprojectPosition(this._player.RootPos);
      bool headIn = head.X > 0f && head.X < vp.X && head.Y > 0f && head.Y < vp.Y
        && !this._cam.IsPositionBehind(this._player.RootPos + Vector3.Up * this._playerSpec.Height);
      bool feetIn = feet.X > 0f && feet.X < vp.X && feet.Y > 0f && feet.Y < vp.Y && !this._cam.IsPositionBehind(this._player.RootPos);
      Dbg.Print($"BOOMSWEEP stand={(this._boomStage == BoomStage.Flats ? "flats" : "skirt")} pitch={this._boomPitch:F2} head=({head.X:F0},{head.Y:F0}"
        + $") feet=({feet.X:F0},{feet.Y:F0}) headIn={headIn} feetIn={feetIn} camPos={this._cam.GlobalPosition}");
      if (this._boomStage == BoomStage.Flats)
      {
        string cap = null;
        if (Mathf.Abs(this._boomPitch + BoomShotCapPitch) < BoomShotCapTolerance) { cap = "down"; }
        else if (Mathf.Abs(this._boomPitch) < BoomShotCapTolerance) { cap = "level"; }
        else if (Mathf.Abs(this._boomPitch - BoomShotCapPitch) < BoomShotCapTolerance) { cap = "up"; }
        if (cap != null)
        {
          this.QueueCapture($"{ProofDir}boom_{cap}.png", $"{CaptureTags.Boom}{cap}", CamMode.Chase);
        }
      }
      this._boomPitch += BoomShotPitchStep;
      if (this._boomPitch > BoomShotPitchEnd)
      {
        this._boomStage++;
        this._boomPitch = BoomShotPitchStart;
        if (this._boomStage == BoomStage.Skirt)
        {
          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, BoomShotSkirtZ), BoomShotSkirtZ), 0f);
          this._player.SetDrive(0f, 0f);
          this._player.TorsoTwist = 0f;
        }
        else { Dbg.Print("BOOMSHOT DONE"); this.GetTree().Quit(); }
      }
    }
  }

  // --flipbook-test (Freelancer explosion prototype): stage the
  // player on the flats, fire one rocket-sized and one death-sized
  // flipbook fireball ahead of the chase camera, capture mid-boil
  // (t=0.30s) and late (t=0.75s, orange/red + smoke), then quit.
  private enum FlipStage { NotStarted = -1, StageFireballs, MidCapture, LateCapture }
  private const float FlipMidSeconds = 0.30f;
  // The two staged fireballs (header comment): a
  // rocket-sized one and a death-sized one, placed ahead
  // of the chase camera on the flats line.
  private const float FlipRocketX = -4f;
  private const float FlipRocketHeight = 4f;
  private const float FlipRocketZ = 67f;
  private const float FlipRocketRadius = 3.4f;
  private const float FlipRocketLife = 0.9f;
  private const float FlipDeathX = 5f;
  private const float FlipDeathHeight = 5f;
  private const float FlipDeathZ = 62f;
  private const float FlipDeathRadius = 10f;
  private const float FlipDeathLife = 1.2f;
  private const float FlipLateSeconds = 0.75f;
  private FlipStage _flipStage = FlipStage.NotStarted;
  private float _flipT;
  private void UpdateFlipbookTest(float dt)
  {
    this._aimPoint = this.TorsoAimPoint();
    this._flipT += dt;
    if (this._flipStage < FlipStage.StageFireballs)
    {
      this._flipStage = FlipStage.StageFireballs;
      this._flipT = 0f;
      this.StageFlatsTrio();
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._player.AimPitchWide = 0f;
      this._player.TorsoPitch = 0f;
      this._hpPlayer = InvulnerableHp;
      float gy = Main.HeightAt(0f, FlipRocketZ);
      this.SpawnFlipbookFireball(new Vector3(FlipRocketX, gy + FlipRocketHeight, FlipRocketZ), FlipRocketRadius, FlipRocketLife);
      this.SpawnFlipbookFireball(new Vector3(FlipDeathX, gy + FlipDeathHeight, FlipDeathZ), FlipDeathRadius, FlipDeathLife);
      Dbg.Print("FLIPBOOK staged: rocket + death fireballs ahead of the player");
      return;
    }
    if (this._pendingPath != null || this._capturing)
    {
      return;
    }

    if (this._flipStage == FlipStage.StageFireballs && this._flipT >= FlipMidSeconds)
    {
      this._flipStage = FlipStage.MidCapture;
      this.UpdateCamera(0f);
      this.QueueCapture(ProofDir + "flipbook_mid.png", CaptureTags.FlipMid, CamMode.Chase);
    }
    else if (this._flipStage == FlipStage.MidCapture && this._flipT >= FlipLateSeconds)
    {
      this._flipStage = FlipStage.LateCapture;
      this.UpdateCamera(0f);
      this.QueueCapture(ProofDir + "flipbook_late.png", CaptureTags.FlipLate, CamMode.Chase, () => this.GetTree().Quit());
    }
  }

  // --boom-check (round 28 follow-up, owner repeated "the
  // player's rider should be always visible" after the boom
  // shipped): stage the live-play cases the static sweep did
  // not cover - the rider backed up against a building (does
  // the boom put the camera inside it?) at level and at a
  // mesa-aim pitch, and (photo scene) a level chase frame.
  // Round 29 probe (owner reports): (1) camera lag - one frame
  // after a hard mouse flick, how far is the chase camera from
  // its boom target, and how many frames until it settles?
  // (2) rocks - can the rider walk THROUGH a rock's center
  // (only tall objects should block movement)? (3) trees - a
  // rider staged just outside the old stomp trigger but inside
  // body reach: does the tree die before contact?
  private enum LagStage { NotStarted = -1, Setup, TreeRun, TreeVerdict }
  // The frame delta the lag check simulates with: one
  // 60 fps frame (owner, 2026-11-27: the expected frame
  // rate is a constant, not a literal at each use).
  private const float SimulatedFrameDelta = 1f / 60f;
  private const float LagOldTriggerMargin = 0.35f; // the retired stomp trigger's margin past the body radius, printed for comparison
  private const float LagFlickYaw = 1.2f;
  private const float LagFlickPitch = 0.8f;
  private const int LagSettleFrameCap = 240;
  private const float LagSettleTolerance = 0.05f;
  private const float LagTreeMaxCenterY = 12f;
  private const float LagTreeStageGap = 0.5f;
  private const float LagTreeVerdictSeconds = 0.5f;
  private LagStage _lagStage = LagStage.NotStarted;
  private float _lagT;
  private Destructible _lagTree;
  private void UpdateLagCheck(float dt)
  {
    this._lagT += dt;
    if (this._lagStage < LagStage.Setup)
    {
      this._lagStage = LagStage.Setup;
      this._lagT = 0f;
      this.StageFlatsTrio();
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._player.TorsoPitch = 0f;
      this._player.AimPitchWide = 0f;
      this._playerYaw = 0f;
      this._torsoWorldYaw = 0f;
      this._hpPlayer = InvulnerableHp;
      this.UpdateCamera(0f); // settle exactly on the current boom target
      this._torsoWorldYaw = LagFlickYaw;
      this.MaintainTorsoWorldYaw();
      this._player.AimPitchWide = LagFlickPitch;
      this._player.TorsoPitch = LagFlickPitch;
      this.UpdateCamera(SimulatedFrameDelta); // ONE frame after the flick
      var posA = this._cam.GlobalPosition;
      this.UpdateCamera(0f);       // the exact target, by construction
      var posB = this._cam.GlobalPosition;
      float lag0 = posA.DistanceTo(posB);
      this._cam.GlobalPosition = posA;
      int settle = 0;
      while (settle < LagSettleFrameCap && this._cam.GlobalPosition.DistanceTo(posB) > LagSettleTolerance)
      {
        this.UpdateCamera(SimulatedFrameDelta);
        settle++;
      }
      Dbg.Print($"LAGCHECK cameraLag={lag0:F2}u one frame after a 1.2rad yaw + 0.8rad pitch flick; "
        + $"settleFrames={settle} to within 0.05u (0 = camera exact every frame)");
      // The rock stage is gone with the rocks (owner,
      // 2026-11-20) and the prop circles with the
      // buildings (2026-11-27): the tree stomp verdict
      // stages directly from Setup now.
      this._lagStage = LagStage.TreeRun;
      this._lagT = 0f;
      this._lagTree = null;
      foreach (var d in this._destructibles)
      {
        if (d.Kind == DestrKind.Tree && d.State == DestrState.Intact && d.Center.Y < LagTreeMaxCenterY) { this._lagTree = d; break; }
      }

      if (this._lagTree != null)
      {
        float off = this._player.CollisionRadius + this._lagTree.Radius + LagTreeStageGap;
        var sp = new Vector3(this._lagTree.Center.X + off, 0f, this._lagTree.Center.Z);
        sp.Y = Main.HeightAt(sp.X, sp.Z);
        this._player.Teleport(sp, 0f);
        this._player.SetDrive(0f, 0f);
        Dbg.Print($"LAGCHECK tree at ({this._lagTree.Center.X:F0},{this._lagTree.Center.Z:F0}) trunkR={this._lagTree.Radius:F2} stagedDist={off:F2}"
          + $" oldTrigger={this._player.CollisionRadius + LagOldTriggerMargin:F2} bodyReach={this._player.CollisionRadius + this._lagTree.Radius:F2}");
      }
      else
      {
        Dbg.Print("LAGCHECK no tree candidate found");
      }

      return;
    }
    if (this._lagStage == LagStage.TreeRun && this._lagT > LagTreeVerdictSeconds)
    {
      this._lagStage = LagStage.TreeVerdict;
      var lagTreeVerdict = this._lagTree.State != DestrState.Intact ? "STOMPED at the staged distance" : "still standing";
      Dbg.Print(this._lagTree != null
          ? $"LAGCHECK TREE state={this._lagTree.State} {lagTreeVerdict}"
          : "LAGCHECK TREE skipped");
      Dbg.Print("LAGCHECK DONE");
      this.GetTree().Quit();
    }
  }

  private void UpdateViewShot(float dt)
  {
    this._aimPoint = this.TorsoAimPoint(); // live play refreshes the aim every frame; the staging must too
    this._viewT += dt;
    if (this._viewStage < ViewStage.Stage)
    {
      this._viewStage = ViewStage.Stage;
      this._viewT = 0f;
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, ViewPlayerZ), ViewPlayerZ), 0f);
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ViewEnemyZ), ViewEnemyZ), 0f);
      this._player.SetDrive(0f, 0f);
      this._player.TorsoTwist = 0f;
      this._player.TorsoPitch = 0f;
      this._player.AimPitchWide = 0f; // looking level: the crosshair rests on the flats
      this._hpPlayer = InvulnerableHp;
      Dbg.Print("VIEWSHOT staged: player at the mesa foot, foe on the top, view level");
      return;
    }
    if (this._pendingPath != null || this._capturing)
    {
      return;
    }

    var chest = this._enemy.RootPos + Vector3.Up * (this._enemySpec.Height * ViewChestHeightFactor);
    var vp = this.GetViewport().GetVisibleRect().Size;
    var ctr = vp * 0.5f;
    if (this._viewStage == ViewStage.Stage && this._viewT > ViewStageSeconds)
    {
      this._viewStage = ViewStage.BeforeCapture;
      var scr = this._cam.UnprojectPosition(chest);
      Dbg.Print($"VIEWSHOT BEFORE foe chest screen=({scr.X:F0},{scr.Y:F0}) center=({ctr.X:F0},{ctr.Y:F0})");
      this.QueueCapture(ProofDir + "view_hilltop_before.png", CaptureTags.VBefore, CamMode.Chase, () =>
            {
              this._viewPitch = ViewPitchStart;
              this._viewBest = ViewBestUnmeasured;
              this._viewBestPitch = 0f;
              this._viewStage = ViewStage.Sweep;
              this._viewT = 0f;
            });
    }
    else if (this._viewStage == ViewStage.Sweep)
    {
      // The mouse sweeps its full travel: the foe's chest
      // must cross the screen center (the crosshair) at some
      // pitch - the round-27 acceptance for the owner's
      // hilltop case.
      this._player.AimPitchWide = this._viewPitch;
      this._player.TorsoPitch = this._viewPitch;
      if (!this._cam.IsPositionBehind(chest))
      {
        float d = (this._cam.UnprojectPosition(chest) - ctr).Length();
        if (d < this._viewBest) { this._viewBest = d; this._viewBestPitch = this._viewPitch; }
      }
      this._viewPitch += ViewPitchStep;
      if (this._viewPitch > ViewPitchEnd)
      {
        this._viewStage = ViewStage.HoldBest;
        this._viewT = 0f;
        this._player.AimPitchWide = this._viewBestPitch;
        this._player.TorsoPitch = this._viewBestPitch;
        Dbg.Print($"VIEWSHOT SWEEP bestCenterMiss={this._viewBest:F0}px at pitch {this._viewBestPitch:F2}");
        Dbg.Print(this._viewBest <= ViewReachableTolerance
            ? "VIEWSHOT PASS the hilltop foe crosses the center crosshair"
            : "VIEWSHOT FAIL the hilltop foe never reaches the crosshair");
      }
    }
    else if (this._viewStage == ViewStage.HoldBest && this._viewT > ViewAfterSeconds)
    {
      this._viewStage = ViewStage.CaptureAfter;
      this.QueueCapture(ProofDir + "view_hilltop.png", CaptureTags.VAfter, CamMode.Chase, () => this.GetTree().Quit());
    }
  }

  // --brake-test: the owner's no-inertia rule (2026-10-31) -
  // from a full RUN (12.6 u/s) with the throttle released, EVERY
  // chassis must be at a standstill within one second. The
  // subjects are DATA (owner, 2026-11-27: no rider names in
  // the stage machinery): each subject in turn is swapped
  // into the player seat and measured.
  private enum BrakeStage { NotStarted = -1, Accelerate, Stopping }
  // Brake subjects in order: a light chassis, then the heavy
  // one whose spec Accel used to glide 5+ seconds.
  private static readonly RiderId[] BrakeSubjects = { RiderSpecs.AvailableRiders[0].Id, RiderSpecs.AvailableRiders[1].Id };
  private int _brakeSubject;
  private const float ParkedEnemyZ = -100f; // where idle fixtures park the enemy, off every lane
  private const float BrakeRunSpeed = 12.6f;
  private const float BrakeReleaseSpeed = 12.5f;
  private const float BrakeStoppedSpeed = 0.02f;
  private const float BrakeTimeoutSeconds = 3f;
  private const float BrakePassSeconds = 1.05f;
  private const float BrakeStageX = 22f;
  private const float BrakeStageZ = 24f;
  private BrakeStage _brakeStage = BrakeStage.NotStarted;
  private float _brakeT;
  private void UpdateBrakeTest(float dt)
  {
    if (this._brakeStage < BrakeStage.Accelerate)
    {
      this._brakeStage = BrakeStage.Accelerate;
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ParkedEnemyZ), ParkedEnemyZ), 0f);
      this._player.Teleport(new Vector3(BrakeStageX, Main.HeightAt(BrakeStageX, BrakeStageZ), BrakeStageZ), Mathf.Pi);
      this._player.SetDrive(Mathf.Pi, BrakeRunSpeed);
      Dbg.Print($"BRAKE staged: {this._playerSpec.Name} accelerating to run speed");
      return;
    }
    if (this._brakeStage == BrakeStage.Accelerate)
    {
      if (this._player.Speed >= BrakeReleaseSpeed)
      {
        this._brakeT = 0f;
        this._player.SetDrive(this._player.LegsYaw, 0f);
        this._brakeStage++;
        Dbg.Print($"BRAKE released at speed {this._player.Speed:F2} - timing the stop");
      }
      return;
    }
    this._brakeT += dt;
    if (this._player.Speed <= BrakeStoppedSpeed || this._brakeT > BrakeTimeoutSeconds)
    {
      string who = this._playerSpec.Name;
      bool pass = this._player.Speed <= BrakeStoppedSpeed && this._brakeT <= BrakePassSeconds;
      Dbg.Print($"BRAKE {who} stopTime={this._brakeT:F2}s fromSpeed={BrakeRunSpeed} finalSpeed={this._player.Speed:F2}");
      Dbg.Print(pass ? $"BRAKE {who} PASS stopped within one second" : $"BRAKE {who} FAIL stop took too long");
      int next = this._brakeSubject + 1;
      if (next < BrakeSubjects.Length)
      {
        this.SetRiderSelection(BrakeSubjects[next], this._playerSpec.Id);
        this.ApplyLoadout();
        this._player.Teleport(new Vector3(BrakeStageX, Main.HeightAt(BrakeStageX, BrakeStageZ), BrakeStageZ), Mathf.Pi);
        this._player.SetDrive(Mathf.Pi, BrakeRunSpeed);
        this._brakeSubject = next;
        this._brakeStage = BrakeStage.Accelerate;
        Dbg.Print($"BRAKE staged: {this._playerSpec.Name} accelerating to run speed");
      }
      else
      {
        this.GetTree().Quit();
      }
    }
  }

  private void UpdateFfaTest(float dt)
  {
    this._ffaT += dt;
    if (!this._ffaStaged)
    {
      this._ffaStaged = true;
      var c = new Vector3(0f, 0f, 0f);
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, FfaPlayerZ), FfaPlayerZ),
                RiderWalker.YawOf((c - this._player.RootPos).Normalized()));
      this._enemy.Teleport(new Vector3(FfaEnemyX, Main.HeightAt(FfaEnemyX, FfaEnemyZ), FfaEnemyZ),
                RiderWalker.YawOf((c - this._enemy.RootPos).Normalized()));
      this._foe.Walker.Teleport(new Vector3(FfaFoeX, Main.HeightAt(FfaFoeX, FfaEnemyZ), FfaEnemyZ),
                RiderWalker.YawOf((c - this._foe.Walker.RootPos).Normalized()));
      this._ffaHome0 = this._enemy.RootPos;
      this._ffaHome1 = this._foe.Walker.RootPos;
      Dbg.Print("FFATEST staged: three riders, 97u triangle around the mesa");
      return;
    }
    this.UpdateEnemyAI(dt);
    this.UpdateFoeAI(dt);
    if (this._ffaT > FfaTimeoutSeconds)
    {
      float moved0 = new Vector2(this._enemy.RootPos.X - this._ffaHome0.X, this._enemy.RootPos.Z - this._ffaHome0.Z).Length();
      float moved1 = new Vector2(this._foe.Walker.RootPos.X - this._ffaHome1.X, this._foe.Walker.RootPos.Z - this._ffaHome1.Z).Length();
      bool dmg = this._hpPlayer < this._playerSpec.MaxHp || this._hpEnemy < this._enemySpec.MaxHp || this._foe.Hp < this._foe.Spec.MaxHp
          || AnyPartDamaged(this._partsPlayer) || AnyPartDamaged(this._partsEnemy) || AnyPartDamaged(this._foe.Parts);
      Dbg.Print($"FFATEST moved foe0={moved0:F1} foe={moved1:F1} shots foe0={this._enemyShots} foe={this._foeShots} anyDamage={dmg} hp P={this._hpPlayer:F0}"
        + $" E={this._hpEnemy:F0} F1={this._foe.Hp:F0}");
      if (moved0 > FfaMoveMin && moved1 > FfaMoveMin && this._enemyShots > 0 && this._foeShots > 0 && dmg)
      {
        Dbg.Print("FFATEST PASS both opponents closed, fired, and drew blood in the free-for-all");
        this.GetTree().Quit(0);
      }
      else
      {
        Dbg.Err("FFATEST FAIL: the free-for-all did not develop as required");
        this.GetTree().Quit(1);
      }
    }
  }

  // ---------- team test (--team-test) ----------
  // The Story team under fire: three roster riders staged in
  // engagement range of defender 1's base. Asserts, in order:
  // the allies close and fire under the default order while
  // the defender engages the team; FULL STOP freezes movement
  // and fire; killing the leader passes command to the first
  // living ally; killing both defenders completes the mission
  // on the team rule.
  private float _teamT;
  private bool _teamStaged;
  private enum TeamPhase { Forming = -1, Fight, Hold, PassSetup, PassCheck, End }
  private const float TeamKillDamage = 99999f;
  private const float TeamMinSepUnmeasured = 9999f;
  private const float TeamAllyAhead0 = 30f;
  private const float TeamAllyAhead1 = 36f;
  private const float TeamAllySide1 = 12f;
  private const float TeamFormSeconds = 24f;
  private const float TeamFormDriftMax = 0.5f;
  private const float TeamFormReachMax = 30f;
  private const float TeamSepSlack = 0.75f;
  private const float TeamFightPlayerOffset = 150f;
  private const float TeamFightAllyOffset = 138f;
  private const float TeamFightAllySide = 14f;
  private const float TeamFightSeconds = 26f;
  private const float TeamFightMoveMin = 15f;
  private const float TeamHoldSeconds = 31f;
  private const float TeamHoldDriftMax = 2.5f;
  private const float TeamEndSeconds = 35f;
  private TeamPhase _teamPhase;
  private Vector3 _teamAllyHome0, _teamAllyHome1, _teamHoldPos;
  private Vector3 _teamPlayerHome;
  private float _teamMinSep;
  private int _teamHoldShots, _teamWantSlot;
  private RiderId _teamWantSpec;

  private static float FlatDist(Vector3 a, Vector3 b) =>
      new Vector2(a.X - b.X, a.Z - b.Z).Length();

  // A fabricated torso hit for kill staging: the bracket
  // and team suites put riders down through the REAL
  // damage path (ApplyDamage, with its death handling,
  // debris and HUD fallout) without firing a weapon, so
  // they need a HitModel.Result from nowhere. The point
  // sits at the chest anchor - the same fraction of the
  // walker's height the LRM lock tracks.
  private static HitModel.Result DummyHit(RiderWalker w, string role) => new()
  {
    Hit = true,
    Target = role,
    Zone = HitZone.Torso,
    Point = w.RootPos + Vector3.Up * (w.Height * LockTrackHeightFraction)
  };

  private void TeamFail(string why)
  {
    Dbg.Err($"TEAMTEST FAIL: {why}");
    this.GetTree().Quit(1);
  }

  // ---------- Deploy rebuild probe (owner's bug, 2026-11-14) ----------

  private const float DeployTimeoutSeconds = 60f;
  private float _deployT;
  private bool _deployStaged;

  private void DeployFail(string why)
  {
    Dbg.Err($"DEPLOYTEST FAIL: {why}");
    this.GetTree().Quit(1);
  }

  // The reported bug, staged exactly: the scene loads with
  // a one-rider roster (no NPC records), members are added
  // through the lab's own Add path, and the DEPLOY rebuild
  // must field them.
  private void UpdateDeployTest(float dt)
  {
    this._deployT += dt;
    if (this._deployT > DeployTimeoutSeconds) { this.DeployFail("timeout"); return; }
    if (!this._deployStaged)
    {
      this._deployStaged = true;
      if (this._allies.Count != 0) { this.DeployFail($"expected a solo deploy start, got {this._allies.Count} allies"); return; }
      this.AddStoryMember();
      this.AddStoryMember();
      if (TeamRoster.Story.Count != 3) { this.DeployFail($"lab Add path should give 3 roster members, got {TeamRoster.Story.Count}"); return; }
      this.RebuildAlliesForDeploy();
      if (this._allies.Count != 2) { this.DeployFail($"deploy rebuild fielded {this._allies.Count} allies, expected 2"); return; }
      foreach (var a in this._allies)
      {
        if (a.Walker == null || !IsInstanceValid(a.Walker)) { this.DeployFail("rebuilt ally has no live walker"); return; }
        bool capped = false;
        foreach (var cap in this._hit.Riders)
        {
          if (cap.Id == a.Role)
          {
            capped = true;
          }
        }

        if (!capped) { this.DeployFail($"rebuilt ally {a.Role} missing from the hit caps"); return; }
      }
      Dbg.Print($"DEPLOYTEST REBUILD PASS lab-added members take the field: {this._allies[0].Spec.Id} + {this._allies[1].Spec.Id}");
      // A second deploy with an unchanged roster is a
      // no-op: the same walkers stay.
      var w0 = this._allies[0].Walker;
      this.RebuildAlliesForDeploy();
      if (this._allies.Count != 2 || this._allies[0].Walker != w0) { this.DeployFail("unchanged roster rebuilt anyway"); return; }
      Dbg.Print("DEPLOYTEST NOOP PASS an unchanged roster deploys as-is");
      Dbg.Print("DEPLOYTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  // ---------- Tournament bracket probe (Stage D3) ----------

  private float _bracketT;
  private enum BracketPhase { Fight, End }
  private const float BracketTimeoutSeconds = 150f;
  private const float BracketAnchorTolerance = 20f;
  private const float BracketFightSeconds = 8f;
  private const float BracketNpcOffsetX = 30f;
  private const float BracketMoveMin = 2f;
  private const float BracketKillDamage = 99999f;
  private BracketPhase _bracketPhase;
  private bool _bracketStaged;
  private Vector3 _bracketNpcHome;
  private Ally _bracketNpc;   // Medea, team 3 (index 2)
  private Ally _bracketFriend; // Demeter, team 1 (index 0)

  private void BracketFail(string why)
  {
    Dbg.Err($"BRACKETTEST FAIL: {why}");
    this.GetTree().Quit(1);
  }

  // The seeded bracket, by AvailableRiders index: team 1 = [0] (driven) + [4],
  // team 2 = [1] (enemy seat) + [2] (foe seat),
  // team 3 = [3] (hostile NPC record).
  private void SeedBracketTest()
  {
    TeamRoster.Tourney.Clear();
    TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[0]), TeamRoster.Make(RiderSpecs.AvailableRiders[4]) });
    TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[1]), TeamRoster.Make(RiderSpecs.AvailableRiders[2]) });
    TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[3]) });
    TeamRoster.TourneyTeam = 0;
  }

  private void UpdateBracketTest(float dt)
  {
    this._bracketT += dt;
    if (this._bracketT > BracketTimeoutSeconds) { this.BracketFail("timeout"); return; }
    if (!this._bracketStaged)
    {
      this._bracketStaged = true;
      if (!this._bracketActive) { this.BracketFail("bracket not active"); return; }
      if (this._playerSpec.Id != RiderSpecs.AvailableRiders[0].Id || this._enemySpec.Id != RiderSpecs.AvailableRiders[1].Id)
      { this.BracketFail($"seats wrong: player={this._playerSpec.Id} enemy={this._enemySpec.Id}"); return; }
      if (this._foe == null || this._foe.Spec.Id != RiderId.Prometheus)
      { this.BracketFail($"foe seat should host Prometheus, got {this._foe?.Spec.Id.ToString() ?? "none"}"); return; }
      if (this._allies.Count != 2)
      { this.BracketFail($"expected 2 NPC records, got {this._allies.Count}"); return; }
      foreach (var a in this._allies)
      {
        if (a.Spec.Id == RiderId.Demeter)
        {
          this._bracketFriend = a;
        }

        if (a.Spec.Id == RiderId.Medea)
        {
          this._bracketNpc = a;
        }
      }
      if (this._bracketFriend == null || this._bracketFriend.Team != 0)
      { this.BracketFail("Demeter should be a team-1 NPC record"); return; }
      if (this._bracketNpc == null || this._bracketNpc.Team != 2)
      { this.BracketFail("Medea should be a team-3 NPC record"); return; }
      // Muster check: every bracket rider stands at its
      // own team's anchor, not on a fixed pad - the foe
      // seat (Prometheus, team 2) included.
      if (FlatDist(this._foe.Walker.RootPos, TeamAnchor(1)) > BracketAnchorTolerance)
      { this.BracketFail($"foe seat musters off its team anchor: {FlatDist(this._foe.Walker.RootPos, TeamAnchor(1)):F1}u"); return; }
      if (FlatDist(this._bracketNpc.Walker.RootPos, TeamAnchor(2)) > BracketAnchorTolerance)
      { this.BracketFail("Medea musters off the team-3 anchor"); return; }
      if (FlatDist(this._bracketFriend.Walker.RootPos, TeamAnchor(0)) > BracketAnchorTolerance)
      { this.BracketFail("Demeter musters off the team-1 anchor"); return; }
      Dbg.Print("BRACKETTEST STAGE PASS seats host members; NPC records carry teams; musters are per-team");
      // Stage the fight: Medea 30u from the driven rider.
      var s = PadPos(Main.SpawnPads[0]);
      var mp = s + new Vector3(BracketNpcOffsetX, 0f, 0f);
      mp.Y = Main.HeightAt(mp.X, mp.Z);
      this._bracketNpc.Walker.Teleport(mp, -Mathf.Pi / 2f);
      this._bracketNpc.Yaw = -Mathf.Pi / 2f;
      this._bracketNpc.PrevRoot = this._bracketNpc.Walker.RootPos;
      this._bracketNpcHome = mp;
      return;
    }
    this.UpdateEnemyAI(dt);
    if (this._foe != null)
    {
      this.UpdateFoeAI(dt);
    }

    this.UpdateAlliesAI(dt);
    this.UpdateBracketAI(dt);
    this._player.SetDrive(this._playerYaw, 0f);

    if (this._bracketPhase == BracketPhase.Fight)
    {
      // The team filter, checked live: Prometheus's
      // nearest rider is his own teammate Hector (~12u);
      // he must never pick him.
      if (this._foeTargetW == this._enemy) { this.BracketFail("foe seat targeted its own teammate"); return; }
      if (this._bracketT > BracketFightSeconds)
      {
        float moved = FlatDist(this._bracketNpc.Walker.RootPos, this._bracketNpcHome);
        var bracketNpcTarget = this._bracketNpc.TargetW == null ? "none"
          : this.TeamOf(this._bracketNpc.TargetW).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Dbg.Print($"BRACKETTEST fight: npcMoved={moved:F1} bracketShots={this._bracketShots} "
          + $"npcTarget={bracketNpcTarget} playerHp={this._hpPlayer:F0}");
        if (this._bracketNpc.TargetW == null) { this.BracketFail("hostile NPC never picked a target"); return; }
        if (this.TeamOf(this._bracketNpc.TargetW) == 2) { this.BracketFail("hostile NPC targeted its own team"); return; }
        if (moved <= BracketMoveMin && this._bracketShots <= 0) { this.BracketFail("hostile NPC neither moved nor fired"); return; }
        Dbg.Print("BRACKETTEST FIGHT PASS hostile NPC engages another team; the foe seat never targets its teammate");
        this._bracketPhase = BracketPhase.End;
      }
    }
    else if (this._bracketPhase == BracketPhase.End)
    {
      // Last team standing: kill team 2's seats - teams
      // 1 and 3 remain, so no decision yet. Then kill
      // Medea: team 1 alone remains and the arena is
      // announced decided.
      if (!this._enemyDead)
      {
        this.ApplyDamage(this._enemy, BracketKillDamage, DummyHit(this._enemy, Roles.Enemy), Roles.Player);
      }

      if (this._foe != null && !this._foe.Dead)
      {
        this.ApplyDamage(this._foe.Walker, BracketKillDamage, DummyHit(this._foe.Walker, Roles.Foe), Roles.Player);
      }

      if (this._bracketDecided) { this.BracketFail("arena decided with two teams still standing"); return; }
      this.ApplyDamage(this._bracketNpc.Walker, BracketKillDamage, DummyHit(this._bracketNpc.Walker, this._bracketNpc.Role), Roles.Player);
      if (!this._bracketDecided)
      { this.BracketFail($"arena not decided when the second-to-last team fell (decided={this._bracketDecided})"); return; }
      Dbg.Print("BRACKETTEST END PASS last team standing decided exactly when the second-to-last team fell");
      Dbg.Print("BRACKETTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateTeamTest(float dt)
  {
    this._teamT += dt;
    if (!this._teamStaged)
    {
      this._teamStaged = true;
      if (this._allies.Count != 2) { this.TeamFail($"expected 2 allies from the seeded roster, got {this._allies.Count}"); return; }
      Dbg.Print($"TEAMTEST staged: leader slot {this._leaderSlot} {this._playerSpec.Id}, allies {this._allies[0].Spec.Id} + {this._allies[1].Spec.Id}");
      // FORM phase first (owner, 2026-11-15): the
      // leader stands still at the home pad, both
      // followers start AHEAD of him - ally 0 dead ahead,
      // its station dead astern, the hardest case - and
      // must form up behind him without ever displacing
      // him or closing inside the universal separation.
      var hBase = PadPos(Main.SpawnPads[0]);
      var eBase = PadPos(Main.SpawnPads[1]);
      var dir = eBase - hBase; dir.Y = 0; dir = dir.Normalized();
      float face = RiderWalker.YawOf(dir);
      var pPos = hBase; pPos.Y = Main.HeightAt(pPos.X, pPos.Z);
      this._player.Teleport(pPos, face);
      this._playerYaw = face;
      this._teamPlayerHome = this._player.RootPos;
      this._teamMinSep = TeamMinSepUnmeasured;
      var rgt = new Vector3(-dir.Z, 0, dir.X);
      var ap0 = pPos + dir * TeamAllyAhead0; ap0.Y = Main.HeightAt(ap0.X, ap0.Z);
      this._allies[0].Walker.Teleport(ap0, face + Mathf.Pi);
      this._allies[0].Yaw = face + Mathf.Pi;
      this._allies[0].PrevRoot = this._allies[0].Walker.RootPos;
      var ap1 = pPos + dir * TeamAllyAhead1 + rgt * TeamAllySide1; ap1.Y = Main.HeightAt(ap1.X, ap1.Z);
      this._allies[1].Walker.Teleport(ap1, face + Mathf.Pi);
      this._allies[1].Yaw = face + Mathf.Pi;
      this._allies[1].PrevRoot = this._allies[1].Walker.RootPos;
      this._teamPhase = TeamPhase.Forming;
      return;
    }
    this.PassCommandIfNeeded();
    this.UpdateEnemyAI(dt);
    if (this._foe != null)
    {
      this.UpdateFoeAI(dt);
    }

    this.UpdateAlliesAI(dt);
    this._player.SetDrive(this._playerYaw, 0f);

    if (this._teamPhase == TeamPhase.Forming)
    {
      foreach (var a in this._allies)
      {
        this._teamMinSep = Mathf.Min(this._teamMinSep, FlatDist(a.Walker.RootPos, this._player.RootPos));
      }

      if (this._teamT > TeamFormSeconds)
      {
        float drift = FlatDist(this._player.RootPos, this._teamPlayerHome);
        float need = this._player.CollisionRadius + RiderBody.Gap - TeamSepSlack
            + Mathf.Min(this._allies[0].Walker.CollisionRadius, this._allies[1].Walker.CollisionRadius);
        float d0 = FlatDist(this._allies[0].Walker.RootPos, this._player.RootPos);
        float d1 = FlatDist(this._allies[1].Walker.RootPos, this._player.RootPos);
        Dbg.Print($"TEAMTEST form: drift={drift:F2} minSep={this._teamMinSep:F2} (need >= {need:F2}) allyDist={d0:F1}/{d1:F1}");
        if (drift > TeamFormDriftMax) { this.TeamFail("a follower displaced the stationary leader"); return; }
        if (this._teamMinSep < need) { this.TeamFail("a follower closed inside the universal separation"); return; }
        if (d0 > TeamFormReachMax || d1 > TeamFormReachMax) { this.TeamFail("followers did not reach the formation"); return; }
        Dbg.Print("TEAMTEST FORM PASS followers formed up without touching the leader");
        // Re-stage the fight (the original staging).
        var eBase = PadPos(Main.SpawnPads[1]);
        var hBase = PadPos(Main.SpawnPads[0]);
        var dir = hBase - eBase; dir.Y = 0; dir = dir.Normalized();
        var pPos = eBase + dir * TeamFightPlayerOffset; pPos.Y = Main.HeightAt(pPos.X, pPos.Z);
        float face = RiderWalker.YawOf(-dir);
        this._player.Teleport(pPos, face);
        this._playerYaw = face;
        foreach (var a in this._allies)
        {
          var ap = eBase + dir * TeamFightAllyOffset + new Vector3(-dir.Z, 0, dir.X) * (a.Slot == 1 ? -TeamFightAllySide : TeamFightAllySide);
          ap.Y = Main.HeightAt(ap.X, ap.Z);
          a.Walker.Teleport(ap, face);
          a.Yaw = face;
          a.PrevRoot = a.Walker.RootPos;
        }
        this._teamAllyHome0 = this._allies[0].Walker.RootPos;
        this._teamAllyHome1 = this._allies[1].Walker.RootPos;
        this._teamPhase = TeamPhase.Fight;
        this._teamT = 0f;
      }
      return;
    }

    if (this._teamPhase == TeamPhase.Fight && this._teamT > TeamFightSeconds)
    {
      float m0 = FlatDist(this._allies[0].Walker.RootPos, this._teamAllyHome0);
      float m1 = FlatDist(this._allies[1].Walker.RootPos, this._teamAllyHome1);
      Dbg.Print($"TEAMTEST fight: allyMoved={m0:F1}/{m1:F1} allyShots={this._allyShots} enemyShots={this._enemyShots} engaged={this._foe0Engaged}"
        + $" hpE={this._hpEnemy:F0} hpF={(this._foe?.Hp ?? -1):F0} teamHp={this._hpPlayer:F0}/{this._allies[0].Hp:F0}/{this._allies[1].Hp:F0}");
      if (m0 + m1 <= TeamFightMoveMin) { this.TeamFail("allies did not move to engage"); return; }
      if (this._allyShots <= 0) { this.TeamFail("allies never fired"); return; }
      if (!this._foe0Engaged) { this.TeamFail("defender never engaged the team"); return; }
      Dbg.Print("TEAMTEST FIGHT PASS allies closed and fired; the defender engaged the team");
      this.QueueCapture("/tmp/team_fight.png", CaptureTags.TeamFight, CamMode.Chase);
      this.SetTeamOrder(TeamOrder.Hold);
      this._teamHoldPos = this._allies[0].Walker.RootPos + this._allies[1].Walker.RootPos;
      this._teamHoldShots = this._allyShots;
      this._teamPhase = TeamPhase.Hold;
    }
    else if (this._teamPhase == TeamPhase.Hold && this._teamT > TeamHoldSeconds)
    {
      var now = this._allies[0].Walker.RootPos + this._allies[1].Walker.RootPos;
      float drift = (now - this._teamHoldPos).Length();
      Dbg.Print($"TEAMTEST hold: drift={drift:F2} shots {this._teamHoldShots}->{this._allyShots}");
      if (drift > TeamHoldDriftMax) { this.TeamFail("FULL STOP did not freeze the team"); return; }
      if (this._allyShots != this._teamHoldShots) { this.TeamFail("allies fired under FULL STOP"); return; }
      Dbg.Print("TEAMTEST HOLD PASS full stop froze movement and fire");
      this._teamPhase = TeamPhase.PassSetup;
    }
    else if (this._teamPhase == TeamPhase.PassSetup)
    {
      Ally want = null;
      foreach (var a in this._allies)
      {
        if (!a.Dead && (want == null || a.Slot < want.Slot))
        {
          want = a;
        }
      }

      if (want == null) { this.TeamFail("no living ally to take command"); return; }
      this._teamWantSlot = want.Slot;
      this._teamWantSpec = want.Spec.Id;
      this.ApplyDamage(this._player, TeamKillDamage, DummyHit(this._player, Roles.Player), Roles.Enemy);
      if (!this._playerDead) { this.TeamFail("leader death did not register"); return; }
      this._teamPhase = TeamPhase.PassCheck; // the pass lands at the top of the next frame
    }
    else if (this._teamPhase == TeamPhase.PassCheck)
    {
      if (this._leaderSlot != this._teamWantSlot || this._playerSpec.Id != this._teamWantSpec)
      { this.TeamFail($"command pass wrong: leaderSlot={this._leaderSlot} spec={this._playerSpec.Id}, wanted {this._teamWantSlot}/{this._teamWantSpec}"
        + $""); return; }
      if (this._playerDead) { this.TeamFail("the new leader is still flagged dead"); return; }
      Dbg.Print($"TEAMTEST PASS PASS command passed to slot {this._leaderSlot} ({this._playerSpec.Id})");
      this._teamDialog?.Open(this.TeamRows());
      this.QueueCapture("/tmp/team_screen.png", CaptureTags.TeamScreen, CamMode.Chase);
      this._teamPhase = TeamPhase.End;
    }
    else if (this._teamPhase == TeamPhase.End && this._teamT > TeamEndSeconds)
    {
      if (!this._enemyDead)
      {
        this.ApplyDamage(this._enemy, TeamKillDamage, DummyHit(this._enemy, Roles.Enemy), Roles.Player);
      }

      if (this._foe != null && !this._foe.Dead)
      {
        this.ApplyDamage(this._foe.Walker, TeamKillDamage, DummyHit(this._foe.Walker, Roles.Foe), Roles.Player);
      }

      if (!this._missionDone) { this.TeamFail("mission did not complete with both defenders down and the team standing"); return; }
      Dbg.Print("TEAMTEST END PASS mission completed on the team rule");
      Dbg.Print("TEAMTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private const float PartDamageTolerance = 0.01f;

  private static bool AnyPartDamaged(RiderParts parts)
  {
    foreach (var id in new[] { PartId.Head, PartId.Torso, PartId.ArmL, PartId.ArmR, PartId.Gun, PartId.PodL, PartId.PodR, PartId.LegL, PartId.LegR })
    {
      if (parts.Has(id) && parts.HpOf(id) < parts.GetPart(id).MaxHp - PartDamageTolerance)
      {
        return true;
      }
    }

    return false;
  }

  // The firing suites fire ONE weapon per group: their exact
  // expectations (3x12 laser, 2x26 cannon, 8-rocket salvo, 4
  // rockets from one pod) were calibrated on single fits, and
  // the filled default loadouts (owner, 2026-10-31) would move
  // every number without testing anything more. The weapons and
  // break suites therefore start from this range fit; the duel
  // suite and the live game use the real defaults.
  // Weapons-range fixture (2026-11-12): the firing
  // suites (weapons + breakable) calibrate weapon
  // BEHAVIOUR - damage, routing, reactions, salvo counts -
  // on single fits: one energy arm, one ballistic arm, two
  // missile pods. Since the owner's mirrored-symmetry
  // ruling, no shipped rider has that layout (the
  // suites' original body now mirrors energy on both
  // arms), so the suites fit their range loadout on this
  // harness-only spec: the default rider's body numbers with the legacy
  // slot layout. It is not in RiderSpecs.AvailableRiders and never
  // reaches the game; loadout legality on the shipped
  // riders is asserted by LABTEST and the duel suite on
  // the real specs and real defaults.
  private static readonly RiderSpec RangeFixtureSpec = new()
  {
    Id = RiderSpecs.AvailableRiders[0].Id,
    Name = "RANGE FIXTURE",
    Tonnage = 75f,
    JumpCapable = true,
    ModelPath = RiderSpecs.AvailableRiders[0].ModelPath,
    MaxHp = 260f,
    Height = 13f,
    Radius = 2.0f,
    StepTime = 0.46f,
    StepThreshold = 1.7f,
    StepLift = 0.9f,
    Accel = 4.2f,
    BaseSpeed = 4.8f,
    FlipKneePole = false,
    Slots = new[]
      {
            new SlotDef { Id = PartId.ArmL, Display = "LEFT ARM", Type = WeaponSlotType.Energy, MaxWeight = 8f },
            new SlotDef { Id = PartId.ArmR, Display = "RIGHT ARM", Type = WeaponSlotType.Ballistic, MaxWeight = 25f },
            new SlotDef { Id = PartId.PodL, Display = "LEFT POD", Type = WeaponSlotType.Missile, MaxWeight = 21f },
            new SlotDef { Id = PartId.PodR, Display = "RIGHT POD", Type = WeaponSlotType.Missile, MaxWeight = 21f },
        }
  };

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
        else if (this._wShotsFired == 1 && this._wPhaseT > WLaserSecondShotSeconds) { this.FireLaser(this.EnemyAim()); this._wShotsFired++; }
        else if (this._wShotsFired == 2 && this._wPhaseT > WLaserThirdShotSeconds) { this.FireLaser(this.EnemyAim()); this._wShotsFired++; }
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
        if (this._wShotsFired == 0 && this._wPhaseT > WFirstShotSeconds) { this.FireAutocannon(this.EnemyAim()); this._wShotsFired++; }
        else if (this._wShotsFired == 1 && this._wPhaseT > WAcSecondShotSeconds) { this.FireAutocannon(this.EnemyAim()); this._wShotsFired++; }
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
          if (this._hpEnemy != 0f)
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
          if (this._hpPlayer != this._playerSpec.MaxHp || this._hpEnemy != this._enemySpec.MaxHp || this._playerDead || this._enemyDead || this._banner.Visible)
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

                var mz = this.MuzzleForSlot(g.Slot, false);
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

  private void BStep(BreakStep s)
  {
    this._bStep = s;
    this._bT0 = this._bPhaseT;
    this._bFlag1 = false;
    this._bCount1 = 0;
  }

  private float BStepT => (float)(this._bPhaseT - this._bT0);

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
  private void CraftHit(RiderWalker target, PartId partId, float dmg, float weaponWeight = 0f)
  {
    var parts = target == this._player ? this._partsPlayer : this._partsEnemy;
    var hit = new HitModel.Result
    {
      Hit = true,
      Target = target == this._player ? Roles.Player : Roles.Enemy,
      Zone = HitZone.Torso,
      Point = parts.PartAimPoint(partId)
    };
    this.ApplyDamage(target, dmg, hit, target == this._player ? Roles.Enemy : Roles.Player, weaponWeight);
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
          this.CraftHit(this._enemy, PartId.Torso, BTorsoHitDamage, WeaponCatalog.Autocannon.Weight);
          this.CraftHit(this._enemy, PartId.Torso, BTorsoHitDamage, WeaponCatalog.Autocannon.Weight);
          this.CraftHit(this._enemy, PartId.Torso, BTorsoHitDamage, WeaponCatalog.Autocannon.Weight);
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

  // ---------- terrain-test choreography ----------

  private void TFail(string msg)
  {
    Dbg.Err($"TERRAINTEST FAIL: {msg}");
    this.GetTree().Quit(1);
  }

  private const float HeightScanInit = 1e9f; // min/max scan seed, far outside any terrain height
  private const float TtArenaScanExtent = 36f; // the arena grade scan covers the playable core out to this radius
  private const float TtArenaScanStep = 1.5f;  // ... on this grid pitch

  private void TerrainSelfCheck()
  {
    // HeightAt at every grid node must reproduce the stored grid
    // height exactly (bilinear weights are 1/0 at nodes).
    float maxDiff = 0f;
    float half = Main.TerrainSize / 2f;
    float step = (float)Main.TerrainSize / Main.TerrainSegs;
    for (int j = 0; j <= Main.TerrainSegs; j++)
    {
      for (int i = 0; i <= Main.TerrainSegs; i++)
      {
        float d = Mathf.Abs(Main.HeightAt(-half + i * step, -half + j * step)
                          - Main.GridHeightAt(i, j));
        if (d > maxDiff)
        {
          maxDiff = d;
        }
      }
    }

    Dbg.Print($"TERRAIN SELFCHECK nodes={(Main.TerrainSegs + 1) * (Main.TerrainSegs + 1)} maxNodeDiff={maxDiff:F5}");
    // Arena grade scan (the duel-playable core).
    float maxG = 0f; Vector2 atG = Vector2.Zero;
    for (float x = -TtArenaScanExtent; x <= TtArenaScanExtent; x += TtArenaScanStep)
    {
      for (float z = -TtArenaScanExtent; z <= TtArenaScanExtent; z += TtArenaScanStep)
      {
        if (new Vector2(x, z).Length() > TtArenaScanExtent)
        {
          continue;
        }

        float g = TerrainGrade(x, z);
        if (g > maxG) { maxG = g; atG = new Vector2(x, z); }
      }
    }

    Dbg.Print($"TERRAIN ARENA maxGrade={maxG:F3} ({Mathf.RadToDeg(Mathf.Atan(maxG)):F1} deg) at {atG}");
    float hMin = HeightScanInit, hMax = -HeightScanInit;
    for (int j = 0; j <= Main.TerrainSegs; j += 4)
    {
      for (int i = 0; i <= Main.TerrainSegs; i += 4)
      {
        float h = Main.GridHeightAt(i, j);
        hMin = Mathf.Min(hMin, h); hMax = Mathf.Max(hMax, h);
      }
    }

    Dbg.Print($"TERRAIN RANGE min={hMin:F1} max={hMax:F1}");
  }

  // The clearest steep spot the arena offers (the arena is gentle by
  // design - max grade ~0.08 - so take the best clear candidate).
  private const float SlopeMinGrade = 0.045f;
  private const float SlopeMaxGrade = 0.35f;
  private const float SlopeClearance = 6.5f;
  // The slope hunt walks rings inward from the outer
  // radius, this many bearings per ring.
  private const float SlopeRingOuter = 34f;
  private const float SlopeRingInner = 14f;
  private const float SlopeRingStep = 2f;
  private const int SlopeRingSteps = 48;

  private bool FindSlopeSpot(out Vector3 spot, out float uphillYaw)
  {
    spot = Vector3.Zero; uphillYaw = 0f;
    float bestG = SlopeMinGrade;
    bool found = false;
    for (float rad = SlopeRingOuter; rad >= SlopeRingInner; rad -= SlopeRingStep)
    {
      for (int a = 0; a < SlopeRingSteps; a++)
      {
        float ang = a * Mathf.Tau / SlopeRingSteps;
        var p = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
        float g = TerrainGrade(p.X, p.Y);
        if (g <= bestG || g > SlopeMaxGrade)
        {
          continue;
        }

        if (!this.ScatterFree(p, SlopeClearance))
        {
          continue;
        }

        float gx = (Main.HeightAt(p.X + GradeStep, p.Y) - Main.HeightAt(p.X - GradeStep, p.Y)) / (2f * GradeStep);
        float gz = (Main.HeightAt(p.X, p.Y + GradeStep) - Main.HeightAt(p.X, p.Y - GradeStep)) / (2f * GradeStep);
        uphillYaw = RiderWalker.YawOf(new Vector3(gx, 0f, gz).Normalized());
        spot = new Vector3(p.X, Main.HeightAt(p.X, p.Y), p.Y);
        bestG = g;
        found = true;
      }
    }

    return found;
  }

  private enum MissionPhase { WorldAudit, Patrol, Aggro, CapturesPending = 99 }
  private const float MAuditSeconds = 1.2f;
  private const float MBaseFlatTolerance = 0.05f;
  private const float MBaseRingRadius = 20f;
  private const int MBaseRingSteps = 16; // flatness samples around each pad
  private const float MPatrolMinDisplacement = 10f;
  private const float MBaseLeashRadius = 130f;
  private const float MAggroTeleportDistance = 190f;
  private const float MAggroMinApproach = 12f;
  private const float MDumpIntervalSeconds = 0.25f;
  private const float MPatrolSeconds = 25f;
  private const float MAggroSeconds = 15f;
  private const float MTimeoutSeconds = 90f;
  private MissionPhase _mPhase;
  private float _mPhaseT, _mDistE0, _mDistF0, _mDumpT;
  private Vector3 _mEnemyStart, _mFoeStart;
  private float _mMaxDisp, _mMaxHome, _mMaxHomeF, _mAggroD0;

  // Mission front smoke: world facts (size, pad plateau flatness,
  // base buildings), base + vista captures, then 50 s of AI march
  // - both foes must close real distance toward their targets.
  // --longshot-test: the owner's 500u+ repro, staged exactly.
  // The player holds at the home base and fires ONE ballistic
  // volley along the chase axis (pitched up 2 degrees, nothing
  // within the 220u convergence cast - the far-target case).
  // The shell's perpendicular distance to the SIGHT LINE is
  // measured when its along-axis distance reaches 600u: with
  // convergence on the 220u far point it must read the muzzle
  // offset amplified ~2.7x (the sail-over); with parallel fire
  // it reads the bare muzzle offset.
  private enum LongshotPhase { Stage, Fire, Track }
  private const float LsStageSeconds = 1.2f;
  private const float LsFireSeconds = 0.4f;
  private const float LsTimeoutSeconds = 30f;
  private const float LsStagePitch = 0.035f;
  private const float LsRetryPitch = 0.09f;
  private const float LsParallelPitchMax = 0.1f;
  private const float LsShellMinSpeed = 200f;
  private const float LsJudgeDistance = 600f;
  private const float LsMaxPerp = 7f;
  private float _lsT; private LongshotPhase _lsPhase;
  private Projectile _lsProj; private Vector3 _lsOrigin, _lsDir;
  private float _lsLastAlong, _lsLastPerp, _lsDeathAlong;
  private void UpdateLongshotTest(float dt)
  {
    this._lsT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._lsPhase == LongshotPhase.Stage && this._lsT > LsStageSeconds)
    {
      var toEnemy = this._enemy.RootPos - this._player.RootPos; toEnemy.Y = 0f;
      this._playerYaw = RiderWalker.YawOf(toEnemy);
      this._player.TorsoTwist = 0f;
      this._player.AimPitchWide = LsStagePitch;
      this._camMode = CamMode.Chase;
      Dbg.Print($"LONGSHOT staged: distToEnemy={toEnemy.Length():F0}u pitch=2deg");
      this._lsPhase = LongshotPhase.Fire; this._lsT = 0f;
    }
    else if (this._lsPhase == LongshotPhase.Fire && this._lsT > LsFireSeconds)
    {
      this.UpdateCamera(0f);
      var ap = this.TorsoAimPoint();
      if (!this._aimParallel && this._player.AimPitchWide < LsParallelPitchMax)
      {
        // Something pokes into the cast - raise the line
        // once and retry, the case under test is the
        // no-hit one.
        this._player.AimPitchWide = LsRetryPitch; this._lsT = 0f;
        Dbg.Print("LONGSHOT retrying with a higher line (cast was blocked)");
        return;
      }
      int before = this._shots.Count;
      this.FireAutocannon(ap);
      if (this._shots.Count <= before) { Dbg.Err("LONGSHOT FAIL: no shell spawned"); this.GetTree().Quit(1); return; }
      // Track the autocannon shell, not the volley's last
      // shell: the same slot also fires the rider's machine
      // guns, whose shells (85 u/s) burn out at their own
      // 200u range - tracking one of those reads as a
      // vanish at ~200u. (The range test learned this first.)
      this._lsProj = null;
      for (int i = before; i < this._shots.Count; i++)
      {
        if (this._shots[i].Vel.Length() > LsShellMinSpeed)
        {
          this._lsProj = this._shots[i];
        }
      }

      if (this._lsProj == null) { Dbg.Err("LONGSHOT FAIL: no autocannon shell in the volley"); this.GetTree().Quit(1); return; }
      this._lsOrigin = this._cam.GlobalPosition;
      this._lsDir = this._aimDir;
      var rel0 = this._lsProj.GlobalPosition - this._lsOrigin;
      float perp0 = (rel0 - this._lsDir * rel0.Dot(this._lsDir)).Length();
      Dbg.Print($"LONGSHOT fired: parallel={this._aimParallel} muzzlePerp={perp0:F2}u");
      this._lsPhase = LongshotPhase.Track; this._lsT = 0f;
    }
    else if (this._lsPhase == LongshotPhase.Track)
    {
      // The shell now burns out at its 600u range (owner's
      // per-weapon caps), and under llvmpipe a frame can
      // step ~100u of flight - the shell may die between
      // the last sub-600 sample and the next. Judge from
      // the last live sample projected to burnout: death
      // along = along + speed x remaining life (straight
      // flight), perp from that same sample.
      bool gone = this._lsProj == null || this._lsProj.Dead || !this._shots.Contains(this._lsProj);
      if (!gone)
      {
        var rel = this._lsProj.GlobalPosition - this._lsOrigin;
        this._lsLastAlong = rel.Dot(this._lsDir);
        this._lsLastPerp = (rel - this._lsDir * this._lsLastAlong).Length();
        this._lsDeathAlong = this._lsLastAlong + this._lsProj.Vel.Length() * this._lsProj.Life;
      }
      if ((!gone && this._lsLastAlong >= LsJudgeDistance) || (gone && this._lsDeathAlong >= LsJudgeDistance))
      {
        Dbg.Print($"LONGSHOT RESULT along={this._lsLastAlong:F0}u (burnout {(this._lsDeathAlong):F0}u) perp={this._lsLastPerp:F2}u");
        if (this._lsLastPerp > LsMaxPerp) { Dbg.Err("LONGSHOT FAIL: shell off the sight line"); this.GetTree().Quit(1); return; }
        Dbg.Print("LONGSHOT TEST DONE");
        this.GetTree().Quit(0);
      }
      if (gone) { Dbg.Err($"LONGSHOT FAIL: shell died at {this._lsDeathAlong:F0}u, before 600u"); this.GetTree().Quit(1); return; }
      if (this._lsT > LsTimeoutSeconds) { Dbg.Err("LONGSHOT FAIL: timeout"); this.GetTree().Quit(1); }
    }
  }

  // --range-test: per-weapon Range enforcement (owner's rule:
  // a weapon reaches its catalog Range and no further), staged
  // in the Mission world against the stock default loadout with
  // the Sarna MW4 ranges (Large Laser 600, Autocannon 600,
  // LRM 1000):
  //   A: laser at the enemy 1074u away - no damage (600 < 1074)
  //   B: laser at 180u - damage lands (180 < 600)
  //   C: LRM salvo base-to-base at 1074u - clamps to 1000
  //   D: autocannon at the sky - the shell dies at ~600u along
  // Aiming: the chase axis is iterated onto the enemy's chest
  // from the settled camera (3 passes), so the ray is exact.
  private enum RangePhase { FarLaser, CheckFar, StageNear, CheckNear, MissileCheck, TrackShell }
  private const float RgFarSeconds = 1.2f;
  private const float RgChestAimHeight = 7.6f;  // the suite aims at the enemy's chest, this high over his root
  private const float RgHpEpsilon = 0.01f;      // an hp change smaller than this counts as no change in the range verdicts
  private const float RgFarSpotDistance = 600f; // the far staging: the enemy re-spots this far along the home line
  private const float RgNearSpotDistance = 180f; // the near staging distance from the player
  private const float RgNearAngleStepDeg = 15f; // the near search rotates the spot by this per try
  private const float RgLosRayLength = 600f;    // the camera LOS verdict ray
  private const float RgMissilePitch = 0.16f;   // the missile check's staged pitch (clears the laser lane; only the range cap may end the flight)
  private const float RgShellMinSpeed = 200f;   // a shell is the tracked one once it moves faster than this
  private const float RgCheckFarSeconds = 0.6f;
  private const float RgStageNearSeconds = 0.3f;
  private const float RgCheckNearSeconds = 0.6f;
  private const float RgMissileSeconds = 6f;
  private const float RgTrackTimeoutSeconds = 20f;
  private const float RgPhaseTimeoutSeconds = 120f;
  private const float RgBurnoutMinAlong = 540f;
  private const float RgBurnoutMaxAlong = 700f;
  private float _rgT; private RangePhase _rgPhase;
  private float _rgHp0; private Projectile _rgShell; private Vector3 _rgOrigin, _rgDir;
  private float _rgLastAlong; private int _rgTry;
  private bool AimAxisAt(Vector3 p)
  {
    // Yaw is set by teleport (instant, exact - the walker's
    // turn rate would lag a SetDrive target); pitch is then
    // iterated from the settled chase camera, whose boom
    // rides the aim axis, so three passes converge the axis
    // onto the point.
    var pp = this._player.RootPos;
    var flat = new Vector3(p.X - pp.X, 0f, p.Z - pp.Z);
    this._player.Teleport(pp, RiderWalker.YawOf(flat));
    this._playerYaw = RiderWalker.YawOf(flat);
    this._player.TorsoTwist = 0f;
    for (int i = 0; i < 3; i++)
    {
      this.UpdateCamera(0f);
      var d = p - this._cam.GlobalPosition;
      this._player.AimPitchWide = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length());
    }
    this.UpdateCamera(0f);
    this.TorsoAimPoint();
    return true;
  }
  private void UpdateRangeTest(float dt)
  {
    this._rgT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    var chest = this._enemy.RootPos + Vector3.Up * RgChestAimHeight;
    if (this._rgPhase == RangePhase.FarLaser && this._rgT > RgFarSeconds)
    {
      this._camMode = CamMode.Chase;
      float d0 = this._player.RootPos.DistanceTo(this._enemy.RootPos);
      this.AimAxisAt(chest);
      this._rgHp0 = this._hpEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"RANGE A fired: dist={d0:F0} enemyHp={this._rgHp0:F0} (Large Laser range 600 - must NOT reach)");
      this._rgPhase = RangePhase.CheckFar; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.CheckFar && this._rgT > RgCheckFarSeconds)
    {
      if (this._hpEnemy < this._rgHp0 - RgHpEpsilon)
      { Dbg.Err($"RANGE FAIL A: laser damaged the enemy past its range ({this._rgHp0:F0} -> {this._hpEnemy:F0})"); this.GetTree().Quit(1); return; }
      Dbg.Print("RANGE A PASS: no damage beyond range");
      var home = PadWorld(0);
      var dirIn = (home - this._enemy.RootPos); dirIn.Y = 0f; dirIn = dirIn.Normalized();
      var spot = this._enemy.RootPos + dirIn * RgFarSpotDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._player.Teleport(spot, RiderWalker.YawOf(-dirIn));
      this._rgPhase = RangePhase.StageNear; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.StageNear && this._rgT > RgStageNearSeconds)
    {
      // Stage B on open ground: buildings and trees block
      // lanes at random in the mission world, so teleport
      // the enemy around a fan of spots 180u out until the
      // game's own cast (at the weapon's own 600 reach)
      // confirms a clear line to it, then fire.
      float ang = this._rgTry * Mathf.DegToRad(RgNearAngleStepDeg);
      var dirE = (this._enemy.RootPos - this._player.RootPos); dirE.Y = 0f; dirE = dirE.Normalized();
      var spot = this._player.RootPos + dirE.Rotated(Vector3.Up, ang) * RgNearSpotDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._enemy.Teleport(spot, RiderWalker.YawOf(-dirE.Rotated(Vector3.Up, ang)));
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * RgChestAimHeight);
      var los = this._hit.Ray(this._cam.GlobalPosition, this.AimDirWorld(), RgLosRayLength, Roles.Player);
      if (!los.Hit || los.Target != Roles.Enemy)
      {
        if (++this._rgTry > 10) { Dbg.Err("RANGE FAIL B: no clear lane found for staging"); this.GetTree().Quit(1); }
        this._rgT = 0f;
        return;
      }
      this._rgHp0 = this._hpEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"RANGE B fired at 180u (lane try {this._rgTry}), enemyHp={this._rgHp0:F0} (must drop)");
      this._rgPhase = RangePhase.CheckNear; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.CheckNear && this._rgT > RgCheckNearSeconds)
    {
      if (this._hpEnemy > this._rgHp0 - RgHpEpsilon) { Dbg.Err("RANGE FAIL B: laser did no damage inside its range"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE B PASS: hp {this._rgHp0:F0} -> {this._hpEnemy:F0}");
      this._rgHp0 = this._hpEnemy;
      // Re-stage base-to-base (1074u) for the missile
      // clamp: the LRM's Sarna range is 1000, so from the
      // home pad the salvo must fall ~74u short of the
      // enemy base. No lane search - it just must not arrive.
      var homeC = PadWorld(0); homeC.Y = Main.HeightAt(homeC.X, homeC.Z);
      var baseC = PadWorld(1); baseC.Y = Main.HeightAt(baseC.X, baseC.Z);
      var dirC = (baseC - homeC); dirC.Y = 0f; dirC = dirC.Normalized();
      this._player.Teleport(homeC, RiderWalker.YawOf(dirC));
      this._enemy.Teleport(baseC, RiderWalker.YawOf(-dirC));
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * RgChestAimHeight);
      this.FireLrmSalvo(this.TorsoAimPoint());
      Dbg.Print("RANGE C salvo fired base-to-base at 1074u (LRM range 1000 - must fall short)");
      this._rgPhase = RangePhase.MissileCheck; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.MissileCheck && this._rgT > RgMissileSeconds)
    {
      if (this._hpEnemy < this._rgHp0 - RgHpEpsilon) { Dbg.Err("RANGE FAIL C: rockets reached past their range"); this.GetTree().Quit(1); return; }
      if (this._rocketsLaunched == 0) { Dbg.Err("RANGE FAIL C: no rockets launched"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE C PASS: {this._rocketsLaunched} rockets, enemy untouched");
      this._player.AimPitchWide = RgMissilePitch; // climbs clear of the proven laser lane - only the range cap may end this flight
      this.UpdateCamera(0f);
      int before = this._shots.Count;
      this.FireAutocannon(this.TorsoAimPoint());
      if (this._shots.Count <= before) { Dbg.Err("RANGE FAIL D: no shell"); this.GetTree().Quit(1); return; }
      // The volley also fires the rider's machine guns
      // (85 u/s - an early run tracked one of those by
      // mistake and watched IT burn out at its own cap).
      // Track the fast shell: the autocannon's.
      this._rgShell = null;
      for (int i = before; i < this._shots.Count; i++)
      {
        if (this._shots[i].Vel.Length() > RgShellMinSpeed)
        {
          this._rgShell = this._shots[i];
        }
      }

      if (this._rgShell == null) { Dbg.Err("RANGE FAIL D: no autocannon shell in the volley"); this.GetTree().Quit(1); return; }
      Dbg.Print($"RANGE D tracking the autocannon shell (speed {this._rgShell.Vel.Length():F0})");
      this._rgOrigin = this._cam.GlobalPosition; this._rgDir = this._aimDir;
      this._rgPhase = RangePhase.TrackShell; this._rgT = 0f;
    }
    else if (this._rgPhase == RangePhase.TrackShell)
    {
      // The shared step removes a dead shell the same frame
      // it dies, so track the last live along-axis reading
      // and judge the burnout from it.
      bool gone = this._rgShell == null || this._rgShell.Dead || !this._shots.Contains(this._rgShell);
      if (!gone)
      {
        this._rgLastAlong = (this._rgShell.GlobalPosition - this._rgOrigin).Dot(this._rgDir);
        if (this._rgT > RgTrackTimeoutSeconds) { Dbg.Err("RANGE FAIL D: timeout"); this.GetTree().Quit(1); }
      }
      else
      {
        Dbg.Print($"RANGE D: shell end along={this._rgLastAlong:F0}u (autocannon range 600)");
        if (this._rgLastAlong < RgBurnoutMinAlong
          || this._rgLastAlong > RgBurnoutMaxAlong) { Dbg.Err("RANGE FAIL D: burnout off the weapon's range"); this.GetTree().Quit(1); return; }
        Dbg.Print("RANGE TEST DONE");
        this.GetTree().Quit(0);
      }
    }
    if (this._rgT > RgPhaseTimeoutSeconds && this._rgPhase < RangePhase.TrackShell) { Dbg.Err("RANGE FAIL: phase timeout"); this.GetTree().Quit(1); }
  }


  // Thruster leg freeze test (AOT_TERRATEST=14, staged on
  // the open home plaza - no terrace hooks; it outlived the
  // terraced-city removal as its own probe because what it
  // verifies, no steps completing in flight, is generic
  // walker machinery): walk 1.5s, burn to empty, coast and
  // fall, on a 9s cycle. No step may complete from burn
  // start to touchdown, and the rider lands every cycle.
  private int _fzSteps0, _fzStepsFrozen; private float _fzMaxH, _fzMaxY; private bool _fzWasAir;
  private float _fzT; private bool _fzStaged;
  private const float FreezeBackOff = 25f;
  private const float FreezeCycleSeconds = 9f;
  private const float FreezeWalkSeconds = 1.5f;
  private const float FreezeBurnEndSeconds = 4.5f;
  private const float FreezeTotalSeconds = 27.5f;
  private const float FreezeMinJumpHeight = 3f;
  private const float FreezeMaxRootY = 55f;
  private const float FreezeSettleMaxY = 0.7f;

  private void UpdateFreezeTest(float dt)
  {
    if (!this._fzStaged)
    {
      this._fzStaged = true;
      this._fzSteps0 = -1; this._fzStepsFrozen = 0; this._fzMaxH = 0f; this._fzMaxY = 0f; this._fzWasAir = false;
      var hp = Main.SpawnPads[0];
      this._player.Teleport(new Vector3(hp.X, 0f, hp.Y - FreezeBackOff), 0f);
    }
    this._fzT += dt;
    // Cycle timeline (9s each): walk 1.5s, burn to empty
    // (~2.2s), coast/fall the rest.
    float ct = this._fzT % FreezeCycleSeconds;
    int cyc = (int)(this._fzT / FreezeCycleSeconds);
    if (ct < FreezeWalkSeconds) { this._player.SetDrive(1f, 0f); this._player.SetThrust(false); }
    else if (ct < FreezeBurnEndSeconds) { this._player.SetDrive(1f, 0f); this._player.SetThrust(true); }
    else { this._player.SetDrive(1f, 0f); this._player.SetThrust(false); }
    bool air = this._player.Airborne;
    if (air && !this._fzWasAir && cyc == 0 && this._fzSteps0 < 0)
    {
      this._fzSteps0 = this._player.Steps;
    }

    if (air && this._fzSteps0 >= 0)
    {
      this._fzStepsFrozen = Mathf.Max(this._fzStepsFrozen, this._player.Steps - this._fzSteps0);
    }

    this._fzWasAir = air;
    this._fzMaxH = Mathf.Max(this._fzMaxH, this._player.JumpHeight);
    this._fzMaxY = Mathf.Max(this._fzMaxY, this._player.RootPos.Y);
    if (this._fzT > FreezeTotalSeconds)
    {
      Dbg.Print($"FREEZE stepsDuringFlight={this._fzStepsFrozen} maxJumpH={this._fzMaxH:F1} maxRootY={this._fzMaxY:F1} settleY={this._player.RootPos.Y:F1}"
        + $" settleSole={this._player.SoleLevel:F1}");
      // Settled = on the ground HERE, not at an absolute
      // height: the original staging plaza was the flat
      // Harbor floor at 0; on the standard terrain the
      // rider ends wherever the cycles carried it, so the
      // settle term reads the ground under its feet.
      float groundY = Main.HeightAt(this._player.RootPos.X, this._player.RootPos.Z);
      if (this._fzSteps0 >= 0 && this._fzStepsFrozen == 0 && this._fzMaxH > FreezeMinJumpHeight && this._fzMaxY < FreezeMaxRootY && !this._player.Airborne
        && this._player.RootPos.Y <= groundY + FreezeSettleMaxY)
      { Dbg.Print("FREEZE PASS: no steps in flight, no altitude ratchet, lands every cycle"); this.GetTree().Quit(0); return; }
      Dbg.Err("FREEZE FAIL"); this.GetTree().Quit(1);
    }
  }

  private void UpdateMissionTest(float dt)
  {
    this._mPhaseT += dt;
    if (this._mPhase == MissionPhase.WorldAudit && this._mPhaseT > MAuditSeconds)
    {
      Dbg.Print($"MISSION WORLD size={Main.TerrainSize} segs={Main.TerrainSegs} bound={WorldConfig.WorldBound}");
      for (int i = 0; i < Main.SpawnPads.Length; i++)
      {
        var pad = Main.SpawnPads[i];
        float hc = Main.HeightAt(pad.X, pad.Y);
        float dev = 0f;
        for (int k = 0; k < MBaseRingSteps; k++)
        {
          float a = k / (float)MBaseRingSteps * Mathf.Tau;
          dev = Mathf.Max(dev, Mathf.Abs(Main.HeightAt(pad.X + Mathf.Cos(a) * MBaseRingRadius, pad.Y + Mathf.Sin(a) * MBaseRingRadius) - hc));
        }
        Dbg.Print($"MISSION BASE {i} pad=({pad.X:F0},{pad.Y:F0}) h={hc:F2} maxDevR20={dev:F3}");
        if (dev > MBaseFlatTolerance) { Dbg.Err("MISSION FAIL: base plateau not flat"); this.GetTree().Quit(1); return; }
      }
      this._mDistE0 = this._enemy.RootPos.DistanceTo(this._player.RootPos);
      this._mDistF0 = this._foe != null ? this._foe.Walker.RootPos.DistanceTo(this._player.RootPos) : 0f;
      this._mEnemyStart = this._enemy.RootPos; this._mFoeStart = this._foe?.Walker.RootPos ?? Vector3.Zero;
      Dbg.Print($"MISSION PATROL start: enemy distToPlayer={this._mDistE0:F0} foe distToPlayer={this._mDistF0:F0}");
      this.QueueCapture(ProofDir + "mission_base.png", CaptureTags.MBase, CamMode.MissionBase, () =>
            this.QueueCapture(ProofDir + "mission_vista.png", CaptureTags.MVista, CamMode.MissionVista, () =>
            this.QueueCapture(ProofDir + "gate_sky.png", CaptureTags.GSky, CamMode.Gatesky, () =>
            {
              // AOT_SLOPE=1: two extra staged portraits of the
              // center relief (the owner's streaked-mountains
              // screenshot), then quit - the patrol/aggro
              // phases below are not part of a portrait run.
              if (EnvVars.Flag(EnvVars.Slope))
              {
                this.QueueCapture(ProofDir + "slope_vista.png", CaptureTags.SlopeVista, CamMode.SlopeVista, () =>
                    this.QueueCapture(ProofDir + "slope_close.png", CaptureTags.SlopeClose, CamMode.SlopeClose, () =>
                    { Dbg.Print("SLOPE SHOTS DONE"); this.GetTree().Quit(0); }));
                return;
              }
              this._mPhase = MissionPhase.Patrol; this._mPhaseT = 0f;
            })));
      this._mPhase = MissionPhase.CapturesPending;
    }
    else if (this._mPhase == MissionPhase.Patrol)
    {
      // Patrol phase: the player holds at home, 1074u away.
      // Both defenders must MOVE (patrol) yet STAY at their
      // own bases - the old march assertion is inverted.
      this._player.SetDrive(this._playerYaw, 0f);
      this.UpdateEnemyAI(dt);                 // test branches drive the AI themselves (cf. FFA test)
      if (this._foe != null)
      {
        this.UpdateFoeAI(dt);
      }
      // Ground-contact audit (owner, 2026-11-15: patrolling
      // riders' legs "don't touch the ground"): planted feet
      // must read toe AND heel at ~0; swing feet show their
      // clearance and the patrol speed for context.
      this._mDumpT += dt;
      if (this._mDumpT > MDumpIntervalSeconds)
      {
        this._mDumpT = 0f;
        this.AuditPatrol("ENEMY", this._enemy, this._partsEnemy);
        if (this._foe != null)
        {
          this.AuditPatrol("FOE", this._foe.Walker, this._foe.Parts);
        }
      }
      this._mMaxDisp = Mathf.Max(this._mMaxDisp, this._enemy.RootPos.DistanceTo(this._mEnemyStart));
      this._mMaxHome = Mathf.Max(this._mMaxHome, this._enemy.RootPos.DistanceTo(PadWorld(1)));
      if (this._foe != null)
      {
        this._mMaxHomeF = Mathf.Max(this._mMaxHomeF, this._foe.Walker.RootPos.DistanceTo(PadWorld(2)));
      }

      if (this._mPhaseT > MPatrolSeconds)
      {
        Dbg.Print($"MISSION PATROL end: enemy maxDisp={this._mMaxDisp:F0}u maxDistFromHome={this._mMaxHome:F0}u; foe maxDistFromHome={this._mMaxHomeF:F0}u");
        if (this._mMaxDisp < MPatrolMinDisplacement) { Dbg.Err("MISSION FAIL: enemy did not patrol"); this.GetTree().Quit(1); return; }
        if (this._mMaxHome > MBaseLeashRadius
          || this._mMaxHomeF > MBaseLeashRadius) { Dbg.Err("MISSION FAIL: a defender left its base"); this.GetTree().Quit(1); return; }
        // Aggro phase: put the player 190u from the enemy
        // base - inside the 260u aggro ring - and watch the
        // defender come out to fight.
        var home = PadWorld(1);
        var dirIn = (Vector3.Zero - home); dirIn.Y = 0f; dirIn = dirIn.Normalized();
        var spot = home + dirIn * MAggroTeleportDistance;
        spot.Y = Main.HeightAt(spot.X, spot.Z);
        this._player.Teleport(spot, RiderWalker.YawOf(-dirIn));
        this._mAggroD0 = this._enemy.RootPos.DistanceTo(this._player.RootPos);
        Dbg.Print($"MISSION AGGRO start: player teleported, enemy distToPlayer={this._mAggroD0:F0}");
        this._mPhase = MissionPhase.Aggro; this._mPhaseT = 0f;
      }
    }
    else if (this._mPhase == MissionPhase.Aggro)
    {
      this._player.SetDrive(this._playerYaw, 0f);
      this.UpdateEnemyAI(dt);
      if (this._foe != null)
      {
        this.UpdateFoeAI(dt);
      }

      if (this._mPhaseT > MAggroSeconds)
      {
        float dE = this._enemy.RootPos.DistanceTo(this._player.RootPos);
        Dbg.Print($"MISSION AGGRO end: enemy distToPlayer {this._mAggroD0:F0}->{dE:F0}");
        if (dE > this._mAggroD0 - MAggroMinApproach) { Dbg.Err("MISSION FAIL: defender did not engage the player"); this.GetTree().Quit(1); return; }
        Dbg.Print("MISSION TEST DONE");
        this.GetTree().Quit(0);
      }
    }
    if (this._mPhaseT > MTimeoutSeconds && this._mPhase != MissionPhase.CapturesPending) { Dbg.Err("MISSION FAIL: timeout"); this.GetTree().Quit(1); }
  }

  private void AuditPatrol(string tag, RiderWalker w, RiderParts parts)
  {
    var joints = w.DebugLegJoints();
    var fwdW = RiderWalker.HeadingVec(w.LegsYaw);
    for (int i = 0; i < 2; i++)
    {
      PartId partId = i == 0 ? PartId.LegL : PartId.LegR;
      string side = i == 0 ? "L" : "R";
      if (joints[i].Item5)
      {
        var pg = parts.FootPitchGaps(partId, joints[i].Item4, fwdW);
        Dbg.Print($"PATROL {tag} {side} PLANTED toe={pg.Toe:F3} heel={pg.Heel:F3} soleDiff={w.MaxPlantedDiff():F3} speed={w.Speed:F2}");
      }
      else
      {
        float gap = parts.FootVisualGap(partId);
        Dbg.Print($"PATROL {tag} {side} SWING clearance={gap:F3} stepT={joints[i].Item6:F2} speed={w.Speed:F2}");
      }
    }
  }

  private enum TerrainPhase { Vista, SlopeClimb, DuelFrame, Run, Fly, CapturesPending = 99 }
  private const float FlyInputStep = 0.016f; // the fixed input frame the fly test feeds ApplyPlayerInput
  private enum FlyStage { Settle, FullBurn, Descend, PartialRecharge, PartialBurn, FullRecharge }

  private const int TPhaseTimeoutSeconds = 45;
  private const float TVistaCaptureSeconds = 0.8f;
  private const float TSlopeCaptureSeconds = 0.8f;
  private const float TSlopeDriveSpeed = 2.2f;
  private const float TSlopeEnemyPosZ = -16f;
  private const float TPlantedDiffMax = 0.08f;
  private const float TDuelAheadDistance = 30f;
  private const float TDuelClamp = 60f;
  private const float TDuelSettleSeconds = 1.2f;
  private const float TSpawnZ = 34f;
  private const float TRunReadyFraction = 0.95f;
  private const float TRunMarkTimeoutSeconds = 5.5f;
  private const float TRunSegmentSeconds = 2.2f;
  private const float TRunMinSpeed = 11.4f;
  private const float TRunMaxSplit = 10f;
  private const double TFlyPhaseTimeoutSeconds = 26.0;
  private const float TFlySettleSeconds = 0.6f;
  private const float TFlyUnfittedLiftMax = 0.05f;
  private const float TFlyParkHeight = 12f;
  private const double TFlyParkDelaySeconds = 0.3;
  private const float TFlyLateralTolerance = 0.05f;
  private const float TFlyParkPos = 60f;
  private const float TFlyParkMinX = -50f;
  private const float TFlyDescendSeconds = 3.4f;
  private const float TFlyMinApex = 14f;
  private const float TFlyMinBurnSpeed = 6.5f;
  private const float TFlyMinBurnDistance = 8.5f;
  private const float TFlyPartialCharge = 0.45f;
  private const float TFlyPartialSeenMin = 0.5f;
  private const float TFlyPartialMinApex = 3f;
  private const float TFlyPartialMargin = 4f;
  private const float TFlyFullCharge = 0.999f;
  private const float GrassSettleSeconds = 2.0f;
  private const int GrassMinInstances = 100;
  private const float PhotoFpsWarmupSeconds = 0.5f;
  private const float PhotoSettleSeconds = 2.5f;
  private const float GaitDumpStartSeconds = 0.6f;
  private const float GaitDumpIntervalSeconds = 0.25f;
  private const float GaitCaptureSeconds = 1.9f;

  private void UpdateTerrainTest(float dt)
  {
    this._tPhaseT += dt;
    if (this._tPhaseT > TPhaseTimeoutSeconds) { this.TFail($"phase {(int)this._tPhase} timeout"); return; }
    switch (this._tPhase)
    {
      case TerrainPhase.Vista: // vista over the whole valley, then move to the slope
        this._player.SetDrive(0f, 0f);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._tPhaseT > TVistaCaptureSeconds)
        {
          this.QueueCapture(ProofDir + "env_detail_building.png", CaptureTags.TDetB, CamMode.DetailBuilding, () =>
                    this.QueueCapture(ProofDir + "env_detail_tree.png", CaptureTags.TDetT, CamMode.DetailTree, () =>
                    this.QueueCapture(ProofDir + "terrain_vista.png", CaptureTags.TVista, CamMode.Vista, () =>
                    {
                      if (!this.FindSlopeSpot(out var spot, out float yaw))
                      {
                        this.TFail("no slope spot found in the arena");
                        return;
                      }
                      this._tSlopeYaw = yaw;
                      this._player.Teleport(spot, yaw);
                      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, TSlopeEnemyPosZ), TSlopeEnemyPosZ), Mathf.Pi);
                      Dbg.Print($"TERRAIN SLOPE spot={spot} grade={TerrainGrade(spot.X, spot.Z):F3} uphillYaw={Mathf.RadToDeg(yaw):F1}deg");
                      this._tPhase = TerrainPhase.SlopeClimb; this._tPhaseT = 0; this._tStrideLogged = false;
                    })));
          this._tPhase = TerrainPhase.CapturesPending; // wait for the capture callback
        }
        break;
      case TerrainPhase.SlopeClimb: // climb the slope; capture mid-stride, check contact
        this._player.SetDrive(this._tSlopeYaw, TSlopeDriveSpeed);
        this._enemy.SetDrive(Mathf.Pi, 0f);
        if (this._tPhaseT > TSlopeCaptureSeconds && this._player.ConsumeStepMidCross() && !this._tStrideLogged)
        {
          this._tStrideLogged = true;
          Dbg.Print($"TERRAIN STRIDE analytic {this._player.FootReport(false)}");
          Dbg.Print($"TERRAIN STRIDE engine   {this._player.FootReport(true)}");
          this.QueueCapture(ProofDir + "terrain_stride.png", CaptureTags.TStride, CamMode.SlopeSide, () =>
                    {
                      float md = this._player.MaxPlantedDiff();
                      Dbg.Print($"TERRAIN STRIDE maxPlantedDiff={md:F3}");
                      if (md > TPlantedDiffMax) { this.TFail($"planted diff {md:F3} > 0.08 on arena slope"); return; }
                      // Ground-level duel shot: Hector 30u ahead of the player.
                      var fwd = RiderWalker.HeadingVec(this._player.LegsYaw);
                      var epos = this._player.RootPos + fwd * TDuelAheadDistance;
                      epos.X = Mathf.Clamp(epos.X, -TDuelClamp, TDuelClamp);
                      epos.Z = Mathf.Clamp(epos.Z, -TDuelClamp, TDuelClamp);
                      epos.Y = Main.HeightAt(epos.X, epos.Z);
                      this._enemy.Teleport(epos, RiderWalker.YawOf(-fwd));
                      this._player.SetDrive(this._player.LegsYaw, 0f);
                      this._tPhase = TerrainPhase.DuelFrame; this._tPhaseT = 0;
                    });
        }
        break;
      case TerrainPhase.DuelFrame: // settle, then the ground-level duel frame + render info
        this._player.SetDrive(this._player.LegsYaw, 0f);
        this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
        if (this._tPhaseT > TDuelSettleSeconds)
        {
          this.QueueCapture(ProofDir + "terrain_duel.png", CaptureTags.TDuel, CamMode.GroundDuel, () =>
                    {
                      var vp = this.GetViewport();
                      Dbg.Print($"TERRAIN RENDER drawCalls={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.DrawCallsInFrame)} "
                        + $"prims={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame)} "
                        + $"objects={vp.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.ObjectsInFrame)}");
                      // RUN phase setup: back to the flat spawn, facing -Z.
                      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
                      this._tRunFrom = this._player.RootPos;
                      this._tPhase = TerrainPhase.Run; this._tPhaseT = 0;
                    });
          this._tPhase = TerrainPhase.CapturesPending;
        }
        break;
      case TerrainPhase.Run: // RUN: full run-mode speed (walk x RunFactor) - gait must hold.
                             // Speed is judged on the steady-state segment (after the
                             // 4.2 u/s^2 acceleration ramp), not the whole window.
        this._player.SetDrive(0f, this._playerSpec.MaxSpeed * RunFactor);
        this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
        // Steady segment starts once the rider is actually at
        // run speed (spec Accel varies 2.4-4.2 across the roster;
        // a fixed 2.0s mark measured the acceleration ramp of the
        // slow-Accel riders and failed them on speed alone).
        if (this._tRunMark < 0f && (this._player.Speed >= TRunReadyFraction * this._playerSpec.MaxSpeed * RunFactor
          || this._tPhaseT > TRunMarkTimeoutSeconds)) { this._tRunFrom = this._player.RootPos; this._tRunMark = (float)this._tPhaseT; }
        if (this._tRunMark >= 0f) // stance audit: how far apart do the feet get at run speed?
        {
          var j = this._player.DebugLegJoints();
          var fwdR = new Vector3(Mathf.Sin(this._player.LegsYaw), 0f, Mathf.Cos(this._player.LegsYaw));
          var rgtR = new Vector3(fwdR.Z, 0f, -fwdR.X);
          var rel = j[1].Item4 - j[0].Item4;
          this._tRunMaxSplit = Mathf.Max(this._tRunMaxSplit, Mathf.Abs(rel.Dot(fwdR)));
          this._tRunMaxLat = Mathf.Max(this._tRunMaxLat, Mathf.Abs(rel.Dot(rgtR)));
        }
        if (this._tRunMark >= 0f && this._tPhaseT - this._tRunMark > TRunSegmentSeconds)
        {
          var d = new Vector2(this._player.RootPos.X - this._tRunFrom.X, this._player.RootPos.Z - this._tRunFrom.Z).Length();
          float avg = d / ((float)this._tPhaseT - this._tRunMark);
          Dbg.Print($"RUNTEST steadySpeed={avg:F2} (cmd {this._playerSpec.MaxSpeed * RunFactor:F1}) segDist={d:F1} maxSlide={this._player.MaxSlide:F4}"
            + $" maxPlantedDiff={this._player.MaxPlantedDiff():F3} maxAnkleSplit={this._tRunMaxSplit:F2} maxAnkleLat={this._tRunMaxLat:F2}");
          if (this._tRunMaxSplit > TRunMaxSplit) { this.TFail($"run ankle split {this._tRunMaxSplit:F2} > 10 (legs spread)"); return; }
          if (avg < TRunMinSpeed) { this.TFail($"run steady speed {avg:F2} < 11.4"); return; }
          if (this._player.MaxPlantedDiff() > TPlantedDiffMax) { this.TFail($"run planted diff {this._player.MaxPlantedDiff():F3} > 0.08"); return; }
          Dbg.Print("RUNTEST PASS run-mode speed reached, gait contact holds");
          // FLY setup: flat spawn, jets fitted, tanks full.
          this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
          this._player.JumpJets = true;
          this._player.JumpCharge = 1f;
          this._playerYaw = 0f;
          this._tJumpApex = 0f; this._tApex2 = 0f; this._tJumpTried = false; this._tJumpStage = FlyStage.Settle; this._tParked = false;
          this._tPhase = TerrainPhase.Fly; this._tPhaseT = 0;
        }
        break;
      case TerrainPhase.Fly: // FLY: hold-to-thrust - burn, flyover, descent, partial burn, recharge.
        if (this._tJumpStage == FlyStage.FullBurn)
        {
          this.ApplyPlayerInput(FlyInputStep, true, false, false, false, false); // W held: drive + jet push
        }
        else
        {
          this._player.SetDrive(0f, 0f);
        }

        this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
        if (this._tJumpStage >= FlyStage.FullBurn && this._tJumpStage <= FlyStage.Descend)
        {
          float hgtNow = this._player.RootPos.Y - this._tJumpGround;
          if (hgtNow > this._tJumpApex)
          {
            this._tJumpApex = hgtNow;
          }
        }
        if (this._tJumpStage == FlyStage.PartialBurn)
        {
          float hgtNow = this._player.RootPos.Y - this._tJumpGround;
          if (hgtNow > this._tApex2)
          {
            this._tApex2 = hgtNow;
          }
        }
        if (this._tPhaseT > TFlyPhaseTimeoutSeconds)
        { this.TFail($"FLYTEST timeout in stage {(int)this._tJumpStage} (charge {this._player.JumpCharge:F2}, h {this._player.JumpHeight:F1})"); return; }
        switch (this._tJumpStage)
        {
          case FlyStage.Settle: // settle; the unfitted Hector must not lift even with thrust commanded
            this._enemy.SetThrust(true);
            if (this._tPhaseT > TFlySettleSeconds)
            {
              if (this._enemy.JumpHeight > TFlyUnfittedLiftMax) { this.TFail("Hector lifted without jets"); return; }
              this._enemy.SetThrust(false);
              this._tJumpGround = this._player.RootPos.Y;
              this._tFlyStart = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
              this._player.SetThrust(true);
              this._tJumpStage = FlyStage.FullBurn;
            }
            break;
          case FlyStage.FullBurn: // full burn, W held - climb past enemy height while the jets push forward
            if (!this._tParked && this._player.JumpHeight > TFlyParkHeight)
            {
              this._tJumpXZ = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
              this._enemy.Teleport(new Vector3(this._tJumpXZ.X, Main.HeightAt(this._tJumpXZ.X, this._tJumpXZ.Y), this._tJumpXZ.Y), 0f);
              this._tJumpMarkT = (float)this._tPhaseT; this._tParked = true;
            }
            if (this._tParked && this._tPhaseT > this._tJumpMarkT + TFlyParkDelaySeconds && this._enemy.RootPos.X > TFlyParkMinX)
            {
              var nowXZ = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
              // forward flight moves the rider; the flyover check is LATERAL push only
              if (Mathf.Abs(nowXZ.X - this._tJumpXZ.X) > TFlyLateralTolerance) { this.TFail("flyover pushed the flying rider sideways"); return; }
              this._enemy.Teleport(new Vector3(TFlyParkPos, Main.HeightAt(TFlyParkPos, TFlyParkPos), TFlyParkPos), 0f);
            }
            if (this._player.JumpCharge <= 0f)
            {
              this._tBurnDist = new Vector2(this._player.RootPos.X - this._tFlyStart.X, this._player.RootPos.Z - this._tFlyStart.Y).Length();
              this._tBurnSpeed = this._player.Speed;
              this._player.SetThrust(false);
              this._tJumpStage = FlyStage.Descend;
            }
            break;
          case FlyStage.Descend: // tanks empty: gravity takes it back down
            if (this._player.JumpHeight <= 0f && this._tPhaseT > TFlyDescendSeconds)
            {
              Dbg.Print($"FLYTEST burn apex={this._tJumpApex:F1} burnDist={this._tBurnDist:F1} burnEndSpeed={this._tBurnSpeed:F1}");
              if (this._tJumpApex < TFlyMinApex) { this.TFail($"full-burn apex {this._tJumpApex:F1} < 14 - cannot clear an enemy"); return; }
              // The push is judged on SPEED at burn end:
              // walk alone caps at 4.2; jets+W must read
              // ~7.2 (the accel ramp eats the distance
              // signal: 9.1u with push vs ~7.1 without).
              if (this._tBurnSpeed < TFlyMinBurnSpeed)
              { this.TFail($"burn-end speed {this._tBurnSpeed:F1} < 6.5 - thrusters did not push the rider forward"); return; }
              if (this._tBurnDist < TFlyMinBurnDistance) { this.TFail($"burn travel {this._tBurnDist:F1} < 8.5"); return; }
              this._tJumpStage = FlyStage.PartialRecharge;
            }
            break;
          case FlyStage.PartialRecharge: // partial recharge -> a shorter, lower flight
            if (this._player.JumpCharge >= TFlyPartialCharge) { this._player.SetThrust(true); this._tJumpStage = FlyStage.PartialBurn; }
            break;
          case FlyStage.PartialBurn: // partial burn spent -> descend and land
            if (this._tApex2 > TFlyPartialSeenMin && this._player.JumpHeight <= 0f)
            {
              this._player.SetThrust(false);
              Dbg.Print($"FLYTEST partial apex={this._tApex2:F1} (full {this._tJumpApex:F1})");
              if (this._tApex2 < TFlyPartialMinApex) { this.TFail($"partial-charge flight too low ({this._tApex2:F1})"); return; }
              if (this._tApex2 > this._tJumpApex - TFlyPartialMargin)
              { this.TFail($"partial flight ({this._tApex2:F1}) not lower than full ({this._tJumpApex:F1})"); return; }
              this._tJumpStage = FlyStage.FullRecharge;
            }
            break;
          case FlyStage.FullRecharge: // full recharge on the ground completes the contract
            if (this._player.JumpCharge >= TFlyFullCharge)
            {
              Dbg.Print("FLYTEST PASS hold-to-fly: full burn clears enemy height with forward push and no flyover shove, "
                + "empty tanks descend, partial charge flies lower, ground recharge refills");
              Dbg.Print("TERRAINTEST DONE");
              this.GetTree().Quit(0);
              this._tPhase = TerrainPhase.CapturesPending;
            }
            break;
        }
        break;
    }
  }

  // ---------- captures / camera ----------

  // Photoreal probe driver: settle, capture the overview and the
  // ground frame, report draw calls / primitives / fps (fps on
  // this GPU-less VM is llvmpipe software rendering - the number
  // that matters is measured on the owner's laptop).
  // TEMP probe (square-grass report): census the hero-clump
  // MultiMesh - which sub-mesh it carries, its AABB and tri
  // count - then capture one instance close, from directly
  // above, and the field from a chase-like elevation.
  private void UpdateGrassShot(float dt)
  {
    this._photoT += dt;
    if (this._grassStaged || this._photoT < GrassSettleSeconds)
    {
      return;
    }

    this._grassStaged = true;
    MultiMeshInstance3D found = null;
    var stack = new System.Collections.Generic.Stack<Node>();
    stack.Push(this);
    while (stack.Count > 0)
    {
      var n = stack.Pop();
      if (n is MultiMeshInstance3D mm && mm.Multimesh != null
          && mm.Multimesh.InstanceCount >= GrassMinInstances) { found = mm; break; }
      foreach (var c in n.GetChildren())
      {
        stack.Push(c);
      }
    }
    if (found == null) { Dbg.Err("GRASSSHOT FAIL: no clump multimesh found"); this.GetTree().Quit(1); return; }
    var m = found.Multimesh;
    var am = m.Mesh as ArrayMesh;
    long tris = 0;
    if (am != null)
    {
      for (int i = 0; i < am.GetSurfaceCount(); i++)
      {
        var verts = am.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var idx = am.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Index].AsInt32Array();
        tris += (idx.Length > 0 ? idx.Length : verts.Length) / 3;
      }
    }

    Dbg.Print($"GRASSSHOT instances={m.InstanceCount} meshAabb={m.Mesh.GetAabb()} trisPerInstance={tris} surfaces={(am != null ? am.GetSurfaceCount() : -1)}");
    var t0 = m.GetInstanceTransform(0);
    var t5 = m.GetInstanceTransform(5);
    Dbg.Print($"GRASSSHOT inst0 pos={t0.Origin} scale={t0.Basis.Scale} inst5 pos={t5.Origin} scale={t5.Basis.Scale}");
    this._grassPos = t5.Origin;
    this.QueueCapture(ProofDir + "grass_close.png", CaptureTags.GClose, CamMode.GrassClose, () =>
        this.QueueCapture(ProofDir + "grass_top.png", CaptureTags.GTop, CamMode.GrassTop, () =>
        this.QueueCapture(ProofDir + "grass_field.png", CaptureTags.GField, CamMode.GrassField, () =>
        {
          Dbg.Print("GRASSSHOT DONE");
          this.GetTree().Quit(0);
        })));
  }

  private enum PhotoPhase { Settle, Capture }

  private void UpdatePhotoTest(float dt)
  {
    this._photoT += dt;
    if (this._photoT > PhotoFpsWarmupSeconds) { this._fpsSum += (float)Engine.GetFramesPerSecond(); this._fpsN++; }
    if (this._photoPhase == PhotoPhase.Settle && this._photoT > PhotoSettleSeconds)
    {
      this._photoPhase = PhotoPhase.Capture;
      this.QueueCapture(ProofDir + "photo_tuft.png", CaptureTags.PTuft, CamMode.PhotoTuft, () =>
            this.QueueCapture(ProofDir + "photo_overview.png", CaptureTags.POver, CamMode.PhotoOver, () =>
                this.QueueCapture(ProofDir + "photo_ground.png", CaptureTags.PGround, CamMode.PhotoGround, () =>
                {
                  long draws = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
                  long prims = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
                  Dbg.Print($"PHOTO STATS drawCalls={draws} primitives={prims} avgFps={(this._fpsN > 0 ? this._fpsSum / this._fpsN : 0f):F1}"
                    + $" (llvmpipe - not representative)");
                  Dbg.Print("PHOTO DONE");
                  this.GetTree().Quit();
                })));
    }
  }

  // Gait dev-shot driver: the enemy AI advances on the idle
  // player on its own; capture it mid-stride from the side.
  private void UpdateGaitShot(float dt)
  {
    this._gaitT += dt;
    // Lateral audit, continuous: hip/knee/ankle laterals in the
    // enemy's facing frame, dumped through the whole stride so
    // the worst inward instant is visible, not just one sample.
    this._gaitDumpT += dt;
    if (this._gaitT > GaitDumpStartSeconds && this._gaitDumpT > GaitDumpIntervalSeconds)
    {
      this._gaitDumpT = 0f;
      var fwd = new Vector3(Mathf.Sin(this._enemy.LegsYaw), 0f, Mathf.Cos(this._enemy.LegsYaw));
      var right = new Vector3(fwd.Z, 0f, -fwd.X);
      foreach (var (legName, hip, knee, ankle, planted, stepT) in this._enemy.DebugLegJoints())
      {
        float Lat(Vector3 p) => (p - this._enemy.RootPos).Dot(right);
        Dbg.Print($"GAITDBG t={this._gaitT:F2} {legName}: hipLat={Lat(hip):F3} kneeLat={Lat(knee):F3} "
          + $"ankleLat={Lat(ankle):F3} planted={planted} stepT={stepT:F2}");
      }
      // Ground-contact audit (owner, 2026-11-15: "legs don't
      // touch the ground, gap between leg and shadow"): the
      // walker's sole-point error next to the VISUAL foot
      // bottom (lowest skinned foot vertex vs the terrain
      // under it), so a solver error and a bind/geometry
      // mismatch read as different numbers.
      Dbg.Print($"GAITDBG t={this._gaitT:F2} CONTACT soleDiffMax={this._enemy.MaxPlantedDiff():F3} " +
          $"footGapL={this._partsEnemy.FootVisualGap(PartId.LegL):F3} footGapR={this._partsEnemy.FootVisualGap(PartId.LegR):F3}");
      var joints = this._enemy.DebugLegJoints();
      var fwdW = RiderWalker.HeadingVec(this._enemy.LegsYaw);
      for (int i = 0; i < 2; i++)
      {
        if (!joints[i].Item5)
        {
          continue; // planted legs only
        }

        var pg = this._partsEnemy.FootPitchGaps(i == 0 ? PartId.LegL : PartId.LegR, joints[i].Item4, fwdW);
        Dbg.Print($"GAITDBG t={this._gaitT:F2} PITCH {(i == 0 ? "L" : "R")}: toeGap={pg.Toe:F3} heelGap={pg.Heel:F3}");
      }
    }
    if (this._gaitT > GaitCaptureSeconds && this._camMode != CamMode.EnemySide && this._camMode != CamMode.EnemyFront)
    {
      this.QueueCapture(ProofDir + "gait_hector.png", CaptureTags.Gait, CamMode.EnemySide, () =>
                this.QueueCapture(ProofDir + "gait_hector_front.png", CaptureTags.GaitF, CamMode.EnemyFront, () => this.GetTree().Quit()));
    }
  }

  // ---------- SFX pool probe ----------
  // Owner (2026-11-23): the laser sound sometimes disappears
  // under quick intermittent fire. The pool was round-robin:
  // after 10 further PlaySfx calls (steps, hits, NPC fire -
  // all one pool) the wrap reassigned the laser's player
  // mid-clip. Stage it: fire the laser, then burst 12 more
  // sounds; the laser's player must still hold the laser
  // stream (stream identity is the steal evidence - it is
  // exact even on the headless dummy audio driver).
  private enum SfxPhase { LaserBurst, CannonBurst, HitBurst }
  private const double SfxLaserSeconds = 1.0;
  private const double SfxStepSeconds = 0.3;
  private const int SfxLaserBurstCount = 12;
  private const int SfxBurstCount = 24;
  private SfxPhase _sfxPhase;
  private double _sfxT;

  private void UpdateSfxProbe(float dt)
  {
    this._sfxT += dt;
    if (this._sfxPhase == SfxPhase.LaserBurst && this._sfxT > SfxLaserSeconds)
    {
      this.PlaySfx(this._sfxLaser, this._player.RootPos);
      for (int i = 0; i < SfxLaserBurstCount; i++)
      {
        this.PlaySfx(i % 2 == 0 ? this._sfxStepA : this._sfxHit, this._player.RootPos);
      }

      this._sfxPhase = SfxPhase.CannonBurst; this._sfxT = 0;
    }
    else if (this._sfxPhase == SfxPhase.CannonBurst && this._sfxT > SfxStepSeconds)
    {
      int holders = 0; bool playing = false;
      foreach (var p in this._sfxPool)
      {
        if (p.Stream == this._sfxLaser) { holders++; playing |= p.Playing; }
      }

      Dbg.Print($"SFXPROBE laser stream holders={holders} anyPlaying={playing} pool={this._sfxPool.Count}");
      if (holders != 1) { Dbg.Print("SFXPROBE FAIL laser"); this.GetTree().Quit(1); return; }
      // Phase 2 (2026-11-24): the cannon's turn - its
      // clip runs 1.92s, and a 24-sound expendable
      // burst (more than the whole pool) must not take
      // its player: protected voices are never stolen
      // while an expendable one is playing.
      this.PlaySfx(this._sfxCannon, this._player.RootPos);
      for (int i = 0; i < SfxBurstCount; i++)
      {
        this.PlaySfx(i % 2 == 0 ? this._sfxStepA : this._sfxHit, this._player.RootPos);
      }

      int cHolders = 0;
      foreach (var p in this._sfxPool)
      {
        if (p.Stream == this._sfxCannon)
        {
          cHolders++;
        }
      }

      Dbg.Print($"SFXPROBE cannon stream holders={cHolders}");
      if (cHolders != 1) { Dbg.Print("SFXPROBE FAIL cannon"); this.GetTree().Quit(1); return; }
      this._sfxPhase = SfxPhase.HitBurst; this._sfxT = 0;
    }
    else if (this._sfxPhase == SfxPhase.HitBurst && this._sfxT > SfxStepSeconds)
    {
      // Phase 3 (2026-11-24): the hit's turn - his
      // explosion recording (1.5s) was the one fight
      // sound left expendable, and salvo traffic kept
      // cutting it to a 'plastic bottle' pop. Reset the
      // pool, stage one hit, burst 24 expendable steps:
      // the hit's player must survive.
      foreach (var p in this._sfxPool) { p.Stop(); p.Stream = null; }
      for (int i = 0; i < this._sfxProtected.Count; i++)
      {
        this._sfxProtected[i] = false;
      }

      this.PlaySfx(this._sfxHit, this._player.RootPos);
      for (int i = 0; i < SfxBurstCount; i++)
      {
        this.PlaySfx(this._sfxStepA, this._player.RootPos);
      }

      int hHolders = 0;
      foreach (var p in this._sfxPool)
      {
        if (p.Stream == this._sfxHit)
        {
          hHolders++;
        }
      }

      Dbg.Print($"SFXPROBE hit stream holders={hHolders}");
      Dbg.Print(hHolders == 1 ? "SFXPROBE PASS" : "SFXPROBE FAIL hit");
      this.GetTree().Quit(hHolders == 1 ? 0 : 1);
    }
  }

  // ---------- Target-pick probe ----------
  // Owner (2026-11-23): TARGET RANGE always read ~1.49 km
  // on Babylon. Stage the mission spawn: the HUD's first
  // pick must be a NEAR foe, and after it dies the pick
  // must move to the next nearest - never snap back to
  // the far anchor seat.
  private enum TargetPhase { FirstPick, AfterKill }
  private const double TgtFirstPickSeconds = 2.5;
  private const double TgtAfterKillSeconds = 2.0;
  private const float TgtNearRangeMax = 1000f;
  private const float TgtRangeSlack = 1f;
  private TargetPhase _tgtPhase;
  private double _tgtT;
  private int _tgtFirstIdx = -2;
  private float _tgtFirstRange;

  private (int Idx, float Range, string Name) ActiveTargetReadout()
  {
    var foes = this.OpposingTargets();
    if (this._targetIdx < 0 || this._targetIdx >= foes.Count)
    {
      return (-1, -1f, "?");
    }

    var t = foes[this._targetIdx];
    float r = t.W != null
        ? new Vector2(t.W.RootPos.X - this._player.RootPos.X, t.W.RootPos.Z - this._player.RootPos.Z).Length()
        : -1f;
    return (this._targetIdx, r, t.Spec != null ? t.Spec.Name : "?");
  }

  private void KillTarget(int idx)
  {
    var foes = this.OpposingTargets();
    var t = foes[idx];
    if (idx == 0) { this._hpEnemy = 0f; this._enemyDead = true; return; }
    if (this._foe != null && t.W == this._foe.Walker) { this._foe.Hp = 0f; this._foe.Dead = true; return; }
    foreach (var a in this._allies)
    {
      if (a.Walker == t.W) { a.Hp = 0f; a.Dead = true; return; }
    }
  }

  private void UpdateTargetProbe(float dt)
  {
    this._tgtT += dt;
    if (this._tgtPhase == TargetPhase.FirstPick && this._tgtT > TgtFirstPickSeconds)
    {
      var (idx, range, name) = this.ActiveTargetReadout();
      Dbg.Print($"TGTPROBE first pick idx={idx} name={name} range={range:F0}");
      Dbg.Print($"TGTPROBE labels [{this._lblRange.Text}] [{this._lblReticle.Text}]");
      this._tgtFirstIdx = idx; this._tgtFirstRange = range;
      if (idx >= 0)
      {
        this.KillTarget(idx);
      }

      this._tgtPhase = TargetPhase.AfterKill; this._tgtT = 0;
    }
    else if (this._tgtPhase == TargetPhase.AfterKill && this._tgtT > TgtAfterKillSeconds)
    {
      var (idx, range, name) = this.ActiveTargetReadout();
      Dbg.Print($"TGTPROBE after kill idx={idx} name={name} range={range:F0}");
      bool ok = this._tgtFirstIdx >= 0 && this._tgtFirstRange > 0f && this._tgtFirstRange < TgtNearRangeMax
                && idx != this._tgtFirstIdx && range > 0f && range < TgtNearRangeMax && range >= this._tgtFirstRange - TgtRangeSlack;
      Dbg.Print(ok ? "TGTPROBE PASS" : "TGTPROBE FAIL");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }


  // ---------- Feed probe ----------
  // Owner (2026-11-24): after his whole wing was destroyed
  // an order produced no feed line, and after an R reset
  // orders never announced again. Stage both: reset first
  // (the old ResetDuel hid the feed label permanently),
  // order ATTACK MY TARGET; then kill the whole wing and
  // order ATTACK CLOSEST ENEMY. Both lines must be in the
  // feed with the label visible.
  private enum FeedPhase { ResetOrder, CheckReset, CheckWing }
  private const double FpResetSeconds = 2.5;
  private const double FpCheckSeconds = 0.6;
  private FeedPhase _fpPhase;
  private double _fpT;

  private bool FeedHas(string frag)
  {
    foreach (var e in this._feed)
    {
      if (e.Text.Contains(frag))
      {
        return true;
      }
    }

    return false;
  }

  private void UpdateFeedProbe(float dt)
  {
    this._fpT += dt;
    if (this._fpPhase == FeedPhase.ResetOrder && this._fpT > FpResetSeconds)
    {
      this.ResetDuel();
      SendKey(Key.Key2, shift: true);
      this._fpPhase = FeedPhase.CheckReset; this._fpT = 0;
    }
    else if (this._fpPhase == FeedPhase.CheckReset && this._fpT > FpCheckSeconds)
    {
      Dbg.Print($"FEEDPROBE after reset: order={this._teamOrder} feedAttack={this.FeedHas("ATTACK MY TARGET")} labelVisible={(this._feedLabel != null
        && this._feedLabel.Visible)} labelText=[{(this._feedLabel != null ? this._feedLabel.Text : "null")}]");
      if (this._teamOrder != TeamOrder.AttackTarget || !this.FeedHas("ATTACK MY TARGET") || this._feedLabel == null || !this._feedLabel.Visible)
      { Dbg.Print("FEEDPROBE FAIL reset"); this.GetTree().Quit(1); return; }
      foreach (var a in this._allies)
      {
        if (a.Team == 0 && !a.Guard) { a.Hp = 0f; a.Dead = true; }
      }

      SendKey(Key.Key3, shift: true);
      this._fpPhase = FeedPhase.CheckWing; this._fpT = 0;
    }
    else if (this._fpPhase == FeedPhase.CheckWing && this._fpT > FpCheckSeconds)
    {
      Dbg.Print($"FEEDPROBE wing dead: order={this._teamOrder} feedClosest={this.FeedHas("ATTACK CLOSEST ENEMY")} labelVisible={(this._feedLabel != null
        && this._feedLabel.Visible)}");
      bool ok = this._teamOrder == TeamOrder.AttackNearby && this.FeedHas("ATTACK CLOSEST ENEMY") && this._feedLabel != null && this._feedLabel.Visible;
      Dbg.Print(ok ? "FEEDPROBE PASS" : "FEEDPROBE FAIL wing");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }


  // ---------- Ambient probe ----------
  // Owner (2026-11-24): the wind and servo beds. The
  // harness replaces the live step, so the probe steps
  // StepAmbient itself: at rest the wind must sit at its
  // field level and the servo at the floor; with the
  // player at full walk speed (fed into _playerVel, the
  // field the live step maintains) the servo must rise.
  private enum AmbientPhase { Rest, Walking }
  private const float AmbStepSeconds = 0.05f;
  private const double AmbRestSeconds = 5.0;
  private const double AmbWalkSeconds = 2.0;
  private const float AmbWalkSpeedZ = 4.2f;
  private const float AmbWindDbMin = -41f;
  private const float AmbWindDbMax = -35f;
  private const float AmbRestServoMaxDb = -50f;
  private const float AmbWalkServoMinDb = -25f;
  private AmbientPhase _ambPhase;
  private double _ambT;
  private float _ambRestServo;

  private void UpdateAmbientProbe(float dt)
  {
    this._ambT += dt;
    this.StepAmbient(AmbStepSeconds);
    if (this._ambPhase == AmbientPhase.Rest && this._ambT > AmbRestSeconds)
    {
      this._ambRestServo = this._servoPlayer.VolumeDb;
      Dbg.Print($"AMBPROBE rest: windPlaying={this._windPlayer.Playing} windDb={this._windPlayer.VolumeDb:F1} servoPlaying={this._servoPlayer.Playing}"
        + $" servoDb={this._ambRestServo:F1}");
      this._ambPhase = AmbientPhase.Walking; this._ambT = 0;
    }
    else if (this._ambPhase == AmbientPhase.Walking)
    {
      this._playerVel = new Vector3(0f, 0f, AmbWalkSpeedZ);
      if (this._ambT > AmbWalkSeconds)
      {
        Dbg.Print($"AMBPROBE walking: servoDb={this._servoPlayer.VolumeDb:F1} pitch={this._servoPlayer.PitchScale:F2}");
        // Playing itself is not asserted: on this
        // VM's headless dummy audio driver it reads
        // False even for the pool voices that are
        // audibly fine on the owner's build (the sfx
        // probe showed the same). Stream assignment
        // and the gain/pitch mapping are the parts
        // observable here; audibility is his playtest.
        bool ok = this._windPlayer.Stream == this._sfxWind && this._servoPlayer.Stream == this._sfxServo
                  && this._windPlayer.VolumeDb > AmbWindDbMin && this._windPlayer.VolumeDb < AmbWindDbMax
                  && this._ambRestServo <= AmbRestServoMaxDb && this._servoPlayer.VolumeDb > AmbWalkServoMinDb;
        Dbg.Print(ok ? "AMBPROBE PASS" : "AMBPROBE FAIL");
        this.GetTree().Quit(ok ? 0 : 1);
      }
    }
  }


  // ---------- Beam shot ----------
  // Owner (2026-11-24): lasers yellow, the PPC a white
  // lightning bolt. Stage it: swap the player to Hector
  // (his rack carries the PPC) by the lab ritual, park
  // the enemy 70u ahead, fire one PPC volley and one
  // laser volley, and save the frame after each.
  private enum BeamPhase { Stage, PpcFire, PpcFrame, LaserFrameAndLongStage, LongFire, LongFrame }
  private const double BsStageSeconds = 1.2;
  private const double BsFireSeconds = 0.4;
  private const double BsFrameSeconds = 0.05;
  private const double BsLongFireSeconds = 0.5;
  private const float BsEnemyAhead = 70f;
  private const float BsAimHeight = 8f;
  private const float BsLongDistance = 500f;
  private const int BsScanBearings = 24;
  private const int BsScanSteps = 20;
  private const float BsClearance = 1f;
  private BeamPhase _bsPhase;
  private double _bsT;

  private void UpdateBeamShot(float dt)
  {
    this._bsT += dt;
    if (this._bsPhase == BeamPhase.Stage && this._bsT > BsStageSeconds)
    {
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id);
      this.ApplyLoadout();
      if (this._lab != null) { this._lab.QueueFree(); this._lab = null; }
      this._labOpen = false;
      if (this._labLight != null)
      {
        this._labLight.Visible = false;
      }

      this.SetHudPanelsVisible(true); if (this._radar != null)
      {
        this._radar.Visible = true;
      }

      var ahead = this._player.RootPos + RiderWalker.HeadingVec(this._player.TorsoYawWorld) * BsEnemyAhead;
      ahead.Y = Main.HeightAt(ahead.X, ahead.Z);
      this._enemy.Teleport(ahead, this._player.TorsoYawWorld + Mathf.Pi);
      this._bsPhase = BeamPhase.PpcFire; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.PpcFire && this._bsT > BsFireSeconds)
    {
      var aim = this._enemy.RootPos + Vector3.Up * BsAimHeight;
      var ppc = this._gunsEnergy.FindAll(g => g.Def.Beam == BeamKind.Ppc);
      Dbg.Print($"BEAMSHOT ppc guns={ppc.Count} energy guns={this._gunsEnergy.Count}");
      if (ppc.Count > 0)
      {
        this.FireLaserVolley(aim, ppc);
      }

      this._bsPhase = BeamPhase.PpcFrame; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.PpcFrame && this._bsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_ppc.png");
      var aim = this._enemy.RootPos + Vector3.Up * BsAimHeight;
      var las = this._gunsEnergy.FindAll(g => g.Def.Beam != BeamKind.Ppc);
      if (las.Count > 0)
      {
        this.FireLaserVolley(aim, las);
      }

      this._bsPhase = BeamPhase.LaserFrameAndLongStage; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.LaserFrameAndLongStage && this._bsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_laser.png");
      // Long-range stage (owner's repro, 2026-11-25):
      // the enemy 500u out, past the 220u convergence
      // cast - the state where the physical beams used
      // to cross at 220u and straddle him.
      // Run with --mission-test --beam-shot: the
      // mission world (bound 915) is the only one with
      // room for a 500u sightline - the arena's 115u
      // bound clamp drags a staged rider back inside.
      // Babylon's hills block most bearings, so scan
      // for a bearing whose chest-to-chest line clears
      // the terrain along its whole length.
      var stageDir = Vector3.Zero;
      var far = Vector3.Zero;
      var origin = this._player.RootPos + Vector3.Up * (this._player.Height * LockTrackHeightFraction);
      for (int k = 0; k < BsScanBearings && stageDir == Vector3.Zero; k++)
      {
        var d = RiderWalker.HeadingVec(k / (float)BsScanBearings * Mathf.Tau);
        var fp = this._player.RootPos + d * BsLongDistance;
        var dest = new Vector3(fp.X, Main.HeightAt(fp.X, fp.Z) + this._enemy.Height * LockTrackHeightFraction, fp.Z);
        bool clear = true;
        for (int s = 1; s < BsScanSteps && clear; s++)
        {
          var p = origin.Lerp(dest, s / (float)BsScanSteps);
          if (p.Y < Main.HeightAt(p.X, p.Z) + BsClearance)
          {
            clear = false;
          }
        }
        if (clear) { stageDir = d; far = fp; }
      }
      if (stageDir == Vector3.Zero)
      {
        Dbg.Print("BEAMSHOT LONG no clear 500u sightline from spawn");
        this._bsPhase = BeamPhase.LongFrame; this._bsT = 0;
        return;
      }
      this._player.Teleport(this._player.RootPos, RiderWalker.YawOf(stageDir));
      far.Y = Main.HeightAt(far.X, far.Z);
      this._enemy.Teleport(far, RiderWalker.YawOf(-stageDir));
      this._bsPhase = BeamPhase.LongFire; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.LongFire && this._bsT > BsLongFireSeconds)
    {
      // Reproduce TorsoAimPoint's parallel state
      // exactly as the input loop hands it to the
      // volley: aim point = the 220u point on the axis,
      // _farConverge = where the crosshair really rests.
      var chest = this._enemy.RootPos + Vector3.Up * (this._enemy.Height * LockTrackHeightFraction);
      var camPos = this._cam.GlobalPosition;
      this._aimDir = (chest - camPos).Normalized();
      this._farConverge = camPos.DistanceTo(chest);
      this._aimParallel = true;
      float hpBefore = this._hpEnemy;
      // ARM guns only: their muzzles sit ~4.5u off the
      // axis, so the pre-fix volley straddles the target
      // at this range (the owner's repro exactly) while
      // a torso gun rides the axis and hits either way.
      var arm = this._gunsEnergy.FindAll(g => g.Slot == PartId.ArmL || g.Slot == PartId.ArmR);
      this.FireLaserVolley(camPos + this._aimDir * Aim.ConvergenceRange, arm);
      Dbg.Print($"BEAMSHOT LONG range={this._farConverge:F0} rootDist={this._player.RootPos.DistanceTo(this._enemy.RootPos):F0} "
        + $"armGuns={arm.Count} hp {hpBefore:F0} -> {this._hpEnemy:F0} {(this._hpEnemy < hpBefore ? "HIT" : "MISS")}");
      this._aimParallel = false;
      this._bsPhase = BeamPhase.LongFrame; this._bsT = 0;
    }
    else if (this._bsPhase == BeamPhase.LongFrame && this._bsT > BsFrameSeconds)
    {
      this.GetViewport().GetTexture().GetImage().SavePng(ProofDir + "beam_long.png");
      Dbg.Print("BEAMSHOT DONE");
      this.GetTree().Quit(0);
    }
  }

}
