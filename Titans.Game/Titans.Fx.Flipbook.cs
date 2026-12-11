using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: particles, lights, flashes, damage numbers, death feedback.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void SpawnFlash(Vector3 point, Color col, float radius, float life)
  {
    var f = WeaponFx.MakeFlash(point, col, radius);
    this.AddChild(f);
    this.Fx.Add((f, life, 0));
  }

  // Electric spark burst - the laser's impact signature: a spray of
  // bright cyan-white sparks with light gravity.
  private void SpawnSparks(Vector3 point, Color col, int count, float speed)
  {
    this.FxSparkBursts++;
    var mat = new StandardMaterial3D
    {
      AlbedoColor = col,
      EmissionEnabled = true,
      Emission = col,
      EmissionEnergyMultiplier = SparkEmissionEnergy,
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };
    for (int i = 0; i < count; i++)
    {
      var mi = new MeshInstance3D { Mesh = SparkMesh, MaterialOverride = mat };
      this.AddChild(mi);
      mi.GlobalPosition = point;
      var dir = new Vector3(this.FxRng.RandfRange(-1f, 1f), this.FxRng.RandfRange(SparkDirYMin, 1f), this.FxRng.RandfRange(-1f, 1f)).Normalized();
      this.Sparks.Add((mi, dir * speed * this.FxRng.RandfRange(SparkSpeedJitterMin, SparkSpeedJitterMax),
        this.FxRng.RandfRange(SparkLifeMin, SparkLifeMax)));
    }
  }

  // Flipbook fireball (Freelancer-style prototype): one camera-facing
  // quad playing a pre-rendered 8x8 frame sheet (white-hot -> yellow
  // -> orange -> deep red -> smoke), layered over the existing
  // flash/sparks/puffs. The sheet is baked by
  // tools/make_explosion_flipbook.py; the frames carry the boiling
  // motion the static flame sprite cannot. Per instance: random
  // start frame, flip and scale, so repeats do not read as canned.
  private static SpriteFrames FlipbookFrames;
  private static SpriteFrames GetFlipbookFrames()
  {
    if (FlipbookFrames != null)
    {
      return FlipbookFrames;
    }

    var sheet = GD.Load<Texture2D>(Paths.ExplosionSheet);
    if (sheet == null) { Dbg.Print($"FLIPBOOK sheet missing: {Paths.ExplosionSheet}"); return null; }
    var sf = new SpriteFrames();
    sf.AddAnimation("boom");
    sf.SetAnimationSpeed("boom", FlipbookFrameCount); // 64 frames = 1.0s at speed 1
    sf.SetAnimationLoopMode("boom", SpriteFrames.LoopMode.None);
    for (int f = 0; f < FlipbookFrameCount; f++)
    {
      int row = f / FlipbookColumns, col = f % FlipbookColumns;
      sf.AddFrame("boom", new AtlasTexture { Atlas = sheet, Region = new Rect2(col * FlipbookCell, row * FlipbookCell, FlipbookCell, FlipbookCell) });
    }
    FlipbookFrames = sf;
    return sf;
  }

  private void SpawnFlipbookFireball(Vector3 point, float size, float seconds)
  {
    var frames = GetFlipbookFrames();
    if (frames == null)
    {
      return;
    }

    var s = new AnimatedSprite3D
    {
      SpriteFrames = frames,
      Animation = "boom",
      PixelSize = size / FlipbookCell,
      Shaded = false,
      Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
      Modulate = FireballModulate,
      SpeedScale = 1.0f / seconds,
      FlipH = this.FxRng.Randf() < FlipChance,
      FlipV = this.FxRng.Randf() < FlipChance,
    };
    this.AddChild(s);
    s.GlobalPosition = point;
    s.Play();
    s.SetFrameAndProgress(this.FxRng.RandiRange(0, FlipbookStartFrameMax), 0f);
    this.TimedFx.Add((s, seconds + FlipbookTailSeconds, false));
  }

  // Explosion bundle: fireballs and sparks - the
  // mini-explosion. Three overlapping fireballs (the main
  // one plus two smaller, offset) so the shape reads as one
  // irregular mass, not a single perfect disc (owner,
  // 2026-12-10). No distortion - every fireball keeps the
  // sheet's own shape and is scaled uniformly; the variation
  // comes from the offsets and sizes only, never from
  // stretching (no ellipsoids). NO smoke puffs (owner's
  // standing rule, repeated 2026-11-20): the puffs read as
  // bubbles; an explosion is fire, flash and sparks only.
  // Scale is the bundle's size relative to the missile
  // explosion (1.0): rockets and the death burst use full
  // size, cannon and laser impacts half size (owner,
  // 2026-12-10 - the flash sphere at those impacts drew a
  // sharp solid disc, so they use this bundle instead).
  private void SpawnExplosionFx(Vector3 point, float scale = ExplosionFullScale)
  {
    this.FxBooms++;
    // Sit the bundle toward the viewer: the hit point is on
    // the struck surface, and a billboard centred there is
    // buried behind it (see ExplosionViewOffset).
    var at = point;
    if (this.Cam != null)
    {
      at += (this.Cam.GlobalPosition - point).Normalized() * ExplosionViewOffset;
    }
    this.SpawnFlipbookFireball(at, ExplosionFireballSize * scale, ExplosionFireballSeconds);
    for (int i = 0; i < ExplosionFireballExtraCount; i++)
    {
      var offset = new Vector3(
          this.FxRng.RandfRange(-ExplosionFireballOffset, ExplosionFireballOffset),
          this.FxRng.RandfRange(-ExplosionFireballOffset, ExplosionFireballOffset),
          this.FxRng.RandfRange(-ExplosionFireballOffset, ExplosionFireballOffset)) * scale;
      float size = ExplosionFireballSize * scale * this.FxRng.RandfRange(ExplosionFireballExtraSizeMin, ExplosionFireballExtraSizeMax);
      this.SpawnFlipbookFireball(at + offset, size, ExplosionFireballSeconds);
    }
    // The two flash spheres are gone (owner, 2026-12-10):
    // their opaque unshaded SphereMesh drew the sharp solid
    // circle in the missile explosion. The blurred circle is
    // the flipbook fireballs below - they stay, with the
    // sparks. A third flash sphere at the same point, in the
    // rocket-impact branch of OnProjectileHit, was missed
    // by that fix and drew the disc again - it is gone too
    // (owner, 2026-12-10). The cannon and laser impact
    // flash spheres are gone the same way (owner,
    // 2026-12-10): both impacts use this bundle at half
    // size instead. Flash spheres remain only for the death
    // sequence, which the owner did not flag.
    this.SpawnSparks(at, ExplosionSparkColor, ExplosionSparkCount, ExplosionSparkSpeed);
    this.FxSparkBursts--; // explosion sparks are not a laser burst; keep the counters honest
  }

  // A fire attempt on a weapon whose mounting part is destroyed:
  // logged and flashed on its cooldown bar (HUD step), no cooldown spent.
  private void DenyWeapon(DenyKind kind)
  {
    this.LastDenied = kind;
    Dbg.Print($"WPN DENIED {kind} (mounting part destroyed)");
    if (kind == DenyKind.Laser)
    {
      this.DenyLaserT = DenyFlashSeconds;
    }
    else if (kind == DenyKind.Autocannon)
    {
      this.DenyAcT = DenyFlashSeconds;
    }
    else if (kind == DenyKind.Lrm)
    {
      this.DenyLrmT = DenyFlashSeconds;
    }
  }

  // Creates (or recreates, after a rider-selection change) the
  // RiderLab against the current player spec + selections.
  // ---------- damage feedback / death / HUD ----------

  private void OnDamaged(RiderWalker target, Vector3 point, string source, string kind = "")
  {
    // The reaction carries the weapon: jolt per kind. (The hit
    // flash that used to blink the struck rider is REMOVED -
    // owner, 2026-11-19: keep only the explosion and the sparks
    // at the hit point, no blinking or shining of the rider.)
    float jolt = kind switch
    {
      HitKinds.Laser => JoltLaser,
      HitKinds.Rocket => JoltRocket,
      HitKinds.Cannon => JoltCannon,
      HitKinds.Mg => JoltMg,
      _ => JoltDefault,
    };
    // Hit-sound throttle: 60ms for ordinary fire, but a
    // whole second-plus for rockets (owner, 2026-11-24).
    // A salvo's rockets arrive spread over ~0.9s (staged
    // probe: 6-8 triggers per 16-rocket salvo at ~130ms
    // spacing), and every trigger restarts the explosion
    // clip - a rattle of attack transients he heard as a
    // 'plastic bottle', NOT a pool steal (the batch-16
    // protection was not the cause; it stays). One boom
    // per salvo: the window sits safely under the SRM
    // (2.0s) and LRM (3.5s) cooldowns, so two distinct
    // salvos never merge.
    if (kind == "rocket")
    {
      if (this.SimT - this.LastRocketHitSfxT > RocketHitSfxThrottleSeconds)
      {
        this.LastRocketHitSfxT = this.SimT; this.PlaySfx(this.SfxHit, point,
        HitSfxVolumeDb); Dbg.Print($"HITSFX t={this.SimT:F3} kind={kind}");
      }
    }
    else if (this.SimT - this.LastHitSfxT > HitSfxThrottleSeconds)
    {
      this.LastHitSfxT = this.SimT; this.PlaySfx(this.SfxHit, point,
      HitSfxVolumeDb); Dbg.Print($"HITSFX t={this.SimT:F3} kind={kind}");
    }
    if (jolt > 0f)
    {
      RiderWalker shooter = null;
      if (source == Roles.Player) { shooter = this.Player; }
      else if (source == Roles.Enemy) { shooter = this.Enemy; }
      if (shooter != null && shooter != target)
      {
        var push = target.RootPos - shooter.RootPos;
        push.Y = 0f;
        if (push.LengthSquared() > MinJoltPushSq)
        {
          target.Jolt(push.Normalized(), jolt);
        }
      }
    }
    bool onEnemy = target == this.Enemy;
    // No numeric damage display (owner, 2026-12-08): the
    // hit sparkles and explosions carry the feedback.
    if (onEnemy && source == Roles.Player)
    {
      this.Cross.Hitmark = 1f;
    }
    // Camera shake is the PLAYER's hit feedback only
    // (owner, 2026-11-20: NPCs shooting each other across
    // the map shook his screen - external fire is not
    // his feedback). The death-explosion shake below
    // stays proximity-gated as it was.
    if (target == this.Player)
    {
      this.Shake = Mathf.Min(this.Shake + PlayerHitShake, PlayerHitShakeMax);
    }
  }

  private void OnDeath(RiderWalker w)
  {
    // Death is an explosion now, not a gray-out (owner): a flash
    // sequence at the torso, camera shake, and the whole rider comes
    // apart - every part, torso core included, becomes debris that
    // rains down and settles on the terrain.
    var parts = this.PartsOf(w);
    var center = w.RootPos + Vector3.Up * DeathFxHeight;
    this.SpawnFlash(center, DeathFlashColor, DeathFlashSize, DeathFlashLife);
    this.SpawnFlash(center, DeathCoreColor, DeathCoreSize, DeathCoreLife);
    this.SpawnFlash(center + Vector3.Up * DeathLowHeight, DeathLowColor, DeathLowSize, DeathLowLife);
    this.SpawnExplosionFx(center + Vector3.Up * DeathExplosionHeight);
    this.SpawnFlipbookFireball(center + Vector3.Up * DeathExplosionHeight, DeathFireballSize, DeathFireballSeconds);
    this.FxBooms--; // the death bundle is not a rocket hit; keep counters honest
    this.SpawnBurst(center, FireParticleMat, DeathBurstAmount, DeathBurstLife, DeathBurstVelMin, DeathBurstVelMax, new Vector3(0f, DeathBurstGravityY, 0f),
      DeathBurstMeshRadius, DeathBurstScaleMin, DeathBurstScaleMax);
    this.SpawnBurnEmitter(w.RootPos + Vector3.Up * DeathBurnHeight, DeathBurnSeconds);
    this.Exploding = true;
    parts.ExplodeAll();
    this.Exploding = false;
    float distToPlayer = w.RootPos.DistanceTo(this.Player.RootPos);
    if (w == this.Player || distToPlayer < DeathShakeRange)
    {
      this.Shake = DeathShake;
    }

    Dbg.Print($"DEATHBLOW {this.TagOf(w)} exploded into debris");
    w.SetDarkened(true);
    // No centre banner for a destruction (owner: the
    // "NAME DESTROYED / press R to reset" text overlapped
    // the exit confirmation popup) - the wreck, the feed
    // and the target readout carry the news; R still
    // resets. The match-end VICTORY banner is removed
    // too (owner, 2026-11-11 round 4) - nothing raises
    // the centre banner any more.
  }


}
