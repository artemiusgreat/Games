using Godot;
using System;
using System.Collections.Generic;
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

    public event Action LeaveRequested;
    private Button NoBtn;
    private ulong OpenedAt;

    public LeaveOverlay()
    {
      this.ProcessMode = ProcessModeEnum.Always;
      this.Visible = false;
      this.SetAnchorsPreset(LayoutPreset.FullRect);
      this.MouseFilter = MouseFilterEnum.Stop;

      var dim = new ColorRect { Color = GameTheme.Hud.OverlayDim };
      dim.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(dim);

      var center = new CenterContainer();
      center.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(center);

      var root = new Control { CustomMinimumSize = new Vector2(GameTheme.Hud.LeaveRootWidth, GameTheme.Hud.LeaveRootHeight) };
      center.AddChild(root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      // Some transparency (owner): the game ghosts
      // through the panel; buttons stay solid.
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = GameTheme.Hud.PopupPanel,
        BorderColor = GameTheme.Hud.PopupBorder,
        BorderWidthLeft = GameTheme.Hud.PopupBorderWidth,
        BorderWidthRight = GameTheme.Hud.PopupBorderWidth,
        BorderWidthTop = GameTheme.Hud.PopupBorderWidth,
        BorderWidthBottom = GameTheme.Hud.PopupBorderWidth
      });
      root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = GameTheme.Hud.PopupContentSideMargin; v.OffsetTop = GameTheme.Hud.LeaveContentTop; v.OffsetRight =
        -GameTheme.Hud.PopupContentSideMargin; v.OffsetBottom = -GameTheme.Hud.LeaveContentBottom;
      v.AddThemeConstantOverride("separation", GameTheme.Hud.PopupContentSeparation);
      root.AddChild(v);

      var title = new Label { Text = "Exit the game?", HorizontalAlignment = HorizontalAlignment.Center };
      // Cinzel for the popup's title (owner, 2026-11-13);
      // the rest of the game UI is Open Sans.
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(title);
      var sub = new Label { Text = "Any unsaved progress will be lost.", HorizontalAlignment = HorizontalAlignment.Center };
      sub.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupBodyFontSize);
      sub.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(sub);
      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, GameTheme.Hud.LeaveSpacerHeight) });

      var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
      row.AddThemeConstantOverride("separation", GameTheme.Hud.LeaveButtonRowSeparation);
      v.AddChild(row);
      var yes = MakeBtn("YES", dark: true);
      yes.Pressed += () => LeaveRequested?.Invoke();
      row.AddChild(yes);
      this.NoBtn = MakeBtn("NO", dark: false);
      this.NoBtn.Pressed += () => this.Visible = false;
      row.AddChild(this.NoBtn);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -GameTheme.Hud.PopupFrameOutset; frame.OffsetTop = -GameTheme.Hud.PopupFrameOutset; frame.OffsetRight =
        GameTheme.Hud.PopupFrameOutset; frame.OffsetBottom = GameTheme.Hud.PopupFrameOutset;
      root.AddChild(frame);
    }

    internal static Button MakeBtn(string text, bool dark)
    {
      var b = new Button { Text = text, CustomMinimumSize = new Vector2(GameTheme.Hud.LeaveButtonWidth, GameTheme.Hud.LeaveButtonHeight) };
      b.AddThemeFontSizeOverride("font_size", GameTheme.Hud.LeaveButtonFontSize);
      // The dark face was near-black (0.03) on the near-
      // black panel - once the popup backdrop deepened
      // to 0.93 it all but vanished (owner, 2026-11-24).
      // Lifted to a slate that reads against both.
      var bg = dark ? GameTheme.Hud.LeaveButtonDarkFace : GameTheme.Hud.LeaveButtonLightFace;
      var fg = dark ? Colors.White : GameTheme.Hud.LeaveButtonDarkText;
      static StyleBoxFlat S(Color c) => new() { BgColor = c };
      b.AddThemeStyleboxOverride("normal", S(bg));
      b.AddThemeStyleboxOverride("hover", S(dark ? GameTheme.Hud.LeaveButtonDarkHover : Colors.White));
      b.AddThemeStyleboxOverride("pressed", S(dark ? GameTheme.Hud.LeaveButtonDarkPressed : GameTheme.Hud.LeaveButtonLightPressed));
      b.AddThemeStyleboxOverride("focus", S(bg));
      b.AddThemeColorOverride("font_color", fg);
      b.AddThemeColorOverride("font_hover_color", fg);
      b.AddThemeColorOverride("font_pressed_color", fg);
      b.AddThemeColorOverride("font_focus_color", fg);
      return b;
    }

    public void Open()
    {
      this.OpenedAt = Time.GetTicksMsec();
      this.Visible = true;
      this.NoBtn.GrabFocus();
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
      if (Time.GetTicksMsec() - this.OpenedAt < OpeningKeyGuardMsec)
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
  // has always SET MissionDone, but nothing in live play
  // ever read it - a wiped team left the owner standing in
  // a dead world with a live cursor and no way forward but
  // the Esc menu (his report). Same idiom as the exit
  // popup, one difference: there is no NO - the mission is
  // over, the only action is the return the exit popup's
  // YES already performs. Esc does not dismiss it.
  private sealed partial class MissionEndOverlay : Control
  {

    public event Action LeaveRequested;
    private readonly Label Title;
    private readonly Label Sub;

    public MissionEndOverlay()
    {
      this.ProcessMode = ProcessModeEnum.Always;
      this.Visible = false;
      this.SetAnchorsPreset(LayoutPreset.FullRect);
      this.MouseFilter = MouseFilterEnum.Stop;

      var dim = new ColorRect { Color = GameTheme.Hud.OverlayDim };
      dim.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(dim);

      var center = new CenterContainer();
      center.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(center);

      var root = new Control { CustomMinimumSize = new Vector2(GameTheme.Hud.MissionEndRootWidth, GameTheme.Hud.MissionEndRootHeight) };
      center.AddChild(root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = GameTheme.Hud.PopupPanel,
        BorderColor = GameTheme.Hud.PopupBorder,
        BorderWidthLeft = GameTheme.Hud.PopupBorderWidth,
        BorderWidthRight = GameTheme.Hud.PopupBorderWidth,
        BorderWidthTop = GameTheme.Hud.PopupBorderWidth,
        BorderWidthBottom = GameTheme.Hud.PopupBorderWidth
      });
      root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = GameTheme.Hud.PopupContentSideMargin; v.OffsetTop = GameTheme.Hud.MissionEndContentTop; v.OffsetRight =
        -GameTheme.Hud.PopupContentSideMargin; v.OffsetBottom = -GameTheme.Hud.MissionEndContentBottom;
      v.AddThemeConstantOverride("separation", GameTheme.Hud.PopupContentSeparation);
      root.AddChild(v);

      this.Title = new Label { HorizontalAlignment = HorizontalAlignment.Center };
      this.Title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      this.Title.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupTitleFontSize);
      this.Title.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(this.Title);
      this.Sub = new Label { HorizontalAlignment = HorizontalAlignment.Center };
      this.Sub.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupBodyFontSize);
      this.Sub.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(this.Sub);
      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, GameTheme.Hud.MissionEndSpacerHeight) });

      var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
      v.AddChild(row);
      var ret = LeaveOverlay.MakeBtn("Done", dark: true);
      ret.Pressed += () => LeaveRequested?.Invoke();
      row.AddChild(ret);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -GameTheme.Hud.PopupFrameOutset; frame.OffsetTop = -GameTheme.Hud.PopupFrameOutset; frame.OffsetRight =
        GameTheme.Hud.PopupFrameOutset; frame.OffsetBottom = GameTheme.Hud.PopupFrameOutset;
      root.AddChild(frame);
    }

    public void Open(bool won)
    {
      this.Title.Text = won ? "MISSION COMPLETE" : "TEAM DESTROYED";
      this.Sub.Text = won ? "All defenders are down. The contract is complete." : "Every rider on the team is destroyed.";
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
    public event Action<int> LeaderChosen;
    private readonly VBoxContainer Rows;
    private readonly Control Root;
    // Team popup geometry, row faces and text sizes (exact values).
    private ulong OpenedAt;

    public TeamOverlay()
    {
      this.ProcessMode = ProcessModeEnum.Always;
      this.Visible = false;
      this.SetAnchorsPreset(LayoutPreset.FullRect);
      this.MouseFilter = MouseFilterEnum.Stop;

      var dim = new ColorRect { Color = GameTheme.Hud.OverlayDim };
      dim.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(dim);

      var center = new CenterContainer();
      center.SetAnchorsPreset(LayoutPreset.FullRect);
      this.AddChild(center);

      this.Root = new Control { CustomMinimumSize = new Vector2(GameTheme.Hud.TeamRootWidth, GameTheme.Hud.TeamRootInitialHeight) };
      center.AddChild(this.Root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = GameTheme.Hud.PopupPanelColorDense,
        BorderColor = GameTheme.Hud.PopupBorder,
        BorderWidthLeft = GameTheme.Hud.PopupBorderWidth,
        BorderWidthRight = GameTheme.Hud.PopupBorderWidth,
        BorderWidthTop = GameTheme.Hud.PopupBorderWidth,
        BorderWidthBottom = GameTheme.Hud.PopupBorderWidth
      });
      this.Root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = GameTheme.Hud.PopupContentSideMargin; v.OffsetTop = GameTheme.Hud.TeamContentTop; v.OffsetRight =
        -GameTheme.Hud.PopupContentSideMargin; v.OffsetBottom = -GameTheme.Hud.TeamContentBottom;
      v.AddThemeConstantOverride("separation", GameTheme.Hud.PopupContentSeparation);
      this.Root.AddChild(v);

      var title = new Label { Text = "TEAM", HorizontalAlignment = HorizontalAlignment.Center };
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", Colors.White);
      v.AddChild(title);
      var sub = new Label
      {
        Text = "Select a rider to take command of it.",
        HorizontalAlignment = HorizontalAlignment.Center
      };
      sub.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupBodyFontSize);
      sub.AddThemeColorOverride("font_color", GameTheme.Hud.TeamSubTextColor);
      v.AddChild(sub);

      this.Rows = new VBoxContainer();
      this.Rows.AddThemeConstantOverride("separation", GameTheme.Hud.TeamRowsSeparation);
      v.AddChild(this.Rows);

      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, GameTheme.Hud.TeamBottomSpacerHeight) });
      var row = new HBoxContainer();
      row.AddThemeConstantOverride("separation", GameTheme.Hud.TeamButtonRowSeparation);
      v.AddChild(row);
      // The one button on the right (owner, 2026-12-09:
      // the Leave button is gone - leaving is Esc's job).
      row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
      var done = LeaveOverlay.MakeBtn("Done", dark: false);
      done.Pressed += () => this.Visible = false;
      row.AddChild(done);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -GameTheme.Hud.PopupFrameOutset; frame.OffsetTop = -GameTheme.Hud.PopupFrameOutset; frame.OffsetRight =
        GameTheme.Hud.PopupFrameOutset; frame.OffsetBottom = GameTheme.Hud.PopupFrameOutset;
      this.Root.AddChild(frame);
    }

    public void Open(List<(string Name, float HpFrac, bool Dead, bool Leader, int Slot)> members)
    {
      foreach (var ch in this.Rows.GetChildren())
      {
        ch.QueueFree();
      }

      foreach (var m in members)
      {
        int slot = m.Slot;
        string pct = $"{Mathf.RoundToInt(Mathf.Clamp(m.HpFrac, 0f, 1f) * 100f)}%";
        // A lab-style row: bordered box, framed
        // initials tile, name over a state line.
        var gold = GameTheme.Hud.PopupGold;
        var steel = GameTheme.Hud.PopupSteel;
        var ink = GameTheme.Hud.PopupInk;
        var dim = GameTheme.Hud.PopupMutedText;
        Color border = m.Leader ? gold : steel;
        Color nameCol = ink;
        if (m.Dead) { nameCol = dim; }
        else if (m.Leader) { nameCol = gold; }
        string state = $"Take command · HP {pct}";
        if (m.Dead) { state = "Destroyed"; }
        else if (m.Leader) { state = $"Leader · HP {pct}"; }
        var b = new Button { CustomMinimumSize = new Vector2(0, GameTheme.Hud.TeamRowHeight) };
        static StyleBoxFlat S(Color bgc, Color bdc)
        {
          var sb = new StyleBoxFlat { BgColor = bgc, BorderColor = bdc };
          sb.SetBorderWidthAll(GameTheme.Hud.PopupBorderWidth);
          return sb;
        }
        var bg = GameTheme.Hud.PopupFace;
        if (m.Leader) { bg = GameTheme.Hud.TeamLeaderRowFace; }
        else if (m.Dead) { bg = GameTheme.Hud.TeamDeadRowFace; }
        if (m.Dead || m.Leader)
        {
          b.Disabled = true;
          b.AddThemeStyleboxOverride("disabled", S(bg, border));
        }
        else
        {
          b.AddThemeStyleboxOverride("normal", S(bg, border));
          b.AddThemeStyleboxOverride("hover", S(GameTheme.Hud.TeamRowHoverFace, gold));
          b.AddThemeStyleboxOverride("pressed", S(GameTheme.Hud.TeamRowPressedFace, gold));
          b.AddThemeStyleboxOverride("focus", S(bg, border));
          b.Pressed += () => { this.Visible = false; LeaderChosen?.Invoke(slot); };
        }
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", GameTheme.Hud.TeamRowMarginX);
        margin.AddThemeConstantOverride("margin_right", GameTheme.Hud.TeamRowMarginX);
        margin.AddThemeConstantOverride("margin_top", GameTheme.Hud.TeamRowMarginY);
        margin.AddThemeConstantOverride("margin_bottom", GameTheme.Hud.TeamRowMarginY);
        b.AddChild(margin);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", GameTheme.Hud.TeamRowContentSeparation);
        margin.AddChild(h);
        var tile = new PanelContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.TeamTileSize, GameTheme.Hud.TeamTileSize) };
        var tsb = new StyleBoxFlat { BgColor = GameTheme.Hud.TeamRowTileFace, BorderColor = border };
        tsb.SetBorderWidthAll(GameTheme.Hud.PopupBorderWidth);
        tile.AddThemeStyleboxOverride("panel", tsb);
        var glyph = new Label
        {
          Text = FlowUi.NameCase(m.Name.Substring(0, 2)),
          HorizontalAlignment = HorizontalAlignment.Center,
          VerticalAlignment = VerticalAlignment.Center
        };
        glyph.AddThemeFontSizeOverride("font_size", GameTheme.Hud.TeamGlyphFontSize);
        glyph.AddThemeColorOverride("font_color", nameCol);
        tile.AddChild(glyph);
        h.AddChild(tile);
        var texts = new VBoxContainer();
        texts.AddThemeConstantOverride("separation", GameTheme.Hud.TeamTextSeparation);
        texts.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(texts);
        var nameL = new Label { Text = FlowUi.NameCase(m.Name) }; // no row numbers (owner, 2026-11-15)
        nameL.AddThemeFontSizeOverride("font_size", GameTheme.Hud.TeamNameFontSize);
        nameL.AddThemeColorOverride("font_color", nameCol);
        texts.AddChild(nameL);
        var stateL = new Label { Text = state };
        stateL.AddThemeFontSizeOverride("font_size", GameTheme.Hud.TeamStateFontSize);
        stateL.AddThemeColorOverride("font_color", m.Leader ? gold : dim);
        texts.AddChild(stateL);
        IgnoreMouse(b);
        this.Rows.AddChild(b);
      }
      this.Root.CustomMinimumSize = new Vector2(GameTheme.Hud.TeamRootWidth, GameTheme.Hud.TeamBaseHeight + members.Count * GameTheme.Hud.TeamRowPitch);
      this.OpenedAt = Time.GetTicksMsec();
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

      if (Time.GetTicksMsec() - this.OpenedAt < OpeningKeyGuardMsec)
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
