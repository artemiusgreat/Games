using Godot;

namespace Titans;

// The reticle drawing shared by the centre crosshair and
// the sniper scope (owner, 2026-12-11: the sniper reticle
// should look like the regular one, ticks and all). One
// drawing at a scale factor, so the two can never drift
// apart: the crosshair draws it at scale 1, the scope at
// GameTheme.SniperScope.ReticleScale inside its circle.
// Geometry comes from GameTheme.Reticle (theme.ini
// [reticle]); the scale multiplies every radius and
// length. Stroke width, opacity and arc smoothness are
// per-mode theme values: regular mode runs thicker and
// more opaque for smooth 1x lines, while sniper mode
// keeps the finer rendering the owner already approved
// (2026-12-12).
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

  // Centre-cross shadow stack (owner, 2026-12-13): one
  // dark pass has a hard edge, so the halo is layered -
  // wider, fainter passes under narrower, darker ones,
  // fading out like the label shadow. The innermost
  // layer takes this share of the theme strength.
  private const int ShadowLayers = 4;
  private const float ShadowInnerAlphaShare = 0.5f;
  private const float ShadowAlphaDecay = 0.6f;

  // The whole reticle at centre c: surround border pass,
  // surround colour pass, centre cross border, centre
  // cross. The hitmarker stays with the crosshair - it
  // is hit feedback, not part of the reticle's look.
  public static void DrawRegular(CanvasItem canvas, Vector2 c)
  {
    Draw(canvas, c, 1f, GameTheme.Reticle.LineWidth, GameTheme.Reticle.CentreWidth,
      GameTheme.Reticle.Surround, GameTheme.Reticle.Tip,
      GameTheme.Reticle.RegularCentre, GameTheme.Reticle.RegularBorder,
      GameTheme.Reticle.InnerArcPoints, GameTheme.Reticle.BracketArcPoints, true);
  }

  public static void DrawSniper(CanvasItem canvas, Vector2 c, float scale)
  {
    Draw(canvas, c, scale, GameTheme.Reticle.SniperLineWidth * scale,
      GameTheme.Reticle.SniperCentreWidth * scale,
      GameTheme.Reticle.SniperSurround, GameTheme.Reticle.SniperTip,
      GameTheme.Reticle.Centre, GameTheme.Reticle.Border,
      GameTheme.Reticle.SniperInnerArcPoints, GameTheme.Reticle.SniperBracketArcPoints, false);
  }

  private static void Draw(CanvasItem canvas, Vector2 c, float scale, float lineWidth,
    float centreWidth, Color surround, Color tip, Color centre, Color border,
    int innerArcPoints, int bracketArcPoints, bool centreAntialiased)
  {
    float borderExtra = 2f * GameTheme.Reticle.BorderWidth * scale;
    // Surround border pass at the line's own width: a
    // wider halo made the lines read thick and grey.
    DrawSurround(canvas, c, scale, border, border, lineWidth, innerArcPoints, bracketArcPoints);
    DrawSurround(canvas, c, scale, surround, tip, lineWidth, innerArcPoints, bracketArcPoints);
    // Soft shadow under the centre cross only (owner,
    // 2026-12-13: crosshair means the cross at the
    // centre, not the whole reticle), widest and
    // faintest layer down to the narrowest and darkest;
    // spread is screen px, the same softness in regular
    // and sniper modes. The surround above gets none.
    // Snap the centre cross to a pixel centre (owner,
    // 2026-12-28: horizontal line sharp, vertical blurry).
    // The cross centre is the viewport centre, whose
    // fraction differs per axis with the window parity:
    // on a pixel centre the 1 px white line fills one
    // pixel row/column solid, on a pixel boundary it
    // splits its coverage over two and antialiasing
    // blends it into the dark border/shadow under it,
    // so that axis reads grey with no white core. The
    // snap moves the cross at most half a pixel; the
    // surround keeps the true centre.
    var crossCentre = new Vector2(Mathf.Floor(c.X) + 0.5f, Mathf.Floor(c.Y) + 0.5f);
    var shadow = GameTheme.Reticle.Shadow;
    float spread = GameTheme.Reticle.ShadowSpread;
    for (int layer = ShadowLayers - 1; layer >= 0; layer--)
    {
      float extra = spread * (layer + 1) / ShadowLayers;
      float alpha = shadow.A * ShadowInnerAlphaShare * Mathf.Pow(ShadowAlphaDecay, layer);
      var colour = new Color(shadow.R, shadow.G, shadow.B, alpha);
      DrawCentreCross(canvas, crossCentre, scale, colour, centreWidth + borderExtra + extra, true);
    }
    DrawCentreCross(canvas, crossCentre, scale, border, centreWidth + borderExtra, true);
    DrawCentreCross(canvas, crossCentre, scale, centre, centreWidth, centreAntialiased);
  }

  private static Vector2 Dir(float deg)
  {
    float rad = Mathf.DegToRad(deg);
    return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
  }

  // A plain cross, no box on top of it (owner,
  // 2026-12-12). Regular mode antialiases the thicker
  // colour pass so its edges stay smooth at 1x; sniper
  // mode keeps the earlier non-antialiased pass at its
  // larger scale. The border pass is antialiased so its
  // extra quarter pixel each side stays a faint shadow,
  // not a slab.
  private static void DrawCentreCross(CanvasItem canvas, Vector2 c, float scale, Color colour, float width, bool antialiased)
  {
    float half = GameTheme.Reticle.CentreHalf * scale;
    canvas.DrawLine(c + new Vector2(-half, 0f), c + new Vector2(half, 0f), colour, width, antialiased);
    canvas.DrawLine(c + new Vector2(0f, -half), c + new Vector2(0f, half), colour, width, antialiased);
  }

  private static void DrawInnerArcs(CanvasItem canvas, Vector2 c, float scale, Color colour, float width, int points)
  {
    float radius = GameTheme.Reticle.InnerArcRadius * scale;
    float halfSpan = GameTheme.Reticle.InnerArcSpanDeg * 0.5f;
    for (int i = 0; i < QuadrantCount; i++)
    {
      float mid = DiagonalDeg + i * QuadrantDeg;
      canvas.DrawArc(c, radius, Mathf.DegToRad(mid - halfSpan), Mathf.DegToRad(mid + halfSpan),
        points, colour, width, true);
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

  private static void DrawBracket(CanvasItem canvas, Vector2 c, float scale, float midDeg, Color colour, Color tipColour, float width, int points)
  {
    float radius = GameTheme.Reticle.BracketRadius * scale;
    float halfSpan = GameTheme.Reticle.BracketHalfSpanDeg;
    canvas.DrawArc(c, radius, Mathf.DegToRad(midDeg - halfSpan), Mathf.DegToRad(midDeg + halfSpan),
      points, colour, width, true);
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
  // is drawn separately: it stays the strongest part
  // where the surroundings are semi-transparent.
  private static void DrawSurround(CanvasItem canvas, Vector2 c, float scale, Color surroundColour,
    Color tipColour, float width, int innerArcPoints, int bracketArcPoints)
  {
    DrawInnerArcs(canvas, c, scale, surroundColour, width, innerArcPoints);
    DrawTickRing(canvas, c, scale, surroundColour, width);
    DrawBracket(canvas, c, scale, BracketRightDeg, surroundColour, tipColour, width, bracketArcPoints);
    DrawBracket(canvas, c, scale, BracketLeftDeg, surroundColour, tipColour, width, bracketArcPoints);
  }
}
