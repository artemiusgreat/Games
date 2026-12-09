using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{




  private void UpdateBoneProbe(float dt)
  {
    this.BoneT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    if (this.BoneT < BoneSettleSeconds)
    {
      return;
    }

    this.BoneT = 0f;
    this.BoneIdx++;
    if (this.BoneIdx >= RiderSpecs.AvailableRiders.Length)
    {
      Dbg.Print("BONEPROBE DONE");
      this.GetTree().Quit(0);
      return;
    }
    var spec = RiderSpecs.AvailableRiders[this.BoneIdx];
    this.SetRiderSelection(spec.Id, RiderSpecs.AvailableRiders[0].Id);
    // Bone census (owner, 2026-11-25): logic names bones
    // generically (Bones constants) - EVERY rider must
    // define every one of them, or the generic code is
    // silently rider-specific. A missing bone fails here.
    foreach (var bn in Bones.All)
    {
      if (!this.Player.HasBone(bn))
      { Dbg.Err($"BONEPROBE FAIL: {spec.Id} is missing bone {bn} - the shared-armature contract is broken"); this.GetTree().Quit(1); return; }
    }

    var root = this.Player.RootPos;
    var h = RiderWalker.HeadingVec(this.Player.LegsYaw);
    var right = new Vector3(-h.Z, 0f, h.X);
    var off = this.Player.BoneWorldPos(Bones.Torso) - root;
    var muzzles = new StringBuilder();
    foreach (var g in this.GunsEnergy)
    {
      var mo = this.MuzzleForSlot(g.Slot) - root;
      muzzles.Append(CultureInfo.InvariantCulture, $" {g.Slot}:lat{mo.Dot(right):F2}");
    }
    Dbg.Print($"BONEPROBE {spec.Id}: torso local lat={off.Dot(right):F2} fwd={off.Dot(h):F2} h={off.Y:F2} | energy muzzles:{muzzles}");
  }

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
    this.BpT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    if (this.BpPhase == BindingsPhase.Stage && this.BpT > BpStageSeconds)
    {
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this.Player.Teleport(home, 0f);
      var s1 = home + new Vector3(BpMate1OffsetX, 0f, 0f); s1.Y = Main.HeightAt(s1.X, s1.Z);
      var s2 = home + new Vector3(BpMate2OffsetX, 0f, 0f); s2.Y = Main.HeightAt(s2.X, s2.Z);
      this.BpMate1 = this.MakeAlly(TeamRoster.Make(RiderSpecs.ById(RiderId.Hector)), Roles.AllyPrefix + "BP1", 60, 0, s1, 0f, "BPMate1");
      this.BpMate2 = this.MakeAlly(TeamRoster.Make(RiderSpecs.AvailableRiders[0]), Roles.AllyPrefix + "BP2", 61, 0, s2, 0f, "BPMate2");
      this.Allies.Add(this.BpMate1); this.Allies.Add(this.BpMate2);
      var living = this.CompanionList().FindAll(a => !a.Dead);
      Dbg.Print($"BINDPROBE staged: companions={living.Count} first={(living.Count > 0 ? living[0].Spec.Name : "-")}");
      SendKey(Key.Tab, ctrl: true);
      this.BpPhase = BindingsPhase.CycleOne; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.CycleOne && this.BpT > BpStepSeconds)
    {
      var living = this.CompanionList().FindAll(a => !a.Dead);
      var cur = this.ActiveCompanion();
      Dbg.Print($"BINDPROBE ctrl+tab#1 -> companion={(cur != null ? cur.Spec.Name : "null")} (expect living[1] of {living.Count})");
      if (living.Count < 2 || cur != living[1]) { Dbg.Print("BINDPROBE FAIL companion cycle 1"); this.GetTree().Quit(1); return; }
      SendKey(Key.Tab, ctrl: true);
      this.BpPhase = BindingsPhase.CycleTwo; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.CycleTwo && this.BpT > BpStepSeconds)
    {
      var living = this.CompanionList().FindAll(a => !a.Dead);
      var cur = this.ActiveCompanion();
      int expect = living.Count >= 3 ? 2 : 0;
      Dbg.Print($"BINDPROBE ctrl+tab#2 -> companion={(cur != null ? cur.Spec.Name : "null")} (expect living[{expect}])");
      if (cur != living[expect]) { Dbg.Print("BINDPROBE FAIL companion cycle 2"); this.GetTree().Quit(1); return; }
      SendKey(Key.Tab, shift: true);
      this.BpPhase = BindingsPhase.ClosestEnemy; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.ClosestEnemy && this.BpT > BpStepSeconds)
    {
      var cyc = this.OpposingTargets();
      int best = -1; float bd = float.MaxValue;
      for (int i = 0; i < cyc.Count; i++)
      {
        if (cyc[i].Dead || cyc[i].W == null)
        {
          continue;
        }

        float d = this.Player.RootPos.DistanceSquaredTo(cyc[i].W.RootPos);
        if (d < bd) { bd = d; best = i; }
      }
      var tgt = this.ActiveTargetWalker();
      Dbg.Print($"BINDPROBE shift+tab -> targetIdx={this.TargetIdx} expect={best} dist={(tgt != null ? this.Player.RootPos.DistanceTo(tgt.RootPos) : -1f):F1}"
        + $"");
      if (best < 0 || this.TargetIdx != best) { Dbg.Print("BINDPROBE FAIL closest enemy"); this.GetTree().Quit(1); return; }
      SendKey(Key.Key4, shift: true);
      this.BpPhase = BindingsPhase.OrderStop; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.OrderStop && this.BpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE shift+4 -> order={this.CurrentTeamOrder} (expect Hold)");
      if (this.CurrentTeamOrder != TeamOrder.Hold) { Dbg.Print("BINDPROBE FAIL order 4"); this.GetTree().Quit(1); return; }
      SendKey(Key.Key5, shift: true);
      this.BpPhase = BindingsPhase.OrderProtect; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.OrderProtect && this.BpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE shift+5 -> order={this.CurrentTeamOrder} (expect ProtectCompanion); anchor={this.ProtectAnchor()}"
        + $" companion={(this.ActiveCompanion() != null ? this.ActiveCompanion().Walker.RootPos.ToString() : "null")}");
      if (this.CurrentTeamOrder != TeamOrder.ProtectCompanion) { Dbg.Print("BINDPROBE FAIL order 5"); this.GetTree().Quit(1); return; }
      // Sniper view moved T -> RMB (owner, 2026-11-25):
      // RMB toggles it on, T must do nothing, RMB again
      // toggles it off - all through the real _Input.
      SendMouse(MouseButton.Right);
      this.BpPhase = BindingsPhase.SniperOn; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.SniperOn && this.BpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE rmb#1 -> sniper={this.Sniper} (expect True)");
      if (!this.Sniper) { Dbg.Print("BINDPROBE FAIL sniper on RMB"); this.GetTree().Quit(1); return; }
      SendKey(Key.T);
      this.BpPhase = BindingsPhase.SniperTKey; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.SniperTKey && this.BpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE T -> sniper={this.Sniper} (expect True - T is unbound)");
      if (!this.Sniper) { Dbg.Print("BINDPROBE FAIL T still toggles sniper"); this.GetTree().Quit(1); return; }
      SendMouse(MouseButton.Right);
      this.BpPhase = BindingsPhase.SniperOff; this.BpT = 0f;
    }
    else if (this.BpPhase == BindingsPhase.SniperOff && this.BpT > BpStepSeconds)
    {
      Dbg.Print($"BINDPROBE rmb#2 -> sniper={this.Sniper} (expect False)");
      bool ok = !this.Sniper;
      Dbg.Print(ok ? "BINDPROBE PASS" : "BINDPROBE FAIL sniper off RMB");
      this.GetTree().Quit(ok ? 0 : 1);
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
  private PpcPhase CurrentPpcPhase;
  private double PpcT;
  private int PpcTry;
  private float PpcHp0;
  private float PpcCastT;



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
  private DebrisPhase DbPhase;
  private double DbT;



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
  private GuardPhase GpPhase;
  private double GpT;
  private Ally GpGuard, GpMate, GpGuard2;
  private int GpShots0;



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
  private BindingsPhase BpPhase;
  private double BpT;
  private Ally BpMate1, BpMate2;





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
  private double BoneT;
  private const float BoneSettleSeconds = 0.6f;
  private int BoneIdx = -1;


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
  private FfPhase CurrentFfPhase;
  private double FfT;
  private Ally FfMate;
  private float FfMateHp0, FfEnemyHp0;
  private bool FfCase1;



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
  private LrmCase CurrentLrmCase = LrmCase.NotStarted;
  private bool LrmFired;
  private int LrmImpactBase;
  private double LrmT;
  private int LrmLaunched0;
  private Vector3 LrmAim;








  // ---------- Ambient probe ----------
  // Owner (2026-11-24, servo revised 2026-12-09): the wind
  // and servo beds. The harness replaces the live step, so
  // the probe steps StepAmbient itself: at rest the wind
  // must sit at its field level and the servo at the
  // floor; with the player at full walk speed (fed into
  // PlayerVel, the field the live step maintains) the
  // servo must rise - but quietly now (max -40, so the
  // walk-speed level sits around -41, well under the old
  // -16 that read as the wind getting very loud).
  private enum AmbientPhase { Rest, Walking }
  private const float AmbStepSeconds = 0.05f;
  private const double AmbRestSeconds = 5.0;
  private const double AmbWalkSeconds = 2.0;
  private const float AmbWalkSpeedZ = 4.2f;
  private const float AmbWindDbMin = -41f;
  private const float AmbWindDbMax = -35f;
  private const float AmbRestServoMaxDb = -50f;
  private const float AmbWalkServoMinDb = -45f;
  private const float AmbWalkServoMaxDb = -38f;
  private AmbientPhase AmbPhase;
  private double AmbT;
  private float AmbRestServo;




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
  private FeedPhase FpPhase;
  private double FpT;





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
  private TargetPhase TgtPhase;
  private double TgtT;
  private int TgtFirstIdx = -2;
  private float TgtFirstRange;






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
  private SfxPhase CurrentSfxPhase;
  private double SfxT;



  // ---------- captures / camera ----------


  private enum PhotoPhase { Settle, Capture }





}
