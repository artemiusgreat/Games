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

  private static Label MakeLabel(SectionStyle style, int fontSize, Color col)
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
    var shadow = style.LabelShadowColor;
    float layerAlpha = shadow.A * LabelShadowInnerAlphaShare;
    int spread = Mathf.Max(LabelShadowLayerStep, style.LabelShadowBlur);
    settings.ShadowColor = new Color(shadow.R, shadow.G, shadow.B, layerAlpha);
    settings.ShadowOffset = Vector2.Zero;
    settings.ShadowSize = LabelShadowLayerStep;
    int layer = 0;
    for (int size = LabelShadowLayerStep * 2; size <= spread; size += LabelShadowLayerStep)
    {
      layerAlpha *= LabelShadowAlphaDecay;
      settings.AddStackedShadow();
      settings.SetStackedShadowColor(layer, new Color(shadow.R, shadow.G, shadow.B, layerAlpha));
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
  private readonly (Label Lab, ProgressBar Bar, ProgressBar ShieldBar, VBoxContainer Box)[] TeamHpRows =
      new (Label, ProgressBar, ProgressBar, VBoxContainer)[GameTheme.Team.MaxTeamHpRows];

  private void BuildHud(CanvasLayer layer)
  {
    // ---- Cockpit info blocks in the screen corners (owner:
    // no more bottom dashboard): own rider block over the
    // weapon groups top-left, teammates bottom-left,
    // target/systems bottom-right, radar top-right. Each
    // block is its own panel, fitted to its content every
    // frame (FitCornerPanels).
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

    // Team-command feed, top-left: rides under the weapons
    // block (owner, 2026-11-21 - restored for team orders
    // only; the 2026-11-20 event feed stays removed).
    this.FeedLabel = MakeLabel(HudStyle, GameTheme.Hud.FeedFontSize, GameTheme.Hud.FeedText);
    this.FeedLabel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    this.FeedLabel.OffsetLeft = GameTheme.Hud.FeedLabelLeft; this.FeedLabel.OffsetTop = GameTheme.Hud.FeedLabelTop;
    this.FeedLabel.OffsetRight = GameTheme.Hud.FeedLabelRight; this.FeedLabel.OffsetBottom = GameTheme.Hud.FeedLabelBottom;
    layer.AddChild(this.FeedLabel);

    // Loss messages (owner, 2026-11-25): NOT inside the
    // weapons panel - a free label under it, stacked
    // between the panel and the order feed; FitCornerPanels
    // positions it every frame.
    this.LblWeaponStatus = MakeLabel(HudStyle, GameTheme.Hud.WeaponStatusFontSize, GameTheme.Hud.WeaponStatus);
    this.LblWeaponStatus.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    this.LblWeaponStatus.AutowrapMode = TextServer.AutowrapMode.Word;
    this.LblWeaponStatus.OffsetLeft = GameTheme.Hud.FeedLabelLeft; this.LblWeaponStatus.OffsetTop = GameTheme.Hud.FeedLabelTop;
    this.LblWeaponStatus.OffsetRight = GameTheme.Hud.FeedLabelRight; this.LblWeaponStatus.OffsetBottom = GameTheme.Hud.FeedLabelBottom;
    layer.AddChild(this.LblWeaponStatus);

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
  // weapon groups ([hud] weapon_group_panel_*) and the
  // pods + Thrusters area ([team] pod_panel_*) share this
  // formatting, each tuned from its own section's values.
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

  // The active player's block (owner, 2026-12-14): title,
  // hull and shield bars and the pods + Thrusters panel,
  // at the TOP of the top-left HUD section above the
  // weapon groups; styled from [hud]. The gap to the
  // first weapon group is the weapons column separation
  // (weapon_group_panel_separation), like group to group.
  private void BuildPlayerBlock(VBoxContainer parent)
  {
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    parent.AddChild(leftBox);
    this.LblPlayerHp = MakeLabel(HudStyle, GameTheme.Hud.MainHealthFontSize, GameTheme.Hud.HealthText);
    leftBox.AddChild(this.LblPlayerHp);
    this.BarPlayer = MakeBar(HudStyle, GameTheme.Hud.HealthFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight));
    leftBox.AddChild(this.BarPlayer);
    this.BarPlayerShield = MakeBar(HudStyle, GameTheme.Hud.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.ShieldBarHeight));
    leftBox.AddChild(this.BarPlayerShield);
    // Each part/pod on its own line (owner, 2026-12-14):
    // label + full-width bar rows stacked vertically, in
    // place of the old four-across grid. The shared panel
    // separation is the row gap. The pods + Thrusters area
    // is formatted like a weapon group (owner, 2026-12-14):
    // the same semi-transparent panel, reusing the
    // weapon_group_panel_* theme values so both areas stay
    // in sync at the same starting values; [hud]
    // pod_panel_* now tunes it separately. The player
    // title/HP/shield above stay outside this panel.
    var partPanel = MakeGroupPanel(GameTheme.Hud.PodPanelFill, GameTheme.Hud.PodPanelPaddingX,
      GameTheme.Hud.PodPanelPaddingY, GameTheme.Hud.PodPanelCornerRadius);
    leftBox.AddChild(partPanel);
    var partRows = new VBoxContainer();
    // One vertical rhythm for every semi-transparent
    // panel row (owner; keys in theme.ini).
    partRows.AddThemeConstantOverride("separation", GameTheme.Hud.PanelRowSeparation);
    partPanel.AddChild(partRows);
    // Only the destroyable slots earn a row (owner,
    // 2026-12-07): head and legs never detach - a wrecked
    // head would mean a dead pilot - so their HP is not
    // shown. A slot the chassis lacks hides itself in
    // UpdatePartCells, as before.
    foreach (var (id, name) in new[]
    {
            (PartId.ArmL, "Arm L"), (PartId.ArmR, "Arm R"), (PartId.PodL, "Pod L"),
            (PartId.PodR, "Pod R"), (PartId.Torso, "Torso"),
        })
    {
      var row = new HBoxContainer();
      row.AddThemeConstantOverride("separation", GameTheme.Hud.PartRowSeparation);
      var lab = MakeLabel(HudStyle, GameTheme.Hud.PartLabelFontSize, GameTheme.Hud.PartText);
      lab.Text = name;
      // Label column sized to match cooldown bars (theme.ini).
      lab.CustomMinimumSize = new Vector2(GameTheme.Hud.PartLabelWidth, GameTheme.Hud.PanelRowHeight);
      lab.ClipText = true;
      // Right-aligned in the label column, like the
      // weapon labels (owner, 2026-12-14).
      lab.HorizontalAlignment = HorizontalAlignment.Right;
      lab.VerticalAlignment = VerticalAlignment.Center;
      row.AddChild(lab);
      var bar = MakeBar(HudStyle, GameTheme.Hud.PartFill,
        new Vector2(GameTheme.Hud.PartBarWidth, GameTheme.Hud.PartBarHeight));
      bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      row.AddChild(bar);
      partRows.AddChild(row);
      this.PartCells[id] = (lab, bar);
    }
    // Thrusters close the player's own block:
    // the same label column as the part lines, so its
    // bar starts and ends on their lines. Hidden whole
    // when thrusters are not fitted (UpdateThrusterRow).
    var thrRow = new HBoxContainer();
    thrRow.AddThemeConstantOverride("separation", GameTheme.Hud.PartRowSeparation);
    // Same font size as the pod labels, right-aligned in
    // the same column (owner, 2026-12-14).
    this.LblThr = MakeLabel(HudStyle, GameTheme.Hud.PartLabelFontSize, GameTheme.Hud.ThrusterLabelText);
    this.LblThr.Text = "Thrusters";
    this.LblThr.CustomMinimumSize = new Vector2(GameTheme.Hud.PartLabelWidth, GameTheme.Hud.PanelRowHeight);
    this.LblThr.ClipText = true;
    this.LblThr.HorizontalAlignment = HorizontalAlignment.Right;
    this.LblThr.VerticalAlignment = VerticalAlignment.Center;
    thrRow.AddChild(this.LblThr);
    this.CdBarThr = MakeBar(HudStyle, GameTheme.Hud.ThrusterCharging,
      new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.ThrusterBarHeight));
    this.CdBarThr.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    this.CdBarThr.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    thrRow.AddChild(this.CdBarThr);
    partRows.AddChild(thrRow);
    this.RowThr = thrRow;
  }

  // Teammate blocks stay bottom-left in the [team]
  // section (owner, 2026-12-14): name line + hull/shield
  // bars each, filled per frame in UpdateHud; hidden
  // while the team is solo.
  private void BuildTeamPanel()
  {
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelHealth.AddChild(leftBox);
    for (int i = 0; i < this.TeamHpRows.Length; i++)
    {
      var tbox = new VBoxContainer();
      // Team blocks keep the panel rhythm (owner,
      // 2026-12-13): label, hull and shield gaps match
      // the player's own hull-to-shield margin.
      tbox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
      var tlab = MakeLabel(TeamStyle, GameTheme.Team.TeamHpFontSize, GameTheme.Team.HealthText);
      tbox.AddChild(tlab);
      var tbar = MakeBar(TeamStyle, GameTheme.Team.TeamHullFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Team.TeamBarHeight));
      tbox.AddChild(tbar);
      var tshield = MakeBar(TeamStyle, GameTheme.Team.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Team.TeamBarHeight));
      tbox.AddChild(tshield);
      tbox.Visible = false;
      leftBox.AddChild(tbox);
      this.TeamHpRows[i] = (tlab, tbar, tshield, tbox);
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
    // Player block first, weapon groups under it (owner,
    // 2026-12-14).
    this.BuildPlayerBlock(midBox);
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
      var wlab = MakeLabel(HudStyle, GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.CdLabelNormal);
      wlab.CustomMinimumSize = new Vector2(GameTheme.Hud.WeaponNameWidth, GameTheme.Hud.PanelRowHeight); // tight to longest name
      wlab.ClipText = true;
      wlab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      wrow.AddChild(wlab);
      var gcell = MakeLabel(HudStyle, GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.GroupText);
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
    // text) - the panel ends at the last weapon row. The loss
    // messages moved OUT of the panel (owner, 2026-11-25):
    // LblWeaponStatus is a free label under it, built above.

    // -- Right: target + own systems readouts.
    var rightBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    rightBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelTarget.AddChild(rightBox);
    this.LblEnemyHp = MakeLabel(TargetStyle, GameTheme.Target.MainHealthFontSize, GameTheme.Target.EnemyText);
    rightBox.AddChild(this.LblEnemyHp);
    this.BarEnemy = MakeBar(TargetStyle, GameTheme.Target.EnemyBarFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight));
    rightBox.AddChild(this.BarEnemy);
    this.BarEnemyShield = MakeBar(TargetStyle, GameTheme.Target.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.ShieldBarHeight));
    rightBox.AddChild(this.BarEnemyShield);
    // Second opponent (free-for-all): a compact readout under
    // the primary target's. Hidden when the foe is not fielded
    // (the precision test modes).
    this.LblFoeHp = MakeLabel(TargetStyle, GameTheme.Target.ReadoutFontSize, GameTheme.Target.EnemyText);
    rightBox.AddChild(this.LblFoeHp);
    this.BarFoe = MakeBar(TargetStyle, GameTheme.Target.FoeBarFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Target.FoeBarHeight));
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
