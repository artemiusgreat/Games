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

  // Map the unlocked missions onto the bar's figures
  // (in FigureOrder): a visitor with no contract is
  // hidden, and each visible visitor's click area
  // selects their mission. Selection itself reads from
  // the offer row, not from the figure.
  private void RefreshPatrons()
  {
    var un = StoryProgress.UnlockedList(FlowMain.PlanetIndex);
    for (int s = 0; s < this.PatronMissions.Count; s++)
    {
      this.Figures[FigureOrder[s]].Visible = s < un.Count;
      this.ContactShadows[FigureOrder[s]].Visible = s < un.Count;
      this.PatronMissions[s] = s < un.Count ? un[s] : -1;
    }
  }

  // ---- the diorama: the port bar in a SubViewport ----

}
