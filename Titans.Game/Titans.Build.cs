using Godot;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Titans.Definitions;

namespace Titans;

// Titans: two-rider duel - a PLAYER rider vs an ENEMY rider, each
// fielding a chassis chosen in the RiderLab (the chassis
// live in Data/RiderSpec.cs; code names the ROLES,
// the specs name the machines). W/S throttle along the legs
// heading, A/D turn the legs, mouse twists/pitches the torso
// (full 360), chase camera on the torso facing, crosshair.
// The enemy brain advances when far, backs off when close and
// orbits in the mid band; its torso tracks the player.
// Collisions are kinematic circles resolved in code (no physics
// bodies); terrain height stays with Main.HeightAt.
//
// This class is split into partial modules (round 22):
//   Titans.cs            fields, _Ready, _Process, combat stepper, reset
//   Titans.Player.cs     input            Titans.Enemy.cs    AI + gunnery
//   Titans.Weapons.cs    aim/fire/damage  Titans.Fx.cs       particles/feedback
//   Titans.Audio.cs      sound            Titans.Environment.cs world + props
//   Titans.Lab.cs        lab/construction Titans.Hud.cs      cockpit panel
//   Titans.Camera.cs     captures/camera  Titans.Harness.cs  test drivers
// The duel scene (Duel.tscn, the project's main
// scene) runs this same class with the photo dressing on.
// Verification: --duel-test / --weapons-test / --breakable-test /
// --terrain-test / --photo-test run scripted choreographies and
// capture proof frames.

public partial class Titans : Node3D
{

  // Shadow softness (owner, 2026-12-05 round 5): at the
  // default blur of 1 the moon's shadow terminator on a
  // hillside is a razor edge - a lit snow facet against
  // shadowed slope along the ridge's silhouette, straight
  // runs and corners included - and three rounds of
  // terrain-shader changes could not move it because it
  // was never in the terrain shader. 2.5 spreads the
  // terminator over a few texels; split blending (set in
  // the rig build) keeps its softness from changing
  // abruptly at a cascade boundary.
  private const float SunShadowBlur = 2.5f;

  // The loading cover over the staged build: the shared
  // loading background and art, ripple bar included.
  private void ShowBuildCover()
  {
    this.BuildCover = new CanvasLayer { Layer = BuildCoverLayer };
    var buildBg = new ColorRect { Color = GameTheme.FlowUi.LoadingBg };
    buildBg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    this.BuildCover.AddChild(buildBg);
    this.BuildCover.AddChild(FlowUi.MakeLoadingArt());
    this.AddChild(this.BuildCover);
  }

  // Threaded preloads for the staged build (owner,
  // 2026-12-11): the map's dressing scene and every
  // chassis this match will build start loading on
  // Godot's loader thread the moment the cover goes up,
  // overlapping the sky/terrain chunks instead of
  // freezing the ripple inside each rider build (a
  // first-build chassis FBX load measured as most of
  // that rider's chunk). AwaitPreload claims each one
  // into the resource cache before its build step.
  private void StartPreloads()
  {
    var paths = new HashSet<string>(Maps.Active.PreloadScenes)
    {
      this.PlayerSpec.ModelPath,
      this.EnemySpec.ModelPath,
    };
    if (WorldConfig.IsMission)
    {
      // Camp guards muster from the house rosters and a
      // rogue camp from the whole roster: every chassis
      // can take the field.
      foreach (var spec in RiderSpecs.AvailableRiders)
      {
        paths.Add(spec.ModelPath);
      }
    }
    else
    {
      paths.Add(FfaPartner(this.EnemySpec).ModelPath);
      foreach (var team in TeamRoster.Tourney)
      {
        foreach (var member in team)
        {
          paths.Add(member.Spec.ModelPath);
        }
      }
    }
    foreach (var path in paths)
    {
      ResourceLoader.LoadThreadedRequest(path);
    }

    Dbg.Print($"LOADSTEP preloads started: {paths.Count} scenes");
  }

