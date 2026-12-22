using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Wizard step 2 (Story, owner - teams stage): pick the mission.
// Left: the mission selector (slider) with the briefing monitor
// and the offer rows - every available mission with its own
// Accept button (the old "Command center" top button is gone).
// Right: the 3D port bar; the patrons standing in it are the
// people offering the missions on the left, ring-highlighted and
// CLICKABLE - clicking a patron selects their mission in the
// slider, exactly like clicking the offer row. Accept signs
// the mission and advances to the Rider Lab.
public partial class MissionScreen : Control
{

  private void RefreshPatrons()
  {
    var un = StoryProgress.UnlockedList(FlowMain.PlanetIndex);
    for (int s = 0; s < this.PatronUi.Count; s++)
    {
      var (ring, _) = this.PatronUi[s];
      this.Figures[FigureOrder[s]].Visible = s < un.Count;
      if (s < un.Count)
      {
        bool sel = un[s] == FlowMain.MissionIndex;
        ring.Visible = sel;
        this.PatronUi[s] = (ring, un[s]);
      }
      else
      {
        ring.Visible = false;
        this.PatronUi[s] = (ring, -1);
      }
    }
  }

  // ---- the diorama: the port bar in a SubViewport ----

}
