using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  // HUD panel chrome: deep-navy glass with a faint accent
  // hairline (cyan; red for the target panel). The panel's
  // own stylebox is transparent - this _Draw paints the fill
  // and border under the content.
  private sealed partial class ChromePanel : PanelContainer
  {
    // Set from the corner's own section style at build
    // (CornerPanel); the [hud] values are the defaults.
    public Color Accent = GameTheme.Hud.PanelAccent;
    public Color Fill = GameTheme.Hud.PanelFill;
    public float AccentBorderAlpha = GameTheme.Hud.PanelAccentBorderAlpha;
    public float BorderWidth = GameTheme.Hud.PanelBorderWidth;


    public override void _Notification(int what)
    {
      if (what == NotificationResized)
      {
        this.QueueRedraw();
      }
    }

    public override void _Draw()
    {
      // Text-section chrome: a dark semi-transparent fill
      // at MW5-dashboard transparency, with a faint accent
      // hairline. No white corner brackets (owner,
      // 2026-12-13).
      this.DrawRect(new Rect2(Vector2.Zero, this.Size), this.Fill);
      // Barely-there hairline border (owner, 2026-11-24):
      // the panel's accent at low alpha, 1px.
      this.DrawRect(new Rect2(Vector2.Zero, this.Size), new Color(this.Accent, this.AccentBorderAlpha), false,
        this.BorderWidth);
    }
  }

  // Soft shadow behind an info-section bar line (owner,
  // 2026-12-13): stacked rounded layers expand outward
  // while fading, the same recipe as the label shadow.
  // The layers are built once per bar; drawing reuses
  // them, so value updates add no allocations. The child
  // shows behind its ProgressBar parent and follows its
  // rect, leaving layout and bar geometry unchanged.
  private sealed partial class BarShadow : Control
  {
    private const float LayerStep = 1f;
    private const float InnerAlphaShare = 0.45f;
    private const float AlphaDecay = 0.75f;

    private readonly StyleBoxFlat[] Layers;
    private readonly float[] Expansions;

    public BarShadow(float barHeight, Color shadow, float shadowSpread)
    {
      this.MouseFilter = MouseFilterEnum.Ignore;
      this.ShowBehindParent = true;
      this.ClipContents = false;
      this.SetAnchorsPreset(LayoutPreset.FullRect);

      float spread = Mathf.Max(0f, shadowSpread);
      int count = Mathf.CeilToInt(spread / LayerStep);
      this.Layers = new StyleBoxFlat[count];
      this.Expansions = new float[count];

      float alpha = shadow.A * InnerAlphaShare;
      for (int i = 0; i < count; i++)
      {
        float expansion = Mathf.Min(spread, (i + 1) * LayerStep);
        this.Expansions[i] = expansion;
        var layer = new StyleBoxFlat
        {
          BgColor = new Color(shadow.R, shadow.G, shadow.B, alpha),
          AntiAliasing = true,
        };
        layer.SetCornerRadiusAll(Mathf.CeilToInt(barHeight * 0.5f + expansion));
        this.Layers[i] = layer;
        alpha *= AlphaDecay;
      }
    }

    public override void _Notification(int what)
    {
      if (what == NotificationResized)
      {
        this.QueueRedraw();
      }
    }

    public override void _Draw()
    {
      for (int i = this.Layers.Length - 1; i >= 0; i--)
      {
        float expansion = this.Expansions[i];
        this.DrawStyleBox(this.Layers[i],
          new Rect2(-expansion, -expansion,
            this.Size.X + expansion * 2f, this.Size.Y + expansion * 2f));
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

      var col = this.Neutral ? GameTheme.Target.TargetFrameNeutralFrameColor : GameTheme.Target.TargetFrameFrameColor;
      float L = Mathf.Min(GameTheme.Target.TargetFrameBracketMaxLength, this.Box.Size.X * GameTheme.Target.TargetFrameBracketLengthFraction), w =
        GameTheme.Target.TargetFrameFrameLineWidth;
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
