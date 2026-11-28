using Godot;
using Titans.Definitions;

namespace Titans;

// Titans: two-rider duel - a PLAYER rider vs an ENEMY rider, each
// fielding a chassis chosen in the RiderLab (the chassis
// live in Data/RiderSpec.cs; code names the ROLES,
// the specs name the machines). W/S throttle along the legs
// heading, A/D turn the legs, mouse twists/pitches the torso
// (full 360), chase camera on the torso facing, crosshair.
// The enemy brain advances when far, backs off when close and
// orbits in the mid band; its torso tracks the player.
// Collisions are kinematic circles resolved in code (no physics
// bodies); terrain height stays with Main.HeightAt.
//
// This class is split into partial modules (round 22):
//   Titans.cs            fields, _Ready, _Process, combat stepper, reset
//   Titans.Player.cs     input            Titans.Enemy.cs    AI + gunnery
//   Titans.Weapons.cs    aim/fire/damage  Titans.Fx.cs       particles/feedback
//   Titans.Audio.cs      sound            Titans.Environment.cs world + props
//   Titans.Lab.cs        lab/construction Titans.Hud.cs      cockpit panel
//   Titans.Camera.cs     captures/camera  Titans.Harness.cs  test drivers
// The duel scene (Duel.tscn, the project's main
// scene) runs this same class with the photo dressing on.
// Verification: --duel-test / --weapons-test / --breakable-test /
// --terrain-test / --photo-test run scripted choreographies and
// capture proof frames.

public partial class Titans : Node3D
{
  private const float EnemyMaxSpeed = 2.2f; // AI tactical pace cap; the chassis cap is RiderSpec.MaxSpeed
  private const string HectorChaseCapture = "res://proof/hector_player_chase.png"; // harness capture output
  private float EnemyPace => Mathf.Min(this._enemySpec.MaxSpeed, EnemyMaxSpeed);
  // Mission fronts: beyond engagement range the AI MARCHES at full
  // chassis speed toward its target instead of creeping at the
  // tactical cap - a 1000u approach at 2.2 u/s would take 8 minutes.
  private static float PaceFor(RiderSpec spec, float distToTarget) =>
      WorldConfig.IsMission && distToTarget > MarchRange ? spec.MaxSpeed
      : Mathf.Min(spec.MaxSpeed, EnemyMaxSpeed);
  private const float MarchRange = 130f; // mission approach distance past which the AI marches at full chassis speed (see PaceFor)
  private const float RunFactor = 3.0f; // SHIFT run mode: walk speed x3 (owner, 2026-10-29; was x1.65)
  private const float TurnRate = 1.35f; // A/D leg turn, rad/s (owner, 2026-11-11: 'keys A and D should rotate rider faster' - was 0.85)
  private const float ShakeDecayRate = 1.6f; // camera shake bleeds off at this rate
  private const int FxMinFrames = 3; // an FX node must survive at least this many rendered frames (see the _fx step)
  private const float MaxSimStepSeconds = 0.09f; // walker substep: the largest simulated step
                                                 // Lab showroom camera (owner's tuned framing): centre
                                                 // height, view angle, distance and pan, scaled by the
                                                 // chassis over ReferenceChassisHeight like the chase cam.
  private const float LabCamCenterHeight = 5.6f;
  private const float LabCamViewAngle = 2.72f;
  private const float LabCamDistance = 14.5f;
  private const float LabCamHeight = 3.4f;
  private const float LabCamPanAngle = 0.46f;
  private static float WorldBound => WorldConfig.WorldBound; // arena 115 (260 world); Mission front 915 (1900 world)

