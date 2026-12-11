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
    l.AddThemeColorOverride("font_shadow_color", GameTheme.Hud.LabelShadow);
    l.AddThemeConstantOverride("shadow_offset_x", GameTheme.Hud.LabelShadowOffset);
    l.AddThemeConstantOverride("shadow_offset_y", GameTheme.Hud.LabelShadowOffset);
    return l;
  }

  // No base markers at all (owner, 2026-11-11: the enemy
  // marker went in round 2, 'remove Home base indicator'
  // in round 3 - the projected base labels are gone).

  // Team HP rows inside the health panel (owner, 2026-11-14):
  // one compact name + bar block per NPC teammate, stacked
  // under the player's own block in the same idiom.
  private readonly (Label Lab, ProgressBar Bar, VBoxContainer Box)[] TeamHpRows =
      new (Label, ProgressBar, VBoxContainer)[GameTheme.Hud.MaxTeamHpRows];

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

  // The active-weapon marker: a triangle drawn centered in
  // its own rect (which is the cooldown bar's exact box), so
  // its center is the bar's center by construction.

  private void BuildRadar(CanvasLayer layer)
  {
    this.PanelRadar = new ChromePanel { Accent = GameTheme.Hud.HudCyan };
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
    var radarBox = new VBoxContainer();
    radarBox.AddThemeConstantOverride("separation", GameTheme.Hud.RadarBoxSeparation);
    this.PanelRadar.AddChild(radarBox);
    radarBox.AddChild(PanelHeader("", IconKind.Radar, GameTheme.Hud.HudCyan)); // owner, 2026-11-27: no RADAR label - the icon alone heads the panel
    this.Radar = new RadarView
    {
      Player = this.Player,
      Enemy = this.Enemy,
      CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.DashboardWidth),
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
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelHealth.AddChild(leftBox);
    leftBox.AddChild(PanelHeader("STATUS", IconKind.Status, GameTheme.Hud.HudCyan));
    leftBox.AddChild(PanelDivider(GameTheme.Hud.HudCyan));
    this.LblPlayerHp = MakeLabel(GameTheme.Hud.MainHealthFontSize, GameTheme.Hud.HealthText);
    leftBox.AddChild(this.LblPlayerHp);
    this.BarPlayer = MakeBar(GameTheme.Hud.HealthFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight));
    leftBox.AddChild(this.BarPlayer);
    this.BarPlayerShield = MakeBar(GameTheme.Hud.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight / 2f));
    leftBox.AddChild(this.BarPlayerShield);
    var grid = new GridContainer { Columns = GameTheme.Hud.PartGridColumns };
    grid.AddThemeConstantOverride("h_separation", GameTheme.Hud.PartGridHSeparation);
    grid.AddThemeConstantOverride("v_separation", GameTheme.Hud.PartGridVSeparation);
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
      cell.AddThemeConstantOverride("separation", GameTheme.Hud.CompactRowSeparation);
      var lab = MakeLabel(GameTheme.Hud.PartLabelFontSize, GameTheme.Hud.PartText);
      lab.Text = name;
      cell.AddChild(lab);
      var bar = MakeBar(GameTheme.Hud.PartFill,
        new Vector2(GameTheme.Hud.PartBarWidth, GameTheme.Hud.PartBarHeight)); // 4 cells + gaps = the 300 dashboard width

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
      tbox.AddThemeConstantOverride("separation", GameTheme.Hud.CompactRowSeparation);
      var tlab = MakeLabel(GameTheme.Hud.TeamHpFontSize, GameTheme.Hud.HealthText);
      tbox.AddChild(tlab);
      var tbar = MakeBar(GameTheme.Hud.HealthFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.TeamBarHeight));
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
    var midBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    midBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelWeapons.AddChild(midBox);
    midBox.AddChild(PanelHeader("WEAPONS", IconKind.Weapons, GameTheme.Hud.HudCyan));
    midBox.AddChild(PanelDivider(GameTheme.Hud.HudCyan));
    (Label, ProgressBar, TriMark) CdRow(string name)
    {
      var row = new HBoxContainer();
      row.AddThemeConstantOverride("separation", GameTheme.Hud.CdRowSeparation);
      var lab = MakeLabel(GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.CdLabelNormal);
      lab.Text = name;
      lab.CustomMinimumSize = new Vector2(GameTheme.Hud.ThrustLabelWidth, 0);
      // THRUST row: sized so its bar starts on the weapon bars' line (112 name + digit cell)
      lab.ClipText = true;
      lab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      row.AddChild(lab);
      var bar = MakeBar(GameTheme.Hud.CdNormal, new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.CdBarHeight));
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
      mark.CustomMinimumSize = new Vector2(GameTheme.Hud.TriMarkWidth, GameTheme.Hud.TriMarkHeight);
      mark.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      row.AddChild(mark);
      midBox.AddChild(row);
      return (lab, bar, mark);
    }
    // One row per fitted WEAPON (owner, MW4-style): the
    // group number cell, the weapon's name, and its own
    // cooldown bar. Rows are pooled; UpdateHud fills them
    // in group order.
    for (int wi = 0; wi < GameTheme.World.MaxWeaponRows; wi++)
    {
      var wrow = new HBoxContainer();
      wrow.AddThemeConstantOverride("separation", GameTheme.Hud.WeaponRowSeparation);
      var gcell = MakeLabel(GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.GroupText);
      gcell.CustomMinimumSize = new Vector2(GameTheme.Hud.GroupCellWidth, 0);
      gcell.HorizontalAlignment = HorizontalAlignment.Center;
      wrow.AddChild(gcell);
      var wlab = MakeLabel(GameTheme.Hud.WeaponRowFontSize, GameTheme.Hud.CdLabelNormal);
      wlab.CustomMinimumSize = new Vector2(GameTheme.Hud.WeaponNameWidth, 0); // tight to the longest name (owner: less space before the bar)
      wlab.ClipText = true;
      wlab.HorizontalAlignment = HorizontalAlignment.Right; // panel labels right-aligned (owner, 2026-11-22)
      wrow.AddChild(wlab);
      var wbar = MakeBar(GameTheme.Hud.CdNormal, new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.CdBarHeight));
      wbar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
      wbar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      wrow.AddChild(wbar);
      var wmark = new TriMark { CustomMinimumSize = new Vector2(GameTheme.Hud.TriMarkWidth, GameTheme.Hud.TriMarkHeight) };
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
    var rightBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    rightBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    this.PanelTarget.AddChild(rightBox);
    rightBox.AddChild(PanelHeader("TARGET", IconKind.Target, GameTheme.Hud.HudRed));
    rightBox.AddChild(PanelDivider(GameTheme.Hud.HudRed));
    this.LblEnemyHp = MakeLabel(GameTheme.Hud.MainHealthFontSize, GameTheme.Hud.EnemyText);
    rightBox.AddChild(this.LblEnemyHp);
    this.BarEnemy = MakeBar(GameTheme.Hud.EnemyBarFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight));
    rightBox.AddChild(this.BarEnemy);
    this.BarEnemyShield = MakeBar(GameTheme.Hud.ShieldFill, new Vector2(GameTheme.Hud.DashboardWidth, GameTheme.Hud.MainBarHeight / 2f));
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
