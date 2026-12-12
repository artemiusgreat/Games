using Godot;
using System.Threading;
using System.Threading.Tasks;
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

  private async Task BuildFrame()
  {
    await this.ToSignal(this.GetTree(), SceneTree.SignalName.ProcessFrame);
  }

  // Load-step clock (owner, 2026-12-11: 'loading screen
  // still hangs for couple of seconds'): each staged-build
  // chunk marks its end here, so a verbose boot log shows
  // exactly which chunk blocks the ripple and for how
  // long. Dbg-gated like every diagnostic.
  private ulong LoadMarkT;

  private void LoadMark(string step)
  {
    ulong now = Time.GetTicksMsec();
    Dbg.Print($"LOADSTEP {step} +{now - this.LoadMarkT}ms t={now} frame={Engine.GetProcessFrames()}");
    this.LoadMarkT = now;
  }

  public override async void _Ready()
  {
    this.LoadMarkT = Time.GetTicksMsec();
    this.ParseArgsAndSelectScenario();
    this.LoadMark("args");
    // The cover goes up before any world work (owner,
    // 2026-12-11: 'loading screen still hangs'): sky, env
    // and the heightfield used to build ahead of it, so
    // the flow overlay's last frame sat frozen through
    // that chunk. Now the ripple paints first and every
    // chunk after it yields between frames.
    this.ShowBuildCover();
    this.StartPreloads();
    await this.BuildFrame();
    await this.BuildSkyAndTerrain();
    this.LoadMark("sky+terrain");
    await this.BuildDressingAndRiders();
    this.LoadMark("dressing+riders");
    await this.BuildHudAndKickoff();
    this.LoadMark("hud+kickoff");
  }












  public override void _Process(double delta)
  {
    if (!this.Built)
    {
      return; // staged build in progress - the loading cover is up
    }

    this.ProcessProbesAndLab(delta);
    float dt = (float)delta;

    if (!this.Frozen)
    {
      this.SimT += delta;
      this.ProcessTests(dt);
      StepWalker(this.Player, delta);
      // While the lab is open only the showroom rider
      // steps (he settles into his stance on the deck);
      // every other walker stands frozen with the world
      // (owner's report: teammates walked the lab).
      if (!this.LabOpen)
      {
        if (this.TickReady(this.Enemy))
        {
          StepWalker(this.Enemy, this.TickDt(this.Enemy, (float)delta));
        }

        if (this.Foe0 != null && this.Foe0.Walker.IsReady && this.TickReady(this.Foe0.Walker))
        {
          StepWalker(this.Foe0.Walker, this.TickDt(this.Foe0.Walker, (float)delta));
        }

        foreach (var a in this.Allies)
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
      if (!this.LabOpen)
      {
        this.ResolveCollisions();
        this.StompCheck();
      }
      this.EstimateVelocities(dt);
      this.UpdateDroop(dt);
      this.PartsPlayer.StepDebris(dt);
      this.PartsEnemy.StepDebris(dt);
      if (this.Foe0 != null)
      {
        this.Foe0.Parts.StepDebris(dt);
      }

      foreach (var a in this.Allies)
      {
        a.Parts.StepDebris(dt);
      }
    }
    for (int i = this.Feed.Count - 1; i >= 0; i--)
    {
      float life = this.Feed[i].Life - dt;
      if (life <= 0f)
      {
        this.Feed.RemoveAt(i);
      }
      else
      {
        this.Feed[i] = (this.Feed[i].Text, life);
      }
    }
    this.UpdateOutpostPrompt();
    this.UpdateHud();
    // No crosshair sway: the reticle stays on screen centre
    // whatever state the rider is in (owner, 2026-11-15 - the
    // head-destroyed "sensor sway" drew a wandering figure-8
    // and was removed at his word).
    if (!this.Test && !this.WeaponsTest && !this.BreakTest && !this.TerrainTest && !this.PhotoTest && !this.LabOpen)
    {
      this.UpdateReticle();
    }

    this.UpdateCamera(this.Frozen ? 0f : dt);
    if (this.PendingPath != null && !this.Capturing)
    {
      _ = this.DoCapture();
    }
  }


}
