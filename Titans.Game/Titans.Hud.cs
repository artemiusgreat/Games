using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{
  private static FontFile HudFont; // IBM Plex Mono Medium, loaded once

  private static Label MakeLabel(int fontSize, Color col)
  {
    var l = new Label { Text = "" };
    // Dashboard text is BOLDER than the game's default
    // (owner): every HUD label renders in Open Sans Semibold
    // (the game-wide font change, 2026-11-13 - it succeeds
    // Plex Mono Medium in this role).
    HudFont ??= GD.Load<FontFile>(Paths.OpenSansSemiBold);
    if (HudFont != null)
    {
      l.AddThemeFontOverride("font", HudFont);
    }

    l.AddThemeFontSizeOverride("font_size", fontSize);
    l.AddThemeColorOverride("font_color", col);
    // Dashboard text carries a hard shadow (owner: HUD text
    // washed out against bright ground without one).
    l.AddThemeColorOverride("font_shadow_color", LabelShadowColor);
    l.AddThemeConstantOverride("shadow_offset_x", LabelShadowOffset);
    l.AddThemeConstantOverride("shadow_offset_y", LabelShadowOffset);
    return l;
  }

  // No base markers at all (owner, 2026-11-11: the enemy
  // marker went in round 2, 'remove Home base indicator'
  // in round 3 - the projected base labels are gone).

  // Team HP rows inside the health panel (owner, 2026-11-14):
  // one compact name + bar block per NPC teammate, stacked
  // under the player's own block in the same idiom.
  private readonly (Label Lab, ProgressBar Bar, VBoxContainer Box)[] TeamHpRows =
      new (Label, ProgressBar, VBoxContainer)[MaxTeamHpRows];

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
        BgColor = PanelFillTransparent,
        ContentMarginLeft = PanelContentMarginX,
        ContentMarginRight = PanelContentMarginX,
        ContentMarginTop = PanelContentMarginY,
        ContentMarginBottom = PanelContentMarginY,
      };
      p.AddThemeStyleboxOverride("panel", sb);
      layer.AddChild(p);
      return p;
    }
    this.PanelWeapons = CornerPanel(Control.LayoutPreset.TopLeft, HudCyan);
    this.PanelHealth = CornerPanel(Control.LayoutPreset.BottomLeft, HudCyan);
    this.PanelTarget = CornerPanel(Control.LayoutPreset.BottomRight, HudRed);

    // Team-command feed, top-left: rides under the weapons
    // block (owner, 2026-11-21 - restored for team orders
    // only; the 2026-11-20 event feed stays removed).
    this.FeedLabel = MakeLabel(FeedFontSize, FeedTextColor);
    this.FeedLabel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    this.FeedLabel.OffsetLeft = FeedLabelLeft; this.FeedLabel.OffsetTop = FeedLabelTop;
    this.FeedLabel.OffsetRight = FeedLabelRight; this.FeedLabel.OffsetBottom = FeedLabelBottom;
    layer.AddChild(this.FeedLabel);

    // Loss messages (owner, 2026-11-25): NOT inside the
    // weapons panel - a free label under it, stacked
    // between the panel and the order feed; FitCornerPanels
    // positions it every frame.
    this.LblWeaponStatus = MakeLabel(WeaponStatusFontSize, WeaponStatusColor);
    this.LblWeaponStatus.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    this.LblWeaponStatus.AutowrapMode = TextServer.AutowrapMode.Word;
    this.LblWeaponStatus.OffsetLeft = FeedLabelLeft; this.LblWeaponStatus.OffsetTop = FeedLabelTop;
    this.LblWeaponStatus.OffsetRight = FeedLabelRight; this.LblWeaponStatus.OffsetBottom = FeedLabelBottom;
    layer.AddChild(this.LblWeaponStatus);

    // Radar, top-right (owner): a SQUARE semi-transparent
    // panel the same width as the range/speed block below
    // it, with the exit popup's white corner brackets. The
    // scope stays circular and north-up inside it.
    this.BuildRadar(layer);
    this.BuildHealthPanel();
    this.BuildWeaponRows();
    this.BuildHudDialogs(layer);
  }



  // HUD accent colours for the panel chrome (owner's example,
  // 2026-11-22): cyan for own-side panels, red for the target.
  private static readonly Color HudCyan = new(0.30f, 0.80f, 0.95f);
  private static readonly Color HudRed = new(1.0f, 0.35f, 0.22f);

  // Shared dashboard colours (Stage B, 2026-11-26: the
  // repeated look-and-feel recipes get one home each; every
  // value is EXACTLY the inline value it replaces).
  private static readonly Color LabelShadowColor = new(0f, 0f, 0f, 0.9f);
  private static readonly Color PanelFillTransparent = new(0, 0, 0, 0);
  private static readonly Color FeedTextColor = new(0.98f, 0.88f, 0.62f);
  private static readonly Color HeaderTextColor = new(0.90f, 0.96f, 1.0f);
  private static readonly Color HealthTextColor = new(0.85f, 0.95f, 0.85f);
  private static readonly Color HealthFillColor = new(0.3f, 0.85f, 0.32f);
  private static readonly Color ShieldFillColor = new(0.45f, 0.7f, 1f); // steel blue: the shield line under the green hull
  private static readonly Color PartTextColor = new(0.75f, 0.8f, 0.85f);
  private static readonly Color PartFillColor = new(0.45f, 0.75f, 0.5f);
  private static readonly Color GroupTextColor = new(0.62f, 0.85f, 0.95f);
  private static readonly Color EnemyTextColor = new(0.98f, 0.85f, 0.8f);
  private static readonly Color ReadoutTextColor = new(0.85f, 0.88f, 0.9f);
  private static readonly Color MarkerTextColor = new(1f, 0.95f, 0.6f);
  private static readonly Color SelectedTextColor = new(1f, 0.85f, 0.3f);
  private static readonly Color ThrusterReadyColor = new(0.35f, 0.9f, 0.75f);
  private static readonly Color PartWarningFillColor = new(0.9f, 0.45f, 0.2f);
  // Popup family (leave / team / controls overlays).
  private static readonly Color OverlayDimColor = new(0f, 0f, 0f, 0.93f);
  private static readonly Color PopupPanelColor = new(0.015f, 0.03f, 0.07f, 0.85f);
  private static readonly Color PopupPanelColorDense = new(0.015f, 0.03f, 0.07f, 0.88f);
  private static readonly Color PopupBorderColor = new(1f, 1f, 1f, 0.18f);
  private static readonly Color PopupGoldColor = new(0.98f, 0.80f, 0.35f);
  private static readonly Color PopupInkColor = new(0.92f, 0.94f, 0.96f);
  private static readonly Color PopupSteelColor = new(0.5f, 0.56f, 0.62f, 0.65f);
  private static readonly Color PopupMutedTextColor = new(0.55f, 0.58f, 0.62f);
  private static readonly Color PopupFaceColor = new(0.08f, 0.11f, 0.17f, 0.95f);
  private static readonly Color CornerBracketColor = new(1f, 1f, 1f, 0.9f);

  // Dashboard layout + behaviour constants (exact values).
  private const float DashboardWidth = 300f;       // the shared panel width (owner)
  private const float PanelContentMarginX = 16f;   // corner-panel inner margins
  private const float PanelContentMarginY = 12f;
  private const float PanelScreenMarginX = 16f;    // corner-panel screen insets (FitCornerPanels)
  private const float PanelScreenMarginY = 14f;
  private const float DividerAccentAlpha = 0.35f;  // PanelDivider's hairline
  private const float PanelAccentBorderAlpha = 0.18f; // ChromePanel's hairline
  private const float FeedLifetimeSeconds = 6f;    // an order line's feed life
                                                   // The feed and weapon-status labels share one rect
                                                   // under the weapons panel (both are positioned from it).
  private const int FeedLabelLeft = 18, FeedLabelTop = 14;
  private const int FeedLabelRight = 560, FeedLabelBottom = 130;
  private static readonly Color WeaponStatusColor = new(1f, 0.42f, 0.32f); // loss-message red
                                                                           // Target frame: padding around the projected box and
                                                                           // the screen-edge clamps (the top margin clears the
                                                                           // top panels).
  private const float TargetFramePad = 6f;
  private const float TargetFrameScreenMargin = 2f;
  private const float TargetFrameTopMargin = 16f;
  private const int FeedMaxLines = 5;              // the feed keeps at most this many
  private const ulong OpeningKeyGuardMsec = 200;   // a popup ignores its opening key this long
  private const float DenyFlashFrequency = 42f;    // the denied-row strobe rate
  private const float ThrusterFullChargeFraction = 0.999f; // charge reads "ready" at this fill
  private const float PartLowHealthFraction = 0.35f;       // a part cell warns below this HP fraction
  private const double HudFlickerChance = 0.38;    // head-loss flicker: dark-frame probability
  private const float HudFlickerAlpha = 0.15f;     // head-loss flicker: dark-frame alpha
  private const float DroopDurationSeconds = 1.5f; // a wreck's droop ease duration
  private const float DroopScale = 0.5f;           // a wreck's droop reaches half the curve's full bend
                                                   // BuildHud layout (exact values): label shadow, font
                                                   // sizes, bar geometry and separations for the corner
                                                   // panels and their rows.
  private const int LabelShadowOffset = 1;
  private const int MaxTeamHpRows = 3;
  private const int FeedFontSize = 15;
  private const int WeaponStatusFontSize = 12;
  private const int RadarBoxSeparation = 8;
  private const int PanelHeaderSeparation = 8;
  private const float HeaderIconSize = 20f;
  private const int HeaderFontSize = 15;
  private const int PanelDividerMargin = 5;
  private const float DividerHeight = 1f;
  private const int PanelColumnSeparation = 4;
  private const int MainHealthFontSize = 16;
  private const float MainBarHeight = 20f;
  private const int PartGridColumns = 4;
  private const int PartGridHSeparation = 10;
  private const int PartGridVSeparation = 3;
  private const int CompactRowSeparation = 1;
  private const int PartLabelFontSize = 10;
  private const float PartBarWidth = 67f;
  private const float PartBarHeight = 8f;
  private const int TeamHpFontSize = 13;
  private const float TeamBarHeight = 12f;
  private const int CdRowSeparation = 8;
  private const int WeaponRowFontSize = 14;
  private const float ThrustLabelWidth = 136f;
  private const float CdBarMinWidth = 100f;
  private const float CdBarHeight = 13f;
  private const float TriMarkWidth = 16f;
  private const float TriMarkHeight = 13f;
  private const int WeaponRowSeparation = 6;
  private const float GroupCellWidth = 20f;
  private const float WeaponNameWidth = 112f;
  private const int ReadoutFontSize = 13;
  private const float FoeBarHeight = 12f;
  private static readonly Color EnemyBarFillColor = new(0.88f, 0.3f, 0.24f);
  private static readonly Color FoeBarFillColor = new(0.88f, 0.45f, 0.24f);
  private const int BannerFontSize = 46;
  private const float BannerHalfWidth = 450f;
  private const float BannerTop = -150f;
  private const float BannerBottom = -90f;
  private const int BannerSubFontSize = 19;
  private static readonly Color BannerSubTextColor = new(0.9f, 0.9f, 0.9f);
  private const float BannerSubTop = -84f;
  private const float BannerSubBottom = -56f;
  // Radar ranges (the RadarView's Range): missions read
  // wider than the arena.
  private const float RadarMissionRange = 600f;
  private const float RadarArenaRange = 160f;
  // Popup family shared geometry (leave / team / controls).
  private const int PopupBorderWidth = 1;
  private const int PopupTitleFontSize = 21;
  private const int PopupBodyFontSize = 13;
  private const int PopupContentSeparation = 10;
  private const float PopupContentSideMargin = 30f;
  private const float PopupFrameOutset = 7f; // the corner frame stands this far proud of the panel
                                             // FitCornerPanels: the status/feed stack under the
                                             // weapons panel.
  private const float FeedTopGap = 10f;
  private const float StatusLabelLeft = 18f;
  private const float StatusTopGap = 8f;
  private const float FeedAfterStatusGap = 8f;
  private const float RunIndicatorMinSpeed = 0.5f; // the SPEED line's RUN suffix threshold

  // The active-weapon marker: a triangle drawn centered in
  // its own rect (which is the cooldown bar's exact box), so
  // its center is the bar's center by construction.

  private void BuildRadar(CanvasLayer layer)
  {
    this.PanelRadar = new ChromePanel { Accent = HudCyan };
    this.PanelRadar.SetAnchorsPreset(Control.LayoutPreset.TopRight);
    var rsb = new StyleBoxFlat
    {
      BgColor = PanelFillTransparent,
      ContentMarginLeft = PanelContentMarginX,
      ContentMarginRight = PanelContentMarginX,
      ContentMarginTop = PanelContentMarginY,
      ContentMarginBottom = PanelContentMarginY,
    };
    this.PanelRadar.AddThemeStyleboxOverride("panel", rsb);
    layer.AddChild(this.PanelRadar);
    var radarBox = new VBoxContainer();
    radarBox.AddThemeConstantOverride("separation", RadarBoxSeparation);
    this.PanelRadar.AddChild(radarBox);
    radarBox.AddChild(PanelHeader("", IconKind.Radar, HudCyan)); // owner, 2026-11-27: no RADAR label - the icon alone heads the panel
    this.Radar = new RadarView
    {
      Player = this.Player,
      Enemy = this.Enemy,
      CustomMinimumSize = new Vector2(DashboardWidth, DashboardWidth),
      Range = WorldConfig.IsMission ? RadarMissionRange : RadarArenaRange
    };
    this.Radar.MouseFilter = Control.MouseFilterEnum.Ignore;
    radarBox.AddChild(this.Radar);
    // No outer corner-bracket frame around the radar
    // (owner, 2026-11-11 round 4: 'remove one external
    // border around radar') - the panel's own border is
    // the only frame now.
    this.CurrentTargetFrame = new TargetFrame { MouseFilter = Control.MouseFilterEnum.Ignore };
    this.CurrentTargetFrame.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    layer.AddChild(this.CurrentTargetFrame);


  }

  private void BuildHealthPanel()
  {

    // -- Left: own rider integrity + per-part status grid.
    // the shared dashboard width (owner: all panels match the target block)
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", PanelColumnSeparation);
    this.PanelHealth.AddChild(leftBox);
    leftBox.AddChild(PanelHeader("STATUS", IconKind.Status, HudCyan));
    leftBox.AddChild(PanelDivider(HudCyan));
    this.LblPlayerHp = MakeLabel(MainHealthFontSize, HealthTextColor);
    leftBox.AddChild(this.LblPlayerHp);
    this.BarPlayer = MakeBar(HealthFillColor, new Vector2(DashboardWidth, MainBarHeight));
    leftBox.AddChild(this.BarPlayer);
    this.BarPlayerShield = MakeBar(ShieldFillColor, new Vector2(DashboardWidth, MainBarHeight / 2f));
    leftBox.AddChild(this.BarPlayerShield);
    var grid = new GridContainer { Columns = PartGridColumns };
    grid.AddThemeConstantOverride("h_separation", PartGridHSeparation);
    grid.AddThemeConstantOverride("v_separation", PartGridVSeparation);
    leftBox.AddChild(grid);
    // Only the destroyable slots earn a cell (owner,
    // 2026-12-07): head and legs never detach - a wrecked
    // head would mean a dead pilot - so their HP is not
    // shown. A slot the chassis lacks hides itself in
    // UpdatePartCells, as before.
    foreach (var (id, name) in new[]
    {
            (PartId.ArmL, "ARM L"), (PartId.ArmR, "ARM R"), (PartId.PodL, "POD L"),
            (PartId.PodR, "POD R"), (PartId.Torso, "TORSO"),
        })
    {
      var cell = new VBoxContainer();
      cell.AddThemeConstantOverride("separation", CompactRowSeparation);
      var lab = MakeLabel(PartLabelFontSize, PartTextColor);
      lab.Text = name;
      cell.AddChild(lab);
      var bar = MakeBar(PartFillColor, new Vector2(PartBarWidth, PartBarHeight)); // 4 cells + gaps = the 300 dashboard width
      cell.AddChild(bar);
      grid.AddChild(cell);
      this.PartCells[id] = (lab, bar);
    }
    // Teammates under the player's own block (owner,
    // 2026-11-14): name line + pool bar each, filled per
    // frame in UpdateHud; hidden while the team is solo.
    for (int i = 0; i < this.TeamHpRows.Length; i++)
    {
      var tbox = new VBoxContainer();
      tbox.AddThemeConstantOverride("separation", CompactRowSeparation);
      var tlab = MakeLabel(TeamHpFontSize, HealthTextColor);
      tbox.AddChild(tlab);
      var tbar = MakeBar(HealthFillColor, new Vector2(DashboardWidth, TeamBarHeight));
      tbox.AddChild(tbar);
      tbox.Visible = false;
      leftBox.AddChild(tbox);
      this.TeamHpRows[i] = (tlab, tbar, tbox);
    }


    // -- Center: weapons. The selected row is marked with a pointer
    // and bright text (set in UpdateHud); the hint line teaches the
    // switching scheme in-game.
  }

  private void BuildWeaponRows()
  {
    var midBox = new VBoxContainer { CustomMinimumSize = new Vector2(DashboardWidth, 0) };
    midBox.AddThemeConstantOverride("separation", PanelColumnSeparation);
    this.PanelWeapons.AddChild(midBox);
    midBox.AddChild(PanelHeader("WEAPONS", IconKind.Weapons, HudCyan));
    midBox.AddChild(PanelDivider(HudCyan));
    (Label, ProgressBar, TriMark) CdRow(string name)
    {
      var row = new HBoxContainer();
      row.AddThemeConstantOverride("separation", CdRowSeparation);
      var lab = MakeLabel(WeaponRowFontSize, CdLabelNormal);
      lab.Text = name;
      lab.CustomMinimumSize = new Vector2(ThrustLabelWidth, 0); // THRUST row: sized so its bar starts on the weapon bars' line (112 name + digit cell)
      lab.ClipText = true;
      lab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      row.AddChild(lab);
      var bar = MakeBar(CdNormal, new Vector2(CdBarMinWidth, CdBarHeight));
      bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      // Every bar stretches to the row's right edge (owner:
      // the bars' start and end X must match across rows -
      // a fixed label width plus an expanding bar leaves no
      // per-row drift from longer weapon names).
      bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      row.AddChild(bar);
      // The active-weapon triangle sits at the END of the
      // bar (owner) - a fixed slot after the bar, so rows
      // never shift when the selection moves. It is a DRAWN
      // polygon, not a font glyph: the glyph's ink sat
      // ~1.5px below the bar's center inside its line box
      // however the label was aligned (measured), while the
      // drawn triangle centers on the bar's own box exactly.
      var mark = new TriMark();
      mark.CustomMinimumSize = new Vector2(TriMarkWidth, TriMarkHeight);
      mark.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      row.AddChild(mark);
      midBox.AddChild(row);
      return (lab, bar, mark);
    }
    // One row per fitted WEAPON (owner, MW4-style): the
    // group number cell, the weapon's name, and its own
    // cooldown bar. Rows are pooled; UpdateHud fills them
    // in group order.
    for (int wi = 0; wi < MaxWeaponRows; wi++)
    {
      var wrow = new HBoxContainer();
      wrow.AddThemeConstantOverride("separation", WeaponRowSeparation);
      var gcell = MakeLabel(WeaponRowFontSize, GroupTextColor);
      gcell.CustomMinimumSize = new Vector2(GroupCellWidth, 0);
      gcell.HorizontalAlignment = HorizontalAlignment.Center;
      wrow.AddChild(gcell);
      var wlab = MakeLabel(WeaponRowFontSize, CdLabelNormal);
      wlab.CustomMinimumSize = new Vector2(WeaponNameWidth, 0); // tight to the longest name (owner: less space before the bar)
      wlab.ClipText = true;
      wlab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      wrow.AddChild(wlab);
      var wbar = MakeBar(CdNormal, new Vector2(CdBarMinWidth, CdBarHeight));
      wbar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      wbar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      wrow.AddChild(wbar);
      var wmark = new TriMark { CustomMinimumSize = new Vector2(TriMarkWidth, TriMarkHeight) };
      wmark.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      wrow.AddChild(wmark);
      midBox.AddChild(wrow);
      this.WpnGroupCells[wi] = gcell; this.WpnLabels[wi] = wlab;
      this.WpnBars[wi] = wbar; this.WpnMarks[wi] = wmark; this.WpnRows[wi] = wrow;
    }
    var rowThr = CdRow("Thrusters");
    this.LblThr = rowThr.Item1; this.CdBarThr = rowThr.Item2;
    // No controls hint line (owner: remove the introductory
    // text) - the panel ends at the THRUST row. The loss
    // messages moved OUT of the panel (owner, 2026-11-25):
    // LblWeaponStatus is a free label under it, built above.


    // -- Right: target + own systems readouts.
    var rightBox = new VBoxContainer { CustomMinimumSize = new Vector2(DashboardWidth, 0) };
    rightBox.AddThemeConstantOverride("separation", PanelColumnSeparation);
    this.PanelTarget.AddChild(rightBox);
    rightBox.AddChild(PanelHeader("TARGET", IconKind.Target, HudRed));
    rightBox.AddChild(PanelDivider(HudRed));
    this.LblEnemyHp = MakeLabel(MainHealthFontSize, EnemyTextColor);
    rightBox.AddChild(this.LblEnemyHp);
    this.BarEnemy = MakeBar(EnemyBarFillColor, new Vector2(DashboardWidth, MainBarHeight));
    rightBox.AddChild(this.BarEnemy);
    this.BarEnemyShield = MakeBar(ShieldFillColor, new Vector2(DashboardWidth, MainBarHeight / 2f));
    rightBox.AddChild(this.BarEnemyShield);
    // Second opponent (free-for-all): a compact readout under
    // the primary target's. Hidden when the foe is not fielded
    // (the precision test modes).
    this.LblFoeHp = MakeLabel(ReadoutFontSize, EnemyTextColor);
    rightBox.AddChild(this.LblFoeHp);
    this.BarFoe = MakeBar(FoeBarFillColor, new Vector2(DashboardWidth, FoeBarHeight));
    rightBox.AddChild(this.BarFoe);
    this.LblRange = MakeLabel(ReadoutFontSize, ReadoutTextColor);
    rightBox.AddChild(this.LblRange);
    this.LblReticle = MakeLabel(ReadoutFontSize, ReadoutTextColor);
    rightBox.AddChild(this.LblReticle);
    this.LblSpeed = MakeLabel(ReadoutFontSize, ReadoutTextColor);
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
    this.TeamDialog.LeaveRequested += this.OnLeaveConfirmed;
    this.TeamDialog.Hidden += () => { if (this.GetTree().Paused) { this.GetTree().Paused = false; } this.RecaptureMouse(); };
    layer.AddChild(this.TeamDialog);

    this.ReputationDialog = new ReputationOverlay();
    this.ReputationDialog.Hidden += () => { if (this.GetTree().Paused) { this.GetTree().Paused = false; } this.RecaptureMouse(); };
    layer.AddChild(this.ReputationDialog);

    // Death banner.
    this.Banner = MakeLabel(BannerFontSize, Colors.White);
    this.Banner.SetAnchorsPreset(Control.LayoutPreset.Center);
    this.Banner.OffsetLeft = -BannerHalfWidth; this.Banner.OffsetTop = BannerTop;
    this.Banner.OffsetRight = BannerHalfWidth; this.Banner.OffsetBottom = BannerBottom;
    this.Banner.HorizontalAlignment = HorizontalAlignment.Center;
    this.Banner.Visible = false;
    layer.AddChild(this.Banner);
    this.BannerSub = MakeLabel(BannerSubFontSize, BannerSubTextColor);
    this.BannerSub.Text = "press R to reset";
    this.BannerSub.SetAnchorsPreset(Control.LayoutPreset.Center);
    this.BannerSub.OffsetLeft = -BannerHalfWidth; this.BannerSub.OffsetTop = BannerSubTop;
    this.BannerSub.OffsetRight = BannerHalfWidth; this.BannerSub.OffsetBottom = BannerSubBottom;
    this.BannerSub.HorizontalAlignment = HorizontalAlignment.Center;
    this.BannerSub.Visible = false;
    layer.AddChild(this.BannerSub);
  }
}
