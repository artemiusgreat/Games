using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Walkable outpost bar sub-game (owner, 2027-01-01):
// entered from the rider game with E at a welcoming
// outpost. Third-person Soldier, WASD + mouse, E talks
// to NPCs (Freelancer-style mission popup, Titans
// styling), H draws the handgun, Q leaves. Hosted as
// an overlay in its own SubViewport world while the
// duel tree is paused; ProcessMode.Always keeps it
// running behind that pause.
public partial class BarGame : Control
{
  public Action OnExit { get; set; }
  public string OutpostName { get; set; } = "Outpost";

  private BarScene Scene;
  private BarPlayer Player;
  private Camera3D Cam;
  private Label Prompt;
  private Label Crosshair;
  private PanelContainer Popup;
  private Label PopupTitle, PopupBody;
  private Button PopupAccept;
  private AudioStreamPlayer Music;
  private float CamYaw;
  private float CamPitch = 0.25f;
  private int PopupNpc = -1;
  private ulong OpenedAt;

  private sealed class Npc
  {
    public Node3D Holder;
    public string Name;
    public int Planet;
    public int Mission = -1;
    public bool Alive = true;
    public float FallT = -1f;
    public Vector3 BasePos;
    public Quaternion BaseQuat;
    public bool FallSide;
  }
  private readonly List<Npc> Npcs = new();

  private const float CamDistance = 3.0f;
  private const float CamHeight = 1.65f;
  // Shoulder offset (owner, 2027-01-02): camera and
  // aim target shift right so the player stands left
  // of screen centre and the reticle points past him
  // at the target, not at his back.
  private const float CamShoulderOffset = 0.65f;
  private const float MouseSensitivity = 0.0032f;
  private const float InteractRange = 2.4f;
  private const float MusicVolumeDb = -16f;
  private static readonly Vector3 SpawnPos = new(-2.9f, 0f, 8.6f);

  public override void _Ready()
  {
    this.ProcessMode = ProcessModeEnum.Always;
    this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    this.OpenedAt = Time.GetTicksMsec();

    var svc = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
    svc.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    this.AddChild(svc);
    var sv = new SubViewport
    {
      Size = new Vector2I(1600, 900),
      RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
      OwnWorld3D = true,
    };
    svc.AddChild(sv);

    var planet = MissionCatalog.Planets[FlowMain.PlanetIndex];
    this.Scene = new BarScene();
    sv.AddChild(this.Scene);
    this.Scene.Build(planet);
    this.Player = new BarPlayer { Position = SpawnPos };
    sv.AddChild(this.Player);
    this.Cam = new Camera3D { Fov = GameTheme.MissionScreen.DioramaCameraFov };
    sv.AddChild(this.Cam);
    // Warm fill over the entry end so the player does
    // not read as a black silhouette (pick).
    sv.AddChild(new OmniLight3D
    {
      Position = new Vector3(-2.9f, 3.2f, 9.5f),
      LightColor = new Color(1f, 0.88f, 0.74f),
      LightEnergy = 2.2f,
      OmniRange = 9f,
      ShadowEnabled = false,
    });
    this.BuildNpcs(planet);
    this.BuildGun();

    this.Prompt = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.Ink, HorizontalAlignment.Center);
    this.Prompt.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
    this.Prompt.Position = new Vector2(-320f, -64f);
    this.Prompt.Size = new Vector2(640f, 30f);
    this.AddChild(this.Prompt);
    this.Crosshair = FlowUi.MakeLabel("+", 22, GameTheme.FlowUi.Ink, HorizontalAlignment.Center);
    this.Crosshair.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
    this.Crosshair.Position = new Vector2(-20f, -16f);
    this.Crosshair.Size = new Vector2(40f, 32f);
    this.Crosshair.Visible = false;
    this.AddChild(this.Crosshair);
    this.BuildPopup();

