using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: the reputation panel (owner, 2026-12-09;
// phase 3a). F3 lists the player's standing with each
// house - negative, positive, or neutral - and whether
// that house's outposts will take him. Same popup
// contract as the controls and team screens: F3 or Esc
// closes it, the sim pauses behind it.
public partial class Titans
{

  private sealed partial class ReputationOverlay : Control
  {
    private const float PanelMaxWidth = 520f;
    private const float PanelMaxHeight = 560f;
    private const float ViewportMarginX = 32f;
    private const float ViewportMarginY = 48f;
    private const float RootInitialHeight = 420f;
    private const float ContentTop = 26f;
    private const float ContentBottom = 30f;
    private const int ContentSeparation = 7;
    private const int ListSeparation = 5;
    private const int RowSeparation = 10;
    private const int HouseFontSize = 15;
    private const int StandingFontSize = 15;
    private const float BottomSpacerHeight = 12f;
    private const float ResumeWidth = 120f;
    private const float ResumeHeight = 36f;
    private const float RowSeparatorHeight = 1f;
    private static readonly Color RowSeparatorColor = new(0.80f, 0.86f, 0.96f, 0.16f);
    private static readonly Color PositiveColor = new(0.55f, 0.85f, 0.55f);
    private static readonly Color NegativeColor = new(0.90f, 0.45f, 0.40f);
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

      this.Root = new Control { CustomMinimumSize = new Vector2(PanelMaxWidth, RootInitialHeight) };
      center.AddChild(this.Root);

      var panel = new PanelContainer();
      panel.SetAnchorsPreset(LayoutPreset.FullRect);
      panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
      {
        BgColor = GameTheme.Hud.PopupPanelColorDense,
        BorderColor = GameTheme.Hud.PopupBorder,
        BorderWidthLeft = PopupBorderWidth,
        BorderWidthRight = PopupBorderWidth,
        BorderWidthTop = PopupBorderWidth,
        BorderWidthBottom = PopupBorderWidth
      });
      this.Root.AddChild(panel);

      var v = new VBoxContainer();
      v.SetAnchorsPreset(LayoutPreset.FullRect);
      v.OffsetLeft = PopupContentSideMargin; v.OffsetTop = ContentTop; v.OffsetRight = -PopupContentSideMargin; v.OffsetBottom = -ContentBottom;
      v.AddThemeConstantOverride("separation", ContentSeparation);
      this.Root.AddChild(v);

      var title = new Label { Text = "REPUTATION", HorizontalAlignment = HorizontalAlignment.Center };
      title.AddThemeFontOverride("font", FlowUi.HeadFont(true));
      title.AddThemeFontSizeOverride("font_size", PopupTitleFontSize);
      title.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
      v.AddChild(title);

      var sub = new Label
      {
        Text = "A house outpost refuses you while standing is negative. Rogue outposts take anyone. Press R to reset all standings to neutral.",
        HorizontalAlignment = HorizontalAlignment.Center,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
      };
      sub.AddThemeFontSizeOverride("font_size", HouseFontSize);
      sub.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
      v.AddChild(sub);

      this.List = new VBoxContainer();
      this.List.SizeFlagsHorizontal = SizeFlags.ExpandFill;
      this.List.AddThemeConstantOverride("separation", ListSeparation);
      v.AddChild(this.List);

      v.AddChild(new Control { CustomMinimumSize = new Vector2(0, BottomSpacerHeight) });
      var done = new Button { Text = "Done", CustomMinimumSize = new Vector2(ResumeWidth, ResumeHeight) };
      done.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
      var sb = new StyleBoxFlat { BgColor = GameTheme.Hud.PopupFace, BorderColor = GameTheme.Hud.PopupSteel };
      sb.SetBorderWidthAll(PopupBorderWidth);
      done.AddThemeStyleboxOverride("normal", sb);
      done.AddThemeStyleboxOverride("hover", sb);
      done.AddThemeStyleboxOverride("pressed", sb);
      done.AddThemeStyleboxOverride("focus", sb);
      done.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
      done.Pressed += () => this.Visible = false;
      v.AddChild(done);

      var frame = new CornerFrame { MouseFilter = MouseFilterEnum.Ignore };
      frame.SetAnchorsPreset(LayoutPreset.FullRect);
      frame.OffsetLeft = -PopupFrameOutset; frame.OffsetTop = -PopupFrameOutset; frame.OffsetRight = PopupFrameOutset; frame.OffsetBottom = PopupFrameOutset;
      this.Root.AddChild(frame);
    }

    public void Open()
    {
      this.OpenedAt = Time.GetTicksMsec();
      var vs = this.GetViewportRect().Size;
      this.Root.CustomMinimumSize = new Vector2(
                Mathf.Min(PanelMaxWidth, vs.X - ViewportMarginX),
                Mathf.Min(PanelMaxHeight, vs.Y - ViewportMarginY));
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
    // standing, and whether its outposts take the player.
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
          var sep = new ColorRect { Color = RowSeparatorColor, CustomMinimumSize = new Vector2(0, RowSeparatorHeight) };
          sep.SizeFlagsHorizontal = SizeFlags.ExpandFill;
          this.List.AddChild(sep);
        }
        firstRow = false;
        long standing = Reputation.Standing(house);
        bool welcome = Reputation.IsWelcome(house);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", RowSeparation);
        var name = new Label { Text = house.ToString().ToUpperInvariant() };
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.AddThemeFontSizeOverride("font_size", HouseFontSize);
        name.AddThemeColorOverride("font_color", GameTheme.Hud.PopupInk);
        h.AddChild(name);
        string sign = standing > 0 ? "+" : "";
        string state = welcome ? "WELCOME" : "REFUSED";
        var value = new Label { Text = $"{sign}{standing}  {state}" };
        value.AddThemeFontSizeOverride("font_size", StandingFontSize);
        value.AddThemeColorOverride("font_color", welcome ? PositiveColor : NegativeColor);
        h.AddChild(value);
        this.List.AddChild(h);
      }
    }
  }


}
