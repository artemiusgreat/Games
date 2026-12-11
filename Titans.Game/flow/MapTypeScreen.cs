using Godot;
using System;
using System.Text;
using Titans.Definitions;

namespace Titans;

// Front-end step 1: choose the game mode. Layout after the
// owner's menu concept (2026-11-13), restyled the same day at
// his word as a command-deck CONTROL PANEL: engraved serif
// display fonts (Cinzel) for the headings and action bars,
// a clean sans (Open Sans) for subtitles and body, rounded panel corners (the chamfered "rhombus-cut" corners were
// retired at the owner's word, 2026-11-23), and small mono telemetry readouts in the bottom corners.
// No rewards block, no bottom status bar, no top-right text.
// The whole card is the button, as before. (The screen
// frame and the cards' second focus outline were removed
// at the owner's word, 2026-11-14: one border per card.)
public partial class MapTypeScreen : Control
{
  public Action OnTournament { get; set; }
  public Action OnMission { get; set; }

  // Layout refs for the responsive fit (owner, 2026-11-13:
  // the cards must fit the visible area at his window size,
  // not just at 1080p).
  private Button CardT, CardM;
  private TextureRect ArtT, ArtM, TitleRect;
  private Label DescT, DescM;

  // Card layout (the Layout() fit works from these same
  // values, so the designed card and the fitted card agree).
  private static float TitleAspect => GameTheme.MapType.TitleBaseWidth / GameTheme.MapType.TitleBaseHeight;

  // Action-bar palette (the featured card's bar is solid
  // gold; the other card's is dark with a steel frame).

  private static FontFile CinzelBoldCache, SansCache, SansSemiCache;
  private static FontFile CinzelBold => CinzelBoldCache ??= GD.Load<FontFile>(Paths.CinzelBold);
  private static FontFile Sans => SansCache ??= GD.Load<FontFile>(Paths.OpenSansRegular);
  private static FontFile SansSemi => SansSemiCache ??= GD.Load<FontFile>(Paths.OpenSansSemiBold);

  public override void _Ready()
  {
    this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    var margin = new MarginContainer();
    margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    margin.AddThemeConstantOverride("margin_left", GameTheme.MapType.PageMarginHorizontal);
    margin.AddThemeConstantOverride("margin_right", GameTheme.MapType.PageMarginHorizontal);
    margin.AddThemeConstantOverride("margin_top", GameTheme.MapType.PageMarginTop);
    margin.AddThemeConstantOverride("margin_bottom", GameTheme.MapType.PageMarginBottom);
    this.AddChild(margin);
    var root = new VBoxContainer();
    root.AddThemeConstantOverride("separation", GameTheme.FlowUi.ScreenSeparation);
    margin.AddChild(root);

    // Top bar: the owner's title art only (the concept's
    // top-right tagline is removed at his word).
    var top = new HBoxContainer();
    root.AddChild(top);
    this.TitleRect = new TextureRect
    {
      Texture = GD.Load<Texture2D>(Paths.TitleCard),
      CustomMinimumSize = new Vector2(GameTheme.MapType.TitleBaseWidth, GameTheme.MapType.TitleBaseHeight),
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      SizeFlagsHorizontal = SizeFlags.ShrinkBegin
    };
    top.AddChild(this.TitleRect);

    // The two mode cards, centred as a pair.
    var centre = new CenterContainer();
    centre.SizeFlagsVertical = SizeFlags.ExpandFill;
    root.AddChild(centre);
    var cards = new HBoxContainer();
    cards.AddThemeConstantOverride("separation", GameTheme.MapType.CardGap);
    centre.AddChild(cards);
    cards.AddChild(this.Card(
        "TOURNAMENT", "SELECT YOUR CHAMPION",
        Paths.CardTournament,
        "Arena duel on a compact battlefield. Three riders enter - one leaves. " +
        "The classic test of machine and pilot, fought around the mesa under tournament rules.",
        "ENTER TOURNAMENT", featured: true, icon: CardIcon.Kind.Compass,
        go: () => this.OnTournament?.Invoke()));
    cards.AddChild(this.Card(
        "STORY", "TAKE ON A MISSION",
        Paths.CardMission,
        "Planetary operations on a full-scale front. Pick a world in orbit, take on " +
        "a mission, then deploy from your base and march on the enemy.",
        "VIEW MISSIONS", featured: false, icon: CardIcon.Kind.Target,
        go: () => this.OnMission?.Invoke()));

    this.Layout();
    this.GetTree().Root.SizeChanged += this.Layout;
  }