  // Scene look (owner: look-and-feel values live in named
  // fields): the duel's sun, lab fill, hero fill, sky and
  // fog colours and the HUD bar glass, defined once here
  // and consumed by the _Ready scene build.
  private static readonly Color SunColor = new(1f, 0.955f, 0.885f);
  private static readonly Color LabFillColor = new(0.9f, 0.95f, 1f);
  private static readonly Color HeroFillColor = new(0.85f, 0.92f, 1f);
  private static readonly Color DuelSkyTopColor = new(0.20f, 0.40f, 0.71f);
  private static readonly Color DuelSkyHorizonColor = new(0.63f, 0.73f, 0.84f);
  private static readonly Color DuelGroundBottomColor = new(0.16f, 0.145f, 0.12f);
  private static readonly Color DuelGroundHorizonColor = new(0.56f, 0.56f, 0.52f);
  private static readonly Color FogDesertColor = new(0.82f, 0.72f, 0.56f);
  private static readonly Color FogCityColor = new(0.45f, 0.54f, 0.62f);
  private static readonly Color FogForestColor = new(0.63f, 0.73f, 0.84f); // matches the sky horizon by design
  private static readonly Color BarTrackColor = new(0.03f, 0.05f, 0.08f, 0.9f);
  private static readonly Color BarBorderColor = new(0.4f, 0.6f, 0.7f, 0.35f);

  // Scene rig numbers (the _Ready build): sun angle/energy/
  // shadow, the lab and hero fills, sky curves, ambient and
  // fog, and the staged-build cover's canvas layer.
  private const float SunPitchDeg = -48f, SunYawDeg = -35f;
  private const float SunShadowOpacity = 0.55f, SunEnergy = 1.45f;
  private const float SunShadowMaxDistance = 320f;
  private const float LabFillEnergy = 0.85f;
  private const float HeroFillEnergy = 0.30f, HeroFillRange = 24f;
  private const float DuelSkyCurve = 0.09f, DuelGroundCurve = 0.08f;
  private const float DuelAmbientEnergy = 0.34f;
  private const float FogDensityMission = 0.00042f, FogDensityArena = 0.0011f;
  private const float FogSunScatter = 0.25f;
  private const int BuildCoverLayer = 10;

  private RiderWalker _player;
  private RiderWalker _enemy;
  private Camera3D _cam;
  private DirectionalLight3D _labLight; // lab-only fill: the rider must read as the centerpiece, not a silhouette
  private OmniLight3D _heroLight; // soft shadowless pool over the player rider: it must stay readable in ANY shadow (owner, 2026-11-11)
  private bool _test;
  private bool _labShot; // dev flag: capture the live RiderLab to /tmp/lab_live.png and quit
  private bool _labEquipTab; // dev flag: --lab-tab=equip opens the lab capture on the Equipment tab
  private bool _hectorCam; // dev flag: swap player to Hector, force-deploy, capture the chase view
  private bool _multiShot; // dev flag: multi-fit the lab loadout before the --lab-shot capture
  private bool _hectorLab; // dev flag: open the lab on the Hector for the --lab-shot capture
  private RiderId? _labRiderId; // dev flag: --lab-rider=<id> opens the lab on that rider for the --lab-shot capture
  private bool _layoutDumped;
  private int _labShotFrames;
  private bool _hectorCamDone; private float _hectorCamT; private bool _hectorCamFired;
  // Set by the photoreal scene itself (Duel.tscn
  // carries PhotoMode = true in its root's scene data): the
  // scene declares what it is, the engine never sniffs names.
  [Export] public bool PhotoMode { get; set; }
  private bool _photo; // photoreal environment (PhotoEnv / photo/)
  private bool _photoTest; // --photo-test: capture overview + ground frames, print stats, quit
  private bool _grassShot; // TEMP probe: census + capture the grass clump instances
  private bool _boomShot; // TEMP probe: rider visibility across the pitch travel (round 28)
  private bool _leaveShot, _leaveShotDone, _leaveShotSaved; // proof hook: frame the exit popup
  private float _leaveShotT;
  private bool _lagCheck; // TEMP probe: camera lag + rock/tree movement rules (round 29)
  private bool _flipbookTest; // TEMP probe: Freelancer flipbook fireball (explosion prototype)
  private bool _grassStaged;
  private Vector3 _grassPos;
  private bool _gaitShot; // --gait-shot: dev flag - capture the enemy mid-stride (enemySide), quit
  private float _gaitT;
  private float _gaitDumpT;
  private PhotoPhase _photoPhase;
  private float _photoT, _fpsSum;
  private ulong _warmStart; // photo-mode shader warmup (lab): wall-clock start, 0 = not begun
                            // Warmup camera poses (owner, 2026-11-27: an enum, not a
                            // bare index - Done ends the sweep).
  private enum WarmPose { Overhead, Ground, Vista, Lab, Done }
  private WarmPose _warmPose;
  // The warmup poses' framing (rider-relative offsets) and
  // their render-time slices.
  private static readonly Vector3 WarmOverheadOffset = new(58f, 34f, 64f);
  private static readonly Vector3 WarmGroundOffset = new(-21f, 0f, -1f);
  private static readonly Vector3 WarmVistaOffset = new(-88f, 44f, 90f);
  private static readonly Vector3 WarmLabOffset = new(10f, 3.4f, 10f);
  private const float WarmLookHeight = 2f, WarmGroundEyeHeight = 2.1f, WarmGroundLookHeight = 5.5f;
  private const ulong WarmOverheadSliceEndMs = 900, WarmGroundSliceEndMs = 1800, WarmVistaSliceEndMs = 2600, WarmLabSliceEndMs = 3400;
  private const int WarmMinFramesPerPose = 2;
  private int _warmPoseFrames; // frames rendered at the current pose
  private bool _warmFx;   // warmup FX burst fired
  private int _fpsN;
  private double _simT;

