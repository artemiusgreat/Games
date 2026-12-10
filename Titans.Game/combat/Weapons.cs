using Godot;
using System;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Weapon core: projectiles stepped with swept segment tests against the
// shared HitModel, plus cheap one-node FX factories (beams, flashes,
// tracers, rockets, trail puffs). Titans owns the instances and their
// lifetimes; this file only knows how a single shot moves and looks.

// A ballistic projectile (autocannon shell or rocket). The owner sets
// position/velocity, then calls Step every frame; on the first hit along
// the swept segment the projectile dies and OnHit fires exactly once.
public partial class Projectile : Node3D
{
  public Vector3 Vel { get; set; }
  public float Gravity { get; set; }
  public float Damage { get; set; }
  public float SplashRadius { get; set; } // 0 = direct damage only
  public string OwnerId { get; set; }
  public float WeaponWeight { get; set; } // firing weapon's tonnage (knockdown-by-weight)
  public WeaponSlotType Type { get; set; } // firing weapon's type (the shield matrix keys off it)
  public float Life { get; set; }
  public bool Dead { get; set; }
  public Action<HitModel.Result, Projectile> OnHit { get; set; }
  public Action<Projectile> OnStep { get; set; } // per-step hook (rocket trail)

  // Opening guidance window (axis convergence, 2026-11-13): the
  // rocket was SOLVED from a virtual muzzle on the aim axis
  // (GuideOrigin, GuideVel0) but physically launched from a pod
  // off that axis (GuideStart). While guided, the position is an
  // explicit smoothstep blend between the pod-launched arc and
  // the axis arc - the two differ by the constant offset
  // GuideOrigin - GuideStart, so the blend is the pod arc shifted
  // by beta * offset - and the velocity is that blend's exact
  // derivative. At the end of the window the rocket sits ON the
  // solved arc with the arc's own velocity, so the ballistic
  // continuation is the exact solution (a velocity-chasing
  // controller was simulated first and rejected: its handoff
  // velocity error integrated into a ~4.4u miss at the target).
  // Rockets only; shells never set GuideActive.
  public bool GuideActive { get; set; }
  public Vector3 GuideOrigin { get; set; } // virtual muzzle on the aim axis
  public Vector3 GuideStart { get; set; }  // physical launch point (the pod)
  public Vector3 GuideVel0 { get; set; }   // the solved arc's launch velocity
  public float GuideTime { get; set; }
  public float GuideDur { get; set; }
  // Homing (owner, 2026-11-25): an LRM salvo fired with
  // the reticle ON an enemy locks that rider. GuideTrack
  // returns its live chest point (null once it dies), and
  // the arc re-solves from the rocket's current position
  // whenever that point has moved - the salvo converges
  // on the ENEMY, not the spot the reticle rested on at
  // fire time. SRM never locks.
  // Guidance/step tuning (owner's rules: named, exact values).
  // The blend windows and the steer floor are the Core
  // Guidance model's (step 3, phase 3b).
  private const float GuideResolveDistSq = 0.0225f; // re-solve when the tracked point moved > 0.15u (squared)
  private const float StepMinLength = 1e-5f;        // shorter steps skip the swept test
  private const float OrientMinSpeedSq = 0.01f;     // below 0.1 u/s the node keeps its facing (squared)
  private const float OrientMinDistSq = 1e-6f;      // look-target must differ from the position (squared)

  public Func<Vector3?> GuideTrack { get; set; }
  public Vector3 GuideEnd { get; set; }    // the point the current solve runs through
  public float GuideBaseSpeed { get; set; }
  public float GuideTofMax { get; set; }

  public Projectile()
  {
    this.Gravity = 5f;
    this.Damage = 10f;
    this.OwnerId = "";
    this.Life = 8f;
    this.GuideDur = 0.55f;
    this.GuideBaseSpeed = 36f;
    this.GuideTofMax = 2.2f;
  }