  // Fit the cards to the visible area: their width follows
  // the window (two cards + margins + the gap), their height
  // what remains under the title row. The ART
  // height is what's left of the card after the fixed
  // interior (card margins 62, separations 70, header 56,
  // rule 2, spacer 4, action bar 50) and the description's
  // height - the first cut scaled the art by a ratio of the
  // card height and the interior overflowed at short
  // windows, pushing the action bar past the card's bottom
  // edge over the telemetry line (owner's screenshot,
  // 2026-11-13). At 1080p the budget lands on the designed
  // 600x620 with the full 246px art.
  private void Layout()
  {
    var vp = this.GetViewportRect().Size;
    if (vp.X < GameTheme.MapType.MinLayoutViewportWidth || this.CardT == null)
    {
      return;
    }

    float cardW = Mathf.Clamp((vp.X - 2f * GameTheme.MapType.PageMarginHorizontal - GameTheme.MapType.CardGap) / 2f, GameTheme.MapType.CardMinWidth,
      GameTheme.MapType.CardMaxWidth);
    float cardH = Mathf.Clamp(vp.Y - GameTheme.MapType.CardVerticalAllowance, GameTheme.MapType.CardMinHeight,
      GameTheme.MapType.CardMaxHeight); // 250 while the bottom telemetry row stood; it was removed at the owner's word (2026-11-15)
    var cs = new Vector2(cardW, cardH);
    this.CardT.CustomMinimumSize = cs;
    this.CardM.CustomMinimumSize = cs;
    float descH = cardW >= GameTheme.MapType.DescBreakpointWidth
      ? GameTheme.MapType.DescWideHeight : GameTheme.MapType.DescNarrowHeight; // wrapped lines at the card's text width
    float artH = Mathf.Clamp(cardH - GameTheme.MapType.CardMarginAllowance - GameTheme.MapType.CardInteriorAllowance - descH,
      GameTheme.MapType.ArtMinHeight, GameTheme.MapType.ArtMaxHeight);
    this.ArtT.CustomMinimumSize = new Vector2(0f, artH);
    this.ArtM.CustomMinimumSize = new Vector2(0f, artH);
    var dsz = new Vector2(cardW - GameTheme.MapType.CardTextInset, 0f);
    this.DescT.CustomMinimumSize = dsz;
    this.DescM.CustomMinimumSize = dsz;
    float th = Mathf.Clamp(vp.Y * GameTheme.MapType.TitleHeightFraction, GameTheme.MapType.TitleMinHeight, GameTheme.MapType.TitleMaxHeight);
    this.TitleRect.CustomMinimumSize = new Vector2(th * TitleAspect, th);
  }

  // Letterspaced caps for the small panel labels: the sans
  // has no tracking control here, so the spaces are literal.
  private static string Spread(string s)
  {
    var sb = new StringBuilder();
    foreach (var ch in s)
    {
      if (ch == ' ')
      {
        sb.Append("   ");
      }
      else { sb.Append(ch); sb.Append(' '); }
    }
    return sb.ToString().TrimEnd();
  }

  private static Label Serif(string text, int size, Color color, FontFile font,
      HorizontalAlignment align = HorizontalAlignment.Left)
  {
    var l = new Label { Text = text, HorizontalAlignment = align };
    l.AddThemeFontOverride("font", font);
    l.AddThemeFontSizeOverride("font_size", size);
    l.AddThemeColorOverride("font_color", color);
    return l;
  }

