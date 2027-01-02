using Godot;
using Titans.Definitions;

namespace Titans;

// Wizard step 2 (Story): pick the mission. Left: the
// mission selector with the briefing monitor, then the
// selected outpost's description in place of the old
// mission list (owner, 2027-01-01), and one Accept
// button. Right: the outpost map, like the planet map,
// showing only rogue and friendly-house outposts. The
// bar itself is entered in the rider game (press E at
// a welcoming outpost).
public partial class MissionScreen : Control
{
  public FlowMain Flow { get; set; }

  private Label SelName, BriefBody, Status, OutpostBody;
  private Button AcceptButton;
  private OutpostMap Map;
  private int SelectedOutpost = -1;

  private static PlanetDef Planet => MissionCatalog.Planets[FlowMain.PlanetIndex];
  private static MissionDef Mission => Planet.Missions[FlowMain.MissionIndex];

  public override void _Ready()
  {
    this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    var margin = new MarginContainer();
    margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    margin.AddThemeConstantOverride("margin_left", GameTheme.FlowUi.ScreenMarginHorizontal);
    margin.AddThemeConstantOverride("margin_right", GameTheme.FlowUi.ScreenMarginHorizontal);
    margin.AddThemeConstantOverride("margin_top", GameTheme.FlowUi.ScreenMarginVertical);
    margin.AddThemeConstantOverride("margin_bottom", GameTheme.FlowUi.ScreenMarginVertical);
    this.AddChild(margin);
    var root = new VBoxContainer();
    root.AddThemeConstantOverride("separation", GameTheme.FlowUi.ScreenSeparation);
    margin.AddChild(root);

    var menu = new HBoxContainer();
    menu.AddThemeConstantOverride("separation", GameTheme.FlowUi.MenuSeparation);
    root.AddChild(menu);
    var back = FlowUi.MakeButton("Back", GameTheme.FlowUi.MenuButtonFontSize);
    back.Pressed += () => this.Flow.GoPlanet();
    menu.AddChild(back);
    menu.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
    var signed = WorldConfig.SelectedMission;
    if (signed != null && signed.Planet == Planet)
    {
      var toLab = FlowUi.MakeButton("Continue", GameTheme.FlowUi.MenuButtonFontSize);
      toLab.Pressed += () => this.Flow.GoStoryTeam();
      menu.AddChild(toLab);
    }

    var mid = new HBoxContainer();
    mid.AddThemeConstantOverride("separation", GameTheme.FlowUi.MidSeparation);
    mid.SizeFlagsVertical = SizeFlags.ExpandFill;
    root.AddChild(mid);

    var side = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = GameTheme.MissionScreen.ContractsStretchRatio };
    side.AddThemeStyleboxOverride("panel", FlowUi.Panel(GameTheme.FlowUi.Navy));
    mid.AddChild(side);
    var sv = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    sv.AddThemeConstantOverride("separation", GameTheme.FlowUi.PanelColumnSeparation);
    side.AddChild(sv);
    sv.AddChild(FlowUi.NavHeading("Mission", GameTheme.FlowUi.SectionHeadingFontSize, GameTheme.FlowUi.Gold));
    sv.AddChild(FlowUi.SelectorRow(out this.SelName, GameTheme.MissionScreen.MissionSelectorFontSize, this.StepMission));
    var briefScroll = new ScrollContainer
    {
      CustomMinimumSize = new Vector2(0f, GameTheme.MissionScreen.BriefScrollMinHeight),
      SizeFlagsVertical = SizeFlags.ExpandFill,
      SizeFlagsStretchRatio = GameTheme.MissionScreen.BriefScrollStretchRatio,
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
    };
    this.BriefBody = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.ScreenInk, HorizontalAlignment.Left, wrap: true);
    this.BriefBody.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    briefScroll.AddChild(this.BriefBody);
    briefScroll.Resized += () => FlowUi.FitTextWidth(briefScroll, this.BriefBody);
    var briefMonitor = FlowUi.Monitor(briefScroll);
    briefMonitor.SizeFlagsVertical = SizeFlags.ExpandFill;
    sv.AddChild(briefMonitor);
    this.Status = FlowUi.MakeLabel("", GameTheme.FlowUi.SmallTextFontSize, GameTheme.FlowUi.Dim, HorizontalAlignment.Left, wrap: true);
    sv.AddChild(this.Status);

    // Selected outpost description, where the mission
    // list used to be (owner, 2027-01-01).
    sv.AddChild(FlowUi.NavHeading("Outpost", GameTheme.FlowUi.SectionHeadingFontSize, GameTheme.FlowUi.Gold));
    var outpostScroll = new ScrollContainer
    {
      SizeFlagsVertical = SizeFlags.ExpandFill,
      SizeFlagsStretchRatio = GameTheme.MissionScreen.OffersStretchRatio,
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
    };
    this.OutpostBody = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.ScreenInk, HorizontalAlignment.Left, wrap: true);
    this.OutpostBody.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    outpostScroll.AddChild(this.OutpostBody);
    outpostScroll.Resized += () => FlowUi.FitTextWidth(outpostScroll, this.OutpostBody);
    var outpostMonitor = FlowUi.Monitor(outpostScroll);
    outpostMonitor.SizeFlagsVertical = SizeFlags.ExpandFill;
    sv.AddChild(outpostMonitor);

    this.AcceptButton = FlowUi.MakeButton("Accept", GameTheme.FlowUi.BodyTextFontSize);
    this.AcceptButton.CustomMinimumSize = new Vector2(GameTheme.MissionScreen.AcceptButtonWidth, 0f);
    this.AcceptButton.Pressed += () => this.Accept(FlowMain.MissionIndex);
    sv.AddChild(this.AcceptButton);

    var mapPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = GameTheme.MissionScreen.BarPanelStretchRatio };
    mapPanel.AddThemeStyleboxOverride("panel", FlowUi.Panel(GameTheme.FlowUi.NavySoft, GameTheme.FlowUi.VisualPanelAlpha));
    mid.AddChild(mapPanel);
    this.Map = new OutpostMap { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
    this.Map.OnSelect = this.SelectOutpost;
    mapPanel.AddChild(this.Map);

    ClampToUnlocked();
    this.Refresh();
    this.CallDeferred("Refresh");
  }

  private static void ClampToUnlocked()
  {
    if (!StoryProgress.IsUnlocked(FlowMain.PlanetIndex, FlowMain.MissionIndex))
    {
      FlowMain.MissionIndex = StoryProgress.FirstUnlocked(FlowMain.PlanetIndex);
    }
  }

  private void StepMission(int d)
  {
    var un = StoryProgress.UnlockedList(FlowMain.PlanetIndex);
    if (un.Count == 0)
    {
      return;
    }
    int cur = un.IndexOf(FlowMain.MissionIndex);
    if (cur < 0)
    {
      cur = 0;
    }
    FlowMain.MissionIndex = un[(cur + d + un.Count) % un.Count];
    this.Refresh();
  }

  private void Select(int missionIdx)
  {
    FlowMain.MissionIndex = missionIdx;
    this.Refresh();
  }

  private void SelectOutpost(int campIndex)
  {
    this.SelectedOutpost = campIndex;
    this.RefreshOutpost();
  }

  private void Accept(int missionIdx)
  {
    if (!StoryProgress.CanSign(FlowMain.PlanetIndex, missionIdx))
    {
      this.Select(missionIdx);
      return;
    }
    FlowMain.MissionIndex = missionIdx;
    WorldConfig.SelectedMission = Planet.Missions[missionIdx];
    this.Flow.GoStoryTeam();
  }

  public void HarnessAcceptFirst()
  {
    var un = StoryProgress.UnlockedList(FlowMain.PlanetIndex);
    foreach (int mi in un)
    {
      if (StoryProgress.CanSign(FlowMain.PlanetIndex, mi)) { this.Accept(mi); return; }
    }
    if (un.Count > 0)
    {
      this.Accept(un[0]);
    }
  }

  private void Refresh()
  {
    if (this.SelName == null)
    {
      return;
    }
    ClampToUnlocked();
    var m = Mission;
    this.SelName.Text = m.Name;
    this.BriefBody.Text =
            $"Mission: {m.Name}\nType: {m.Type}\nTerrain: {m.Biome}\nEmployer: {m.Employer}\n" +
            $"Payment: {m.Payment:N0} credits\nThreat: {FlowUi.ThreatPips(m.Threat)}\n\n" +
            $"{m.Site} - {m.Briefing}";
    var signed = WorldConfig.SelectedMission;
    this.Status.Text = signed != null && signed.Planet == Planet
            ? $"Mission signed: {signed.Name}. Accepting another replaces it."
            : "Select an outpost on the map. Accept signs the mission and deploys.";
    bool canSign = StoryProgress.CanSign(FlowMain.PlanetIndex, FlowMain.MissionIndex);
    bool isSigned = signed == m;
    this.AcceptButton.Text = (isSigned, canSign) switch
    {
      (true, _) => "Signed",
      (false, true) => "Accept",
      _ => "Completed",
    };
    this.AcceptButton.Disabled = isSigned || !canSign;
    this.Map.SetMission(m);
    this.SelectedOutpost = this.Map.Selected;
    this.RefreshOutpost();
  }

  private void RefreshOutpost()
  {
    if (this.OutpostBody == null)
    {
      return;
    }
    var m = Mission;
    if (m.Map != MapKind.Babylon || this.SelectedOutpost < 0)
    {
      this.OutpostBody.Text = m.Map != MapKind.Babylon
        ? $"{m.Site}\n\nNo outposts are charted on this contract yet. Rogue and friendly outposts will appear on this map when the mission has them."
        : "No rogue or friendly outpost is open to you here.";
      return;
    }
    var camp = Babylon.Camps[this.SelectedOutpost];
    string houseLine = camp.House == House.None
      ? "Rogue - neutral, takes anyone"
      : $"{camp.House} - standing {Reputation.Standing(camp.House):+0;-0;0}, friendly";
    this.OutpostBody.Text =
      $"{camp.Name}\n{houseLine}\nGuards: {camp.Guards}\n\n{camp.Description}\n\n" +
      "Services: repair hull and shield, bar. In the mission, stand on its ground and press E to enter.";
  }
}