  // Wait (yielding frames) for a preloaded scene to land
  // in the resource cache, so the synchronous GD.Load in
  // the build step that follows returns at once. A path
  // that was never preloaded, or whose load failed,
  // returns immediately - the build step's own load then
  // behaves exactly as it did before preloads existed.
  private async Task AwaitPreload(string path)
  {
    var progress = new Godot.Collections.Array();
    while (true)
    {
      var st = ResourceLoader.LoadThreadedGetStatus(path, progress);
      if (st == ResourceLoader.ThreadLoadStatus.Loaded)
      {
        ResourceLoader.LoadThreadedGet(path); // claim into the cache
        return;
      }

      if (st != ResourceLoader.ThreadLoadStatus.InProgress)
      {
        return;
      }

      await this.BuildFrame();
    }
  }

  // The lab's two shadowless lights: the frontal fill
  // and the warm key (owner, 2026-12-12). Both stay
  // hidden outside the lab.
  private void BuildLabLights()
  {
    this.LabLight = new DirectionalLight3D
    {
      LightEnergy = GameTheme.World.LabFillEnergy,
      LightColor = GameTheme.World.LabFillColor,
      ShadowEnabled = false,
      Visible = false
    };
    this.AddChild(this.LabLight);
    this.LabKeyLight = new DirectionalLight3D
    {
      LightEnergy = GameTheme.RiderLab.LabKeyLightEnergy,
      LightColor = GameTheme.RiderLab.LabKeyLightColor,
      ShadowEnabled = false,
      Visible = false
    };
    this.AddChild(this.LabKeyLight);
  }

  private async Task BuildSkyAndTerrain()
  {
    if (this.PhotoMode)
    {
      this.Photo = true; // the photoreal scene's own declaration
    }

    this.Hit = new HitModel();
    // The map shell goes in first (step 3, phase 5): terrain + dressing under it; the light rig stays on the root (see MapNode).
    this.Map = new MapNode { Name = "Map", Heightfield = Main.ActiveHeightfield };
    this.AddChild(this.Map);

    var sun = new DirectionalLight3D
    {
      RotationDegrees = new Vector3(GameTheme.World.SunPitchDeg, GameTheme.World.SunYawDeg, 0f),
      ShadowEnabled = true,
      // Shadow depth (owner, 2026-11-11 round 6:
      // 'rider's shadow looks too bright and
      // unrealistic'): 0.28 leaked so much sun that a
      // rider in shadow read as fully lit; 0.55
      // restores real shade.
      ShadowOpacity = GameTheme.World.SunShadowOpacity,
      ShadowBlur = SunShadowBlur,
      LightEnergy = GameTheme.World.SunEnergy,
      LightColor = GameTheme.World.SunColor
    };
    sun.DirectionalShadowMaxDistance = GameTheme.World.SunShadowMaxDistance;
    sun.DirectionalShadowBlendSplits = true;
    this.AddChild(sun);
    this.BuildLabLights();
    this.HeroLight = new OmniLight3D
    {
      // Gentler fill (owner round 6): at 0.55 the
      // shadowless pool flattened the rider - no dark
      // side anywhere. 0.30 keeps him readable in shade
      // while his shadow side can actually go dark.
      LightEnergy = GameTheme.World.HeroFillEnergy,
      LightColor = GameTheme.World.HeroFillColor,
      OmniRange = GameTheme.World.HeroFillRange,
      ShadowEnabled = false
    };
    this.AddChild(this.HeroLight);
    var skyMat = new ProceduralSkyMaterial
    {
      SkyTopColor = GameTheme.World.DuelSkyTopColor,
      SkyHorizonColor = GameTheme.World.DuelSkyHorizonColor,
      SkyCurve = GameTheme.World.DuelSkyCurve,
      SkyEnergyMultiplier = 1.0f,
      GroundBottomColor = GameTheme.World.DuelGroundBottomColor,
      GroundHorizonColor = GameTheme.World.DuelGroundHorizonColor,
      GroundCurve = GameTheme.World.DuelGroundCurve
    };
    var duelEnv = new Environment
    {
      BackgroundMode = Environment.BGMode.Sky,
      Sky = new Sky { SkyMaterial = skyMat },
      AmbientLightSource = Environment.AmbientSource.Sky,
      // 0.62 washed the baked panel/normal detail out to flat
      // color (owner: 'riders look like solid default material').
      // Lower ambient + stronger sun lets the texture and normal
      // maps model the surface again; fog thinned to match.
      AmbientLightEnergy = GameTheme.World.DuelAmbientEnergy,
      ReflectedLightSource = Environment.ReflectionSource.Sky,
      TonemapMode = Environment.ToneMapper.Aces,
      FogEnabled = true,
      FogLightColor = WorldConfig.Biome switch
      {
        WorldConfig.BiomeKind.Desert => GameTheme.World.FogDesertColor,
        WorldConfig.BiomeKind.City => GameTheme.World.FogCityColor,
        _ => GameTheme.World.FogForestColor
      },
      FogDensity = WorldConfig.IsMission ? GameTheme.World.FogDensityMission : GameTheme.World.FogDensityArena,
      FogSunScatter = GameTheme.World.FogSunScatter
    };
    // A Photoreal contract takes the photo environment
    // tune in the standard scene too (owner, 2026-11-20,
    // consolidated on Babylon): SDFGI bounce, SSAO,
    // volumetric haze, glow and the deeper contrast look.
    if (this.Photo || WorldConfig.Photoreal)
    {
      PhotoEnv.Tune(duelEnv, sun);
    }

    ApplyMapSky(duelEnv, sun);
    this.AddChild(new WorldEnvironment { Environment = duelEnv });

    // Staged build (owner, 2026-11-14: 'ripple effect is
    // not visible on load, line is not moving'): the duel
    // scene used to build everything in one synchronous
    // _Ready, so the loading cover's last frame froze for
    // the whole load. The cover goes up first (in _Ready)
    // and the world builds in chunks between frames - the
    // ripple keeps sweeping while terrain, dressing and
    // riders stream in. _Process and _Input stay gated on
    // Built until the last chunk lands.
    await this.BuildFrame();
    this.LoadMark("sky+env");

    var terrainMi = this.BuildTerrainMesh();
    this.LoadMark("terrain-mesh");
    await this.BuildFrame(); // staged build: mesh in, skin next
    this.SkinTerrain(terrainMi);
    this.LoadMark("terrain-skin");
    await this.BuildFrame(); // staged build: ground done, dressing next
                             // Round-1 ARENA trees at fixed spots around the origin.
                             // Arena only: in a 1900u mission world the origin is
                             // open wilderness; missions dress themselves via their
                             // own builders/ScatterNature below.
  }

