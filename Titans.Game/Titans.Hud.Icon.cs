using Godot;
using Titans.Definitions;

namespace Titans;

// Rider damage icons (split out of Titans.Hud.Player.cs
// for the file-size cap): the framed stacked-layer icon
// every rider header carries - the active rider and each
// teammate in the team section, the enemy in the target
// section (owner, 2026-12-14).
public partial class Titans
{
  // Icon layer stack, back to front (owner, 2026-12-14:
  // the icon indicates damage per part). Each layer is a
  // front-on render of that part's meshes alone - the
  // RiderParts partition, carved pods included - in the
  // same staging, so the stack reads as the whole rider
  // while every part can tint or vanish on its own.
  private static readonly PartId[] RiderIconParts =
  {
    PartId.LegL, PartId.LegR, PartId.ArmL, PartId.ArmR, PartId.Torso,
    PartId.Gun, PartId.GunL, PartId.GunR, PartId.PodL, PartId.PodR, PartId.Head
  };
  // Layer state codes in RiderIconState.States: a health
  // percent 0..100, or one of these. -1 forces a refresh
  // (rider swap).
  private const int IconLayerHidden = -2;
  private const int IconLayerDestroyed = -3;
  private const int IconLayerPercentScale = 100;

  // One rider icon's live state: its stacked layers, the
  // last state each layer was painted in, and the icon
  // prefix currently shown (textures reload only when the
  // rider in the slot changes).
  private sealed class RiderIconState
  {
    public readonly TextureRect[] Layers = new TextureRect[RiderIconParts.Length];
    public readonly int[] States = new int[RiderIconParts.Length];
    public string Path;
  }

  // The icon box values one section tunes: size, the gap to
  // the title/bars column, background, frame and tint.
  private readonly struct IconBoxStyle
  {
    public float Width { get; }
    public float Height { get; }
    public float Gap { get; }
    public Color Background { get; }
    public Color FrameColor { get; }
    public int FrameWidth { get; }
    public int CornerRadius { get; }
    public Color Tint { get; }

    public IconBoxStyle(float width, float height, float gap, Color background,
      Color frameColor, int frameWidth, int cornerRadius, Color tint)
    {
      this.Width = width;
      this.Height = height;
      this.Gap = gap;
      this.Background = background;
      this.FrameColor = frameColor;
      this.FrameWidth = frameWidth;
      this.CornerRadius = cornerRadius;
      this.Tint = tint;
    }
  }

  // The active rider's icon box, from [team] - the header
  // moved there with the block (owner, 2026-12-14).
  private static IconBoxStyle PlayerIconStyle => new(
    GameTheme.Team.RiderIconWidth, GameTheme.Team.RiderIconHeight, GameTheme.Team.RiderIconGap,
    GameTheme.Team.RiderIconBackground, GameTheme.Team.RiderIconFrameColor,
    GameTheme.Team.RiderIconFrameWidth, GameTheme.Team.RiderIconCornerRadius,
    GameTheme.Team.RiderIconTint);

  // A teammate's icon box: the active box's frame, gap and
  // background, at the member size ([team] team_icon_*).
  private static IconBoxStyle TeamIconStyle => new(
    GameTheme.Team.TeamIconWidth, GameTheme.Team.TeamIconHeight, GameTheme.Team.RiderIconGap,
    GameTheme.Team.RiderIconBackground, GameTheme.Team.RiderIconFrameColor,
    GameTheme.Team.RiderIconFrameWidth, GameTheme.Team.RiderIconCornerRadius,
    GameTheme.Team.RiderIconTint);

  // The enemy target's icon box, from [target].
  private static IconBoxStyle TargetIconStyle => new(
    GameTheme.Target.RiderIconWidth, GameTheme.Target.RiderIconHeight, GameTheme.Target.RiderIconGap,
    GameTheme.Target.RiderIconBackground, GameTheme.Target.RiderIconFrameColor,
    GameTheme.Target.RiderIconFrameWidth, GameTheme.Target.RiderIconCornerRadius,
    GameTheme.Target.RiderIconTint);