  private Button Card(string title, string sub, string artPath, string desc,
      string action, bool featured, CardIcon.Kind icon, Action go)
  {
    var card = new Button { CustomMinimumSize = new Vector2(GameTheme.MapType.CardMaxWidth, GameTheme.MapType.CardMaxHeight) };
    if (featured)
    {
      this.CardT = card;
    }
    else
    {
      this.CardM = card;
    }

    var empty = new StyleBoxEmpty();
    card.AddThemeStyleboxOverride("normal", empty);
    card.AddThemeStyleboxOverride("hover", empty);
    card.AddThemeStyleboxOverride("pressed", empty);
    card.AddThemeStyleboxOverride("focus", empty);
    card.Pressed += () => go();

    // The chamfered shell draws the card's face and frame;
    // its palette follows the button's state.
    var shell = new CutPanel
    {
      Cut = GameTheme.MapType.CardCornerRadius,
      BorderWidth = GameTheme.MapType.CardBorderWidth,
      FillNormal = GameTheme.FlowUi.Navy,
      FillHover = GameTheme.FlowUi.NavySoft,
      FillPressed = GameTheme.FlowUi.ButtonPressed,
      BorderNormal = featured ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Steel,
      BorderHover = GameTheme.FlowUi.Gold
    };
    shell.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    card.AddChild(shell);
    card.MouseEntered += () => { shell.Hover = true; shell.QueueRedraw(); };
    card.MouseExited += () => { shell.Hover = false; shell.QueueRedraw(); };
    card.ButtonDown += () => { shell.Pressed = true; shell.QueueRedraw(); };
    card.ButtonUp += () => { shell.Pressed = false; shell.QueueRedraw(); };
    card.FocusEntered += () => { shell.Focused = true; shell.QueueRedraw(); };
    card.FocusExited += () => { shell.Focused = false; shell.QueueRedraw(); };

    var margin = new MarginContainer();
    margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    margin.AddThemeConstantOverride("margin_left", GameTheme.MapType.CardMarginHorizontal);
    margin.AddThemeConstantOverride("margin_right", GameTheme.MapType.CardMarginHorizontal);
    margin.AddThemeConstantOverride("margin_top", GameTheme.MapType.CardMarginTop);
    margin.AddThemeConstantOverride("margin_bottom", GameTheme.MapType.CardMarginBottom); // bar -> card edge = text -> bar (owner's rule)
    card.AddChild(margin);
    var v = new VBoxContainer();
    v.AddThemeConstantOverride("separation", GameTheme.MapType.CardColumnSeparation);
    margin.AddChild(v);

    // Header: line icon + title / subtitle stack, over a
    // gold rule. (The 01/02 panel indices were removed at
    // the owner's word.)
    var head = new HBoxContainer();
    head.AddThemeConstantOverride("separation", GameTheme.MapType.CardHeaderSeparation);
    v.AddChild(head);
    head.AddChild(new CardIcon
    {
      IconKind = icon,
      Tint = featured ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Dim,
      CustomMinimumSize = new Vector2(GameTheme.MapType.CardIconSize, GameTheme.MapType.CardIconSize)
    });
    var titles = new VBoxContainer();
    titles.AddThemeConstantOverride("separation", GameTheme.MapType.CardTitleSeparation);
    titles.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    head.AddChild(titles);
    titles.AddChild(Serif(title, GameTheme.MapType.CardTitleFontSize, featured ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Ink, CinzelBold));
    var subL = Serif(Spread(sub), GameTheme.MapType.CardSubtitleFontSize, featured ? GameTheme.FlowUi.GoldDim : GameTheme.FlowUi.Dim, SansSemi);
    titles.AddChild(subL);
    var rule = new ColorRect
    {
      Color = new Color(GameTheme.FlowUi.GoldDim, GameTheme.MapType.CardRuleAlpha),
      CustomMinimumSize = new Vector2(0f, GameTheme.MapType.RuleHeight)
    };
    v.AddChild(rule);

    return this.CardBody(v, artPath, desc, action, featured, card);
  }

  private static void SetIgnoreMouse(Control c)
  {
    foreach (var child in c.GetChildren())
    {
      if (child is Control cc)
      {
        cc.MouseFilter = MouseFilterEnum.Ignore;
        SetIgnoreMouse(cc);
      }
    }
  }

