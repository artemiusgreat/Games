using Godot;

namespace Titans;

// Center-screen reticle for the duel scene (drawn, no
// textures), rebuilt to the owner's reference image
// (2026-12-11): a small solid-white centre cross with a
// tiny box at the middle, four inner arcs centred on
// the diagonals, a ring of radial tick marks, and two
// outer bracket arcs left and right carrying scale
// ticks and a horizontal line pointing inward with a
// white tip. The surround lines are faint hairlines
// over a faint, slightly wider dark border pass, so the
// reticle reads on light snow and dark ground alike
// without shouting; the cross is solid white with its
// dark border, everything around it is the same style
// but semi-transparent cyan, and the ticks are sparse
// and float clear of the lines they decorate. The
// whole reticle
// is 100 px wide, less than a rider. The hitmarker X
// flashes on a registered hit, as before. The reticle
// never wanders: there is no sway offset (the head-loss
// "sensor sway" was removed at the owner's word,
// 2026-11-15).
//
// Look-and-feel lives in res://theme.ini
// (GameTheme.Reticle), not here - colours, radii,
// widths and tick steps are all theme values with
// fallbacks equal to the values in the file. Only the
// hitmarker fade time and arc smoothness stay
// class-local.
public partial class Crosshair : Control
{
  // Hitmarker fade: Hitmark 1 -> 0 over this long (timing,
  // not a look value, so it stays here).
  private const float HitmarkFadeSeconds = 0.22f;

  // ReticlePos sentinel: a coordinate this far off-screen
  // means "unset" (fall back to screen center).
  private const float UnsetCoord = -999f;
  private const float UnsetCutoff = -100f;

  // Arc smoothness: polyline points per arc (rendering
  // detail, not a look value).
  private const int InnerArcPoints = 24;
  private const int BracketArcPoints = 32;

  // The inner arcs centre on the diagonals, one per
  // quadrant; the brackets centre on the horizontal.
  private const float FullCircleDeg = 360f;
  private const float DiagonalDeg = 45f;
  private const float QuadrantDeg = 90f;
  private const int QuadrantCount = 4;
  private const float BracketRightDeg = 0f;
  private const float BracketLeftDeg = 180f;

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

  private static Vector2 Dir(float deg)
  {
    float rad = Mathf.DegToRad(deg);
    return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
  }

  private void DrawCentreCross(Vector2 c, Color colour, float width, bool antialiased)
  {
    float half = GameTheme.Reticle.CentreHalf;
    float box = GameTheme.Reticle.CentreBoxHalf;
    this.DrawLine(c + new Vector2(-half, 0f), c + new Vector2(half, 0f), colour, width, antialiased);
    this.DrawLine(c + new Vector2(0f, -half), c + new Vector2(0f, half), colour, width, antialiased);
    // Tiny box at the exact centre, drawn as four sides
    // so its border pass behaves like every other line.
    // The white pass is not antialiased: its arms are
    // axis-aligned, and a 1 px antialiased line never
    // reaches solid white at the centre pixel. The
    // border pass is antialiased so its extra quarter
    // pixel each side stays a faint shadow, not a slab.
    this.DrawLine(c + new Vector2(-box, -box), c + new Vector2(box, -box), colour, width, antialiased);
    this.DrawLine(c + new Vector2(box, -box), c + new Vector2(box, box), colour, width, antialiased);
    this.DrawLine(c + new Vector2(box, box), c + new Vector2(-box, box), colour, width, antialiased);
    this.DrawLine(c + new Vector2(-box, box), c + new Vector2(-box, -box), colour, width, antialiased);
  }

  private void DrawInnerArcs(Vector2 c, Color colour, float width)
  {
    float radius = GameTheme.Reticle.InnerArcRadius;
    float halfSpan = GameTheme.Reticle.InnerArcSpanDeg * 0.5f;
    for (int i = 0; i < QuadrantCount; i++)
    {
      float mid = DiagonalDeg + i * QuadrantDeg;
      this.DrawArc(c, radius, Mathf.DegToRad(mid - halfSpan), Mathf.DegToRad(mid + halfSpan),
        InnerArcPoints, colour, width, true);
    }
  }

