using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{





  // ---------- Tournament bracket probe (Stage D3) ----------

  private float BracketT;
  private enum BracketPhase { Fight, End }
  private const float BracketTimeoutSeconds = 150f;
  private const float BracketAnchorTolerance = 20f;
  private const float BracketFightSeconds = 8f;
  private const float BracketNpcOffsetX = 30f;
  private const float BracketMoveMin = 2f;
  private const float BracketKillDamage = 99999f;
  private BracketPhase CurrentBracketPhase;
  private bool BracketStaged;
  private Vector3 BracketNpcHome;
  private Ally BracketNpc;   // roster [3], team 3 (index 2)
  private Ally BracketFriend; // roster [4], team 1 (index 0)

  private void BracketFail(string why)
  {
    Dbg.Err($"BRACKETTEST FAIL: {why}");
    this.GetTree().Quit(1);
  }




  // ---------- Sniper-switch probe (owner, 2026-12-10) ----------
  // The scoped leader switch: scope on, F2 to a teammate,
  // F2 back, scope off - every team rider's model must be
  // visible at the end, and only the driven rider hidden
  // while scoped. Drives the real SetLeader path and reads
  // the real per-frame visibility re-derive, one phase per
  // wait so the HUD update runs between the switch and the
  // read. Launch: --sniper-switch-probe --team-seed=3
  // --team-slot=0 (a 3-rider story team, leader slot 0).
  private bool SniperSwitchProbe;
  private float SniperSwitchT;
  private enum SniperSwitchPhase { Stage, ScopeOn, SwitchAway, SwitchBack, ScopeOff }
  private SniperSwitchPhase CurrentSniperSwitchPhase;
  private const float SniperSwitchStepSeconds = 1f; // a wait per phase - the HUD re-derives visibility every frame
  private int SniperSwitchHomeSlot, SniperSwitchAwaySlot;
  private RiderWalker SniperSwitchHomeWalker;

  private void SniperSwitchFail(string why)
  {
    Dbg.Err($"SNIPERSWITCHPROBE FAIL: {why}");
    this.GetTree().Quit(1);
  }

  // One rider's model visibility must equal want; a missing
  // model root fails the probe instead of passing silently.
  private bool CheckSniperSwitchModel(RiderWalker walker, bool want, string what)
  {
    if (walker == null || walker.ModelRoot == null)
    {
      this.SniperSwitchFail($"{what}: no model root to read");
      return false;
    }

    if (walker.ModelRoot.Visible != want)
    {
      this.SniperSwitchFail($"{what}: model Visible={walker.ModelRoot.Visible}, want {want}");
      return false;
    }

    return true;
  }

  // Every NPC teammate on the player's team shows his model.
  private bool CheckSniperSwitchAlliesVisible()
  {
    foreach (var a in this.Allies)
    {
      if (a.Team == 0 && !this.CheckSniperSwitchModel(a.Walker, true, $"ally {a.Spec.Id}"))
      {
        return false;
      }
    }

    return true;
  }

  // After the per-phase wait, the driven rider's model matches
  // the scope state (hidden while scoped, shown after) and
  // every teammate shows. False while still waiting or on a
  // failed check (which already quits with the reason).
  private bool SniperSwitchSettled(bool scoped, string leaderWhat)
  {
    if (this.SniperSwitchT < SniperSwitchStepSeconds)
    {
      return false;
    }

    if (!this.CheckSniperSwitchModel(this.Player, !scoped, leaderWhat))
    {
      return false;
    }

    return this.CheckSniperSwitchAlliesVisible();
  }

  // The team is built before the first frame (the team test
  // stages on the same fact): a 3-rider story team fields the
  // leader plus two team-0 allies. Guards are team 1 and do
  // not count.
  private void SniperSwitchStage()
  {
    int team0 = 0;
    Ally first = null;
    foreach (var a in this.Allies)
    {
      if (a.Team == 0)
      {
        team0++;
        if (first == null)
        {
          first = a;
        }
      }
    }

    if (team0 != 2 || first == null)
    {
      this.SniperSwitchFail($"expected a 3-rider story team, got {team0} team-0 allies");
      return;
    }

    this.SniperSwitchHomeSlot = this.LeaderSlot;
    this.SniperSwitchHomeWalker = this.Player;
    this.SniperSwitchAwaySlot = first.Slot;
    Dbg.Print($"SNIPERSWITCHPROBE staged: leader slot {this.LeaderSlot} {this.PlayerSpec.Id}, switch target slot {first.Slot} {first.Spec.Id}");
    this.Sniper = true;
    this.SniperSwitchT = 0f;
    this.CurrentSniperSwitchPhase = SniperSwitchPhase.ScopeOn;
  }

  private void UpdateSniperSwitchProbe(float dt)
  {
    this.SniperSwitchT += dt;
    switch (this.CurrentSniperSwitchPhase)
    {
      case SniperSwitchPhase.Stage:
        this.SniperSwitchStage();
        break;
      case SniperSwitchPhase.ScopeOn:
        if (!this.SniperSwitchSettled(true, "scoped leader"))
        {
          return;
        }

        Dbg.Print("SNIPERSWITCHPROBE scoped: leader hidden, allies visible");
        if (!this.SetLeader(this.SniperSwitchAwaySlot))
        {
          this.SniperSwitchFail("SetLeader to the teammate refused");
          return;
        }

        this.SniperSwitchT = 0f;
        this.CurrentSniperSwitchPhase = SniperSwitchPhase.SwitchAway;
        break;
      case SniperSwitchPhase.SwitchAway:
        if (!this.SniperSwitchSettled(true, "scoped new leader"))
        {
          return;
        }

        Dbg.Print($"SNIPERSWITCHPROBE switched away: new leader {this.PlayerSpec.Id} hidden, old leader visible");
        if (!this.SetLeader(this.SniperSwitchHomeSlot))
        {
          this.SniperSwitchFail("SetLeader back to the home leader refused");
          return;
        }

        this.SniperSwitchT = 0f;
        this.CurrentSniperSwitchPhase = SniperSwitchPhase.SwitchBack;
        break;
      case SniperSwitchPhase.SwitchBack:
        if (this.Player != this.SniperSwitchHomeWalker)
        {
          this.SniperSwitchFail("the switch back did not restore the home leader");
          return;
        }

        if (!this.SniperSwitchSettled(true, "scoped home leader again"))
        {
          return;
        }

        Dbg.Print("SNIPERSWITCHPROBE switched back: home leader hidden, allies visible");
        this.Sniper = false;
        this.SniperSwitchT = 0f;
        this.CurrentSniperSwitchPhase = SniperSwitchPhase.ScopeOff;
        break;
      case SniperSwitchPhase.ScopeOff:
        if (!this.SniperSwitchSettled(false, "unscoped leader"))
        {
          return;
        }

        Dbg.Print("SNIPERSWITCHPROBE PASS scope on, switch away, switch back, scope off - every team rider visible");
        this.GetTree().Quit(0);
        break;
    }
  }




  private const float PartDamageTolerance = 0.01f;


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
    // Height derives from class 5 (11.25, owner
    // 2026-12-29); radius/step match Enyo.
    Radius = 1.7f,
    StepTime = 0.46f,
    StepThreshold = 1.5f,
    StepLift = 0.8f,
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





  // ---------- Deploy rebuild probe (owner's bug, 2026-11-14) ----------

  private const float DeployTimeoutSeconds = 60f;
  private float DeployT;
  private bool DeployStaged;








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
  private double FfaT;
  private bool FfaStaged;
  private Vector3 FfaHome0, FfaHome1;

  // --view-shot: the owner's hilltop case - the player low at
  // the mesa foot, a foe standing on the top. Round 27 form:
  // BEFORE frame at a level view (crosshair on the flats, foe
  // above it); then the wide pitch sweeps its full travel and
  // the foe's chest must cross the screen center; AFTER frame
  // captured at the crossing pitch, crosshair on the foe.
  private float ViewT;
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
  private ViewStage CurrentViewStage = ViewStage.NotStarted;
  private float ViewPitch, ViewBest, ViewBestPitch;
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
  private float[] ActivePointRanges => this.PointClose ? PointRangesClose : PointRanges;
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
  private int PointNext;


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
  private BoomStage CurrentBoomStage = BoomStage.NotStarted;
  private float BoomT, BoomPitch;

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
  private FlipStage CurrentFlipStage = FlipStage.NotStarted;
  private float FlipT;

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
  private LagStage CurrentLagStage = LagStage.NotStarted;
  private float LagT;
  private Destructible LagTree;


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
  private int BrakeSubject;
  private const float ParkedEnemyZ = -100f; // where idle fixtures park the enemy, off every lane
  private const float BrakeRunSpeed = 12.6f;
  private const float BrakeReleaseSpeed = 12.5f;
  private const float BrakeStoppedSpeed = 0.02f;
  private const float BrakeTimeoutSeconds = 3f;
  private const float BrakePassSeconds = 1.05f;
  private const float BrakeStageX = 22f;
  private const float BrakeStageZ = 24f;
  private BrakeStage CurrentBrakeStage = BrakeStage.NotStarted;
  private float BrakeT;



}
