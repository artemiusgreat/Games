using Godot;
using System;
using Titans.Definitions;

namespace Titans;

// The universe map (owner, teams stage): a Freelancer-style star
// chart for the planet step - the owner's universe photograph
// fills the whole screen behind it (PlanetScreen draws it), a
// faint grid, decorative neighbour systems joined by trade
// lanes, and the three playable planets as glowing nodes with
// route lines between them. Clicking a planet node selects it,
// in sync with the planet selector on the left. Pure
// presentation + picking; the planet data (names, colours,
// MapPos) is MissionCatalog's.
public partial class UniverseMap : Control
{
  public Action<int> OnSelect { get; set; }
  public int Selected { get; set; }


  // Owner's tuned node borders (2026-11-25): named, not rounded.

  private int Hover = -1;
  private static readonly Vector2[] DecoPos =
  {
        new(0.08f, 0.16f), new(0.16f, 0.44f), new(0.36f, 0.50f), new(0.58f, 0.14f),
        new(0.84f, 0.22f), new(0.90f, 0.72f), new(0.60f, 0.84f), new(0.12f, 0.88f)
    };
  private static readonly (int, int)[] DecoLinks =
  {
        (0, 2), (1, 0), (1, 2), (3, 4), (4, 5), (6, 7), (2, 6)
    };
  // Planet-index links into the decorative web (planet order:
  // 0 Yorkshire, 1 New York, 2 Bavaria): each planet ties to its
  // nearest deco systems so the playable nodes sit inside the
  // chart's web, not on top of it.
  private static readonly (int Planet, int Deco)[] PlanetLinks =
  {
        (0, 1), (0, 7), (1, 5), (1, 4), (2, 3), (2, 0)
    };

  public override void _Ready()
  {
    this.MouseFilter = MouseFilterEnum.Stop;
  }

  private Vector2 NodePos(int planet) =>
      MissionCatalog.Planets[planet].MapPos * this.Size;

  private int NodeAt(Vector2 p)
  {
    float hit = Mathf.Max(GameTheme.UniverseMap.HitMinDistance, this.Size.X * GameTheme.UniverseMap.HitDistanceFraction);
    for (int i = 0; i < MissionCatalog.Planets.Count; i++)
    {
      if (p.DistanceTo(this.NodePos(i)) < hit)
      {
        return i;
      }
    }

    return -1;
  }

  public override void _GuiInput(InputEvent @event)
  {
    if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
    {
      int hit = this.NodeAt(mb.Position);
      if (hit >= 0) { UiSfx.Play(); this.OnSelect?.Invoke(hit); this.AcceptEvent(); }
    }
    else if (@event is InputEventMouseMotion mm)
    {
      int hit = this.NodeAt(mm.Position);
      if (hit != this.Hover)
      {
        this.Hover = hit;
        this.MouseDefaultCursorShape = hit >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        this.QueueRedraw();
      }
    }
  }

  public void SetSelected(int i)
  {
    this.Selected = i;
    this.QueueRedraw();
  }