  private Button CardBody(VBoxContainer v, string artPath, string desc, string action, bool featured, Button card)
  {
    // Illustration (inset from the card's rounded frame).
    var art = new TextureRect
    {
      Texture = GD.Load<Texture2D>(artPath),
      CustomMinimumSize = new Vector2(0f, GameTheme.MapType.ArtMaxHeight),
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
      SizeFlagsVertical = SizeFlags.ExpandFill // absorbs leftover height with the spacer
    };
    if (featured)
    {
      this.ArtT = art;
    }
    else
    {
      this.ArtM = art;
    }

    v.AddChild(art);

    var d = Serif(desc, GameTheme.MapType.CardDescFontSize, GameTheme.FlowUi.Ink, Sans);
    if (featured)
    {
      this.DescT = d;
    }
    else
    {
      this.DescM = d;
    }

    d.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    d.CustomMinimumSize = new Vector2(GameTheme.MapType.CardMaxWidth - GameTheme.MapType.CardTextInset, GameTheme.MapType.DescMinHeight);
    v.AddChild(d);

    // Fixed 4px spacer (owner's rule): with the two 14px
    // separations around it, the gap between the text and
    // the button is 32 - exactly the button's bottom
    // margin to the card's lower edge. Leftover height
    // goes to the art (ExpandFill), never to this gap.
    var spacer = new Control { CustomMinimumSize = new Vector2(0f, GameTheme.MapType.CardSpacerHeight) };
    v.AddChild(spacer);

    // Action bar: a chamfered plate - solid gold on the
    // featured card, dark with a steel frame on the other.
    var barWrap = new Control { CustomMinimumSize = new Vector2(0f, GameTheme.MapType.ActionBarHeight) };
    v.AddChild(barWrap);
    var bar = new CutPanel
    {
      Cut = GameTheme.MapType.ActionBarCornerRadius,
      BorderWidth = GameTheme.MapType.CardBorderWidth,
      FillNormal = featured ? GameTheme.MapType.BarFeaturedNormal : GameTheme.MapType.BarPlainNormal,
      FillHover = featured ? GameTheme.MapType.BarFeaturedHover : GameTheme.MapType.BarPlainHover,
      FillPressed = GameTheme.MapType.BarPressed,
      BorderNormal = featured ? GameTheme.MapType.BarFeaturedBorder : GameTheme.FlowUi.Steel,
      BorderHover = GameTheme.FlowUi.Gold
    };
    bar.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    barWrap.AddChild(bar);
    // The bar's face follows the CARD's hover/press, so it
    // lights with the card, not on its own bounds.
    card.MouseEntered += () => { bar.Hover = true; bar.QueueRedraw(); };
    card.MouseExited += () => { bar.Hover = false; bar.QueueRedraw(); };
    card.ButtonDown += () => { bar.Pressed = true; bar.QueueRedraw(); };
    card.ButtonUp += () => { bar.Pressed = false; bar.QueueRedraw(); };
    var act = Serif(action, GameTheme.MapType.CardActionFontSize, featured ? GameTheme.MapType.BarFeaturedText : GameTheme.FlowUi.Ink,
        CinzelBold, HorizontalAlignment.Center);
    act.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    act.VerticalAlignment = VerticalAlignment.Center;
    barWrap.AddChild(act);

    // Labels and layout containers must not eat the click:
    // the whole subtree passes input through to the button.
    SetIgnoreMouse(card);
    return card;
  }
}

// A panel face with ROUNDED corners (owner, 2026-11-23:
// 'make all corners round on the 1st screen' - the
// chamfered "rhombus-cut" corners this class was built for
// are retired on this screen; the class name stays because
// the screens wiring it predate the change). The Cut field
// is now the corner radius. State colours are set by the
// owning button.
public partial class CutPanel : Control
{
  public float Cut { get; set; }
  public float BorderWidth { get; set; }
  public Color FillNormal { get; set; }
  public Color FillHover { get; set; }
  public Color FillPressed { get; set; }
  public Color BorderNormal { get; set; }
  public Color BorderHover { get; set; }

