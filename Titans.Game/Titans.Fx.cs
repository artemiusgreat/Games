using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: particles, lights, flashes, damage numbers, death feedback.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  // ---------- GPU particles (round 9) ----------
  // The mesh-box puffs and short flashes did not read at cockpit
  // range - the owner reported seeing no fire, explosion or smoke
  // twice. These are real particle systems: one-shot bursts for
  // impacts and explosions, and burning emitters that keep a wreck
  // smoking for seconds. Verified by captured frames at burst
  // peak this time, not by counters alone.
  private int FxParticles;

  // FX palette and tuning (owner's refactor rules: look
  // values named once, feel values named at their exact
  // current settings - never retuned by a refactor).
  private static readonly Color FireColor = new(1f, 1f, 1f, 0.95f);
  private static readonly Color SparkColor = new(0.75f, 0.96f, 1f);
  private static readonly Color[] FireRampColors =
  {
        new Color(1f, 0.80f, 0.35f, 0.95f), new Color(1f, 0.50f, 0.10f, 0.9f),
        new Color(0.85f, 0.20f, 0.03f, 0.5f), new Color(0.30f, 0.05f, 0.01f, 0f),
    };
  private static readonly float[] FireRampOffsets = { 0f, 0.30f, 0.62f, 1f }; // the ramp stops' positions, matching FireRampColors
  private static readonly Color FireballModulate = new(1.5f, 1.5f, 1.5f, 1f);
  private static readonly Color ExplosionSparkColor = new(1f, 0.62f, 0.25f);
  private static readonly Color DeathFlashColor = new(1f, 0.72f, 0.3f);
  private static readonly Color DeathCoreColor = new(1f, 0.95f, 0.72f);
  private static readonly Color DeathLowColor = new(1f, 0.5f, 0.18f);
  private const float DenyFlashSeconds = 0.5f;         // denied-shot cooldown-bar flash
  private const float HitSfxThrottleSeconds = 0.06f;   // ordinary hit-sound floor
  private const float RocketHitSfxThrottleSeconds = 1.1f; // one boom per salvo (see OnDamaged)
  // Hit jolt (owner, 2026-12-10): laser and missile hits
  // rock the struck rider exactly as hard as a cannon hit -
  // the laser's 0.12 was imperceptible and the rocket's 0.85
  // read as no shake next to its own explosion, so all three
  // share the cannon's strength. The MG keeps its lighter
  // 0.3 (rapid fire would shake the rider constantly).
  private const float JoltLaser = 1.0f, JoltRocket = 1.0f, JoltCannon = 1.0f, JoltMg = 0.3f, JoltDefault = 0.4f;
  private const float PlayerHitShake = 0.22f, PlayerHitShakeMax = 0.5f;
  private const float DeathShake = 1.0f, DeathShakeRange = 45f;
  private const float SparkEmissionEnergy = 2.2f;
  private const float BurnStopFadeSeconds = 1.8f;      // emitter tail after a burn stops
  private const float ParticleAabbHalf = 45f;          // particle visibility box half-extent
  private const int FlipbookCell = 128, FlipbookFrameCount = 64, FlipbookColumns = 8;
  private const float SparkGravity = 3.4f;             // spark sprays fall at this rate
  private const float PuffFadePeakAlpha = 0.45f;       // a trail puff's alpha at spawn (its colour's alpha), fading with life
                                                       // Particle factory (MakeParticles): emission/damping and
                                                       // the draw-mesh proportions shared by every burst.
  private const float ParticleEmissionRadius = 0.45f;
  private const float ParticleDampingMin = 0.4f, ParticleDampingMax = 1.2f;
  private const float BurstExplosiveness = 0.88f;      // one-shot bursts only
  private const float BurstTailSeconds = 0.5f;         // a burst node is freed this long after its lifetime
  private const float DefaultBurstSpreadDeg = 180f;    // a burst's default emission spread
  private const float FlameQuadWidthScale = 1.05f, FlameQuadHeightScale = 1.9f; // flames stand taller than wide
  private const float PuffQuadScale = 1.7f;            // puffs stay square
  private const int SparkMeshSegments = 6, SparkMeshRings = 4;
  // Spark spray (SpawnSparks): direction/speed/life jitter.
  private const float SparkDirYMin = 0.1f;             // sparks spray upward-biased
  private const float SparkSpeedJitterMin = 0.5f, SparkSpeedJitterMax = 1.15f;
  private const float SparkLifeMin = 0.3f, SparkLifeMax = 0.55f;
  // Burn emitter recipe (a wreck keeps burning).
  private const int BurnAmount = 26;
  private const float BurnLifetime = 0.9f, BurnVelMin = 2.4f, BurnVelMax = 4.4f;
  private const float BurnRiseY = 2.5f, BurnMeshRadius = 0.3f;
  private const float BurnScaleMin = 0.8f, BurnScaleMax = 1.5f, BurnSpread = 35f;
  // Flipbook fireball: random start frame range and free tail.
  private const int FlipbookStartFrameMax = 6;
  private const float FlipbookTailSeconds = 0.1f;
  // Rocket-impact explosion bundle (SpawnExplosionFx).
  private const float ExplosionFireballSize = 3.4f, ExplosionFireballSeconds = 0.9f;
  private const float ExplosionFullScale = 1f; // the missile/rocket explosion's own size; cannon/laser impacts pass GameTheme.Weapons.ImpactExplosionScale
  // The bundle sits this far toward the viewer from the hit
  // point (owner, 2026-12-10): the point is on the struck
  // surface and the rider capsule is inside the visual
  // torso, so a billboard centred on it is buried behind
  // the chest plate - a capture proved the fireballs never
  // showed, while a test ball 1u toward the camera did.
  // Raised to 2u (owner, 2026-12-10): 1u cleared the
  // FRONT but not the BACK - the rear torso / backpack
  // protrudes further past the capsule than the chest
  // plate does, so on back hits the billboard's top edge
  // stayed buried behind it (staged front/back captures:
  // the front ball showed whole, the back ball only its
  // lower part; the buried top edge measured ~0.5u, so
  // 2u clears it with margin). The offset runs along the
  // view ray, so the bundle keeps its screen position on
  // the hit point - the extra distance only un-buries it.
  private const float ExplosionViewOffset = 2f;
  // Extra fireballs for the impact bundle (owner, 2026-12-10):
  // two more, offset up to 0.8u from the impact point and
  // 60-75% of the main size, so three overlapping fireballs
  // read as one irregular mass. Uniform scale only - no
  // stretching, no ellipsoids.
  private const int ExplosionFireballExtraCount = 2;
  private const float ExplosionFireballOffset = 0.8f;
  private const float ExplosionFireballExtraSizeMin = 0.6f, ExplosionFireballExtraSizeMax = 0.75f;
  private const int ExplosionSparkCount = 5;
  private const float ExplosionSparkSpeed = 3.8f;
  // Hit sound level and the jolt direction guard.
  private const float HitSfxVolumeDb = -2f;
  private const float MinJoltPushSq = 0.01f;           // squared push length below which no jolt direction exists
                                                       // Death bundle (OnDeath): flash sequence heights/sizes,
                                                       // the big fireball, the fire burst and the burn time.
  private const float DeathFxHeight = 6.5f;
  private const float DeathFlashSize = 2.8f, DeathFlashLife = 0.4f;
  private const float DeathCoreSize = 1.5f, DeathCoreLife = 0.25f;
  private const float DeathLowHeight = 2.2f, DeathLowSize = 1.9f, DeathLowLife = 0.55f;
  private const float DeathExplosionHeight = 1.5f;
  private const float DeathFireballSize = 10f, DeathFireballSeconds = 1.2f;
  private const float DeathBurnHeight = 1.2f, DeathBurnSeconds = 8f;
  private const int DeathBurstAmount = 70;
  private const float DeathBurstLife = 1.6f, DeathBurstVelMin = 5f, DeathBurstVelMax = 12f;
  private const float DeathBurstGravityY = -6f, DeathBurstMeshRadius = 0.2f;
  private const float DeathBurstScaleMin = 1f, DeathBurstScaleMax = 2.1f;

  private readonly List<(Node3D Node, float Ttl, bool StopFirst)> TimedFx = new();
  // Round 20 (owner: the fire looked like "a couple of yellow
  // bubbles" - it WAS bubbles: the draw pass was a low-poly
  // SPHERE mesh in flat orange). Fire, smoke and dust are now
  // billboarded quads with procedural sprites and lifetime color
  // ramps: a flame is a noisy teardrop that runs white-yellow ->
  // orange -> deep red -> gone, smoke/dust are eroded soft puffs
  // that swell and fade.
  // Flame sprite recipe (FlameTexture): the teardrop's blob
  // table and the erosion/density tuning of the painted alpha.
  private static readonly (float X, float Y, float R, float W)[] FlameBlobs =
  {
        (0.50f, 0.80f, 0.27f, 1.00f), (0.47f, 0.64f, 0.21f, 0.90f),
        (0.53f, 0.49f, 0.155f, 0.82f), (0.49f, 0.34f, 0.11f, 0.72f),
        (0.51f, 0.21f, 0.07f, 0.60f),
    };
  private const float FlameBlobFalloff = 2.6f;
  private const float FlameNoiseFreqU1 = 39.7f, FlameNoiseFreqV1 = 17.3f;
  private const float FlameNoiseFreqU2 = 11.9f, FlameNoiseFreqV2 = 29.1f;
  private const float FlameErosionBase = 0.82f, FlameErosionGain = 0.28f;
  private const float FlameDensityBase = 1.25f, FlameDensityFalloff = 0.45f;
  private const float FlipChance = 0.5f; // a fireball flips horizontally/vertically on a coin toss

  private static ImageTexture FlameTexture()
  {
    const int N = 128;
    var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
    // A narrow, tall teardrop with a pointed tip - v1's fat
    // round blob mass read as a pale rounded SQUARE in the
    // proof frame (the burn emitter's flames), not as fire.
    var blobs = FlameBlobs;
    for (int y = 0; y < N; y++)
    {
      for (int x = 0; x < N; x++)
      {
        float u = x / (float)(N - 1), v = y / (float)(N - 1);
        float a = 0f;
        foreach (var (bx, by, br, bw) in blobs)
        {
          float d2 = ((u - bx) * (u - bx) + (v - by) * (v - by)) / (br * br);
          a += bw * Mathf.Exp(-d2 * FlameBlobFalloff);
        }
        float n = Mathf.Sin(u * FlameNoiseFreqU1 + v * FlameNoiseFreqV1) * Mathf.Sin(u * FlameNoiseFreqU2 - v * FlameNoiseFreqV2);
        a *= FlameErosionBase + FlameErosionGain * n; // erode the edge so it is not a clean ellipse
        a *= Mathf.Clamp(FlameDensityBase - v * FlameDensityFalloff, 0f, 1f); // base burns denser than the tip
        a = Mathf.Clamp(a, 0f, 1f);
        img.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  private static readonly StandardMaterial3D FireParticleMat = new StandardMaterial3D
  {
    AlbedoColor = FireColor,
    AlbedoTexture = FlameTexture(),
    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
  };

  private static readonly StandardMaterial3D SparkParticleMat = new StandardMaterial3D
  {
    AlbedoColor = SparkColor,
    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
  };
  private GpuParticles3D MakeParticles(Vector3 point, StandardMaterial3D mat, int amount,
      float lifetime, bool oneShot, float velMin, float velMax, Vector3 gravity,
      float meshRadius, float scaleMin, float scaleMax, float spread)
  {
    var pm = new ParticleProcessMaterial
    {
      EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
      EmissionSphereRadius = ParticleEmissionRadius,
      Direction = Vector3.Up,
      Spread = spread,
      InitialVelocityMin = velMin,
      InitialVelocityMax = velMax,
      Gravity = gravity,
      ScaleMin = scaleMin,
      ScaleMax = scaleMax,
      DampingMin = ParticleDampingMin,
      DampingMax = ParticleDampingMax,
    };
    if (mat == FireParticleMat)
    {
      pm.ColorRamp = new GradientTexture1D
      {
        Gradient = new Gradient
        {
          Offsets = FireRampOffsets,
          Colors = FireRampColors
        }
      };
      var sc = new Curve(); sc.AddPoint(new Vector2(0f, 0.5f)); sc.AddPoint(new Vector2(0.35f, 0.9f)); sc.AddPoint(new Vector2(1f, 1.12f));
      pm.ScaleCurve = new CurveTexture { Curve = sc };
    }
    PrimitiveMesh mesh;
    if (mat.BillboardMode == BaseMaterial3D.BillboardModeEnum.Particles)
    {
      // Flames stand taller than wide; puffs stay square.
      // Round 21 (owner): fire still read as bubbles - the
      // particles are notably SMALLER now, bursts denser.
      mesh = new QuadMesh
      {
        Size = mat == FireParticleMat
                ? new Vector2(meshRadius * FlameQuadWidthScale, meshRadius * FlameQuadHeightScale)
                : new Vector2(meshRadius * PuffQuadScale, meshRadius * PuffQuadScale)
      };
    }
    else
    {
      mesh = new SphereMesh { Radius = meshRadius, Height = meshRadius * 2f, RadialSegments = SparkMeshSegments, Rings = SparkMeshRings };
    }

    mesh.Material = mat;
    var p = new GpuParticles3D
    {
      Amount = amount,
      Lifetime = lifetime,
      OneShot = oneShot,
      Explosiveness = oneShot ? BurstExplosiveness : 0f,
      ProcessMaterial = pm,
      DrawPass1 = mesh,
      VisibilityAabb = new Aabb(-ParticleAabbHalf, -ParticleAabbHalf, -ParticleAabbHalf, ParticleAabbHalf * 2f, ParticleAabbHalf * 2f, ParticleAabbHalf * 2f),
    };
    this.AddChild(p);
    p.GlobalPosition = point;
    p.Emitting = true;
    this.FxParticles++;
    return p;
  }

  // One-shot fire/smoke/spark burst at a point; freed after it ends.
  private void SpawnBurst(Vector3 point, StandardMaterial3D mat, int amount, float lifetime,
      float velMin, float velMax, Vector3 gravity, float meshRadius, float scaleMin, float scaleMax, float spread = DefaultBurstSpreadDeg)
  {
    var p = this.MakeParticles(point, mat, amount, lifetime, true, velMin, velMax, gravity, meshRadius, scaleMin, scaleMax, spread);
    this.TimedFx.Add((p, lifetime + BurstTailSeconds, false));
  }

  // A wreck keeps burning: fire licking up for the given
  // seconds, then the emitter stops and is freed. (Owner,
  // 2026-11-16: the smoke-puff emitter that rode along here
  // is REMOVED - the round sprites read as bubbles; fire
  // only. Smoke bursts are gone game-wide for the same
  // reason; explosions keep fire, flash, sparks and debris.)
  private void SpawnBurnEmitter(Vector3 point, float seconds)
  {
    var fire = this.MakeParticles(point, FireParticleMat, BurnAmount, BurnLifetime, false, BurnVelMin, BurnVelMax,
        new Vector3(0f, BurnRiseY, 0f), BurnMeshRadius, BurnScaleMin, BurnScaleMax, BurnSpread);
    this.TimedFx.Add((fire, seconds, true));
  }

  private void StepTimedFx(float dt)
  {
    for (int i = this.TimedFx.Count - 1; i >= 0; i--)
    {
      var (n, ttl, stop) = this.TimedFx[i];
      ttl -= dt;
      if (ttl > 0f) { this.TimedFx[i] = (n, ttl, stop); continue; }
      if (stop && n is GpuParticles3D gp)
      {
        gp.Emitting = false;
        this.TimedFx[i] = (n, BurnStopFadeSeconds, false);
        continue;
      }
      n.QueueFree();
      this.TimedFx.RemoveAt(i);
    }
  }

  // A brief real light at an impact or destruction - the one FX
  // that reads at any range (round 8: flashes and 0.14u puffs were
  // too small and short to see). Faded and freed by UpdateCombat.
  private readonly List<(OmniLight3D Light, float Life, float Max, float Energy0)> Lights = new();
  private int FxLights;
  private void SpawnImpactLight(Vector3 point, Color col, float energy, float range, float life)
  {
    var l = new OmniLight3D
    {
      LightColor = col,
      LightEnergy = energy,
      OmniRange = range,
      ShadowEnabled = false,
    };
    this.AddChild(l);
    l.GlobalPosition = point;
    this.Lights.Add((l, life, life, energy));
    this.FxLights++;
  }

  private void StepImpactLights(float dt)
  {
    for (int i = this.Lights.Count - 1; i >= 0; i--)
    {
      var (l, life, max, e0) = this.Lights[i];
      life -= dt;
      if (life <= 0f) { l.QueueFree(); this.Lights.RemoveAt(i); continue; }
      l.LightEnergy = e0 * (life / max);
      this.Lights[i] = (l, life, max, e0);
    }
  }
}
