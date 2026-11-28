using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private sealed partial class ControlsOverlay : Control
  {
    private const float PanelMaxWidth = 600f;   // the controls panel's design caps
    private const float PanelMaxHeight = 760f;
    private const float ViewportMarginX = 32f;  // closest the panel gets to the screen edges
    private const float ViewportMarginY = 48f;
    // Controls popup layout and colours (exact values).
    private const float RootInitialHeight = 700f;
    private const float ContentTop = 26f;
    private const float ContentBottom = 30f;
    private const int ContentSeparation = 7;
    private const int ListSeparation = 5;
    private const float SectionSpacerHeight = 10f;
    private const float BandSpacerHeight = 8f;
    private const float BottomSpacerHeight = 12f;
    private const int BandMarginRight = 14;
    private const int BandMarginX = 10;
    private const int BandMarginY = 4;
    private const int ControlsFontSize = 14; // the screen's one body text size
    private const float BulletWidth = 12f;
    private const float KeyColumnWidth = 205f;
    private const int RowSeparation = 10;
    private const float ResumeWidth = 120f;
    private const float ResumeHeight = 36f;
    private static readonly Color BandBackground = new(0.55f, 0.65f, 0.85f, 0.13f);
    private static readonly Color BandBorder = new(0.75f, 0.82f, 0.95f, 0.40f);
    private static readonly Color RowSeparatorColor = new(0.80f, 0.86f, 0.96f, 0.16f);
    private const float RowSeparatorHeight = 1f; // the hairline between binding rows
    private ulong _openedAt;
    private Control _root;

    private static readonly (string Title, (string What, string Key)[] Items)[] Sections =
    {
            ("Movement", new (string, string)[]
            {
                ("Move forward", "W"),
                ("Move backward", "S"),
                ("Turn left", "A"),
                ("Turn right", "D"),
                ("Torso", "MOUSE"),
                ("Run", "CAPSLOCK"),
                ("Thrusters", "SPACE"),
            }),
            ("Fire", new (string, string)[]
            {
                ("Fire", "LMB"),
                ("Weapon group", "1 - 6 or MOUSE WHEEL"),
                ("Next enemy", "TAB"),
                ("Closest enemy", "SHIFT + TAB"),
                ("Next companion", "CTRL + TAB"),
                ("Sniper view", "RMB"),
            }),
            ("Commands", new (string, string)[]
            {
                ("Follow me", "SHIFT + 1"),
                ("Attack my target", "SHIFT + 2"),
                ("Attack closest enemy", "SHIFT + 3"),
                ("Stop", "SHIFT + 4"),
                ("Protect my companion", "SHIFT + 5"),
            }),
            ("System", new (string, string)[]
            {
                ("Leave", "ESC"),
                ("Reset", "R"),
                ("Controls", "F1"),
                ("Team", "F2"),
            }),
        };

    public ControlsOverlay()
    {
      this.ProcessMode = ProcessModeEnum.Always;
      this.Visible = false;
      this.SetAnchorsPreset(LayoutPreset.FullRect);
      this.MouseFilter = MouseFilterEnum.Stop;

      var dim = new ColorRect { Color = OverlayDimColor };
      dim.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(dim);

      var center = new CenterContainer();
      center.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(center);

      this._root = new Control { CustomMinimumSize = new Vector2(PanelMaxWidth, RootInitialHeight) };
      center.AddChild(this._root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = PopupPanelColorDense, BorderColor = PopupBorderColor,
        BorderWidthLeft = PopupBorderWidth, BorderWidthRight = PopupBorderWidth, BorderWidthTop = PopupBorderWidth, BorderWidthBottom = PopupBorderWidth });
      this._root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = PopupContentSideMargin; v.OffsetTop = ContentTop; v.OffsetRight = -PopupContentSideMargin; v.OffsetBottom = -ContentBottom;
      v.AddThemeConstantOverride("separation", ContentSeparation);
      this._root.AddChild(v);

      var title = new Label { Text = "CONTROLS", HorizontalAlignment = HorizontalAlignment.Center };
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", PopupInkColor);
      v.AddChild(title);

      var gold = PopupGoldColor;
      var ink = PopupInkColor;

    this.BuildControlsList(v, gold, ink);
    }

    public void Open()
    {
      this._openedAt = Time.GetTicksMsec();
      // Fit the panel to the screen (owner): capped at
      // the design size, never closer than 32px to the
      // edges; the list scrolls when the cap bites.
      var vs = this.GetViewportRect().Size;
      this._root.CustomMinimumSize = new Vector2(
                Mathf.Min(PanelMaxWidth, vs.X - ViewportMarginX),
                Mathf.Min(PanelMaxHeight, vs.Y - ViewportMarginY));
      this.Visible = true;
    }

    public override void _Input(InputEvent e)
    {
      if (!this.Visible)
      {
        return;
      }

      if (Time.GetTicksMsec() - this._openedAt < OpeningKeyGuardMsec)
      {
        return; // the opening key
      }

      if (e is InputEventKey k && k.Pressed && !k.Echo && (k.Keycode == Key.Escape || k.Keycode == Key.F1))
      {
        this.Visible = false;
        this.GetViewport().SetInputAsHandled();
      }
    }
    private void BuildControlsList(VBoxContainer v, Color gold, Color ink)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        v.AddChild(scroll);
        var list = new VBoxContainer();
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        list.AddThemeConstantOverride("separation", ListSeparation);
        scroll.AddChild(list);

        bool firstSection = true;
        foreach (var (secTitle, items) in Sections)
        {
          if (!firstSection)
          {
            // Air between sections (owner, 2026-11-23:
            // the hairline that stood here is removed -
            // separators now live between the ROWS).
            list.AddChild(new Control { CustomMinimumSize = new Vector2(0, SectionSpacerHeight) });
          }
          firstSection = false;
          // The subtitle wears a band (owner): body-size
          // text on a padded, semi-transparent panel
          // with a semi-transparent border. The band is
          // inset from the right edge and gets extra air
          // below it (owner, 2026-11-23).
          var headBand = new PanelContainer();
          var hsb = new StyleBoxFlat
          {
            BgColor = BandBackground,
            BorderColor = BandBorder,
            ContentMarginLeft = BandMarginX,
            ContentMarginTop = BandMarginY,
            ContentMarginRight = BandMarginX,
            ContentMarginBottom = BandMarginY
          };
          hsb.SetBorderWidthAll(PopupBorderWidth);
          headBand.AddThemeStyleboxOverride("panel", hsb);
          var head = new Label { Text = secTitle };
          head.AddThemeFontSizeOverride("font_size", ControlsFontSize);
          head.AddThemeColorOverride("font_color", gold);
          headBand.AddChild(head);
          var bandWrap = new MarginContainer();
          bandWrap.AddThemeConstantOverride("margin_right", BandMarginRight);
          bandWrap.AddChild(headBand);
          list.AddChild(bandWrap);
          list.AddChild(new Control { CustomMinimumSize = new Vector2(0, BandSpacerHeight) });
          bool firstRow = true;
          foreach (var (what, key) in items)
          {
            if (!firstRow)
            {
              // A hairline between rows inside the
              // section (owner, 2026-11-23).
              var rsep = new ColorRect { Color = RowSeparatorColor, CustomMinimumSize = new Vector2(0, RowSeparatorHeight) };
              rsep.SizeFlagsHorizontal = SizeFlags.ExpandFill;
              list.AddChild(rsep);
            }
            firstRow = false;
            var h = new HBoxContainer();
            h.AddThemeConstantOverride("separation", RowSeparation);
            var bullet = new Label { Text = "\u2022", CustomMinimumSize = new Vector2(BulletWidth, 0) };
            bullet.AddThemeFontSizeOverride("font_size", ControlsFontSize);
            bullet.AddThemeColorOverride("font_color", gold);
            h.AddChild(bullet);
            var w = new Label { Text = what, HorizontalAlignment = HorizontalAlignment.Left };
            w.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            w.AddThemeFontSizeOverride("font_size", ControlsFontSize);
            w.AddThemeColorOverride("font_color", ink);
            h.AddChild(w);
            var k = new Label { Text = key, CustomMinimumSize = new Vector2(KeyColumnWidth, 0) };
            k.AddThemeFontSizeOverride("font_size", ControlsFontSize);
            k.AddThemeColorOverride("font_color", gold);
            h.AddChild(k);
            list.AddChild(h);
          }
        }

        // Extra air above the button and the deeper bottom
        // inset (owner): Resume gets room at the bottom.
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, BottomSpacerHeight) });
        var resume = new Button { Text = "Resume", CustomMinimumSize = new Vector2(ResumeWidth, ResumeHeight) };
        resume.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        var sb = new StyleBoxFlat { BgColor = PopupFaceColor, BorderColor = PopupSteelColor };
        sb.SetBorderWidthAll(PopupBorderWidth);
        resume.AddThemeStyleboxOverride("normal", sb);
        resume.AddThemeStyleboxOverride("hover", sb);
        resume.AddThemeStyleboxOverride("pressed", sb);
        resume.AddThemeStyleboxOverride("focus", sb);
        resume.AddThemeColorOverride("font_color", ink);
        resume.Pressed += () => this.Visible = false;
        v.AddChild(resume);

        // The white corner brackets, same as the exit and
        // team popups (owner).
        var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
        frame.SetAnchorsPreset(LayoutPreset.FullRect);
        frame.OffsetLeft = -PopupFrameOutset; frame.OffsetTop = -PopupFrameOutset; frame.OffsetRight = PopupFrameOutset; frame.OffsetBottom = PopupFrameOutset;
        this._root.AddChild(frame);
    }

  }


}