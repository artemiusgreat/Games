using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Outpost map on the mission selector (owner,
// 2027-01-01): replaces the static bar view, drawn like
// the planet/universe map. Only rogue (neutral) and
// friendly-house outposts are displayed - a house whose
// standing is negative, and the objective camp, never
// appear. Clicking a node selects the outpost; the
// selector shows its description. Babylon is the only
// mission with camps today; other missions show their
// site marker and no outposts (pick, flagged).
public partial class OutpostMap : Control
{
  public Action<int> OnSelect { get; set; }
  public int Selected { get; private set; } = -1;

  private MissionDef Mission;
  private int Hover = -1;
  private readonly List<int> Shown = new();

  private const float MapPadding = 46f;
  // Owner, 2027-01-02: marks slightly closer to the
  // centre - the fitted span is drawn at 85% so the
  // middle of the map does not look empty.
  private const float MapInsetScale = 0.85f;

  public override void _Ready()
  {
    this.MouseFilter = MouseFilterEnum.Stop;
  }

  public void SetMission(MissionDef mission)
  {
    this.Mission = mission;
    this.Shown.Clear();
    if (mission != null && mission.Map == MapKind.Babylon)
    {
      for (int i = 0; i < Babylon.Camps.Length; i++)
      {
        var camp = Babylon.Camps[i];
        if (!camp.Objective && (camp.House == House.None || Reputation.IsWelcome(camp.House)))
        {
          this.Shown.Add(i);
        }
      }
    }
    if (!this.Shown.Contains(this.Selected))
    {
      this.Selected = this.Shown.Count > 0 ? this.Shown[0] : -1;
    }
    this.QueueRedraw();
  }

  public void SetSelected(int campIndex)
  {
    if (this.Shown.Contains(campIndex))
    {
      this.Selected = campIndex;
      this.QueueRedraw();
    }
  }

  // Fit the shown outposts plus landing into the panel
  // (the hidden objective would leave half the map
  // empty), uniform scale, centred.
  private (Vector2 Min, Vector2 Max) FitBounds()
  {
    var min = Babylon.Spawn;
    var max = Babylon.Spawn;
    foreach (int i in this.Shown)
    {
      var c = Babylon.Camps[i].C;
      min = new Vector2(Mathf.Min(min.X, c.X), Mathf.Min(min.Y, c.Y));
      max = new Vector2(Mathf.Max(max.X, c.X), Mathf.Max(max.Y, c.Y));
    }
    return (min, max);
  }

  private Vector2 WorldToMap(Vector2 world)
  {
    var (min, max) = this.FitBounds();
    var span = max - min;
    float scale = Mathf.Min(
      (this.Size.X - MapPadding * 2f) / Mathf.Max(span.X, 1f),
      (this.Size.Y - MapPadding * 2f) / Mathf.Max(span.Y, 1f)) * MapInsetScale;
    return this.Size * 0.5f + (world - (min + max) * 0.5f) * scale;
  }

  private Vector2 CampPos(Babylon.Site camp) => this.WorldToMap(camp.C);

  private Vector2 SpawnPos() => this.WorldToMap(Babylon.Spawn);

  private int NodeAt(Vector2 p)
  {
    foreach (int i in this.Shown)
    {
      if (p.DistanceTo(this.CampPos(Babylon.Camps[i])) < GameTheme.MissionScreen.OutpostHitDistance)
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
      if (hit >= 0)
      {
        UiSfx.Play();
        this.Selected = hit;
        this.QueueRedraw();
        this.OnSelect?.Invoke(hit);
        this.AcceptEvent();
      }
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

  private static Color CampColor(Babylon.Site camp)
  {
    return camp.House switch
    {
      House.None => GameTheme.MissionScreen.OutpostRogueColor,
      _ => GameTheme.MissionScreen.OutpostFriendlyColor,
    };
  }

  public override void _Draw()
  {
    var gridC = GameTheme.UniverseMap.GridColor;
    for (int i = 1; i < GameTheme.UniverseMap.GridDivisions; i++)
    {
      float x = this.Size.X * i / GameTheme.UniverseMap.GridDivisions;
      this.DrawLine(new Vector2(x, 0f), new Vector2(x, this.Size.Y), gridC, 1f);
      float y = this.Size.Y * i / GameTheme.UniverseMap.GridDivisions;
      this.DrawLine(new Vector2(0f, y), new Vector2(this.Size.X, y), gridC, 1f);
    }
    var font = FlowUi.NavFont;
    if (this.Mission == null || this.Mission.Map != MapKind.Babylon)
    {
      var ctr = this.Size * 0.5f;
      float r = Mathf.Min(this.Size.X, this.Size.Y) * 0.32f;
      this.DrawArc(ctr, r, 0f, Mathf.Tau, 64, GameTheme.FlowUi.Steel, 1.5f, true);
      var site = ctr + (this.Mission?.SitePos ?? Vector2.Zero) * r;
      this.DrawCircle(site, GameTheme.MissionScreen.OutpostNodeRadius, GameTheme.FlowUi.Gold);
      this.DrawString(font, site + new Vector2(-90f, GameTheme.UniverseMap.NameLabelOffsetY), this.Mission?.Site ?? "",
        HorizontalAlignment.Center, 180f, GameTheme.MissionScreen.OutpostLabelFontSize, GameTheme.FlowUi.Ink);
      return;
    }
    var spawn = this.SpawnPos();
    foreach (int i in this.Shown)
    {
      var camp = Babylon.Camps[i];
      bool hot = i == this.Selected;
      this.DrawLine(spawn, this.CampPos(camp),
        hot ? new Color(GameTheme.FlowUi.Gold, GameTheme.UniverseMap.RouteHotAlpha) : GameTheme.UniverseMap.RouteColor,
        hot ? GameTheme.UniverseMap.RouteHotWidth : GameTheme.UniverseMap.RouteWidth, true);
    }
    this.DrawCircle(spawn, 4f, GameTheme.FlowUi.Ink);
    this.DrawString(font, spawn + new Vector2(-60f, 26f), "Landing",
      HorizontalAlignment.Center, 120f, GameTheme.MissionScreen.OutpostLabelFontSize, GameTheme.FlowUi.Steel);
    foreach (int i in this.Shown)
    {
      var camp = Babylon.Camps[i];
      var ctr = this.CampPos(camp);
      bool sel = i == this.Selected;
      // No external ground circle (owner, 2027-01-02):
      // the node, its border ring and the selected/hover
      // ring are the whole mark, like the planet map.
      if (sel)
      {
        this.DrawCircle(ctr, GameTheme.UniverseMap.SelectedHaloRadius, new Color(GameTheme.FlowUi.Gold, GameTheme.UniverseMap.SelectedHaloAlpha));
        this.DrawArc(ctr, GameTheme.UniverseMap.SelectedRingRadius, 0f, Mathf.Tau, GameTheme.UniverseMap.RingSegments,
          GameTheme.FlowUi.Gold, GameTheme.UniverseMap.SelectedRingWidth, true);
      }
      else if (i == this.Hover)
      {
        this.DrawArc(ctr, GameTheme.UniverseMap.HoverRingRadius, 0f, Mathf.Tau, GameTheme.UniverseMap.RingSegments,
          new Color(GameTheme.FlowUi.Ink, GameTheme.UniverseMap.HoverRingAlpha), GameTheme.UniverseMap.HoverRingWidth, true);
      }
      this.DrawCircle(ctr, GameTheme.MissionScreen.OutpostNodeRadius, CampColor(camp));
      this.DrawArc(ctr, GameTheme.MissionScreen.OutpostNodeRadius + 2f, 0f, Mathf.Tau, GameTheme.UniverseMap.RingSegments,
        sel ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Ink, sel ? 2.5f : 1.5f, true);
      string sub = camp.House == House.None ? "Rogue" : camp.House.ToString();
      // Label spacing matches the planet selector
      // (owner, 2027-01-02): same name/sub offsets
      // from the node centre as UniverseMap.
      this.DrawString(font, ctr + new Vector2(-90f, GameTheme.UniverseMap.NameLabelOffsetY), camp.Name,
        HorizontalAlignment.Center, 180f, GameTheme.MissionScreen.OutpostLabelFontSize,
        sel ? GameTheme.FlowUi.Gold : GameTheme.FlowUi.Ink);
      this.DrawString(font, ctr + new Vector2(-90f, GameTheme.UniverseMap.SystemLabelOffsetY), sub,
        HorizontalAlignment.Center, 180f, GameTheme.MissionScreen.OutpostSubLabelFontSize, GameTheme.FlowUi.Steel);
    }
  }
}
