using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// RiderWalker: reusable procedural gait + two-bone IK for a rigged rider FBX,
// extracted from the original walker test scene and
// generalized: any heading (not just -Z), signed speed (reverse stepping),
// turn-in-place stepping, torso twist/pitch aim on the torso bone, and bone
// data derived per-model from the rest pose -- the knee pole comes from the
// rest pose, so digitigrade and plantigrade legs both
// work with no hardcoded bend direction.
//
// Drive model: every frame the owner calls SetDrive(legsYaw, targetSpeed)
// and StepFrame(delta). The walker advances its root along the legs heading,
// plants feet in WORLD space (targets sampled from Main.HeightAt at each
// foot's own XZ), solves hip/knee/ankle by analytic two-bone IK written as
// skeleton global pose overrides, and sets the root height/tilt from the
// feet. Collisions are the owner's job: after stepping, the owner may call
// ApplyRootXZ to push the root out of an obstacle; planted feet stay put.
public partial class RiderWalker : Node3D
{
  public struct Config
  {
    public string Label { get; set; }
    public string ModelPath { get; set; }
    public float TargetHeight { get; set; }
    public float StepTime { get; set; }
    public float StepThreshold { get; set; }
    public float StepLift { get; set; }
    public float Accel { get; set; }
    public float CollisionRadius { get; set; }
    // plantigrade chassis (Demeter): mirror the rest-pose knee pole so the knee bends FORWARD, human-style (owner round 22)
    public bool FlipKneePole { get; set; }
    // purify the rest pole to the sagittal plane, same side (a rest pole with an inward lateral part X-es the legs)
    public bool SagittalKneePole { get; set; }
  }

  private sealed class Leg
  {
    public string Name;
    public int Hip, Knee, Ankle;
    public Vector3 Hrest, Krest, Arest;
    public Basis HrestBasis, KrestBasis;
    public float L1, L2;
    public Vector3 ThighRestDir, ShinRestDir;
    public Vector3 PoleSk;
    public Vector3 SoleOffLocal;
    public Basis M0;
    public Vector3 SoleOffFrame;
    public Vector2 HomeLocal;
    public float AnkleAboveSoleW;
    public bool Planted = true;
    public Vector3 SoleTarget;
    public Basis PlantBasisW;
    public Basis CurBasisW;
    public Vector3 StepFrom, StepTo;
    public Vector3 StepFromLocal, StepToLocal; // swing endpoints in the yaw (facing) frame
    public Basis StepBasisFrom, StepBasisTo;
    public float StepT = -1f;
    public float StepDur; // this step's swing duration (cfg StepTime, shortened when the stride budget caps the trail)
    public Transform3D SolvedAnklePose;
    public Vector3 SolvedSoleWorld;
    public Vector3 PrevSoleWorld;
    public bool HasPrev;
    public float LastPlantedDiff;
    public bool Disabled;
  }