  // interactive state
  private float _playerYaw;
  private float _torsoWorldYaw; // mouse-owned torso bearing (round 7)
  private float _enemyYaw = Mathf.Pi;
  private float _orbitDir = 1f;
  private float _orbitTimer;

  // capture state
  private bool _frozen, _capturing;
  private string _pendingPath, _pendingTag;
  private CamMode _camMode = CamMode.Chase;
  private System.Action _afterCapture;

  // test choreography
  private DuelPhase _phase;
  private double _phaseT;
  private StrideShot _strideShot;
  private float _minTreeSep, _minRiderSep;
  private PlayerLimpStep _pLimpStep;
  private AimStep _aimStep;
  private double _aimT0;
  private int _aimProj0;
  private float _aimWorld0, _aimLegs0;
  private float _aimUpY;
  private double _pLimpT0;
  private Vector3 _pLimpStart;
  private float _pLimpYaw0;
  private Vector3 _lastPlayerPos;
  private float _stallTimer;
  private bool _twistLogged;

  // ---------- combat ----------
  private HitModel _hit;
  private RiderParts _partsPlayer, _partsEnemy;
  private readonly System.Collections.Generic.List<Projectile> _shots = new();
  private readonly System.Collections.Generic.List<(Node3D Node, float Life, int Frames)> _fx = new();
  private float _hpPlayer = 260f, _hpEnemy = 340f;
  private bool _playerDead, _enemyDead;
  private float _cdLaser, _cdAc, _cdLrm, _cdEnemy;
  private int _weaponSel; // index into _groups (the player's lab-assigned firing groups)
                          // RiderLab loadout (owner): the equipped weapon defs drive damage,
                          // cooldowns, salvo composition and knockdown weight. Defaults equal
                          // the original fixed fit, so every harness number is unchanged.
  private LoadoutState _loadout = LoadoutState.DefaultFor(RiderSpecs.AvailableRiders[0]);
  private LoadoutState _enemyLoadout = LoadoutState.DefaultFor(RiderSpecs.AvailableRiders[1]);

