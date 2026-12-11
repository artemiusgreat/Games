using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Wizard step 2 (Story, owner - teams stage): pick the mission.
// Left: the mission selector (slider) with the briefing monitor
// and the offer rows - every available mission with its own
// Accept button (the old "Command center" top button is gone).
// Right: the 3D port bar; the patrons standing in it are the
// people offering the missions on the left, name-labelled and
// CLICKABLE - clicking a patron selects their mission in the
// slider, exactly like clicking the offer row. Accept signs
// the mission and advances to the Rider Lab.
public partial class MissionScreen : Control
{
  public FlowMain Flow { get; set; }

  private Label SelName, BriefBody, Status;
  private ScrollContainer BriefScroll;
  private VBoxContainer Offers;
  private MeshInstance3D Holo;
  private readonly List<Node3D> Figures = new();
  private readonly List<(Label3D Name, MeshInstance3D Ring, int Mission)> PatronUi = new();
  // Figure slots in assignment order: the two bar stools, the
  // table guest, the counter end, and the bartender last.
  private static readonly int[] FigureOrder = { 1, 2, 3, 4, 0 };

  // Diorama lighting: backdrop, ambient and the key light.
  // Bar-scene factory values (the furniture placement is
  // scene data; these are the shared piece recipes).
  private static readonly Vector3 StoolPostSize = new(0.12f, 0.56f, 0.12f);
  private static readonly float[] TableXs = { -3.9f, 4.3f }; // the two side tables' centres
  private static readonly Vector3 TableLegSize = new(0.1f, 0.78f, 0.1f);
  private static readonly Vector3 ChairSize = new(0.5f, 0.9f, 0.5f);
  private static readonly Vector3 CandleOffset = new(0.2f, 0.90f, 0.1f); // from the table centre (z against GameTheme.MissionScreen.TableZ)
  private static readonly Vector3 CandleSize = new(0.08f, 0.18f, 0.08f);
  private static readonly Vector3 HoloPosition = new(3.6f, 1.75f, -2.6f);
  private static readonly Vector3[] PendantPositions =
  {
        new(0.7f, 3.1f, -2.2f), new(-3.9f, 2.9f, -0.6f), new(4.3f, 2.9f, -0.6f)
    };
  private static readonly Vector3 PendantShadeOffset = new(0f, 0.35f, 0f);
  private static readonly Vector3 PendantShadeSize = new(0.3f, 0.12f, 0.3f);
  // Diorama camera and sun (owner, 2026-11-27).
  private static readonly Vector3 DioramaCameraPosition = new(0f, 2.3f, 6.2f);
  private static readonly Vector3 DioramaCameraTarget = new(0.3f, 1.0f, -2.6f);
  private static readonly Vector3 DioramaSunRotation = new(-0.9f, 0.4f, 0f);
  // Diorama material palette (the Mat() recipes' colours
  // and roughnesses; furniture placement stays scene data
  // in the Box() calls).
  // The bar patrons' shirt colors, in creation order
  // (0 bartender, 1-2 seated, 3-4 standing).
  private static readonly Color[] PatronShirts =
  {
        new(0.55f, 0.48f, 0.40f), new(0.20f, 0.30f, 0.55f), new(0.45f, 0.20f, 0.16f),
        new(0.25f, 0.38f, 0.28f), new(0.38f, 0.33f, 0.45f)
    };
  // Back-bar bottle row: count, spacing and the bottle
  // piece recipe (the shelves share the row step).
  private static readonly Color[] BottleColors =
  {
        new(0.2f, 0.75f, 0.35f), new(0.85f, 0.55f, 0.15f),
        new(0.3f, 0.5f, 0.95f), new(0.8f, 0.25f, 0.3f)
    };
  private static readonly Vector3 BottleSize = new(0.09f, 0.28f, 0.09f);
  // Screen-side values (owner, 2026-11-27): the contracts
  // column stretch, the selector font size, the offer rows'
  // panel alpha and inner text separation.
  // Patron UI placement heights.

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