  private const float StandReachFactor = 0.90f;
  private const float AirborneSoleDrop = 10.5f; // SoleLevel: the soles hang this far under the root when no foot is planted
                                                // Thruster tuning is class-driven (owner,
                                                // 2026-12-12): burn, recharge, climb and accel
                                                // live in CombatMath, anchored at class 5 on
                                                // the tuned values; fall gravity and terminal
                                                // velocity stay exact constants here.
  private const float FallGravity = 24f;
  private const float FallTerminalSpeed = -18f;
  private const float JoltAngleScale = 0.055f; // impact jolt: push strength to rock angle
                                               // Gait and body tuning (single-use values included, per
                                               // the owner's tightened standard).
  private const float AirborneHeightEpsilon = 0.02f; // jump height above which the rider counts as airborne
  private const float SoleDropEngageHeight = 0.05f;  // jump height at which the sole level switches to the hang drop
  private const float TorsoPitchMin = -0.32f, TorsoPitchMax = 0.48f;   // the torso bone's pitch stops
  private const float TorsoRenderPitchMin = -0.85f, TorsoRenderPitchMax = 0.32f; // rendered pitch clamp (droop included)
  private const float MinDirLengthSq = 0.01f;        // squared length below which a direction is unusable
  private const float MinHipRiseSq = 0.25f;          // hip-rise radicand floor
  private const float StrideBudgetReserve = 0.97f;   // stride budget keeps this fraction of full reach (a whisker of bend)
  private const float MinStrideBudgetSq = 0.42f;     // stride-budget radicand floor
  private const float MinPushLengthSq = 1e-10f;      // push-out deltas below this are no-ops
  private const double MaxFrameDelta = 0.1;          // a frame's simulated time is capped here
  private const int MaxGaitSubsteps = 40;            // substep guard per frame
  private const float MinDriveSpeed = 0.01f;         // speeds at or below this read as stopped
  private const float MinStepDuration = 0.01f;       // step-duration divisor guard
  private const float FootClampEpsilon = 0.001f;     // a foot clamp counts as moved past this
  private const float StrideCapSlack = 0.001f;       // trail-vs-demand slack that detects the stride budget capping
  private const float BrakeDetectEpsilon = 0.001f;   // target-vs-speed slack in the braking test
  private const float BrakeOvershootFactor = 1.15f;  // brake rate overshoot (stop inside one second incl. detection lag)
  private const float CohesionWindowSeconds = 0.25f; // blocked-coherence sampling window
  private const float CohesionBlockedSeconds = 0.25f; // blocked must persist this long to read Blocked
  private const float CohesionMinWant = 0.02f;       // asked-for travel below this leaves the ratio at 1
  private const float CohesionBlockedRatio = 0.35f;  // progress ratio below which the way reads blocked
  private const float CohesionPinnedRatio = 0.1f;    // net-progress ratio below which the rider reads pinned (going nowhere at all)
  private const float SettleSpeedThreshold = 0.15f;  // settling: live speed below this
  private const float SettleYawRateThreshold = 0.05f; // settling: yaw rate below this
  private const float SettleStepThreshold = 0.10f;   // settling: step-lift lag threshold
  private const float TrailFloor = 0.65f;            // the trail threshold never drops below this
  private const float GroundCarryEpsilon = 0.01f;    // a planted foot re-seats past this ground delta
  private const float GroundCarryDropMax = 2.0f;     // ...and follows a descending surface down at most this far
  private const float HangDropExtra = 0.5f;          // flight hang: soles sit this far past full leg extension
  private const float BobDoubleSupport = -0.09f, BobSingleSupport = -0.02f;
  private const float BobEaseRate = 6f, GroundFollowRate = 8f, SwayEaseRate = 5f;
  private const float FallRestHeight = 2.0f;         // knocked down: hips rest this far above the lower sole
  private const float FallAmountEpsilon = 0.001f;    // fall amount above which the fall pose applies
  private const float FallTipAngle = 1.32f;          // rad (~76 deg): the fall's full tip
  private const float FallUpEaseRate = 10f, UpEaseRate = 3.5f;
  private const float MinFootSpan = 0.5f;            // lateral foot-span floor for the roll estimate
  private const float MaxRootTilt = 0.25f;           // rad: the root's terrain tilt is capped here (0.23 -> 0.25 at the owner's word, 2026-11-27)
  private const float TiltGradientProbe = 1.5f;      // u: fore/aft probe distance for the pitch gradient
  private const float MinJoltEnvelope = 0.002f;      // jolt envelope below which the rock is dropped
  private const float JoltDecayRate = 2.4f;          // jolt envelope decay per second
  private const float RecoilPitchAngle = 0.05f;      // torso pullback: the full recoil lean, rad (~3 deg)
  private const float RecoilDecayRate = 3f;          // recoil envelope decay per second (~0.33 s to settle)
  private const float IkMinReachFraction = 0.05f, IkMaxReachFraction = 0.999f; // IK target distance clamp, as reach fractions
  private const float MinPoleLengthSq = 1e-6f;       // IK pole-vector degeneracy guard
  private const float MinBindWeight = 0.01f;         // skin weights below this don't count toward a mesh's dominant bone
                                                     // Torso twist was clamped to ±135° (a 270° arc) until 2026-10-29,
                                                     // when the owner removed the clamp: the torso rotates the full
                                                     // 360°, including fully backward. The setter below no longer
                                                     // clamps; angles wrap naturally through WrapAngle upstream.

