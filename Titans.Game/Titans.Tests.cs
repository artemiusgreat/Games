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

  private void ProcessTests(float dt)
  {
    if (this.ViewShot)
    {
      this.UpdateViewShot(dt);
      return;
    }

    if (this.PointTest)
    {
      this.UpdatePointTest(dt);
      return;
    }

    if (this.BrakeTest)
    {
      this.UpdateBrakeTest(dt);
      return;
    }

    if (this.ProcessProbeTests(dt) || this.ProcessShotTests(dt))
    {
      return;
    }

    if (this.Test)
    {
      this.UpdateTest(dt);
      return;
    }

    if (this.GaitShot)
    {
      this.UpdateGaitShot(dt); // dev capture rides the live branch (AI walks the enemy)
    }

    if (this.DeathShot)
    {
      this.UpdateDeathShot(dt);
    }

    if (this.LabOpen)
    {
      // The duel waits behind the RiderLab (owner's
      // report): while the lab is open the world is a
      // showroom, not a battlefield - no streaming, no
      // input, no AI, no fire. His rider was attacked
      // in the lab and his teammates walked the stand
      // because this branch ran the live sim under the
      // lab's panels.
      return;
    }

    this.ShowMissionEndIfDone();
    this.UpdateStreaming(dt);
    this.PassCommandIfNeeded();
    this.UpdatePlayerInput(dt);
    this.MaintainTorsoWorldYaw();
    if (this.TickReady(this.Enemy))
    {
      this.UpdateEnemyAI(this.TickDt(this.Enemy, dt));
    }

    if (this.Foe0 != null && this.TickReady(this.Foe0.Walker))
    {
      this.UpdateFoeAI(this.TickDt(this.Foe0.Walker, dt));
    }

    this.UpdateAlliesAI(dt);
    this.UpdateBracketAI(dt);
    this.UpdateGuardAI(dt);
    this.AimPoint = this.TorsoAimPoint();
    if (Input.MouseMode == Input.MouseModeEnum.Captured && !this.PlayerDead)
    {
      // One trigger: the left mouse button fires the SELECTED
      // weapon (1/2/3 or wheel to switch - see the panel).
      // The trigger now arrives as the player command's
      // FireHeld (step 3, phase 4) - the same field an AI
      // controller sets for its rider.
      var aim = this.AimPoint;
      if (this.LivePlayerCommand().FireHeld)
      {
        this.FireSelected(aim);
      }
    }

  }

  private bool ProcessProbeTests(float dt)
  {
    if (this.LrmProbe)
    {
      this.UpdateLrmProbe(dt);
      return true;
    }

    else if (this.BoneProbe)
    {
      this.UpdateBoneProbe(dt);
      return true;
    }

    else if (this.PpcProbe)
    {
      this.UpdatePpcProbe(dt);
      return true;
    }

    else if (this.DebrisProbe)
    {
      this.UpdateDebrisProbe(dt);
      return true;
    }

    else if (this.GuardProbe)
    {
      this.UpdateGuardProbe(dt);
      return true;
    }

    else if (this.FfProbe)
    {
      this.UpdateFfProbe(dt);
      return true;
    }

    else if (this.SfxProbe)
    {
      this.UpdateSfxProbe(dt);
      return true;
    }

    else if (this.TargetProbe)
    {
      this.UpdateTargetProbe(dt);
      return true;
    }

    else if (this.FeedProbe)
    {
      this.UpdateFeedProbe(dt);
      return true;
    }

    else if (this.AmbientProbe)
    {
      this.UpdateAmbientProbe(dt);
      return true;
    }

    else if (this.BeamShot)
    {
      this.UpdateBeamShot(dt);
      return true;
    }
    else if (this.BeamTrackProbe)
    {
      this.UpdateBeamTrackProbe(dt);
      return true;
    }

    else if (this.BindingsProbe)
    {
      this.UpdateBindingsProbe(dt);
      return true;
    }

    else if (this.StoneShot)
    {
      this.UpdateStoneShot(dt);
      return true;
    }

    else if (this.ControlsShot)
    {
      this.UpdateControlsShot(dt);
      return true;
    }

    else if (this.FfaTest)
    {
      this.UpdateFfaTest(dt);
      return true;
    }

    return false;
  }

  private bool ProcessShotTests(float dt)
  {
    if (this.TeamTest)
    {
      this.UpdateTeamTest(dt);
      return true;
    }

    else if (this.SniperSwitchProbe)
    {
      this.UpdateSniperSwitchProbe(dt);
      return true;
    }

    else if (this.BracketTest)
    {
      this.UpdateBracketTest(dt);
      return true;
    }

    else if (this.DeployTest)
    {
      this.UpdateDeployTest(dt);
      return true;
    }

    else if (this.FreezeTest)
    {
      this.UpdateFreezeTest(dt);
      return true;
    }

    else if (this.MissionTest)
    {
      this.UpdateMissionTest(dt);
      return true;
    }

    else if (this.LongshotTest)
    {
      this.UpdateLongshotTest(dt);
      return true;
    }

    else if (this.RangeTest)
    {
      this.UpdateRangeTest(dt);
      return true;
    }

    else if (this.BreakTest)
    {
      this.UpdateBreakTest(dt);
      return true;
    }

    else if (this.WeaponsTest)
    {
      this.UpdateWeaponsTest(dt);
      return true;
    }

    else if (this.TerrainTest)
    {
      this.UpdateTerrainTest(dt);
      return true;
    }

    else if (this.PhotoTest)
    {
      this.UpdatePhotoTest(dt);
      return true;
    }

    else if (this.GrassShot)
    {
      this.UpdateGrassShot(dt);
      return true;
    }

    else if (this.BoomShot)
    {
      this.UpdateBoomShot(dt);
      return true;
    }

    else if (this.FlipbookTest)
    {
      this.UpdateFlipbookTest(dt);
      return true;
    }

    else if (this.LagCheck)
    {
      this.UpdateLagCheck(dt);
      return true;
    }

    return false;
  }

}
