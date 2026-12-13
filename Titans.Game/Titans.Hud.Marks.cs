using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  // HUD panel chrome in the owner's example style (2026-11-22):
  // deep-navy glass, clipped top-left and bottom-right corners,
  // and a glowing accent frame (cyan; red for the target panel).
  // The panel's own stylebox is transparent - this _Draw paints
  // the whole frame under the content.
  private sealed partial class ChromePanel : PanelContainer
  {
    public Color Accent = GameTheme.Hud.HudCyan;


    public override void _Notification(int what)
    {
      if (what == NotificationResized)
      {
        this.QueueRedraw();
      }
    }

    public override void _Draw()
    {
      // Exit-popup chrome (owner, 2026-11-24: 'style all
      // 4 corner info sections the same way as exit
      // confirmation popup') - the rounded accent frame
      // is retired. The panel is the popup's own square
      // semi-transparent fill, and the white corner
      // brackets replicate CornerFrame exactly: same
      // colour and weight, arms 17 long, standing 6px
      // proud of the panel's corners (the popup's frame
      // sits 7 out with its lines 1 in).
      this.DrawRect(new Rect2(Vector2.Zero, this.Size), GameTheme.Hud.PopupPanel);
      // Barely-there hairline border (owner, 2026-11-24):
      // the panel's accent at low alpha, 1px.
      this.DrawRect(new Rect2(Vector2.Zero, this.Size), new Color(this.Accent, GameTheme.Hud.PanelAccentBorderAlpha), false,
        GameTheme.Hud.ChromePanelPanelBorderWidth);
      var col = GameTheme.Hud.CornerBracket;
      float o = GameTheme.Hud.ChromePanelBracketOutset, L = GameTheme.Hud.ChromePanelBracketArm, w = GameTheme.Hud.ChromePanelBracketWidth;
      var s = this.Size;
      this.DrawLine(new Vector2(-o, -o + L), new Vector2(-o, -o), col, w);
      this.DrawLine(new Vector2(-o, -o), new Vector2(-o + L, -o), col, w);
      this.DrawLine(new Vector2(s.X + o - L, -o), new Vector2(s.X + o, -o), col, w);
      this.DrawLine(new Vector2(s.X + o, -o), new Vector2(s.X + o, -o + L), col, w);
      this.DrawLine(new Vector2(s.X + o, s.Y + o - L), new Vector2(s.X + o, s.Y + o), col, w);
      this.DrawLine(new Vector2(s.X + o, s.Y + o), new Vector2(s.X + o - L, s.Y + o), col, w);
      this.DrawLine(new Vector2(-o + L, s.Y + o), new Vector2(-o, s.Y + o), col, w);
      this.DrawLine(new Vector2(-o, s.Y + o - L), new Vector2(-o, s.Y + o), col, w);
    }
  }

  // The active target's in-world frame (owner, 2026-11-11:
  // 'when I have some enemy selected, add a frame around
  // it'; his follow-up the same day: frame ONLY, no marker
  // on top): corner brackets around the target's projected
  // silhouette. Red for a hostile target, white for a
  // neutral one (owner, 2026-12-09: a neutral guard's
  // brackets are white, not red). UpdateTargetFrame
  // projects the eight corners of the walker's capsule
  // box each frame.
  private sealed partial class TargetFrame : Control
  {
    public new bool Show;
    public bool Neutral;
    public Rect2 Box;
    public override void _Draw()
    {
      if (!this.Show)
      {
        return;
      }

      var col = this.Neutral ? GameTheme.Hud.TargetFrameNeutralFrameColor : GameTheme.Hud.TargetFrameFrameColor;
      float L = Mathf.Min(GameTheme.Hud.TargetFrameBracketMaxLength, this.Box.Size.X * GameTheme.Hud.TargetFrameBracketLengthFraction), w =
        GameTheme.Hud.TargetFrameFrameLineWidth;
      var a = this.Box.Position; var b = this.Box.Position + this.Box.Size;
      this.DrawLine(a + new Vector2(0, L), a, col, w);
      this.DrawLine(a, a + new Vector2(L, 0), col, w);
      this.DrawLine(new Vector2(b.X - L, a.Y), new Vector2(b.X, a.Y), col, w);
      this.DrawLine(new Vector2(b.X, a.Y), new Vector2(b.X, a.Y + L), col, w);
      this.DrawLine(new Vector2(b.X, b.Y - L), b, col, w);
      this.DrawLine(b, new Vector2(b.X - L, b.Y), col, w);
      this.DrawLine(new Vector2(a.X, b.Y), new Vector2(a.X + L, b.Y), col, w);
      this.DrawLine(new Vector2(a.X, b.Y - L), new Vector2(a.X, b.Y), col, w);
      // Frame only - no marker on top (owner, 2026-11-11:
      // 'remove triangle on top of the enemy, keep only
      // frame'; the chevron from the same day's first
      // cut is gone again).
    }
  }

  // The four white corner brackets of the exit popup,
  // drawn proud of the panel's corners (owner's reference).
  private sealed partial class CornerFrame : Control
  {

    public override void _Draw()
    {
      var col = GameTheme.Hud.CornerBracket;
      float L = GameTheme.Hud.CornerFrameBracketLength, w = GameTheme.Hud.CornerFrameBracketLineWidth;
      var s = this.Size;
      this.DrawLine(new Vector2(GameTheme.Hud.CornerFrameBracketInset, L), new Vector2(GameTheme.Hud.CornerFrameBracketInset,
        GameTheme.Hud.CornerFrameBracketInset), col, w);
      this.DrawLine(new Vector2(GameTheme.Hud.CornerFrameBracketInset, GameTheme.Hud.CornerFrameBracketInset), new Vector2(L,
        GameTheme.Hud.CornerFrameBracketInset), col, w);
      this.DrawLine(new Vector2(s.X - L, GameTheme.Hud.CornerFrameBracketInset), new Vector2(s.X - GameTheme.Hud.CornerFrameBracketInset,
        GameTheme.Hud.CornerFrameBracketInset), col, w);
      this.DrawLine(new Vector2(s.X - GameTheme.Hud.CornerFrameBracketInset, GameTheme.Hud.CornerFrameBracketInset),
        new Vector2(s.X - GameTheme.Hud.CornerFrameBracketInset, L), col, w);
      this.DrawLine(new Vector2(s.X - GameTheme.Hud.CornerFrameBracketInset, s.Y - L), new Vector2(s.X - GameTheme.Hud.CornerFrameBracketInset,
        s.Y - GameTheme.Hud.CornerFrameBracketInset), col, w);
      this.DrawLine(new Vector2(s.X - GameTheme.Hud.CornerFrameBracketInset, s.Y - GameTheme.Hud.CornerFrameBracketInset), new Vector2(s.X - L,
        s.Y - GameTheme.Hud.CornerFrameBracketInset), col, w);
      this.DrawLine(new Vector2(GameTheme.Hud.CornerFrameBracketInset, s.Y - GameTheme.Hud.CornerFrameBracketInset), new Vector2(L,
        s.Y - GameTheme.Hud.CornerFrameBracketInset), col, w);
      this.DrawLine(new Vector2(GameTheme.Hud.CornerFrameBracketInset, s.Y - L), new Vector2(GameTheme.Hud.CornerFrameBracketInset,
        s.Y - GameTheme.Hud.CornerFrameBracketInset), col, w);
    }
  }

  // The exit confirmation (owner's reference): dimmed game
  // behind a dark panel with white corner brackets, white
  // title and subtitle, and two flat wide buttons - YES dark
  // on the left, NO white on the right and focused by default.
  // Runs on ProcessMode.Always so it works while the tree is
  // paused behind it; Esc inside it means NO.



}
