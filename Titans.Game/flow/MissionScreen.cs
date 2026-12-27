using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Wizard step 2 (Story, owner - teams stage): pick the mission.
// Left: the mission selector (slider) with the briefing monitor
// and the offer rows - every available mission with its own
// Accept button (the old "Command center" top button is gone).
// Right: the 3D port bar; the patrons standing in it are the
// people offering the missions on the left, CLICKABLE -
// clicking a patron selects their mission in the slider, exactly like clicking the offer row. Accept signs
// the mission and advances to the Rider Lab.
public partial class MissionScreen : Control
{
  public FlowMain Flow { get; set; }

  private Label SelName, BriefBody, Status;
  private ScrollContainer BriefScroll;
  private VBoxContainer Offers;
  private MeshInstance3D Holo;
  private readonly List<Node3D> Figures = new();
  private readonly List<int> PatronMissions = new();
  private readonly List<MeshInstance3D> ContactShadows = new();
  // Figure slots in assignment order: the near counter
  // stool first, then the far one (one person per contract
  // shown, two at most).
  private static readonly int[] FigureOrder = { 0, 1 };

  // The Baranco bar model (owner, 2026-12-17): room
  // centre sits at z = -24.4 in model space, so the
  // instance shifts +24.4 to centre it on the origin.
  private static readonly Vector3 BarModelOffset = new(0f, 0f, 24.4f);
  private static readonly Vector3 HoloPosition = new(1.5f, 2.6f, -8.5f);
  // Futuristic v2 pendant lamps at the model's lamp
  // positions (model z + BarModelOffset), alternating the
  // two neon colours; fills from the v2 scene.
  private static readonly Vector3[] PendantPositions =
  {
        new(-0.6f, 2.5f, 6.8f), new(-0.6f, 2.5f, 4.8f),
        new(-0.6f, 2.5f, 2.8f), new(-0.6f, 2.5f, 0.8f),
        new(1.4f, 2.5f, -0.9f), new(1.4f, 2.5f, 8.3f)
    };
  // Inside the room, below the 4.0 ceiling plane: at the
  // v2 scene's 4.2 the fill shone through the ceiling,
  // which worked only while it cast no shadow - with
  // shadows on (2026-12-26) the ceiling blocked it
  // entirely and the floor pools halved in brightness.
  private static readonly Vector3 CeilingFillPosition = new(0.3f, 3.6f, 0f);
  private static readonly Vector3 SeatingFillPosition = new(-4.0f, 3.2f, 6.4f);
  private static readonly Vector3 ProbePosition = new(0.3f, 2.2f, 0f);
  // Diorama camera inside the bar's south end, looking
  // down the counter (owner's model, 2026-12-17).
  private static readonly Vector3 DioramaCameraPosition = new(-2.5f, 2.2f, 11.5f);
  private static readonly Vector3 DioramaCameraTarget = new(0.5f, 1.1f, -6.0f);
  // Bar characters (owner, 2026-12-26): Tripo models
  // replace the People.zip patrons. The standing
  // bartender is always visible behind the counter; the
  // two visitors sit on the bar chairs, one per contract
  // shown. The visitors' own FBX stools are removed at
  // export and each mesh is translated so its seat
  // centre is the origin, so a holder placed on a bar
  // chair centre seats the hips on that chair at any
  // yaw. Models are normalised to height 1 seated, so
  // visitor scale is picked by head/torso size against
  // the standing bartender (2.4), not by matching the
  // high bar seat: at 1.7/1.95 seated heads sit below
  // his standing head (owner, 2026-12-27) and
  // the feet dangle above the floor instead of dipping.
  // The woman went 1.8 -> 1.55 -> 1.7 the same day: at
  // 1.8 her 90-degree shins read as reaching the floor,
  // 1.55 was too much; at the owner's 1.7 her shins are
  // bent back at the knees in the export (46 degrees,
  // knee angle well under 90 like the man's, spread leg
  // rolled inward), so the boots rest on the chair's
  // lower footrest platform (top 0.479) instead of
  // floating in the air (owner, 2026-12-27).
  // into it. Holder height is seat top minus the
  // model's measured hip-contact height times scale.
  // Yaws turn the visitors' faces toward the diorama
  // camera at (-2.5, 2.2, 11.5).
  private const float PatronStoolSeatTop = 0.882f;
  private const float BartenderScale = 2.4f;
  private static readonly Vector3 BartenderPosition = new(0.35f, 0f, 3.9f);
  private const float BartenderYaw = -1.2f;
  private const float VisitorWomanScale = 1.7f;
  private const float VisitorWomanSeatContact = 0.34f;
  private static readonly Vector3 VisitorWomanPosition =
    new(-1.5f, PatronStoolSeatTop - VisitorWomanSeatContact * VisitorWomanScale, 5.9f);
  private const float VisitorWomanYaw = -0.4f;
  private const float VisitorManScale = 1.95f;
  private const float VisitorManSeatContact = 0.32f;
  private static readonly Vector3 VisitorManPosition =
    new(-1.5f, PatronStoolSeatTop - VisitorManSeatContact * VisitorManScale, 1.9f);
  private const float VisitorManYaw = -0.1f;
  private static readonly Vector3 WindowFixtureLightPosition = new(-4.7f, 3.45f, 4.6f);
  private static readonly Color WindowFixtureLightColor = new(1f, 0.95f, 0.88f);
  private const float WindowFixtureLightEnergy = 0.55f;
  private const float WindowFixtureLightRange = 3.2f;
  private const float WindowFixtureLightAttenuation = 1.2f;
  private static readonly Vector3 FaceFillPosition = new(-3.4f, 2.6f, 9.5f);
  private static readonly Vector3 FaceFillTarget = new(-1.5f, 1.7f, 5.9f);
  private static readonly Color FaceFillColor = new(1f, 0.9f, 0.8f);
  private const float FaceFillEnergy = 4.5f;
  private const float FaceFillRange = 10.0f;
  private const float FaceFillAttenuation = 1.1f;
  private const float FaceFillAngle = 25.0f;
  private const float FaceFillPenumbra = 0.6f;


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