  public override void _Draw()
  {
    // No backdrop of its own (owner, 2026-11-25): the
    // screen's universe photograph shows through; the
    // chart draws only its grid and nodes over it.
    // Faint chart grid (kept at the owner's word).
    var gridC = GameTheme.UniverseMap.GridColor;
    for (int i = 1; i < GameTheme.UniverseMap.GridDivisions; i++)
    {
      float x = this.Size.X * i / GameTheme.UniverseMap.GridDivisions;
      this.DrawLine(new Vector2(x, 0f), new Vector2(x, this.Size.Y), gridC, 1f);
      float y = this.Size.Y * i / GameTheme.UniverseMap.GridDivisions;
      this.DrawLine(new Vector2(0f, y), new Vector2(this.Size.X, y), gridC, 1f);
    }
    // Decorative systems + their lanes.
    var laneC = GameTheme.UniverseMap.LaneColor;
    foreach (var (a, b) in DecoLinks)
    {
      this.DrawLine(DecoPos[a] * this.Size, DecoPos[b] * this.Size, laneC, 1f);
    }

    foreach (var d in DecoPos)
    {
      this.DrawCircle(d * this.Size, GameTheme.UniverseMap.DecoNodeRadius, GameTheme.UniverseMap.DecoNodeColor);
    }
    // Routes between the playable planets.
    int n = MissionCatalog.Planets.Count;
    for (int i = 0; i < n; i++)
    {
      for (int j = i + 1; j < n; j++)
      {
        bool hot = i == this.Selected || j == this.Selected;
        this.DrawLine(this.NodePos(i), this.NodePos(j),
                hot ? new Color(GameTheme.FlowUi.Gold, GameTheme.UniverseMap.RouteHotAlpha) : GameTheme.UniverseMap.RouteColor,
                hot ? GameTheme.UniverseMap.RouteHotWidth : GameTheme.UniverseMap.RouteWidth, true);
      }
    }

    foreach (var (pl, dc) in PlanetLinks)
    {
      this.DrawLine(this.NodePos(pl), DecoPos[dc] * this.Size, laneC, 1f);
    }
    // Planet nodes.
    var font = FlowUi.NavFont;
    for (int i = 0; i < n; i++)
    {
      var p = MissionCatalog.Planets[i];
      var ctr = this.NodePos(i);
      bool sel = i == this.Selected;
      bool hov = i == this.Hover;
      if (sel)
      {
        this.DrawCircle(ctr, GameTheme.UniverseMap.SelectedHaloRadius, new Color(GameTheme.FlowUi.Gold, GameTheme.UniverseMap.SelectedHaloAlpha));
        this.DrawArc(ctr, GameTheme.UniverseMap.SelectedRingRadius, 0f, Mathf.Tau, GameTheme.UniverseMap.RingSegments, GameTheme.FlowUi.Gold,
          GameTheme.UniverseMap.SelectedRingWidth, true);
      }
      else if (hov)
      {
        this.DrawArc(ctr, GameTheme.UniverseMap.HoverRingRadius, 0f, Mathf.Tau, GameTheme.UniverseMap.RingSegments, new Color(GameTheme.FlowUi.Ink,
          GameTheme.UniverseMap.HoverRingAlpha), GameTheme.UniverseMap.HoverRingWidth, true);
      }

      var body = p.BaseColor.Lerp(p.LandColor, GameTheme.UniverseMap.NodeBodyLerp);
      this.DrawCircle(ctr, GameTheme.UniverseMap.NodeRadius, body);
      this.DrawCircle(ctr + new Vector2(-GameTheme.UniverseMap.NodeHighlightOffset, -GameTheme.UniverseMap.NodeHighlightOffset),
        GameTheme.UniverseMap.NodeHighlightRadius, new Color(p.PolarColor, GameTheme.UniverseMap.NodeHighlightAlpha));
      // Border ring (owner, 2026-11-25, screenshot of a
      // node): the old 1.5px Steel ring (0.5 grey at 0.6
      // alpha) washed out against the photograph - the
      // ring is now thicker and brighter on every planet:
      // near-white Ink at full alpha, Gold when selected.
      this.DrawArc(ctr, GameTheme.UniverseMap.NodeBorderRadius, 0f, Mathf.Tau, GameTheme.UniverseMap.RingSegments, sel
        ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Ink, sel
        ? GameTheme.UniverseMap.NodeSelectedBorderWidth : GameTheme.UniverseMap.NodeBorderWidth, true);
      // Text shadow under the name lines (owner,
      // 2026-11-25): over the photograph's bright
      // nebulae the bare labels washed out - a soft
      // dark copy offset down-right keeps them legible.
      var shadowC = GameTheme.UniverseMap.LabelShadowColor;
      var shadowOff = new Vector2(GameTheme.UniverseMap.LabelShadowOffset, GameTheme.UniverseMap.LabelShadowOffset);
      this.DrawString(font, ctr + new Vector2(-GameTheme.UniverseMap.LabelWidth / 2f, GameTheme.UniverseMap.NameLabelOffsetY) + shadowOff,
        FlowUi.NameCase(p.Name),
                HorizontalAlignment.Center, GameTheme.UniverseMap.LabelWidth, GameTheme.UniverseMap.NameFontSize, shadowC);
      this.DrawString(font, ctr + new Vector2(-GameTheme.UniverseMap.LabelWidth / 2f, GameTheme.UniverseMap.SystemLabelOffsetY) + shadowOff,
        FlowUi.NameCase(p.System),
                HorizontalAlignment.Center, GameTheme.UniverseMap.LabelWidth, GameTheme.UniverseMap.SystemFontSize, shadowC);
      this.DrawString(font, ctr + new Vector2(-GameTheme.UniverseMap.LabelWidth / 2f, GameTheme.UniverseMap.NameLabelOffsetY), FlowUi.NameCase(p.Name),
                HorizontalAlignment.Center, GameTheme.UniverseMap.LabelWidth, GameTheme.UniverseMap.NameFontSize,
                sel ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Ink);
      this.DrawString(font, ctr + new Vector2(-GameTheme.UniverseMap.LabelWidth / 2f, GameTheme.UniverseMap.SystemLabelOffsetY), FlowUi.NameCase(p.System),
                HorizontalAlignment.Center, GameTheme.UniverseMap.LabelWidth, GameTheme.UniverseMap.SystemFontSize,
                sel ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Steel);
    }
  }
}
