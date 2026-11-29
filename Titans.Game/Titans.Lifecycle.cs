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
      // While the lab is open only the showroom rider
      // steps (he settles into his stance on the deck);
      // every other walker stands frozen with the world
      // (owner's report: teammates walked the lab).
      if (!this._labOpen)
      {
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
      }

      this.StepSounds();
      this.StepSnowFx((float)delta);
      this.ThrusterSounds();
      this.StepAmbient((float)delta);
      if (!this._labOpen)
      {
        this.ResolveCollisions();
        this.StompCheck();
      }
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


}
