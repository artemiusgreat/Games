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

  private static Label MakeLabel(int fontSize, Color col)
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
    var shadow = GameTheme.Hud.LabelShadowColor;
    float layerAlpha = shadow.A * LabelShadowInnerAlphaShare;
    int spread = Mathf.Max(LabelShadowLayerStep, GameTheme.Hud.LabelShadowBlur);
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
      new (Label, ProgressBar, ProgressBar, VBoxContainer)[GameTheme.Hud.MaxTeamHpRows];

  private void BuildHud(CanvasLayer layer)
  {
    // ---- Cockpit info blocks in the screen corners (owner:
    // no more bottom dashboard): weapon groups top-left, own
    // integrity bottom-left, target/systems bottom-right,
    // radar top-right. Each block is its own panel, fitted to
    // its content every frame (FitCornerPanels).
    PanelContainer CornerPanel(Control.LayoutPreset preset, Color accent)
    {
      var p = new ChromePanel { Accent = accent };
      p.SetAnchorsPreset(preset);
      var sb = new StyleBoxFlat
      {
        BgColor = GameTheme.Hud.PanelFillTransparent,
        ContentMarginLeft = GameTheme.Hud.PanelContentMarginX,
        ContentMarginRight = GameTheme.Hud.PanelContentMarginX,
        ContentMarginTop = GameTheme.Hud.PanelContentMarginY,
        ContentMarginBottom = GameTheme.Hud.PanelContentMarginY,
      };
      p.AddThemeStyleboxOverride("panel", sb);
      layer.AddChild(p);
      return p;
    }
    this.PanelWeapons = CornerPanel(Control.LayoutPreset.TopLeft, GameTheme.Hud.HudCyan);
    this.PanelHealth = CornerPanel(Control.LayoutPreset.BottomLeft, GameTheme.Hud.HudCyan);
    this.PanelTarget = CornerPanel(Control.LayoutPreset.BottomRight, GameTheme.Hud.HudRed);

    // Team-command feed, top-left: rides under the weapons
    // block (owner, 2026-11-21 - restored for team orders
    // only; the 2026-11-20 event feed stays removed).
    this.FeedLabel = MakeLabel(GameTheme.Hud.FeedFontSize, GameTheme.Hud.FeedText);
    this.FeedLabel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    this.FeedLabel.OffsetLeft = GameTheme.Hud.FeedLabelLeft; this.FeedLabel.OffsetTop = GameTheme.Hud.FeedLabelTop;
    this.FeedLabel.OffsetRight = GameTheme.Hud.FeedLabelRight; this.FeedLabel.OffsetBottom = GameTheme.Hud.FeedLabelBottom;
    layer.AddChild(this.FeedLabel);

    // Loss messages (owner, 2026-11-25): NOT inside the
    // weapons panel - a free label under it, stacked
    // between the panel and the order feed; FitCornerPanels
    // positions it every frame.
    this.LblWeaponStatus = MakeLabel(GameTheme.Hud.WeaponStatusFontSize, GameTheme.Hud.WeaponStatus);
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
    this.BuildHealthPanel();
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
  // weapon groups and the pods + Thrusters area share this
  // exact formatting - fill, padding and corner radius all
  // come from the weapon_group_panel_* theme values.
  private static PanelContainer MakeGroupPanel()
  {
    var panel = new PanelContainer();
    var sb = new StyleBoxFlat
    {
      BgColor = GameTheme.Hud.WeaponGroupPanelFill,
      ContentMarginLeft = GameTheme.Hud.WeaponGroupPanelPaddingX,
      ContentMarginRight = GameTheme.Hud.WeaponGroupPanelPaddingX,
      ContentMarginTop = GameTheme.Hud.WeaponGroupPanelPaddingY,
      ContentMarginBottom = GameTheme.Hud.WeaponGroupPanelPaddingY,
      CornerRadiusTopLeft = GameTheme.Hud.WeaponGroupPanelCornerRadius,
      CornerRadiusTopRight = GameTheme.Hud.WeaponGroupPanelCornerRadius,
      CornerRadiusBottomLeft = GameTheme.Hud.WeaponGroupPanelCornerRadius,
      CornerRadiusBottomRight = GameTheme.Hud.WeaponGroupPanelCornerRadius,
    };
    panel.AddThemeStyleboxOverride("panel", sb);
    return panel;
  }

  private void BuildHealthPanel()
  {

    // -- Left: own rider integrity + per-part status lines.
    // the shared dashboard width (owner: all panels match the target block)
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelHealth.AddChild(leftBox);
    this.LblPlayerHp = MakeLabel(GameTheme.Hud.MainHealthFontSize, GameTheme.Hud.HealthText);
    leftBox.AddChild(this.LblPlayerHp);
    this.BarPlayer = MakeBar(GameTheme.Hud.HealthFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight));
    leftBox.AddChild(this.BarPlayer);
    this.BarPlayerShield = MakeBar(GameTheme.Hud.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.ShieldBarHeight));
    leftBox.AddChild(this.BarPlayerShield);
    // Each part/pod on its own line (owner, 2026-12-14):
    // label + full-width bar rows stacked vertically, in
    // place of the old four-across grid. The shared panel
    // separation is the row gap. The pods + Thrusters area
    // is formatted like a weapon group (owner, 2026-12-14):
    // the same semi-transparent panel, reusing the
    // weapon_group_panel_* theme values so both areas stay
    // in sync. The player title/HP/shield above and the
    // team blocks below stay outside this panel.
    var partPanel = MakeGroupPanel();
    leftBox.AddChild(partPanel);
    var partRows = new VBoxContainer();
    partRows.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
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
      row.AddThemeConstantOverride("separation", GameTheme.Hud.CdRowSeparation);
      var lab = MakeLabel(GameTheme.Hud.PartLabelFontSize, GameTheme.Hud.PartText);
      lab.Text = name;
      // One label column for every status row, so the
      // part bars start and end on the same lines.
      lab.CustomMinimumSize = new Vector2(GameTheme.Hud.PartLabelWidth, 0);
      lab.ClipText = true;
      // Right-aligned in the label column, like the
      // weapon labels (owner, 2026-12-14).
      lab.HorizontalAlignment = HorizontalAlignment.Right;
      lab.VerticalAlignment = VerticalAlignment.Center;
      row.AddChild(lab);
      var bar = MakeBar(GameTheme.Hud.PartFill,
        new Vector2(GameTheme.Hud.PartBarWidth, GameTheme.Hud.PartBarHeight));
      bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      row.AddChild(bar);
      partRows.AddChild(row);
      this.PartCells[id] = (lab, bar);
    }
    // Thrusters close the player's own block (owner,
    // 2026-12-14: moved here from the weapons section):
    // the same label column as the part lines, so its
    // bar starts and ends on their lines. Hidden whole
    // when thrusters are not fitted (UpdateThrusterRow).
    var thrRow = new HBoxContainer();
    thrRow.AddThemeConstantOverride("separation", GameTheme.Hud.CdRowSeparation);
    // Same font size as the pod labels, right-aligned in
    // the same column (owner, 2026-12-14).
    this.LblThr = MakeLabel(GameTheme.Hud.PartLabelFontSize, GameTheme.Hud.CdLabelNormal);
    this.LblThr.Text = "Thrusters";
    this.LblThr.CustomMinimumSize = new Vector2(GameTheme.Hud.PartLabelWidth, 0);
    this.LblThr.ClipText = true;
    this.LblThr.HorizontalAlignment = HorizontalAlignment.Right;
    this.LblThr.VerticalAlignment = VerticalAlignment.Center;
    thrRow.AddChild(this.LblThr);
    this.CdBarThr = MakeBar(GameTheme.Hud.CdCharging,
      new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.ThrusterBarHeight));
    this.CdBarThr.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    this.CdBarThr.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    thrRow.AddChild(this.CdBarThr);
    partRows.AddChild(thrRow);
    this.RowThr = thrRow;
    // Teammates under the player's own block (owner,
    // 2026-11-14): name line + pool bar each, filled per
    // frame in UpdateHud; hidden while the team is solo.
    for (int i = 0; i < this.TeamHpRows.Length; i++)
    {
      var tbox = new VBoxContainer();
      // Team blocks use the player block's panel rhythm
      // (owner, 2026-12-13): label, hull and shield gaps
      // match the player's own hull-to-shield margin.
      tbox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
      var tlab = MakeLabel(GameTheme.Hud.TeamHpFontSize, GameTheme.Hud.HealthText);
      tbox.AddChild(tlab);
      var tbar = MakeBar(GameTheme.Hud.TeamHullFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.TeamBarHeight));
      tbox.AddChild(tbar);
      var tshield = MakeBar(GameTheme.Hud.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.TeamBarHeight));
      tbox.AddChild(tshield);
      tbox.Visible = false;
      leftBox.AddChild(tbox);
      this.TeamHpRows[i] = (tlab, tbar, tshield, tbox);
    }


    // -- Center: weapons. The selected group reads yellow
    // (set in UpdateHud); no selection arrow (owner,
    // 2026-12-11).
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
      var panel = MakeGroupPanel();
      panel.Visible = false;
      var box = new VBoxContainer();
      box.AddThemeConstantOverride("separation", GameTheme.Hud.WeaponCooldownRowSeparation);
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
      var wlab = MakeLabel(GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.CdLabelNormal);
      wlab.CustomMinimumSize = new Vector2(GameTheme.Hud.WeaponNameWidth, 0); // tight to the longest name (owner: less space before the bar)
      wlab.ClipText = true;
      wlab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      wrow.AddChild(wlab);
      var gcell = MakeLabel(GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.GroupText);
      gcell.CustomMinimumSize = new Vector2(GameTheme.Hud.GroupCellWidth, 0);
      gcell.HorizontalAlignment = HorizontalAlignment.Center;
      wrow.AddChild(gcell);
      var wbar = MakeBar(GameTheme.Hud.CdReady, new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.CooldownBarHeight));
      wbar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      wbar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      wrow.AddChild(wbar);
      this.WpnGroupBoxes[0].AddChild(wrow);
      this.WpnGroupCells[wi] = gcell; this.WpnLabels[wi] = wlab;
      this.WpnBars[wi] = wbar; this.WpnRows[wi] = wrow;
    }
    // No controls hint line (owner: remove the introductory
    // text) - the panel ends at the last weapon row; the
    // Thrusters line lives in the status section (owner,
    // 2026-12-14). The loss
    // messages moved OUT of the panel (owner, 2026-11-25):
    // LblWeaponStatus is a free label under it, built above.


    // -- Right: target + own systems readouts.
    var rightBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    rightBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelTarget.AddChild(rightBox);
    this.LblEnemyHp = MakeLabel(GameTheme.Hud.MainHealthFontSize, GameTheme.Hud.EnemyText);
    rightBox.AddChild(this.LblEnemyHp);
    this.BarEnemy = MakeBar(GameTheme.Hud.EnemyBarFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight));
    rightBox.AddChild(this.BarEnemy);
    this.BarEnemyShield = MakeBar(GameTheme.Hud.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.ShieldBarHeight));
    rightBox.AddChild(this.BarEnemyShield);
    // Second opponent (free-for-all): a compact readout under
    // the primary target's. Hidden when the foe is not fielded
    // (the precision test modes).
    this.LblFoeHp = MakeLabel(GameTheme.Hud.ReadoutFontSize, GameTheme.Hud.EnemyText);
    rightBox.AddChild(this.LblFoeHp);
    this.BarFoe = MakeBar(GameTheme.Hud.FoeBarFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.FoeBarHeight));
    rightBox.AddChild(this.BarFoe);
    this.LblRange = MakeLabel(GameTheme.Hud.ReadoutFontSize, GameTheme.Hud.ReadoutText);
    rightBox.AddChild(this.LblRange);
    this.LblReticle = MakeLabel(GameTheme.Hud.ReadoutFontSize, GameTheme.Hud.ReadoutText);
    rightBox.AddChild(this.LblReticle);
    this.LblSpeed = MakeLabel(GameTheme.Hud.ReadoutFontSize, GameTheme.Hud.ReadoutText);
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
    this.Banner = MakeLabel(GameTheme.Hud.BannerFontSize, Colors.White);
    this.Banner.SetAnchorsPreset(Control.LayoutPreset.Center);
    this.Banner.OffsetLeft = -GameTheme.Hud.BannerHalfWidth; this.Banner.OffsetTop = GameTheme.Hud.BannerTop;
    this.Banner.OffsetRight = GameTheme.Hud.BannerHalfWidth; this.Banner.OffsetBottom = GameTheme.Hud.BannerBottom;
    this.Banner.HorizontalAlignment = HorizontalAlignment.Center;
    this.Banner.Visible = false;
    layer.AddChild(this.Banner);
    this.BannerSub = MakeLabel(GameTheme.Hud.BannerSubFontSize, GameTheme.Hud.BannerSubText);
    this.BannerSub.Text = "press R to reset";
    this.BannerSub.SetAnchorsPreset(Control.LayoutPreset.Center);
    this.BannerSub.OffsetLeft = -GameTheme.Hud.BannerHalfWidth; this.BannerSub.OffsetTop = GameTheme.Hud.BannerSubTop;
    this.BannerSub.OffsetRight = GameTheme.Hud.BannerHalfWidth; this.BannerSub.OffsetBottom = GameTheme.Hud.BannerSubBottom;
    this.BannerSub.HorizontalAlignment = HorizontalAlignment.Center;
    this.BannerSub.Visible = false;
    layer.AddChild(this.BannerSub);
  }
}
