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

  private static Vector3 PadPos(Vector2 pad) =>
      new(pad.X, Main.HeightAt(pad.X, pad.Y), pad.Y);

  // Yaw that faces a pad spawn toward the map center (matches
  // the legacy marks: (0,30) -> 0, (0,-16) -> PI).
  private static float SpawnYaw(Vector2 pad) => Mathf.Atan2(pad.X, pad.Y);

  private void ResetDuel()
  {
    this._feed.Clear(); // emptied, not hidden: the next order's AddFeed shows the feed again (2026-11-24)
    this._hpPlayer = this._playerSpec.MaxHp;
    this._hpEnemy = this._enemySpec.MaxHp;
    this._playerDead = this._enemyDead = false;
    this._targetIdx = -1; // a reset re-picks the nearest living foe
    this._foe0Alerted = false; // a reset also clears what the defenders know
    this._partsPlayer.RestoreAll();
    this._partsEnemy.RestoreAll();
    this.SyncLegConsequences(this._player, this._partsPlayer);
    this.SyncLegConsequences(this._enemy, this._partsEnemy);
    if (this._foe != null)
    {
      this._foe.Hp = this._foe.Spec.MaxHp;
      this._foe.Dead = false;
      this._foe.Alerted = false;
      this._foe.Weapon?.Reset();
      this._foe.DroopT = 0f;
      this._foe.Parts.RestoreAll();
      this.SyncLegConsequences(this._foe.Walker, this._foe.Parts);
      this._foe.Walker.Halted = false;
      this._foe.Walker.Droop = 0f;
      this._foe.Walker.SetDarkened(false);
    }
    this.ResetAllies(live: !this._test && !this._weaponsTest && !this._breakTest && !this._terrainTest && !this._photoTest);
    this._missionDone = false;
    this._missionWon = false;
    this._bracketDecided = false;
    this._pendingLeaderPass = false;
    this._denyLaserT = this._denyAcT = this._denyLrmT = this._hudFlickerT = 0f;
    this._lastDenied = DenyKind.None;
    this._cdLaser = this._cdAc = this._cdLrm = this._cdEnemy = 0f;
    this._enemyWeapon?.Reset();
    this._weaponSel = 0;
    foreach (var grp in this._groups)
    {
      grp.DenyT = 0f;
      foreach (var g in grp.Guns)
      {
        g.Component.Reset();
      }
    }
    this._lrmQueue.Clear();
    foreach (var p in this._shots)
    {
      p.QueueFree();
    }

    this._shots.Clear();
    this._lastPuff.Clear();
    foreach (var (l, _) in this._dmgNums)
    {
      l.QueueFree();
    }

    this._dmgNums.Clear();
    this._player.Halted = false;
    this._enemy.Halted = false;
    this._player.Droop = 0f;
    this._enemy.Droop = 0f;
    this._playerDroopT = 0f;
    this._enemyDroopT = 0f;
    this._player.SetDarkened(false);
    this._enemy.SetDarkened(false);
    // Live resets return to the pads; the test suites keep
    // their calibrated center marks.
    bool live = !this._test && !this._weaponsTest && !this._breakTest && !this._terrainTest && !this._photoTest;
    if (live)
    {
      this._player.Teleport(PadPos(Main.SpawnPads[0]), SpawnYaw(Main.SpawnPads[0]));
      this._enemy.Teleport(PadPos(Main.SpawnPads[1]), SpawnYaw(Main.SpawnPads[1]));
      this._playerYaw = SpawnYaw(Main.SpawnPads[0]);
      this._enemyYaw = SpawnYaw(Main.SpawnPads[1]);
      if (this._foe != null)
      {
        this._foe.Walker.Teleport(PadPos(Main.SpawnPads[2]), SpawnYaw(Main.SpawnPads[2]));
        this._foe.Yaw = SpawnYaw(Main.SpawnPads[2]);
        this._foe.Walker.TorsoTwist = 0f;
      }
    }
    else
    {
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, 30f), 30f), 0f);
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, -16f), -16f), Mathf.Pi);
      this._playerYaw = 0f;
      this._enemyYaw = Mathf.Pi;
    }
    this._player.AimPitchWide = float.NaN;
    this._player.TorsoTwist = 0f;
    this._player.TorsoPitch = 0f;
    this._torsoWorldYaw = 0f;
    this._enemy.TorsoTwist = 0f;
    this._prevPlayerRoot = this._player.RootPos;
    this._playerVel = Vector3.Zero;
    this._banner.Visible = false;
    this._bannerSub.Visible = false;
    Dbg.Print("WPN RESET both riders restored to spawn, HP full");
  }

  private static ProgressBar MakeBar(Color fill, Vector2 minSize)
  {
    var bar = new ProgressBar
    {
      MinValue = 0,
      MaxValue = 1,
      Value = 1,
      ShowPercentage = false,
      CustomMinimumSize = minSize
    };
    // Pill bars in the owner's example style (2026-11-22):
    // full-height rounding on a dark glass track.
    int pill = Mathf.Max(2, Mathf.CeilToInt(minSize.Y / 2f));
    var bg = new StyleBoxFlat { BgColor = BarTrackColor, BorderColor = BarBorderColor };
    bg.SetBorderWidthAll(1);
    bg.SetCornerRadiusAll(pill);
    var fg = new StyleBoxFlat { BgColor = fill };
    fg.SetCornerRadiusAll(pill);
    bar.AddThemeStyleboxOverride("background", bg);
    bar.AddThemeStyleboxOverride("fill", fg);
    return bar;
  }

  private void UpdateCombat(float dt)
  {
    this._combatClock += dt;
    this.UpdateDestructibles(dt);
    this.StepEnvChunks(dt);
    this.StepImpactLights(dt);
    this.StepTimedFx(dt);
    this._cdLaser = Mathf.Max(this._cdLaser - dt, 0f);
    this._cdAc = Mathf.Max(this._cdAc - dt, 0f);
    this._cdLrm = Mathf.Max(this._cdLrm - dt, 0f);
    this._cdEnemy = Mathf.Max(this._cdEnemy - dt, 0f);
    this._enemyWeapon?.Tick(dt);
    if (this._foe != null)
    {
      this._foe.Weapon?.Tick(dt);
    }

    foreach (var a in this._allies)
    {
      a.Weapon?.Tick(dt);
    }

    foreach (var grp in this._groups)
    {
      grp.DenyT = Mathf.Max(grp.DenyT - dt, 0f);
      foreach (var g in grp.Guns)
      {
        g.Component.Tick(dt);
      }
    }
    this._denyLaserT = Mathf.Max(this._denyLaserT - dt, 0f);
    this._denyAcT = Mathf.Max(this._denyAcT - dt, 0f);
    this._denyLrmT = Mathf.Max(this._denyLrmT - dt, 0f);
    this._hudFlickerT = Mathf.Max(this._hudFlickerT - dt, 0f);
    this.ProcessLrmQueue(dt);
    for (int i = this._shots.Count - 1; i >= 0; i--)
    {
      var p = this._shots[i];
      p.Step(dt, this._hit);
      if (p.Dead) { this._shots.RemoveAt(i); this._lastPuff.Remove(p); p.QueueFree(); }
    }
    this._shake = Mathf.Max(this._shake - dt * ShakeDecayRate, 0f);
    for (int i = this._dmgNums.Count - 1; i >= 0; i--)
    {
      var (l, life0) = this._dmgNums[i];
      float life = life0 - dt;
      if (life <= 0f) { l.QueueFree(); this._dmgNums.RemoveAt(i); continue; }
      l.GlobalPosition += Vector3.Up * DmgNumberRiseSpeed * dt;
      var m = l.Modulate;
      m.A = Mathf.Clamp(life / DmgNumberLifeSeconds, 0f, 1f);
      l.Modulate = m;
      this._dmgNums[i] = (l, life);
    }
    for (int i = this._puffs.Count - 1; i >= 0; i--)
    {
      float life = this._puffs[i].Life - dt;
      if (life <= 0f) { this._puffs[i].Mi.QueueFree(); this._puffs.RemoveAt(i); }
      else
      {
        var mi = this._puffs[i].Mi;
        if (mi.MaterialOverride is StandardMaterial3D sm)
        {
          var c = sm.AlbedoColor;
          sm.AlbedoColor = new Color(c.R, c.G, c.B, PuffFadePeakAlpha * (life / PuffLife));
        }
        this._puffs[i] = (mi, life);
      }
    }
    for (int i = this._sparks.Count - 1; i >= 0; i--)
    {
      var (mi, vel, life) = this._sparks[i];
      life -= dt;
      if (life <= 0f) { mi.QueueFree(); this._sparks.RemoveAt(i); continue; }
      vel.Y -= SparkGravity * dt;
      mi.GlobalPosition += vel * dt;
      this._sparks[i] = (mi, vel, life);
    }

    for (int i = this._fx.Count - 1; i >= 0; i--)
    {
      // Lifetime is in seconds, but an FX node must also survive at
      // least 3 rendered frames: under a slow renderer a single
      // frame's dt can exceed a beam's whole 0.12s life and it
      // would be freed before ever being drawn.
      float life = this._fx[i].Life - dt;
      int frames = this._fx[i].Frames + 1;
      if (life <= 0f && frames >= FxMinFrames) { this._fx[i].Node.QueueFree(); this._fx.RemoveAt(i); }
      else
      {
        this._fx[i] = (this._fx[i].Node, life, frames);
      }
    }
    if (!this._labOpen && !this._test && !this._terrainTest && !this._photoTest && ((!this._weaponsTest && !this._breakTest) || this._enemyMayFire))
    {
      this.UpdateEnemyGunnery();
    }

    if (this._foe != null && !this._labOpen && !this._test && !this._terrainTest && !this._photoTest && !this._weaponsTest && !this._breakTest)
    {
      this.UpdateFoeGunnery();
    }
  }

  private static void StepWalker(RiderWalker w, double delta)
  {
    int n = Mathf.Max(1, Mathf.CeilToInt((float)delta / MaxSimStepSeconds));
    double h = delta / n;
    for (int i = 0; i < n; i++)
    {
      w.StepFrame(h);
    }
  }

}
