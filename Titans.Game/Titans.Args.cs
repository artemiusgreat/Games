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

  private void ParseTestFlags()
  {
    UiSfx.Install(this); // UI clicks on the lab + every popup (owner, 2026-11-24)
    foreach (var arg in OS.GetCmdlineUserArgs())
    {
      this.ParseTestArg(arg);
      this.ParseScenarioArg(arg);
    }
  }

  private void ParseTestArg(string arg)
  {
    if (arg == "--duel-test")
    {
      this._test = true;
    }

    if (arg == "--mission")
    {
      WorldConfig.Mode = WorldConfig.MapMode.Mission; // must land before BuildTerrain below
    }

    if (arg == "--mission-test") { this._missionTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--mission-test" && EnvVars.Value(EnvVars.TerraTest) == "14")
    {
      this._freezeTest = true;
    }

    if (arg == "--longshot-test") { this._longshotTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--range-test") { this._rangeTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--weapons-test")
    {
      this._weaponsTest = true;
    }

    if (arg == "--breakable-test")
    {
      this._breakTest = true;
    }

    if (arg == "--terrain-test")
    {
      this._terrainTest = true;
    }

    if (arg == "--lab-shot")
    {
      this._labShot = true;
    }

    if (arg == "--stand-test")
    {
      this._standTest = true;
    }

    if (arg == "--splat-dump")
    {
      this._splatDump = true;
    }

    if (arg == "--slope-shot")
    {
      this._slopeShot = true;
    }

    if (arg == "--lab-tab=equip")
    {
      this._labEquipTab = true;
    }

    if (arg == "--photo")
    {
      this._photo = true;
    }

    if (arg == "--photo-test") { this._photo = true; this._photoTest = true; }
    if (arg == "--grass-shot") { this._photo = true; this._grassShot = true; }
    if (arg == "--boom-shot")
    {
      this._boomShot = true;
    }

    if (arg == "--flipbook-test")
    {
      this._flipbookTest = true;
    }

    if (arg == "--leave-shot")
    {
      this._leaveShot = true;
    }

    if (arg == "--lag-check")
    {
      this._lagCheck = true;
    }

    if (arg == "--gait-shot")
    {
      this._gaitShot = true;
    }

    if (arg == "--hector-cam")
    {
      this._hectorCam = true;
    }

    if (arg == "--multifit-shot")
    {
      this._multiShot = true;
    }

    if (arg == "--hector-lab")
    {
      this._hectorLab = true;
    }



    if (arg.StartsWith("--enemy-rider=", System.StringComparison.Ordinal) && System.Enum.TryParse<RiderId>(arg.Substring("--enemy-rider=".Length), true,
      out var er))
    {
      this._enemySpec = RiderSpecs.ById(er);
    }

  }

  private void ParseScenarioArg(string arg)
  {
    if (arg.StartsWith("--lab-rider=", System.StringComparison.Ordinal) && System.Enum.TryParse<RiderId>(arg.Substring("--lab-rider=".Length), true,
      out var lr))
    {
      this._labRiderId = lr;
    }

    if (arg.StartsWith("--player-rider=", System.StringComparison.Ordinal) && System.Enum.TryParse<RiderId>(arg.Substring("--player-rider=".Length), true,
      out var pr))
    {
      this._playerSpec = RiderSpecs.ById(pr);
    }


    if (arg == "--ffa-test")
    {
      this._ffaTest = true;
    }

    if (arg == "--team-test") { this._teamTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--bracket-test") { this._bracketTest = true; WorldConfig.Mode = WorldConfig.MapMode.Tournament; }
    if (arg == "--deploy-test") { this._deployTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--lrm-probe")
    {
      this._lrmProbe = true;
    }

    if (arg == "--bone-probe")
    {
      this._boneProbe = true;
    }

    if (arg == "--ppc-probe") { this._ppcProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--debris-probe") { this._debrisProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--guard-probe") { this._guardProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--ff-probe") { this._ffProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--sfx-probe") { this._sfxProbe = true; }
    if (arg == "--target-probe") { this._targetProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--feed-probe") { this._feedProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--ambient-probe") { this._ambientProbe = true; }
    if (arg == "--beam-shot") { this._beamShot = true; }
    if (arg == "--bindings-probe") { this._bindingsProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--stone-shot") { this._stoneShot = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--controls-shot") { this._controlsShot = true; }
    if (arg == "--view-shot")
    {
      this._viewShot = true;
    }

    if (arg == "--point-test")
    {
      this._pointTest = true;
    }

    if (arg == "--point-hector")
    {
      this._pointHectorFirst = true;
    }

    if (arg == "--point-center")
    {
      this._pointCenter = true;
    }

    if (arg == "--point-walk")
    {
      this._pointWalk = true;
    }

    if (arg == "--point-close")
    {
      this._pointClose = true;
    }

    if (arg == "--brake-test")
    {
      this._brakeTest = true;
    }

    if (arg.StartsWith("--team-seed=", System.StringComparison.Ordinal))
    {
      // Harness: pre-form a Story team of N riders
      // (roster order) so the team lab can be captured.
      int nSeed = int.Parse(System.MemoryExtensions.AsSpan(arg, "--team-seed=".Length), System.Globalization.CultureInfo.InvariantCulture);
      TeamRoster.Story.Clear();
      for (int si = 0; si < nSeed && si < RiderSpecs.AvailableRiders.Length; si++)
      {
        TeamRoster.Story.Add(TeamRoster.Make(RiderSpecs.AvailableRiders[si]));
      }
    }
    if (arg.StartsWith("--team-slot=", System.StringComparison.Ordinal))
    {
      TeamRoster.StorySlot = int.Parse(System.MemoryExtensions.AsSpan(arg, "--team-slot=".Length), System.Globalization.CultureInfo.InvariantCulture);
    }
  }

  private void ParseArgsAndSelectScenario()
  {
    this.ParseTestFlags();

    // Diagnostics gate (owner, 2026-11-22): gameplay Dbg
    // lines print only in a test/shot mode or with
    // AOT_VERBOSE set - normal play stays quiet.
    Dbg.On = this._test || this._weaponsTest || this._breakTest || this._missionTest || this._terrainTest || this._lagCheck
        || this._labShot || this._photo || this._photoTest || this._ffaTest || this._teamTest || this._bracketTest
        || this._deployTest || this._pointTest || this._longshotTest || this._rangeTest || this._standTest || this._ppcProbe
        || this._debrisProbe || this._guardProbe || this._ffProbe || this._sfxProbe || this._targetProbe || this._feedProbe
        || this._ambientProbe || this._beamShot || this._controlsShot || this._bindingsProbe || this._stoneShot || this._boneProbe
        || this._brakeTest || this._lrmProbe || this._gaitShot || this._viewShot || this._flipbookTest || this._grassShot || this._boomShot || this._leaveShot
        || OS.HasEnvironment("AOT_VERBOSE");
    if (this._bracketTest)
    {
      SeedBracketTest();
    }
    // Story team (owner, teams stage): the player rider is
    // the roster's currently edited slot - its spec and
    // loadout drive the lab preview now and the leader at
    // deploy. A --player-rider harness flag outranks it.
    if (WorldConfig.IsMission)
    {
      TeamRoster.EnsureStory();
      this._enemyTeam = 1; this._foeTeam = 1; // both defenders guard the same side
      bool playerArg = false;
      foreach (var arg in OS.GetCmdlineUserArgs())
      {
        if (arg.StartsWith("--player-rider=", System.StringComparison.Ordinal))
        {
          playerArg = true;
        }
      }

      if (!playerArg)
      {
        var m0 = TeamRoster.Story[TeamRoster.StorySlot];
        this._playerSpec = m0.Spec;
        this._loadout = m0.Loadout;
      }
    }
    else if (!this.AnyHarness)
    {
      // Tournament (Stage D3): the bracket formed on the
      // team selector takes the field. The driven rider is
      // team 1's first slot (bracket index 0); the enemy
      // seat hosts the opposing team's first rider; the
      // foe seat hosts the next opposing rider in (team,
      // slot) order - or is not built at all when the
      // bracket fields a single opposing rider, so a
      // formed 1v1 stays a 1v1. Explicit --player-rider /
      // --enemy-rider arguments outrank the bracket.
      TeamRoster.EnsureTourney();
      this._bracketActive = true;
      bool pArg = false, eArg = false;
      foreach (var arg in OS.GetCmdlineUserArgs())
      {
        if (arg.StartsWith("--player-rider=", System.StringComparison.Ordinal))
        {
          pArg = true;
        }

        if (arg.StartsWith("--enemy-rider=", System.StringComparison.Ordinal))
        {
          eArg = true;
        }

      }
      if (!pArg)
      {
        var m = TeamRoster.Tourney[0][0];
        this._playerSpec = m.Spec; this._loadout = m.Loadout;
      }
      if (!eArg)
      {
        this._seatEnemyMember = TeamRoster.Tourney[1][0];
        this._enemySpec = this._seatEnemyMember.Spec; this._enemyLoadout = this._seatEnemyMember.Loadout;
      }
      this._enemyTeam = 1;
      this._foeMember = null; this._foeMemberTeam = 2;
      for (int t = 1; t < TeamRoster.Tourney.Count && this._foeMember == null; t++)
      {
        for (int s = 0; s < TeamRoster.Tourney[t].Count; s++)
        {
          var m = TeamRoster.Tourney[t][s];
          if (m == this._seatEnemyMember)
          {
            continue;
          }

          this._foeMember = m; this._foeMemberTeam = t; break;
        }
      }
      this._foeTeam = this._foeMemberTeam;
    }
  }

}