  public void Step(float dt, HitModel hm)
  {
    if (this.Dead)
    {
      return;
    }

    this.Life -= dt;
    Vector3 to;
    if (this.GuideActive)
    {
      // Gravity is inside the arc model here, so the plain
      // decrement below is skipped while guided; the swept
      // segment test below runs on the blend's step exactly
      // as it does for a ballistic step.
      // The track check runs BEFORE the clock advance
      // (owner's LRM report, 2026-11-25): a re-solve
      // re-anchors the arc at the rocket's position and
      // zeroes GuideTime - when the target moves more
      // than the 0.15u threshold in one step (a running
      // rider at frame rate, or any target at a low
      // frame rate), the re-solve fired EVERY step and
      // the increment was discarded before the position
      // formula ran, so the salvo hung frozen at the
      // pods for its whole Life. Measured by the
      // instrumented --lrm-probe: GuideTime 0.00 at
      // age 45, positions bit-identical to the muzzles.
      if (this.GuideTrack != null)
      {
        var tp = this.GuideTrack();
        if (tp == null)
        {
          this.GuideTrack = null; // target gone: the current arc finishes at the last solved point
        }
        else if (tp.Value.DistanceSquaredTo(this.GuideEnd) > GuideResolveDistSq) // moved > 0.15u: re-solve from here
        {
          this.GuideEnd = tp.Value;
          var arc = Ballistics.Solve(CoreVec.ToCore(this.GlobalPosition), CoreVec.ToCore(this.GuideEnd),
            this.GuideBaseSpeed, this.Gravity, this.GuideTofMax);
          float tofNow = arc.TimeOfFlight;
          if (tofNow < Guidance.MinSteerTof)
          {
            this.GuideTrack = null; // on top of it: fly out the arc
          }
          else
          {
            this.GuideStart = this.GlobalPosition;
            this.GuideOrigin = this.GlobalPosition;
            this.GuideTime = 0f;
            this.GuideVel0 = CoreVec.ToGodot(arc.Velocity);
            this.GuideDur = Guidance.ResolveDuration(tofNow);
          }
        }
      }
      this.GuideTime += dt;
      float beta = Guidance.Blend(this.GuideTime, this.GuideDur);
      float betaRate = Guidance.BlendRate(this.GuideTime, this.GuideDur);
      var delta = this.GuideOrigin - this.GuideStart;
      to = CoreVec.ToGodot(Guidance.Position(CoreVec.ToCore(this.GuideStart), CoreVec.ToCore(this.GuideVel0),
        this.Gravity, this.GuideTime, CoreVec.ToCore(delta), beta));
      this.Vel = CoreVec.ToGodot(Guidance.Velocity(CoreVec.ToCore(this.GuideVel0), this.Gravity, this.GuideTime,
        CoreVec.ToCore(delta), betaRate));
      if (this.GuideTime >= this.GuideDur)
      {
        this.GuideActive = false;
      }
    }
    else
    {
      this.Vel = new Vector3(this.Vel.X, this.Vel.Y - this.Gravity * dt, this.Vel.Z);
      to = this.GlobalPosition + this.Vel * dt;
    }
    var from = this.GlobalPosition;
    float len = from.DistanceTo(to);
    if (len > StepMinLength)
    {
      var hit = hm.Ray(from, (to - from) / len, len, this.OwnerId);
      if (hit.Hit)
      {
        this.GlobalPosition = hit.Point;
        this.Dead = true;
        this.OnHit?.Invoke(hit, this);
        return;
      }
    }
    this.GlobalPosition = to;
    if (this.Vel.LengthSquared() > OrientMinSpeedSq)
    {
      var target = to + this.Vel;
      if (this.GlobalPosition.DistanceSquaredTo(target) > OrientMinDistSq)
      {
        this.LookAt(target, Vector3.Up);
      }
    }
    this.OnStep?.Invoke(this);
    if (this.Life <= 0f)
    {
      this.Dead = true;
    }
  }
}

// One-node visual factories. Unshaded materials read at llvmpipe/capture
// distances and keep the FX cost at one mesh each.
public static class WeaponFx
{
  private static StandardMaterial3D Unshaded(Color c, bool alpha = false)
  {
    var m = new StandardMaterial3D
    {
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      AlbedoColor = c
    };
    if (alpha)
    {
      m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
    }

    return m;
  }

  private static readonly Color TracerCoreColor = new(0.23f, 0.16f, 0.07f); // dark brass slug
  private static readonly Color TracerEmissionColor = new(1f, 0.38f, 0.06f);
  private static readonly Color TracerGlowColor = new(1f, 0.5f, 0.1f, 0.3f);
  private static readonly Color RocketBodyColor = new(0.15f, 0.15f, 0.2f); // dark gunmetal
  private static readonly Color RocketFinColor = new(0.62f, 0.62f, 0.66f);  // fins stay bright gray
  private static readonly Color RocketTipColor = new(1f, 0.45f, 0.1f);
  private static readonly Color TrailPuffColor = new(0.9f, 0.9f, 0.92f, 0.45f);

