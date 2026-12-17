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
    // The bar itself (owner's Baranco-Mexico model,
    // 2026-12-17): a full interior - counter with stools,
    // booths, mezzanine, bottles, plants - replacing the
    // primitive room built here before. The model is in
    // metres, its room centre offset along -Z, so the
    // instance is shifted to centre the room on the
    // diorama origin; the camera sits inside the south
    // end looking down the counter.
    var barScene = GD.Load<PackedScene>(Paths.BarModel);
    var bar = barScene.Instantiate<Node3D>();
    bar.Position = BarModelOffset;
    root.AddChild(bar);
    // Patrons: capsule bodies + heads, one bartender behind
    // the counter. Holders are recorded in creation order
    // and mapped to missions by FigureOrder in
    // RefreshPatrons.
    this.Patron(root, new Vector3(2.0f, 0f, -1.0f), PatronShirts[0], 0f);           // 0 bartender
    this.Patron(root, new Vector3(-1.1f, -0.42f, 5.5f), PatronShirts[1], 3.14f);   // 1 seated at the counter
    this.Patron(root, new Vector3(-1.1f, -0.42f, 2.5f), PatronShirts[2], 3.14f);   // 2 seated
    this.Patron(root, new Vector3(-4.2f, 0f, -3.0f), PatronShirts[3], 1.35f);      // 3 standing by the booths
    this.Patron(root, new Vector3(0.2f, 0f, -7.5f), PatronShirts[4], -0.7f);       // 4 standing at the counter end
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
    // Warm pendant lights over the counter and booths (the
    // model carries the lamp shades themselves).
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
    }
  }

  // Name label, selection ring and click area for every
  // figure slot (in FigureOrder). Labels/rings start hidden;
  // RefreshPatrons assigns them to the unlocked missions.

}
