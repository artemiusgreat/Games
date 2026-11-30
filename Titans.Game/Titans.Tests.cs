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
    if (this._viewShot)
    {
      this.UpdateViewShot(dt);
      return;
    }

    if (this._pointTest)
    {
      this.UpdatePointTest(dt);
      return;
    }

    if (this._brakeTest)
    {
      this.UpdateBrakeTest(dt);
      return;
    }

    if (this.ProcessProbeTests(dt) || this.ProcessShotTests(dt))
    {
      return;
    }

    if (this._test)
    {
      this.UpdateTest(dt);
      return;
    }

    if (this._gaitShot)
    {
      this.UpdateGaitShot(dt); // dev capture rides the live branch (AI walks the enemy)
    }

    if (this._labOpen)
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
    if (this.TickReady(this._enemy))
    {
      this.UpdateEnemyAI(this.TickDt(this._enemy, dt));
    }

    if (this._foe != null && this.TickReady(this._foe.Walker))
    {
      this.UpdateFoeAI(this.TickDt(this._foe.Walker, dt));
    }

    this.UpdateAlliesAI(dt);
    this.UpdateBracketAI(dt);
    this.UpdateGuardAI(dt);
    this._aimPoint = this.TorsoAimPoint();
    if (Input.MouseMode == Input.MouseModeEnum.Captured && !this._playerDead)
    {
      // One trigger: the left mouse button fires the SELECTED
      // weapon (1/2/3 or wheel to switch - see the panel).
      // The trigger now arrives as the player command's
      // FireHeld (step 3, phase 4) - the same field an AI
      // controller sets for its rider.
      var aim = this._aimPoint;
      if (this.LivePlayerCommand().FireHeld)
      {
        this.FireSelected(aim);
      }
    }

  }

  private bool ProcessProbeTests(float dt)
  {
    if (this._lrmProbe)
    {
      this.UpdateLrmProbe(dt);
      return true;
    }

    else if (this._boneProbe)
    {
      this.UpdateBoneProbe(dt);
      return true;
    }

    else if (this._ppcProbe)
    {
      this.UpdatePpcProbe(dt);
      return true;
    }

    else if (this._debrisProbe)
    {
      this.UpdateDebrisProbe(dt);
      return true;
    }

    else if (this._guardProbe)
    {
      this.UpdateGuardProbe(dt);
      return true;
    }

    else if (this._ffProbe)
    {
      this.UpdateFfProbe(dt);
      return true;
    }

    else if (this._sfxProbe)
    {
      this.UpdateSfxProbe(dt);
      return true;
    }

    else if (this._targetProbe)
    {
      this.UpdateTargetProbe(dt);
      return true;
    }

    else if (this._feedProbe)
    {
      this.UpdateFeedProbe(dt);
      return true;
    }

    else if (this._ambientProbe)
    {
      this.UpdateAmbientProbe(dt);
      return true;
    }

    else if (this._beamShot)
    {
      this.UpdateBeamShot(dt);
      return true;
    }

    else if (this._bindingsProbe)
    {
      this.UpdateBindingsProbe(dt);
      return true;
    }

    else if (this._stoneShot)
    {
      this.UpdateStoneShot(dt);
      return true;
    }

    else if (this._controlsShot)
    {
      this.UpdateControlsShot(dt);
      return true;
    }

    else if (this._ffaTest)
    {
      this.UpdateFfaTest(dt);
      return true;
    }

    return false;
  }

  private bool ProcessShotTests(float dt)
  {
    if (this._teamTest)
    {
      this.UpdateTeamTest(dt);
      return true;
    }

    else if (this._bracketTest)
    {
      this.UpdateBracketTest(dt);
      return true;
    }

    else if (this._deployTest)
    {
      this.UpdateDeployTest(dt);
      return true;
    }

    else if (this._freezeTest)
    {
      this.UpdateFreezeTest(dt);
      return true;
    }

    else if (this._missionTest)
    {
      this.UpdateMissionTest(dt);
      return true;
    }

    else if (this._longshotTest)
    {
      this.UpdateLongshotTest(dt);
      return true;
    }

    else if (this._rangeTest)
    {
      this.UpdateRangeTest(dt);
      return true;
    }

    else if (this._breakTest)
    {
      this.UpdateBreakTest(dt);
      return true;
    }

    else if (this._weaponsTest)
    {
      this.UpdateWeaponsTest(dt);
      return true;
    }

    else if (this._terrainTest)
    {
      this.UpdateTerrainTest(dt);
      return true;
    }

    else if (this._photoTest)
    {
      this.UpdatePhotoTest(dt);
      return true;
    }

    else if (this._grassShot)
    {
      this.UpdateGrassShot(dt);
      return true;
    }

    else if (this._boomShot)
    {
      this.UpdateBoomShot(dt);
      return true;
    }

    else if (this._flipbookTest)
    {
      this.UpdateFlipbookTest(dt);
      return true;
    }

    else if (this._lagCheck)
    {
      this.UpdateLagCheck(dt);
      return true;
    }

    return false;
  }

}
