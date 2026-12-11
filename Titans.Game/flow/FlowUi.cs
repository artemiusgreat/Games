using Godot;
using System;
using System.Globalization;
using Titans.Definitions;

namespace Titans;

// Shared look + procedural art for the front-end flow screens.
// Palette: deep navy panels, steel borders, champagne-gold headers -
// the storefront of the game, matching the RiderLab console.
public static partial class FlowUi
{

  // Button state faces (MakeButton's box family).

  // Panel-button state faces: the compact +/-/- buttons on
  // the team screens, drawn with Panel boxes (a slightly
  // different face family from MakeButton's).

  // Monitor palette (the desk-monitor description boxes).

  // Shared screen geometry: every wizard screen wears the
  // same frame (margins, separations, menu font sizes), so
  // the values live here once and the screens name them.

  public static StyleBoxFlat Panel(Color bg, float alpha = -1f)
  {
    var c = bg; if (alpha >= 0f)
    {
      c.A = alpha;
    }

    var sb = new StyleBoxFlat
    {
      BgColor = c,
      BorderColor = GameTheme.FlowUi.Steel,
      ContentMarginLeft = GameTheme.FlowUi.PanelMarginHorizontal,
      ContentMarginRight = GameTheme.FlowUi.PanelMarginHorizontal,
      ContentMarginTop = GameTheme.FlowUi.PanelMarginVertical,
      ContentMarginBottom = GameTheme.FlowUi.PanelMarginVertical
    };
    sb.SetBorderWidthAll(GameTheme.FlowUi.PanelBorderWidth);
    sb.SetCornerRadiusAll(GameTheme.FlowUi.PanelCornerRadius);
    return sb;
  }

  public static StyleBoxFlat ButtonBox(Color bg)
  {
    var sb = new StyleBoxFlat
    {
      BgColor = bg,
      BorderColor = GameTheme.FlowUi.Steel,
      ContentMarginLeft = GameTheme.FlowUi.ButtonMarginHorizontal,
      ContentMarginRight = GameTheme.FlowUi.ButtonMarginHorizontal,
      ContentMarginTop = GameTheme.FlowUi.ButtonMarginVertical,
      ContentMarginBottom = GameTheme.FlowUi.ButtonMarginVertical
    };
    sb.SetBorderWidthAll(GameTheme.FlowUi.ButtonBorderWidth);
    sb.SetCornerRadiusAll(GameTheme.FlowUi.ButtonCornerRadius);
    return sb;
  }

  private static FontFile BodyFontCache;
  // The body font, applied EXPLICITLY (owner, 2026-11-13:
  // Cinzel headings + Open Sans text on every screen - set
  // in code, not left to the project theme, so a stale theme
  // cache can never bring the mono back).
  public static FontFile BodyFont => BodyFontCache ??= GD.Load<FontFile>(Paths.OpenSansRegular);

  public static Button MakeButton(string text, int fontSize = 0)
  {
    fontSize = fontSize > 0 ? fontSize : GameTheme.FlowUi.DefaultButtonFontSize;
    var b = new Button { Text = text };
    b.AddThemeFontOverride("font", BodyFont);
    b.AddThemeFontSizeOverride("font_size", fontSize);
    b.AddThemeColorOverride("font_color", GameTheme.FlowUi.Ink);
    b.AddThemeColorOverride("font_hover_color", GameTheme.FlowUi.Gold);
    b.AddThemeColorOverride("font_disabled_color", GameTheme.FlowUi.ButtonFontDisabled);
    b.AddThemeStyleboxOverride("normal", ButtonBox(GameTheme.FlowUi.ButtonNormal));
    b.AddThemeStyleboxOverride("hover", ButtonBox(GameTheme.FlowUi.ButtonHover));
    b.AddThemeStyleboxOverride("pressed", ButtonBox(GameTheme.FlowUi.ButtonPressed));
    b.AddThemeStyleboxOverride("disabled", ButtonBox(GameTheme.FlowUi.ButtonDisabled));
    // Keyboard focus must be VISIBLE: a gold frame, no fill.
    var focus = ButtonBox(GameTheme.FlowUi.Transparent);
    focus.DrawCenter = false;
    focus.BorderColor = GameTheme.FlowUi.Gold;
    focus.SetBorderWidthAll(GameTheme.FlowUi.ButtonFocusBorderWidth);
    b.AddThemeStyleboxOverride("focus", focus);
    b.AddThemeColorOverride("font_focus_color", GameTheme.FlowUi.Gold);
    return b;
  }

