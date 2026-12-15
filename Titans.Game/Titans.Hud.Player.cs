using Godot;
using Titans.Definitions;

namespace Titans;

// Active player's HUD block (split out of Titans.Hud.cs
// for the file-size cap): the framed rider icon header
// and the Thrusters panel at the top of the top-left
// section, above the weapon groups.
public partial class Titans
{
  // The active player's block (owner, 2026-12-14,
  // Option B): a framed rider silhouette icon on the
  // left spanning the title and the hull/shield bars,
  // the title and bars to its right. The part/pod bars
  // panel is gone - this header replaces it. At the TOP
  // of the top-left HUD section above the weapon groups;
  // styled from [hud]. Thrusters is its own
  // semi-transparent panel section under the header
  // (owner, 2026-12-14), a sibling of the weapon group
  // panels in the weapons column, so the gaps above and
  // below it are the column separation
  // (weapon_group_panel_separation), like group to
  // group.
  private void BuildPlayerBlock(VBoxContainer parent)
  {
    var leftBox = new VBoxContainer { CustomMinimumSize = new Vector2(GameTheme.Hud.DashboardWidth, 0) };
    leftBox.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    parent.AddChild(leftBox);
    // Header row: icon box + gap + title/bars column
    // fill the dashboard width (44 + 8 + 248 = 300 at
    // the theme defaults), so the hull and shield bars
    // end on the same right line as the weapon panels.
    var headerRow = new HBoxContainer();
    headerRow.AddThemeConstantOverride("separation", (int)GameTheme.Hud.RiderIconGap);
    leftBox.AddChild(headerRow);
    var iconFrame = new PanelContainer
    {
      CustomMinimumSize = new Vector2(GameTheme.Hud.RiderIconWidth, GameTheme.Hud.RiderIconHeight),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    var frameSb = new StyleBoxFlat
    {
      BgColor = GameTheme.Hud.WeaponGroupPanelFill,
      BorderColor = GameTheme.Hud.RiderIconFrameColor,
      BorderWidthLeft = GameTheme.Hud.RiderIconFrameWidth,
      BorderWidthRight = GameTheme.Hud.RiderIconFrameWidth,
      BorderWidthTop = GameTheme.Hud.RiderIconFrameWidth,
      BorderWidthBottom = GameTheme.Hud.RiderIconFrameWidth,
      ContentMarginLeft = GameTheme.Hud.RiderIconFrameWidth,
      ContentMarginRight = GameTheme.Hud.RiderIconFrameWidth,
      ContentMarginTop = GameTheme.Hud.RiderIconFrameWidth,
      ContentMarginBottom = GameTheme.Hud.RiderIconFrameWidth,
    };
    iconFrame.AddThemeStyleboxOverride("panel", frameSb);
    headerRow.AddChild(iconFrame);
    // The icon texture is a grey-shaded silhouette; the
    // theme tint sets its cyan. UpdateHud swaps the
    // texture when the active rider changes.
    this.ImgPlayerIcon = new TextureRect
    {
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      Modulate = GameTheme.Hud.RiderIconTint,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    iconFrame.AddChild(this.ImgPlayerIcon);
    float headerTextWidth = GameTheme.Hud.DashboardWidth
      - GameTheme.Hud.RiderIconWidth - GameTheme.Hud.RiderIconGap;
    var headerText = new VBoxContainer();
    headerText.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    headerRow.AddChild(headerText);
    this.LblPlayerHp = MakeLabel(HudStyle, GameTheme.Hud.MainHealthFontSize, GameTheme.Hud.HealthText);
    // The title row takes the icon height left over by
    // the two bars and the two column gaps, so the
    // shield bar bottom lines up with the icon bottom
    // (45 - 8 - 8 - 2 x 4 = 21 at the defaults).
    float titleRowHeight = GameTheme.Hud.RiderIconHeight - GameTheme.Hud.MainBarHeight
      - GameTheme.Hud.ShieldBarHeight - 2f * GameTheme.Hud.PanelColumnSeparation;
    this.LblPlayerHp.CustomMinimumSize = new Vector2(headerTextWidth, Mathf.Max(0f, titleRowHeight));
    this.LblPlayerHp.VerticalAlignment = VerticalAlignment.Center;
    headerText.AddChild(this.LblPlayerHp);
    this.BarPlayer = MakeBar(HudStyle, GameTheme.Hud.HealthFill, new Vector2(headerTextWidth, GameTheme.Hud.MainBarHeight));
    headerText.AddChild(this.BarPlayer);
    this.BarPlayerShield = MakeBar(HudStyle, GameTheme.Hud.ShieldFill, new Vector2(headerTextWidth, GameTheme.Hud.ShieldBarHeight));
    headerText.AddChild(this.BarPlayerShield);
    // Thrusters is a separate section inside the same
    // semi-transparent panel as a weapon group (owner,
    // 2026-12-14): same fill, padding and corner radius
    // keys, seated in the weapons column between the
    // header and the first weapon group. The panel
    // padding is what keeps its bar on the panel bars'
    // start and end lines (189px at the defaults).
    // Hidden whole, panel included, when thrusters are
    // not fitted (UpdateThrusterRow).
    var thrPanel = MakeGroupPanel(GameTheme.Hud.WeaponGroupPanelFill, GameTheme.Hud.WeaponGroupPanelPaddingX,
      GameTheme.Hud.WeaponGroupPanelPaddingY, GameTheme.Hud.WeaponGroupPanelCornerRadius);
    parent.AddChild(thrPanel);
    var thrRow = new HBoxContainer();
    thrRow.AddThemeConstantOverride("separation", GameTheme.Hud.ThrusterRowSeparation);
    thrPanel.AddChild(thrRow);
    this.LblThr = MakeLabel(HudStyle, GameTheme.Hud.ThrusterLabelFontSize, GameTheme.Hud.ThrusterLabelText);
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
