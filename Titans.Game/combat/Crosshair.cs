using Godot;

namespace Titans;

// Center-screen reticle for the duel scene (drawn, no textures),
// a minimal yellow reticle (owner, 2026-12-10): a small centre
// cross only - the arcs around it were removed at the owner's
// word. The hitmarker X flashes on a registered hit, as before.
// The reticle never wanders: there is no sway offset (the
// head-loss "sensor sway" was removed at the owner's word,
// 2026-11-15).
//
// Look-and-feel lives in res://theme.ini (GameTheme.Reticle),
// not here - colours, radii and widths are all theme values
// with fallbacks equal to the values below. Only the
// hitmarker fade time stays class-local.
public partial class Crosshair : Control
{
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
    this.DrawCentreCross(c);
    if (this.Hitmark > 0f)
    {
      this.DrawHitmark(c);
    }
  }
}
