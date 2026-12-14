using Godot;
using Titans.Definitions;

namespace Titans;

// Per-corner HUD section styles (split out of Titans.Hud.cs
// for the file-size cap): the style bundle each corner's
// label/bar/panel builders take.
public partial class Titans
{
  // One corner info-section's style values (owner,
  // 2026-12-14): each corner reads its own theme.ini
  // section - [hud] weapons, [team] status/team, [target]
  // target - so fonts, colours, shadows and panel/border
  // values tune independently. Label/bar/panel builders
  // take the section's style instead of reading globals.
  private readonly struct SectionStyle
  {
    public Color LabelShadowColor { get; }
    public int LabelShadowBlur { get; }
    public Color BarTrack { get; }
    public Color BarBorder { get; }
    public int BarBorderWidth { get; }
    public Color BarShadow { get; }
    public float BarShadowSpread { get; }
    public Color PanelAccent { get; }
    public Color PanelFill { get; }
    public Color PanelFillTransparent { get; }
    public float PanelAccentBorderAlpha { get; }
    public float PanelBorderWidth { get; }

    public SectionStyle(Color labelShadowColor, int labelShadowBlur, Color barTrack,
      Color barBorder, int barBorderWidth,
      Color barShadow, float barShadowSpread, Color panelAccent, Color panelFill,
      Color panelFillTransparent, float panelAccentBorderAlpha, float panelBorderWidth)
    {
      this.LabelShadowColor = labelShadowColor;
      this.LabelShadowBlur = labelShadowBlur;
      this.BarTrack = barTrack;
      this.BarBorder = barBorder;
      this.BarBorderWidth = barBorderWidth;
      this.BarShadow = barShadow;
      this.BarShadowSpread = barShadowSpread;
      this.PanelAccent = panelAccent;
      this.PanelFill = panelFill;
      this.PanelFillTransparent = panelFillTransparent;
      this.PanelAccentBorderAlpha = panelAccentBorderAlpha;
      this.PanelBorderWidth = panelBorderWidth;
    }
  }

  private static SectionStyle HudStyle => new(
    GameTheme.Hud.LabelShadowColor, GameTheme.Hud.LabelShadowBlur, GameTheme.Hud.BarTrack,
    GameTheme.Hud.BarBorder, GameTheme.Hud.BarBorderWidth,
    GameTheme.Hud.BarShadow, GameTheme.Hud.BarShadowSpread, GameTheme.Hud.PanelAccent,
    GameTheme.Hud.PanelFill, GameTheme.Hud.PanelFillTransparent,
    GameTheme.Hud.PanelAccentBorderAlpha, GameTheme.Hud.PanelBorderWidth);

  private static SectionStyle TeamStyle => new(
    GameTheme.Team.LabelShadowColor, GameTheme.Team.LabelShadowBlur, GameTheme.Team.BarTrack,
    GameTheme.Team.BarBorder, GameTheme.Team.BarBorderWidth,
    GameTheme.Team.BarShadow, GameTheme.Team.BarShadowSpread, GameTheme.Team.PanelAccent,
    GameTheme.Team.PanelFill, GameTheme.Team.PanelFillTransparent,
    GameTheme.Team.PanelAccentBorderAlpha, GameTheme.Team.PanelBorderWidth);

  private static SectionStyle TargetStyle => new(
    GameTheme.Target.LabelShadowColor, GameTheme.Target.LabelShadowBlur, GameTheme.Target.BarTrack,
    GameTheme.Target.BarBorder, GameTheme.Target.BarBorderWidth,
    GameTheme.Target.BarShadow, GameTheme.Target.BarShadowSpread, GameTheme.Target.PanelAccent,
    GameTheme.Target.PanelFill, GameTheme.Target.PanelFillTransparent,
    GameTheme.Target.PanelAccentBorderAlpha, GameTheme.Target.PanelBorderWidth);
}
