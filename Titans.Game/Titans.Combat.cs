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
    this.Feed.Clear(); // emptied, not hidden: the next order's AddFeed shows the feed again (2026-11-24)
    this.HpPlayer = this.PlayerSpec.MaxHp;
    this.HpEnemy = this.EnemySpec.MaxHp;
    this.ShieldPlayer = this.PlayerSpec.ShieldCapacity;
    this.ShieldEnemy = this.EnemySpec.ShieldCapacity;
    this.LastHitPlayerT = this.LastHitEnemyT = this.CombatClock;
    this.PlayerDead = this.EnemyDead = false;
    this.TargetIdx = -1; // a reset re-picks the nearest living foe
    this.Foe0Alerted = false; // a reset also clears what the defenders know
    this.PartsPlayer.RestoreAll();
    this.PartsEnemy.RestoreAll();
    this.SyncLegConsequences(this.Player, this.PartsPlayer);
    this.SyncLegConsequences(this.Enemy, this.PartsEnemy);
    if (this.Foe0 != null)
    {
      this.Foe0.Hp = this.Foe0.Spec.MaxHp;
      this.Foe0.Shield = this.Foe0.Spec.ShieldCapacity;
      this.Foe0.LastHitT = this.CombatClock;
      this.Foe0.Dead = false;
      this.Foe0.Alerted = false;
      this.Foe0.Weapon?.Reset();
      this.Foe0.DroopT = 0f;
      this.Foe0.Parts.RestoreAll();
      this.SyncLegConsequences(this.Foe0.Walker, this.Foe0.Parts);
      this.Foe0.Walker.Halted = false;
      this.Foe0.Walker.Droop = 0f;
      this.Foe0.Walker.SetDarkened(false);
    }
    this.ResetAllies(live: !this.Test && !this.WeaponsTest && !this.BreakTest && !this.TerrainTest && !this.PhotoTest);
    this.MissionDone = false;
    this.MissionWon = false;
    this.BracketDecided = false;
    this.PendingLeaderPass = false;
    this.DenyLaserT = this.DenyAcT = this.DenyLrmT = this.HudFlickerT = 0f;
    this.LastDenied = DenyKind.None;
    this.CdLaser = this.CdAc = this.CdLrm = this.CdEnemy = 0f;
    this.EnemyWeapon?.Reset();
    this.WeaponSel = 0;
    foreach (var grp in this.Groups)
    {
      grp.DenyT = 0f;
      foreach (var g in grp.Guns)
      {
        g.Component.Reset();
      }
    }
    this.LrmQueue.Clear();
    foreach (var p in this.Shots)
    {
      p.QueueFree();
    }

    this.Shots.Clear();
    this.LastPuff.Clear();
    foreach (var (l, _) in this.DmgNums)
    {
      l.QueueFree();
    }

    this.DmgNums.Clear();
    this.Player.Halted = false;
    this.Enemy.Halted = false;
    this.Player.Droop = 0f;
    this.Enemy.Droop = 0f;
    this.PlayerDroopT = 0f;
    this.EnemyDroopT = 0f;
    this.Player.SetDarkened(false);
    this.Enemy.SetDarkened(false);
    // Live resets return to the pads; the test suites keep
    // their calibrated center marks.
    bool live = !this.Test && !this.WeaponsTest && !this.BreakTest && !this.TerrainTest && !this.PhotoTest;
    if (live)
    {
      this.Player.Teleport(PadPos(Main.SpawnPads[0]), SpawnYaw(Main.SpawnPads[0]));
      this.Enemy.Teleport(PadPos(Main.SpawnPads[1]), SpawnYaw(Main.SpawnPads[1]));
      this.PlayerYaw = SpawnYaw(Main.SpawnPads[0]);
      this.EnemyYaw = SpawnYaw(Main.SpawnPads[1]);
      if (this.Foe0 != null)
      {
        this.Foe0.Walker.Teleport(PadPos(Main.SpawnPads[2]), SpawnYaw(Main.SpawnPads[2]));
        this.Foe0.Yaw = SpawnYaw(Main.SpawnPads[2]);
        this.Foe0.Walker.TorsoTwist = 0f;
      }
    }
    else
    {
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, 30f), 30f), 0f);
      this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, -16f), -16f), Mathf.Pi);
      this.PlayerYaw = 0f;
      this.EnemyYaw = Mathf.Pi;
    }
    this.Player.AimPitchWide = float.NaN;
    this.Player.TorsoTwist = 0f;
    this.Player.TorsoPitch = 0f;
    this.TorsoWorldYaw = 0f;
    this.Enemy.TorsoTwist = 0f;
    this.PrevPlayerRoot = this.Player.RootPos;
    this.PlayerVel = Vector3.Zero;
    this.Banner.Visible = false;
    this.BannerSub.Visible = false;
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
    this.CombatClock += dt;
    this.UpdateDestructibles(dt);
    this.StepEnvChunks(dt);
    this.StepImpactLights(dt);
    this.StepTimedFx(dt);
    this.CdLaser = Mathf.Max(this.CdLaser - dt, 0f);
    this.CdAc = Mathf.Max(this.CdAc - dt, 0f);
    this.CdLrm = Mathf.Max(this.CdLrm - dt, 0f);
    this.CdEnemy = Mathf.Max(this.CdEnemy - dt, 0f);
    this.EnemyWeapon?.Tick(dt);
    if (this.Foe0 != null)
    {
      this.Foe0.Weapon?.Tick(dt);
    }

    foreach (var a in this.Allies)
    {
      a.Weapon?.Tick(dt);
    }

    foreach (var grp in this.Groups)
    {
      grp.DenyT = Mathf.Max(grp.DenyT - dt, 0f);
      foreach (var g in grp.Guns)
      {
        g.Component.Tick(dt);
      }
    }
    this.DenyLaserT = Mathf.Max(this.DenyLaserT - dt, 0f);
    this.DenyAcT = Mathf.Max(this.DenyAcT - dt, 0f);
    this.DenyLrmT = Mathf.Max(this.DenyLrmT - dt, 0f);
    this.HudFlickerT = Mathf.Max(this.HudFlickerT - dt, 0f);
    this.TickShields(dt);
    this.ProcessLrmQueue(dt);
    for (int i = this.Shots.Count - 1; i >= 0; i--)
    {
      var p = this.Shots[i];
      p.Step(dt, this.Hit);
      if (p.Dead) { this.Shots.RemoveAt(i); this.LastPuff.Remove(p); p.QueueFree(); }
    }
    this.Shake = Mathf.Max(this.Shake - dt * ShakeDecayRate, 0f);
    for (int i = this.DmgNums.Count - 1; i >= 0; i--)
    {
      var (l, life0) = this.DmgNums[i];
      float life = life0 - dt;
      if (life <= 0f) { l.QueueFree(); this.DmgNums.RemoveAt(i); continue; }
      l.GlobalPosition += Vector3.Up * DmgNumberRiseSpeed * dt;
      var m = l.Modulate;
      m.A = Mathf.Clamp(life / DmgNumberLifeSeconds, 0f, 1f);
      l.Modulate = m;
      this.DmgNums[i] = (l, life);
    }
    for (int i = this.Puffs.Count - 1; i >= 0; i--)
    {
      float life = this.Puffs[i].Life - dt;
      if (life <= 0f) { this.Puffs[i].Mi.QueueFree(); this.Puffs.RemoveAt(i); }
      else
      {
        var mi = this.Puffs[i].Mi;
        if (mi.MaterialOverride is StandardMaterial3D sm)
        {
          var c = sm.AlbedoColor;
          sm.AlbedoColor = new Color(c.R, c.G, c.B, PuffFadePeakAlpha * (life / PuffLife));
        }
        this.Puffs[i] = (mi, life);
      }
    }
    for (int i = this.Sparks.Count - 1; i >= 0; i--)
    {
      var (mi, vel, life) = this.Sparks[i];
      life -= dt;
      if (life <= 0f) { mi.QueueFree(); this.Sparks.RemoveAt(i); continue; }
      vel.Y -= SparkGravity * dt;
      mi.GlobalPosition += vel * dt;
      this.Sparks[i] = (mi, vel, life);
    }

    for (int i = this.Fx.Count - 1; i >= 0; i--)
    {
      // Lifetime is in seconds, but an FX node must also survive at
      // least 3 rendered frames: under a slow renderer a single
      // frame's dt can exceed a beam's whole 0.12s life and it
      // would be freed before ever being drawn.
      float life = this.Fx[i].Life - dt;
      int frames = this.Fx[i].Frames + 1;
      if (life <= 0f && frames >= FxMinFrames) { this.Fx[i].Node.QueueFree(); this.Fx.RemoveAt(i); }
      else
      {
        this.Fx[i] = (this.Fx[i].Node, life, frames);
      }
    }
    if (!this.LabOpen && !this.Test && !this.TerrainTest && !this.PhotoTest && ((!this.WeaponsTest && !this.BreakTest) || this.EnemyMayFire))
    {
      this.UpdateEnemyGunnery();
    }

    if (this.Foe0 != null && !this.LabOpen && !this.Test && !this.TerrainTest && !this.PhotoTest && !this.WeaponsTest && !this.BreakTest)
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
