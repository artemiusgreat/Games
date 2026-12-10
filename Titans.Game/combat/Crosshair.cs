using Godot;

namespace Titans;

// Center-screen reticle for the duel scene (drawn, no textures),
// a circular scope-style reticle in cyan (owner, 2026-12-10):
// a thin outer ring with rim ticks, two thick glowing arcs
// (upper-left and lower-right), thin inner arcs top and
// bottom, and a small centre cross. The hitmarker X flashes
// on a registered hit, as before. The reticle never wanders:
// there is no sway offset (the head-loss "sensor sway" was
// removed at the owner's word, 2026-11-15).
//
// Look-and-feel lives in res://theme.ini (GameTheme.Reticle),
// not here - colours, radii, widths, arc spans and tick
// sizes are all theme values with fallbacks equal to the
// values below. Only the draw quality (arc point counts)
// and the hitmarker fade time stay class-local.
public partial class Crosshair : Control
{
  // Draw quality: points per arc/ring (smooth at these radii).
  private const int RingPointCount = 96;
  private const int ArcPointCount = 64;
  // The dark pass under the outer ring stands this far proud
  // of it, so the cyan reads against bright sky and terrain.
  private const float OutlineExtra = 3f;
  // Rim ticks at the cardinals (N, E, S, W) run this much
  // longer than the rest.
  private const float CardinalTickScale = 1.5f;
  // Hitmarker fade: Hitmark 1 -> 0 over this long (timing,
  // not a look value, so it stays here).
  private const float HitmarkFadeSeconds = 0.22f;

  // ReticlePos sentinel: a coordinate this far off-screen
  // means "unset" (fall back to screen center).
  private const float UnsetCoord = -999f;
  private const float UnsetCutoff = -100f;

  public float Hitmark { get; set; }
  // Screen position of the reticle. Since round 27 (center-
  // crosshair aiming, the owner's pick) the duel sets this to the
  // viewport center every frame.
  public Vector2 ReticlePos { get; set; }
  // The centre the reticle was last drawn at (harness audit:
  // the breakable suite asserts it never leaves screen centre).
  public Vector2 LastCentre { get; set; }

  public Crosshair()
  {
    this.ReticlePos = new Vector2(UnsetCoord, UnsetCoord);
    this.LastCentre = new Vector2(UnsetCoord, UnsetCoord);
  }

  public override void _Ready()
  {
    this.MouseFilter = MouseFilterEnum.Ignore;
  }

  public override void _Process(double delta)
  {
    if (this.Hitmark > 0f)
    {
      this.Hitmark = Mathf.Max(this.Hitmark - (float)delta / HitmarkFadeSeconds, 0f);
    }
    // Redraw every frame: the first _Draw can run before layout
    // gives this control its size, and a reticle drawn once at a
    // zero size would otherwise sit in the corner forever.
    this.QueueRedraw();
  }

  // One arc from a centre angle and a span, both in degrees.
  // Godot arc angles are radians from +X, clockwise (Y down):
  // 0 is right, 90 is down, 180 is left, 270 is up.
  private void DrawArcDeg(Vector2 c, float radius, float centerDeg, float spanDeg, Color colr, float wdt, int points)
  {
    float start = Mathf.DegToRad(centerDeg - spanDeg * 0.5f);
    float end = Mathf.DegToRad(centerDeg + spanDeg * 0.5f);
    this.DrawArc(c, radius, start, end, points, colr, wdt, true);
  }

  private void DrawOuterRing(Vector2 c)
  {
    float r = GameTheme.Reticle.OuterRadius;
    float w = GameTheme.Reticle.OuterWidth;
    this.DrawArc(c, r, 0f, Mathf.Tau, RingPointCount, GameTheme.Reticle.Outline, w + OutlineExtra, true);
    this.DrawArc(c, r, 0f, Mathf.Tau, RingPointCount, GameTheme.Reticle.Cyan, w, true);
    // Rim ticks straddling the ring, longer at the cardinals.
    float tickLen = GameTheme.Reticle.TickLength;
    float tickW = GameTheme.Reticle.TickWidth;
    int step = GameTheme.Reticle.TickStepDeg;
    for (int deg = 0; deg < 360; deg += step)
    {
      float a = Mathf.DegToRad(deg);
      var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
      float len = deg % 90 == 0 ? tickLen * CardinalTickScale : tickLen;
      this.DrawLine(c + dir * (r - len * 0.5f), c + dir * (r + len * 0.5f), GameTheme.Reticle.Cyan, tickW, true);
    }
  }

  private void DrawThickArcs(Vector2 c)
  {
    float r = GameTheme.Reticle.ArcRadius;
    float span = GameTheme.Reticle.ArcSpanDeg;
    foreach (float center in new[] { (float)GameTheme.Reticle.Arc1CenterDeg, (float)GameTheme.Reticle.Arc2CenterDeg })
    {
      // Glow first (wide, faint), then the bright core.
      this.DrawArcDeg(c, r, center, span, GameTheme.Reticle.ArcGlow, GameTheme.Reticle.ArcGlowWidth, ArcPointCount);
      this.DrawArcDeg(c, r, center, span, GameTheme.Reticle.ArcCore, GameTheme.Reticle.ArcWidth, ArcPointCount);
    }
  }

  private void DrawInnerArcs(Vector2 c)
  {
    float r = GameTheme.Reticle.InnerRadius;
    float span = GameTheme.Reticle.InnerArcSpanDeg;
    float w = GameTheme.Reticle.InnerWidth;
    // Top (up, 270) and bottom (down, 90).
    this.DrawArcDeg(c, r, 270f, span, GameTheme.Reticle.Cyan, w, ArcPointCount);
    this.DrawArcDeg(c, r, 90f, span, GameTheme.Reticle.Cyan, w, ArcPointCount);
  }

  private void DrawCentreCross(Vector2 c)
  {
    float half = GameTheme.Reticle.CentreHalf;
    float w = GameTheme.Reticle.CentreWidth;
    var colr = GameTheme.Reticle.Centre;
    this.DrawLine(c + new Vector2(-half, 0f), c + new Vector2(half, 0f), colr, w, true);
    this.DrawLine(c + new Vector2(0f, -half), c + new Vector2(0f, half), colr, w, true);
  }

  private void DrawHitmark(Vector2 c)
  {
    var hm = new Color(GameTheme.Reticle.Hitmark, this.Hitmark);
    float outer = GameTheme.Reticle.HitmarkOuter;
    float inner = GameTheme.Reticle.HitmarkInner;
    float w = GameTheme.Reticle.HitmarkWidth;
    this.DrawLine(c + new Vector2(-outer, -outer), c + new Vector2(-inner, -inner), hm, w);
    this.DrawLine(c + new Vector2(outer, -outer), c + new Vector2(inner, -inner), hm, w);
    this.DrawLine(c + new Vector2(-outer, outer), c + new Vector2(-inner, inner), hm, w);
    this.DrawLine(c + new Vector2(outer, outer), c + new Vector2(inner, inner), hm, w);
  }

  public override void _Draw()
  {
    var c = this.ReticlePos.X > UnsetCutoff ? this.ReticlePos : this.GetViewportRect().Size * 0.5f;
    this.LastCentre = c;
    this.DrawOuterRing(c);
    this.DrawThickArcs(c);
    this.DrawInnerArcs(c);
    this.DrawCentreCross(c);
    if (this.Hitmark > 0f)
    {
      this.DrawHitmark(c);
    }
  }
}
