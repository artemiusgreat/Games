using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  private static FontFile HudFont; // IBM Plex Mono Medium, loaded once

  // Stacked-shadow blur recipe: one hard-edged Godot label
  // shadow cannot blur, so layers expand by this step while
  // their alpha decays outward. The innermost layer takes
  // this share of the theme strength; overlapping layers
  // build the dark core and fade to a soft edge.
  private const int LabelShadowLayerStep = 2;
  private const float LabelShadowInnerAlphaShare = 0.34f;
  private const float LabelShadowAlphaDecay = 0.82f;

  // Info-section labels read capitalized - first letter
  // capital, rest lowercase (owner, 2026-12-13). Rider
  // names are stored uppercase in the specs, so the HUD
  // folds them here; other screens keep their casing.
  private static string Capitalized(string text) =>
    text.Length == 0 ? text
      : char.ToUpperInvariant(text[0]) + text.Substring(1).ToLowerInvariant();

  // shadow=false for labels inside a semi-transparent panel
  // (owner, 2026-12-14: remove shadow from labels inside
  // semi-transparent background - the panel fill already
  // separates them from the world; titles, feed and readouts
  // outside panels keep the blurred cloud).
  private static Label MakeLabel(SectionStyle style, int fontSize, Color col, bool shadow = true)
  {
    var l = new Label { Text = "" };
    // Dashboard text is BOLDER than the game's default
    // (owner): every HUD label renders in Open Sans Semibold
    // (the game-wide font change, 2026-11-13 - it succeeds
    // Plex Mono Medium in this role).
    HudFont ??= GD.Load<FontFile>(Paths.OpenSansSemiBold);
    var settings = new LabelSettings
    {
      FontSize = fontSize,
      FontColor = col,
      OutlineSize = 0,
    };
    if (HudFont != null)
    {
      settings.Font = HudFont;
    }

    // Dashboard text has no crisp outline. A stack of
    // zero-offset shadows, each wider and fainter than the
    // last, makes the soft dark cloud the owner asked for
    // (2026-12-13: blurry shadow, no solid edge; panels are
    // fully transparent, so text must contrast on its own).
    // LabelSettings is required for stacked shadows and
    // takes priority over theme properties, so font, size
    // and colour live here; SetHudLabelColor recolours.
    if (!shadow)
    {
      settings.ShadowColor = new Color(0f, 0f, 0f, 0f);
      settings.ShadowSize = 0;
      l.LabelSettings = settings;
      return l;
    }
    var shadowCol = style.LabelShadowColor;
    float layerAlpha = shadowCol.A * LabelShadowInnerAlphaShare;
    int spread = Mathf.Max(LabelShadowLayerStep, style.LabelShadowBlur);
    settings.ShadowColor = new Color(shadowCol.R, shadowCol.G, shadowCol.B, layerAlpha);
    settings.ShadowOffset = Vector2.Zero;
    settings.ShadowSize = LabelShadowLayerStep;
    int layer = 0;
    for (int size = LabelShadowLayerStep * 2; size <= spread; size += LabelShadowLayerStep)
    {
      layerAlpha *= LabelShadowAlphaDecay;
      settings.AddStackedShadow();
      settings.SetStackedShadowColor(layer, new Color(shadowCol.R, shadowCol.G, shadowCol.B, layerAlpha));
      settings.SetStackedShadowOffset(layer, Vector2.Zero);
      settings.SetStackedShadowOutlineSize(layer, size);
      layer++;
    }

    l.LabelSettings = settings;
    return l;
  }
  private static void SetHudLabelColor(Label label, Color color)
  {
    if (label.LabelSettings != null)
    {
      label.LabelSettings.FontColor = color;
    }
    else
    {
      label.AddThemeColorOverride("font_color", color);
    }
  }

  // No base markers at all (owner, 2026-11-11: the enemy
  // marker went in round 2, 'remove Home base indicator'
  // in round 3 - the projected base labels are gone).

  // Team rows inside the health panel (owner, 2026-11-14):
  // one compact name + hull/shield bars block per NPC
  // teammate (both bars thin, owner 2026-12-13), stacked
  // under the player's own block in the same idiom.
  private readonly (Label Lab, ProgressBar Bar, ProgressBar ShieldBar, PanelContainer Box, RiderIconState Icon)[] TeamHpRows =
      new (Label, ProgressBar, ProgressBar, PanelContainer, RiderIconState)[GameTheme.Team.MaxTeamHpRows];

  private void BuildHud(CanvasLayer layer)
  {
    // ---- Cockpit info blocks in the screen corners (owner:
    // no more bottom dashboard): Thrusters panel and weapon
    // groups top-left, the active rider over the teammates
    // bottom-left, target/systems bottom-right, radar
    // top-right. Each block is its own panel, fitted to its
    // content every frame (FitCornerPanels).
    PanelContainer CornerPanel(Control.LayoutPreset preset, SectionStyle style)
    {
      var p = new ChromePanel
      {
        Accent = style.PanelAccent,
        Fill = style.PanelFill,
        AccentBorderAlpha = style.PanelAccentBorderAlpha,
        BorderWidth = style.PanelBorderWidth,
      };
      p.SetAnchorsPreset(preset);
      var sb = new StyleBoxFlat
      {
        BgColor = style.PanelFillTransparent,
        ContentMarginLeft = GameTheme.Hud.PanelContentMarginX,
        ContentMarginRight = GameTheme.Hud.PanelContentMarginX,
        ContentMarginTop = GameTheme.Hud.PanelContentMarginY,
        ContentMarginBottom = GameTheme.Hud.PanelContentMarginY,
      };
      p.AddThemeStyleboxOverride("panel", sb);
      layer.AddChild(p);
      return p;
    }
    this.PanelWeapons = CornerPanel(Control.LayoutPreset.TopLeft, HudStyle);
    this.PanelHealth = CornerPanel(Control.LayoutPreset.BottomLeft, TeamStyle);
    this.PanelTarget = CornerPanel(Control.LayoutPreset.BottomRight, TargetStyle);

    // Orders feed, top-left: rides under the weapons block
    // (owner, 2026-11-21 - restored for team orders; the
    // 2026-11-20 event feed stays removed). The weapon-loss
    // lines that used to sit between the panel and this feed
    // are gone too (owner, 2026-12-14: the area under the HUD
    // section displays orders - a lost pod/group/head already
    // reads on the red weapon rows and the damage icon). The
    // feed's left edge is the HUD section's own left margin -
    // screen margin plus panel content margin, the panels'
    // left line (owner, 2026-12-14) - set here and re-set by
    // FitCornerPanels, so the two can never drift apart.
    this.FeedLabel = MakeLabel(HudStyle, GameTheme.Hud.FeedFontSize, GameTheme.Hud.FeedText);
    this.FeedLabel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    this.FeedLabel.OffsetLeft = GameTheme.Hud.PanelScreenMarginX + GameTheme.Hud.PanelContentMarginX;
    this.FeedLabel.OffsetTop = GameTheme.Hud.FeedLabelTop;
    this.FeedLabel.OffsetRight = GameTheme.Hud.FeedLabelRight; this.FeedLabel.OffsetBottom = GameTheme.Hud.FeedLabelBottom;
    layer.AddChild(this.FeedLabel);

    // Radar, top-right (owner): only the circular scope
    // shows - no square panel around it. The invisible
    // container keeps the scope's established size and
    // screen position.
    this.BuildRadar(layer);
    this.BuildTeamPanel();
    this.BuildWeaponRows();
    this.BuildHudDialogs(layer);
  }

  // HUD accent colours for the panel chrome (owner's example,
  // 2026-11-22): cyan for own-side panels, red for the target.

  // Shared dashboard colours (Stage B, 2026-11-26: the
  // repeated look-and-feel recipes get one home each; every
  // value is EXACTLY the inline value it replaces).
  // Popup family (leave / team / controls overlays).

  // Dashboard layout + behaviour constants (exact values).
  // The feed and weapon-status labels share one rect
  // under the weapons panel (both are positioned from it).
  // Target frame: padding around the projected box and
  // the screen-edge clamps (the top margin clears the
  // top panels).
  private const ulong OpeningKeyGuardMsec = 200;   // a popup ignores its opening key this long
  private const double HudFlickerChance = 0.38;    // head-loss flicker: dark-frame probability
                                                   // BuildHud layout (exact values): label shadow, font
                                                   // sizes, bar geometry and separations for the corner
                                                   // panels and their rows.
                                                   // Radar ranges (the RadarView's Range): missions read
                                                   // wider than the arena.
  private const float RadarMissionRange = 600f;
  private const float RadarArenaRange = 160f;
  // Popup family shared geometry (leave / team / controls).
  // FitCornerPanels: the status/feed stack under the
  // weapons panel.

  private void BuildRadar(CanvasLayer layer)
  {
    this.PanelRadar = new PanelContainer();
    this.PanelRadar.SetAnchorsPreset(Control.LayoutPreset.TopRight);
    var rsb = new StyleBoxFlat
    {
      BgColor = GameTheme.Hud.PanelFillTransparent,
      ContentMarginLeft = GameTheme.Hud.PanelContentMarginX,
      ContentMarginRight = GameTheme.Hud.PanelContentMarginX,
      ContentMarginTop = GameTheme.Hud.PanelContentMarginY,
      ContentMarginBottom = GameTheme.Hud.PanelContentMarginY,
    };
    this.PanelRadar.AddThemeStyleboxOverride("panel", rsb);
    layer.AddChild(this.PanelRadar);
    this.Radar = new RadarView
    {
      Player = this.Player,
      Enemy = this.Enemy,
      CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.DashboardWidth),
      Range = WorldConfig.IsMission ? RadarMissionRange : RadarArenaRange
    };
    this.Radar.MouseFilter = Control.MouseFilterEnum.Ignore;
    this.PanelRadar.AddChild(this.Radar);
    // Nothing is drawn outside the scope's external
    // circle (owner, 2026-12-13).
    this.CurrentTargetFrame = new TargetFrame { MouseFilter = Control.MouseFilterEnum.Ignore };
    this.CurrentTargetFrame.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    layer.AddChild(this.CurrentTargetFrame);

  }

  // One semi-transparent group panel (owner, 2026-12-14):
  // each weapon group ([hud] weapon_group_panel_*), each
  // team rider ([team] rider_panel_*, owner 2026-12-15)
  // and the target section ([target] target_panel_*)
  // sits in its own panel with this formatting.
  private static PanelContainer MakeGroupPanel(Color fill, float paddingX, float paddingY, int cornerRadius)
  {
    var panel = new PanelContainer();
    var sb = new StyleBoxFlat
    {
      BgColor = fill,
      ContentMarginLeft = paddingX,
      ContentMarginRight = paddingX,
      ContentMarginTop = paddingY,
      ContentMarginBottom = paddingY,
      CornerRadiusTopLeft = cornerRadius,
      CornerRadiusTopRight = cornerRadius,
      CornerRadiusBottomLeft = cornerRadius,
      CornerRadiusBottomRight = cornerRadius,
    };
    panel.AddThemeStyleboxOverride("panel", sb);
    return panel;
  }

  // The team section, bottom-left (owner, 2026-12-14):
  // the active rider's icon header on top, then one icon
  // header block per NPC teammate - damage icon, name line
  // and hull/shield bars each, filled per frame in
  // UpdateHud; member blocks hidden while the team is solo.
  // Each rider sits in its own semi-transparent wrapper
  // panel (owner, 2026-12-15: "In Team section, each rider
  // is a separate wrapper"), styled like a weapon group
  // panel from [team] rider_panel_*; the wrappers space
  // apart by rider_panel_separation, the weapon panels'
  // separation. The header width shrinks by the wrapper's
  // side padding so the section keeps its dashboard width
  // (bars 248 to 234px at the defaults).
  private void BuildTeamPanel()
  {
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", GameTheme.Team.RiderPanelSeparation);
    this.PanelHealth.AddChild(leftBox);
    this.BuildPlayerBlock(leftBox);
    float headerWidth = GameTheme.Hud.DashboardWidth - 2f * GameTheme.Team.RiderPanelPaddingX;
    for (int i = 0; i < this.TeamHpRows.Length; i++)
    {
      var (row, tlab, tbar, tshield, icon) = BuildRiderHeader(TeamStyle, TeamIconStyle,
        GameTheme.Team.TeamHpFontSize, GameTheme.Team.HealthText,
        GameTheme.Team.TeamHullFill, GameTheme.Team.ShieldFill,
        GameTheme.Team.TeamBarHeight, GameTheme.Team.TeamBarHeight, headerWidth);
      var wrapper = MakeGroupPanel(GameTheme.Team.RiderPanelFill, GameTheme.Team.RiderPanelPaddingX,
        GameTheme.Team.RiderPanelPaddingY, GameTheme.Team.RiderPanelCornerRadius);
      wrapper.AddChild(row);
      wrapper.Visible = false;
      leftBox.AddChild(wrapper);
      this.TeamHpRows[i] = (tlab, tbar, tshield, wrapper, icon);
    }

  }
  private void BuildWeaponRows()
  {
    var midBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    // Each weapon group sits in its own semi-transparent
    // panel, spaced apart (owner, 2026-12-14); rows
    // inside a panel pack tighter than the other info
    // sections (owner, 2026-12-13).
    midBox.AddThemeConstantOverride("separation", GameTheme.Hud.WeaponGroupPanelSeparation);
    this.PanelWeapons.AddChild(midBox);
    for (int gi = 0; gi < MaxWeaponGroups; gi++)
    {
      var panel = MakeGroupPanel(GameTheme.Hud.WeaponGroupPanelFill, GameTheme.Hud.WeaponGroupPanelPaddingX,
        GameTheme.Hud.WeaponGroupPanelPaddingY, GameTheme.Hud.WeaponGroupPanelCornerRadius);
      panel.Visible = false;
      var box = new VBoxContainer();
      box.AddThemeConstantOverride("separation", GameTheme.Hud.PanelRowSeparation);
      panel.AddChild(box);
      midBox.AddChild(panel);
      this.WpnGroupPanels[gi] = panel;
      this.WpnGroupBoxes[gi] = box;
    }
    // Thrusters wrapper last, after the weapon group
    // panels and before the orders feed under the column
    // (owner, 2026-12-15: move the "Thrusters" wrapper to
    // the end of the list). Hidden whole when unfitted, so
    // it leaves no gap (UpdateThrusterRow).
    this.BuildThrusterPanel(midBox);
    // One row per fitted WEAPON (owner, MW4-style): the
    // weapon's name, the group number cell after it
    // (owner, 2026-12-11), and its own cooldown bar. No
    // selection arrow: the active group's yellow label
    // is the marker (owner, 2026-12-11). Rows are
    // pooled; UpdateHud fills them in group order and
    // seats each in its group's panel.
    for (int wi = 0; wi < GameTheme.World.MaxWeaponRows; wi++)
    {
      var wrow = new HBoxContainer();
      wrow.AddThemeConstantOverride("separation", GameTheme.Hud.WeaponRowSeparation);
      var wlab = MakeLabel(HudStyle, GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.CdLabelNormal, shadow: false);
      wlab.CustomMinimumSize = new Vector2(GameTheme.Hud.WeaponNameWidth, GameTheme.Hud.PanelRowHeight); // tight to longest name
      wlab.ClipText = true;
      wlab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      wrow.AddChild(wlab);
      var gcell = MakeLabel(HudStyle, GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.GroupText, shadow: false);
      gcell.CustomMinimumSize = new Vector2(GameTheme.Hud.GroupCellWidth, 0);
      gcell.HorizontalAlignment = HorizontalAlignment.Center;
      wrow.AddChild(gcell);
      var wbar = MakeBar(HudStyle, GameTheme.Hud.CdReady, new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.CooldownBarHeight));
      wbar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      wbar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      wrow.AddChild(wbar);
      this.WpnGroupBoxes[0].AddChild(wrow);
      this.WpnGroupCells[wi] = gcell; this.WpnLabels[wi] = wlab;
      this.WpnBars[wi] = wbar; this.WpnRows[wi] = wrow;
    }
    // No controls hint line (owner: remove the introductory
    // text) - the panel ends at the last weapon row; the
    // orders feed rides under it (built above).

    // -- Right: target + own systems readouts, in one
    // semi-transparent wrapper panel (owner, 2026-12-15),
    // styled like a weapon group panel from [target]
    // target_panel_*. The header width shrinks by the
    // wrapper's side padding so the section keeps its
    // dashboard width (bars 248 to 234px at the defaults);
    // the wrapper itself stays up for the readouts when
    // no target is shown - only the header row hides.
    var targetWrapper = MakeGroupPanel(GameTheme.Target.TargetPanelFill, GameTheme.Target.TargetPanelPaddingX,
      GameTheme.Target.TargetPanelPaddingY, GameTheme.Target.TargetPanelCornerRadius);
    targetWrapper.CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0);
    this.PanelTarget.AddChild(targetWrapper);
    var rightBox = new VBoxContainer();
    rightBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    targetWrapper.AddChild(rightBox);
    // The enemy target's icon header (owner, 2026-12-14):
    // the same framed damage icon as the team side, left of
    // the title and hull/shield bars; shown and hidden
    // whole with the target (UpdateHud).
    float targetHeaderWidth = GameTheme.Hud.DashboardWidth - 2f * GameTheme.Target.TargetPanelPaddingX;
    var (targetRow, enemyTitle, enemyHull, enemyShield, targetIcon) = BuildRiderHeader(TargetStyle, TargetIconStyle,
      GameTheme.Target.MainHealthFontSize, GameTheme.Target.EnemyText,
      GameTheme.Target.EnemyBarFill, GameTheme.Target.ShieldFill,
      GameTheme.Hud.MainBarHeight, GameTheme.Hud.ShieldBarHeight, targetHeaderWidth);
    rightBox.AddChild(targetRow);
    this.TargetHeader = targetRow;
    this.LblEnemyHp = enemyTitle;
    this.BarEnemy = enemyHull;
    this.BarEnemyShield = enemyShield;
    this.TargetIcon = targetIcon;
    // Second opponent (free-for-all): a compact readout under
    // the primary target's. Hidden when the foe is not fielded
    // (the precision test modes).
    this.LblFoeHp = MakeLabel(TargetStyle, GameTheme.Target.ReadoutFontSize, GameTheme.Target.EnemyText);
    rightBox.AddChild(this.LblFoeHp);
    this.BarFoe = MakeBar(TargetStyle, GameTheme.Target.FoeBarFill, new Vector2(targetHeaderWidth, GameTheme.Target.FoeBarHeight));
    rightBox.AddChild(this.BarFoe);
    this.LblRange = MakeLabel(TargetStyle, GameTheme.Target.ReadoutFontSize, GameTheme.Target.ReadoutText);
    rightBox.AddChild(this.LblRange);
    this.LblReticle = MakeLabel(TargetStyle, GameTheme.Target.ReadoutFontSize, GameTheme.Target.ReadoutText);
    rightBox.AddChild(this.LblReticle);
    this.LblSpeed = MakeLabel(TargetStyle, GameTheme.Target.ReadoutFontSize, GameTheme.Target.ReadoutText);
    rightBox.AddChild(this.LblSpeed);
    // No LEGS line in this panel (owner, 2026-11-22: the
    // "Legs: OK" readout is removed).

  }
  private void BuildHudDialogs(CanvasLayer layer)
  {
    // Leave-game confirmation (owner): Esc opens it, the
    // sim pauses behind it, YES exits the match. Styled
    // after the owner's reference: dark panel, white corner
    // brackets, white text, flat YES (dark) / NO (white)
    // buttons with NO as the safe default.
    this.LeaveDialog = new LeaveOverlay();
    this.LeaveDialog.LeaveRequested += this.OnLeaveConfirmed;
    this.LeaveDialog.Hidden += () => { if (this.GetTree().Paused) { this.GetTree().Paused = false; } this.RecaptureMouse(); };
    layer.AddChild(this.LeaveDialog);

    // The mission-end screen: RETURN performs the same
    // exit as the leave popup's YES (OnLeaveConfirmed
    // unpauses first). No Hidden handler - it cannot be
    // dismissed any other way.
    this.EndDialog = new MissionEndOverlay();
    this.EndDialog.LeaveRequested += this.OnLeaveConfirmed;
    layer.AddChild(this.EndDialog);

    // The controls screen rides the same contract too.
    this.ControlsDialog = new ControlsOverlay();
    this.ControlsDialog.Hidden += () => { if (this.GetTree().Paused) { this.GetTree().Paused = false; } this.RecaptureMouse(); };
    layer.AddChild(this.ControlsDialog);

    // The team and reputation screens ride the same contract.
    this.TeamDialog = new TeamOverlay();
    this.TeamDialog.LeaderChosen += slot => this.SetLeader(slot);
    this.TeamDialog.Hidden += () => { if (this.GetTree().Paused) { this.GetTree().Paused = false; } this.RecaptureMouse(); };
    layer.AddChild(this.TeamDialog);

    this.ReputationDialog = new ReputationOverlay();
    this.ReputationDialog.Hidden += () => { if (this.GetTree().Paused) { this.GetTree().Paused = false; } this.RecaptureMouse(); };
    layer.AddChild(this.ReputationDialog);

    // Death banner.
    this.Banner = MakeLabel(HudStyle, GameTheme.Hud.BannerFontSize, Colors.White);
    this.Banner.SetAnchorsPreset(Control.LayoutPreset.Center);
    this.Banner.OffsetLeft = -GameTheme.Hud.BannerHalfWidth; this.Banner.OffsetTop = GameTheme.Hud.BannerTop;
    this.Banner.OffsetRight = GameTheme.Hud.BannerHalfWidth; this.Banner.OffsetBottom = GameTheme.Hud.BannerBottom;
    this.Banner.HorizontalAlignment = HorizontalAlignment.Center;
    this.Banner.Visible = false;
    layer.AddChild(this.Banner);
    this.BannerSub = MakeLabel(HudStyle, GameTheme.Hud.BannerSubFontSize, GameTheme.Hud.BannerSubText);
    this.BannerSub.Text = "press R to reset";
    this.BannerSub.SetAnchorsPreset(Control.LayoutPreset.Center);
    this.BannerSub.OffsetLeft = -GameTheme.Hud.BannerHalfWidth; this.BannerSub.OffsetTop = GameTheme.Hud.BannerSubTop;
    this.BannerSub.OffsetRight = GameTheme.Hud.BannerHalfWidth; this.BannerSub.OffsetBottom = GameTheme.Hud.BannerSubBottom;
    this.BannerSub.HorizontalAlignment = HorizontalAlignment.Center;
    this.BannerSub.Visible = false;
    layer.AddChild(this.BannerSub);
  }
}