  private Config Cfg;
  private Node3D Inner;
  private Skeleton3D Skel;
  private bool Built;
  private float ScaleF = 1f;
  private Transform3D Chain;
  private Transform3D HolderXf;
  private Transform3D SkelGlobal;

  private readonly Leg LegL = new Leg { Name = "L" };
  private readonly Leg LegR = new Leg { Name = "R" };

  private int TorsoBone = -1;
  private Basis TorsoM0;
  private Vector3 TorsoRestOrigin;
  private Vector3 TorsoFwdBoneLocal = Vector3.Forward;

  // drive state
  private Basis RootBasis = Basis.Identity;
  private Vector3 UpEased = Vector3.Up;
  private float PrevYaw;
  private float YawRate;
  private float BrakeV; // the current braking episode's captured rate (owner: no inertia)
  private float JumpH, JumpVel;
  private float GroundY; // gait-followed root height; the jump arc rides on top unsmoothed
  public bool JumpJets { get; set; } // thrusters mounted AND chassis capable (set by the duel from spec+loadout)
  // thruster load 0..1: burning drains it (~2.2s of flight); recharges whenever not burning, even mid-air (owner round 22)
  public float JumpCharge { get; set; }
  public float JumpHeight => this.JumpH;
  public bool Airborne => this.JumpH > AirborneHeightEpsilon;

  private bool ThrustHeld;
  public bool Thrusting { get; private set; }

  // Thrusters (owner, replacing the ballistic jump): HOLD the
  // key to fly. SetThrust is the held state; while held with
  // charge remaining the jets climb (capped ~10.5 u/s) and drain
  // the full charge in ~2.2s of burn - enough to rise well above
  // a 14u enemy. Release the key or empty the tanks and gravity
  // (24 u/s^2, terminal -18) brings the rider down. A partial
  // charge flies proportionally lower. The charge auto-refills
  // on the ground in ~5s.
  public void SetThrust(bool on) => this.ThrustHeld = on;
  private float TargetSpeed;
  private float Bob;
  private Vector3 Sway = Vector3.Zero;
  private double Acc;
  // Blocked coherence (owner, 2026-11-11): signed travel
  // along the drive heading, summed over a 0.25s window,
  // vs the travel the drive asked for in that window. The
  // duel's push-out resolves once per frame AFTER the
  // walker moves, so a wall's snap-back lands inside one
  // substep as backward travel: a per-substep MAGNITUDE
  // ratio reads it as full progress (advance +0.027, snap
  // back -0.026 -> |net| = the wanted step) and can never
  // fire - measured on the phase-12 trace, 2026-11-11.
  // Signed projection over a window cancels the pair:
  // advance and snap-back sum to ~0 while the asked-for
  // travel keeps accumulating. Sustained near-zero
  // progress while driving means the way is blocked.
  // TELEMETRY ONLY since round 3 (owner, 2026-11-11:
  // 'remove any special conditions for leg movement when
  // blocked - I want to see how it acts naturally at
  // colliders'): nothing in the gait reads this any more;
  // the harness uses it to time its phase-12 verdict.
  // The 2026-12-10 exception reads a DIFFERENT signal -
  // Pinned (net displacement, below) gates new steps
  // while the root goes nowhere; the signed ratio here
  // stays telemetry-only (a wall slide reads Blocked
  // while the root still moves).
  private Vector2 CohPrev; private bool CohInit;
  private float CohWinNet; private float CohWinWant; private float CohWinT;
  private float CohRatio = 1f; private float CohBlockT;
  public bool Blocked => this.CohBlockT > CohesionBlockedSeconds;
  // Pinned (owner, 2026-12-10): the same window, but on NET
  // displacement - the root going nowhere at all - where
  // Blocked above is signed progress along the heading. A
  // wall slide reads Blocked but not Pinned, so only Pinned gates the gait.
  private Vector2 CohWinNetVec; private float CohNetRatio = 1f; private float CohPinT;
  public bool Pinned => this.CohPinT > CohesionBlockedSeconds;
  private bool FreezeLegs; // thruster flight: legs held (owner, 2026-11-11 round 4)
  private int PlantedFrames;
  private float HipRiseW;
  private float HipAboveHolderW;
  private float StrideBudgetW; // max half-stride (world units) the leg geometry can plant without over-extending

