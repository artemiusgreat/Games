using Godot;
using Titans.Core;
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
  private float EnemyPace => Mathf.Min(this.EnemySpec.MaxSpeed, EnemyMaxSpeed);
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
  private const int FxMinFrames = 3; // an FX node must survive at least this many rendered frames (see the Fx step)
  private const float MaxSimStepSeconds = 0.09f; // walker substep: the largest simulated step
                                                 // Lab showroom camera (owner's tuned framing): centre
                                                 // height, view angle, distance and pan, scaled by the
                                                 // chassis over ReferenceChassisHeight like the chase cam.
  private const float LabCamCenterHeight = 5.6f;
  private const float LabCamViewAngle = 2.72f; // offset from the rider's heading (HeadingVec): three-quarter front
  private const float LabCamDistance = 17.5f; // was 14.5 in the chase-camera era: at the real distance the pods clipped the frame top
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

  private RiderWalker Player;
  private RiderWalker Enemy;
  private Camera3D Cam;
  private DirectionalLight3D LabLight; // lab-only fill: the rider must read as the centerpiece, not a silhouette
  private OmniLight3D HeroLight; // soft shadowless pool over the player rider: it must stay readable in ANY shadow (owner, 2026-11-11)
  private bool Test;
  private bool LabShot; // dev flag: capture the live RiderLab to /tmp/lab_live.png and quit
  private bool LabEquipTab; // dev flag: --lab-tab=equip opens the lab capture on the Equipment tab
  private bool HectorCam; // dev flag: swap player to Hector, force-deploy, capture the chase view
  private bool MultiShot; // dev flag: multi-fit the lab loadout before the --lab-shot capture
  private bool HectorLab; // dev flag: open the lab on the Hector for the --lab-shot capture
  private RiderId? LabRiderId; // dev flag: --lab-rider=<id> opens the lab on that rider for the --lab-shot capture
  private bool LayoutDumped;
  private int LabShotFrames;
  private bool HectorCamDone; private float HectorCamT; private bool HectorCamFired;
  // Set by the photoreal scene itself (Duel.tscn
  // carries PhotoMode = true in its root's scene data): the
  // scene declares what it is, the engine never sniffs names.
  [Export] public bool PhotoMode { get; set; }
  private bool Photo; // photoreal environment (PhotoEnv / photo/)
  private bool PhotoTest; // --photo-test: capture overview + ground frames, print stats, quit
  private bool GrassShot; // TEMP probe: census + capture the grass clump instances
  private bool BoomShot; // TEMP probe: rider visibility across the pitch travel (round 28)
  private bool LeaveShot, LeaveShotDone, LeaveShotSaved; // proof hook: frame the exit popup
  private float LeaveShotT;
  private bool LagCheck; // TEMP probe: camera lag + rock/tree movement rules (round 29)
  private bool FlipbookTest; // TEMP probe: Freelancer flipbook fireball (explosion prototype)
  private bool GrassStaged;
  private Vector3 GrassPos;
  private bool GaitShot; // --gait-shot: dev flag - capture the enemy mid-stride (enemySide), quit
  private float GaitT;
  private float GaitDumpT;
  private PhotoPhase CurrentPhotoPhase;
  private float PhotoT, FpsSum;
  private ulong WarmStart; // photo-mode shader warmup (lab): wall-clock start, 0 = not begun
                            // Warmup camera poses (owner, 2026-11-27: an enum, not a
                            // bare index - Done ends the sweep).
  private enum WarmPose { Overhead, Ground, Vista, Lab, Done }
  private WarmPose CurrentWarmPose;
  // The warmup poses' framing (rider-relative offsets) and
  // their render-time slices.
  private static readonly Vector3 WarmOverheadOffset = new(58f, 34f, 64f);
  private static readonly Vector3 WarmGroundOffset = new(-21f, 0f, -1f);
  private static readonly Vector3 WarmVistaOffset = new(-88f, 44f, 90f);
  private static readonly Vector3 WarmLabOffset = new(10f, 3.4f, 10f);
  private const float WarmLookHeight = 2f, WarmGroundEyeHeight = 2.1f, WarmGroundLookHeight = 5.5f;
  private const ulong WarmOverheadSliceEndMs = 900, WarmGroundSliceEndMs = 1800, WarmVistaSliceEndMs = 2600, WarmLabSliceEndMs = 3400;
  private const int WarmMinFramesPerPose = 2;
  private int WarmPoseFrames; // frames rendered at the current pose
  private bool WarmFx;   // warmup FX burst fired
  private int FpsN;
  private double SimT;

  // interactive state
  private float PlayerYaw;
  private float TorsoWorldYaw; // mouse-owned torso bearing (round 7)
  private float EnemyYaw = Mathf.Pi;
  private float OrbitDir = 1f;
  private float OrbitTimer;

  // capture state
  private bool Frozen, Capturing;
  private string PendingPath, PendingTag;
  private CamMode CamMode = CamMode.Chase;
  private System.Action AfterCapture;

  // test choreography
  private DuelPhase Phase;
  private double PhaseT;
  private StrideShot CurrentStrideShot;
  private float MinTreeSep, MinRiderSep;
  private PlayerLimpStep PLimpStep;
  private AimStep CurrentAimStep;
  private double AimT0;
  private int AimProj0;
  private float AimWorld0, AimLegs0;
  private float AimUpY;
  private double PLimpT0;
  private Vector3 PLimpStart;
  private float PLimpYaw0;
  private Vector3 LastPlayerPos;
  private float StallTimer;
  private bool TwistLogged;

  // ---------- combat ----------
  private HitModel Hit;
  private MapNode Map; // the map composition shell (step 3, phase 5): owns the terrain, sky rig and dressing under the world root
  private RiderParts PartsPlayer, PartsEnemy;
  private readonly System.Collections.Generic.List<Projectile> Shots = new();
  private readonly System.Collections.Generic.List<(Node3D Node, float Life, int Frames)> Fx = new();
  private float HpPlayer = 260f, HpEnemy = 340f;
  private bool PlayerDead, EnemyDead;
  private float CdLaser, CdAc, CdLrm, CdEnemy;
  private WeaponComponent EnemyWeapon; // foe 0's gunnery clock (step 3, phase 4e); CdEnemy remains only as the no-weapon fallback clock
  private int WeaponSel; // index into Groups (the player's lab-assigned firing groups)
                          // RiderLab loadout (owner): the equipped weapon defs drive damage,
                          // cooldowns, salvo composition and knockdown weight. Defaults equal
                          // the original fixed fit, so every harness number is unchanged.
  private LoadoutState Loadout = LoadoutState.DefaultFor(RiderSpecs.AvailableRiders[0]);
  private LoadoutState EnemyLoadout = LoadoutState.DefaultFor(RiderSpecs.AvailableRiders[1]);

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
    // The gunnery cooldown clock (step 3, phase 4e): a
    // Core WeaponComponent for the picked ballistic,
    // synced by EnsureBallistic. Null until the first pick.
    public WeaponComponent Weapon;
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
  private Foe Foe0;
  private bool PrecisionTest => this.Test || this.WeaponsTest || this.BreakTest || this.TerrainTest;
  private bool FfaTest; // --ffa-test: staged three-way AI probe
  private bool TeamTest; // --team-test: staged Story-team probe (allies fight, orders, leader pass, mission end)
  private bool BracketTest; // --bracket-test: staged Tournament bracket probe (NOT in AnyHarness - the bracket alignment under test is live-path code)
  private bool DeployTest; // --deploy-test: staged lab->deploy roster rebuild probe (also NOT in AnyHarness, same reason)
  private bool MissionTest; // --mission-test: Mission front smoke (world facts, base/vista captures, AI march)
  private bool FreezeTest; // AOT_TERRATEST=14: thruster leg freeze probe (own dispatch - stages on the home plaza, no terrace hooks)
  private bool LongshotTest; // --longshot-test: shell line vs sight line at 600u (parallel-fire proof)
  private bool RangeTest; // --range-test: per-weapon Range enforcement proofs (laser reach, LRM clamp, shell burnout)
  private int FoeShots;
  private bool LrmProbe; // --lrm-probe: staged rocket-impact measurement
  private bool BoneProbe; // --bone-probe: per-rider torso-bone local offsets (the obstruction origin audit)
  private bool PpcProbe; // --ppc-probe: PPC damage at a staged 910u lane (owner report 2026-11-23)
  private bool DebrisProbe; // --debris-probe: break a Hector on a steep slope, walk him off, dump the debris rest state
  private bool GuardProbe; // --guard-probe: stage the player (then a teammate) beside a village guard, print its target
  private bool FfProbe; // --ff-probe: teammate behind the player on the camera axis, salvo fired forward - does he get hit?
  private bool SfxProbe; // --sfx-probe: burst of pool sounds after a laser shot - does the laser's player get stolen mid-clip?
  private bool TargetProbe; // --target-probe: Babylon spawn - is the active target the nearest foe, and after its death the next nearest?
  private bool FeedProbe; // --feed-probe: after an R reset (and with the whole wing dead) do team orders still announce in the feed?
  private bool AmbientProbe; // --ambient-probe: wind bed at level in the field, servo bed silent at rest and up at walk speed?
  private bool BeamShot; // --beam-shot: Hector player fires a PPC volley and a laser volley at a staged enemy, one frame captured after each
  private bool BindingsProbe; // --bindings-probe: synthetic TAB-family + order keys through the real _Input path
  private bool StoneShot; // --stone-shot: close capture of the steepest high slope on the mission map (the mountain-stone check)
  private Vector3 StoneCamPos, StoneCamTarget; // --stone-shot: where the stone camera parks and what it faces
  private bool ControlsShot; // --controls-shot: open the F1 controls popup and capture it
  private bool ViewShot; // --view-shot: hilltop view-pitch proof frames
  private bool PointTest; // --point-test: can the reticle be put ON a hilltop foe, per range?
  private bool PointHectorFirst; // --point-hector: select Hector at start (the lab path)
  private bool PointCenter; // --point-center: the foe stands at the mesa top CENTER
  private bool PointWalk; // --point-walk: the player walks at the hill during the sweep
  private bool PointClose; // --point-close: close-steep stands just under the rim (the owner's screenshot position, 2026-11-01)
  private bool PointSwapDone;
  private int PointStage = -1;
  private float PointPitch, PointBest, PointBestPitch, PointT;
  private float PointDbgNext;
  private bool PointHector;
  private bool BrakeTest; // --brake-test: stop-within-1s measurement, both chassis
  private readonly System.Collections.Generic.List<(string Target, Vector3 Point)> LrmImpacts = new();
  private Vector3 EnemyVel;
  private Vector3 PrevEnemyRoot;
  private RiderWalker Foe0TargetW; // foe 0's current AI target (re-picked on a think timer)
  private float Foe0ThinkT;
  // Which rider each side fields (round 22: chosen in the lab).
  private RiderSpec PlayerSpec = RiderSpecs.AvailableRiders[0];
  private RiderSpec EnemySpec = RiderSpecs.Hector;
  private WeaponDef DefEnergy, DefBallistic, DefPodL, DefPodR, DefEnemyBallistic;
  private PartId? EnemyBallisticSlot;
  private readonly System.Collections.Generic.List<(PartId Slot, WeaponDef Def)> GunsEnergy = new(), GunsBallistic = new(), PodGunsL = new(),
    PodGunsR = new();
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
    public WpnGun(PartId slot, WeaponDef def, FirePath path)
    {
      this.Slot = slot;
      this.Def = def;
      this.Path = path;
      this.Component = new WeaponComponent(def);
    }

    public PartId Slot;
    public WeaponDef Def;
    public FirePath Path;

    // The Core component owns the gun's cooldown clock
    // (step 3, phase 3c).
    public WeaponComponent Component { get; }

    // The RiderNode WeaponMount for this gun's slot - the
    // component's anchor in the scene tree (step 3, phase
    // 2a/3c). Null when the slot has no mount (a meshless
    // pod). Firing origins still come from the muzzle math,
    // not the mount - the mount is the part's aim centre,
    // a different point by design.
    public Marker3D Mount { get; set; }
  }
  private sealed class WpnGroup
  {
    public int Num;
    public readonly System.Collections.Generic.List<WpnGun> Guns = new();
    public float DenyT;
  }
  private readonly System.Collections.Generic.List<WpnGroup> Groups = new();
  private bool LabOpen;
  private RiderLab Lab;
  private CanvasLayer UiLayer;
  private bool LabChecked;
  private SelectionStage SelStage; private float SelHoldT;
  private bool Running; // SHIFT held with W this frame (panel readout)
  private readonly System.Random Rng = new System.Random(20261027);
  private Vector3 PrevPlayerRoot;
  private Vector3 PlayerVel;
  // Knockdown by weight (owner): impact weight accumulates over a
  // short window; past 20% of the rider's tonnage it topples.
  private float CombatClock;
  private readonly System.Collections.Generic.List<(MeshInstance3D Mi, float Life)> Puffs = new();
  // Per-weapon hit effects: spark bursts (laser), explosion bundles
  // (rockets). (Cannon scorch decals removed 2026-11-19, owner: the
  // dark squares read fake; do not re-add.)
  private readonly System.Collections.Generic.List<(MeshInstance3D Mi, Vector3 Vel, float Life)> Sparks = new();
  private int FxSparkBursts, FxBooms;
  private readonly RandomNumberGenerator FxRng = new() { Seed = 4242 };
  private bool Exploding; // true while a death explosion breaks every part at once
  private static readonly BoxMesh SparkMesh = new() { Size = new Vector3(0.11f, 0.11f, 0.11f) };
  private readonly System.Collections.Generic.Dictionary<Projectile, Vector3> LastPuff = new();
  private readonly System.Collections.Generic.List<(Label3D L, float Life)> DmgNums = new();
  // ---------- weapons test ----------
  private bool WeaponsTest;
  private bool EnemyMayFire;
  private WeaponsPhase WPhase;
  private double WPhaseT;
  private int WShotsFired;
  private bool WCaptured, WDeadShotQueued, WDeathLogged;
  private Destructible WEnvT;
  private int WEnvFx0, WEnvChunks0, WEnvParticles0;
  private float WJoltSeen;
  private bool WHitCaptured;
  private WeaponsEnvStep WEnvStep;
  private bool WKnocked;
  private double WDeathT, WStrafeT, WLastShotT;
  private float WStrafeDir = 1f;
  private int WPrevShots;
  private float WHpSnapshot;
  private int EnemyShots;
  private int EnemyDmgEvents, PlayerDmgEvents;
  private float EnemyDmgTotal, PlayerDmgTotal;

  // ---------- breakable test ----------
  private bool BreakTest;
  private BreakPhase BPhase; private BreakStep CurrentBStep;
  private double BPhaseT;
  private Vector3 BVec1;
  private double BT0;
  private float BV1, BDragMax;
  private Vector3 BHomeLocal;
  private int BCount1, BCount2;
  private bool BFlag1;
  private bool BSawWreckSwing;
  private Vector3 CamFocus;

  // ---------- terrain test ----------
  private bool TerrainTest;
  private TerrainPhase TPhase;
  private double TPhaseT;
  private float TSlopeYaw;
  private bool TStrideLogged;
  private Vector3 TRunFrom;
  private float TRunMark = -1f;
  private float SplitMaxSeen, LatMaxSeen;
  private float TJumpApex, TJumpGround;
  private bool TJumpTried;
  private FlyStage TJumpStage;
  private float TJumpMarkT;
  private Vector2 TJumpXZ;
  private float TApex2, TBurnDist, TBurnSpeed;
  private Vector2 TFlyStart;
  private bool TParked;

  private Crosshair Cross;
  private SniperScope Scope;
  private ProgressBar BarPlayer, BarEnemy, BarFoe, CdBarThr;
  // The weapons panel lists EVERY fitted weapon (owner,
  // MW4-style): a row per weapon instance, pooled here.
  private const int MaxWeaponRows = 18;
  private readonly ProgressBar[] WpnBars = new ProgressBar[MaxWeaponRows];
  private readonly Label[] WpnLabels = new Label[MaxWeaponRows];
  private readonly Label[] WpnGroupCells = new Label[MaxWeaponRows];
  private readonly TriMark[] WpnMarks = new TriMark[MaxWeaponRows];
  private readonly Control[] WpnRows = new Control[MaxWeaponRows];
  private Label LblFoeHp;
  private Label LblPlayerHp, LblEnemyHp, Banner, BannerSub;
  private Label FeedLabel, LblWeaponStatus, LblThr;
  private readonly System.Collections.Generic.List<(string Text, float Life)> Feed = new();
  // the ONE active enemy (owner: Tab switches) - an index into OpposingTargets(); -1 = not yet picked (the HUD's first pick is the NEAREST living foe,
  // 2026-11-23)
  private int TargetIdx = -1;
  private LeaveOverlay LeaveDialog;
  private MissionEndOverlay EndDialog;
  private TeamOverlay TeamDialog;
  private ControlsOverlay ControlsDialog;
  private CanvasLayer LabLoad; // loading cover held over the lab until the warmup settles (owner)
  private Control LabLoadArt; // the blinking loading art inside the cover (owner)
  private double LabLoadT;
  private PanelContainer PanelHealth, PanelWeapons, PanelTarget; // corner blocks (owner: no bottom dashboard)
  private PanelContainer PanelRadar; // square radar panel, top-right (owner)
  private RadarView Radar;
  private TargetFrame CurrentTargetFrame; // screen-space frame on the active target (owner, 2026-11-11)
  private Label LblRange, LblReticle, LblSpeed;
  private readonly System.Collections.Generic.Dictionary<PartId, (Label Lab, ProgressBar Bar)> PartCells = new();
  private float Shake;
  private float PlayerDroopT, EnemyDroopT;
  // breakable consequences, transient timers
  private float DenyLaserT, DenyAcT, DenyLrmT, HudFlickerT;
  private DenyKind LastDenied = DenyKind.None;
  private int RocketsLaunched, BeamsSpawned;

  // Velocity estimation for aim lead (owner): each rider's
  // per-frame velocity is capped so teleports do not read
  // as motion, then blended toward the new sample.
  private const float VelEstimateCap = 8f;
  private const float VelEstimateBlend = 0.5f;

  private bool Built; // staged build finished (loading fix, owner 2026-11-14)
  private CanvasLayer BuildCover;

  private void EstimateVelocities(float dt)
  {
    if (dt > 0f)
    {
      var v = (this.Player.RootPos - this.PrevPlayerRoot) / dt;
      if (v.Length() > VelEstimateCap)
      {
        v = v.Normalized() * VelEstimateCap; // teleports are not velocity
      }

      this.PlayerVel = this.PlayerVel.Lerp(v, VelEstimateBlend);
      this.PrevPlayerRoot = this.Player.RootPos;
    }
    if (dt > 0f)
    {
      if (this.TickReady(this.Enemy))
      {
        var ev = (this.Enemy.RootPos - this.PrevEnemyRoot) / this.TickDt(this.Enemy, dt);
        if (ev.Length() > VelEstimateCap)
        {
          ev = ev.Normalized() * VelEstimateCap;
        }

        this.EnemyVel = this.EnemyVel.Lerp(ev, VelEstimateBlend);
        this.PrevEnemyRoot = this.Enemy.RootPos;
      }
      if (this.Foe0 != null && this.TickReady(this.Foe0.Walker))
      {
        var fv = (this.Foe0.Walker.RootPos - this.Foe0.PrevRoot) / this.TickDt(this.Foe0.Walker, dt);
        if (fv.Length() > VelEstimateCap)
        {
          fv = fv.Normalized() * VelEstimateCap;
        }

        this.Foe0.Vel = this.Foe0.Vel.Lerp(fv, VelEstimateBlend);
        this.Foe0.PrevRoot = this.Foe0.Walker.RootPos;
      }
      foreach (var a in this.Allies)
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

