using Godot;

namespace Titans;

// Sniper scope overlay (owner, 2026-11-23, from his scope
// reference frame): while the sniper view is engaged, a
// semi-transparent backdrop dims the screen OUTSIDE a round
// reticle the size of the radar plot (300 px across) in the
// HUD's chrome colours, with cardinal ticks, a fine centre
// cross and a centre dot. Inside the reticle the view stays
// completely clear. Pure HUD - the aim stays the camera's
// axis exactly as before.
//
// Look-and-feel lives in the constants and static colours
// below (owner, 2026-11-25): every value that shapes the
// scope is named once, here, instead of being hardcoded
// inside the draw calls. The colours are static readonly -
// built once at type load, never per draw. The backdrop is
// ONE keyhole polygon (the screen rect with the reticle
// disc cut out, traced along a slit), refilled into a
// reusable buffer per draw, so _Draw allocates nothing -
// and a single fill cannot seam: the earlier slabs-plus-
// corner-fans build double-drew the backdrop along the
// bounding square's bottom edge, which showed as a dark
// line under the reticle (owner, 2026-11-25).
public partial class SniperScope : Control
{
  // Reticle geometry.

  // Below this size the scope cannot draw (degenerate window guard).

  // Line widths and the centre dot.

  // Colours (reticle lines softened, owner 2026-11-23).

  // The keyhole backdrop's point buffer: screen corners,
  // the slit entry, the disc traced once, the slit entry
  // again. Refilled per draw; never reallocated.
  private readonly Vector2[] BackdropPoints = new Vector2[4 + 1 + (GameTheme.SniperScope.ArcSegments + 1) + 1];

  public override void _Process(double delta)
  {
    // Redraw every frame while up, like the crosshair:
    // the first _Draw can run before layout gives this
    // control its size, and a scope drawn once at zero
    // size would otherwise stay blank forever (proven by
    // two scope-less sniper captures, 2026-11-23).
    if (this.Visible)
    {
      this.QueueRedraw();
    }
  }

  public override void _Draw()
  {
    var size = this.Size;
    if (size.X < GameTheme.SniperScope.MinScopeSize || size.Y < GameTheme.SniperScope.MinScopeSize)
    {
      return;
    }

    var c = size * 0.5f;
    float r = GameTheme.SniperScope.ReticleRadius;
    // GameTheme.SniperScope.Backdrop everywhere EXCEPT inside the reticle
    // (owner, 2026-11-23): one keyhole polygon - the
    // screen rect traced clockwise, a slit in from the
    // left edge, the disc traced back the other way, and
    // the slit retraced on the way out. A single fill has
    // no internal edges, so no seam can form (the slab +
    // fan build double-drew its bottom edge).
    if (size.X >= 2f * r && size.Y >= 2f * r)
    {
      int n = 0;
      this.BackdropPoints[n++] = new Vector2(0f, 0f);
      this.BackdropPoints[n++] = new Vector2(size.X, 0f);
      this.BackdropPoints[n++] = new Vector2(size.X, size.Y);
      this.BackdropPoints[n++] = new Vector2(0f, size.Y);
      this.BackdropPoints[n++] = new Vector2(0f, c.Y);
      for (int i = 0; i <= GameTheme.SniperScope.ArcSegments; i++)
      {
        float a = Mathf.Pi - Mathf.Tau * (i / (float)GameTheme.SniperScope.ArcSegments);
        this.BackdropPoints[n++] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
      }
      this.BackdropPoints[n] = new Vector2(0f, c.Y);
      this.DrawColoredPolygon(this.BackdropPoints, GameTheme.SniperScope.Backdrop);
    }
    else
    {
      // Degenerate window (smaller than the reticle):
      // dim everything; the scope is unusable anyway.
      this.DrawRect(new Rect2(Vector2.Zero, size), GameTheme.SniperScope.Backdrop);
    }
    // Round reticle, the radar's size: 300 px across.
    this.DrawArc(c, r, 0f, Mathf.Tau, GameTheme.SniperScope.ArcSegments, GameTheme.SniperScope.ReticleCyan, GameTheme.SniperScope.RingWidth, true);
    this.DrawArc(c, r * GameTheme.SniperScope.InnerRingScale, 0f, Mathf.Tau, GameTheme.SniperScope.ArcSegments, GameTheme.SniperScope.InnerRingRed,
      GameTheme.SniperScope.InnerRingWidth, true);
    for (int i = 0; i < GameTheme.SniperScope.ReticleQuadrants; i++)
    {
      float a = i * Mathf.Pi / 2f;
      var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
      this.DrawLine(c + d * (r * GameTheme.SniperScope.TickInnerScale), c + d * r, GameTheme.SniperScope.ReticleCyan, GameTheme.SniperScope.TickWidth,
        true); // ring ticks
      this.DrawLine(c + d * GameTheme.SniperScope.CrossArmInner, c + d * (r * GameTheme.SniperScope.CrossArmOuterScale),
        GameTheme.SniperScope.CrossArmColour, GameTheme.SniperScope.CrossArmWidth, true); // cross arms
    }
    this.DrawCircle(c, GameTheme.SniperScope.CentreDotRadius, GameTheme.SniperScope.CentreDotColour);
  }
}