  public bool StepMidCrossed { get; private set; }
  public string Label => this.Cfg.Label;
  public Skeleton3D Skeleton => this.Skel;

  // The step-3 scene shell this walker was built under
  // (set by the construction seam in BuildRider). Null for
  // a walker built outside the seam.
  public RiderNode Host { get; set; }

  // Free the whole rider tree: the shell when there is
  // one, the walker itself otherwise. Rebuild paths call
  // this instead of QueueFree so no empty shell is left
  // behind in the scene.
  public void FreeRider()
  {
    if (this.Host != null)
    {
      this.Host.QueueFree();
    }
    else
    {
      this.QueueFree();
    }
  }
  public Node3D ModelRoot => this.Inner;

  // Re-run material collection (e.g. after the part system replaced a
  // mesh instance inside the model): clears the registry and duplicates
  // fresh per-instance materials for every mesh currently in the model.
  public void RefreshMaterials()
  {
    this.Mats.Clear();
    this.CollectMats(this.Inner);
  }
  public bool IsReady => this.Built;
  public float Speed { get; private set; }

  // The walker's current sole level: the higher planted sole, or
  // - airborne - the soles hanging ~10.5u under the root. Roof
  // grounding (GroundHere) and the duel's roof collision gate
  // both key on this: it is what "already at roof level" means.
  public float SoleLevel
  {
    get
    {
      float s = float.MinValue;
      bool anyPlanted = false;
      if (this.LegL.Planted)
      {
        s = Mathf.Max(s, this.LegL.SoleTarget.Y);
        anyPlanted = true;
      }

      if (this.LegR.Planted)
      {
        s = Mathf.Max(s, this.LegR.SoleTarget.Y);
        anyPlanted = true;
      }

      if (!anyPlanted)
      {
        s = this.RootPos.Y - AirborneSoleDrop;
      }

      if (this.JumpH > SoleDropEngageHeight)
      {
        s = Mathf.Max(s, this.RootPos.Y - AirborneSoleDrop);
      }

      return s;
    }
  }

  // Foot ground: the terrain (owner, 2026-11-27: roofs and
  // decks are gone with the buildings - nothing else is
  // walkable).
  private static float GroundHere(float x, float z) => Main.HeightAt(x, z);
  public float LegsYaw { get; private set; }
  public float CollisionRadius => this.Cfg.CollisionRadius;
  public float Height => this.Cfg.TargetHeight;
  public Vector3 RootPos { get; private set; }
  public int Steps { get; private set; }
  // Last foot plant (world position + foot basis), for the
  // snow footprints (Titans.Snow).
  public Vector3 LastPlantPos { get; set; }
  public Basis LastPlantBasis { get; set; }
  public float MaxSlide { get; private set; }