  private void DrawTickRing(Vector2 c, Color colour, float width)
  {
    float inner = GameTheme.Reticle.TickInnerRadius;
    float outer = GameTheme.Reticle.TickOuterRadius;
    float step = GameTheme.Reticle.TickStepDeg;
    int count = Mathf.Max(1, Mathf.RoundToInt(FullCircleDeg / step));
    for (int i = 0; i < count; i++)
    {
      var dir = Dir(i * step);
      this.DrawLine(c + dir * inner, c + dir * outer, colour, width, true);
    }
  }

  private void DrawBracket(Vector2 c, float midDeg, Color colour, Color tipColour, float width)
  {
    float radius = GameTheme.Reticle.BracketRadius;
    float halfSpan = GameTheme.Reticle.BracketHalfSpanDeg;
    this.DrawArc(c, radius, Mathf.DegToRad(midDeg - halfSpan), Mathf.DegToRad(midDeg + halfSpan),
      BracketArcPoints, colour, width, true);
    // Scale ticks along the bracket, pointing outward
    // and floating clear of the arc by the tick gap.
    float tickGap = GameTheme.Reticle.BracketTickGap;
    float tickLen = GameTheme.Reticle.BracketTickLength;
    float step = GameTheme.Reticle.BracketTickStepDeg;
    int count = Mathf.Max(1, Mathf.RoundToInt(2f * halfSpan / step));
    for (int i = 0; i <= count; i++)
    {
      var dir = Dir(midDeg - halfSpan + i * step);
      this.DrawLine(c + dir * (radius + tickGap), c + dir * (radius + tickGap + tickLen), colour, width, true);
    }
    // Short dash inside the bracket at centre height,
    // then the line pointing inward with its white tip.
    var side = Dir(midDeg);
    float dashInner = GameTheme.Reticle.DashInnerRadius;
    float dashOuter = GameTheme.Reticle.DashOuterRadius;
    this.DrawLine(c + side * dashInner, c + side * dashOuter, colour, width, true);
    float lineInner = GameTheme.Reticle.LineInnerRadius;
    float tipOuter = GameTheme.Reticle.TipOuterRadius;
    this.DrawLine(c + side * tipOuter, c + side * radius, colour, width, true);
    this.DrawLine(c + side * lineInner, c + side * tipOuter, tipColour, width, true);
  }

  // The surround elements in one set of colours at one
  // line width: the border pass and the colour pass are
  // the same drawing, so the dark outline can never
  // drift from the lines it outlines. The centre cross
  // is drawn separately in _Draw: it is wider and solid
  // where the surroundings are hairline and faint.
  private void DrawSurround(Vector2 c, Color surroundColour, Color tipColour, float width)
  {
    this.DrawInnerArcs(c, surroundColour, width);
    this.DrawTickRing(c, surroundColour, width);
    this.DrawBracket(c, BracketRightDeg, surroundColour, tipColour, width);
    this.DrawBracket(c, BracketLeftDeg, surroundColour, tipColour, width);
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
    float lineWidth = GameTheme.Reticle.LineWidth;
    float centreWidth = GameTheme.Reticle.CentreWidth;
    var border = GameTheme.Reticle.Border;
    float borderExtra = 2f * GameTheme.Reticle.BorderWidth;
    // Surround border pass at the line's own width: a
    // wider halo made the hairlines read thick and grey.
    this.DrawSurround(c, border, border, lineWidth);
    this.DrawSurround(c, GameTheme.Reticle.Surround, GameTheme.Reticle.Tip, lineWidth);
    this.DrawCentreCross(c, border, centreWidth + borderExtra, true);
    this.DrawCentreCross(c, GameTheme.Reticle.Centre, centreWidth, false);
    if (this.Hitmark > 0f)
    {
      this.DrawHitmark(c);
    }
  }
}