  // Free-for-all (owner, 2026-10-31): the match fields TWO AI
  // opponents (the FfaPartnerPriority pair) - and every rider
  // fights every other; there are no teams. The legacy enemy
  // keeps its fields above; the foe is this record. The foe
  // is not built in the precision test modes (duel / weapons /
  // breakable / terrain), whose choreographies assume exactly
  // two riders on the field.
  private sealed class Foe
  {
    public RiderWalker Walker;
    public RiderParts Parts;
    public RiderSpec Spec;
    public LoadoutState Loadout;
    public float Hp;
    public bool Dead;
    public WeaponDef DefBallistic;
    public PartId? BallisticSlot;
    public float Cd;
    public float Yaw = Mathf.Pi;
    public float OrbitDir = 1f;
    public float OrbitTimer;
    public float ThinkT;
    public float DroopT;
    public Vector3 PrevRoot;
    public Vector3 Vel;
    // Mission guard duty: engagement latch + patrol point.
    public bool Engaged;
    public bool Alerted; // hit by the player: engages at any distance (owner, 2026-11-25)
    public Vector3 Patrol;
    public float PatrolT;
  }
  private Foe _foe;
  private bool PrecisionTest => this._test || this._weaponsTest || this._breakTest || this._terrainTest;
  private bool _ffaTest; // --ffa-test: staged three-way AI probe
  private bool _teamTest; // --team-test: staged Story-team probe (allies fight, orders, leader pass, mission end)
  private bool _bracketTest; // --bracket-test: staged Tournament bracket probe (NOT in AnyHarness - the bracket alignment under test is live-path code)
  private bool _deployTest; // --deploy-test: staged lab->deploy roster rebuild probe (also NOT in AnyHarness, same reason)
  private bool _missionTest; // --mission-test: Mission front smoke (world facts, base/vista captures, AI march)
  private bool _freezeTest; // AOT_TERRATEST=14: thruster leg freeze probe (own dispatch - stages on the home plaza, no terrace hooks)
  private bool _longshotTest; // --longshot-test: shell line vs sight line at 600u (parallel-fire proof)
  private bool _rangeTest; // --range-test: per-weapon Range enforcement proofs (laser reach, LRM clamp, shell burnout)
  private int _foeShots;
  private bool _lrmProbe; // --lrm-probe: staged rocket-impact measurement
  private bool _boneProbe; // --bone-probe: per-rider torso-bone local offsets (the obstruction origin audit)
  private bool _ppcProbe; // --ppc-probe: PPC damage at a staged 910u lane (owner report 2026-11-23)
  private bool _debrisProbe; // --debris-probe: break a Hector on a steep slope, walk him off, dump the debris rest state
  private bool _guardProbe; // --guard-probe: stage the player (then a teammate) beside a village guard, print its target
  private bool _ffProbe; // --ff-probe: teammate behind the player on the camera axis, salvo fired forward - does he get hit?
  private bool _sfxProbe; // --sfx-probe: burst of pool sounds after a laser shot - does the laser's player get stolen mid-clip?
  private bool _targetProbe; // --target-probe: Babylon spawn - is the active target the nearest foe, and after its death the next nearest?
  private bool _feedProbe; // --feed-probe: after an R reset (and with the whole wing dead) do team orders still announce in the feed?
  private bool _ambientProbe; // --ambient-probe: wind bed at level in the field, servo bed silent at rest and up at walk speed?
  private bool _beamShot; // --beam-shot: Hector player fires a PPC volley and a laser volley at a staged enemy, one frame captured after each
  private bool _bindingsProbe; // --bindings-probe: synthetic TAB-family + order keys through the real _Input path
  private bool _stoneShot; // --stone-shot: close capture of the steepest high slope on the mission map (the mountain-stone check)
  private Vector3 _stoneCamPos, _stoneCamTarget; // --stone-shot: where the stone camera parks and what it faces
  private bool _controlsShot; // --controls-shot: open the F1 controls popup and capture it
  private bool _viewShot; // --view-shot: hilltop view-pitch proof frames
  private bool _pointTest; // --point-test: can the reticle be put ON a hilltop foe, per range?
  private bool _pointHectorFirst; // --point-hector: select Hector at start (the lab path)
  private bool _pointCenter; // --point-center: the foe stands at the mesa top CENTER
  private bool _pointWalk; // --point-walk: the player walks at the hill during the sweep
  private bool _pointClose; // --point-close: close-steep stands just under the rim (the owner's screenshot position, 2026-11-01)
  private bool _pointSwapDone;
  private int _pointStage = -1;
  private float _pointPitch, _pointBest, _pointBestPitch, _pointT;
  private float _pointDbgNext;
  private bool _pointHector;
  private bool _brakeTest; // --brake-test: stop-within-1s measurement, both chassis
  private readonly System.Collections.Generic.List<(string Target, Vector3 Point)> _lrmImpacts = new();
  private Vector3 _enemyVel;
  private Vector3 _prevEnemyRoot;
  private RiderWalker _foe0TargetW; // foe 0's current AI target (re-picked on a think timer)
  private float _foe0ThinkT;
  // Which rider each side fields (round 22: chosen in the lab).
  private RiderSpec _playerSpec = RiderSpecs.AvailableRiders[0];
  private RiderSpec _enemySpec = RiderSpecs.Hector;
  private WeaponDef _defEnergy, _defBallistic, _defPodL, _defPodR, _defEnemyBallistic;
  private PartId? _enemyBallisticSlot;
  private readonly System.Collections.Generic.List<(PartId Slot, WeaponDef Def)> _gunsEnergy = new(), _gunsBallistic = new(), _podGunsL = new(),
    _podGunsR = new();
  // Firing groups (owner): the player assigns every fitted
  // weapon to a group in the lab; the duel fires the selected
  // group as one volley (each weapon through its own firing
  // path - beams, shells, or a pod salvo) and the group's
  // cooldown is its slowest fired weapon's, as volleys always
  // were. Path: 0 laser, 1 cannon, 2 pod L, 3 pod R.
  // One fitted weapon inside a group. Cooldowns are PER
  // WEAPON (owner): the dashboard shows a bar per weapon, so
  // a group volley fires whichever of its weapons are ready
  // and each fired weapon cools down on its own clock - the
  // old group-cools-by-its-slowest rule is gone.
  private sealed class WpnGun
  {
    public PartId Slot;
    public WeaponDef Def;
    public FirePath Path;
    public float Cd;
  }
  private sealed class WpnGroup
  {
    public int Num;
    public readonly System.Collections.Generic.List<WpnGun> Guns = new();
    public float DenyT;
  }
  private readonly System.Collections.Generic.List<WpnGroup> _groups = new();
  private bool _labOpen;
  private RiderLab _lab;
  private CanvasLayer _uiLayer;
  private bool _labChecked;
  private SelectionStage _selStage; private float _selHoldT;
  private bool _running; // SHIFT held with W this frame (panel readout)
  private readonly System.Random _rng = new System.Random(20261027);
  private Vector3 _prevPlayerRoot;
  private Vector3 _playerVel;
  // Knockdown by weight (owner): impact weight accumulates over a
  // short window; past 20% of the rider's tonnage it topples.
  private float _combatClock;
  private readonly System.Collections.Generic.List<(MeshInstance3D Mi, float Life)> _puffs = new();
  // Per-weapon hit effects: spark bursts (laser), explosion bundles
  // (rockets). (Cannon scorch decals removed 2026-11-19, owner: the
  // dark squares read fake; do not re-add.)
  private readonly System.Collections.Generic.List<(MeshInstance3D Mi, Vector3 Vel, float Life)> _sparks = new();
  private int _fxSparkBursts, _fxBooms;
  private readonly RandomNumberGenerator _fxRng = new() { Seed = 4242 };
  private bool _exploding; // true while a death explosion breaks every part at once
  private static readonly BoxMesh SparkMesh = new() { Size = new Vector3(0.11f, 0.11f, 0.11f) };
  private readonly System.Collections.Generic.Dictionary<Projectile, Vector3> _lastPuff = new();
  private readonly System.Collections.Generic.List<(Label3D L, float Life)> _dmgNums = new();
  // ---------- weapons test ----------
  private bool _weaponsTest;
  private bool _enemyMayFire;
  private WeaponsPhase _wPhase;
  private double _wPhaseT;
  private int _wShotsFired;
  private bool _wCaptured, _wDeadShotQueued, _wDeathLogged;
  private Destructible _wEnvT;
  private int _wEnvFx0, _wEnvChunks0, _wEnvParticles0;
  private float _wJoltSeen;
  private bool _wHitCaptured;
  private WeaponsEnvStep _wEnvStep;
  private bool _wKnocked;
  private double _wDeathT, _wStrafeT, _wLastShotT;
  private float _wStrafeDir = 1f;
  private int _wPrevShots;
  private float _wHpSnapshot;
  private int _enemyShots;
  private int _enemyDmgEvents, _playerDmgEvents;
  private float _enemyDmgTotal, _playerDmgTotal;

