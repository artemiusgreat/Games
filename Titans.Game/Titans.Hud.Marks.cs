using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private sealed partial class TriMark : Control
  {
    public bool On;
    public override void _Draw()
    {
      if (!this.On)
      {
        return;
      }

      var c = this.Size / 2f;
      // Points LEFT, at the bar it marks (owner).
      this.DrawColoredPolygon(new[]
            {
                new Vector2(c.X + 4f, c.Y - 5f),
                new Vector2(c.X + 4f, c.Y + 5f),
                new Vector2(c.X - 5f, c.Y)
            }, GameTheme.Hud.MarkerText);
    }
  }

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
      // the header separator's own recipe - the panel's
      // accent at 0.35 alpha, 1px (see PanelDivider).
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

  // Small line icons for the panel headers: uniform round
  // badges of one size (owner, 2026-11-23), glyphs inside:
  // 0 weapons (lines), 1 radar (fan + sweep), 2 status
  // (check), 3 target (reticle).
  // HUD panel header icons (owner, 2026-11-27: an enum, not
  // magic numbers at the PanelHeader call sites).
  public enum IconKind { Weapons, Radar, Status, Target }

  private sealed partial class IconMark : Control
  {
    // Glyph metrics (owner, 2026-11-25: named constants).

    public IconKind Kind;
    public Color Accent = GameTheme.Hud.HudCyan;

    public override void _Draw()
    {
      var c = this.Size / 2f;
      var col = this.Accent;
      // Uniform round badges (owner, 2026-11-23: 'use
      // round icons of the same size for all 4 corner
      // sections... I would prefer icons to be more
      // alike' - the elongated shield is gone). Every
      // kind wears the same ring at the same radius; the
      // glyph inside stays within the same inner zone.
      float badge = Mathf.Min(this.Size.X, this.Size.Y) * 0.5f - 1f;
      this.DrawArc(c, badge, 0, Mathf.Tau, 32, col, GameTheme.Hud.IconMarkGlyphLineWidth, true);
      switch (this.Kind)
      {
        case IconKind.Weapons: // three plain lines
          for (int i = 0; i < 3; i++)
          {
            float y = c.Y + (i - 1) * GameTheme.Hud.IconMarkGlyphLineSpacing;
            this.DrawLine(new Vector2(c.X - GameTheme.Hud.IconMarkGlyphHalfWidth, y), new Vector2(c.X + GameTheme.Hud.IconMarkGlyphHalfWidth, y), col,
              GameTheme.Hud.IconMarkWeaponsGlyphLineWidth, true);
          }
          break;
        case IconKind.Radar: // radar (owner, 2026-11-27: the old fan +
                             // sweep sat in the middle and left the badge
                             // empty - a miniature scope instead: an inner
                             // ring and a cross spanning it fill the badge
                             // evenly, with a centre dot and one blip).
          this.DrawArc(c, GameTheme.Hud.IconMarkRadarGlyphRingRadius, 0, Mathf.Tau, 24, col, GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawLine(c + new Vector2(-GameTheme.Hud.IconMarkRadarGlyphRingRadius, 0), c + new Vector2(GameTheme.Hud.IconMarkRadarGlyphRingRadius, 0),
            col, GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawLine(c + new Vector2(0, -GameTheme.Hud.IconMarkRadarGlyphRingRadius), c + new Vector2(0, GameTheme.Hud.IconMarkRadarGlyphRingRadius),
            col, GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawCircle(c, GameTheme.Hud.IconMarkRadarGlyphDotRadius, col);
          this.DrawCircle(c + new Vector2(GameTheme.Hud.IconMarkRadarGlyphBlipOffset, -GameTheme.Hud.IconMarkRadarGlyphBlipOffset),
            GameTheme.Hud.IconMarkRadarGlyphBlipRadius, col);
          break;
        case IconKind.Status: // a check (the shield is retired)
          this.DrawLine(c + new Vector2(GameTheme.Hud.IconMarkCheckGlyphLeftX, GameTheme.Hud.IconMarkCheckGlyphLeftY), c
            + new Vector2(GameTheme.Hud.IconMarkCheckGlyphMidX, GameTheme.Hud.IconMarkCheckGlyphMidY), col, GameTheme.Hud.IconMarkCheckGlyphLineWidth, true);
          this.DrawLine(c + new Vector2(GameTheme.Hud.IconMarkCheckGlyphMidX, GameTheme.Hud.IconMarkCheckGlyphMidY), c
            + new Vector2(GameTheme.Hud.IconMarkGlyphHalfWidth, -GameTheme.Hud.IconMarkCheckTipRise), col, GameTheme.Hud.IconMarkCheckGlyphLineWidth, true);
          break;
        default: // target: inner ring, dot, four ticks
          this.DrawArc(c, GameTheme.Hud.IconMarkTargetGlyphRingRadius, 0, Mathf.Tau, 20, col, GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawCircle(c, GameTheme.Hud.IconMarkTargetGlyphDotRadius, col);
          this.DrawLine(c + new Vector2(-GameTheme.Hud.IconMarkTargetGlyphTickReach, 0), c + new Vector2(-GameTheme.Hud.IconMarkGlyphHalfWidth, 0), col,
            GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawLine(c + new Vector2(GameTheme.Hud.IconMarkGlyphHalfWidth, 0), c + new Vector2(GameTheme.Hud.IconMarkTargetGlyphTickReach, 0), col,
            GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawLine(c + new Vector2(0, -GameTheme.Hud.IconMarkTargetGlyphTickReach), c + new Vector2(0, -GameTheme.Hud.IconMarkGlyphHalfWidth), col,
            GameTheme.Hud.IconMarkGlyphLineWidth, true);
          this.DrawLine(c + new Vector2(0, GameTheme.Hud.IconMarkGlyphHalfWidth), c + new Vector2(0, GameTheme.Hud.IconMarkTargetGlyphTickReach), col,
            GameTheme.Hud.IconMarkGlyphLineWidth, true);
          break;
      }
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



  // Panel header in the owner's example style: a line-icon
  // badge, the panel name in pale caps, and a hairline in
  // the panel's accent under it.
  private static HBoxContainer PanelHeader(string t, IconKind icon, Color accent)
  {
    var h = new HBoxContainer();
    h.AddThemeConstantOverride("separation", GameTheme.Hud.PanelHeaderSeparation);
    h.AddChild(new IconMark
    {
      Kind = icon,
      Accent = accent,
      CustomMinimumSize = new Vector2(GameTheme.Hud.HeaderIconSize, GameTheme.Hud.HeaderIconSize),
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
    });
    if (t.Length > 0) // an empty title means icon only (the radar panel, owner, 2026-11-27)
    {
      var l = MakeLabel(GameTheme.Hud.HeaderFontSize, GameTheme.Hud.HeaderText);
      l.Text = t;
      l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      h.AddChild(l);
    }
    return h;
  }

  private static MarginContainer PanelDivider(Color accent)
  {
    // Extra air above and below the hairline (owner,
    // 2026-11-22): the title row and the body should
    // not crowd the separator.
    var m = new MarginContainer();
    m.AddThemeConstantOverride("margin_top", GameTheme.Hud.PanelDividerMargin);
    m.AddThemeConstantOverride("margin_bottom", GameTheme.Hud.PanelDividerMargin);
    m.AddChild(new ColorRect { Color = new Color(accent, GameTheme.Hud.DividerAccentAlpha), CustomMinimumSize = new Vector2(0, GameTheme.Hud.DividerHeight) });
    return m;
  }
}