  private async Task BuildDressingAndRiders()
  {
    if (!WorldConfig.IsMission)
    {
      this.AddTree(new Vector3(-12f, 0f, -8f));
      this.AddTree(new Vector3(14f, 0f, -18f));
      this.AddTree(new Vector3(6f, 0f, 16f));
      this.AddTree(new Vector3(-26f, 0f, 26f));
      this.AddTree(new Vector3(30f, 0f, -30f));
      this.AddTree(new Vector3(-32f, 0f, -6f));
      this.AddTree(new Vector3(26f, 0f, 30f));
    }
    if (WorldConfig.IsMission)
    {
      await Maps.Active.BuildDressing(this, this.BuildFrame);
    }

    // The world-mesh raycast the map's dressing built
    // (Babylon's FBX scene; null on heightfield maps):
    // while set, the hit model tests shots against the
    // map's actual geometry instead of the heightfield.
    this.Hit.WorldRay = Maps.Active.WorldRaycast;
    this.LoadMark("map-dressing");
    await this.BuildFrame(); // staged build: built ground in, nature next
    await this.ScatterNature(this.BuildFrame);
    if (this.Photo)
    {
      var propPts = new List<(Vector2 P, float R)>();
      foreach (var c in this.Hit.Props)
      {
        propPts.Add((c.P, c.R));
      }

      if (WorldConfig.Biome == WorldConfig.BiomeKind.Forest)
      {
        PhotoEnv.AddGrassField(this.Map, propPts); // the scanned grass is lush green - forest only
        await this.BuildFrame(); // staged build: grass in, backdrop next
      }

      PhotoEnv.AddBackdrop(this.Map);
    }

    this.LoadMark("nature+photo");
    await this.BuildFrame(); // staged build: dressing done, riders next

    // Spawns: the three pads (owner: a bigger map, a hill in
    // the middle, no sightlines at load). Test choreographies
    // teleport to their own marks immediately after. One
    // rider per chunk (owner, 2026-12-11): a rider build
    // loads its chassis FBX and carves its parts, and two
    // back to back froze the ripple for the pair.
    var padP = Main.SpawnPads[0];
    var padE = Main.SpawnPads[1];
    await this.AwaitPreload(this.PlayerSpec.ModelPath);
    this.Player = this.BuildRider(this.PlayerSpec, "Player", PadPos(padP), SpawnYaw(padP));
    this.PartsPlayer = new RiderParts(this.Player, this.PlayerSpec.Id);
    this.Player.RefreshMaterials();
    this.LoadMark("player");
    await this.BuildFrame(); // staged build: player in, enemy next
    await this.AwaitPreload(this.EnemySpec.ModelPath);
    this.Enemy = this.BuildRider(this.EnemySpec, "Enemy", PadPos(padE), SpawnYaw(padE));
    // Shields start full wherever the seats are built
    // (2026-12-07): the field defaults are 0, so a seat
    // built here and never reset (mission modes, probes)
    // fought shieldless until now.
    this.HpPlayer = this.PlayerSpec.MaxHp;
    this.HpEnemy = this.EnemySpec.MaxHp;
    this.ShieldPlayer = this.PlayerSpec.ShieldCapacity;
    this.ShieldEnemy = this.EnemySpec.ShieldCapacity;
    this.LastHitPlayerT = this.CombatClock;
    this.LastHitEnemyT = this.CombatClock;
    this.PlayerYaw = SpawnYaw(padP);
    this.EnemyYaw = SpawnYaw(padE);

    // Breakable-parts registries (may split the merged Torso meshes);
    // refresh walker materials afterwards so hit flashes cover the
    // replacement pieces too.
    this.PartsEnemy = new RiderParts(this.Enemy, this.EnemySpec.Id);
    this.Enemy.RefreshMaterials();
    this.LoadMark("enemy");
    await this.BuildFrame(); // staged build: player + enemy in, foe next
    bool foeSkipped = !this.PrecisionTest && !this.LrmProbe && !this.BoneProbe && !this.PpcProbe && !this.DebrisProbe
      && !this.GuardProbe && !this.FfProbe && !this.SfxProbe && !this.TargetProbe && !this.FeedProbe && !this.AmbientProbe
      && !this.BeamShot && !this.ControlsShot && !this.BindingsProbe && !this.StoneShot && !this.ViewShot && !this.BrakeTest;
    if ((foeSkipped || this.FfaTest) && (!this.BracketActive || this.FoeMember != null))
    {
      await this.AwaitPreload((this.FoeMember?.Spec ?? FfaPartner(this.EnemySpec)).ModelPath);
      this.BuildFoe();
    }

    if (this.BracketActive && this.Foe0 != null && this.FoeMember != null && this.FoeMemberTeam != 2)
    {
      // The foe seat spawns on pad 3 (index 2), but a
      // bracket member musters with its own team.
      var anchor = TeamAnchor(this.FoeMemberTeam);
      var pos = anchor + new Vector3(Mathf.Sin(-0.8f) * 12f, 0f, Mathf.Cos(-0.8f) * 12f);
      pos.Y = Main.HeightAt(pos.X, pos.Z);
      float yaw = AnchorYaw(anchor);
      this.Foe0.Walker.Teleport(pos, yaw);
      this.Foe0.Yaw = yaw; this.Foe0.PrevRoot = pos;
    }
    await this.BuildFrame(); // staged build: seats done, teammates and the HUD next
  }