  // ---------- breakable test ----------
  private bool _breakTest;
  private BreakPhase _bPhase; private BreakStep _bStep;
  private double _bPhaseT;
  private Vector3 _bVec1;
  private double _bT0;
  private float _bV1, _bDragMax;
  private Vector3 _bHomeLocal;
  private int _bCount1, _bCount2;
  private bool _bFlag1;
  private bool _bSawWreckSwing;
  private Vector3 _camFocus;

  // ---------- terrain test ----------
  private bool _terrainTest;
  private TerrainPhase _tPhase;
  private double _tPhaseT;
  private float _tSlopeYaw;
  private bool _tStrideLogged;
  private Vector3 _tRunFrom;
  private float _tRunMark = -1f;
  private float _tRunMaxSplit, _tRunMaxLat;
  private float _tJumpApex, _tJumpGround;
  private bool _tJumpTried;
  private FlyStage _tJumpStage;
  private float _tJumpMarkT;
  private Vector2 _tJumpXZ;
  private float _tApex2, _tBurnDist, _tBurnSpeed;
  private Vector2 _tFlyStart;
  private bool _tParked;

  private Crosshair _cross;
  private SniperScope _scope;
  private ProgressBar _barPlayer, _barEnemy, _barFoe, _cdBarThr;
  // The weapons panel lists EVERY fitted weapon (owner,
  // MW4-style): a row per weapon instance, pooled here.
  private const int MaxWeaponRows = 18;
  private readonly ProgressBar[] _wpnBars = new ProgressBar[MaxWeaponRows];
  private readonly Label[] _wpnLabels = new Label[MaxWeaponRows];
  private readonly Label[] _wpnGroupCells = new Label[MaxWeaponRows];
  private readonly TriMark[] _wpnMarks = new TriMark[MaxWeaponRows];
  private readonly Control[] _wpnRows = new Control[MaxWeaponRows];
  private Label _lblFoeHp;
  private Label _lblPlayerHp, _lblEnemyHp, _banner, _bannerSub;
  private Label _feedLabel, _lblWeaponStatus, _lblThr;
  private readonly System.Collections.Generic.List<(string Text, float Life)> _feed = new();
  // the ONE active enemy (owner: Tab switches) - an index into OpposingTargets(); -1 = not yet picked (the HUD's first pick is the NEAREST living foe,
  // 2026-11-23)
  private int _targetIdx = -1;
  private LeaveOverlay _leaveDialog;
  private TeamOverlay _teamDialog;
  private ControlsOverlay _controlsDialog;
  private CanvasLayer _labLoad; // loading cover held over the lab until the warmup settles (owner)
  private Control _labLoadArt; // the blinking loading art inside the cover (owner)
  private double _labLoadT;
  private PanelContainer _panelHealth, _panelWeapons, _panelTarget; // corner blocks (owner: no bottom dashboard)
  private PanelContainer _panelRadar; // square radar panel, top-right (owner)
  private RadarView _radar;
  private TargetFrame _targetFrame; // screen-space frame on the active target (owner, 2026-11-11)
  private Label _lblRange, _lblReticle, _lblSpeed;
  private readonly System.Collections.Generic.Dictionary<PartId, (Label Lab, ProgressBar Bar)> _partCells = new();
  private float _shake;
  private float _playerDroopT, _enemyDroopT;
  // breakable consequences, transient timers
  private float _denyLaserT, _denyAcT, _denyLrmT, _hudFlickerT;
  private DenyKind _lastDenied = DenyKind.None;
  private int _rocketsLaunched, _beamsSpawned;

