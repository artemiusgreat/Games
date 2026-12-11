// Winter dressing (owner, 2026-11-23): on snow worlds,
// walking leaves footprints in the snow and snow falls
// from the sky. Both effects gate on WorldConfig.SnowGround
// and stay completely inert elsewhere.
using Godot;
using System;
using System.Collections.Generic;

namespace Titans;

public partial class Titans
{
  // ---- Footprints ----
  // A ring pool of soft dark prints stamped at each foot
  // plant (the walker counts plants in Steps, the same
  // signal the stomp sounds poll). Prints live ~75 s and
  // fade over the last 20 s. Only plants within 500u of the
  // player stamp - prints are a near-field detail.
  // Snowfall particle recipe (the falling-snow box).
  private static readonly Vector2 PrintPlaneSize = new(1.8f, 2.7f);
  // Footprint stamp canvas and shape recipe (owner,
  // 2026-11-27): the toe/arch/heel rounded-rect shapes in
  // UV space (centre, half-size, corner radius), the
  // arch's lighter contact, the soft rim, and the toe's
  // tread grooves.
  private static readonly Vector2 PrintToeCenter = new(0.5f, 0.30f);
  private static readonly Vector2 PrintToeHalfSize = new(0.31f, 0.235f);
  private static readonly Vector2 PrintArchCenter = new(0.5f, 0.545f);
  private static readonly Vector2 PrintArchHalfSize = new(0.155f, 0.075f);
  private static readonly Vector2 PrintHeelCenter = new(0.5f, 0.775f);
  private static readonly Vector2 PrintHeelHalfSize = new(0.235f, 0.155f);
  // Snowflake recipe (owner, 2026-11-27): arm length and
  // width with their jitter ranges, the branch geometry,
  // the broken arm's gap, the melt specks, and the alpha
  // construction. The LCG constants in FlakeTexture stay
  // inline - they ARE the generator algorithm.
  private MeshInstance3D[] Prints;
  private StandardMaterial3D[] PrintMats;
  private float[] PrintAge;
  private int PrintHead;
  private readonly Dictionary<RiderWalker, int> PrintStepsSeen = new();
  private float SnowClock;

  // ---- Falling snow ----
  private GpuParticles3D Snowfall;