  public CutPanel()
  {
    this.Cut = GameTheme.MapType.DefaultCut;
    this.BorderWidth = GameTheme.MapType.DefaultBorderWidth;
    this.FillNormal = Colors.Transparent;
    this.FillHover = Colors.Transparent;
    this.FillPressed = Colors.Transparent;
    this.BorderNormal = GameTheme.MapType.DefaultBorder;
    this.BorderHover = GameTheme.MapType.DefaultBorderHover;
  }

  public bool Hover { get; set; }
  public bool Pressed { get; set; }
  public bool Focused { get; set; }

  public override void _Draw()
  {
    var fill = this.FillNormal;
    if (this.Pressed) { fill = this.FillPressed; }
    else if (this.Hover) { fill = this.FillHover; }
    var border = this.Hover || this.Focused ? this.BorderHover : this.BorderNormal;
    var sb = new StyleBoxFlat
    {
      BgColor = fill,
      BorderColor = border,
      AntiAliasing = true,
    };
    sb.SetBorderWidthAll(Mathf.Max(1, Mathf.RoundToInt(this.BorderWidth)));
    sb.SetCornerRadiusAll(Mathf.RoundToInt(this.Cut));
    this.DrawStyleBox(sb, new Rect2(Vector2.Zero, this.Size));
  }
}

// The cards' line icons, drawn as vector strokes (no glyph
// fonts): a compass rose for Tournament, a targeting reticle
// for Mission - the concept's two marks.
public partial class CardIcon : Control
{
  // Stroke recipe shared by both marks (the radius
  // fractions and dot sizes are each icon's own artwork).
  private const float QuarterTurn = Mathf.Pi * 0.5f;
  private const float EighthTurn = Mathf.Pi * 0.25f;

  public enum Kind { Compass, Target }
  public Kind IconKind { get; set; }
  public Color Tint { get; set; }

  public CardIcon()
  {
    this.Tint = Colors.White;
  }

  public override void _Draw()
  {
    var c = this.Size * GameTheme.MapType.IconCenterFraction;
    float r = Mathf.Min(this.Size.X, this.Size.Y) * GameTheme.MapType.IconRadiusFraction;
    if (this.IconKind == Kind.Compass)
    {
      this.DrawArc(c, r, 0f, Mathf.Tau, GameTheme.MapType.IconArcSegments, this.Tint, GameTheme.MapType.IconStrokeWidth, true);
      // Four long points, four short diagonals.
      for (int i = 0; i < 4; i++)
      {
        float a = i * QuarterTurn;
        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        this.DrawLine(c - dir * r * GameTheme.MapType.CompassPointReach, c + dir * r * GameTheme.MapType.CompassPointReach, this.Tint,
          GameTheme.MapType.IconStrokeWidth, true);
        float b = a + EighthTurn;
        var d2 = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
        this.DrawLine(c, c + d2 * r * GameTheme.MapType.CompassShortPointFraction, this.Tint, GameTheme.MapType.IconThinStrokeWidth, true);
      }
      this.DrawCircle(c, GameTheme.MapType.CompassDotRadius, this.Tint);
    }
    else
    {
      this.DrawArc(c, r * GameTheme.MapType.TargetRingFraction, 0f, Mathf.Tau, GameTheme.MapType.IconArcSegments, this.Tint,
        GameTheme.MapType.IconStrokeWidth, true);
      this.DrawArc(c, r * GameTheme.MapType.TargetInnerRingFraction, 0f, Mathf.Tau, GameTheme.MapType.IconInnerArcSegments, this.Tint,
        GameTheme.MapType.IconThinStrokeWidth, true);
      for (int i = 0; i < 4; i++)
      {
        float a = i * QuarterTurn;
        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        this.DrawLine(c + dir * r * GameTheme.MapType.TickInnerFraction, c + dir * r * GameTheme.MapType.TickOuterReach, this.Tint,
          GameTheme.MapType.IconStrokeWidth, true);
      }
      this.DrawCircle(c, GameTheme.MapType.TargetDotRadius, this.Tint);
    }
  }
}