  // FX recipe values (owner's rules: named, exact values).
  private const float BeamMinLength = 0.1f;         // a beam never collapses below this
  private const float OpaqueAlpha = 0.99f;          // at/above this alpha the beam skips transparency
  private const int BeamFalloffTexSize = 64;        // beam falloff sprite is square, this many px a side
  private const float BeamFalloffSharpness = 2f;    // radial Gaussian falloff: 2 = soft edge, ~0.14 at the rim
  private const float TracerMetallic = 0.8f;
  private const float TracerRoughness = 0.32f;
  private const float TracerEmissionEnergy = 0.35f;
  private const float TracerRadius = 0.075f;
  private const float TracerBodyLength = 0.62f;
  private const float TracerTipLength = 0.3f;
  private const float TracerTipOffsetZ = -0.46f;    // seats the tip against the body end
  private const int TracerRadialSegments = 8;
  private const float TracerGlowRadius = 0.09f;
  private const int TracerGlowRings = 4;
  private const float TracerGlowStretch = 8f;       // slim streak: 0.18 wide, 1.44 long
  private const float RocketBodyRoughness = 0.5f;
  private const float RocketRadius = 0.09f;
  private const float RocketBodyLength = 0.72f;
  private const float RocketTipLength = 0.3f;
  private const float RocketTipOffsetZ = -0.5f;
  private const float RocketFinSpan = 0.1f;      // a fin sticks this far out from the body surface
  private const float RocketFinChord = 0.25f;    // fin length along the body
  private const float RocketFinThickness = 0.02f; // thin flat fin
  private const float RocketFinOffsetZ = 0.25f;  // fin centre, near the tail
  private const float TrailPuffSize = 0.14f;

  private static StandardMaterial3D TracerCoreMat;
  private static StandardMaterial3D TracerGlowMat;
  private static StandardMaterial3D RocketBodyMat;
  private static StandardMaterial3D RocketFinMat;
  private static StandardMaterial3D RocketTipMat;
  private static ImageTexture BeamFalloffTex; // shared by every beam material; built once, never mutated

