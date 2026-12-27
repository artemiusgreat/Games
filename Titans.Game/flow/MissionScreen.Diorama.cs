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
  // Shadow normal bias is in world units (metres here):
  // the v2 scene's 2.0 offset the shadow lookup 2m along
  // the surface normal, above the characters and counter,
  // so no light cast a visible shadow - hands and legs
  // floated shadowless on the counter and floor (owner,
  // 2026-12-26). 0.05 stays: at 0.02 the normal-mapped
  // floor self-shadowed at grazing angles and the light
  // pools died (measured floor mean 45 to 3, 2026-12-27).
  // Thin leg shadows are kept by the visitor key light
  // below and the tighter shadow blur, not by bias.
  private const float BarShadowNormalBias = 0.05f;
  private const float PendantShadowBlur = 0.35f;
  private const float FillShadowBlur = 0.35f;
  // Full-opacity shadows (owner, 2026-12-26): both the
  // left seating fill and the right pendants are bright,
  // so the characters' shadows on the floor and counter
  // should read heavy, not washed out. The ambient
  // energy in theme.ini was lowered and the light
  // energies raised to match, so lit faces stay readable
  // while shadowed areas go properly dark.
  private const float FillShadowOpacity = 1.0f;
  private const float CeilingFillRange = 20.0f;
  private const float CeilingFillAttenuation = 0.7f;
  private const float SeatingFillRange = 16.0f;
  private const float SeatingFillAttenuation = 0.8f;
  // Visitor key light (owner, 2026-12-27): with eight
  // omni lights plus ambient, every light fills in the
  // others' shadows, so a leg shadow removes only a
  // small share of the floor light and reads as nothing
  // - and the left seating fill throws the visitors'
  // shadows right, under the counter. One strong warm
  // spot at the counter's near end, aimed at the seated
  // visitors, dominates the floor light there and throws
  // leg/boot shadows back-left onto the open floor (a
  // first try over the counter mid-way was blocked by
  // the counter itself). Narrow cone, so
  // the rest of the room keeps its lighting.
  private static readonly Vector3 VisitorKeyPosition = new(1.0f, 3.6f, 8.6f);
  private static readonly Vector3 VisitorKeyTarget = new(-1.5f, 0.2f, 4.0f);
  private static readonly Color VisitorKeyColor = new(1f, 0.9f, 0.78f);
  private const float VisitorKeyEnergy = 10.0f;
  private const float VisitorKeyRange = 12.0f;
  private const float VisitorKeyAttenuation = 1.1f;
  private const float VisitorKeyAngle = 38.0f;
  private const float VisitorKeyPenumbra = 0.35f;
  private const float VisitorKeyShadowBlur = 0.3f;
  private const float ProbeIntensity = 0.7f;
  private static readonly Vector3 ProbeSize = new(22f, 5f, 26f);
  private static readonly Color CeilingFillColor = new(1f, 0.85f, 0.68f);
  private static readonly Color SeatingFillColor = new(1f, 0.88f, 0.74f);

  // Hanging-plant curtains in the bar model (owner,
  // 2026-12-26): the four identical planter meshes whose
  // leaf curtains hang into the camera's top-left and
  // across the mid-background railing. Removed whole
  // (planter, light strip and leaves are one mesh, so
  // nothing is left floating) to clean the view; the
  // potted plants and wall planters stay. Names are
  // external data baked into the GLB, sanitized by the
  // glTF importer (Cube.081 in the file).
  private static readonly HashSet<string> BarHangingPlants = new()
  {
    "Cube_081", "Cube_083", "Cube_084", "Cube_085"
  };

  // Right wall and the bulkhead band over the counter
  // (owner, 2026-12-26): these meshes carry the shared
  // bar_atlas material, whose metallic/low-roughness
  // finish made their brick read as a bright reflective
  // surface under the pendants - the matte brick/ceiling
  // fix never touched them. They get the dim matte
  // bar_wall variant instead; bottles, counter and
  // fixtures keep bar_atlas. Names are external data
  // baked into the GLB, sanitized by the glTF importer
  // (Plane.025 in the file), like BarHangingPlants.
  private static readonly HashSet<string> BarDimWallMeshes = new()
  {
    "Plane_025", "Plane_031", "Plane_032",
    "Plane_041", "Plane_042", "Cube_033"
  };

  private const string BarWallMaterialFile = "bar_wall.tres";

  // Left-wall window (owner, 2026-12-27): shared glass
  // (atlas alpha 0.22, roughness 0.03, refraction), no
  // light behind it, only an emissive strip above - a
  // flat grey "disabled" slab. Night-glass variant, no
  // shadow casting, real light at the strip below. The
  // counter top is glass too (Circle_051/052/053): the
  // pendants blew it white while her face stayed in her
  // hair's shadow - matte counter glass + face fill.
  private static readonly HashSet<string> BarWindowMeshes = new() { "Plane_055" };
  private static readonly HashSet<string> BarCounterGlassMeshes = new()
  {
    "Circle_051", "Circle_052", "Circle_053"
  };

  private const string BarWindowMaterialFile = "bar_window.tres";
  private const string BarCounterGlassMaterialFile = "bar_counter_glass.tres";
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
    RemoveBarHangingPlants(bar);
    ApplyBarMaterials(bar);
    // Bar characters (owner, 2026-12-26): standing
    // bartender behind the counter, always visible; two
    // seated visitors on the counter stools, one per
    // contract shown, mapped to missions by FigureOrder
    // in RefreshPatrons - a visitor with no contract is
    // hidden there. No name text over the characters
    // (owner, 2026-12-27: no ring highlight either -
    // the selected contract reads from the offer row).
    Patron(root, BartenderPosition, Paths.PatronBartenderModel, BartenderYaw, BartenderScale);
    this.Figures.Add(Patron(root, VisitorWomanPosition, Paths.PatronVisitorWomanModel, VisitorWomanYaw, VisitorWomanScale));
    this.Figures.Add(Patron(root, VisitorManPosition, Paths.PatronVisitorManModel, VisitorManYaw, VisitorManScale));
    this.ContactShadows.Add(ContactShadow(root, VisitorWomanPosition));
    this.ContactShadows.Add(ContactShadow(root, VisitorManPosition));
    this.BuildPatronClickAreas(root);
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

  // Remove the hanging-plant curtains (see
  // BarHangingPlants) from the instantiated bar model.
  // Runs once at build, not a hot path.
  private static void RemoveBarHangingPlants(Node3D bar)
  {
    int removed = 0;
    foreach (var node in bar.FindChildren("*", "MeshInstance3D", true, false))
    {
      if (BarHangingPlants.Contains(node.Name))
      {
        node.GetParent().RemoveChild(node);
        node.QueueFree();
        removed++;
      }
    }

    Dbg.Print($"Bar hanging plants removed: {removed}");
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

    var dimWall = GD.Load<Material>(Paths.BarMaterials + BarWallMaterialFile);
    var window = GD.Load<Material>(Paths.BarMaterials + BarWindowMaterialFile);
    var counterGlass = GD.Load<Material>(Paths.BarMaterials + BarCounterGlassMaterialFile);
    int applied = 0;
    int dimmed = 0;
    foreach (var node in bar.FindChildren("*", "MeshInstance3D", true, false))
    {
      var mi = (MeshInstance3D)node;
      // Props (bottles, stools, fixtures) cast; glass
      // panes and the window do not (owner, 2026-12-27:
      // front bottles cast no shadow).
      bool glassy = BarWindowMeshes.Contains(node.Name) || BarCounterGlassMeshes.Contains(node.Name);
      mi.CastShadow = glassy
        ? GeometryInstance3D.ShadowCastingSetting.Off
        : GeometryInstance3D.ShadowCastingSetting.On;

      for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
      {
        var mat = mi.Mesh.SurfaceGetMaterial(s);
        if (mat != null && loaded.TryGetValue(mat.ResourceName, out var pbr))
        {
          if (BarDimWallMeshes.Contains(node.Name))
          {
            pbr = dimWall;
            dimmed++;
          }
          else if (BarWindowMeshes.Contains(node.Name))
          {
            pbr = window;
          }
          else if (BarCounterGlassMeshes.Contains(node.Name))
          {
            pbr = counterGlass;
          }

          mi.SetSurfaceOverrideMaterial(s, pbr);
          applied++;
        }
      }
    }

    Dbg.Print($"Bar PBR materials applied to {applied} surfaces, dim wall {dimmed}");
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
        ShadowNormalBias = BarShadowNormalBias,
        ShadowBlur = PendantShadowBlur
      });
    }

    // The warm fills cast shadows too (owner, 2026-12-26:
    // lights on the left and right, none casting) - the
    // seating fill is what throws the visitors' leg
    // shadows, the ceiling fill the hand-on-counter one.
    // Nine shadow-casting lights in one small room
    // is the whole bar's shadow budget; nothing else in
    // the diorama casts.
    root.AddChild(new OmniLight3D
    {
      Position = CeilingFillPosition,
      LightColor = CeilingFillColor,
      LightEnergy = GameTheme.MissionScreen.CeilingFillEnergy,
      OmniRange = CeilingFillRange,
      OmniAttenuation = CeilingFillAttenuation,
      ShadowEnabled = true,
      ShadowNormalBias = BarShadowNormalBias,
      ShadowBlur = FillShadowBlur,
      ShadowOpacity = FillShadowOpacity
    });
    root.AddChild(new OmniLight3D
    {
      Position = SeatingFillPosition,
      LightColor = SeatingFillColor,
      LightEnergy = GameTheme.MissionScreen.SeatingFillEnergy,
      OmniRange = SeatingFillRange,
      ShadowEnabled = true,
      ShadowNormalBias = BarShadowNormalBias,
      ShadowBlur = FillShadowBlur,
      ShadowOpacity = FillShadowOpacity,
      OmniAttenuation = SeatingFillAttenuation
    });
    var visitorKey = new SpotLight3D
    {
      Position = VisitorKeyPosition,
      LightColor = VisitorKeyColor,
      LightEnergy = VisitorKeyEnergy,
      SpotRange = VisitorKeyRange,
      SpotAttenuation = VisitorKeyAttenuation,
      SpotAngle = VisitorKeyAngle,
      SpotAngleAttenuation = VisitorKeyPenumbra,
      ShadowEnabled = true,
      ShadowNormalBias = BarShadowNormalBias,
      ShadowBlur = VisitorKeyShadowBlur,
      ShadowOpacity = FillShadowOpacity
    };
    root.AddChild(visitorKey);
    visitorKey.LookAt(VisitorKeyTarget, Vector3.Up);
    // Real light at the window's emissive strip (above).
    root.AddChild(new OmniLight3D
    {
      Position = WindowFixtureLightPosition,
      LightColor = WindowFixtureLightColor,
      LightEnergy = WindowFixtureLightEnergy,
      OmniRange = WindowFixtureLightRange,
      OmniAttenuation = WindowFixtureLightAttenuation,
      ShadowEnabled = false
    });
    // Soft shadowless face fill from the camera side.
    var faceFill = new SpotLight3D
    {
      Position = FaceFillPosition,
      LightColor = FaceFillColor,
      LightEnergy = FaceFillEnergy,
      SpotRange = FaceFillRange,
      SpotAttenuation = FaceFillAttenuation,
      SpotAngle = FaceFillAngle,
      SpotAngleAttenuation = FaceFillPenumbra,
      ShadowEnabled = false
    };
    root.AddChild(faceFill);
    faceFill.LookAt(FaceFillTarget, Vector3.Up);
    root.AddChild(new ReflectionProbe
    {
      Position = ProbePosition,
      UpdateMode = ReflectionProbe.UpdateModeEnum.Always,
      Intensity = ProbeIntensity,
      Size = ProbeSize
    });
  }

  // Soft contact shadow under a seated visitor (owner,
  // 2026-12-27: legs without visible shadows). Nine
  // positional shadow maps share one atlas and every
  // light fills in the others' shadows, so the real
  // leg shadow never reads on the floor; this radial
  // dark ellipse grounds the boots and stool. It is
  // offset back-left, away from the visitor key light,
  // and hides with its visitor in RefreshPatrons.
  private static readonly Vector2 ContactShadowSize = new(1.7f, 1.25f);
  private static readonly Vector3 ContactShadowOffset = new(-0.18f, 0f, -0.12f);
  private const float ContactShadowHeight = 0.015f;
  private const float ContactShadowYaw = 0.45f;
  private const float ContactShadowAlpha = 0.8f;

  private static MeshInstance3D ContactShadow(Node3D root, Vector3 figurePos)
  {
    var gradient = new Gradient
    {
      Colors = new[] { new Color(0f, 0f, 0f, ContactShadowAlpha), new Color(0f, 0f, 0f, 0f) },
      Offsets = new[] { 0.35f, 1.0f }
    };
    var shadow = new MeshInstance3D
    {
      Mesh = new PlaneMesh { Size = ContactShadowSize },
      Position = new Vector3(figurePos.X, ContactShadowHeight, figurePos.Z) + ContactShadowOffset,
      Rotation = new Vector3(0f, ContactShadowYaw, 0f),
      CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    shadow.MaterialOverride = new StandardMaterial3D
    {
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      AlbedoTexture = new GradientTexture2D
      {
        Gradient = gradient,
        Width = 256,
        Height = 256,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1.0f, 0.5f)
      },
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
      CullMode = BaseMaterial3D.CullModeEnum.Disabled,
      RenderPriority = 1
    };
    root.AddChild(shadow);
    return shadow;
  }

  // Click area for every figure slot (in FigureOrder);
  // RefreshPatrons assigns them to the unlocked missions.

}
