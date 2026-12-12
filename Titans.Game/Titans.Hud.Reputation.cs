using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: the reputation panel (owner, 2026-12-09;
// phase 3a). F3 lists the player's standing with each
// house: name, signed number, and a fixed-width segmented
// bar either side of neutral (owner, 2026-12-11,
// Freelancer-style - red negative, green positive, centre
// zero). Same popup contract as the controls and team
// screens: F3 or Esc closes it, the sim pauses behind it.
public partial class Titans
{


  // The Freelancer-style standing bar (owner, 2026-12-11):
  // a fixed width of segmented blocks, centre zero, red
  // segments filling left for negative standing, green
  // right for positive, clamped at the theme full scale.
  // Zero standing shows the centre marker with no fill.
  private sealed partial class StandingBar : Control
  {
    public long Standing;

    public override void _Draw()
    {
      int segments = GameTheme.Hud.ReputationBarSegments;
      int half = segments / 2;
      float gap = GameTheme.Hud.ReputationBarSegmentGap;
      float segW = (this.Size.X - (segments - 1) * gap) / segments;
      float full = GameTheme.Hud.ReputationBarFullScale;
      float frac = Mathf.Clamp(this.Standing / full, -1f, 1f);
      int filled = Mathf.RoundToInt(Mathf.Abs(frac) * half);
      for (int i = 0; i < segments; i++)
      {
        var col = GameTheme.Hud.ReputationBarEmptyColor;
        if (frac > 0f && i >= half && i < half + filled)
        {
          col = GameTheme.Hud.ReputationPositiveColor;
        }
        else if (frac < 0f && i < half && i >= half - filled)
        {
          col = GameTheme.Hud.ReputationNegativeColor;
        }

        this.DrawRect(new Rect2(i * (segW + gap), 0f, segW, this.Size.Y), col);
      }

      // Centre zero marker over the segment boundary.
      float cx = half * (segW + gap) - gap * 0.5f;
      float mw = GameTheme.Hud.ReputationBarCentreMarkerWidth;
      this.DrawRect(new Rect2(cx - mw * 0.5f, 0f, mw, this.Size.Y), GameTheme.Hud.PopupInk);
    }
  }

  private sealed partial class ReputationOverlay : Control
  {
    private ulong OpenedAt;
    private Control Root;
    private VBoxContainer List;

    private static readonly House[] Houses =
    {
            House.Harpies, House.Scorpions, House.Hounds, House.Shadows, House.Dragons,
        };

    public ReputationOverlay()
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

      this.Root = new Control { CustomMinimumSize = new Vector2(GameTheme.Hud.ReputationPanelMaxWidth, GameTheme.Hud.ReputationRootInitialHeight) };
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
      v.OffsetLeft = GameTheme.Hud.PopupContentSideMargin; v.OffsetTop = GameTheme.Hud.ReputationContentTop; v.OffsetRight =
        -GameTheme.Hud.PopupContentSideMargin; v.OffsetBottom = -GameTheme.Hud.ReputationContentBottom;
      v.AddThemeConstantOverride("separation", GameTheme.Hud.ReputationContentSeparation);
      this.Root.AddChild(v);

      var title = new Label { Text = "REPUTATION", HorizontalAlignment = HorizontalAlignment.Center };
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", GameTheme.Hud.PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
      v.AddChild(title);

      this.List = new VBoxContainer();
      this.List.SizeFlagsHorizontal = SizeFlags.ExpandFill;
      this.List.AddThemeConstantOverride("separation", GameTheme.Hud.ReputationListSeparation);
      v.AddChild(this.List);

      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, GameTheme.Hud.ReputationBottomSpacerHeight) });
      var done = new Button { Text = "Done", CustomMinimumSize = new Vector2(GameTheme.Hud.ReputationResumeWidth, GameTheme.Hud.ReputationResumeHeight) };
      done.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
      var sb = new StyleBoxFlat { BgColor = GameTheme.Hud.PopupFace, BorderColor = GameTheme.Hud.PopupSteel };
      sb.SetBorderWidthAll(GameTheme.Hud.PopupBorderWidth);
      done.AddThemeStyleboxOverride("normal", sb);
      done.AddThemeStyleboxOverride("hover", sb);
      done.AddThemeStyleboxOverride("pressed", sb);
      done.AddThemeStyleboxOverride("focus", sb);
      done.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
      done.Pressed += () => this.Visible = false;
      v.AddChild(done);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -GameTheme.Hud.PopupFrameOutset; frame.OffsetTop = -GameTheme.Hud.PopupFrameOutset; frame.OffsetRight =
        GameTheme.Hud.PopupFrameOutset; frame.OffsetBottom = GameTheme.Hud.PopupFrameOutset;
      this.Root.AddChild(frame);
    }

    public void Open()
    {
      this.OpenedAt = Time.GetTicksMsec();
      var vs = this.GetViewportRect().Size;
      this.Root.CustomMinimumSize = new Vector2(
                Mathf.Min(GameTheme.Hud.ReputationPanelMaxWidth, vs.X - GameTheme.Hud.ReputationViewportMarginX),
                Mathf.Min(GameTheme.Hud.ReputationPanelMaxHeight, vs.Y - GameTheme.Hud.ReputationViewportMarginY));
      this.Rebuild();
      this.Visible = true;
    }

    // Reset all standings to neutral and rebuild the panel
    // (owner, 2026-12-09). Called from the player's input
    // handler while the panel is open - it owns the R key
    // there, since the duel reset in the root's _Input runs
    // before the overlay's own _Input ever sees the key.
    public void ResetStandings()
    {
      Reputation.Reset();
      this.Rebuild();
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

      if (e is InputEventKey k && k.Pressed && !k.Echo && (k.Keycode == Key.Escape || k.Keycode == Key.F3))
      {
        this.Visible = false;
        this.GetViewport().SetInputAsHandled();
      }
    }

    // One row per house, rebuilt on open so the numbers
    // are always current: the house name, the signed
    // standing, and its segmented bar.
    private void Rebuild()
    {
      foreach (var child in this.List.GetChildren())
      {
        child.QueueFree();
      }

      bool firstRow = true;
      foreach (var house in Houses)
      {
        if (!firstRow)
        {
          var sep = new ColorRect
          {
            Color = GameTheme.Hud.ReputationRowSeparatorColor,
            CustomMinimumSize = new Vector2(0,
            GameTheme.Hud.ReputationRowSeparatorHeight)
          };
          sep.SizeFlagsHorizontal = SizeFlags.ExpandFill;
          this.List.AddChild(sep);
        }
        firstRow = false;
        long standing = Reputation.Standing(house);
        bool welcome = Reputation.IsWelcome(house);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", GameTheme.Hud.ReputationRowSeparation);
        var name = new Label { Text = house.ToString().ToUpperInvariant() };
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.AddThemeFontSizeOverride("font_size", GameTheme.Hud.ReputationHouseFontSize);
        name.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
        h.AddChild(name);
        string sign = standing > 0 ? "+" : "";
        var value = new Label { Text = $"{sign}{standing}" };
        value.CustomMinimumSize = new Vector2(GameTheme.Hud.ReputationValueWidth, 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.AddThemeFontSizeOverride("font_size", GameTheme.Hud.ReputationStandingFontSize);
        value.AddThemeColorOverride("font_color", welcome ? GameTheme.Hud.ReputationPositiveColor : GameTheme.Hud.ReputationNegativeColor);
        h.AddChild(value);
        var bar = new StandingBar { Standing = standing };
        bar.CustomMinimumSize = new Vector2(GameTheme.Hud.ReputationBarWidth, GameTheme.Hud.ReputationBarHeight);
        bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(bar);
        this.List.AddChild(h);
      }
    }
  }


}