  private float TorsoPitchValue;
  // Unclamped (owner, 2026-10-29): full 360° torso rotation.
  public float TorsoTwist { get; set; }
  public float TorsoPitch
  {
    get => this.TorsoPitchValue;
    set => this.TorsoPitchValue = Mathf.Clamp(value, TorsoPitchMin, TorsoPitchMax);
  }
  // The AIM pitch (owner, round 13): the mouse target is NOT bound
  // by the torso's clamp - the reticle must reach the
  // ground in front of the feet and the sky above. The torso mesh
  // follows TorsoPitch to its stops; the aim direction uses this
  // wider range (Titans owns the live value; NaN there means
  // "follow TorsoPitch", which is what every harness phase sets).
  public float AimPitchWide { get; set; }
  public float TorsoYawWorld => this.LegsYaw + this.TorsoTwist;

  // Combat state set by the owner: a halted walker keeps its last solved
  // pose (feet stay planted) and only the torso droop still animates.
  public bool Halted { get; set; }
  public float Droop { get; set; }

  // Breakable-parts state (owner-driven): a wrecked (disabled) leg
  // keeps stepping with the gait - the whole rider is slower via
  // SpeedFactor, and the wrecked leg moves at that same reduced
  // pace (owner's round-7 call; the earlier rigid drag read as the
  // leg floating). LimpRoll leans the body (toward the model's left
  // when positive).
  public float SpeedFactor { get; set; }

  public RiderWalker()
  {
    this.SetThrusterClass(CombatMath.ThrusterReferenceClass);
    this.JumpCharge = 1f;
    this.LastPlantBasis = Basis.Identity;
    this.AimPitchWide = float.NaN;
    this.SpeedFactor = 1f;
  }
  public float LimpRoll { get; set; }

  // Fallen state (owner's rule, third iteration): a rider falls ONLY
  // when it loses a leg, and it never gets back up. The fall tips the
  // root toward FallDirW by up to ~76 degrees over 0.5s and drops the
  // hips to rest height - then it stays there until reset. While down
  // the drive is suppressed and no new steps begin, but the torso can
  // still twist and the weapons still fire (a prone turret).
  private float FallT = -1f;
  private float FallAmt;
  private Vector3 FallDirW = Vector3.Forward;
  public bool IsKnockedDown => this.FallT >= 0f;
  public float FallAmount => this.FallAmt;

  public bool TryKnockDown(Vector3 awayDirW)
  {
    if (this.FallT >= 0f || this.Halted)
    {
      return false;
    }

    var d = new Vector3(awayDirW.X, 0f, awayDirW.Z);
    this.FallDirW = d.LengthSquared() > MinDirLengthSq ? d.Normalized() : Vector3.Forward;
    this.FallT = 0f;
    this.FallAmt = 0f;
    return true;
  }

  public void SetLegDisabled(bool left, bool disabled)
  {
    var leg = left ? this.LegL : this.LegR;
    leg.Disabled = disabled;
    if (disabled)
    {
      leg.HasPrev = false;
    }
  }

  public bool LegDisabled(bool left) => (left ? this.LegL : this.LegR).Disabled;
  public Vector3 SoleWorld(bool left) => (left ? this.LegL : this.LegR).SolvedSoleWorld;
  public bool LegPlanted(bool left) => (left ? this.LegL : this.LegR).Planted;
  public Vector3 SolePos(bool left) => (left ? this.LegL : this.LegR).SoleTarget;

  // Foot-target clamp (owner, 2026-11-11: leg-collider
  // option 1 - 'clamp the foot targets'): the OWNER may
  // supply a clamp that pulls a step's landing point out
  // of obstacle footprints before the step begins, so a
  // foot plants short of a wall instead of inside it.
  // Null = no clamping (standalone walker use). The
  // stride simply shortens on the blocked side; no gait
  // mode changes - the same generic trigger fires.
  public Func<Vector3, Vector3> FootClamp { get; set; }
  public Vector3 VelocityVec => HeadingVec(this.LegsYaw) * this.Speed;

  // World position of a skeleton bone (muzzle hardpoints, aim points).
  public Vector3 BoneWorldPos(string name)
  {
    if (this.Skel == null)
    {
      return this.GlobalPosition;
    }

    int idx = this.Skel.FindBone(name);
    if (idx < 0)
    {
      return this.GlobalPosition;
    }

    return this.Skel.GlobalTransform * this.Skel.GetBoneGlobalPose(idx).Origin;
  }

