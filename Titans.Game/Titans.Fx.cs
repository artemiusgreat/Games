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
  private static readonly Color[] FireRampColors =
  {
        new Color(1f, 0.80f, 0.35f, 0.95f), new Color(1f, 0.50f, 0.10f, 0.9f),
        new Color(0.85f, 0.20f, 0.03f, 0.5f), new Color(0.30f, 0.05f, 0.01f, 0f),
    };
  private static readonly float[] FireRampOffsets = { 0f, 0.30f, 0.62f, 1f }; // the ramp stops' positions, matching FireRampColors
                                                                              // Hit jolt (owner, 2026-12-10): laser and missile hits
                                                                              // rock the struck rider exactly as hard as a cannon hit -
                                                                              // the laser's 0.12 was imperceptible and the rocket's 0.85
                                                                              // read as no shake next to its own explosion, so all three
                                                                              // share the cannon's strength. The MG keeps its lighter
                                                                              // 0.3 (rapid fire would shake the rider constantly).
                                                                              // Particle factory (MakeParticles): emission/damping and
                                                                              // the draw-mesh proportions shared by every burst.
                                                                              // Spark spray (SpawnSparks): direction/speed/life jitter.
                                                                              // Burn emitter recipe (a wreck keeps burning).
                                                                              // Flipbook fireball: random start frame range and free tail.
                                                                              // Rocket-impact explosion bundle (SpawnExplosionFx).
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
                                                                              // Extra fireballs for the impact bundle (owner, 2026-12-10):
                                                                              // two more, offset up to 0.8u from the impact point and
                                                                              // 60-75% of the main size, so three overlapping fireballs
                                                                              // read as one irregular mass. Uniform scale only - no
                                                                              // stretching, no ellipsoids.
                                                                              // Hit sound level and the jolt direction guard.
                                                                              // Death bundle (OnDeath): flash sequence heights/sizes,
                                                                              // the big fireball, the fire burst and the burn time.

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
          a += bw * Mathf.Exp(-d2 * GameTheme.Fx.FlameBlobFalloff);
        }
        float n = Mathf.Sin(u * GameTheme.Fx.FlameNoiseFreqU1
          + v * GameTheme.Fx.FlameNoiseFreqV1) * Mathf.Sin(u * GameTheme.Fx.FlameNoiseFreqU2 - v * GameTheme.Fx.FlameNoiseFreqV2);
        a *= GameTheme.Fx.FlameErosionBase + GameTheme.Fx.FlameErosionGain * n; // erode the edge so it is not a clean ellipse
        a *= Mathf.Clamp(GameTheme.Fx.FlameDensityBase - v * GameTheme.Fx.FlameDensityFalloff, 0f, 1f); // base burns denser than the tip
        a = Mathf.Clamp(a, 0f, 1f);
        img.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  private static readonly StandardMaterial3D FireParticleMat = new StandardMaterial3D
  {
    AlbedoColor = GameTheme.Fx.FireColor,
    AlbedoTexture = FlameTexture(),
    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
  };

  private static readonly StandardMaterial3D SparkParticleMat = new StandardMaterial3D
  {
    AlbedoColor = GameTheme.Fx.SparkColor,
    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
  };
  private GpuParticles3D MakeParticles(Vector3 point, StandardMaterial3D mat, int amount,
      float lifetime, bool oneShot, float velMin, float velMax, Vector3 gravity,
      float meshRadius, float scaleMin, float scaleMax, float spread)
  {
    var pm = new ParticleProcessMaterial
    {
      EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
      EmissionSphereRadius = GameTheme.Fx.ParticleEmissionRadius,
      Direction = Vector3.Up,
      Spread = spread,
      InitialVelocityMin = velMin,
      InitialVelocityMax = velMax,
      Gravity = gravity,
      ScaleMin = scaleMin,
      ScaleMax = scaleMax,
      DampingMin = GameTheme.Fx.ParticleDampingMin,
      DampingMax = GameTheme.Fx.ParticleDampingMax,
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
                ? new Vector2(meshRadius * GameTheme.Fx.FlameQuadWidthScale, meshRadius * GameTheme.Fx.FlameQuadHeightScale)
                : new Vector2(meshRadius * GameTheme.Fx.PuffQuadScale, meshRadius * GameTheme.Fx.PuffQuadScale)
      };
    }
    else
    {
      mesh = new SphereMesh
      {
        Radius = meshRadius,
        Height = meshRadius * 2f,
        RadialSegments = GameTheme.Fx.SparkMeshSegments,
        Rings =
        GameTheme.Fx.SparkMeshRings
      };
    }

    mesh.Material = mat;
    var p = new GpuParticles3D
    {
      Amount = amount,
      Lifetime = lifetime,
      OneShot = oneShot,
      Explosiveness = oneShot ? GameTheme.Fx.BurstExplosiveness : 0f,
      ProcessMaterial = pm,
      DrawPass1 = mesh,
      VisibilityAabb = new Aabb(-GameTheme.Fx.ParticleAabbHalf, -GameTheme.Fx.ParticleAabbHalf, -GameTheme.Fx.ParticleAabbHalf,
        GameTheme.Fx.ParticleAabbHalf * 2f, GameTheme.Fx.ParticleAabbHalf * 2f, GameTheme.Fx.ParticleAabbHalf * 2f),
    };
    this.AddChild(p);
    p.GlobalPosition = point;
    p.Emitting = true;
    this.FxParticles++;
    return p;
  }

  // One-shot fire/smoke/spark burst at a point; freed after it ends.
  private void SpawnBurst(Vector3 point, StandardMaterial3D mat, int amount, float lifetime,
      float velMin, float velMax, Vector3 gravity, float meshRadius, float scaleMin, float scaleMax, float spread = -1f)
  {
    spread = spread >= 0f ? spread : GameTheme.Fx.DefaultBurstSpreadDeg;
    var p = this.MakeParticles(point, mat, amount, lifetime, true, velMin, velMax, gravity, meshRadius, scaleMin, scaleMax, spread);
    this.TimedFx.Add((p, lifetime + GameTheme.Fx.BurstTailSeconds, false));
  }

  // A wreck keeps burning: fire licking up for the given
  // seconds, then the emitter stops and is freed. (Owner,
  // 2026-11-16: the smoke-puff emitter that rode along here
  // is REMOVED - the round sprites read as bubbles; fire
  // only. Smoke bursts are gone game-wide for the same
  // reason; explosions keep fire, flash, sparks and debris.)
  private void SpawnBurnEmitter(Vector3 point, float seconds)
  {
    var fire = this.MakeParticles(point, FireParticleMat, GameTheme.Fx.BurnAmount, GameTheme.Fx.BurnLifetime, false, GameTheme.Fx.BurnVelMin,
      GameTheme.Fx.BurnVelMax,
        new Vector3(0f, GameTheme.Fx.BurnRiseY, 0f), GameTheme.Fx.BurnMeshRadius, GameTheme.Fx.BurnScaleMin, GameTheme.Fx.BurnScaleMax,
          GameTheme.Fx.BurnSpread);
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
        this.TimedFx[i] = (n, GameTheme.Fx.BurnStopFadeSeconds, false);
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
