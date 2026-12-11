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
        TonemapMode = Environment.ToneMapper.Aces
      }
    };
    sv.AddChild(we);

    var cam = new Camera3D { Position = DioramaCameraPosition, Fov = GameTheme.MissionScreen.DioramaCameraFov };
    sv.AddChild(cam);
    cam.LookAt(DioramaCameraTarget, Vector3.Up);
    sv.AddChild(new DirectionalLight3D
    {
      LightEnergy = GameTheme.MissionScreen.DioramaSunEnergy,
      LightColor = GameTheme.MissionScreen.DioramaSunColor,
      Rotation = DioramaSunRotation,
      ShadowEnabled = false
    });

    var root = new Node3D();
    sv.AddChild(root);
    var floorMat = Mat(GameTheme.MissionScreen.FloorColor, GameTheme.MissionScreen.FloorRoughness);
    var wallMat = Mat(GameTheme.MissionScreen.WallColor, GameTheme.MissionScreen.WallRoughness);
    var woodMat = Mat(GameTheme.MissionScreen.WoodColor, GameTheme.MissionScreen.WoodRoughness);
    var brassMat = Mat(GameTheme.MissionScreen.BrassColor, GameTheme.MissionScreen.BrassRoughness);

    Box(root, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 14f), floorMat);            // floor
    Box(root, new Vector3(0f, 2.6f, -4.2f), new Vector3(16f, 5.2f, 0.3f), wallMat);          // back wall
    Box(root, new Vector3(-5.6f, 2.6f, 0f), new Vector3(0.3f, 5.2f, 12f), wallMat);          // left wall
    Box(root, new Vector3(0f, 4.4f, 0f), new Vector3(16f, 0.3f, 14f), wallMat);              // ceiling
                                                                                             // Bar counter + glowing front strip + top slab.
    Box(root, new Vector3(0.7f, 0.55f, -2.5f), new Vector3(6.4f, 1.1f, 0.9f), woodMat);
    Box(root, new Vector3(0.7f, 1.14f, -2.5f), new Vector3(6.8f, 0.08f, 1.15f), brassMat);
    Box(root, new Vector3(0.7f, 0.72f, -2.02f), new Vector3(6.4f, 0.10f, 0.04f),
        Mat(GameTheme.MissionScreen.StripLightColor, GameTheme.MissionScreen.StripLightRoughness, GameTheme.MissionScreen.StripLightEmission));
    BuildDioramaFurniture(root, woodMat, brassMat);
    // Patrons: capsule bodies + heads, one bartender behind
    // the bar. Holders are recorded in creation order and
    // mapped to missions by FigureOrder in RefreshPatrons.
    this.Patron(root, new Vector3(0.9f, 0f, -3.3f), PatronShirts[0], 0f);          // 0 bartender
    this.Patron(root, new Vector3(-1.6f, -0.42f, -1.45f), PatronShirts[1], 3.14f); // 1 seated at the bar
    this.Patron(root, new Vector3(0.9f, -0.42f, -1.5f), PatronShirts[2], 3.14f);   // 2 seated
    this.Patron(root, new Vector3(-3.1f, 0f, -0.5f), PatronShirts[3], 1.35f);      // 3 standing by a table
    this.Patron(root, new Vector3(4.6f, 0f, -2.9f), PatronShirts[4], -0.7f);       // 4 standing at the counter end
    this.BuildPatronUi(root);
    // Holo planet over the right end of the bar.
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
    // Warm pendant lights.
    foreach (var lp in PendantPositions)
    {
      var omni = new OmniLight3D
      {
        Position = lp,
        LightColor = GameTheme.MissionScreen.PendantLightColor,
        LightEnergy = GameTheme.MissionScreen.PendantLightEnergy,
        OmniRange = GameTheme.MissionScreen.PendantLightRange
      };
      root.AddChild(omni);
      Box(root, lp + PendantShadeOffset, PendantShadeSize, brassMat);
    }
  }

  private static StandardMaterial3D Mat(Color c, float rough = -1f, float emis = 0f) => new StandardMaterial3D
  {
    AlbedoColor = c,
    Roughness = rough >= 0f ? rough : GameTheme.MissionScreen.DioramaDefaultRoughness,
    EmissionEnabled = emis > 0f,
    Emission = c,
    EmissionEnergyMultiplier = emis
  };

  private static void Box(Node3D root, Vector3 pos, Vector3 size, Material m)
  {
    var mi = new MeshInstance3D
    {
      Mesh = new BoxMesh { Size = size },
      MaterialOverride = m,
      Position = pos
    };
    root.AddChild(mi);
  }

  private static void BuildDioramaFurniture(Node3D root, Material woodMat, Material brassMat)
  {
    // Back-bar shelves + bottles.
    for (int sIdx = 0; sIdx < GameTheme.MissionScreen.ShelfRowCount; sIdx++)
    {
      Box(root, new Vector3(0.7f, 1.9f + sIdx * GameTheme.MissionScreen.ShelfRowStep, GameTheme.MissionScreen.ShelfZ), new Vector3(6.2f, 0.06f, 0.35f),
        woodMat);
    }

    for (int i = 0; i < GameTheme.MissionScreen.BottleCount; i++)
    {
      float x = GameTheme.MissionScreen.BottleStartX + i * GameTheme.MissionScreen.BottleSpacing;
      float y = GameTheme.MissionScreen.BottleBaseY + (i % GameTheme.MissionScreen.ShelfRowCount) * GameTheme.MissionScreen.ShelfRowStep;
      Box(root, new Vector3(x, y + GameTheme.MissionScreen.BottleYOffset, GameTheme.MissionScreen.ShelfZ), BottleSize,
          Mat(BottleColors[i % BottleColors.Length], GameTheme.MissionScreen.BottleRoughness, GameTheme.MissionScreen.BottleEmission));
    }
    // Stools in front of the counter.
    for (int i = 0; i < GameTheme.MissionScreen.StoolCount; i++)
    {
      float x = GameTheme.MissionScreen.StoolStartX + i * GameTheme.MissionScreen.StoolSpacing;
      Box(root, new Vector3(x, StoolPostSize.Y * 0.5f, GameTheme.MissionScreen.StoolZ), StoolPostSize, brassMat);
      var seat = new MeshInstance3D
      {
        Mesh = new CylinderMesh
        {
          TopRadius = GameTheme.MissionScreen.StoolSeatRadius,
          BottomRadius = GameTheme.MissionScreen.StoolSeatRadius,
          Height =
          GameTheme.MissionScreen.StoolSeatHeight,
          RadialSegments = GameTheme.MissionScreen.StoolSeatSegments
        },
        MaterialOverride = Mat(GameTheme.MissionScreen.SeatColor, GameTheme.MissionScreen.SeatRoughness),
        Position = new Vector3(x, GameTheme.MissionScreen.StoolSeatY, GameTheme.MissionScreen.StoolZ)
      };
      root.AddChild(seat);
    }
    // Two side tables with chairs.
    foreach (var tx in TableXs)
    {
      var top = new MeshInstance3D
      {
        Mesh = new CylinderMesh
        {
          TopRadius = GameTheme.MissionScreen.TableTopRadius,
          BottomRadius = GameTheme.MissionScreen.TableTopRadius,
          Height =
          GameTheme.MissionScreen.TableTopHeight,
          RadialSegments = GameTheme.MissionScreen.TableTopSegments
        },
        MaterialOverride = woodMat,
        Position = new Vector3(tx, GameTheme.MissionScreen.TableTopY, GameTheme.MissionScreen.TableZ)
      };
      root.AddChild(top);
      Box(root, new Vector3(tx, TableLegSize.Y * 0.5f, GameTheme.MissionScreen.TableZ), TableLegSize, brassMat);
      Box(root, new Vector3(tx + GameTheme.MissionScreen.ChairOffsetX, GameTheme.MissionScreen.ChairY, GameTheme.MissionScreen.TableZ), ChairSize,
        Mat(GameTheme.MissionScreen.ChairColor));
      Box(root, new Vector3(tx + CandleOffset.X, CandleOffset.Y, GameTheme.MissionScreen.TableZ + CandleOffset.Z), CandleSize,
          Mat(GameTheme.MissionScreen.CandleColor, GameTheme.MissionScreen.CandleRoughness, GameTheme.MissionScreen.CandleEmission));
    }
  }

  // Name label, selection ring and click area for every
  // figure slot (in FigureOrder). Labels/rings start hidden;
  // RefreshPatrons assigns them to the unlocked missions.

}
