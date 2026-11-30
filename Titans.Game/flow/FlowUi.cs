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
  public static readonly Color Navy = new(0.045f, 0.065f, 0.10f, 0.94f);
  public static readonly Color NavySoft = new(0.06f, 0.085f, 0.13f, 0.88f);
  public static readonly Color Steel = new(0.5f, 0.56f, 0.62f, 0.6f);
  public static readonly Color Gold = new(0.98f, 0.80f, 0.35f);
  public static readonly Color GoldDim = new(0.72f, 0.58f, 0.26f);
  public static readonly Color Ink = new(0.92f, 0.94f, 0.97f);
  public static readonly Color Dim = new(0.62f, 0.70f, 0.78f);
  public static readonly Color Good = new(0.55f, 0.95f, 0.60f);
  public static readonly Color Bad = new(1.0f, 0.55f, 0.45f);

  // Button state faces (MakeButton's box family).
  public static readonly Color ButtonNormal = new(0.10f, 0.14f, 0.20f, 0.95f);
  public static readonly Color ButtonHover = new(0.16f, 0.21f, 0.30f, 0.98f);
  public static readonly Color ButtonPressed = new(0.23f, 0.19f, 0.08f, 0.98f);
  public static readonly Color ButtonDisabled = new(0.07f, 0.08f, 0.10f, 0.9f);
  public static readonly Color ButtonFontDisabled = new(0.4f, 0.44f, 0.5f);
  public static readonly Color Transparent = new(0, 0, 0, 0);

  // Panel-button state faces: the compact +/-/- buttons on
  // the team screens, drawn with Panel boxes (a slightly
  // different face family from MakeButton's).
  public static readonly Color PanelButtonNormal = new(0.10f, 0.13f, 0.19f, 0.98f);
  public static readonly Color PanelButtonHover = new(0.16f, 0.20f, 0.28f, 0.98f);
  public static readonly Color PanelButtonPressed = new(0.20f, 0.17f, 0.08f, 0.98f);
  public static readonly Color PanelButtonDisabled = new(0.06f, 0.07f, 0.09f, 0.9f);
  public static readonly Color PanelButtonFontDisabled = new(0.45f, 0.48f, 0.52f);

  // Monitor palette (the desk-monitor description boxes).
  public static readonly Color MonitorBezelBg = new(0.05f, 0.06f, 0.075f, 0.98f);
  public static readonly Color MonitorBezelBorder = new(0.30f, 0.33f, 0.38f);
  public static readonly Color MonitorScreenBg = new(0.010f, 0.032f, 0.026f, 1f);
  public static readonly Color MonitorScreenBorder = new(0.10f, 0.24f, 0.19f);

  // Shared screen geometry: every wizard screen wears the
  // same frame (margins, separations, menu font sizes), so
  // the values live here once and the screens name them.
  public const int PanelMarginHorizontal = 18;
  public const int PanelMarginVertical = 12;
  public const int PanelBorderWidth = 2;
  public const int PanelCornerRadius = 8;
  public const int ButtonMarginHorizontal = 18;
  public const int ButtonMarginVertical = 11;
  public const int ButtonBorderWidth = 2;
  public const int ButtonCornerRadius = 6;
  public const int ButtonFocusBorderWidth = 3;
  public const int DefaultButtonFontSize = 15;
  public const int ScreenMarginHorizontal = 18;
  public const int ScreenMarginVertical = 14;
  public const int ScreenSeparation = 10;
  public const int MenuSeparation = 10;
  public const int MidSeparation = 12;
  public const int PanelColumnSeparation = 7;
  public const int RowSeparation = 8;
  public const int MenuButtonFontSize = 14;
  public const int SectionHeadingFontSize = 13;
  public const int BodyTextFontSize = 13;
  public const int SmallTextFontSize = 12;
  public const int SubTextFontSize = 11;
  public const float DescriptionScrollMinHeight = 150f;
  public const float VisualPanelAlpha = 0.75f;
  public const int SelectorSeparation = 8;
  public const int SelectorArrowFontSize = 17;
  public const float SelectorArrowWidth = 42f;
  public const float AddButtonSize = 46f;
  public const int AddButtonFontSize = 18;
  public const float RemoveButtonSize = 30f;
  public const int RemoveButtonFontSize = 15;
  public const int RowButtonMargin = 2;
  public const int RiderCardPadding = 10;
  public const float RiderCardAlpha = 0.9f;
  public const float RiderSliderExtraWidth = 100f;
  public const int ThreatPipCount = 5;
  public const int RiderSelectorFontSize = 16;

  public static StyleBoxFlat Panel(Color bg, float alpha = -1f)
  {
    var c = bg; if (alpha >= 0f)
    {
      c.A = alpha;
    }

    var sb = new StyleBoxFlat
    {
      BgColor = c,
      BorderColor = Steel,
      ContentMarginLeft = PanelMarginHorizontal,
      ContentMarginRight = PanelMarginHorizontal,
      ContentMarginTop = PanelMarginVertical,
      ContentMarginBottom = PanelMarginVertical
    };
    sb.SetBorderWidthAll(PanelBorderWidth);
    sb.SetCornerRadiusAll(PanelCornerRadius);
    return sb;
  }

  public static StyleBoxFlat ButtonBox(Color bg)
  {
    var sb = new StyleBoxFlat
    {
      BgColor = bg,
      BorderColor = Steel,
      ContentMarginLeft = ButtonMarginHorizontal,
      ContentMarginRight = ButtonMarginHorizontal,
      ContentMarginTop = ButtonMarginVertical,
      ContentMarginBottom = ButtonMarginVertical
    };
    sb.SetBorderWidthAll(ButtonBorderWidth);
    sb.SetCornerRadiusAll(ButtonCornerRadius);
    return sb;
  }

  private static FontFile BodyFontCache;
  // The body font, applied EXPLICITLY (owner, 2026-11-13:
  // Cinzel headings + Open Sans text on every screen - set
  // in code, not left to the project theme, so a stale theme
  // cache can never bring the mono back).
  public static FontFile BodyFont => BodyFontCache ??= GD.Load<FontFile>(Paths.OpenSansRegular);

  public static Button MakeButton(string text, int fontSize = DefaultButtonFontSize)
  {
    var b = new Button { Text = text };
    b.AddThemeFontOverride("font", BodyFont);
    b.AddThemeFontSizeOverride("font_size", fontSize);
    b.AddThemeColorOverride("font_color", Ink);
    b.AddThemeColorOverride("font_hover_color", Gold);
    b.AddThemeColorOverride("font_disabled_color", ButtonFontDisabled);
    b.AddThemeStyleboxOverride("normal", ButtonBox(ButtonNormal));
    b.AddThemeStyleboxOverride("hover", ButtonBox(ButtonHover));
    b.AddThemeStyleboxOverride("pressed", ButtonBox(ButtonPressed));
    b.AddThemeStyleboxOverride("disabled", ButtonBox(ButtonDisabled));
    // Keyboard focus must be VISIBLE: a gold frame, no fill.
    var focus = ButtonBox(Transparent);
    focus.DrawCenter = false;
    focus.BorderColor = Gold;
    focus.SetBorderWidthAll(ButtonFocusBorderWidth);
    b.AddThemeStyleboxOverride("focus", focus);
    b.AddThemeColorOverride("font_focus_color", Gold);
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
  public const int MonitorBezelMargin = 8;
  public const int MonitorBezelBorderWidth = 3;
  public const int MonitorBezelCornerRadius = 10;
  public const int MonitorScreenMarginHorizontal = 10;
  public const int MonitorScreenMarginVertical = 8;
  public const int MonitorScreenBorderWidth = 1;
  public const int MonitorScreenCornerRadius = 4;

  public static StyleBoxFlat MonitorBezel()
  {
    var sb = new StyleBoxFlat
    {
      BgColor = MonitorBezelBg,
      BorderColor = MonitorBezelBorder,
      ContentMarginLeft = MonitorBezelMargin,
      ContentMarginRight = MonitorBezelMargin,
      ContentMarginTop = MonitorBezelMargin,
      ContentMarginBottom = MonitorBezelMargin
    };
    sb.SetBorderWidthAll(MonitorBezelBorderWidth);
    sb.SetCornerRadiusAll(MonitorBezelCornerRadius);
    return sb;
  }

  public static StyleBoxFlat MonitorScreen()
  {
    var sb = new StyleBoxFlat
    {
      BgColor = MonitorScreenBg,
      BorderColor = MonitorScreenBorder,
      ContentMarginLeft = MonitorScreenMarginHorizontal,
      ContentMarginRight = MonitorScreenMarginHorizontal,
      ContentMarginTop = MonitorScreenMarginVertical,
      ContentMarginBottom = MonitorScreenMarginVertical
    };
    sb.SetBorderWidthAll(MonitorScreenBorderWidth);
    sb.SetCornerRadiusAll(MonitorScreenCornerRadius);
    return sb;
  }

  public static readonly Color ScreenInk = new(0.84f, 0.96f, 0.89f);

  // CRT dressing for the monitor screens: faint green scanlines
  // and a soft glow at the top, drawn as an overlay texture.
  public const int ScanlineDefaultSize = 256;
  public const int ScanlinePeriod = 3;
  public const float ScanlineRowAlpha = 0.05f;
  public const float ScanlineGlowStrength = 0.03f;
  public const float ScanlineGlowTintFactor = 0.3f;
  public static readonly Color ScanlineTint = new(0.4f, 1f, 0.8f);

  public static ImageTexture ScanlineTexture(int w = ScanlineDefaultSize, int h = ScanlineDefaultSize)
  {
    var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
    for (int j = 0; j < h; j++)
    {
      for (int i = 0; i < w; i++)
      {
        float a = (j % ScanlinePeriod == 2) ? ScanlineRowAlpha : 0f;
        float glow = ScanlineGlowStrength * (1f - j / (float)h);
        img.SetPixel(i, j, new Color(ScanlineTint, a + glow * ScanlineGlowTintFactor));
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
    row.AddThemeConstantOverride("separation", SelectorSeparation);
    var prev = MakeButton("‹", SelectorArrowFontSize);
    prev.CustomMinimumSize = new Vector2(SelectorArrowWidth, 0f);
    prev.Pressed += () => step(-1);
    row.AddChild(prev);
    name = NavHeading("", fontSize, Gold, HorizontalAlignment.Center);
    name.SizeFlagsHorizontal = Control.SizeFlags.Expand;
    row.AddChild(name);
    var next = MakeButton("›", SelectorArrowFontSize);
    next.CustomMinimumSize = new Vector2(SelectorArrowWidth, 0f);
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
    sb.ContentMarginLeft = RowButtonMargin; sb.ContentMarginRight = RowButtonMargin;
    sb.ContentMarginTop = RowButtonMargin; sb.ContentMarginBottom = RowButtonMargin;
    return sb;
  }

  // The team screens' add control: a compact '+' button,
  // right-aligned below the last row - never stretched
  // across the list.
  public static Control AddRow(Action add, bool disabled)
  {
    var row = new HBoxContainer();
    row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
    var b = new Button { Text = "+", CustomMinimumSize = new Vector2(AddButtonSize, AddButtonSize) };
    b.AddThemeFontSizeOverride("font_size", AddButtonFontSize);
    b.AddThemeStyleboxOverride("normal", Panel(PanelButtonNormal));
    b.AddThemeStyleboxOverride("hover", Panel(PanelButtonHover));
    b.AddThemeStyleboxOverride("pressed", Panel(PanelButtonPressed));
    b.AddThemeStyleboxOverride("disabled", Panel(PanelButtonDisabled));
    b.AddThemeColorOverride("font_color", Ink);
    b.AddThemeColorOverride("font_hover_color", Gold);
    b.AddThemeColorOverride("font_disabled_color", PanelButtonFontDisabled);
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
