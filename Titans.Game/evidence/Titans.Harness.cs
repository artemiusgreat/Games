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
    this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, FlatsTrioPlayerZ), FlatsTrioPlayerZ), 0f);
    this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ParkedEnemyZ), ParkedEnemyZ), 0f);
    this.Foe0.Walker.Teleport(new Vector3(FlatsFoeX, Main.HeightAt(FlatsFoeX, ParkedEnemyZ), ParkedEnemyZ), 0f);
  }

  // ---------- stand separation test (--stand-test) ----------
  // The owner's leak (2026-11-15): cycle riders in the open
  // lab (each cycle re-enters OpenLab), then deploy and
  // count the stands. Exactly one may exist in the lab and
  // none may survive into the game world.
  private bool SplatDump; // --splat-dump: bake the terrain splat to proof/splat.png and quit
  private bool SlopeShot; // --slope-shot: staged close views of the center relief
  private int SlopeShotFrames;
  private bool StandTest;
  private enum StandTestStage { FirstSwap, SecondSwap, Deploy, AfterDeploy }
  private const int StandFirstSwapFrame = 25;
  private const int StandSecondSwapFrame = 50;
  private const int StandDeployFrame = 75;
  private const int StandWorldBackFrame = 100;
  private StandTestStage CurrentStandTestStage;
  private int StandTestFrames;



  private const int SlopeShotMinFrames = 4; // frames before the capture may fire
  private const int SlopeShotWallMs = 20000; // wall-ms gate (see below)
  private const int SlopeShotFiredFrames = -100000; // fire-once sentinel parked in the frame counter

  private void UpdateSlopeShot()
  {
    this.SlopeShotFrames++;
    // Wall time, not a frame count: on the software
    // rasterizer the first frames cost ~19s each, so a
    // 40-frame gate outlives any sane timeout.
    if (this.SlopeShotFrames < SlopeShotMinFrames || Time.GetTicksMsec() < SlopeShotWallMs)
    {
      return;
    }

    this.SlopeShotFrames = SlopeShotFiredFrames; // fire once
    // Terrain portraits, not gameplay: the HUD and
    // crosshair stay out of the frame (they only stayed
    // out before because the lab hid them).
    this.SetHudPanelsVisible(false);
    this.Radar.Visible = false;
    this.Cross.Visible = false;
    this.QueueCapture(ProofDir + "slope_vista.png", CaptureTags.SlopeVista, CamMode.SlopeVista, () =>
            this.QueueCapture(ProofDir + "slope_close.png", CaptureTags.SlopeClose, CamMode.SlopeClose, () =>
            this.QueueCapture(ProofDir + "apron_vista.png", CaptureTags.ApronVista, CamMode.ApronVista, () =>
            this.QueueCapture(ProofDir + "sky_zenith.png", CaptureTags.SkyZenith, CamMode.SkyZenith, () =>
            { Dbg.Print("SLOPE SHOTS DONE"); this.GetTree().Quit(0); }))));
  }


  private enum DuelPhase { Settle, EnemyWalk, Twist, Stomp, HeadOn, PlayerLimp, Aim, Shield, Captures }

  // Single-phase duel runs (owner, 2026-12-08): --duel-test=<phase>
  // runs ONLY that phase and quits when it ends, so a battery
  // verdict no longer needs one long launch. Null = the full
  // sequence. Captures is not selectable: its proof frames are
  // queued by the EnemyWalk/Twist/Stomp/HeadOn phases themselves,
  // so those solo runs produce the frames.
  private DuelPhase? DuelPhaseOnly;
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
}