  // Map the unlocked missions onto the bar's figures (in
  // FigureOrder), (re)labelling each patron and showing the
  // selection ring under the selected mission's patron.
  private void BuildPatronUi(Node3D root)
  {
    foreach (int fi in FigureOrder)
    {
      var holder = this.Figures[fi];
      var hp = holder.Position;
      var label = new Label3D
      {
        Text = "",
        PixelSize = GameTheme.MissionScreen.PatronLabelPixelSize,
        FontSize = GameTheme.MissionScreen.PatronLabelFontSize,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        Shaded = false,
        Modulate = GameTheme.FlowUi.Ink,
        OutlineSize = GameTheme.MissionScreen.PatronLabelOutlineSize,
        OutlineModulate = GameTheme.MissionScreen.PatronLabelOutlineColor,
        HorizontalAlignment = HorizontalAlignment.Center,
        Position = hp + Vector3.Up * GameTheme.MissionScreen.PatronLabelHeight,
        Visible = false
      };
      root.AddChild(label);
      var ring = new MeshInstance3D
      {
        Mesh = new TorusMesh
        {
          InnerRadius = GameTheme.MissionScreen.PatronRingInnerRadius,
          OuterRadius = GameTheme.MissionScreen.PatronRingOuterRadius,
          Rings = GameTheme.MissionScreen.PatronRingSegments,
          RingSegments = GameTheme.MissionScreen.PatronRingSegmentSides
        },
        Position = new Vector3(hp.X, GameTheme.MissionScreen.PatronRingHeight, hp.Z),
        Visible = false
      };
      ring.MaterialOverride = new StandardMaterial3D
      {
        AlbedoColor = GameTheme.FlowUi.Gold,
        EmissionEnabled = true,
        Emission = GameTheme.FlowUi.Gold,
        EmissionEnergyMultiplier = GameTheme.MissionScreen.PatronRingEmissionEnergy,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
      };
      root.AddChild(ring);
      var area = new Area3D { Position = hp + Vector3.Up * GameTheme.MissionScreen.PatronClickHeight };
      var shape = new CollisionShape3D
      {
        Shape = new SphereShape3D { Radius = GameTheme.MissionScreen.PatronClickRadius }
      };
      area.AddChild(shape);
      int slot = this.PatronUi.Count;
      area.InputEvent += (cam, ev, pos, normal, shapeIdx) =>
      {
        if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
          int mi = this.PatronUi[slot].Mission;
          if (mi >= 0)
          {
            this.Select(mi);
          }
        }
      };
      area.MouseEntered += () => this.MouseDefaultCursorShape = CursorShape.PointingHand;
      area.MouseExited += () => this.MouseDefaultCursorShape = CursorShape.Arrow;
      root.AddChild(area);
      this.PatronUi.Add((label, ring, -1));
    }
  }

  public override void _Process(double delta)
  {
    if (this.Holo != null)
    {
      this.Holo.RotateY((float)delta * GameTheme.MissionScreen.HoloSpinRate);
    }
  }

  private void Patron(Node3D root, Vector3 pos, Color suit, float yaw)
  {
    var holder = new Node3D { Position = pos, Rotation = new Vector3(0f, yaw, 0f) };
    root.AddChild(holder);
    this.Figures.Add(holder);
    var body = new MeshInstance3D
    {
      Mesh = new CapsuleMesh
      {
        Radius = GameTheme.MissionScreen.PatronBodyRadius,
        Height = GameTheme.MissionScreen.PatronBodyHeight,
        RadialSegments =
        GameTheme.MissionScreen.PatronBodySegments
      },
      MaterialOverride = new StandardMaterial3D { AlbedoColor = suit, Roughness = GameTheme.MissionScreen.PatronSuitRoughness },
      Position = Vector3.Up * GameTheme.MissionScreen.PatronBodyHeightOffset
    };
    holder.AddChild(body);
    var head = new MeshInstance3D
    {
      Mesh = new SphereMesh
      {
        Radius = GameTheme.MissionScreen.PatronHeadRadius,
        Height = GameTheme.MissionScreen.PatronHeadRadius * 2f,
        RadialSegments =
        GameTheme.MissionScreen.PatronHeadSegments,
        Rings = GameTheme.MissionScreen.PatronHeadRings
      },
      MaterialOverride = new StandardMaterial3D
      {
        AlbedoColor = GameTheme.MissionScreen.PatronSkinColor,
        Roughness =
        GameTheme.MissionScreen.PatronSkinRoughness
      },
      Position = Vector3.Up * GameTheme.MissionScreen.PatronHeadHeightOffset
    };
    holder.AddChild(head);
  }
}
