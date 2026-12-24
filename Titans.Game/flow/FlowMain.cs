using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Titans.Definitions;

namespace Titans;

// The game's front door (project main scene). A quiet orbital
// backdrop - star panorama and a slowly turning planet - behind a
// stack of full-screen UI steps. Both modes are step wizards
// (owner, teams stage); every step has a Back button:
//
//   MapType ──Tournament──► Planet ──► Arena ──► Teams ──► lab ──► duel
//      │
//      └──────Story──────► Planet ──► Missions (bar) ──► Team ──► lab ──► duel
//
// The flow only CHOOSES; WorldConfig carries the choice into the
// duel scene, which builds the right world and opens the RiderLab
// as before. Harness: --flowshot=maptype|planet|missions|arena|bar
// renders one screen, saves /tmp/flow_<name>.png and quits;
// --flowfocus=N injects N ui_down presses before the capture;
// --flowtest-nav walks Story -> planet -> missions -> lab alone.
public partial class FlowMain : Node3D
{
  // Flow state is static so it survives the trip to the lab
  // and back (the lab's Back button reloads this scene).
  public static int PlanetIndex { get; set; } = InitPlanet();
  public static int MissionIndex { get; set; } = InitMission();
  public static int ArenaIndex { get; set; } = InitArena();

  // Harness seeds only: the starting planet / mission /
  // arena, parsed by the one helper that knows the format.
  private static int InitPlanet() => EnvVars.ParseIndex(EnvVars.Planet, 0);
  private static int InitMission() => EnvVars.ParseIndex(EnvVars.Mission, 0);
  private static int InitArena() => EnvVars.ParseIndex(EnvVars.Arena, 0);

  // The wizard screens _Ready can reopen on return from the
  // lab (owner, 2026-11-27: an enum, not string names).
  public enum FlowScreen { None, Planet, Missions, StoryTeam, Arena, Teams }

  // Set by EnterLab; the lab shows its Back button only when
  // the flow brought the player there. StartScreen is set by
  // that button to name the screen _Ready should reopen.
  public static bool FromFlow { get; set; } = EnvVars.Flag(EnvVars.FromFlow); // harness seed
  public static FlowScreen StartScreen { get; set; }

  private const int BackdropLayer = -2;
  private const int LoadingLayer = 5;
  // Harness clocks (--flowtest-nav / --flowfocus / --flowshot).
  private const double NavPlanetTime = 1.0;
  private const double NavMissionsTime = 1.8;
  private const double NavAcceptTime = 2.6;
  private const double FocusStartDelay = 0.5;
  private const double FocusStepInterval = 0.3;
  private const double FlowshotCaptureDelay = 2.2;

  private CanvasLayer Layer;
  private Control Host;
  private Control Screen;
  private string Flowshot;
  private string FlowshotPath; // the capture's full file name, fixed in _Ready when the shot is armed
  private double ShotT;
  private CanvasLayer LoadLayer;
  private Control LoadArt;
  private bool Loading;
  private double LoadT;
  private int FocusTarget, FocusDone;
  private bool NavTest;
  private int NavStep;

