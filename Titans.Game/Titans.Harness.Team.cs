using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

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
      this.TeamForming();
    }

    if (this._teamPhase == TeamPhase.Fight && this._teamT > TeamFightSeconds)
    {
      this.TeamFight();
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
      {
        this.TeamFail($"command pass wrong: leaderSlot={this._leaderSlot} spec={this._playerSpec.Id}, wanted {this._teamWantSlot}/{this._teamWantSpec}"
        + $""); return;
      }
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

  private void TeamForming()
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
  }

  private void TeamFight()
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





  // ---------- Deploy rebuild probe (owner's bug, 2026-11-14) ----------

  private const float DeployTimeoutSeconds = 60f;
  private float _deployT;
  private bool _deployStaged;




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



}
