using Godot;
using Titans.Definitions;

namespace Titans;

// Active player's HUD block (split out of Titans.Hud.cs
// for the file-size cap): the framed rider icon header
// and the Thrusters panel at the top of the top-left
// section, above the weapon groups.
public partial class Titans
{
  // Icon layer stack, back to front (owner, 2026-12-14:
  // the icon indicates damage per part). Each layer is a
  // front-on render of that part's meshes alone - the
  // RiderParts partition, carved pods included - in the
  // same staging, so the stack reads as the whole rider
  // while every part can tint or vanish on its own.
  private static readonly PartId[] PlayerIconParts =
  {
    PartId.LegL, PartId.LegR, PartId.ArmL, PartId.ArmR, PartId.Torso,
    PartId.Gun, PartId.PodL, PartId.PodR, PartId.Head
  };
  // Layer state codes in PlayerIconLayerStates: a health
  // percent 0..100, or one of these. -1 forces a refresh
  // (rider swap).
  private const int IconLayerHidden = -2;
  private const int IconLayerDestroyed = -3;
  private const int IconLayerPercentScale = 100;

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
    // The icon layers are grey-shaded silhouettes; the
    // theme tints set their colours. UpdatePlayerIcon
    // swaps the textures when the active rider changes
    // and re-tints a layer only when its part state
    // changes.
    var iconStack = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
    iconFrame.AddChild(iconStack);
    for (int i = 0; i < PlayerIconParts.Length; i++)
    {
      var layer = new TextureRect
      {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        Modulate = GameTheme.Hud.RiderIconTint,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      layer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
      iconStack.AddChild(layer);
      this.ImgPlayerIconLayers[i] = layer;
      this.PlayerIconLayerStates[i] = -1;
    }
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


  private static string PlayerIconLayerSuffix(PartId part) => part switch
  {
    PartId.ArmL => "_arm_l.png",
    PartId.ArmR => "_arm_r.png",
    PartId.PodL => "_pod_l.png",
    PartId.PodR => "_pod_r.png",
    PartId.LegL => "_leg_l.png",
    PartId.LegR => "_leg_r.png",
    PartId.Torso => "_torso.png",
    PartId.Head => "_head.png",
    PartId.Gun => "_gun.png",
    _ => "_torso.png",
  };

  // Per-part damage on the icon (owner, 2026-12-14): a
  // part's layer tints from the healthy cyan toward the
  // damaged orange as its health fraction falls; a part
  // that breaks off in the world (arm, pod, waist gun)
  // disappears from the icon too; a wrecked part that
  // stays attached (leg, head) reads as a dark ghost.
  // The torso has no part HP of its own - its fraction
  // is the hull pool, the same source the old part bars
  // used. A layer is touched only when its quantized
  // state changes, so the per-frame cost is nine part
  // lookups and no allocations.
  private void UpdatePlayerIcon()
  {
    if (this.ImgPlayerIconLayers[0] == null || this.PartsPlayer == null)
    {
      return;
    }
    if (this.PlayerIconPath != this.PlayerSpec.IconPath)
    {
      this.PlayerIconPath = this.PlayerSpec.IconPath;
      for (int i = 0; i < PlayerIconParts.Length; i++)
      {
        this.ImgPlayerIconLayers[i].Texture =
          GD.Load<Texture2D>(this.PlayerIconPath + PlayerIconLayerSuffix(PlayerIconParts[i]));
        this.PlayerIconLayerStates[i] = -1;
      }
    }
    for (int i = 0; i < PlayerIconParts.Length; i++)
    {
      int state = this.PlayerIconLayerState(PlayerIconParts[i], out float frac);
      if (state == this.PlayerIconLayerStates[i])
      {
        continue;
      }
      this.PlayerIconLayerStates[i] = state;
      var layer = this.ImgPlayerIconLayers[i];
      layer.Visible = state != IconLayerHidden;
      layer.Modulate = state == IconLayerDestroyed
        ? GameTheme.Hud.RiderIconDestroyedTint
        : GameTheme.Hud.RiderIconDamagedTint.Lerp(GameTheme.Hud.RiderIconTint, frac);
    }
  }

  private int PlayerIconLayerState(PartId partId, out float frac)
  {
    frac = 1f;
    if (partId == PartId.Torso)
    {
      frac = this.PlayerSpec.MaxHp > 0f
        ? Mathf.Clamp(this.HpPlayer / this.PlayerSpec.MaxHp, 0f, 1f) : 0f;
      return (int)(frac * IconLayerPercentScale);
    }
    var part = this.PartsPlayer.GetPart(partId);
    if (part == null)
    {
      return IconLayerHidden;
    }
    if (part.Destroyed)
    {
      // Legs and head wreck in place; everything else
      // breaks off and leaves the icon with the world.
      return partId is PartId.LegL or PartId.LegR or PartId.Head
        ? IconLayerDestroyed : IconLayerHidden;
    }
    frac = part.MaxHp > 0f ? Mathf.Clamp(part.Hp / part.MaxHp, 0f, 1f) : 1f;
    return (int)(frac * IconLayerPercentScale);
  }
}
