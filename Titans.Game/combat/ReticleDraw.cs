using Godot;

namespace Titans;

// The reticle drawing shared by the centre crosshair and
// the sniper scope (owner, 2026-12-11: the sniper reticle
// should look like the regular one, ticks and all). One
// drawing at a scale factor, so the two can never drift
// apart: the crosshair draws it at scale 1, the scope at
// GameTheme.SniperScope.ReticleScale inside its circle.
// Geometry and colours come from GameTheme.Reticle
// (theme.ini [reticle]); the scale multiplies every
// radius, length and stroke width.
public static class ReticleDraw
{
  // The inner arcs centre on the diagonals, one per
  // quadrant; the brackets centre on the horizontal.
  private const float FullCircleDeg = 360f;
  private const float DiagonalDeg = 45f;
  private const float QuadrantDeg = 90f;
  private const int QuadrantCount = 4;
  private const float BracketRightDeg = 0f;
  private const float BracketLeftDeg = 180f;

  // The whole reticle at centre c: surround border pass,
  // surround colour pass, centre cross border, centre
  // cross. The hitmarker stays with the crosshair - it
  // is hit feedback, not part of the reticle's look.
  public static void Draw(CanvasItem canvas, Vector2 c, float scale)
  {
    float lineWidth = GameTheme.Reticle.LineWidth * scale;
    float centreWidth = GameTheme.Reticle.CentreWidth * scale;
    var border = GameTheme.Reticle.Border;
    float borderExtra = 2f * GameTheme.Reticle.BorderWidth * scale;
    // Surround border pass at the line's own width: a
    // wider halo made the hairlines read thick and grey.
    DrawSurround(canvas, c, scale, border, border, lineWidth);
    DrawSurround(canvas, c, scale, GameTheme.Reticle.Surround, GameTheme.Reticle.Tip, lineWidth);
    DrawCentreCross(canvas, c, scale, border, centreWidth + borderExtra, true);
    DrawCentreCross(canvas, c, scale, GameTheme.Reticle.Centre, centreWidth, false);
  }

  private static Vector2 Dir(float deg)
  {
    float rad = Mathf.DegToRad(deg);
    return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
  }

  private static void DrawCentreCross(CanvasItem canvas, Vector2 c, float scale, Color colour, float width, bool antialiased)
  {
    float half = GameTheme.Reticle.CentreHalf * scale;
    float box = GameTheme.Reticle.CentreBoxHalf * scale;
    canvas.DrawLine(c + new Vector2(-half, 0f), c + new Vector2(half, 0f), colour, width, antialiased);
    canvas.DrawLine(c + new Vector2(0f, -half), c + new Vector2(0f, half), colour, width, antialiased);
    // Tiny box at the exact centre, drawn as four sides
    // so its border pass behaves like every other line.
    // The colour pass is not antialiased: its arms are
    // axis-aligned, and a 1 px antialiased line never
    // reaches solid colour at the centre pixel. The
    // border pass is antialiased so its extra quarter
    // pixel each side stays a faint shadow, not a slab.
    canvas.DrawLine(c + new Vector2(-box, -box), c + new Vector2(box, -box), colour, width, antialiased);
    canvas.DrawLine(c + new Vector2(box, -box), c + new Vector2(box, box), colour, width, antialiased);
    canvas.DrawLine(c + new Vector2(box, box), c + new Vector2(-box, box), colour, width, antialiased);
    canvas.DrawLine(c + new Vector2(-box, box), c + new Vector2(-box, -box), colour, width, antialiased);
  }

  private static void DrawInnerArcs(CanvasItem canvas, Vector2 c, float scale, Color colour, float width)
  {
    float radius = GameTheme.Reticle.InnerArcRadius * scale;
    float halfSpan = GameTheme.Reticle.InnerArcSpanDeg * 0.5f;
    for (int i = 0; i < QuadrantCount; i++)
    {
      float mid = DiagonalDeg + i * QuadrantDeg;
      canvas.DrawArc(c, radius, Mathf.DegToRad(mid - halfSpan), Mathf.DegToRad(mid + halfSpan),
        GameTheme.Reticle.InnerArcPoints, colour, width, true);
    }
  }

  private static void DrawTickRing(CanvasItem canvas, Vector2 c, float scale, Color colour, float width)
  {
    float inner = GameTheme.Reticle.TickInnerRadius * scale;
    float outer = GameTheme.Reticle.TickOuterRadius * scale;
    float step = GameTheme.Reticle.TickStepDeg;
    int count = Mathf.Max(1, Mathf.RoundToInt(FullCircleDeg / step));
    for (int i = 0; i < count; i++)
    {
      var dir = Dir(i * step);
      canvas.DrawLine(c + dir * inner, c + dir * outer, colour, width, true);
    }
  }

  private static void DrawBracket(CanvasItem canvas, Vector2 c, float scale, float midDeg, Color colour, Color tipColour, float width)
  {
    float radius = GameTheme.Reticle.BracketRadius * scale;
    float halfSpan = GameTheme.Reticle.BracketHalfSpanDeg;
    canvas.DrawArc(c, radius, Mathf.DegToRad(midDeg - halfSpan), Mathf.DegToRad(midDeg + halfSpan),
      GameTheme.Reticle.BracketArcPoints, colour, width, true);
    // Scale ticks along the bracket, pointing outward
    // and floating clear of the arc by the tick gap.
    float tickGap = GameTheme.Reticle.BracketTickGap * scale;
    float tickLen = GameTheme.Reticle.BracketTickLength * scale;
    float step = GameTheme.Reticle.BracketTickStepDeg;
    int count = Mathf.Max(1, Mathf.RoundToInt(2f * halfSpan / step));
    for (int i = 0; i <= count; i++)
    {
      var dir = Dir(midDeg - halfSpan + i * step);
      canvas.DrawLine(c + dir * (radius + tickGap), c + dir * (radius + tickGap + tickLen), colour, width, true);
    }
    // Short dash inside the bracket at centre height,
    // then the line pointing inward with its white tip.
    var side = Dir(midDeg);
    float dashInner = GameTheme.Reticle.DashInnerRadius * scale;
    float dashOuter = GameTheme.Reticle.DashOuterRadius * scale;
    canvas.DrawLine(c + side * dashInner, c + side * dashOuter, colour, width, true);
    float lineInner = GameTheme.Reticle.LineInnerRadius * scale;
    float tipOuter = GameTheme.Reticle.TipOuterRadius * scale;
    canvas.DrawLine(c + side * tipOuter, c + side * radius, colour, width, true);
    canvas.DrawLine(c + side * lineInner, c + side * tipOuter, tipColour, width, true);
  }

  // The surround elements in one set of colours at one
  // line width: the border pass and the colour pass are
  // the same drawing, so the dark outline can never
  // drift from the lines it outlines. The centre cross
  // is drawn separately: it is wider and solid where
  // the surroundings are hairline and faint.
  private static void DrawSurround(CanvasItem canvas, Vector2 c, float scale, Color surroundColour, Color tipColour, float width)
  {
    DrawInnerArcs(canvas, c, scale, surroundColour, width);
    DrawTickRing(canvas, c, scale, surroundColour, width);
    DrawBracket(canvas, c, scale, BracketRightDeg, surroundColour, tipColour, width);
    DrawBracket(canvas, c, scale, BracketLeftDeg, surroundColour, tipColour, width);
  }
}