  // Velocity estimation for aim lead (owner): each rider's
  // per-frame velocity is capped so teleports do not read
  // as motion, then blended toward the new sample.
  private const float VelEstimateCap = 8f;
  private const float VelEstimateBlend = 0.5f;

  private bool _built; // staged build finished (loading fix, owner 2026-11-14)
  private CanvasLayer _buildCover;

  private async System.Threading.Tasks.Task BuildFrame()
  {
    await this.ToSignal(this.GetTree(), SceneTree.SignalName.ProcessFrame);
  }

  public override async void _Ready()
  {
    this.ParseArgsAndSelectScenario();
    await this.BuildSkyAndTerrain();
    await this.BuildDressingAndRiders();
    this.BuildHudAndKickoff();
  }












  public override void _Process(double delta)
  {
    if (!this._built)
    {
      return; // staged build in progress - the loading cover is up
    }

    this.ProcessProbesAndLab(delta);
    float dt = (float)delta;

    if (!this._frozen)
    {
      this._simT += delta;
      this.ProcessTests(dt);
      StepWalker(this._player, delta);
      if (this.TickReady(this._enemy))
      {
        StepWalker(this._enemy, this.TickDt(this._enemy, (float)delta));
      }

      if (this._foe != null && this._foe.Walker.IsReady && this.TickReady(this._foe.Walker))
      {
        StepWalker(this._foe.Walker, this.TickDt(this._foe.Walker, (float)delta));
      }

      foreach (var a in this._allies)
      {
        if (a.Walker.IsReady && this.TickReady(a.Walker))
        {
          StepWalker(a.Walker, this.TickDt(a.Walker, (float)delta));
        }
      }

      this.StepSounds();
      this.StepSnowFx((float)delta);
      this.ThrusterSounds();
      this.StepAmbient((float)delta);
      this.ResolveCollisions();
      this.StompCheck();
    this.EstimateVelocities(dt);
      this.UpdateDroop(dt);
      this._partsPlayer.StepDebris(dt);
      this._partsEnemy.StepDebris(dt);
      if (this._foe != null)
      {
        this._foe.Parts.StepDebris(dt);
      }

      foreach (var a in this._allies)
      {
        a.Parts.StepDebris(dt);
      }
    }
    for (int i = this._feed.Count - 1; i >= 0; i--)
    {
      float life = this._feed[i].Life - dt;
      if (life <= 0f)
      {
        this._feed.RemoveAt(i);
      }
      else
      {
        this._feed[i] = (this._feed[i].Text, life);
      }
    }
    this.UpdateHud();
    // No crosshair sway: the reticle stays on screen centre
    // whatever state the rider is in (owner, 2026-11-15 - the
    // head-destroyed "sensor sway" drew a wandering figure-8
    // and was removed at his word).
    if (!this._test && !this._weaponsTest && !this._breakTest && !this._terrainTest && !this._photoTest && !this._labOpen)
    {
      this.UpdateReticle();
    }

    this.UpdateCamera(this._frozen ? 0f : dt);
    if (this._pendingPath != null && !this._capturing)
    {
      _ = this.DoCapture();
    }
  }