  public override void _Ready()
  {
    foreach (var arg in OS.GetCmdlineUserArgs())
    {
      if (arg.StartsWith("--flowshot=", StringComparison.Ordinal))
      {
        this.Flowshot = arg.Substring("--flowshot=".Length);
        // The image's complete name is defined HERE, at
        // setup (owner, 2026-11-27) - never assembled in
        // _Process from the live screen's node name,
        // which only happened to match.
        this.FlowshotPath = $"/tmp/flow_{this.Flowshot}.png";
      }
      if (arg.StartsWith("--flowfocus=", StringComparison.Ordinal))
      {
        this.FocusTarget = int.Parse(MemoryExtensions.AsSpan(arg, "--flowfocus=".Length), CultureInfo.InvariantCulture);
      }

      if (arg == "--flowtest-nav")
      {
        this.NavTest = true;
      }
    }
    UiSfx.Install(this); // UI clicks across the whole wizard (owner, 2026-11-24)
    if (this.Flowshot != null || this.NavTest)
    {
      Dbg.On = true; // harness runs may log (UISFX wiring)
    }

    // Front-door boot (owner, 2026-11-15): arriving at
    // the home screen from a left match (StartScreen
    // unset, no harness entry) starts the wizard fresh -
    // the previous run's selections do not carry over.
    // The lab's Back names a StartScreen, state intact.
    if (this.Flowshot == null && StartScreen == FlowScreen.None && !this.NavTest)
    {
      PlanetIndex = InitPlanet();
      MissionIndex = InitMission();
      ArenaIndex = InitArena();
      WorldConfig.ResetSelections();
      TeamRoster.ResetSelections();
    }

    this.BuildBackdrop();
    this.Layer = new CanvasLayer();
    this.AddChild(this.Layer);
    this.Host = new Control();
    this.Host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    this.Layer.AddChild(this.Host);
    this.BuildLoadingOverlay();

    switch (this.Flowshot)
    {
      case "loading":
        // Harness: hold the loading cover up for its portrait.
        this.Loading = true;
        this.LoadLayer.Visible = true;
        this.GoMapType();
        break;
      case "planet":
        WorldConfig.Mode = WorldConfig.MapMode.Mission;
        this.GoPlanet();
        break;
      case "tournament":
        this.GoTournamentMap();
        break;
      case "arena":
        WorldConfig.Mode = WorldConfig.MapMode.Tournament;
        this.GoArena();
        break;
      case "teams":
        WorldConfig.Mode = WorldConfig.MapMode.Tournament;
        this.GoTeams();
        break;
      case "teams3":
        // Harness: a 3-team bracket with team 3 open, so
        // the team rows carry their '-' buttons (owner's
        // 2026-11-15 screenshot state).
        WorldConfig.Mode = WorldConfig.MapMode.Tournament;
        TeamRoster.Tourney.Clear();
        TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[0]), TeamRoster.Make(RiderSpecs.AvailableRiders[1]) });
        TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.Demeter) });
        TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.Amadeus) });
        TeamRoster.TourneyTeam = 2;
        this.GoTeams();
        break;
      case "storyteam":
        WorldConfig.Mode = WorldConfig.MapMode.Mission;
        this.GoStoryTeam();
        break;
      case "storyteam2": // harness seed: two riders (active + removable)
        WorldConfig.Mode = WorldConfig.MapMode.Mission;
        TeamRoster.EnsureStory();
        TeamRoster.Story.Add(TeamRoster.Make(RiderSpecs.Demeter));
        this.GoStoryTeam();
        break;
      case "bar":
      case "missions":
        WorldConfig.Mode = WorldConfig.MapMode.Mission;
        this.GoMissions();
        break;
      default:
        switch (StartScreen)
        {
          case FlowScreen.Planet: this.GoPlanet(); break;
          case FlowScreen.Missions: this.GoMissions(); break;
          case FlowScreen.StoryTeam: this.GoStoryTeam(); break;
          case FlowScreen.Arena: this.GoArena(); break;
          case FlowScreen.Teams: this.GoTeams(); break;
          default: this.GoMapType(); break;
        }
        StartScreen = FlowScreen.None;
        break;
    }
  }

  public override void _Process(double delta)
  {
    if (this.Loading)
    {
      this.LoadT += delta;
    }

    if (this.NavTest)
    {
      this.ProcessNavTest(delta);
    }
    if (this.FocusTarget > 0)
    {
      this.ShotT += 0; // (timing shares ShotT below via flowshot clock)
      if (this.FocusDone < this.FocusTarget && this.ShotT > FocusStartDelay + this.FocusDone * FocusStepInterval)
      {
        Input.ParseInputEvent(new InputEventAction { Action = "ui_down", Pressed = true });
        Input.ParseInputEvent(new InputEventAction { Action = "ui_down", Pressed = false });
        this.FocusDone++;
      }
    }
    if (this.Flowshot != null)
    {
      this.ShotT += delta;
      if (this.ShotT > FlowshotCaptureDelay)
      {
        this.Flowshot = null;
        var img = this.GetViewport().GetTexture().GetImage();
        img.SavePng(this.FlowshotPath);
        Dbg.Print($"FLOW captured {this.FlowshotPath} size={img.GetSize()}");
        this.GetTree().Quit(0);
      }
    }
  }

  private void Show(Control screen)
  {
    foreach (var c in this.Host.GetChildren()) { this.Host.RemoveChild(c); c.QueueFree(); }
    this.Host.AddChild(screen);
    this.Screen = screen;
    this.CallDeferred("GrabFirstFocus");
  }

  // Keyboard entry point: every screen opens with focus on its
  // first button, so Tab / arrow keys work from the first press.
  private void GrabFirstFocus()
  {
    FindFirstButton(this.Host)?.GrabFocus();
  }

  private static Button FindFirstButton(Node n)
  {
    if (n is Button b && !b.Disabled && b.IsInsideTree())
    {
      return b;
    }

    foreach (var c in n.GetChildren())
    {
      var r = FindFirstButton(c);
      if (r != null)
      {
        return r;
      }
    }
    return null;
  }

  private void BuildLoadingOverlay()
  {
    this.LoadLayer = new CanvasLayer { Layer = LoadingLayer, Visible = false };
    this.AddChild(this.LoadLayer);
    var rect = new ColorRect { Color = GameTheme.FlowUi.LoadingBg };
    rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    this.LoadLayer.AddChild(rect);
    // The loading art (owner): the targeting-reticle
    // rider, plain, over the shared loading background.
    this.LoadArt = FlowUi.MakeLoadingArt();
    this.LoadLayer.AddChild(this.LoadArt);
  }

  public void GoMapType()
  {
    // Backing out to the mode choice starts the wizard
    // fresh (owner's report): no Story pick in Tournament.
    PlanetIndex = InitPlanet();
    MissionIndex = InitMission();
    ArenaIndex = InitArena();
    WorldConfig.ResetSelections();
    TeamRoster.ResetSelections();
    var s = new MapTypeScreen { Name = "maptype" };
    s.OnTournament = () => this.GoTournamentMap();
    s.OnMission = () =>
    {
      WorldConfig.Mode = WorldConfig.MapMode.Mission;
      this.GoPlanet();
    };
    this.Show(s);
  }

  public void GoTournamentMap()
  {
    WorldConfig.Mode = WorldConfig.MapMode.Tournament;
    WorldConfig.SelectedMission = null;
    this.GoPlanet();
  }

  // Wizard step 1 (both modes): the planet screen - selector
  // on the left, the clickable universe map on the right.
  public void GoPlanet()
  {
    this.Show(new PlanetScreen { Name = "planet", Flow = this });
  }

  // Wizard step 2 (Story): the bar - mission slider on the
  // left, clickable patrons on the right.
  public void GoMissions()
  {
    this.Show(new MissionScreen { Name = "missions", Flow = this });
  }

  // Wizard step 3 (Story): the mission team selector -
  // the team for the signed contract is formed here, not
  // in the lab (owner, 2026-11-15). Continue goes to the
  // lab to prepare rider 1, the active rider.
  public void GoStoryTeam()
  {
    this.Show(new StoryTeamScreen { Name = "storyteam", Flow = this });
  }

  // Wizard step 2 (Tournament): the arena screen.
  public void GoArena()
  {
    this.Show(new ArenaScreen { Name = "arena", Flow = this });
  }

  // Wizard step 3 (Tournament): the team selector - teams
  // on the left, the open team's riders on the right,
  // Randomize in the control panel. From there, Continue
  // goes to the lab to prepare the player's own rider.
  public void GoTeams()
  {
    this.Show(new TeamSelectScreen { Name = "teams", Flow = this });
  }

  // Command Center / Rider Lab: load the duel scene, which opens
  // the RiderLab. From the orbital screen the current pick becomes
  // the contract; from the bar, the signed contract stands.
  public void EnterLab(bool fromPlanet = false)
  {
    // A fresh mission starts with an empty reputation
    // tally (owner, 2026-12-09): rider losses settle
    // only at completion, so a mission that ends without
    // one costs nothing and never leaks into the next.
    if (WorldConfig.IsMission) { Reputation.ClearPendingLosses(); }
    // The orbital pick becomes the contract FIRST - reading
    // its biome before this assignment threw on a null
    // SelectedMission and the Command center button read as
    // dead (owner's report).
    if (WorldConfig.IsMission && (fromPlanet || WorldConfig.SelectedMission == null))
    {
      WorldConfig.SelectedMission = MissionCatalog.Planets[PlanetIndex].Missions[MissionIndex];
    }
    // The lab prepares rider 1, the active rider (owner,
    // 2026-11-15): the team itself is formed on the team
    // screen before the lab, so the edited slot is 0.
    if (WorldConfig.IsMission) { TeamRoster.EnsureStory(); TeamRoster.StorySlot = 0; }
    // The selected map's PREDEFINED biome (owner: the
    // player never picks a map type): the contract's ground
    // on the mission path, the arena's on the tournament
    // path. AOT_BIOME still overrides for harnesses.
    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Biome)))
    {
      WorldConfig.Biome = WorldConfig.IsMission
                ? WorldConfig.SelectedMission.Biome
                : ArenaCatalog.Arenas[ArenaIndex].Biome;
    }
    // The contract's building kit (City contracts only;
    // tournament arenas keep the procedural buildings).
    // AOT_CITYKIT, when set, was already applied at startup.
    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.CityKit)))
    {
      WorldConfig.CityKit = WorldConfig.IsMission
                ? WorldConfig.SelectedMission.CityKit : -1;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Flat)))
    {
      WorldConfig.FlatWorld = WorldConfig.IsMission
                && WorldConfig.SelectedMission.FlatTerrain;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Snow)))
    {
      WorldConfig.SnowGround = WorldConfig.IsMission
                && WorldConfig.SelectedMission.SnowGround;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Lunar)))
    {
      WorldConfig.LunarDay = WorldConfig.IsMission
                && WorldConfig.SelectedMission.LunarDay;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Ascent)))
    {
      WorldConfig.Map = WorldConfig.IsMission
                ? WorldConfig.SelectedMission.Map : MapKind.Standard;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Photoreal)))
    {
      WorldConfig.Photoreal = WorldConfig.IsMission
                && WorldConfig.SelectedMission.Photoreal;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Sky)))
    {
      WorldConfig.SkyTex = WorldConfig.IsMission
                ? WorldConfig.SelectedMission.SkyTex
                : ArenaCatalog.Arenas[ArenaIndex].SkyTex;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.SkyTile)))
    {
      WorldConfig.SkyTile = WorldConfig.IsMission ? WorldConfig.SelectedMission.SkyTile : "";
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.Stars)))
    {
      WorldConfig.SkyStars = WorldConfig.IsMission && WorldConfig.SelectedMission.ProceduralStars;
    }

    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.SkySphere)))
    {
      WorldConfig.SkySphere = WorldConfig.IsMission && WorldConfig.SelectedMission.SkySphere;
    }
    if (string.IsNullOrEmpty(EnvVars.Value(EnvVars.SkyPoleCap)))
    {
      WorldConfig.SkyPoleCap = WorldConfig.IsMission && WorldConfig.SelectedMission.SkyPoleCap;
    }

    // Selections final: the world caches build for THIS
    // match, never a previous match's world.
    WorldConfig.InvalidateWorldCaches();
    FromFlow = true;
    _ = this.EnterLabScene();
  }

  // The duel scene takes seconds to build (terrain, textures,
  // riders), which used to read as a freeze. Show the loading
  // overlay, let it paint, then load the scene on a thread and
  // swap when it is ready - the overlay's last frame stays up
  // through the brief instantiation hitch.
  private async Task EnterLabScene()
  {
    if (this.Loading)
    {
      return;
    }

    this.Loading = true;
    this.LoadLayer.Visible = true;
    await this.ToSignal(this.GetTree(), SceneTree.SignalName.ProcessFrame);
    await this.ToSignal(this.GetTree(), SceneTree.SignalName.ProcessFrame);
    const string path = Paths.DuelScene;
    if (ResourceLoader.LoadThreadedRequest(path) != Error.Ok)
    {
      this.GetTree().ChangeSceneToFile(path);
      return;
    }
    var progress = new Godot.Collections.Array(); // status only; no % shown (owner: it was wrong anyway)
    while (true)
    {
      var st = ResourceLoader.LoadThreadedGetStatus(path, progress);
      if (st == ResourceLoader.ThreadLoadStatus.Loaded)
      {
        var packed = (PackedScene)ResourceLoader.LoadThreadedGet(path);
        this.GetTree().ChangeSceneToPacked(packed);
        return;
      }
      if (st == ResourceLoader.ThreadLoadStatus.Failed ||
          st == ResourceLoader.ThreadLoadStatus.InvalidResource)
      {
        this.GetTree().ChangeSceneToFile(path);
        return;
      }
      await this.ToSignal(this.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
  }

  private void BuildBackdrop()
  {
    // A real orbital photograph behind every menu screen (the
    // owner's reference shot), cover-fitted to the window. The
    // screens' translucent panels let it breathe through.
    var layer = new CanvasLayer { Layer = BackdropLayer };
    this.AddChild(layer);
    var bg = new TextureRect
    {
      Texture = GD.Load<Texture2D>(Paths.SpaceBackground),
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
      MouseFilter = Control.MouseFilterEnum.Ignore
    };
    bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    layer.AddChild(bg);
  }
}