  // The last staged chunk, itself staged (owner,
  // 2026-12-11): allies, guards, bracket NPCs, HUD and
  // lab used to build in one synchronous block after the
  // riders - the guards alone are eleven rider builds.
  // Each step yields a frame so the ripple keeps moving
  // to the end of the load.
  private async Task BuildHudAndKickoff()
  {
    await this.BuildAllies(this.BuildFrame);
    this.LoadMark("allies");
    if (!this.AnyHarness || this.GuardProbe)
    {
      await Maps.Active.MusterGuards(this, this.BuildFrame); // the guard probe musters them on purpose
    }

    this.LoadMark("guards");
    await this.BuildBracketNPCs(this.BuildFrame);
    this.LoadMark("bracket-npcs");
    this.RefreshHitCaps();
    // the HUD may have latched a pick during the staged build, before the guards mustered and the riders were placed - the first live frame re-picks the
    // nearest (2026-11-23)
    this.TargetIdx = -1;
    this.PrevPlayerRoot = this.Player.RootPos;
    this.PrevEnemyRoot = this.Enemy.RootPos;
    this.Hit.PartResolver = (id, pt) => this.PartsForRole(id).AttributePoint(pt);
    this.Hit.PartRayCast = (id, from, dir, maxDist) => this.PartsForRole(id).RaycastParts(from, dir, maxDist);
    this.PartsPlayer.OnBreak = (id, c) => this.OnPartBroken(this.PartsPlayer, id, c);
    this.PartsEnemy.OnBreak = (id, c) => this.OnPartBroken(this.PartsEnemy, id, c);

    this.Cam = new Camera3D { Fov = BaseFov };
    this.AddChild(this.Cam);
    this.Cam.GlobalPosition = new Vector3(-14f, 9f, 44f);
    this.Cam.LookAt(new Vector3(0f, 6f, 18f), Vector3.Up);

    var layer = new CanvasLayer();
    this.UiLayer = layer;
    this.AddChild(layer);
    this.Cross = new Crosshair();
    layer.AddChild(this.Cross);
    this.Cross.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    this.Scope = new SniperScope { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    layer.AddChild(this.Scope);
    // SetAnchorsAndOffsetsPreset, NOT SetAnchorsPreset:
    // the anchors-only preset preserves the current rect,
    // and a control born at zero size stays zero size
    // forever (measured offsets (0,0,-1280,-1024) after
    // the call) - the scope drew nothing through three
    // captures while the crosshair, which draws from the
    // viewport rect rather than its own Size, hid the
    // same trap on the line above (2026-11-23).
    this.Scope.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    if (EnvVars.Flag(EnvVars.Sniper))
    {
      this.Sniper = true; // harness: scope captures
    }

    this.BuildHud(layer);
    this.LoadMark("hud");
    await this.BuildFrame(); // staged build: HUD in, loadout and lab next
    this.ApplyLoadout();
    this.LoadMark("loadout");
    bool noTestMode = !this.Test && !this.WeaponsTest && !this.BreakTest && !this.TerrainTest && !this.PhotoTest && !this.GaitShot && !this.DeathShot
      && !this.FfaTest && !this.LrmProbe && !this.BoneProbe && !this.PpcProbe && !this.DebrisProbe && !this.GuardProbe && !this.FfProbe
      && !this.SfxProbe && !this.TargetProbe && !this.FeedProbe && !this.AmbientProbe && !this.BeamShot && !this.ControlsShot
      && !this.BindingsProbe && !this.StoneShot && !this.ViewShot && !this.BrakeTest && !this.PointTest && !this.GrassShot
      && !this.BoomShot && !this.LagCheck && !this.FlipbookTest && !this.MissionTest && !this.LeaveShot && !this.LongshotTest
      && !this.RangeTest && !this.TeamTest && !this.SniperSwitchProbe && !this.BracketTest && !this.DeployTest && !this.SlopeShot;
    if (noTestMode)
    {
      // Pre-game RiderLab (owner): the duel waits behind the lab
      // until DEPLOY. Test modes skip straight to the duel.
      this.LabOpen = true;
      this.BuildLabLoadOverlay();
      Input.MouseMode = Input.MouseModeEnum.Visible;
      this.SetHudPanelsVisible(false);
      this.Radar.Visible = false;
      this.OpenLab();
      this.LoadMark("lab-open");
      await this.BuildFrame(); // staged build: lab in, sfx next
    }

    this.LastPlayerPos = this.Player.RootPos;
    if (Maps.Active.StreamsStatics)
    {
      this.RegisterStreaming();
    }

    this.InitSfx();
    this.LoadMark("sfx");
    this.Built = true;
    this.BuildCover.QueueFree();
    this.BuildCover = null;
    Dbg.Print($"DUEL ready test={this.Test} weaponsTest={this.WeaponsTest} breakTest={this.BreakTest} terrainTest={this.TerrainTest}");
    if (this.TerrainTest)
    {
      TerrainSelfCheck();
    }

    if (this.WeaponsTest)
    {
      this.WSetup(TestMarkPlayer, TestMarkEnemy);
      this.ApplyRangeFit();
      this.SetWPhase(0);
    }
    if (this.BreakTest)
    {
      this.BSetup(TestMarkPlayer, TestMarkEnemy);
      this.ApplyRangeFit();
      this.SetBPhase(0);
    }
  }

}
