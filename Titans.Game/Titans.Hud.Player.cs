using Godot;
using Titans.Definitions;

namespace Titans;

// Active player's HUD block (split out of Titans.Hud.cs
// for the file-size cap): the framed rider icon header on
// top of the team section (bottom-left, owner 2026-12-14),
// and the Thrusters panel that stayed top-left with the
// weapon groups.
public partial class Titans
{
  // The active player's block (owner, 2026-12-14 Option B;
  // moved on top of the team section, bottom-left, later
  // the same day once every member had an icon): the framed
  // damage icon header, styled from [team] like the
  // teammate blocks under it. The part/pod bars panel is
  // gone - this header replaces it.
  private void BuildPlayerBlock(VBoxContainer parent)
  {
    float headerWidth = GameTheme.Hud.DashboardWidth - 2f * GameTheme.Team.RiderPanelPaddingX;
    var (row, title, hull, shield, icon) = BuildRiderHeader(TeamStyle, PlayerIconStyle,
      GameTheme.Team.MainHealthFontSize, GameTheme.Team.HealthText,
      GameTheme.Team.TeamHullFill, GameTheme.Team.ShieldFill,
      GameTheme.Hud.MainBarHeight, GameTheme.Hud.ShieldBarHeight, headerWidth);
    // The active rider's own semi-transparent wrapper,
    // like each teammate's (owner, 2026-12-15).
    var wrapper = MakeGroupPanel(GameTheme.Team.RiderPanelFill, GameTheme.Team.RiderPanelPaddingX,
      GameTheme.Team.RiderPanelPaddingY, GameTheme.Team.RiderPanelCornerRadius);
    wrapper.AddChild(row);
    parent.AddChild(wrapper);
    this.LblPlayerHp = title;
    this.BarPlayer = hull;
    this.BarPlayerShield = shield;
    this.PlayerIcon = icon;
  }

  // Thrusters is its own semi-transparent panel section
  // (owner, 2026-12-14), a sibling of the weapon group
  // panels in the top-left weapons column - it stayed
  // top-left when the active header moved to the team
  // section, so the column now starts with it. Same fill,
  // padding and corner radius keys as a weapon group; the
  // panel padding is what keeps its bar on the panel bars'
  // start and end lines (189px at the defaults). Hidden
  // whole, panel included, when thrusters are not fitted
  // (UpdateThrusterRow).
  private void BuildThrusterPanel(VBoxContainer parent)
  {
    var thrPanel = MakeGroupPanel(GameTheme.Hud.WeaponGroupPanelFill, GameTheme.Hud.WeaponGroupPanelPaddingX,
      GameTheme.Hud.WeaponGroupPanelPaddingY, GameTheme.Hud.WeaponGroupPanelCornerRadius);
    parent.AddChild(thrPanel);
    var thrRow = new HBoxContainer();
    thrRow.AddThemeConstantOverride("separation", GameTheme.Hud.ThrusterRowSeparation);
    thrPanel.AddChild(thrRow);
    this.LblThr = MakeLabel(HudStyle, GameTheme.Hud.ThrusterLabelFontSize, GameTheme.Hud.ThrusterLabelText, shadow: false);
    this.LblThr.Text = "Thrusters";
    this.LblThr.CustomMinimumSize = new Vector2(GameTheme.Hud.ThrusterLabelWidth, GameTheme.Hud.PanelRowHeight);
    this.LblThr.ClipText = true;
    this.LblThr.HorizontalAlignment = HorizontalAlignment.Right;
    this.LblThr.VerticalAlignment = VerticalAlignment.Center;
    thrRow.AddChild(this.LblThr);
    this.CdBarThr = MakeBar(HudStyle, GameTheme.Hud.ThrusterCharging,
      new Vector2(GameTheme.Hud.CdBarMinWidth, GameTheme.Hud.ThrusterBarHeight));
    this.CdBarThr.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    this.CdBarThr.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    thrRow.AddChild(this.CdBarThr);
    this.RowThr = thrPanel;
  }
}
