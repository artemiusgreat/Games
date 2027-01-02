using Godot;
using Titans.Definitions;

namespace Titans;

// FlowMain, harness half: the --flowtest-nav walk. Split out
// of FlowMain.cs for the file-length cap; the steps drive the
// real screens in order (planet, missions, accept, team,
// lab) so a harness run reproduces the player's own path
// into the duel scene, scene change included.
public partial class FlowMain
{
  private const double NavLabTime = 4.2;

  private void ProcessNavTest(double delta)
  {
    this.ShotT += delta;
    if (this.NavStep == 0 && this.ShotT > NavPlanetTime)
    {
      this.NavStep = 1;
      WorldConfig.Mode = WorldConfig.MapMode.Mission;
      this.GoPlanet();
    }
    else if (this.NavStep == 1 && this.ShotT > NavMissionsTime)
    {
      this.NavStep = 2;
      this.GoMissions();
    }
    else if (this.NavStep == 2 && this.ShotT > NavAcceptTime)
    {
      this.NavStep = 3;
      (this.Screen as MissionScreen)?.HarnessAcceptFirst();
    }
    else if (this.NavStep == 3 && this.ShotT > NavLabTime)
    {
      this.NavStep = 4;
      this.EnterLab();
    }
  }

  // Harness: outpost screen on the Babylon contract.
  private void GoMissionsHarness()
  {
    WorldConfig.Mode = WorldConfig.MapMode.Mission;
    PlanetIndex = 1;
    MissionIndex = 0;
    this.GoMissions();
  }

  // Harness: walkable bar sub-game standalone
  // (--flowshot=barwalk|barpopup|bargun).
  private void GoBarHarness()
  {
    WorldConfig.Mode = WorldConfig.MapMode.Mission;
    PlanetIndex = 1;
    MissionIndex = 0;
    WorldConfig.SelectedMission = MissionCatalog.Planets[1].Missions[0];
    var bar = new BarGame { OutpostName = "Freeport" };
    this.Layer.AddChild(bar);
    if (this.Flowshot == "barwalk") { bar.CallDeferred("HarnessWalk"); }
    if (this.Flowshot == "barpopup") { bar.CallDeferred("HarnessTalk"); }
    if (this.Flowshot == "bargun") { bar.CallDeferred("HarnessGun"); }
  }
}
