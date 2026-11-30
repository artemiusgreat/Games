using Godot;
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

  private async System.Threading.Tasks.Task BuildSkyAndTerrain()
  {
    if (this.PhotoMode)
    {
      this._photo = true; // the photoreal scene's own declaration
    }

    this._hit = new HitModel();
    // The map shell goes in first (step 3, phase 5): terrain + dressing under it; the light rig stays on the root (see MapNode).
    this._map = new MapNode { Name = "Map", Heightfield = Main.ActiveHeightfield };
    this.AddChild(this._map);

    var sun = new DirectionalLight3D
    {
      RotationDegrees = new Vector3(SunPitchDeg, SunYawDeg, 0f),
      ShadowEnabled = true,
      // Shadow depth (owner, 2026-11-11 round 6:
      // 'rider's shadow looks too bright and
      // unrealistic - make it darker, but keep the
      // under-city illumination bright'): 0.28 leaked
      // so much sun that a rider in shadow read as
      // fully lit. 0.55 restores real shade; the
      // under-deck stays readable on its ceiling
      // lights and ambient, not on leaked sunlight.
      ShadowOpacity = SunShadowOpacity,
      LightEnergy = SunEnergy,
      LightColor = SunColor
    };
    sun.DirectionalShadowMaxDistance = SunShadowMaxDistance;
    this.AddChild(sun);
    this._labLight = new DirectionalLight3D
    {
      LightEnergy = LabFillEnergy,
      LightColor = LabFillColor,
      ShadowEnabled = false,
      Visible = false
    };
    this.AddChild(this._labLight);
    this._heroLight = new OmniLight3D
    {
      // Gentler fill (owner round 6): at 0.55 the
      // shadowless pool flattened the rider - no dark
      // side anywhere. 0.30 keeps him readable in shade
      // while his shadow side can actually go dark.
      LightEnergy = HeroFillEnergy,
      LightColor = HeroFillColor,
      OmniRange = HeroFillRange,
      ShadowEnabled = false
    };
    this.AddChild(this._heroLight);
    var skyMat = new ProceduralSkyMaterial
    {
      SkyTopColor = DuelSkyTopColor,
      SkyHorizonColor = DuelSkyHorizonColor,
      SkyCurve = DuelSkyCurve,
      SkyEnergyMultiplier = 1.0f,
      GroundBottomColor = DuelGroundBottomColor,
      GroundHorizonColor = DuelGroundHorizonColor,
      GroundCurve = DuelGroundCurve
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
      AmbientLightEnergy = DuelAmbientEnergy,
      ReflectedLightSource = Environment.ReflectionSource.Sky,
      TonemapMode = Environment.ToneMapper.Aces,
      FogEnabled = true,
      FogLightColor = WorldConfig.Biome switch
      {
        WorldConfig.BiomeKind.Desert => FogDesertColor,
        WorldConfig.BiomeKind.City => FogCityColor,
        _ => FogForestColor
      },
      FogDensity = WorldConfig.IsMission ? FogDensityMission : FogDensityArena,
      FogSunScatter = FogSunScatter
    };
    // A Photoreal contract takes the photo environment
    // tune in the standard scene too (owner, 2026-11-20,
    // consolidated on Babylon): SDFGI bounce, SSAO,
    // volumetric haze, glow and the deeper contrast look.
    if (this._photo || WorldConfig.Photoreal)
    {
      PhotoEnv.Tune(duelEnv, sun);
    }

    ApplyMapSky(duelEnv, sun);
    this.AddChild(new WorldEnvironment { Environment = duelEnv });

    // Staged build (owner, 2026-11-14: 'ripple effect is
    // not visible on load, line is not moving'): the duel
    // scene used to build everything in one synchronous
    // _Ready, so the loading cover's last frame froze for
    // the whole load. The cover goes up first and the
    // world builds in chunks between frames - the ripple
    // keeps sweeping while terrain, dressing and riders
    // stream in. _Process and _Input stay gated on _built
    // until the last chunk lands.
    this._buildCover = new CanvasLayer { Layer = BuildCoverLayer };
    var buildBg = new ColorRect { Color = FlowUi.LoadingBg };
    buildBg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    this._buildCover.AddChild(buildBg);
    this._buildCover.AddChild(FlowUi.MakeLoadingArt());
    this.AddChild(this._buildCover);
    await this.BuildFrame();

    var terrainMi = this.BuildTerrainMesh();
    await this.BuildFrame(); // staged build: mesh in, skin next
    this.SkinTerrain(terrainMi);
    await this.BuildFrame(); // staged build: ground done, dressing next
                             // Round-1 ARENA trees at fixed spots around the origin.
                             // Arena only: in a 1900u mission world the origin is
                             // open wilderness; missions dress themselves via their
                             // own builders/ScatterNature below.
  }

  private async System.Threading.Tasks.Task BuildDressingAndRiders()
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
      Maps.Active.BuildDressing(this);
    }
    await this.BuildFrame(); // staged build: built ground in, nature next
    this.ScatterNature();
    if (this._photo)
    {
      var propPts = new System.Collections.Generic.List<(Vector2 P, float R)>();
      foreach (var c in this._hit.Props)
      {
        propPts.Add((c.P, c.R));
      }

      if (WorldConfig.Biome == WorldConfig.BiomeKind.Forest)
      {
        PhotoEnv.AddGrassField(this._map, propPts); // the scanned grass is lush green - forest only
      }

      PhotoEnv.AddBackdrop(this._map);
    }

    await this.BuildFrame(); // staged build: dressing done, riders next

    // Spawns: the three pads (owner: a bigger map, a hill in
    // the middle, no sightlines at load). Test choreographies
    // teleport to their own marks immediately after.
    var padP = Main.SpawnPads[0];
    var padE = Main.SpawnPads[1];
    this._player = this.BuildRider(this._playerSpec, "Player", PadPos(padP), SpawnYaw(padP));
    this._enemy = this.BuildRider(this._enemySpec, "Enemy", PadPos(padE), SpawnYaw(padE));
    this._playerYaw = SpawnYaw(padP);
    this._enemyYaw = SpawnYaw(padE);

    // Breakable-parts registries (may split the merged Torso meshes);
    // refresh walker materials afterwards so hit flashes cover the
    // replacement pieces too.
    this._partsPlayer = new RiderParts(this._player, this._playerSpec.Id);
    this._partsEnemy = new RiderParts(this._enemy, this._enemySpec.Id);
    this._player.RefreshMaterials();
    this._enemy.RefreshMaterials();
    await this.BuildFrame(); // staged build: player + enemy in, foe next
    bool foeSkipped = !this.PrecisionTest && !this._lrmProbe && !this._boneProbe && !this._ppcProbe && !this._debrisProbe
      && !this._guardProbe && !this._ffProbe && !this._sfxProbe && !this._targetProbe && !this._feedProbe && !this._ambientProbe
      && !this._beamShot && !this._controlsShot && !this._bindingsProbe && !this._stoneShot && !this._viewShot && !this._brakeTest;
    if ((foeSkipped || this._ffaTest) && (!this._bracketActive || this._foeMember != null))
    {
      this.BuildFoe();
    }

    if (this._bracketActive && this._foe != null && this._foeMember != null && this._foeMemberTeam != 2)
    {
      // The foe seat spawns on pad 3 (index 2), but a
      // bracket member musters with its own team.
      var anchor = TeamAnchor(this._foeMemberTeam);
      var pos = anchor + new Vector3(Mathf.Sin(-0.8f) * 12f, 0f, Mathf.Cos(-0.8f) * 12f);
      pos.Y = Main.HeightAt(pos.X, pos.Z);
      float yaw = AnchorYaw(anchor);
      this._foe.Walker.Teleport(pos, yaw);
      this._foe.Yaw = yaw; this._foe.PrevRoot = pos;
    }
    await this.BuildFrame(); // staged build: seats done, teammates and the HUD next
  }

  private void BuildHudAndKickoff()
  {
    this.BuildAllies();
    if (!this.AnyHarness || this._guardProbe)
    {
      Maps.Active.MusterGuards(this); // the guard probe musters them on purpose
    }

    this.BuildBracketNPCs();
    this.RefreshHitCaps();
    // the HUD may have latched a pick during the staged build, before the guards mustered and the riders were placed - the first live frame re-picks the
    // nearest (2026-11-23)
    this._targetIdx = -1;
    this._prevPlayerRoot = this._player.RootPos;
    this._prevEnemyRoot = this._enemy.RootPos;
    this._hit.PartResolver = (id, pt) => this.PartsForRole(id).AttributePoint(pt);
    this._hit.PartRayCast = (id, from, dir, maxDist) => this.PartsForRole(id).RaycastParts(from, dir, maxDist);
    this._partsPlayer.OnBreak = (id, c) => this.OnPartBroken(this._partsPlayer, id, c);
    this._partsEnemy.OnBreak = (id, c) => this.OnPartBroken(this._partsEnemy, id, c);

    this._cam = new Camera3D { Fov = BaseFov };
    this.AddChild(this._cam);
    this._cam.GlobalPosition = new Vector3(-14f, 9f, 44f);
    this._cam.LookAt(new Vector3(0f, 6f, 18f), Vector3.Up);

    var layer = new CanvasLayer();
    this._uiLayer = layer;
    this.AddChild(layer);
    this._cross = new Crosshair();
    layer.AddChild(this._cross);
    this._cross.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    this._scope = new SniperScope { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    layer.AddChild(this._scope);
    // SetAnchorsAndOffsetsPreset, NOT SetAnchorsPreset:
    // the anchors-only preset preserves the current rect,
    // and a control born at zero size stays zero size
    // forever (measured offsets (0,0,-1280,-1024) after
    // the call) - the scope drew nothing through three
    // captures while the crosshair, which draws from the
    // viewport rect rather than its own Size, hid the
    // same trap on the line above (2026-11-23).
    this._scope.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    if (EnvVars.Flag(EnvVars.Sniper))
    {
      this._sniper = true; // harness: scope captures
    }

    this.BuildHud(layer);
    this.ApplyLoadout();
    bool noTestMode = !this._test && !this._weaponsTest && !this._breakTest && !this._terrainTest && !this._photoTest && !this._gaitShot
      && !this._ffaTest && !this._lrmProbe && !this._boneProbe && !this._ppcProbe && !this._debrisProbe && !this._guardProbe && !this._ffProbe
      && !this._sfxProbe && !this._targetProbe && !this._feedProbe && !this._ambientProbe && !this._beamShot && !this._controlsShot
      && !this._bindingsProbe && !this._stoneShot && !this._viewShot && !this._brakeTest && !this._pointTest && !this._grassShot
      && !this._boomShot && !this._lagCheck && !this._flipbookTest && !this._missionTest && !this._leaveShot && !this._longshotTest
      && !this._rangeTest && !this._teamTest && !this._bracketTest && !this._deployTest;
    if (noTestMode)
    {
      // Pre-game RiderLab (owner): the duel waits behind the lab
      // until DEPLOY. Test modes skip straight to the duel.
      this._labOpen = true;
      this.BuildLabLoadOverlay();
      Input.MouseMode = Input.MouseModeEnum.Visible;
      this.SetHudPanelsVisible(false);
      this._radar.Visible = false;
      this.OpenLab();
    }

    this._lastPlayerPos = this._player.RootPos;
    if (Maps.Active.StreamsStatics)
    {
      this.RegisterStreaming();
    }

    this.InitSfx();
    this._built = true;
    this._buildCover.QueueFree();
    this._buildCover = null;
    Dbg.Print($"DUEL ready test={this._test} weaponsTest={this._weaponsTest} breakTest={this._breakTest} terrainTest={this._terrainTest}");
    if (this._terrainTest)
    {
      TerrainSelfCheck();
    }

    if (this._weaponsTest)
    {
      this.WSetup(TestMarkPlayer, TestMarkEnemy);
      this.ApplyRangeFit();
      this.SetWPhase(0);
    }
    if (this._breakTest)
    {
      this.BSetup(TestMarkPlayer, TestMarkEnemy);
      this.ApplyRangeFit();
      this.SetBPhase(0);
    }
  }

}