  private void EstimateVelocities(float dt)
  {
      if (dt > 0f)
      {
        var v = (this._player.RootPos - this._prevPlayerRoot) / dt;
        if (v.Length() > VelEstimateCap)
        {
          v = v.Normalized() * VelEstimateCap; // teleports are not velocity
        }

        this._playerVel = this._playerVel.Lerp(v, VelEstimateBlend);
        this._prevPlayerRoot = this._player.RootPos;
      }
      if (dt > 0f)
      {
        if (this.TickReady(this._enemy))
        {
          var ev = (this._enemy.RootPos - this._prevEnemyRoot) / this.TickDt(this._enemy, dt);
          if (ev.Length() > VelEstimateCap)
          {
            ev = ev.Normalized() * VelEstimateCap;
          }

          this._enemyVel = this._enemyVel.Lerp(ev, VelEstimateBlend);
          this._prevEnemyRoot = this._enemy.RootPos;
        }
        if (this._foe != null && this.TickReady(this._foe.Walker))
        {
          var fv = (this._foe.Walker.RootPos - this._foe.PrevRoot) / this.TickDt(this._foe.Walker, dt);
          if (fv.Length() > VelEstimateCap)
          {
            fv = fv.Normalized() * VelEstimateCap;
          }

          this._foe.Vel = this._foe.Vel.Lerp(fv, VelEstimateBlend);
          this._foe.PrevRoot = this._foe.Walker.RootPos;
        }
        foreach (var a in this._allies)
        {
          if (!this.TickReady(a.Walker))
          {
            continue;
          }

          var av = (a.Walker.RootPos - a.PrevRoot) / this.TickDt(a.Walker, dt);
          if (av.Length() > VelEstimateCap)
          {
            av = av.Normalized() * VelEstimateCap;
          }

          a.Vel = a.Vel.Lerp(av, VelEstimateBlend);
          a.PrevRoot = a.Walker.RootPos;
        }
      }
      this.UpdateCombat(dt);
  }


}

