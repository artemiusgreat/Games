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
  // Baranco futuristic v2 environment (owner, 2026-12-17):
  // AgX tonemap with glow and the Forward+ contact/reflection
  // passes, so the PBR maps read as relief instead of the
  // flat single-atlas look of the first bar import. Ambient,
  // exposure and light energies are theme.ini tunables; the
  // post-pass strengths below are the v2 scene's values.
  private const float DioramaGlowIntensity = 0.8f;
  private const float DioramaGlowStrength = 0.9f;
  private const float DioramaSsaoRadius = 1.2f;
  private const float DioramaSsaoIntensity = 1.0f;
  private const float DioramaSsilRadius = 4.0f;
  private const float DioramaSsilIntensity = 1.3f;
  private const float DioramaAdjustmentContrast = 1.04f;
  private const float DioramaAdjustmentSaturation = 1.18f;
  private const float PendantAttenuation = 1.35f;
  private const float PendantShadowNormalBias = 2.0f;
  private const float PendantShadowBlur = 1.5f;
  private const float CeilingFillRange = 20.0f;
  private const float CeilingFillAttenuation = 0.7f;
  private const float SeatingFillRange = 16.0f;
  private const float SeatingFillAttenuation = 0.8f;
  private const float ProbeIntensity = 0.7f;
  private static readonly Vector3 ProbeSize = new(22f, 5f, 26f);
  private static readonly Color CeilingFillColor = new(1f, 0.85f, 0.68f);
  private static readonly Color SeatingFillColor = new(1f, 0.88f, 0.74f);

  // glTF material name -> v2 PBR material file. The names
  // are external data baked into the GLB (the defended
  // string exception, like bone names); floor, ceiling,
  // brick, mezzanine and dark wood are separate tiling
  // materials in v2, which is what keeps the brick scale
  // consistent across floor, ceiling and walls.
  private static readonly Dictionary<string, string> BarMaterialFiles = new()
  {
    { "bar_atlas", "bar_atlas.tres" },
    { "bar_atlas.EMIT", "bar_atlas_emit.tres" },
    { "glass", "glass.tres" },
    { "mirror", "mirror.tres" },
    { "planta", "planta.tres" },
    { "floor", "floor.tres" },
    { "ceiling", "ceiling.tres" },
    { "brick", "brick.tres" },
    { "wood_dark", "wood_dark.tres" },
    { "mezz", "mezz.tres" }
  };

  private void BuildDiorama(Control hostPanel)
  {
    var svc = new SubViewportContainer
    {
      Stretch = true,
      MouseFilter = MouseFilterEnum.Stop
    };
    hostPanel.AddChild(svc);
    var sv = new SubViewport
    {
      Size = new Vector2I(GameTheme.MissionScreen.DioramaWidth, GameTheme.MissionScreen.DioramaHeight),
      RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
      OwnWorld3D = true,
      PhysicsObjectPicking = true
    };
    svc.AddChild(sv);

    var we = new WorldEnvironment
    {
      Environment = new Environment
      {
        BackgroundMode = Environment.BGMode.Color,
        BackgroundColor = GameTheme.MissionScreen.DioramaBgColor,
        AmbientLightSource = Environment.AmbientSource.Color,
        AmbientLightColor = GameTheme.MissionScreen.DioramaAmbientColor,
        AmbientLightEnergy = GameTheme.MissionScreen.DioramaAmbientEnergy,
        ReflectedLightSource = Environment.ReflectionSource.Disabled,
        TonemapMode = Environment.ToneMapper.Agx,
        TonemapExposure = GameTheme.MissionScreen.DioramaTonemapExposure,
        GlowEnabled = true,
        GlowIntensity = DioramaGlowIntensity,
        GlowStrength = DioramaGlowStrength,
        SsrEnabled = true,
        SsaoEnabled = true,
        SsaoRadius = DioramaSsaoRadius,
        SsaoIntensity = DioramaSsaoIntensity,
        SsilEnabled = true,
        SsilRadius = DioramaSsilRadius,
        SsilIntensity = DioramaSsilIntensity,
        AdjustmentEnabled = true,
        AdjustmentContrast = DioramaAdjustmentContrast,
        AdjustmentSaturation = DioramaAdjustmentSaturation
      }
    };
    sv.AddChild(we);

    var cam = new Camera3D { Position = DioramaCameraPosition, Fov = GameTheme.MissionScreen.DioramaCameraFov };
    sv.AddChild(cam);
    cam.LookAt(DioramaCameraTarget, Vector3.Up);

    var root = new Node3D();
    sv.AddChild(root);
    // The bar itself (owner's Baranco-Mexico futuristic v2,
    // 2026-12-17): same room geometry as the first import,
    // with PBR materials (albedo/normal/ORM, emission,
    // glass refraction) assigned by glTF material name and
    // the v2 lighting below. The model is in metres, its
    // room centre offset along -Z, so the instance is
    // shifted to centre the room on the diorama origin;
    // the camera sits inside the south end looking down
    // the counter.
    var barScene = GD.Load<PackedScene>(Paths.BarModel);
    var bar = barScene.Instantiate<Node3D>();
    bar.Position = BarModelOffset;
    root.AddChild(bar);
    ApplyBarMaterials(bar);
    // Patrons: human characters seated at the counter, one
    // per contract the selector shows (owner, 2026-12-21;
    // two at most, so two figures - the old bartender and
    // standing capsule primitives are gone). The models are
    // posed seated with the hips at standing height, so the
    // holder drops PatronSeatDrop to put them on the stools,
    // feet near the floor; yaw turns them from the counter
    // toward the camera so their faces read. Holders are
    // recorded in creation order and mapped to missions by
    // FigureOrder in RefreshPatrons; a figure with no
    // contract is hidden there.
    this.Patron(root, new Vector3(-1.05f, PatronSeatDrop, 5.5f), Paths.PatronWomanModel, PatronWomanYaw);
    this.Patron(root, new Vector3(-1.3f, PatronSeatDrop, 2.5f), Paths.PatronCyberModel, PatronCyberYaw);
    this.BuildPatronUi(root);
    // Holo planet over the far end of the counter.
    var holo = new MeshInstance3D
    {
      Mesh = new SphereMesh
      {
        Radius = GameTheme.MissionScreen.HoloRadius,
        Height = GameTheme.MissionScreen.HoloRadius * 2f,
        RadialSegments =
        GameTheme.MissionScreen.HoloSegments,
        Rings = GameTheme.MissionScreen.HoloRings
      },
      Position = HoloPosition
    };
    var holoMat = new StandardMaterial3D
    {
      AlbedoTexture = FlowUi.PlanetTexture(Planet, GameTheme.MissionScreen.HoloTextureSize, GameTheme.MissionScreen.HoloTextureSeed),
      EmissionEnabled = true,
      EmissionTexture = FlowUi.PlanetTexture(Planet, GameTheme.MissionScreen.HoloTextureSize, GameTheme.MissionScreen.HoloTextureSeed),
      Emission = GameTheme.MissionScreen.HoloEmissionColor,
      EmissionEnergyMultiplier = GameTheme.MissionScreen.HoloEmissionEnergy,
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };
    holo.MaterialOverride = holoMat;
    root.AddChild(holo);
    this.Holo = holo;
    BuildBarLights(root);
  }

  // Assign the v2 PBR material set to every bar surface,
  // matched by the material name baked into the GLB (the
  // package's apply_pbr.gd, in C# with the rest of the
  // diorama). Runs once at build, not a hot path.
  private static void ApplyBarMaterials(Node3D bar)
  {
    var loaded = new Dictionary<string, Material>();
    foreach (var entry in BarMaterialFiles)
    {
      loaded[entry.Key] = GD.Load<Material>(Paths.BarMaterials + entry.Value);
    }

    int applied = 0;
    foreach (var node in bar.FindChildren("*", "MeshInstance3D", true, false))
    {
      var mi = (MeshInstance3D)node;
      for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
      {
        var mat = mi.Mesh.SurfaceGetMaterial(s);
        if (mat != null && loaded.TryGetValue(mat.ResourceName, out var pbr))
        {
          mi.SetSurfaceOverrideMaterial(s, pbr);
          applied++;
        }
      }
    }

    Dbg.Print($"Bar PBR materials applied to {applied} surfaces");
  }

  // V2 lighting: neon pendants at the model's lamp
  // positions (alternating cyan/magenta, shadows on), a
  // warm ceiling fill and seating fill, and a reflection
  // probe over the room for the mirror/glass/metal.
  private static void BuildBarLights(Node3D root)
  {
    for (int i = 0; i < PendantPositions.Length; i++)
    {
      root.AddChild(new OmniLight3D
      {
        Position = PendantPositions[i],
        LightColor = i % 2 == 0
          ? GameTheme.MissionScreen.PendantLightColorA
          : GameTheme.MissionScreen.PendantLightColorB,
        LightEnergy = GameTheme.MissionScreen.PendantLightEnergy,
        OmniRange = GameTheme.MissionScreen.PendantLightRange,
        OmniAttenuation = PendantAttenuation,
        ShadowEnabled = true,
        ShadowNormalBias = PendantShadowNormalBias,
        ShadowBlur = PendantShadowBlur
      });
    }

    root.AddChild(new OmniLight3D
    {
      Position = CeilingFillPosition,
      LightColor = CeilingFillColor,
      LightEnergy = GameTheme.MissionScreen.CeilingFillEnergy,
      OmniRange = CeilingFillRange,
      OmniAttenuation = CeilingFillAttenuation
    });
    root.AddChild(new OmniLight3D
    {
      Position = SeatingFillPosition,
      LightColor = SeatingFillColor,
      LightEnergy = GameTheme.MissionScreen.SeatingFillEnergy,
      OmniRange = SeatingFillRange,
      OmniAttenuation = SeatingFillAttenuation
    });
    root.AddChild(new ReflectionProbe
    {
      Position = ProbePosition,
      UpdateMode = ReflectionProbe.UpdateModeEnum.Always,
      Intensity = ProbeIntensity,
      Size = ProbeSize
    });
  }

  // Name label, selection ring and click area for every
  // figure slot (in FigureOrder). Labels/rings start hidden;
  // RefreshPatrons assigns them to the unlocked missions.

}
