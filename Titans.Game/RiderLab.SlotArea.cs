using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Pre-game RiderLab (owner's ask, after the MW4/MW5 labs in his
// screenshots): drag weapons from the catalog onto the rider's
// hardpoints. Slot type and slot weight capacity rule what fits - a
// light rider cannot carry a heavy rider's gun. Click-to-select +
// click-to-assign works alongside drag-and-drop. The screen owns no
// game state: it edits the shared LoadoutState and reports START.
public partial class RiderLab : Control
{
  // Static slot positions (owner, 2026-12-12): every
  // rider has at most five weapon slots, so the lab's
  // centre column places their panels at five fixed
  // places - one around each shoulder, one around
  // each hand, one at the centre of the chest - the
  // same for every rider, with no leader lines or
  // anchor dots. A four-slot rider shows only the
  // shoulder its shoulder slot is actually on; the
  // unused position shows nothing. Panel position is
  // pure UI: muzzle origins keep reading the slot
  // anchors on the model, untouched by this layout.
  private enum SlotPosition { LeftShoulder, RightShoulder, LeftHand, RightHand, Chest }

  // The mapping reads slot data only, never the rider:
  // pods sit on their own shoulder, arms at their own
  // hand, the torso mount at the chest. A further
  // centre mount (Hector's waist cannons) takes the
  // first free position in fallback order - for
  // Hector that is the right shoulder, his chest rack
  // holding the left.
  private static SlotPosition? PreferredPosition(PartId id) => id switch
  {
    PartId.PodL => SlotPosition.LeftShoulder,
    PartId.PodR => SlotPosition.RightShoulder,
    PartId.ArmL => SlotPosition.LeftHand,
    PartId.ArmR => SlotPosition.RightHand,
    PartId.Torso => SlotPosition.Chest,
    _ => null,
  };

  private static readonly SlotPosition[] FallbackPositions =
  {
    SlotPosition.RightShoulder, SlotPosition.LeftShoulder,
    SlotPosition.RightHand, SlotPosition.LeftHand, SlotPosition.Chest,
  };

  private sealed partial class SlotArea : Control
  {
    private readonly Dictionary<PartId, Control> Panels = new();
    private readonly Dictionary<PartId, SlotPosition> Positions = new();

    public string PositionName(PartId id) =>
      this.Positions.TryGetValue(id, out var pos) ? pos.ToString() : "none";

    public void AddPanel(PartId slotId, Control panel)
    {
      var taken = new HashSet<SlotPosition>(this.Positions.Values);
      var preferred = PreferredPosition(slotId);
      SlotPosition chosen = SlotPosition.Chest;
      if (preferred.HasValue && !taken.Contains(preferred.Value))
      {
        chosen = preferred.Value;
      }
      else
      {
        foreach (var candidate in FallbackPositions)
        {
          if (!taken.Contains(candidate))
          {
            chosen = candidate;
            break;
          }
        }
      }
      this.Positions[slotId] = chosen;
      this.Panels[slotId] = panel;
      this.AddChild(panel);
    }

    public override void _Ready() { this.Resized += this.Layout; }

    // Three static rows - shoulders, chest, hands -
    // spread over the column height. Panel height
    // fits the three rows with the row gap to spare
    // (two fitted rows where the height allows, the
    // list scrolling inside), panel width fits the
    // two side columns; the chest panel centres.
    // Rows never share vertical space, so panels
    // cannot overlap at any size.
    public void Layout()
    {
      if (this.Size.X <= 0f || this.Size.Y <= 0f)
      {
        return;
      }

      float rowGap = GameTheme.RiderLab.SlotRowGap;
      float panelH = Mathf.Min(GameTheme.RiderLab.SlotPanelTwoRowHeight,
        (this.Size.Y - 2f * rowGap) / 3f);
      panelH = Mathf.Max(panelH, GameTheme.RiderLab.SlotPanelMinHeight);
      float scrollH = panelH >= GameTheme.RiderLab.SlotPanelTwoRowHeight
        ? 2f * GameTheme.RiderLab.SlotRowPitch + GameTheme.RiderLab.SlotListSeparation
        : Mathf.Max(GameTheme.RiderLab.SlotMinScrollHeight,
            panelH - GameTheme.RiderLab.SlotPanelOverhead);
      float capW = Mathf.Max(0f, (this.Size.X - GameTheme.RiderLab.SlotColumnGap) * 0.5f);
      foreach (var (id, panel) in this.Panels)
      {
        float needW = panel.GetCombinedMinimumSize().X;
        if (panel is SlotPanel slotPanel)
        {
          needW = Mathf.Max(needW, slotPanel.NeedW);
          if (slotPanel.Scroll != null)
          {
            slotPanel.Scroll.CustomMinimumSize = new Vector2(0f, scrollH);
          }
        }
        float panelW = Mathf.Min(Mathf.Max(needW, GameTheme.RiderLab.SlotPanelMinWidth), capW);
        panel.Size = new Vector2(panelW, panelH);
        // Position from the panel's actual size: its
        // content minimum can hold it a pixel taller
        // than assigned, and the hand row must still
        // land inside the column.
        var pos = this.Positions[id];
        float x = pos switch
        {
          SlotPosition.LeftShoulder or SlotPosition.LeftHand => 0f,
          SlotPosition.RightShoulder or SlotPosition.RightHand => this.Size.X - panel.Size.X,
          _ => (this.Size.X - panel.Size.X) * 0.5f,
        };
        float y = pos switch
        {
          SlotPosition.LeftShoulder or SlotPosition.RightShoulder => 0f,
          SlotPosition.LeftHand or SlotPosition.RightHand => this.Size.Y - panel.Size.Y,
          _ => (this.Size.Y - panel.Size.Y) * 0.5f,
        };
        panel.Position = new Vector2(x, y);
      }
    }
  }
}