  // Beam falloff sprite (BeamFalloffTexture): a radial
  // Gaussian - full alpha at the face centre, fading to
  // ~0 at the edges. A box face's UVs put the beam's
  // length on one axis and its width on the other, and
  // the two swap between the side and top faces, so a
  // one-axis gradient would leave hard edges on the faces
  // seen from above (the owner's screenshot angle); the
  // radial falloff is soft on every face from every angle,
  // and also softens the beam's ends. Same pattern as the
  // flame sprite in Titans.Fx.cs.
  private static ImageTexture BeamFalloffTexture()
  {
    const int N = BeamFalloffTexSize;
    var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
    for (int y = 0; y < N; y++)
    {
      for (int x = 0; x < N; x++)
      {
        float du = (x / (float)(N - 1) - 0.5f) * 2f;
        float dv = (y / (float)(N - 1) - 0.5f) * 2f;
        float a = Mathf.Exp(-BeamFalloffSharpness * (du * du + dv * dv));
        img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  // Laser beam: thin box stretched from a to b, wearing
  // the radial falloff so it reads as a soft glow, not a
  // solid line. Own material instance so the owner can
  // fade it over its short life.
  public static MeshInstance3D MakeBeam(Vector3 a, Vector3 b, Color col, float width)
  {
    var mi = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    float len = a.DistanceTo(b);
    mi.Mesh = new BoxMesh { Size = new Vector3(width, width, Mathf.Max(len, BeamMinLength)) };
    var mat = Unshaded(col, alpha: col.A < OpaqueAlpha);
    mat.AlbedoTexture = BeamFalloffTex ??= BeamFalloffTexture();
    mi.MaterialOverride = mat;
    var dir = (b - a).Normalized();
    var basis = Basis.LookingAt(dir, Vector3.Up);
    mi.GlobalTransform = new Transform3D(basis, (a + b) * 0.5f);
    return mi;
  }

  // Impact / muzzle flash: one unshaded sphere.
  public static MeshInstance3D MakeFlash(Vector3 point, Color col, float radius)
  {
    var mi = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    mi.Mesh = new SphereMesh { Radius = radius, Height = radius * 2f };
    mi.MaterialOverride = Unshaded(col);
    mi.GlobalTransform = new Transform3D(Basis.Identity, point);
    return mi;
  }

  // Bullet (owner: the old tracer read as a yellow ball): a
  // slim metal slug - cylindrical body plus a conical nose,
  // dark brass so it silhouettes like the old core - wrapped
  // in a THIN tracer halo stretched along the flight line
  // instead of the fat glow ellipsoid. Axis = -Z fwd; the
  // projectile node LookAts along its velocity.
  public static Node3D MakeTracer()
  {
    TracerCoreMat ??= new StandardMaterial3D
    {
      AlbedoColor = TracerCoreColor,
      Metallic = TracerMetallic,
      Roughness = TracerRoughness,
      EmissionEnabled = true,
      Emission = TracerEmissionColor,
      EmissionEnergyMultiplier = TracerEmissionEnergy
    };
    TracerGlowMat ??= Unshaded(TracerGlowColor, alpha: true);
    var root = new Node3D();
    var body = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    body.Mesh = new CylinderMesh { TopRadius = TracerRadius, BottomRadius = TracerRadius, Height = TracerBodyLength, RadialSegments = TracerRadialSegments };
    body.MaterialOverride = TracerCoreMat;
    body.RotationDegrees = new Vector3(90f, 0f, 0f); // cylinder Y axis -> Z
    root.AddChild(body);
    var tip = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    tip.Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = TracerRadius, Height = TracerTipLength, RadialSegments = TracerRadialSegments };
    tip.MaterialOverride = TracerCoreMat;
    tip.RotationDegrees = new Vector3(-90f, 0f, 0f); // point toward -Z (rocket tip pattern)
    tip.Position = new Vector3(0f, 0f, TracerTipOffsetZ);
    root.AddChild(tip);
    var glow = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    glow.Mesh = new SphereMesh { Radius = TracerGlowRadius, Height = TracerGlowRadius * 2f, RadialSegments = TracerRadialSegments, Rings = TracerGlowRings };
    glow.MaterialOverride = TracerGlowMat;
    glow.Scale = new Vector3(1f, 1f, TracerGlowStretch);
    root.AddChild(glow);
    return root;
  }

  // Rocket: dark gunmetal cylinder body + orange tip cone, nose toward -Z.
  // Thin tail fins (owner, 2026-12-10): four flat fins in a cross
  // around the tail, so the rocket reads as a missile instead
  // of a plain tube. Fins stay bright gray while the body is dark.
  public static Node3D MakeRocket()
  {
    RocketBodyMat ??= new StandardMaterial3D { AlbedoColor = RocketBodyColor, Roughness = RocketBodyRoughness };
    RocketFinMat ??= new StandardMaterial3D { AlbedoColor = RocketFinColor, Roughness = RocketBodyRoughness };
    RocketTipMat ??= Unshaded(RocketTipColor);
    var root = new Node3D();
    var body = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    body.Mesh = new CylinderMesh { TopRadius = RocketRadius, BottomRadius = RocketRadius, Height = RocketBodyLength };
    body.MaterialOverride = RocketBodyMat;
    body.RotationDegrees = new Vector3(90f, 0f, 0f); // cylinder Y axis -> Z
    var tip = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    tip.Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = RocketRadius, Height = RocketTipLength };
    tip.MaterialOverride = RocketTipMat;
    tip.RotationDegrees = new Vector3(-90f, 0f, 0f);
    tip.Position = new Vector3(0f, 0f, RocketTipOffsetZ);
    root.AddChild(body);
    root.AddChild(tip);
    float finOut = RocketRadius + RocketFinSpan * 0.5f;
    var finX = new Vector3(RocketFinSpan, RocketFinThickness, RocketFinChord);
    var finY = new Vector3(RocketFinThickness, RocketFinSpan, RocketFinChord);
    foreach (var (pos, size) in new[]
        {
            (new Vector3(finOut, 0f, RocketFinOffsetZ), finX),
            (new Vector3(-finOut, 0f, RocketFinOffsetZ), finX),
            (new Vector3(0f, finOut, RocketFinOffsetZ), finY),
            (new Vector3(0f, -finOut, RocketFinOffsetZ), finY)
        })
    {
      var fin = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
      fin.Mesh = new BoxMesh { Size = size };
      fin.MaterialOverride = RocketFinMat;
      fin.Position = pos;
      root.AddChild(fin);
    }
    return root;
  }

  // Rocket trail puff: tiny translucent box with its OWN material so
  // the owner can fade each puff independently.
  public static MeshInstance3D MakeTrailPuff(Vector3 pos)
  {
    var mi = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    mi.Mesh = new BoxMesh { Size = new Vector3(TrailPuffSize, TrailPuffSize, TrailPuffSize) };
    mi.MaterialOverride = Unshaded(TrailPuffColor, alpha: true);
    mi.GlobalTransform = new Transform3D(Basis.Identity, pos);
    return mi;
  }
}