  // Does this rig carry the named bone? The harness bone
  // census guards the shared-armature contract (see Bones).
  public bool HasBone(string name) => this.Skel != null && this.Skel.FindBone(name) >= 0;

  public static Vector3 HeadingVec(float yaw) => new Vector3(-Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw));
  public static float YawOf(Vector3 dir) => Mathf.Atan2(-dir.X, -dir.Z);
  public static float WrapAngle(float a)
  {
    while (a > Mathf.Pi)
    {
      a -= Mathf.Tau;
    }

    while (a < -Mathf.Pi)
    {
      a += Mathf.Tau;
    }

    return a;
  }

  // Call once after the walker is inside the tree.
  public void Init(Config cfg, Vector3 spawnPos, float legsYaw)
  {
    this.Cfg = cfg;
    var packed = GD.Load<PackedScene>(cfg.ModelPath);
    if (packed == null) { Dbg.Err($"{cfg.Label} FAIL: {cfg.ModelPath} did not load"); return; }
    this.Inner = packed.Instantiate<Node3D>();
    this.AddChild(this.Inner);

    this.Skel = FindSkeleton(this.Inner);
    var armBones = ArmChainBones(this.Skel);
    var raw = MeasureWorldAabb(this.Inner);
    float s = cfg.TargetHeight / raw.Size.Y;
    this.ScaleF = s;
    this.Scale = Vector3.One * s;
    var a = MeasureWorldAabb(this.Inner);
    // Depth anchoring uses the CORE aabb (geometry bound outside
    // the arm chains): the arms are appendages whose rest swing -
    // e.g. a baked elbow raise - must not drag the body off its
    // root. Width, height and ground still use the full aabb.
    var core = MeasureWorldAabb(this.Inner, armBones);
    bool haveCore = core.Size.Y > 0f;
    float corePosZ = haveCore ? core.Position.Z : a.Position.Z;
    float coreSizeZ = haveCore ? core.Size.Z : a.Size.Z;
    var shift = new Vector3(
        -a.Size.X / 2f - a.Position.X,
        -a.Position.Y,
        -coreSizeZ / 2f - corePosZ);
    this.Inner.Position += shift / s;
    var chk = MeasureWorldAabb(this.Inner);
    Dbg.Print($"{cfg.Label} normalized AABB pos={chk.Position} size={chk.Size} coreDepth={coreSizeZ:F3} scale={s:F4}");

    // Blender FBX faces +Z after import; rotate so it faces -Z at yaw 0.
    this.Rotation = new Vector3(0f, Mathf.Pi, 0f);
    this.Position = spawnPos;

    if (this.Skel == null) { Dbg.Err($"{cfg.Label} FAIL: no Skeleton3D"); return; }
    this.CollectMaterials();
    var names = new string[this.Skel.GetBoneCount()];
    for (int i = 0; i < names.Length; i++)
    {
      names[i] = this.Skel.GetBoneName(i);
    }

    Dbg.Print($"{cfg.Label} skeleton bones={names.Length}: {string.Join(",", names)}");

    this.TorsoBone = this.Skel.FindBone(Bones.Torso);
    this.InitLegs();
    if (this.LegL.Hip < 0 || this.LegR.Hip < 0) { Dbg.Err($"{cfg.Label} FAIL: leg bones not found"); return; }

    this.LegsYaw = legsYaw;
    this.PrevYaw = legsYaw;
    this.RootPos = spawnPos;
    this.RootBasis = Basis.Identity.Rotated(Vector3.Up, legsYaw + Mathf.Pi);
    this.HolderXf = this.GlobalTransform;
    this.SkelGlobal = this.HolderXf * this.Chain;
    this.Built = true;
    Dbg.Print($"{cfg.Label} walker ready at {spawnPos} yaw={legsYaw:F2}");
  }

}
