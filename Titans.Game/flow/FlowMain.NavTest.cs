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
    this._shotT += delta;
    if (this._navStep == 0 && this._shotT > NavPlanetTime)
    {
      this._navStep = 1;
      WorldConfig.Mode = WorldConfig.MapMode.Mission;
      this.GoPlanet();
    }
    else if (this._navStep == 1 && this._shotT > NavMissionsTime)
    {
      this._navStep = 2;
      this.GoMissions();
    }
    else if (this._navStep == 2 && this._shotT > NavAcceptTime)
    {
      this._navStep = 3;
      (this._screen as MissionScreen)?.HarnessAcceptFirst();
    }
    else if (this._navStep == 3 && this._shotT > NavLabTime)
    {
      this._navStep = 4;
      this.EnterLab();
    }
  }
}
