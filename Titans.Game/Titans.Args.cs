using Godot;
using System;
using System.Globalization;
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
    this.ParseDuelTestArg(arg);

    if (arg == "--mission")
    {
      WorldConfig.Mode = WorldConfig.MapMode.Mission; // must land before BuildTerrain below
    }

    if (arg == "--mission-test") { this.MissionTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--mission-test" && EnvVars.Value(EnvVars.TerraTest) == "14")
    {
      this.FreezeTest = true;
    }

    if (arg == "--longshot-test") { this.LongshotTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--range-test") { this.RangeTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--weapons-test")
    {
      this.WeaponsTest = true;
    }

    if (arg == "--breakable-test")
    {
      this.BreakTest = true;
    }

    if (arg == "--terrain-test")
    {
      this.TerrainTest = true;
    }

    this.ParseLabArg(arg);

    if (arg == "--photo")
    {
      this.Photo = true;
    }

    if (arg == "--photo-test") { this.Photo = true; this.PhotoTest = true; }
    if (arg == "--grass-shot") { this.Photo = true; this.GrassShot = true; }
    if (arg == "--boom-shot")
    {
      this.BoomShot = true;
    }

    if (arg == "--flipbook-test")
    {
      this.FlipbookTest = true;
    }

    if (arg == "--leave-shot")
    {
      this.LeaveShot = true;
    }

    if (arg == "--lag-check")
    {
      this.LagCheck = true;
    }

    if (arg == "--gait-shot")
    {
      this.GaitShot = true;
    }

    if (arg == "--death-shot")
    {
      this.DeathShot = true;
    }

    if (arg == "--heavy-cam")
    {
      this.HeavyCam = true;
    }

    if (arg == "--multifit-shot")
    {
      this.MultiShot = true;
    }

    if (arg == "--heavy-lab")
    {
      this.HeavyLab = true;
    }



    if (arg.StartsWith("--enemy-rider=", StringComparison.Ordinal) && Enum.TryParse<RiderId>(arg.Substring("--enemy-rider=".Length), true,
      out var er))
    {
      this.EnemySpec = RiderSpecs.ById(er);
    }

  }

  // --duel-test runs the whole duel battery; --duel-test=<phase>
  // runs one phase only (owner, 2026-12-08: the evidence split -
  // a verdict must not need one long launch). Captures is not
  // selectable: its frames are queued by the walk/twist/stomp/
  // head-on phases themselves.
  // Lab capture flags, split out of ParseTestArg
  // (method-length cap).
  private void ParseLabArg(string arg)
  {
    if (arg == "--lab-shot")
    {
      this.LabShot = true;
    }

    if (arg == "--stand-test")
    {
      this.StandTest = true;
    }

    if (arg == "--splat-dump")
    {
      this.SplatDump = true;
    }

    if (arg == "--slope-shot")
    {
      this.SlopeShot = true;
    }

    if (arg == "--lab-tab=equip")
    {
      this.LabEquipTab = true;
    }

    if (arg == "--lab-tab=shields")
    {
      this.LabShieldsTab = true;
    }

    if (arg.StartsWith("--lab-right=", StringComparison.Ordinal))
    {
      this.LabRightTab = arg.Substring("--lab-right=".Length);
    }

    if (arg == "--lab-group-cycle")
    {
      this.LabGroupCycle = true;
    }

    if (arg.StartsWith("--lab-shield=", StringComparison.Ordinal)
      && int.TryParse(arg.AsSpan("--lab-shield=".Length), out int labShield))
    {
      this.LabShieldClass = labShield;
    }

    if (arg.StartsWith("--lab-thruster=", StringComparison.Ordinal)
      && int.TryParse(arg.AsSpan("--lab-thruster=".Length), out int labThruster))
    {
      this.LabThrusterClass = labThruster;
    }

    if (arg.StartsWith("--lab-class=", StringComparison.Ordinal)
      && int.TryParse(arg.AsSpan("--lab-class=".Length), out int labClass))
    {
      this.LabWeaponClass = labClass;
    }

  }

  private void ParseDuelTestArg(string arg)
  {
    if (arg == "--duel-test")
    {
      this.Test = true;
    }

    if (arg.StartsWith("--duel-test=", StringComparison.Ordinal))
    {
      this.Test = true;
      var name = arg["--duel-test=".Length..];
      if (Enum.TryParse<DuelPhase>(name, true, out var phase) && phase != DuelPhase.Captures)
      {
        this.DuelPhaseOnly = phase;
      }
      else
      {
        Dbg.Err($"DUEL unknown or unselectable phase '{name}' - running the full sequence");
      }
    }
  }

  private void ParseScenarioArg(string arg)
  {
    if (arg.StartsWith("--lab-rider=", StringComparison.Ordinal) && Enum.TryParse<RiderId>(arg.Substring("--lab-rider=".Length), true,
      out var lr))
    {
      this.LabRiderId = lr;
    }

    if (arg.StartsWith("--player-rider=", StringComparison.Ordinal) && Enum.TryParse<RiderId>(arg.Substring("--player-rider=".Length), true,
      out var pr))
    {
      this.PlayerSpec = RiderSpecs.ById(pr);
      this.PlayerRiderFlag = pr;
    }


    if (arg == "--ffa-test")
    {
      this.FfaTest = true;
    }

    if (arg == "--team-test") { this.TeamTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--sniper-switch-probe") { this.SniperSwitchProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--bracket-test") { this.BracketTest = true; WorldConfig.Mode = WorldConfig.MapMode.Tournament; }
    if (arg == "--deploy-test") { this.DeployTest = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--lrm-probe")
    {
      this.LrmProbe = true;
    }

    if (arg == "--bone-probe")
    {
      this.BoneProbe = true;
    }

    if (arg == "--ppc-probe") { this.PpcProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--debris-probe") { this.DebrisProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--guard-probe") { this.GuardProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--ff-probe") { this.FfProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--sfx-probe") { this.SfxProbe = true; }
    if (arg == "--target-probe") { this.TargetProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--feed-probe") { this.FeedProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--ambient-probe") { this.AmbientProbe = true; }
    if (arg == "--beam-shot") { this.BeamShot = true; }
    if (arg == "--beam-sky") { this.BeamShot = true; this.BeamSkyOnly = true; }
    if (arg == "--beam-track-probe") { this.BeamTrackProbe = true; }
    if (arg == "--bindings-probe") { this.BindingsProbe = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--stone-shot") { this.StoneShot = true; WorldConfig.Mode = WorldConfig.MapMode.Mission; }
    if (arg == "--controls-shot") { this.ControlsShot = true; }
    if (arg == "--view-shot")
    {
      this.ViewShot = true;
    }

    if (arg == "--point-test")
    {
      this.PointTest = true;
    }

    if (arg == "--point-heavy")
    {
      this.PointHeavyFirst = true;
    }

    if (arg == "--point-center")
    {
      this.PointCenter = true;
    }

    if (arg == "--point-walk")
    {
      this.PointWalk = true;
    }

    if (arg == "--point-close")
    {
      this.PointClose = true;
    }

    if (arg == "--brake-test")
    {
      this.BrakeTest = true;
    }

    if (arg.StartsWith("--team-seed=", StringComparison.Ordinal))
    {
      // Harness: pre-form a Story team of N riders
      // (roster order) so the team lab can be captured.
      int nSeed = int.Parse(MemoryExtensions.AsSpan(arg, "--team-seed=".Length), CultureInfo.InvariantCulture);
      TeamRoster.Story.Clear();
      for (int si = 0; si < nSeed && si < RiderSpecs.AvailableRiders.Length; si++)
      {
        TeamRoster.Story.Add(TeamRoster.Make(RiderSpecs.AvailableRiders[si]));
      }
    }
    if (arg.StartsWith("--team-slot=", StringComparison.Ordinal))
    {
      TeamRoster.StorySlot = int.Parse(MemoryExtensions.AsSpan(arg, "--team-slot=".Length), CultureInfo.InvariantCulture);
    }
  }

  private void ParseArgsAndSelectScenario()
  {
    this.ParseTestFlags();

    // Diagnostics gate (owner, 2026-11-22): gameplay Dbg
    // lines print only in a test/shot mode or with
    // AOT_VERBOSE set - normal play stays quiet.
    Dbg.On = this.Test || this.WeaponsTest || this.BreakTest || this.MissionTest || this.TerrainTest || this.LagCheck
        || this.LabShot || this.Photo || this.PhotoTest || this.FfaTest || this.TeamTest || this.SniperSwitchProbe || this.BracketTest
        || this.DeployTest || this.PointTest || this.LongshotTest || this.RangeTest || this.StandTest || this.PpcProbe
        || this.DebrisProbe || this.GuardProbe || this.FfProbe || this.SfxProbe || this.TargetProbe || this.FeedProbe
        || this.AmbientProbe || this.BeamShot || this.BeamTrackProbe || this.ControlsShot || this.BindingsProbe || this.StoneShot || this.BoneProbe
        || this.BrakeTest || this.LrmProbe || this.GaitShot
        || this.DeathShot || this.ViewShot || this.FlipbookTest || this.GrassShot || this.BoomShot || this.LeaveShot
        || this.SlopeShot || OS.HasEnvironment("AOT_VERBOSE");
    if (this.BracketTest)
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
      this.EnemyTeam = 1; this.FoeTeam = 1; // both defenders guard the same side
      bool playerArg = false;
      foreach (var arg in OS.GetCmdlineUserArgs())
      {
        if (arg.StartsWith("--player-rider=", StringComparison.Ordinal))
        {
          playerArg = true;
        }
      }

      if (!playerArg)
      {
        var m0 = TeamRoster.Story[TeamRoster.StorySlot];
        this.PlayerSpec = m0.Spec;
        this.Loadout = m0.Loadout;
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
      this.BracketActive = true;
      bool pArg = false, eArg = false;
      foreach (var arg in OS.GetCmdlineUserArgs())
      {
        if (arg.StartsWith("--player-rider=", StringComparison.Ordinal))
        {
          pArg = true;
        }

        if (arg.StartsWith("--enemy-rider=", StringComparison.Ordinal))
        {
          eArg = true;
        }

      }
      if (!pArg)
      {
        var m = TeamRoster.Tourney[0][0];
        this.PlayerSpec = m.Spec; this.Loadout = m.Loadout;
      }
      if (!eArg)
      {
        this.SeatEnemyMember = TeamRoster.Tourney[1][0];
        this.EnemySpec = this.SeatEnemyMember.Spec; this.EnemyLoadout = this.SeatEnemyMember.Loadout;
      }
      this.EnemyTeam = 1;
      this.FoeMember = null; this.FoeMemberTeam = 2;
      for (int t = 1; t < TeamRoster.Tourney.Count && this.FoeMember == null; t++)
      {
        for (int s = 0; s < TeamRoster.Tourney[t].Count; s++)
        {
          var m = TeamRoster.Tourney[t][s];
          if (m == this.SeatEnemyMember)
          {
            continue;
          }

          this.FoeMember = m; this.FoeMemberTeam = t; break;
        }
      }
      this.FoeTeam = this.FoeMemberTeam;
    }
  }

}