  // One framed rider icon: rounded corners like the
  // semi-transparent panels (owner, 2026-12-14), background
  // the panel fill colour at a lower transparency so it
  // reads slightly darker than the panels (owner update,
  // same day - rider_icon_background per section). The
  // layers are grey-shaded silhouettes; the section tints
  // set their colours in UpdateRiderIcon.
  private static (PanelContainer Frame, RiderIconState Icon) MakeRiderIcon(IconBoxStyle style)
  {
    var frame = new PanelContainer
    {
      CustomMinimumSize = new Vector2(style.Width, style.Height),
      MouseFilter = Control.MouseFilterEnum.Ignore,
      ClipContents = true,
    };
    var sb = new StyleBoxFlat
    {
      BgColor = style.Background,
      BorderColor = style.FrameColor,
      BorderWidthLeft = style.FrameWidth,
      BorderWidthRight = style.FrameWidth,
      BorderWidthTop = style.FrameWidth,
      BorderWidthBottom = style.FrameWidth,
      ContentMarginLeft = style.FrameWidth,
      ContentMarginRight = style.FrameWidth,
      ContentMarginTop = style.FrameWidth,
      ContentMarginBottom = style.FrameWidth,
      CornerRadiusTopLeft = style.CornerRadius,
      CornerRadiusTopRight = style.CornerRadius,
      CornerRadiusBottomLeft = style.CornerRadius,
      CornerRadiusBottomRight = style.CornerRadius,
    };
    frame.AddThemeStyleboxOverride("panel", sb);
    var icon = new RiderIconState();
    var stack = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
    frame.AddChild(stack);
    for (int i = 0; i < RiderIconParts.Length; i++)
    {
      var layer = new TextureRect
      {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        Modulate = style.Tint,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      layer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
      stack.AddChild(layer);
      icon.Layers[i] = layer;
      icon.States[i] = -1;
    }
    return (frame, icon);
  }

  // One rider header row (owner, 2026-12-14): the damage
  // icon on the left spanning the title and the hull/shield
  // bars, the title and bars to its right. Icon width + gap
  // + bar width fill the width the caller hands in (the
  // dashboard less the wrapper panel's side padding, owner
  // 2026-12-15), so the bars end on the wrapper's inner
  // right line. The title row takes the icon height left
  // over by the two bars and the two column gaps, so the
  // shield bar bottom lines up with the icon bottom.
  // Shared by the active rider, each teammate and the
  // enemy target; the caller styles it per section.
  private static (HBoxContainer Row, Label Title, ProgressBar Hull, ProgressBar Shield, RiderIconState Icon)
    BuildRiderHeader(SectionStyle style, IconBoxStyle iconStyle, int titleFontSize, Color titleColor,
      Color hullFill, Color shieldFill, float hullBarHeight, float shieldBarHeight, float width)
  {
    var row = new HBoxContainer();
    row.AddThemeConstantOverride("separation", (int)iconStyle.Gap);
    var (frame, icon) = MakeRiderIcon(iconStyle);
    row.AddChild(frame);
    float textWidth = width - iconStyle.Width - iconStyle.Gap;
    var text = new VBoxContainer();
    text.AddThemeConstantOverride("separation", GameTheme.Hud.PanelColumnSeparation);
    row.AddChild(text);
    var title = MakeLabel(titleFontSize, titleColor);
    float titleRowHeight = iconStyle.Height - hullBarHeight - shieldBarHeight
      - 2f * GameTheme.Hud.PanelColumnSeparation;
    title.CustomMinimumSize = new Vector2(textWidth, Mathf.Max(0f, titleRowHeight));
    title.VerticalAlignment = VerticalAlignment.Center;
    text.AddChild(title);
    var hull = MakeBar(style, hullFill, new Vector2(textWidth, hullBarHeight));
    text.AddChild(hull);
    var shield = MakeBar(style, shieldFill, new Vector2(textWidth, shieldBarHeight));
    text.AddChild(shield);
    return (row, title, hull, shield, icon);
  }

  private static string RiderIconLayerSuffix(PartId part) => part switch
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
    PartId.GunL => "_gun_l.png",
    PartId.GunR => "_gun_r.png",
    _ => "_torso.png",
  };

  // Per-part damage on an icon (owner, 2026-12-14): a part's
  // layer tints from the healthy tint toward the damaged
  // tint as its health fraction falls; a part that breaks
  // off in the world (arm, pod, waist gun) disappears from
  // the icon too; a wrecked part that stays attached (leg,
  // head) reads as a dark ghost. The torso has no part HP
  // of its own - its fraction is the hull pool. A dead
  // rider's whole icon takes the destroyed ghost tint (the
  // parts that broke off stay gone). A layer is touched
  // only when its quantized state changes, and textures
  // reload only when the rider in the slot changes, so the
  // per-frame cost is nine part lookups and no allocations.
  private static void UpdateRiderIcon(RiderIconState icon, RiderSpec spec, RiderParts parts,
    float hullFrac, bool dead, Color tint, Color damagedTint, Color destroyedTint)
  {
    if (icon == null || spec == null || parts == null)
    {
      return;
    }
    if (icon.Path != spec.IconPath)
    {
      icon.Path = spec.IconPath;
      for (int i = 0; i < RiderIconParts.Length; i++)
      {
        icon.Layers[i].Texture = GD.Load<Texture2D>(icon.Path + RiderIconLayerSuffix(RiderIconParts[i]));
        icon.States[i] = -1;
      }
    }
    for (int i = 0; i < RiderIconParts.Length; i++)
    {
      int state = IconLayerState(parts, RiderIconParts[i], hullFrac, dead, out float frac);
      if (state == icon.States[i])
      {
        continue;
      }
      icon.States[i] = state;
      var layer = icon.Layers[i];
      layer.Visible = state != IconLayerHidden;
      layer.Modulate = state == IconLayerDestroyed
        ? destroyedTint
        : damagedTint.Lerp(tint, frac);
    }
  }

  private static int IconLayerState(RiderParts parts, PartId partId, float hullFrac, bool dead, out float frac)
  {
    frac = 1f;
    if (partId == PartId.Torso)
    {
      if (dead)
      {
        return IconLayerDestroyed;
      }
      frac = Mathf.Clamp(hullFrac, 0f, 1f);
      return (int)(frac * IconLayerPercentScale);
    }
    var part = parts.GetPart(partId);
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
    if (dead)
    {
      return IconLayerDestroyed;
    }
    frac = part.MaxHp > 0f ? Mathf.Clamp(part.Hp / part.MaxHp, 0f, 1f) : 1f;
    return (int)(frac * IconLayerPercentScale);
  }
}
