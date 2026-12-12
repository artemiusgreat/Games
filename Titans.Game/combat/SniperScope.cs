using Godot;

namespace Titans;

// Sniper scope overlay (owner, 2026-11-23, from his scope
// reference frame): while the sniper view is engaged, a
// semi-transparent backdrop dims the screen OUTSIDE a round
// reticle the size of the radar plot (300 px across) in the
// HUD's chrome colours. Inside the reticle the view stays
// completely clear. The reticle itself is the regular
// crosshair's drawing scaled up (owner, 2026-12-11: the
// sniper reticle should look similar to the regular one,
// with ticks) - plain cyan centre cross, inner diagonal
// arcs, tick ring, outer brackets with scale ticks - drawn
// by the shared ReticleDraw. Its finer stroke and
// opacity stay at the values the owner approved for
// sniper mode when regular mode thickened (2026-12-12).
// What stays scope-only is the framing: the dimmed backdrop
// and the outer circle that bounds the clear disc. The old
// red inner ring, cardinal ticks, plain cross arms and
// centre dot are gone. Pure HUD - the aim stays the
// camera's axis exactly as before.
//
// Look-and-feel lives in theme.ini [sniper_scope] via
// GameTheme.SniperScope (owner, 2026-12-11). The backdrop
// is ONE keyhole polygon (the screen rect with the reticle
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
    // The scope circle bounding the clear disc, then the
    // regular reticle's drawing scaled to fill it: at
    // scale 2.5 the bracket ticks end at 122.5 px, clear
    // inside the 150 px circle.
    this.DrawArc(c, r, 0f, Mathf.Tau, GameTheme.SniperScope.ArcSegments, GameTheme.SniperScope.ReticleCyan, GameTheme.SniperScope.RingWidth, true);
    ReticleDraw.DrawSniper(this, c, GameTheme.SniperScope.ReticleScale);
  }
}
