using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private sealed partial class LeaveOverlay : Control
  {
    // Leave popup geometry and button faces (exact values).
    private const float RootWidth = 452f;
    private const float RootHeight = 204f;
    private const float ContentTop = 28f;
    private const float ContentBottom = 26f;
    private const float SpacerHeight = 16f;
    private const int ButtonRowSeparation = 18;
    private const float ButtonWidth = 148f;
    private const float ButtonHeight = 38f;
    private const int ButtonFontSize = 15;
    private static readonly Color ButtonDarkFace = new(0.16f, 0.19f, 0.25f);
    private static readonly Color ButtonLightFace = new(0.93f, 0.93f, 0.94f);
    private static readonly Color ButtonDarkText = new(0.05f, 0.05f, 0.06f);
    private static readonly Color ButtonDarkHover = new(0.24f, 0.28f, 0.36f);
    private static readonly Color ButtonDarkPressed = new(0.33f, 0.38f, 0.47f);
    private static readonly Color ButtonLightPressed = new(0.78f, 0.78f, 0.8f);

    public event System.Action LeaveRequested;
    private Button _noBtn;
    private ulong _openedAt;

    public LeaveOverlay()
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

      var root = new Control { CustomMinimumSize = new Vector2(RootWidth, RootHeight) };
      center.AddChild(root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      // Some transparency (owner): the game ghosts
      // through the panel; buttons stay solid.
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = PopupPanelColor,
        BorderColor = PopupBorderColor,
        BorderWidthLeft = PopupBorderWidth,
        BorderWidthRight = PopupBorderWidth,
        BorderWidthTop = PopupBorderWidth,
        BorderWidthBottom = PopupBorderWidth
      });
      root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = PopupContentSideMargin; v.OffsetTop = ContentTop; v.OffsetRight = -PopupContentSideMargin; v.OffsetBottom = -ContentBottom;
      v.AddThemeConstantOverride("separation", PopupContentSeparation);
      root.AddChild(v);

      var title = new Label { Text = "Exit the game?", HorizontalAlignment = HorizontalAlignment.Center };
      // Cinzel for the popup's title (owner, 2026-11-13);
      // the rest of the game UI is Open Sans.
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(title);
      var sub = new Label { Text = "Any unsaved progress will be lost.", HorizontalAlignment = HorizontalAlignment.Center };
      sub.AddThemeFontSizeOverride("font_size", PopupBodyFontSize);
      sub.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(sub);
      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, SpacerHeight) });

      var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
      row.AddThemeConstantOverride("separation", ButtonRowSeparation);
      v.AddChild(row);
      var yes = MakeBtn("YES", dark: true);
      yes.Pressed += () => LeaveRequested?.Invoke();
      row.AddChild(yes);
      this._noBtn = MakeBtn("NO", dark: false);
      this._noBtn.Pressed += () => this.Visible = false;
      row.AddChild(this._noBtn);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -PopupFrameOutset; frame.OffsetTop = -PopupFrameOutset; frame.OffsetRight = PopupFrameOutset; frame.OffsetBottom = PopupFrameOutset;
      root.AddChild(frame);
    }

    internal static Button MakeBtn(string text, bool dark)
    {
      var b = new Button { Text = text, CustomMinimumSize = new Vector2(ButtonWidth, ButtonHeight) };
      b.AddThemeFontSizeOverride("font_size", ButtonFontSize);
      // The dark face was near-black (0.03) on the near-
      // black panel - once the popup backdrop deepened
      // to 0.93 it all but vanished (owner, 2026-11-24).
      // Lifted to a slate that reads against both.
      var bg = dark ? ButtonDarkFace : ButtonLightFace;
      var fg = dark ? Colors.White : ButtonDarkText;
      static StyleBoxFlat S(Color c) => new() { BgColor = c };
      b.AddThemeStyleboxOverride("normal", S(bg));
      b.AddThemeStyleboxOverride("hover", S(dark ? ButtonDarkHover : Colors.White));
      b.AddThemeStyleboxOverride("pressed", S(dark ? ButtonDarkPressed : ButtonLightPressed));
      b.AddThemeStyleboxOverride("focus", S(bg));
      b.AddThemeColorOverride("font_color", fg);
      b.AddThemeColorOverride("font_hover_color", fg);
      b.AddThemeColorOverride("font_pressed_color", fg);
      b.AddThemeColorOverride("font_focus_color", fg);
      return b;
    }

    public void Open()
    {
      this._openedAt = Time.GetTicksMsec();
      this.Visible = true;
      this._noBtn.GrabFocus();
    }

    public override void _Input(InputEvent e)
    {
      if (!this.Visible)
      {
        return;
      }
      // The Esc that OPENED the popup reaches this handler
      // in the same dispatch (parent first, then children)
      // - ignore Esc for a beat after opening.
      if (Time.GetTicksMsec() - this._openedAt < OpeningKeyGuardMsec)
      {
        return;
      }

      if (e is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.Escape)
      {
        this.Visible = false;
        this.GetViewport().SetInputAsHandled();
      }
    }
  }

  // The mission-end screen (2026-11-29): CheckMissionEnd
  // has always SET _missionDone, but nothing in live play
  // ever read it - a wiped team left the owner standing in
  // a dead world with a live cursor and no way forward but
  // the Esc menu (his report). Same idiom as the exit
  // popup, one difference: there is no NO - the mission is
  // over, the only action is the return the exit popup's
  // YES already performs. Esc does not dismiss it.
  private sealed partial class MissionEndOverlay : Control
  {
    private const float RootWidth = 452f;
    private const float RootHeight = 204f;
    private const float ContentTop = 28f;
    private const float ContentBottom = 26f;
    private const float SpacerHeight = 16f;

    public event System.Action LeaveRequested;
    private readonly Label _title;
    private readonly Label _sub;

    public MissionEndOverlay()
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

      var root = new Control { CustomMinimumSize = new Vector2(RootWidth, RootHeight) };
      center.AddChild(root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = PopupPanelColor,
        BorderColor = PopupBorderColor,
        BorderWidthLeft = PopupBorderWidth,
        BorderWidthRight = PopupBorderWidth,
        BorderWidthTop = PopupBorderWidth,
        BorderWidthBottom = PopupBorderWidth
      });
      root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = PopupContentSideMargin; v.OffsetTop = ContentTop; v.OffsetRight = -PopupContentSideMargin; v.OffsetBottom = -ContentBottom;
      v.AddThemeConstantOverride("separation", PopupContentSeparation);
      root.AddChild(v);

      this._title = new Label { HorizontalAlignment = HorizontalAlignment.Center };
      this._title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      this._title.AddThemeFontSizeOverride("font_size", PopupTitleFontSize);
      this._title.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(this._title);
      this._sub = new Label { HorizontalAlignment = HorizontalAlignment.Center };
      this._sub.AddThemeFontSizeOverride("font_size", PopupBodyFontSize);
      this._sub.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(this._sub);
      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, SpacerHeight) });

      var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
      v.AddChild(row);
      var ret = LeaveOverlay.MakeBtn("RETURN", dark: true);
      ret.Pressed += () => LeaveRequested?.Invoke();
      row.AddChild(ret);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -PopupFrameOutset; frame.OffsetTop = -PopupFrameOutset; frame.OffsetRight = PopupFrameOutset; frame.OffsetBottom = PopupFrameOutset;
      root.AddChild(frame);
    }

    public void Open(bool won)
    {
      this._title.Text = won ? "MISSION COMPLETE" : "TEAM DESTROYED";
      this._sub.Text = won ? "All defenders are down. The contract is complete." : "Every rider on the team is destroyed.";
      this.Visible = true;
    }
  }

  // The team screen (owner, teams stage step 4): in a mission,
  // F1 opens THIS (owner, 2026-11-17 - Esc is the exit only)
  // confirmation - the player's riders listed with their
  // state; clicking a living teammate takes command of it
  // (the leader is whoever the player drives), Resume closes,
  // Leave exits. Same visual idiom as the exit popup:
  // dimmed game, dark panel, corner brackets, Cinzel title.
  // Runs on ProcessMode.Always behind the pause. (Owner,
  // 2026-11-14: the rows wear the lab weapon rows' dress -
  // bordered box, framed initials tile, name over a state
  // line; both buttons sit on the right, Leave first; only
  // the title is uppercase, everything else sentence case.)
  private sealed partial class TeamOverlay : Control
  {
    public event System.Action<int> LeaderChosen;
    public event System.Action LeaveRequested;
    private readonly VBoxContainer _rows;
    private readonly Control _root;
    private const float BaseHeight = 210f; // the team panel's height before its rows
    private const float RowPitch = 60f;    // one member row: 52 face + 8 separation
                                           // Team popup geometry, row faces and text sizes (exact values).
    private const float RootWidth = 520f;
    private const float RootInitialHeight = 300f;
    private const float ContentTop = 26f;
    private const float ContentBottom = 24f;
    private const int RowsSeparation = 8;
    private const float BottomSpacerHeight = 6f;
    private const int ButtonRowSeparation = 10;
    private const float RowHeight = 52f;
    private const int RowMarginX = 10;
    private const int RowMarginY = 6;
    private const int RowContentSeparation = 12;
    private const float TileSize = 40f;
    private const int GlyphFontSize = 14;
    private const int NameFontSize = 15;
    private const int StateFontSize = 12;
    private const int TextSeparation = 1;
    private static readonly Color SubTextColor = new(0.85f, 0.88f, 0.92f);
    private static readonly Color LeaderRowFace = new(0.16f, 0.13f, 0.04f, 0.95f);
    private static readonly Color DeadRowFace = new(0.05f, 0.05f, 0.06f, 0.9f);
    private static readonly Color RowHoverFace = new(0.14f, 0.18f, 0.26f, 0.98f);
    private static readonly Color RowPressedFace = new(0.20f, 0.17f, 0.08f, 0.98f);
    private static readonly Color RowTileFace = new(0.10f, 0.13f, 0.19f, 0.98f);
    private ulong _openedAt;

    public TeamOverlay()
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

      this._root = new Control { CustomMinimumSize = new Vector2(RootWidth, RootInitialHeight) };
      center.AddChild(this._root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = PopupPanelColorDense,
        BorderColor = PopupBorderColor,
        BorderWidthLeft = PopupBorderWidth,
        BorderWidthRight = PopupBorderWidth,
        BorderWidthTop = PopupBorderWidth,
        BorderWidthBottom = PopupBorderWidth
      });
      this._root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = PopupContentSideMargin; v.OffsetTop = ContentTop; v.OffsetRight = -PopupContentSideMargin; v.OffsetBottom = -ContentBottom;
      v.AddThemeConstantOverride("separation", PopupContentSeparation);
      this._root.AddChild(v);

      var title = new Label { Text = "TEAM", HorizontalAlignment = HorizontalAlignment.Center };
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(title);
      var sub = new Label
      {
        Text = "Select a rider to take command of it, or leave the mission.",
        HorizontalAlignment = HorizontalAlignment.Center
      };
      sub.AddThemeFontSizeOverride("font_size", PopupBodyFontSize);
      sub.AddThemeColorOverride("font_color", SubTextColor);
      v.AddChild(sub);

      this._rows = new VBoxContainer();
      this._rows.AddThemeConstantOverride("separation", RowsSeparation);
      v.AddChild(this._rows);

      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, BottomSpacerHeight) });
      var row = new HBoxContainer();
      row.AddThemeConstantOverride("separation", ButtonRowSeparation);
      v.AddChild(row);
      // Both buttons on the right (owner, 2026-11-14):
      // Leave first, then Resume.
      row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
      var exit = LeaveOverlay.MakeBtn("Leave", dark: false); // same face as Resume (owner, 2026-11-15)
      exit.Pressed += () => LeaveRequested?.Invoke();
      row.AddChild(exit);
      var resume = LeaveOverlay.MakeBtn("Resume", dark: false);
      resume.Pressed += () => this.Visible = false;
      row.AddChild(resume);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -PopupFrameOutset; frame.OffsetTop = -PopupFrameOutset; frame.OffsetRight = PopupFrameOutset; frame.OffsetBottom = PopupFrameOutset;
      this._root.AddChild(frame);
    }

    public void Open(System.Collections.Generic.List<(string Name, float HpFrac, bool Dead, bool Leader, int Slot)> members)
    {
      foreach (var ch in this._rows.GetChildren())
      {
        ch.QueueFree();
      }

      foreach (var m in members)
      {
        int slot = m.Slot;
        string pct = $"{Mathf.RoundToInt(Mathf.Clamp(m.HpFrac, 0f, 1f) * 100f)}%";
        // A lab-style row: bordered box, framed
        // initials tile, name over a state line.
        var gold = PopupGoldColor;
        var steel = PopupSteelColor;
        var ink = PopupInkColor;
        var dim = PopupMutedTextColor;
        Color border = m.Leader ? gold : steel;
        Color nameCol = ink;
        if (m.Dead) { nameCol = dim; }
        else if (m.Leader) { nameCol = gold; }
        string state = $"Take command · HP {pct}";
        if (m.Dead) { state = "Destroyed"; }
        else if (m.Leader) { state = $"Leader · HP {pct}"; }
        var b = new Button { CustomMinimumSize = new Vector2(0, RowHeight) };
        static StyleBoxFlat S(Color bgc, Color bdc)
        {
          var sb = new StyleBoxFlat { BgColor = bgc, BorderColor = bdc };
          sb.SetBorderWidthAll(PopupBorderWidth);
          return sb;
        }
        var bg = PopupFaceColor;
        if (m.Leader) { bg = LeaderRowFace; }
        else if (m.Dead) { bg = DeadRowFace; }
        if (m.Dead || m.Leader)
        {
          b.Disabled = true;
          b.AddThemeStyleboxOverride("disabled", S(bg, border));
        }
        else
        {
          b.AddThemeStyleboxOverride("normal", S(bg, border));
          b.AddThemeStyleboxOverride("hover", S(RowHoverFace, gold));
          b.AddThemeStyleboxOverride("pressed", S(RowPressedFace, gold));
          b.AddThemeStyleboxOverride("focus", S(bg, border));
          b.Pressed += () => { this.Visible = false; LeaderChosen?.Invoke(slot); };
        }
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", RowMarginX);
        margin.AddThemeConstantOverride("margin_right", RowMarginX);
        margin.AddThemeConstantOverride("margin_top", RowMarginY);
        margin.AddThemeConstantOverride("margin_bottom", RowMarginY);
        b.AddChild(margin);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", RowContentSeparation);
        margin.AddChild(h);
        var tile = new PanelContainer { CustomMinimumSize = new Vector2(TileSize, TileSize) };
        var tsb = new StyleBoxFlat { BgColor = RowTileFace, BorderColor = border };
        tsb.SetBorderWidthAll(PopupBorderWidth);
        tile.AddThemeStyleboxOverride("panel", tsb);
        var glyph = new Label
        {
          Text = FlowUi.NameCase(m.Name.Substring(0, 2)),
          HorizontalAlignment = HorizontalAlignment.Center,
          VerticalAlignment = VerticalAlignment.Center
        };
        glyph.AddThemeFontSizeOverride("font_size", GlyphFontSize);
        glyph.AddThemeColorOverride("font_color", nameCol);
        tile.AddChild(glyph);
        h.AddChild(tile);
        var texts = new VBoxContainer();
        texts.AddThemeConstantOverride("separation", TextSeparation);
        texts.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(texts);
        var nameL = new Label { Text = FlowUi.NameCase(m.Name) }; // no row numbers (owner, 2026-11-15)
        nameL.AddThemeFontSizeOverride("font_size", NameFontSize);
        nameL.AddThemeColorOverride("font_color", nameCol);
        texts.AddChild(nameL);
        var stateL = new Label { Text = state };
        stateL.AddThemeFontSizeOverride("font_size", StateFontSize);
        stateL.AddThemeColorOverride("font_color", m.Leader ? gold : dim);
        texts.AddChild(stateL);
        IgnoreMouse(b);
        this._rows.AddChild(b);
      }
      this._root.CustomMinimumSize = new Vector2(RootWidth, BaseHeight + members.Count * RowPitch);
      this._openedAt = Time.GetTicksMsec();
      this.Visible = true;
    }

    private static void IgnoreMouse(Control c)
    {
      foreach (var ch in c.GetChildren())
      {
        if (ch is Control cc) { cc.MouseFilter = MouseFilterEnum.Ignore; IgnoreMouse(cc); }
      }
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

      if (e is InputEventKey k && k.Pressed && !k.Echo && (k.Keycode == Key.Escape || k.Keycode == Key.F2))
      {
        this.Visible = false;
        this.GetViewport().SetInputAsHandled();
      }
    }
  }

  // The controls screen (owner, 2026-11-23): F1 in a match
  // lists the game's bindings - movement, weapons, team
  // orders, views. Static content, built once; F1 or Esc
  // closes it, Resume does the same with the mouse. Same
  // visual idiom as the team screen.
  // The controls screen (owner, 2026-11-23): F1 opens it in
  // any match mode. Same idiom as the exit/team popups -
  // dimmed game, dark panel, white corner brackets, Cinzel
  // title - with the bindings grouped in sections
  // (Movement / Fire / Commands / System), each row a
  // bulleted list entry: label left-aligned, key after it.
  // The list scrolls; the panel is sized to the viewport
  // on every open.

}