    this.Music = new AudioStreamPlayer
    {
      Stream = GD.Load<AudioStream>(Paths.BarMusic),
      VolumeDb = MusicVolumeDb,
      ProcessMode = ProcessModeEnum.Always,
    };
    this.AddChild(this.Music);
    this.Music.Play();
    Input.MouseMode = Input.MouseModeEnum.Captured;
    Dbg.Print($"BARGAME open at {this.OutpostName} npcs={this.Npcs.Count}");
  }

  private void BuildNpcs(PlanetDef planet)
  {
    var unlocked = StoryProgress.UnlockedList(FlowMain.PlanetIndex);
    // Visitors offer the unlocked contracts in order;
    // the bartender talks, offers nothing.
    for (int i = 0; i < this.Scene.Visitors.Count; i++)
    {
      int mission = i < unlocked.Count ? unlocked[i] : -1;
      string name = mission >= 0 ? planet.Missions[mission].Patron : "Visitor";
      this.Npcs.Add(new Npc
      {
        Holder = this.Scene.Visitors[i],
        Name = name,
        Planet = FlowMain.PlanetIndex,
        Mission = mission,
        BasePos = this.Scene.Visitors[i].Position,
        BaseQuat = this.Scene.Visitors[i].Quaternion,
        FallSide = true,
      });
    }
    this.Npcs.Add(new Npc
    {
      Holder = this.Scene.Bartender,
      Name = "Bartender",
      Planet = FlowMain.PlanetIndex,
      Mission = -1,
      BasePos = this.Scene.Bartender.Position,
      BaseQuat = this.Scene.Bartender.Quaternion,
      FallSide = false,
    });
  }

  private void BuildPopup()
  {
    this.Popup = new PanelContainer { Visible = false };
    this.Popup.AddThemeStyleboxOverride("panel", FlowUi.Panel(GameTheme.FlowUi.Navy));
    this.Popup.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
    this.Popup.Position = new Vector2(-330f, -240f);
    this.Popup.Size = new Vector2(660f, 480f);
    this.AddChild(this.Popup);
    var v = new VBoxContainer();
    v.AddThemeConstantOverride("separation", GameTheme.FlowUi.PanelColumnSeparation);
    this.Popup.AddChild(v);
    this.PopupTitle = FlowUi.NavHeading("", GameTheme.FlowUi.SectionHeadingFontSize, GameTheme.FlowUi.Gold);
    v.AddChild(this.PopupTitle);
    var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    this.PopupBody = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.ScreenInk, HorizontalAlignment.Left, wrap: true);
    this.PopupBody.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    scroll.AddChild(this.PopupBody);
    scroll.Resized += () => FlowUi.FitTextWidth(scroll, this.PopupBody);
    var monitor = FlowUi.Monitor(scroll);
    monitor.SizeFlagsVertical = SizeFlags.ExpandFill;
    v.AddChild(monitor);
    var row = new HBoxContainer();
    row.AddThemeConstantOverride("separation", GameTheme.FlowUi.MenuSeparation);
    v.AddChild(row);
    this.PopupAccept = FlowUi.MakeButton("Accept", GameTheme.FlowUi.BodyTextFontSize);
    this.PopupAccept.Pressed += this.AcceptPopupMission;
    row.AddChild(this.PopupAccept);
    row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
    var close = FlowUi.MakeButton("Close", GameTheme.FlowUi.BodyTextFontSize);
    close.Pressed += this.ClosePopup;
    row.AddChild(close);
  }

  private int NearestNpc()
  {
    int best = -1;
    float bestD = InteractRange;
    for (int i = 0; i < this.Npcs.Count; i++)
    {
      if (!this.Npcs[i].Alive)
      {
        continue;
      }
      float d = this.Player.Position.DistanceTo(this.Npcs[i].Holder.Position);
      if (d < bestD)
      {
        bestD = d;
        best = i;
      }
    }
    return best;
  }

  public override void _Process(double delta)
  {
    float dt = (float)delta;
    if (this.Scene?.Holo != null)
    {
      this.Scene.Holo.RotateY(dt * GameTheme.MissionScreen.HoloSpinRate);
    }
    bool popupOpen = this.Popup != null && this.Popup.Visible;
    this.StepGunFx(dt);
    this.StepNpcFalls(dt);
    this.Player.AimPitch = -this.CamPitch;
    this.Player.Step(dt, this.CamYaw, popupOpen);
    var right = new Vector3(Mathf.Cos(this.CamYaw), 0f, -Mathf.Sin(this.CamYaw));
    // Looking up (owner, 2027-01-02: mouse blocked, could
    // not shoot the ceiling): the old pitch clamp stopped
    // at -0.15, about 9 degrees above level. Pitch now
    // reaches -0.9; the look target rises and the boom
    // shortens as pitch drops, so the camera stays off
    // the floor instead of burying itself.
    float lookUp = Mathf.Max(0f, -this.CamPitch);
    var target = this.Player.Position + Vector3.Up * (CamHeight + lookUp * 1.1f) + right * CamShoulderOffset;
    var offset = new Vector3(0f, 0f, CamDistance * (1f - lookUp * 0.35f))
      .Rotated(Vector3.Right, -this.CamPitch)
      .Rotated(Vector3.Up, this.CamYaw);
    this.Cam.Position = target + offset;
    this.Cam.LookAt(target, Vector3.Up);
    int near = popupOpen ? -1 : this.NearestNpc();
    this.Prompt.Text = near >= 0
      ? $"[E] Talk - {this.Npcs[near].Name}    [H] Handgun    [Q] Leave bar"
      : "[H] Handgun    [Q] Leave bar";
    this.Crosshair.Visible = this.Player.GunDrawn && !popupOpen;
  }

  public override void _Input(InputEvent @event)
  {
    if (@event is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured
      && !(this.Popup?.Visible ?? false))
    {
      this.CamYaw -= mm.Relative.X * MouseSensitivity;
      this.CamPitch = Mathf.Clamp(this.CamPitch + mm.Relative.Y * MouseSensitivity, -0.9f, 0.95f);
    }
    else if (@event is InputEventKey k && k.Pressed && !k.Echo)
    {
      this.HandleKey(k.Keycode);
    }
    else if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left
      && this.Player.GunDrawn && !(this.Popup?.Visible ?? false))
    {
      this.Shoot();
    }
  }

  private void HandleKey(Key key)
  {
    bool popupOpen = this.Popup.Visible;
    switch (key)
    {
      case Key.Escape:
        // Esc belongs to the rider game (its exit
        // popup); it only closes the mission popup
        // here, never leaves the bar (owner, 2027-01-02).
        if (popupOpen) { this.ClosePopup(); }
        break;
      case Key.Q:
        if (Time.GetTicksMsec() - this.OpenedAt < 250)
        {
          return;
        }
        if (popupOpen) { this.ClosePopup(); }
        else { this.Exit(); }
        break;
      case Key.E:
        if (!popupOpen)
        {
          int near = this.NearestNpc();
          if (near >= 0)
          {
            this.OpenPopup(near);
          }
        }
        break;
      case Key.H:
        if (!popupOpen)
        {
          this.ToggleGun();
        }
        break;
    }
  }

  private void Exit()
  {
    this.Music?.Stop();
    Input.MouseMode = Input.MouseModeEnum.Visible;
    Dbg.Print("BARGAME exit");
    this.OnExit?.Invoke();
    this.QueueFree();
  }

  // Harness hooks for captures.
  public void HarnessTalk()
  {
    this.Player.Position = new Vector3(-2.9f, 0f, 7.6f);
    this.OpenPopup(0);
  }

  public void HarnessWalk()
  {
    this.Player.Position = new Vector3(-2.9f, 0f, 8.6f);
    this.Player.Yaw = Mathf.Pi;
    this.CamYaw = Mathf.Pi / 2f;
    this.CamPitch = 0.12f;
    this.Player.HarnessWalkPose();
    this._Process(0.016);
    this.Player.HarnessWalkPose();
  }

  public void HarnessGun()
  {
    this.Player.Position = new Vector3(-2.9f, 0f, 8.6f);
    this.CamYaw = -0.54f;
    this.CamPitch = 0.02f;
    if (!this.Player.GunDrawn)
    {
      this.ToggleGun();
    }
    this._Process(0.016);
    this.Shoot();
  }
}