  // Autowrap is OPT-IN: a wrapping label reports a collapsed
  // minimum width and a huge wrapped height, which poisons every
  // container above it (measured: one wrapping label in a top bar
  // inflated the whole screen's minimum height to 1380px).
  // Paragraph labels pass wrap: true and live in fixed-width
  // columns where the container assigns their width.
  public static Label MakeLabel(string text, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left, bool wrap = false)
  {
    var l = new Label { Text = text, HorizontalAlignment = align };
    l.AddThemeFontOverride("font", BodyFont);
    l.AddThemeFontSizeOverride("font_size", size);
    l.AddThemeColorOverride("font_color", color);
    if (wrap)
    {
      l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    return l;
  }

  // A desk-monitor look for description text: a heavy bezel
  // around a dark green-black screen, so the player reads the
  // planet (or the contract) off a computer, not a panel.

  public static StyleBoxFlat MonitorBezel()
  {
    var sb = new StyleBoxFlat
    {
      BgColor = GameTheme.FlowUi.MonitorBezelBg,
      BorderColor = GameTheme.FlowUi.MonitorBezelBorder,
      ContentMarginLeft = GameTheme.FlowUi.MonitorBezelMargin,
      ContentMarginRight = GameTheme.FlowUi.MonitorBezelMargin,
      ContentMarginTop = GameTheme.FlowUi.MonitorBezelMargin,
      ContentMarginBottom = GameTheme.FlowUi.MonitorBezelMargin
    };
    sb.SetBorderWidthAll(GameTheme.FlowUi.MonitorBezelBorderWidth);
    sb.SetCornerRadiusAll(GameTheme.FlowUi.MonitorBezelCornerRadius);
    return sb;
  }

  public static StyleBoxFlat MonitorScreen()
  {
    var sb = new StyleBoxFlat
    {
      BgColor = GameTheme.FlowUi.MonitorScreenBg,
      BorderColor = GameTheme.FlowUi.MonitorScreenBorder,
      ContentMarginLeft = GameTheme.FlowUi.MonitorScreenMarginHorizontal,
      ContentMarginRight = GameTheme.FlowUi.MonitorScreenMarginHorizontal,
      ContentMarginTop = GameTheme.FlowUi.MonitorScreenMarginVertical,
      ContentMarginBottom = GameTheme.FlowUi.MonitorScreenMarginVertical
    };
    sb.SetBorderWidthAll(GameTheme.FlowUi.MonitorScreenBorderWidth);
    sb.SetCornerRadiusAll(GameTheme.FlowUi.MonitorScreenCornerRadius);
    return sb;
  }


  // CRT dressing for the monitor screens: faint green scanlines
  // and a soft glow at the top, drawn as an overlay texture.

  public static ImageTexture ScanlineTexture(int w = 0, int h = 0)
  {
    w = w > 0 ? w : GameTheme.FlowUi.ScanlineDefaultSize;
    h = h > 0 ? h : GameTheme.FlowUi.ScanlineDefaultSize;
    var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
    for (int j = 0; j < h; j++)
    {
      for (int i = 0; i < w; i++)
      {
        float a = (j % GameTheme.FlowUi.ScanlinePeriod == 2) ? GameTheme.FlowUi.ScanlineRowAlpha : 0f;
        float glow = GameTheme.FlowUi.ScanlineGlowStrength * (1f - j / (float)h);
        img.SetPixel(i, j, new Color(GameTheme.FlowUi.ScanlineTint, a + glow * GameTheme.FlowUi.ScanlineGlowTintFactor));
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  private static FontFile HeadFontCache;
  public static FontFile HeadFont(bool bold) =>
      HeadFontCache ??= GD.Load<FontFile>(Paths.CinzelBold);

  // Display font for HEADINGS everywhere (owner, 2026-11-13:
  // the home screen's new fonts apply game-wide): Cinzel Bold,
  // the engraved serif of his menu concept. Body text is Open
  // Sans via the project theme's default font. (The bold flag
  // is retained at call sites but no longer changes the face.)
  public static void Heading(Control c, bool bold = true) =>
      c.AddThemeFontOverride("font", HeadFont(bold));

  public static Label MakeHeading(string text, int size, Color color,
      HorizontalAlignment align = HorizontalAlignment.Left, bool bold = true)
  {
    var l = MakeLabel(text, size, color, align);
    Heading(l, bold);
    return l;
  }

  private static FontFile NavFontCache;
  // Navigation screens are Open Sans everywhere (owner,
  // 2026-11-14) - no Cinzel there. Semibold keeps the
  // headings' weight without the serif.
  public static FontFile NavFont =>
      NavFontCache ??= GD.Load<FontFile>(Paths.OpenSansSemiBold);

  public static Label NavHeading(string text, int size, Color color,
      HorizontalAlignment align = HorizontalAlignment.Left)
  {
    var l = MakeLabel(text, size, color, align);
    l.AddThemeFontOverride("font", NavFont);
    return l;
  }

  // Sentence case for display: spec and planet names are
  // stored all-caps ('PROMETHEUS'); most screens read
  // 'Prometheus'. (The lab title is the standing exception.)
  // Every word is capitalized (owner's report: 'New York'
  // read 'New york' - the old form lowered everything
  // after the first letter of the whole string).
  public static string NameCase(string n)
  {
    if (string.IsNullOrEmpty(n))
    {
      return n;
    }

    var words = n.Split(' ');
    for (int i = 0; i < words.Length; i++)
    {
      var w = words[i];
      if (w.Length > 0)
      {
        words[i] = char.ToUpper(w[0], CultureInfo.InvariantCulture) + w.Substring(1).ToLowerInvariant();
      }
    }

    return string.Join(" ", words);
  }

  // The front-end's selector row (the owner's "slider"):
  // ‹ NAME › cycling one entry per press.
  public static HBoxContainer SelectorRow(out Label name, int fontSize, Action<int> step)
  {
    var row = new HBoxContainer();
    row.AddThemeConstantOverride("separation", GameTheme.FlowUi.SelectorSeparation);
    var prev = MakeButton("‹", GameTheme.FlowUi.SelectorArrowFontSize);
    prev.CustomMinimumSize = new Vector2(GameTheme.FlowUi.SelectorArrowWidth, 0f);
    prev.Pressed += () => step(-1);
    row.AddChild(prev);
    name = NavHeading("", fontSize, GameTheme.FlowUi.Gold, HorizontalAlignment.Center);
    name.SizeFlagsHorizontal = Control.SizeFlags.Expand;
    row.AddChild(name);
    var next = MakeButton("›", GameTheme.FlowUi.SelectorArrowFontSize);
    next.CustomMinimumSize = new Vector2(GameTheme.FlowUi.SelectorArrowWidth, 0f);
    next.Pressed += () => step(1);
    row.AddChild(next);
    return row;
  }

  // Panel boxes for buttons that must fit inside a row wear
  // near-zero margins (FlowUi.Panel's own margins would give
  // the button a ~44px minimum height whatever its rect says).
  public static StyleBoxFlat RowButtonBox(Color bg)
  {
    var sb = Panel(bg);
    sb.ContentMarginLeft = GameTheme.FlowUi.RowButtonMargin; sb.ContentMarginRight = GameTheme.FlowUi.RowButtonMargin;
    sb.ContentMarginTop = GameTheme.FlowUi.RowButtonMargin; sb.ContentMarginBottom = GameTheme.FlowUi.RowButtonMargin;
    return sb;
  }

  // The team screens' add control: a compact '+' button,
  // right-aligned below the last row - never stretched
  // across the list.
  public static Control AddRow(Action add, bool disabled)
  {
    var row = new HBoxContainer();
    row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
    var b = new Button { Text = "+", CustomMinimumSize = new Vector2(GameTheme.FlowUi.AddButtonSize, GameTheme.FlowUi.AddButtonSize) };
    b.AddThemeFontSizeOverride("font_size", GameTheme.FlowUi.AddButtonFontSize);
    b.AddThemeStyleboxOverride("normal", Panel(GameTheme.FlowUi.PanelButtonNormal));
    b.AddThemeStyleboxOverride("hover", Panel(GameTheme.FlowUi.PanelButtonHover));
    b.AddThemeStyleboxOverride("pressed", Panel(GameTheme.FlowUi.PanelButtonPressed));
    b.AddThemeStyleboxOverride("disabled", Panel(GameTheme.FlowUi.PanelButtonDisabled));
    b.AddThemeColorOverride("font_color", GameTheme.FlowUi.Ink);
    b.AddThemeColorOverride("font_hover_color", GameTheme.FlowUi.Gold);
    b.AddThemeColorOverride("font_disabled_color", GameTheme.FlowUi.PanelButtonFontDisabled);
    b.Disabled = disabled;
    b.Pressed += () => add();
    row.AddChild(b);
    return row;
  }

  // One shared slider minimum for every rider row (owner,
  // 2026-11-15): the widest label the selector can show -
  // the longest rider name with the active suffix - plus
  // the two 42px arrows and separations. With one minimum
  // (and the remove slot reserved on rows without a
  // button), the half-width split lands identical on
  // every row instead of drifting with the name length.
}