    // ---- menu bar: Back on the left; Rider Lab (once a
    // mission is signed on this planet) on the right -
    // the owner's standing button rule ----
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

    // ---- middle: contracts | bar ----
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
    this.BriefScroll = briefScroll;
    this.BriefBody = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.ScreenInk, HorizontalAlignment.Left, wrap: true);
    this.BriefBody.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    briefScroll.AddChild(this.BriefBody);
    briefScroll.Resized += () => FlowUi.FitTextWidth(briefScroll, this.BriefBody);
    var briefMonitor = FlowUi.Monitor(briefScroll);
    briefMonitor.SizeFlagsVertical = SizeFlags.ExpandFill;
    sv.AddChild(briefMonitor);
    this.Status = FlowUi.MakeLabel("", GameTheme.FlowUi.SmallTextFontSize, GameTheme.FlowUi.Dim, HorizontalAlignment.Left, wrap: true);
    sv.AddChild(this.Status);
    var offersScroll = new ScrollContainer
    {
      SizeFlagsVertical = SizeFlags.ExpandFill,
      SizeFlagsStretchRatio = GameTheme.MissionScreen.OffersStretchRatio,
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
    };
    sv.AddChild(offersScroll);
    this.Offers = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    this.Offers.AddThemeConstantOverride("separation", GameTheme.FlowUi.RowSeparation);
    offersScroll.AddChild(this.Offers);

    var barPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = GameTheme.MissionScreen.BarPanelStretchRatio };
    barPanel.AddThemeStyleboxOverride("panel", FlowUi.Panel(GameTheme.FlowUi.NavySoft, GameTheme.FlowUi.VisualPanelAlpha));
    mid.AddChild(barPanel);
    this.BuildDiorama(barPanel);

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

  private void Accept(int missionIdx)
  {
    // Completed contracts are disabled (owner, 2026-11-16):
    // they can be viewed but never signed again - except an
    // always-available test contract (Babylon), which stays
    // signable after a win (owner's report, 2026-11-29: a
    // completed Babylon could no longer be entered at all).
    if (!StoryProgress.CanSign(FlowMain.PlanetIndex, missionIdx))
    {
      this.Select(missionIdx);
      return;
    }
    FlowMain.MissionIndex = missionIdx;
    WorldConfig.SelectedMission = Planet.Missions[missionIdx];
    // The team for the contract is formed on the next
    // screen (owner, 2026-11-15); the lab follows it.
    this.Flow.GoStoryTeam();
  }

  // Harness hook (--flowtest-nav): sign the first available
  // mission and deploy, as the player's clicks would.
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
            : "Click a patron in the bar, or a contract below - Accept signs and deploys.";

    foreach (var c in this.Offers.GetChildren())
    {
      c.QueueFree();
    }

    foreach (int mi in StoryProgress.UnlockedList(FlowMain.PlanetIndex))
    {
      var mm = Planet.Missions[mi];
      int idx = mi;
      var row = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
      row.AddThemeStyleboxOverride("panel", FlowUi.Panel(
          mi == FlowMain.MissionIndex ? GameTheme.FlowUi.Navy : GameTheme.FlowUi.NavySoft, GameTheme.MissionScreen.OfferRowPanelAlpha));
      row.GuiInput += ev =>
      {
        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        { UiSfx.Play(); this.Select(idx); }
      };
      var h = new HBoxContainer();
      h.AddThemeConstantOverride("separation", GameTheme.MissionScreen.OfferRowSeparation);
      row.AddChild(h);
      var tx = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.Expand, MouseFilter = MouseFilterEnum.Ignore };
      tx.AddThemeConstantOverride("separation", GameTheme.MissionScreen.OfferTextSeparation);
      h.AddChild(tx);
      bool doneRow = StoryProgress.IsCompleted(FlowMain.PlanetIndex, idx);
      var patronColor = GameTheme.FlowUi.Ink;
      if (doneRow) { patronColor = GameTheme.FlowUi.Dim; }
      else if (mi == FlowMain.MissionIndex) { patronColor = GameTheme.FlowUi.Gold; }
      var patron = FlowUi.NavHeading(mm.Patron, GameTheme.MissionScreen.OfferTitleFontSize, patronColor);
      patron.MouseFilter = MouseFilterEnum.Ignore;
      tx.AddChild(patron);
      var pitch = FlowUi.MakeLabel($"“{mm.Pitch}”", GameTheme.FlowUi.SmallTextFontSize, doneRow ? GameTheme.FlowUi.Dim : GameTheme.FlowUi.Ink,
        HorizontalAlignment.Left, wrap: true);
      pitch.MouseFilter = MouseFilterEnum.Ignore;
      tx.AddChild(pitch);
      var meta = FlowUi.MakeLabel($"{mm.Name} · {mm.Type} · {mm.Payment:N0} credits · Threat {FlowUi.ThreatPips(mm.Threat)}", GameTheme.FlowUi.SubTextFontSize,
        GameTheme.FlowUi.Dim);
      meta.MouseFilter = MouseFilterEnum.Ignore;
      tx.AddChild(meta);
      bool isSigned = signed == mm;
      bool isDone = StoryProgress.IsCompleted(FlowMain.PlanetIndex, idx);
      bool canSign = StoryProgress.CanSign(FlowMain.PlanetIndex, idx);
      var acceptLabel = "Accept";
      if (isDone && !canSign) { acceptLabel = "Completed"; }
      else if (isSigned) { acceptLabel = "Signed"; }
      var b = FlowUi.MakeButton(acceptLabel, GameTheme.FlowUi.BodyTextFontSize);
      b.CustomMinimumSize = new Vector2(GameTheme.MissionScreen.AcceptButtonWidth, 0f);
      b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      b.Disabled = isSigned || !canSign;
      b.Pressed += () => this.Accept(idx);
      h.AddChild(b);
      this.Offers.AddChild(row);
    }
    this.RefreshPatrons();
  }

  // Click area for every figure slot (in FigureOrder):
  // clicking a visitor selects their mission, hovering
  // shows the pointing hand. No ring or name text over
  // the characters (owner, 2026-12-27) - the selected
  // contract reads from the offer row on the left.
  private void BuildPatronClickAreas(Node3D root)
  {
    foreach (int fi in FigureOrder)
    {
      var holder = this.Figures[fi];
      var hp = holder.Position;
      var area = new Area3D { Position = hp + Vector3.Up * GameTheme.MissionScreen.PatronClickHeight * VisitorManScale };
      var shape = new CollisionShape3D
      {
        Shape = new SphereShape3D { Radius = GameTheme.MissionScreen.PatronClickRadius }
      };
      area.AddChild(shape);
      int slot = this.PatronMissions.Count;
      area.InputEvent += (cam, ev, pos, normal, shapeIdx) =>
      {
        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
          int mi = this.PatronMissions[slot];
          if (mi >= 0)
          {
            this.Select(mi);
          }
        }
      };
      area.MouseEntered += () => this.MouseDefaultCursorShape = CursorShape.PointingHand;
      area.MouseExited += () => this.MouseDefaultCursorShape = CursorShape.Arrow;
      root.AddChild(area);
      this.PatronMissions.Add(-1);
    }
  }

  public override void _Process(double delta)
  {
    if (this.Holo != null)
    {
      this.Holo.RotateY((float)delta * GameTheme.MissionScreen.HoloSpinRate);
    }
  }

  private static Node3D Patron(Node3D root, Vector3 pos, string modelPath, float yaw, float scale)
  {
    var holder = new Node3D { Position = pos, Rotation = new Vector3(0f, yaw, 0f), Scale = Vector3.One * scale };
    root.AddChild(holder);
    var scene = GD.Load<PackedScene>(modelPath);
    var model = scene.Instantiate<Node3D>();
    holder.AddChild(model);
    // Cast explicitly (owner, 2026-12-27: legs without
    // visible shadows) - do not rely on the GLB import
    // default surviving a re-export.
    foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
    {
      ((MeshInstance3D)node).CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
    }

    return holder;
  }
}
