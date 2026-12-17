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
    if (this.Vel.LengthSquared() > GameTheme.Weapons.OrientMinSpeedSq)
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


  // FX recipe values (owner's rules: named, exact values).

  private static StandardMaterial3D TracerCoreMat;
  private static StandardMaterial3D TracerGlowMat;
  private static StandardMaterial3D RocketBodyMat;
  private static StandardMaterial3D RocketFinMat;
  private static StandardMaterial3D RocketTipMat;
  private static Shader BeamShader; // shared by every beam material; built once, never mutated

  // Beam shader (owner, 2026-12-11: "Lasers still look
  // like flat tape primarily because of sharp edges along
  // the ray"). The old beam was a thin BOX wearing a
  // radial-Gaussian texture, but a BoxMesh face's UVs are
  // an atlas sub-rectangle, not the full texture - the
  // Gaussian was never centred on a face, so alpha ramped
  // across the beam and stood near full at one silhouette
  // edge, then stepped to nothing: the tape edge, measured
  // on a capture as a 19 -> 146 ramp ending in a one-pixel
  // cliff. The beam is now one strip turned to face the
  // camera around its own axis (there is one viewer; the
  // strip is oriented at spawn and lives 0.1 s), whose
  // alpha is a bell across its width: full at the
  // centreline, exactly zero at both edges, whatever
  // angle the beam runs at - no edge can exist. A
  // fresnel cylinder was measured and rejected: beams run
  // roughly along the view axis, where a cylinder's
  // facing factor collapses and the beam goes faint. The
  // ends fade over one beam width so the strip rim never
  // shows at the muzzle or the hit point.
  private static Shader GetBeamShader()
  {
    BeamShader ??= new Shader
    {
      Code = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;
uniform vec4 beam_color : source_color;
uniform float edge_power = 1.5;
uniform float half_width = 0.125;
uniform float half_length = 1.0;
uniform float end_fade = 0.25;
varying vec2 local;
void vertex() { local = VERTEX.xy; }
void fragment() {
  float q = clamp(local.x / half_width, -1.0, 1.0);
  float across = pow(max(1.0 - q * q, 0.0), edge_power);
  float ends = smoothstep(half_length, half_length - end_fade, abs(local.y));
  ALBEDO = beam_color.rgb;
  ALPHA = beam_color.a * across * ends;
}
"
    };
    return BeamShader;
  }

  // Laser beam: a camera-facing strip stretched from a
  // to b, soft-edged by the beam shader above. Own
  // material instance so each beam carries its colour
  // and size.
  public static MeshInstance3D MakeBeam(Vector3 a, Vector3 b, Color col, float width, Vector3 cameraPos)
  {
    var mi = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    float len = Mathf.Max(a.DistanceTo(b), GameTheme.Weapons.BeamMinLength);
    mi.Mesh = new QuadMesh { Size = new Vector2(width, len) };
    var mat = new ShaderMaterial { Shader = GetBeamShader() };
    mat.SetShaderParameter("beam_color", col);
    mat.SetShaderParameter("edge_power", GameTheme.Weapons.BeamEdgePower);
    mat.SetShaderParameter("half_width", width * 0.5f);
    mat.SetShaderParameter("half_length", len * 0.5f);
    mat.SetShaderParameter("end_fade", width);
    mi.MaterialOverride = mat;
    OrientBeam(mi, a, b, width, cameraPos);
    return mi;
  }

  // Re-aim a live beam strip from a to b: the start
  // follows the firing muzzle while the beam lives, the
  // end stays on the hit point (owner, 2026-12-17).
  public static void OrientBeam(MeshInstance3D mi, Vector3 a, Vector3 b, float width, Vector3 cameraPos)
  {
    float len = Mathf.Max(a.DistanceTo(b), GameTheme.Weapons.BeamMinLength);
    if (mi.Mesh is QuadMesh quad)
    {
      quad.Size = new Vector2(width, len);
    }
    if (mi.MaterialOverride is ShaderMaterial mat)
    {
      mat.SetShaderParameter("half_length", len * 0.5f);
    }
    var dir = (b - a).Normalized();
    var mid = (a + b) * 0.5f;
    var side = dir.Cross((cameraPos - mid).Normalized());
    if (side.LengthSquared() < GameTheme.Weapons.BeamAxisEpsilon)
    {
      side = Vector3.Up.Cross(dir);
    }

    side = side.Normalized();
    var basis = new Basis(side, dir, side.Cross(dir));
    mi.GlobalTransform = new Transform3D(basis, mid);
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
      AlbedoColor = GameTheme.Weapons.TracerCoreColor,
      Metallic = GameTheme.Weapons.TracerMetallic,
      Roughness = GameTheme.Weapons.TracerRoughness,
      EmissionEnabled = true,
      Emission = GameTheme.Weapons.TracerEmissionColor,
      EmissionEnergyMultiplier = GameTheme.Weapons.TracerEmissionEnergy
    };
    TracerGlowMat ??= Unshaded(GameTheme.Weapons.TracerGlowColor, alpha: true);
    var root = new Node3D();
    var body = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    body.Mesh = new CylinderMesh
    {
      TopRadius = GameTheme.Weapons.TracerRadius,
      BottomRadius = GameTheme.Weapons.TracerRadius,
      Height =
      GameTheme.Weapons.TracerBodyLength,
      RadialSegments = GameTheme.Weapons.TracerRadialSegments
    };
    body.MaterialOverride = TracerCoreMat;
    body.RotationDegrees = new Vector3(90f, 0f, 0f); // cylinder Y axis -> Z
    root.AddChild(body);
    var tip = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    tip.Mesh = new CylinderMesh
    {
      TopRadius = 0f,
      BottomRadius = GameTheme.Weapons.TracerRadius,
      Height = GameTheme.Weapons.TracerTipLength,
      RadialSegments = GameTheme.Weapons.TracerRadialSegments
    };
    tip.MaterialOverride = TracerCoreMat;
    tip.RotationDegrees = new Vector3(-90f, 0f, 0f); // point toward -Z (rocket tip pattern)
    tip.Position = new Vector3(0f, 0f, GameTheme.Weapons.TracerTipOffsetZ);
    root.AddChild(tip);
    var glow = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    glow.Mesh = new SphereMesh
    {
      Radius = GameTheme.Weapons.TracerGlowRadius,
      Height = GameTheme.Weapons.TracerGlowRadius * 2f,
      RadialSegments =
      GameTheme.Weapons.TracerRadialSegments,
      Rings = GameTheme.Weapons.TracerGlowRings
    };
    glow.MaterialOverride = TracerGlowMat;
    glow.Scale = new Vector3(1f, 1f, GameTheme.Weapons.TracerGlowStretch);
    root.AddChild(glow);
    return root;
  }

  // Rocket: dark gunmetal cylinder body + orange tip cone, nose toward -Z.
  // Thin tail fins (owner, 2026-12-10): four flat fins in a cross
  // around the tail, so the rocket reads as a missile instead
  // of a plain tube. Fins stay bright gray while the body is dark.
  public static Node3D MakeRocket()
  {
    RocketBodyMat ??= new StandardMaterial3D { AlbedoColor = GameTheme.Weapons.RocketBodyColor, Roughness = GameTheme.Weapons.RocketBodyRoughness };
    RocketFinMat ??= new StandardMaterial3D { AlbedoColor = GameTheme.Weapons.RocketFinColor, Roughness = GameTheme.Weapons.RocketBodyRoughness };
    RocketTipMat ??= Unshaded(GameTheme.Weapons.RocketTipColor);
    var root = new Node3D();
    var body = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    body.Mesh = new CylinderMesh
    {
      TopRadius = GameTheme.Weapons.RocketRadius,
      BottomRadius = GameTheme.Weapons.RocketRadius,
      Height =
      GameTheme.Weapons.RocketBodyLength
    };
    body.MaterialOverride = RocketBodyMat;
    body.RotationDegrees = new Vector3(90f, 0f, 0f); // cylinder Y axis -> Z
    var tip = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    tip.Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = GameTheme.Weapons.RocketRadius, Height = GameTheme.Weapons.RocketTipLength };
    tip.MaterialOverride = RocketTipMat;
    tip.RotationDegrees = new Vector3(-90f, 0f, 0f);
    tip.Position = new Vector3(0f, 0f, GameTheme.Weapons.RocketTipOffsetZ);
    root.AddChild(body);
    root.AddChild(tip);
    float finOut = GameTheme.Weapons.RocketRadius + GameTheme.Weapons.RocketFinSpan * 0.5f;
    var finX = new Vector3(GameTheme.Weapons.RocketFinSpan, GameTheme.Weapons.RocketFinThickness, GameTheme.Weapons.RocketFinChord);
    var finY = new Vector3(GameTheme.Weapons.RocketFinThickness, GameTheme.Weapons.RocketFinSpan, GameTheme.Weapons.RocketFinChord);
    foreach (var (pos, size) in new[]
        {
            (new Vector3(finOut, 0f, GameTheme.Weapons.RocketFinOffsetZ), finX),
            (new Vector3(-finOut, 0f, GameTheme.Weapons.RocketFinOffsetZ), finX),
            (new Vector3(0f, finOut, GameTheme.Weapons.RocketFinOffsetZ), finY),
            (new Vector3(0f, -finOut, GameTheme.Weapons.RocketFinOffsetZ), finY)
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
    mi.Mesh = new BoxMesh { Size = new Vector3(GameTheme.Weapons.TrailPuffSize, GameTheme.Weapons.TrailPuffSize, GameTheme.Weapons.TrailPuffSize) };
    mi.MaterialOverride = Unshaded(GameTheme.Weapons.TrailPuffColor, alpha: true);
    mi.GlobalTransform = new Transform3D(Basis.Identity, pos);
    return mi;
  }
}
