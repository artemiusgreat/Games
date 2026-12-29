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

  // The player's own muzzle flash - suppressed in sniper
  // mode (owner, 2026-12-12: "laser and PPC rays have
  // visible starting point even though they shouldn't
  // because weapon slots are outside the visible area").
  // The flash is a solid unshaded sphere at the muzzle;
  // in regular view it sits on the visible weapon, but
  // the scope camera is close to the hidden rider, so
  // the sphere looms as a floating disc at the beam's
  // start. In sniper mode the beam simply enters the
  // frame. NPC muzzle flashes keep using SpawnFlash -
  // their weapons are in view.
  private void SpawnMuzzleFlash(Vector3 point, Color col, float radius, PartId slot)
  {
    if (this.Sniper)
    {
      return;
    }

    // Tracked like the beams: the flash rides its muzzle
    // instead of hanging where the rider was at spawn.
    var f = WeaponFx.MakeFlash(point, col, radius);
    this.AddChild(f);
    this.LiveMuzzleFlashes.Add((f, slot, GameTheme.Weapons.MuzzleFlashLife, 0));
  }

  // Flipbook fireball (Freelancer-style prototype): one camera-facing
  // quad playing a pre-rendered 8x8 frame sheet (white-hot -> yellow
  // -> orange -> deep red -> smoke), layered over the existing
  // flash/puffs. The sheet is baked by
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
    sf.SetAnimationSpeed("boom", GameTheme.Fx.FlipbookFrameCount); // 64 frames = 1.0s at speed 1
    sf.SetAnimationLoopMode("boom", SpriteFrames.LoopMode.None);
    for (int f = 0; f < GameTheme.Fx.FlipbookFrameCount; f++)
    {
      int row = f / GameTheme.Fx.FlipbookColumns, col = f % GameTheme.Fx.FlipbookColumns;
      sf.AddFrame("boom", new AtlasTexture
      {
        Atlas = sheet,
        Region = new Rect2(col * GameTheme.Fx.FlipbookCell, row * GameTheme.Fx.FlipbookCell,
        GameTheme.Fx.FlipbookCell, GameTheme.Fx.FlipbookCell)
      });
    }
    FlipbookFrames = sf;
    return sf;
  }

  private void SpawnFlipbookFireball(Vector3 point, float size, float seconds, Color? modulate = null, int startFrameMax = -1)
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
      PixelSize = size / GameTheme.Fx.FlipbookCell,
      Shaded = false,
      Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
      Modulate = modulate ?? GameTheme.Fx.FireballModulate,
      SpeedScale = 1.0f / seconds,
      FlipH = this.FxRng.Randf() < GameTheme.Fx.FlipChance,
      FlipV = this.FxRng.Randf() < GameTheme.Fx.FlipChance,
    };
    this.AddChild(s);
    s.GlobalPosition = point;
    s.Play();
    s.SetFrameAndProgress(this.FxRng.RandiRange(0,
        startFrameMax >= 0 ? startFrameMax : GameTheme.Fx.FlipbookStartFrameMax), 0f);
    this.TimedFx.Add((s, seconds + GameTheme.Fx.FlipbookTailSeconds, false));
  }

  // Explosion bundle: fireballs only - the
  // mini-explosion (sparkles removed at the owner's
  // word, 2026-12-11). Three overlapping fireballs (the main
  // one plus two smaller, offset) so the shape reads as one
  // irregular mass, not a single perfect disc (owner,
  // 2026-12-10). No distortion - every fireball keeps the
  // sheet's own shape and is scaled uniformly; the variation
  // comes from the offsets and sizes only, never from
  // stretching (no ellipsoids). NO smoke puffs (owner's
  // standing rule, repeated 2026-11-20): the puffs read as
  // bubbles; an explosion is fire only.
  // Scale is the bundle's size relative to the missile
  // explosion (1.0): rockets and the death burst use full
  // size, cannon and laser impacts half size (owner,
  // 2026-12-10 - the flash sphere at those impacts drew a
  // sharp solid disc, so they use this bundle instead).
  private void SpawnExplosionFx(Vector3 point, float scale = 0f)
  {
    scale = scale > 0f ? scale : GameTheme.Fx.ExplosionFullScale;
    this.FxBooms++;
    // Sit the bundle toward the viewer: the hit point is on
    // the struck surface, and a billboard centred there is
    // buried behind it. The offset outgrew its first value
    // (owner, 2026-12-11: "Shooting at the back of the
    // rider still hides explosion"): capsule hits land
    // ~2u from the rider axis while torso backs protrude
    // 3.4-3.9u (measured mesh AABBs, four riders), so the
    // old 2u offset left the fireball centre only
    // 0.1-0.5u clear of the backpack with most of the
    // sprite occluded. 3.5u puts the centre ~5.5u out,
    // clear of the protrusion with the whole fireball
    // showing (see GameTheme.Fx.ExplosionViewOffset).
    var at = point;
    if (this.Cam != null)
    {
      at += (this.Cam.GlobalPosition - point).Normalized() * GameTheme.Fx.ExplosionViewOffset;
    }
    this.SpawnFlipbookFireball(at, GameTheme.Fx.ExplosionFireballSize * scale, GameTheme.Fx.ExplosionFireballSeconds);
    for (int i = 0; i < GameTheme.Fx.ExplosionFireballExtraCount; i++)
    {
      var offset = new Vector3(
          this.FxRng.RandfRange(-GameTheme.Fx.ExplosionFireballOffset, GameTheme.Fx.ExplosionFireballOffset),
          this.FxRng.RandfRange(-GameTheme.Fx.ExplosionFireballOffset, GameTheme.Fx.ExplosionFireballOffset),
          this.FxRng.RandfRange(-GameTheme.Fx.ExplosionFireballOffset, GameTheme.Fx.ExplosionFireballOffset)) * scale;
      float size = GameTheme.Fx.ExplosionFireballSize * scale * this.FxRng.RandfRange(GameTheme.Fx.ExplosionFireballExtraSizeMin,
        GameTheme.Fx.ExplosionFireballExtraSizeMax);
      this.SpawnFlipbookFireball(at + offset, size, GameTheme.Fx.ExplosionFireballSeconds);
    }
    // The two flash spheres are gone (owner, 2026-12-10):
    // their opaque unshaded SphereMesh drew the sharp solid
    // circle in the missile explosion. The blurred circle is
    // the flipbook fireballs above - they stay. A third
    // flash sphere at the same point, in the rocket-impact
    // branch of OnProjectileHit, was missed by that fix and
    // drew the disc again - it is gone too (owner,
    // 2026-12-10). The cannon and laser impact flash spheres
    // are gone the same way (owner, 2026-12-10): both
    // impacts use this bundle at half size instead. The
    // death sequence's flash spheres are gone too (owner,
    // 2026-12-29: one big flat circle). The orange sparkles
    // that used to spray around the fireballs are gone too
    // (owner,
    // 2026-12-11: "Remove sparkles, keep only explosion") -
    // the bundle is fireballs only now. The weapon-hit
    // spark sprays and impact particle bursts that used
    // to ride along at laser, cannon, missile and tree
    // hits are gone too (owner, 2026-12-12: "I see
    // sparkles everywhere - laser, cannon, missiles.
    // When hitting enemies or terrain. Remove them,
    // keep only explosion").
  }

  // A fire attempt on a weapon whose mounting part is destroyed:
  // logged and flashed on its cooldown bar (HUD step), no cooldown spent.
  private void DenyWeapon(DenyKind kind)
  {
    this.LastDenied = kind;
    Dbg.Print($"WPN DENIED {kind} (mounting part destroyed)");
    if (kind == DenyKind.Laser)
    {
      this.DenyLaserT = GameTheme.Fx.DenyFlashSeconds;
    }
    else if (kind == DenyKind.Autocannon)
    {
      this.DenyAcT = GameTheme.Fx.DenyFlashSeconds;
    }
    else if (kind == DenyKind.Lrm)
    {
      this.DenyLrmT = GameTheme.Fx.DenyFlashSeconds;
    }
  }

  // Creates (or recreates, after a rider-selection change) the
  // RiderLab against the current player spec + selections.
  // ---------- damage feedback / death / HUD ----------

  private void OnDamaged(RiderWalker target, Vector3 point, string source, string kind = "")
  {
    // The reaction carries the weapon: jolt per kind. (The hit
    // flash that used to blink the struck rider is REMOVED -
    // owner, 2026-11-19: keep only the explosion at the hit
    // point, no blinking or shining of the rider.)
    float jolt = kind switch
    {
      HitKinds.Laser => GameTheme.Fx.JoltLaser,
      HitKinds.Rocket => GameTheme.Fx.JoltRocket,
      HitKinds.Cannon => GameTheme.Fx.JoltCannon,
      HitKinds.Mg => GameTheme.Fx.JoltMg,
      _ => GameTheme.Fx.JoltDefault,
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
      if (this.SimT - this.LastRocketHitSfxT > GameTheme.Fx.RocketHitSfxThrottleSeconds)
      {
        this.LastRocketHitSfxT = this.SimT; this.PlaySfx(this.SfxHit, point,
        GameTheme.Fx.HitSfxVolumeDb); Dbg.Print($"HITSFX t={this.SimT:F3} kind={kind}");
      }
    }
    else if (this.SimT - this.LastHitSfxT > GameTheme.Fx.HitSfxThrottleSeconds)
    {
      this.LastHitSfxT = this.SimT; this.PlaySfx(this.SfxHit, point,
      GameTheme.Fx.HitSfxVolumeDb); Dbg.Print($"HITSFX t={this.SimT:F3} kind={kind}");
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
        if (push.LengthSquared() > GameTheme.Fx.MinJoltPushSq)
        {
          target.Jolt(push.Normalized(), jolt);
        }
      }
    }
    bool onEnemy = target == this.Enemy;
    // No numeric damage display (owner, 2026-12-08): the
    // explosions carry the feedback (sparkles removed, 2026-12-12).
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
      this.Shake = Mathf.Min(this.Shake + GameTheme.Fx.PlayerHitShake, GameTheme.Fx.PlayerHitShakeMax);
    }
  }

  private void OnDeath(RiderWalker w)
  {
    // Death is an explosion now, not a gray-out (owner): a
    // burst at the torso, camera shake, and the whole rider
    // comes apart - every part, torso core included, becomes
    // debris that rains down and settles on the terrain.
    var parts = this.PartsOf(w);
    // Multiple randomly shaped explosions, no large plain
    // circle (owner, 2026-12-29): the death flash spheres
    // and the single giant flipbook are gone. Several
    // flipbook fireballs with random offsets, sizes, flips
    // and start frames overlap on the torso instead - the
    // first sits centred on the torso at full size so the
    // torso is covered on every class, the rest scatter
    // around it. Centre height is a fraction of rider
    // height, so the burst stays on the torso (the old
    // scaled centre sat above the head).
    var center = w.RootPos + Vector3.Up * w.Height * GameTheme.Fx.DeathCentreHeightFactor;
    if (this.Cam != null)
    {
      // Toward the viewer, as in SpawnExplosionFx, so the
      // billboards are not buried inside the torso.
      center += (this.Cam.GlobalPosition - center).Normalized() * GameTheme.Fx.ExplosionViewOffset;
    }
    float largest = w.Height * GameTheme.Fx.DeathFireballSizeFactor;
    float spread = w.Height * GameTheme.Fx.DeathFireballSpreadFactor;
    for (int i = 0; i < GameTheme.Fx.DeathFireballCount; i++)
    {
      var offset = i == 0 ? Vector3.Zero : new Vector3(
          this.FxRng.RandfRange(-spread, spread),
          this.FxRng.RandfRange(-spread, spread),
          this.FxRng.RandfRange(-spread, spread));
      float size = i == 0 ? largest
          : largest * this.FxRng.RandfRange(GameTheme.Fx.DeathFireballMinScale, 1f);
      // Staggered start frames and unboosted modulate, so
      // the overlapping fireballs read as differently
      // shaped textured bursts, not identical white discs
      // (the sheet's early frames are plain white-hot and
      // the usual 1.5x modulate saturates them flat).
      this.SpawnFlipbookFireball(center + offset, size, GameTheme.Fx.DeathFireballSeconds,
          GameTheme.Fx.DeathFireballModulate, GameTheme.Fx.DeathFireballStartFrameMax);
    }
    this.SpawnImpactLight(center, GameTheme.Fx.DeathLightColor, GameTheme.Fx.DeathLightEnergy,
        w.Height * GameTheme.Fx.DeathLightRangeFactor, GameTheme.Fx.DeathLightLife);
    Dbg.Print($"DEATHEXPL {this.TagOf(w)} height={w.Height:F2} centreY={center.Y:F2} fireballs={GameTheme.Fx.DeathFireballCount} largest={largest:F2}");
    // No death-burst or burning-wreck sparkle particles
    // (owner, 2026-12-12: destroyed riders still sparkled
    // after the hit-sparkle removal). The explosion
    // fireballs above carry the death; the wreck itself
    // stays darkened debris.
    this.Exploding = true;
    parts.ExplodeAll();
    this.Exploding = false;
    float distToPlayer = w.RootPos.DistanceTo(this.Player.RootPos);
    if (w == this.Player || distToPlayer < GameTheme.Fx.DeathShakeRange)
    {
      this.Shake = GameTheme.Fx.DeathShake;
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
