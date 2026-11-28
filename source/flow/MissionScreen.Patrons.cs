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

  private void RefreshPatrons()
  {
    var un = StoryProgress.UnlockedList(FlowMain.PlanetIndex);
    for (int s = 0; s < this._patronUi.Count; s++)
    {
      var (label, ring, _) = this._patronUi[s];
      if (s < un.Count)
      {
        var mm = Planet.Missions[un[s]];
        bool sel = un[s] == FlowMain.MissionIndex;
        label.Text = mm.Patron;
        label.Modulate = sel ? FlowUi.Gold : FlowUi.Ink;
        label.Visible = true;
        ring.Visible = sel;
        this._patronUi[s] = (label, ring, un[s]);
      }
      else
      {
        label.Visible = false;
        ring.Visible = false;
        this._patronUi[s] = (label, ring, -1);
      }
    }
  }

  // ---- the diorama: a port bar from primitives in a SubViewport ----

}