  // Signed-distance rounded rect (p, centre, half-size,
  // corner radius) for the stamp shapes below.
  private static float RRect(Vector2 p, Vector2 c, Vector2 h, float r)
  {
    var q = new Vector2(Mathf.Abs(p.X - c.X), Mathf.Abs(p.Y - c.Y)) - (h - new Vector2(r, r));
    float ax = Mathf.Max(q.X, 0f), ay = Mathf.Max(q.Y, 0f);
    return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(q.X, q.Y), 0f) - r;
  }

  private static ImageTexture PrintTexture()
  {
    // Abstract mech-foot stamp (owner, 2026-11-23: the
    // plain oval read as a smudge and clipped on slopes):
    // a wide toe pad with two tread grooves, a narrow
    // arch, and a heel block - one stylised shape that
    // suits every chassis's foot. Canvas top (v=0) is the
    // toe: the print basis puts v=0 toward the foot's
    // forward. Alpha comes from the shapes' signed
    // distance, so the rim is soft and a corner sunk into
    // a slope fades instead of slicing the shape.
    var img = Image.CreateEmpty(GameTheme.World.PrintTextureWidth, GameTheme.World.PrintTextureHeight, false, Image.Format.Rgba8);
    for (int y = 0; y < GameTheme.World.PrintTextureHeight; y++)
    {
      for (int x = 0; x < GameTheme.World.PrintTextureWidth; x++)
      {
        var p = new Vector2((x + 0.5f) / GameTheme.World.PrintTextureWidth, (y + 0.5f) / GameTheme.World.PrintTextureHeight);
        float dToe = RRect(p, PrintToeCenter, PrintToeHalfSize, GameTheme.World.PrintToeRadius);
        float dArch = RRect(p, PrintArchCenter, PrintArchHalfSize, GameTheme.World.PrintArchRadius);
        float dHeel = RRect(p, PrintHeelCenter, PrintHeelHalfSize, GameTheme.World.PrintHeelRadius);
        float d = Mathf.Min(Mathf.Min(dToe, dHeel), dArch + GameTheme.World.PrintArchLighten); // arch sits lighter (less contact)
        float a = Mathf.Clamp(0.5f - d / GameTheme.World.PrintEdgeSoftness, 0f, 1f);
        a = a * a * (3f - 2f * a);
        // Tread grooves across the toe pad.
        if (dToe < GameTheme.World.PrintGrooveInset)
        {
          float g1 = Mathf.Abs(p.Y - GameTheme.World.PrintGrooveY1), g2 = Mathf.Abs(p.Y - GameTheme.World.PrintGrooveY2);
          if (Mathf.Min(g1, g2) < GameTheme.World.PrintGrooveHalfWidth)
          {
            a *= GameTheme.World.PrintGrooveDim;
          }
        }
        img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  private void InitSnowFx()
  {
    var tex = PrintTexture();
    this.Prints = new MeshInstance3D[GameTheme.World.PrintPool];
    this.PrintMats = new StandardMaterial3D[GameTheme.World.PrintPool];
    this.PrintAge = new float[GameTheme.World.PrintPool];
    var mesh = new PlaneMesh { Size = PrintPlaneSize };
    for (int i = 0; i < GameTheme.World.PrintPool; i++)
    {
      var mat = new StandardMaterial3D
      {
        AlbedoTexture = tex,
        // Shaded, a compressed-snow blue-grey darker
        // than the field: the unshaded pale oval read
        // as a blob pasted ON the snow (owner,
        // 2026-11-23); a depression reads darker and
        // takes the scene's light.
        AlbedoColor = GameTheme.World.PrintColor,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        NoDepthTest = false,
      };
      this.PrintMats[i] = mat;
      this.PrintAge[i] = GameTheme.World.PrintLife + 1f;
      this.Prints[i] = new MeshInstance3D
      {
        Mesh = mesh,
        MaterialOverride = mat,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Visible = false,
      };
      this.AddChild(this.Prints[i]);
    }

    // Falling snow: a world-space particle box that
    // follows the camera, so the fall reads everywhere
    // the player looks without snowing inside the lab.
    var pm = new ParticleProcessMaterial
    {
      EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
      EmissionBoxExtents = new Vector3(GameTheme.World.SnowEmissionHalfWidth, GameTheme.World.SnowEmissionHalfHeight, GameTheme.World.SnowEmissionHalfWidth),
      Direction = new Vector3(GameTheme.World.SnowDriftX, -1f, GameTheme.World.SnowDriftZ),
      Spread = GameTheme.World.SnowSpreadDeg,
      InitialVelocityMin = GameTheme.World.SnowFallSpeedMin,
      InitialVelocityMax = GameTheme.World.SnowFallSpeedMax,
      Gravity = new Vector3(0f, GameTheme.World.SnowGravityY, 0f),
      ScaleMin = GameTheme.World.SnowFlakeScaleMin,
      ScaleMax = GameTheme.World.SnowFlakeScaleMax,
    };
    var flake = new QuadMesh
    {
      Size = new Vector2(GameTheme.World.FlakeQuadSize, GameTheme.World.FlakeQuadSize),
      Material = new StandardMaterial3D
      {
        AlbedoTexture = FlakeTexture(),
        AlbedoColor = GameTheme.World.FlakeColor,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
      },
    };
    this.Snowfall = new GpuParticles3D
    {
      Amount = GameTheme.World.SnowAmount,
      Lifetime = GameTheme.World.SnowLifetime,
      LocalCoords = false,
      ProcessMaterial = pm,
      DrawPass1 = flake,
      VisibilityAabb = new Aabb(-GameTheme.World.SnowVisHalfExtent, -GameTheme.World.SnowVisBelow, -GameTheme.World.SnowVisHalfExtent,
        GameTheme.World.SnowVisHalfExtent * 2f, GameTheme.World.SnowVisBelow * 2f, GameTheme.World.SnowVisHalfExtent * 2f),
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };
    this.AddChild(this.Snowfall);
  }

  private void StampPrint(RiderWalker w)
  {
    Vector3 pos = w.LastPlantPos;
    if (this.Player != null && pos.DistanceTo(this.Player.RootPos) > GameTheme.World.PrintStampRange)
    {
      return;
    }
    // Terrain normal from the height gradient.
    float e = GameTheme.World.PrintGradientStep;
    float hx = Main.HeightAt(pos.X + e, pos.Z) - Main.HeightAt(pos.X - e, pos.Z);
    float hz = Main.HeightAt(pos.X, pos.Z + e) - Main.HeightAt(pos.X, pos.Z - e);
    var n = new Vector3(-hx / (2f * e), 1f, -hz / (2f * e)).Normalized();
    var fwd = -w.LastPlantBasis.Z;
    fwd = (fwd - n * fwd.Dot(n)).Normalized();
    if (fwd.LengthSquared() < GameTheme.World.MinPrintForwardSq)
    {
      return; // foot pointing straight down - no sane print
    }

    var xAxis = n.Cross(-fwd).Normalized();
    var zAxis = xAxis.Cross(n).Normalized();
    var basis = new Basis(xAxis, n, zAxis);
    int i = this.PrintHead;
    this.PrintHead = (this.PrintHead + 1) % GameTheme.World.PrintPool;
    this.PrintAge[i] = 0f;
    this.Prints[i].GlobalTransform = new Transform3D(basis, pos + n * GameTheme.World.PrintLift); // 0.05 clipped corners into slopes (owner, 2026-11-23)
    this.Prints[i].Visible = true;
  }

  // Per-frame snow update, beside StepSounds.
  private void StepSnowFx(float dt)
  {
    if (!WorldConfig.SnowGround)
    {
      return;
    }

    if (this.Prints == null)
    {
      this.InitSnowFx();
    }

    this.SnowClock += dt;

    foreach (var w in this.SfxWalkers())
    {
      if (w == null || !w.IsReady || this.IsDead(w))
      {
        continue;
      }

      if (!this.PrintStepsSeen.TryGetValue(w, out int seen)) { this.PrintStepsSeen[w] = w.Steps; continue; }
      if (w.Steps == seen)
      {
        continue;
      }

      this.PrintStepsSeen[w] = w.Steps;
      this.StampPrint(w);
    }

    for (int i = 0; i < GameTheme.World.PrintPool; i++)
    {
      if (this.PrintAge[i] > GameTheme.World.PrintLife) { if (this.Prints[i].Visible) { this.Prints[i].Visible = false; } continue; }
      this.PrintAge[i] += dt;
      float fade = Mathf.Clamp((GameTheme.World.PrintLife - this.PrintAge[i]) / GameTheme.World.PrintFadeSeconds, 0f, 1f);
      var c = this.PrintMats[i].AlbedoColor;
      c.A = GameTheme.World.PrintMaxAlpha * fade;
      this.PrintMats[i].AlbedoColor = c;
    }

    if (this.Snowfall != null)
    {
      this.Snowfall.Emitting = !this.LabOpen;
      if (this.Cam != null)
      {
        this.Snowfall.GlobalPosition = this.Cam.GlobalPosition + Vector3.Up * GameTheme.World.SnowfallFollowHeight;
      }
    }
  }
  // A six-armed dendrite snowflake, drawn as a distance
  // field like the footprint stamp: 6 arms, two branch
  // pairs per arm at ~55 degrees, thickness tapering
  // toward every tip, a small centre knot. Semi-
  // transparent by construction (peak alpha ~0.30, soft
  // edges). The old draw pass was a tiny sphere, which
  // rendered as a plain grey disc (owner, 2026-11-23:
  // "just a plain circle with no shape"). Third pass the
  // same day: smaller and fainter still - at 0.11u across
  // and a third of the alpha, a flake is a drifting speck
  // whose shape cannot be made out, as it should be.
  private static ImageTexture FlakeTexture()
  {
    const int S = 96;
    var img = Image.CreateEmpty(S, S, false, Image.Format.Rgba8);
    var segs = new List<(Vector2 A, Vector2 B, float T0, float T1)>();
    // Owner (2026-11-23, second pass): the perfect sixfold
    // dendrite read as a printed icon - too regular to be
    // weather. A real flake is ALMOST regular: arms of
    // uneven length, branch pairs that come and go, one arm
    // broken by a melted gap, specks that came off it. All
    // jitter comes from a fixed-seed LCG, so it is the same
    // imperfect flake every run. Peak alpha 0.55 (was 0.92):
    // more transparent, per the same note.
    uint rng = 20261123u;
    float Rand() { rng = rng * 1664525u + 1013904223u; return (rng >> 8) / 16777216f; }
    int[] pairs = { 2, 1, 2, 0, 2, 1 };
    for (int k = 0; k < 6; k++)
    {
      float a = k * Mathf.Pi / 3f + (Rand() - 0.5f) * GameTheme.World.FlakeArmAngleJitter;
      var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
      var side = new Vector2(-dir.Y, dir.X);
      float len = GameTheme.World.FlakeArmLength * (GameTheme.World.FlakeArmLengthMin + GameTheme.World.FlakeArmLengthRange * Rand());
      float w0 = GameTheme.World.FlakeArmBaseWidth * (GameTheme.World.FlakeArmWidthMin + GameTheme.World.FlakeArmWidthRange * Rand());
      if (k == 3)
      {
        // the broken arm: a melted gap mid-shaft
        segs.Add((Vector2.Zero, dir * (len * GameTheme.World.FlakeBrokenGapStart), w0, w0 * GameTheme.World.FlakeBrokenTaperStart));
        segs.Add((dir * (len * GameTheme.World.FlakeBrokenGapEnd), dir * len, w0 * GameTheme.World.FlakeBrokenTaperEnd, GameTheme.World.FlakeBrokenTipWidth));
      }
      else
      {
        segs.Add((Vector2.Zero, dir * len, w0, GameTheme.World.FlakeArmTipWidth));
      }

      for (int b = 0; b < pairs[k]; b++)
      {
        float t = pairs[k] == 1 ? GameTheme.World.FlakeBranchT + (Rand() - 0.5f) * GameTheme.World.FlakeBranchTJitter
                                : GameTheme.World.FlakeBranchTStart + GameTheme.World.FlakeBranchTStep * b
                                  + (Rand() - 0.5f) * GameTheme.World.FlakeBranchTJitter2;
        var bas = dir * (len * t);
        float bl = len * (1f - t) * (GameTheme.World.FlakeBranchLengthGain + GameTheme.World.FlakeBranchLengthRange * Rand()) / GameTheme.World.FlakeArmLength;
        foreach (float sgn in new[] { -1f, 1f })
        {
          float ba = GameTheme.World.FlakeBranchAngle + (Rand() - 0.5f) * GameTheme.World.FlakeBranchAngleJitter;
          var bd = (dir * Mathf.Cos(ba) + side * (sgn * Mathf.Sin(ba))).Normalized();
          float l2 = (k == 1 && b == 0 && sgn > 0f) ? bl * GameTheme.World.FlakeSnappedBranchFactor : bl; // one snapped branch
          segs.Add((bas, bas + bd * l2, GameTheme.World.FlakeBranchBaseWidth, GameTheme.World.FlakeBranchTipWidth));
        }
      }
    }
    // melt specks drifting off the flake
    for (int i = 0; i < GameTheme.World.FlakeSpeckCount; i++)
    {
      float a = Rand() * Mathf.Tau, d = GameTheme.World.FlakeArmLength * (0.5f + 0.5f * Rand());
      var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
      float r = GameTheme.World.FlakeSpeckRadiusMin + GameTheme.World.FlakeSpeckRadiusRange * Rand();
      segs.Add((c, c, r, r));
    }
    for (int y = 0; y < S; y++)
    {
      for (int x = 0; x < S; x++)
      {
        var p = new Vector2((x + 0.5f) / S * 2f - 1f, (y + 0.5f) / S * 2f - 1f);
        float best = 1e9f, thick = 0.01f;
        foreach (var (A, B, T0, T1) in segs)
        {
          var ab = B - A;
          float ls = ab.LengthSquared();
          float t = ls > 1e-6f ? Mathf.Clamp((p - A).Dot(ab) / ls, 0f, 1f) : 0f;
          float d = (p - (A + ab * t)).Length();
          if (d < best) { best = d; thick = Mathf.Lerp(T0, T1, t); }
        }
        float core = Mathf.Clamp(1f - p.Length() / GameTheme.World.FlakeCoreRadius, 0f, 1f);
        float alpha = Mathf.Clamp((thick - best) / (thick * GameTheme.World.FlakeEdgeSoftness), 0f, 1f) * GameTheme.World.FlakePeakAlpha;
        alpha = Mathf.Max(alpha, core * GameTheme.World.FlakeCoreAlpha);
        img.SetPixel(x, y, new Color(GameTheme.World.FlakeTint, alpha));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

}
