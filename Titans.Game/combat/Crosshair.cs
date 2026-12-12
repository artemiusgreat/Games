using Godot;

namespace Titans;

// Center-screen reticle for the duel scene (drawn, no
// textures), rebuilt to the owner's reference image
// (2026-12-11): a small plain centre cross, four inner
// arcs centred on the diagonals, a ring of radial tick
// marks, and two outer bracket arcs left and right
// carrying scale ticks and a horizontal line pointing
// inward with a white tip. The surround lines are
// 1.5 px over a same-width faint dark border pass, so the
// reticle reads on light snow and dark ground alike
// without shouting; the cross is solid cyan - the same
// colour as the lines around it (owner, 2026-12-12: no
// box on top of it, no separate yellow) - with its dark
// border, everything around it is the same style but
// semi-transparent (alpha 0.8; thinner, fainter lines
// beaded and then read rough at 1x, so regular mode
// thickened and grew more opaque, 2026-12-12), and the
// ticks float clear of the lines
// they decorate. The whole reticle is 100 px wide, less
// than a rider. The drawing itself lives in
// ReticleDraw, shared with the sniper scope so the two
// reticles match; this control owns placement and the
// hitmarker X, which flashes on a registered hit. The
// reticle never wanders: there is no sway offset (the
// head-loss "sensor sway" was removed at the owner's
// word, 2026-11-15).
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

  // ReticlePos sentinel: a coordinate this far off-screen
  // means "unset" (fall back to screen center).
  private const float UnsetCoord = -999f;
  private const float UnsetCutoff = -100f;

  // Arc smoothness: polyline points per arc (rendering
  // detail, not a look value).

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
      this.Hitmark = Mathf.Max(this.Hitmark - (float)delta / GameTheme.Reticle.HitmarkFadeSeconds, 0f);
    }
    // Redraw every frame: the first _Draw can run before layout
    // gives this control its size, and a reticle drawn once at a
    // zero size would otherwise sit in the corner forever.
    this.QueueRedraw();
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
    ReticleDraw.DrawRegular(this, c);
    if (this.Hitmark > 0f)
    {
      this.DrawHitmark(c);
    }
  }
}
